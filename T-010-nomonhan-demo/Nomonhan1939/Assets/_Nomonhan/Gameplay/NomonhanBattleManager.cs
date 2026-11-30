using System;
using System.Collections.Generic;
using System.IO;
using Nomonhan.Core;
using Nomonhan.Data;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public sealed class NomonhanBattleManager : MonoBehaviour
    {
        public static NomonhanBattleManager Instance { get; private set; }
        public static bool IsGameplayInputBlocked { get; set; }

        private readonly List<IPossessableEntity> _entities = new List<IPossessableEntity>(128);
        private readonly Dictionary<int, IPossessableEntity> _entityById = new Dictionary<int, IPossessableEntity>();
        private readonly List<SquadController> _squads = new List<SquadController>(16);
        private readonly List<CaptureSectorZone> _sectorZones = new List<CaptureSectorZone>(4);
        private readonly Dictionary<string, (int ijaWeight, int ussrWeight)> _sectorPresenceBuffer =
            new Dictionary<string, (int ijaWeight, int ussrWeight)>(StringComparer.Ordinal);

        private Transform _unitsContainer;
        private Transform _sectorsContainer;
        private int _nextRuntimeUnitId = 1;
        private int _nextSquadRuntimeId = 1;
        private float _aiReinforcementTimer = 18f;
        private string _cachedDataDir;
        private int? _lastPlayerSquadId;
        private Vector3 _lastPlayerDeathPos = new Vector3(600f, 25f, 600f);

        public HistoricalDatabase Database { get; private set; }
        public BattleDirector Director { get; private set; }
        public PossessionManager Possession { get; private set; }
        public BallisticProjectileManager Projectiles { get; private set; }
        public PlayerPossessionRig CameraRig { get; private set; }
        public TacticalNavGrid NavGrid { get; private set; }

        public FactionId PlayerFaction { get; private set; } = FactionId.Neutral;
        public BattleMapType CurrentMapType { get; private set; } = BattleMapType.KhalkhinGolSteppe;
        public bool IsCampaignStarted { get; private set; }
        public IReadOnlyList<CaptureSectorZone> SectorZones => _sectorZones;

        public Func<string, FactionId, GameObject> ExternalVisualBuilder { get; set; }
        public Func<Vector3, float> TerrainHeightSampler { get; set; }

        public event Action<IPossessableEntity> OnPlayerUnitDied;
        public event Action<IPossessableEntity> OnPlayerPossessedChanged;
        public event Action<string, bool, bool> OnArmorHitFeedback;
        public event Action<bool, string> OnPlayerHitConfirmed;
        public event Action<string, FactionId> OnKillFeedMessage;
        public event Action<int, string> OnStageAdvancedNotice;
        public event Action<BattleEndSummary> OnBattleEnded;

        private readonly Dictionary<int, int> _aiTargetClaims = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _aiClaimCountByTarget = new Dictionary<int, int>();

        private void Awake()
        {
            Instance = this;
            IsGameplayInputBlocked = false;
            EnsureSubsystems();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                IsGameplayInputBlocked = false;
            }
        }

        public void EnsureDataLoaded(string dataDirOverride = null)
        {
            if (!string.IsNullOrEmpty(dataDirOverride))
            {
                _cachedDataDir = dataDirOverride;
            }

            if (Database != null && string.IsNullOrEmpty(dataDirOverride))
            {
                return;
            }

            string resolvedDir = ResolveNomonhanDataDirectory(_cachedDataDir);
            _cachedDataDir = resolvedDir;
            Database = HistoricalDatabase.LoadFromDirectory(resolvedDir);
        }

        public void InitializeCampaign(FactionId playerFaction, string dataDirOverride = null)
        {
            InitializeCampaign(playerFaction, CurrentMapType, dataDirOverride);
        }

        public void InitializeCampaign(FactionId playerFaction, BattleMapType mapType, string dataDirOverride = null)
        {
            Instance = this;
            IsGameplayInputBlocked = false;
            CurrentMapType = mapType;
            EnsureSubsystems();
            EnsureDataLoaded(dataDirOverride);
            ClearRuntimeBattlefield();

            PlayerFaction = playerFaction == FactionId.Neutral ? FactionId.IJA : playerFaction;

            List<CaptureSectorState> initialSectors = BuildSectorsForMap(Database, mapType);
            Director = new BattleDirector(1000, 1000, 900f, initialSectors);
            Director.OnBattleConcluded += HandleDirectorConcluded;
            Director.OnStageAdvanced += HandleStageAdvanced;

            if (initialSectors.Count >= 3)
            {
                string[] order = PlayerFaction == FactionId.IJA
                    ? new[] { initialSectors[2].SectorId, initialSectors[1].SectorId, initialSectors[0].SectorId }
                    : new[] { initialSectors[0].SectorId, initialSectors[1].SectorId, initialSectors[2].SectorId };
                string[] titles = mapType == BattleMapType.HailarUrban
                    ? new[]
                    {
                        "第一阶段：夺取外城火车站与前沿街区",
                        "第二阶段：突破中央市政广场与坡道防线",
                        "第三阶段：强攻海拉尔要塞主堡高地"
                    }
                    : new[]
                    {
                        "第一阶段：夺取前沿观察点",
                        "第二阶段：突破炮兵阵地",
                        "第三阶段：占领指挥所"
                    };
                Director.ConfigureProgressiveStages(PlayerFaction, order, titles);
            }

            Possession = new PossessionManager();
            Projectiles.TerrainHeightSampler = TerrainHeightSampler;

            BuildSectorZones(Director.Sectors);
            BakeTacticalNavGrid();
            SpawnInitialHistoricalOrderOfBattle();

            IsCampaignStarted = true;
            _aiReinforcementTimer = 22f;

            // Auto-possess the player faction's lead infantry squad leader so combat begins immediately
            PossessInitialPlayerLeader();
        }

        public void RestartBattle()
        {
            FactionId faction = PlayerFaction == FactionId.Neutral ? FactionId.IJA : PlayerFaction;
            InitializeCampaign(faction, _cachedDataDir);
        }

        public bool DeployPlayerUnit(UnitCategory category, string definitionId, string sectorId)
        {
            if (!IsCampaignStarted || Director == null || Database == null)
            {
                return false;
            }
            if (Director.CurrentOutcome != BattleOutcome.Ongoing)
            {
                return false;
            }

            int cost = LookupTicketCost(category, definitionId);
            if (!Director.TrySpendTicketAmount(PlayerFaction, cost))
            {
                return false;
            }

            Vector3 spawnPos = ComputeTacticalSpawnPosition(PlayerFaction, category, sectorId);
            Quaternion spawnFacing = ComputeSpawnFacing(PlayerFaction, spawnPos, sectorId);

            IPossessableEntity deployed = SpawnUnitInternal(PlayerFaction, category, definitionId, spawnPos, spawnFacing);
            if (deployed == null)
            {
                return false;
            }

            return PossessExistingUnit(deployed.RuntimeUnitId);
        }

        public bool PossessExistingUnit(int runtimeUnitId)
        {
            if (Possession == null)
            {
                return false;
            }

            IPossessableEntity target;
            if (!_entityById.TryGetValue(runtimeUnitId, out target) || target == null || !target.IsAlive)
            {
                return false;
            }
            if (PlayerFaction != FactionId.Neutral && target.Faction != PlayerFaction)
            {
                return false;
            }

            SyncPossessionRecords();
            if (!Possession.TryPossessUnit(runtimeUnitId))
            {
                return false;
            }

            _lastPlayerSquadId = target.SquadId;
            CameraRig.TransitionToEntity(target);
            OnPlayerPossessedChanged?.Invoke(target);
            return true;
        }

        public bool PossessNearestFriendlyOnDeath()
        {
            if (Possession == null || PlayerFaction == FactionId.Neutral)
            {
                return false;
            }

            SyncPossessionRecords();
            RuntimeUnitRecord chosen;
            if (!Possession.TryPossessBestCandidate(
                PlayerFaction,
                _lastPlayerSquadId,
                GameplayHierarchyUtil.ToCoreVec3(_lastPlayerDeathPos),
                out chosen) || chosen == null)
            {
                return false;
            }

            IPossessableEntity entity;
            if (_entityById.TryGetValue(chosen.UnitId, out entity) && entity != null && entity.IsAlive)
            {
                _lastPlayerSquadId = entity.SquadId;
                CameraRig.TransitionToEntity(entity);
                OnPlayerPossessedChanged?.Invoke(entity);
                return true;
            }

            return false;
        }

        public bool IssuePlayerSquadOrder(SquadOrderType order, Vector3 targetPos)
        {
            IPossessableEntity active = GetActiveEntity();
            SoldierController soldier = active as SoldierController;
            if (soldier != null && soldier.OwningSquad != null)
            {
                if (!soldier.IsSquadLeader)
                {
                    OnArmorHitFeedback?.Invoke("仅【班长】拥有小队指挥权！请按 [T] 或 [F5] 切回班长", false, true);
                    return false;
                }
                soldier.OwningSquad.IssueOrder(order, targetPos);
                return true;
            }
            return false;
        }

        public bool CycleSquadMember()
        {
            SoldierController current = GetActiveEntity() as SoldierController;
            if (current == null || current.OwningSquad == null)
            {
                return false;
            }
            SoldierController next = current.OwningSquad.GetSwitchableNextMember(current);
            if (next == null)
            {
                return false;
            }
            return PossessExistingUnit(next.RuntimeUnitId);
        }

        public bool SwitchToSquadRole(SquadMemberRole role)
        {
            SoldierController current = GetActiveEntity() as SoldierController;
            if (current == null || current.OwningSquad == null)
            {
                return false;
            }
            SoldierController target = current.OwningSquad.GetMemberByRole(role);
            if (target == null || target == current)
            {
                return false;
            }
            return PossessExistingUnit(target.RuntimeUnitId);
        }

        public IPossessableEntity GetActiveEntity()
        {
            if (Possession == null || !Possession.CurrentPossessedUnitId.HasValue)
            {
                return null;
            }

            IPossessableEntity entity;
            if (_entityById.TryGetValue(Possession.CurrentPossessedUnitId.Value, out entity) && entity != null && entity.IsAlive)
            {
                return entity;
            }
            return null;
        }

        public List<IPossessableEntity> GetAllEntities()
        {
            return _entities;
        }

        public List<RuntimeUnitRecord> GetPlayerTakeoverCandidates()
        {
            if (Possession == null || PlayerFaction == FactionId.Neutral)
            {
                return new List<RuntimeUnitRecord>();
            }
            SyncPossessionRecords();
            return Possession.GetTakeoverCandidates(
                PlayerFaction,
                _lastPlayerSquadId,
                GameplayHierarchyUtil.ToCoreVec3(_lastPlayerDeathPos));
        }

        public int AllocateRuntimeUnitId()
        {
            return _nextRuntimeUnitId++;
        }

        public void RegisterSpawnedEntity(IPossessableEntity entity)
        {
            if (entity == null)
            {
                return;
            }

            _entities.Add(entity);
            _entityById[entity.RuntimeUnitId] = entity;

            if (Possession != null)
            {
                Possession.RegisterUnit(new RuntimeUnitRecord(
                    entity.RuntimeUnitId,
                    entity.Faction,
                    entity.Category,
                    entity.DefinitionId,
                    entity.SquadId,
                    GameplayHierarchyUtil.ToCoreVec3(entity.EntityTransform != null ? entity.EntityTransform.position : Vector3.zero),
                    entity.Health,
                    entity.MaxHealth,
                    entity.IsPlayerControlled));
            }
        }

        private readonly Dictionary<int, int> _lastDamageSource = new Dictionary<int, int>();
        public void RecordDamageSource(int victimId, int sourceId) { _lastDamageSource[victimId] = sourceId; }
        public Transform FindKiller(int victimId)
        {
            int source;
            if (!_lastDamageSource.TryGetValue(victimId, out source)) return null;
            foreach (var entity in _entities) if (entity.RuntimeUnitId == source) return entity.EntityTransform;
            return null;
        }
        public void NotifyEntityKilled(IPossessableEntity victim, bool wasPlayerControlled)
        {
            if (victim == null)
            {
                return;
            }

            if (Possession != null)
            {
                Possession.MarkDead(victim.RuntimeUnitId);
            }

            if (Director != null)
            {
                Director.RecordUnitKilled(victim.Faction, victim.Category);
            }

            if (wasPlayerControlled)
            {
                _lastPlayerSquadId = victim.SquadId;
                if (victim.EntityTransform != null)
                {
                    _lastPlayerDeathPos = victim.EntityTransform.position;
                }
                if (CameraRig != null)
                {
                    CameraRig.EnterDeathOverview(_lastPlayerDeathPos, FindKiller(victim.RuntimeUnitId));
                }
                OnPlayerUnitDied?.Invoke(victim);
            }
        }

        public GameObject BuildEntityVisualObject(string definitionId, FactionId faction, string hierarchyName)
        {
            if (ExternalVisualBuilder != null)
            {
                GameObject external = ExternalVisualBuilder(definitionId, faction);
                if (external != null)
                {
                    external.name = hierarchyName;
                    return external;
                }
            }

            return BuildFallbackArticulatedVisual(definitionId, faction, hierarchyName);
        }

        private void Update()
        {
            if (!IsCampaignStarted || Director == null || Director.CurrentOutcome != BattleOutcome.Ongoing)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Projectiles.TerrainHeightSampler = TerrainHeightSampler;

            _sectorPresenceBuffer.Clear();
            for (int i = 0; i < _sectorZones.Count; i++)
            {
                CaptureSectorZone zone = _sectorZones[i];
                _sectorPresenceBuffer[zone.SectorId] = zone.EvaluateSectorWeights(_entities);
            }

            Director.Tick(dt, _sectorPresenceBuffer);
            NavGrid?.DecayDynamicPenalties(dt);

            for (int i = 0; i < _sectorZones.Count; i++)
            {
                _sectorZones[i].RefreshFlagVisual();
            }

            _aiReinforcementTimer -= dt;
            if (_aiReinforcementTimer <= 0f)
            {
                _aiReinforcementTimer = 16f;
                TickAiReinforcementWaves();
            }

            if (NomonhanAudioManager.Instance != null)
            {
                IPossessableEntity active = GetActiveEntity();
                bool isVehOrAir = active != null && (active.Category == UnitCategory.Tank || active.Category == UnitCategory.ArmoredCar || active.Category == UnitCategory.Aircraft);
                NomonhanAudioManager.Instance.UpdateVehicleEngineHum(
                    isVehOrAir,
                    active != null ? active.SpeedKmh : 0f,
                    active != null && active.Category == UnitCategory.Aircraft);
            }
        }

        private void EnsureSubsystems()
        {
            NomonhanAudioManager.EnsureInstance(transform);

            if (Projectiles == null)
            {
                Projectiles = GetComponent<BallisticProjectileManager>();
                if (Projectiles == null)
                {
                    Projectiles = gameObject.AddComponent<BallisticProjectileManager>();
                }
                Projectiles.OnArmorHitFeedback -= RelayArmorHitFeedback;
                Projectiles.OnArmorHitFeedback += RelayArmorHitFeedback;
                Projectiles.OnHitConfirmed -= HandleProjectileHitConfirmed;
                Projectiles.OnHitConfirmed += HandleProjectileHitConfirmed;
            }

            if (CameraRig == null)
            {
                CameraRig = GetComponent<PlayerPossessionRig>();
                if (CameraRig == null)
                {
                    CameraRig = gameObject.AddComponent<PlayerPossessionRig>();
                }
                CameraRig.Initialize(Camera.main);
            }
        }

        private void RelayArmorHitFeedback(int sourceUnitId, string msg, bool penetrated, bool ricocheted)
        {
            var active = GetActiveEntity();
            if (active == null || !active.IsAlive || active.RuntimeUnitId != sourceUnitId) return;
            OnArmorHitFeedback?.Invoke(msg, penetrated, ricocheted);
        }

        public void NotifyPlayerMeleeHit(bool isKill, string targetName)
        {
            HandleProjectileHitConfirmed(GetActiveEntity()?.RuntimeUnitId ?? 0, Vector3.zero, isKill, false, targetName);
        }

        private void HandleProjectileHitConfirmed(int sourceUnitId, Vector3 impactPoint, bool isKill, bool isArmor, string targetName)
        {
            IPossessableEntity active = GetActiveEntity();
            bool isPlayerHit = active != null && active.RuntimeUnitId == sourceUnitId;
            if (!isPlayerHit)
            {
                // Only show hit/kill notifications for the player's own shots & kills
                return;
            }

            OnPlayerHitConfirmed?.Invoke(isKill, targetName);
            if (NomonhanAudioManager.Instance != null)
            {
                NomonhanAudioManager.Instance.PlayHitConfirm2D(isKill);
            }

            if (isKill)
            {
                string verb = isArmor ? "击毁" : "击杀";
                string feed = string.Format("★ 你{0}了 {1}", verb, targetName ?? "敌军");
                OnKillFeedMessage?.Invoke(feed, active.Faction);
            }
        }

        private void HandleDirectorConcluded(BattleEndSummary summary)
        {
            OnBattleEnded?.Invoke(summary);
        }

        private void ClearRuntimeBattlefield()
        {
            _entities.Clear();
            _entityById.Clear();
            _squads.Clear();
            _sectorZones.Clear();

            if (Projectiles != null)
            {
                Projectiles.ClearAll();
            }

            if (_unitsContainer != null)
            {
                Destroy(_unitsContainer.gameObject);
            }
            if (_sectorsContainer != null)
            {
                Destroy(_sectorsContainer.gameObject);
            }

            _unitsContainer = new GameObject("NomonhanUnitsRoot").transform;
            _unitsContainer.SetParent(transform, false);

            _sectorsContainer = new GameObject("NomonhanSectorsRoot").transform;
            _sectorsContainer.SetParent(transform, false);
        }

        private void BuildSectorZones(IReadOnlyList<CaptureSectorState> sectors)
        {
            for (int i = 0; i < sectors.Count; i++)
            {
                CaptureSectorState st = sectors[i];
                GameObject zoneGo = new GameObject("Sector_" + st.SectorId);
                zoneGo.transform.SetParent(_sectorsContainer, false);
                CaptureSectorZone zone = zoneGo.AddComponent<CaptureSectorZone>();
                zone.Initialize(st, TerrainHeightSampler);
                _sectorZones.Add(zone);
            }
        }

        private float SampleTerrainHeight(float wx, float wz)
        {
            return TerrainHeightSampler != null ? TerrainHeightSampler(new Vector3(wx, 0f, wz)) : 18f;
        }

        private float SampleTerrainSlopeDegrees(float wx, float wz, float step = 2.5f)
        {
            if (TerrainHeightSampler == null) return 0f;
            float hL = SampleTerrainHeight(Mathf.Clamp(wx - step, 0f, 1200f), wz);
            float hR = SampleTerrainHeight(Mathf.Clamp(wx + step, 0f, 1200f), wz);
            float hD = SampleTerrainHeight(wx, Mathf.Clamp(wz - step, 0f, 1200f));
            float hU = SampleTerrainHeight(wx, Mathf.Clamp(wz + step, 0f, 1200f));
            float dhdx = (hR - hL) / (2f * step);
            float dhdz = (hU - hD) / (2f * step);
            return Mathf.Atan(Mathf.Sqrt(dhdx * dhdx + dhdz * dhdz)) * Mathf.Rad2Deg;
        }

        public void BakeTacticalNavGrid()
        {
            const float worldSize = 1200f;
            const float riverWaterLevel = 11.4f;
            const float fordX = 380f;
            const float fordZ = 600f;

            NavGrid = new TacticalNavGrid(worldSize, worldSize, 5f);

            NavGrid.BuildFromSampler((wx, wz) =>
            {
                float h = SampleTerrainHeight(wx, wz);
                if (CurrentMapType == BattleMapType.KhalkhinGolSteppe && TerrainHeightSampler != null && h < riverWaterLevel - 1.35f)
                {
                    return (TacticalNavGrid.FlagDeepWater, 10f);
                }

                float slope = SampleTerrainSlopeDegrees(wx, wz, 2.5f);
                if (slope > 40f)
                {
                    return (TacticalNavGrid.FlagBlocked, 10f);
                }

                float cost = slope > 22f ? (1.0f + (slope - 22f) * 0.14f) : 1.0f;
                return (TacticalNavGrid.FlagWalkable, cost);
            });

            if (CurrentMapType == BattleMapType.KhalkhinGolSteppe)
            {
                // Prefer the shallow Khalkhin Ford crossing
                NavGrid.SetCostCircle(fordX, fordZ, 38f, 0.85f);
            }
            else
            {
                // Prefer Hailar Fortress assault ramps across the anti-tank ditch
                NavGrid.SetCostCircle(775f, 580f, 28f, 0.82f);
                NavGrid.SetCostCircle(775f, 720f, 24f, 0.85f);
            }

            // Rasterize static obstacle colliders (command posts, sandbags, hedgehogs, urban buildings)
            Collider[] allColliders = FindObjectsByType<Collider>(FindObjectsSortMode.None);
            for (int i = 0; i < allColliders.Length; i++)
            {
                Collider col = allColliders[i];
                if (col == null || col.isTrigger || col is TerrainCollider) continue;
                if (CombatAim.Owner(col.transform) != null) continue;

                Bounds b = col.bounds;
                if (b.size.y < 0.45f || b.size.x > 300f || b.size.z > 300f) continue;

                // Ignore elevated roofs, archways, and overhead bridge slabs (>2.8m above ground)
                float groundAtBounds = SampleTerrainHeight(b.center.x, b.center.z);
                if (b.min.y > groundAtBounds + 2.8f) continue;

                NavGrid.MarkObstacleRect(b.min.x - 0.6f, b.min.z - 0.6f, b.max.x + 0.6f, b.max.z + 0.6f, true);
            }

            // Guarantee ford center, fortress entrances, citadel interior, and sector centers remain reachable
            if (CurrentMapType == BattleMapType.KhalkhinGolSteppe)
            {
                NavGrid.ClearWalkableCircle(fordX, fordZ, 12f);
            }
            else
            {
                // Hailar Fortress 4 entryways + main citadel doorways & interior hall
                NavGrid.ClearWalkableCircle(832f, 580f, 10f);
                NavGrid.ClearWalkableCircle(832f, 650f, 9f);
                NavGrid.ClearWalkableCircle(895f, 705f, 9f);
                NavGrid.ClearWalkableCircle(895f, 455f, 9f);
                NavGrid.ClearWalkableCircle(925f, 580f, 8f);
                NavGrid.ClearWalkableCircle(910f, 580f, 5f);
                NavGrid.ClearWalkableCircle(940f, 580f, 5f);
            }
            for (int i = 0; i < _sectorZones.Count; i++)
            {
                Vector3 c = _sectorZones[i].transform.position;
                NavGrid.ClearWalkableCircle(c.x, c.z, 8f);
            }
        }

        private void SpawnInitialHistoricalOrderOfBattle()
        {
            if (CurrentMapType == BattleMapType.HailarUrban)
            {
                SpawnHailarUrbanOrderOfBattle();
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                SpawnUnitInternal(FactionId.USSR, UnitCategory.InfantrySquad, i == 1 ? "ussr_sniper_at_team" : "ussr_rifle_squad_1st", new Vector3(200f + i * 60f, 0f, 400f + i * 120f), Quaternion.Euler(0f, 90f, 0f));
                SpawnUnitInternal(FactionId.IJA, UnitCategory.InfantrySquad, "ija_rifle_squad_23rd", new Vector3(940f - i * 40f, 0f, 400f + i * 120f), Quaternion.Euler(0f, -90f, 0f));
                SpawnUnitInternal(FactionId.USSR, UnitCategory.FieldArtillery, i == 1 ? "ussr_61k_37mm_aa" : (i % 2 == 0 ? "ussr_m1936_76mm_f22" : "ussr_m1937_45mm_at"), new Vector3(180f + i * 55f, 0f, 400f + i * 150f), Quaternion.Euler(0f, 90f, 0f));
                SpawnUnitInternal(FactionId.IJA, UnitCategory.FieldArtillery, i == 1 ? "ija_type98_20mm_aa" : (i % 2 == 0 ? "ija_type90_75mm_field" : "ija_type94_37mm_at"), new Vector3(1010f - i * 25f, 0f, 430f + i * 140f), Quaternion.Euler(0f, -90f, 0f));
            }
            // USSR 1st Army Group: 5 frontline infantry squads + 3 armored vehicles + 2 artillery + 1 fighter
            Quaternion eastFacing = Quaternion.Euler(0f, 85f, 0f);

            SpawnUnitInternal(FactionId.USSR, UnitCategory.InfantrySquad, "ussr_rifle_squad_1st", new Vector3(185f, 0f, 598f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.InfantrySquad, "ussr_rifle_squad_1st", new Vector3(315f, 0f, 705f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.InfantrySquad, "ussr_maxim_section", new Vector3(324f, 0f, 785f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.InfantrySquad, "ussr_rifle_squad_1st", new Vector3(324f, 0f, 560f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.InfantrySquad, "ussr_rifle_squad_1st", new Vector3(555f, 0f, 535f), eastFacing);

            SpawnUnitInternal(FactionId.USSR, UnitCategory.Tank, "ussr_bt7_1937", new Vector3(192f, 0f, 628f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.Tank, "ussr_t35_heavy", new Vector3(245f, 0f, 540f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.Tank, "ussr_t26_1933", new Vector3(324f, 0f, 745f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.ArmoredCar, "ussr_ba10_ac", new Vector3(324f, 0f, 815f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.FieldArtillery, "ussr_m1937_45mm_at", new Vector3(195f, 0f, 575f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.FieldArtillery, "ussr_m1936_76mm_f22", new Vector3(135f, 0f, 665f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.Aircraft, "ussr_i16_type10", new Vector3(260f, 185f, 600f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.InfantrySquad, "ussr_smg_assault_squad", new Vector3(285f, 0f, 620f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.InfantrySquad, "ussr_engineer_battalion", new Vector3(260f, 0f, 560f), eastFacing);

            // IJA 23rd Division / Yasuoka Detachment: 5 frontline infantry squads + 3 tanks + 2 artillery + 1 fighter
            Quaternion westFacing = Quaternion.Euler(0f, -95f, 0f);

            SpawnUnitInternal(FactionId.IJA, UnitCategory.InfantrySquad, "ija_rifle_squad_23rd", new Vector3(582f, 0f, 598f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.InfantrySquad, "ija_rifle_squad_23rd", new Vector3(785f, 0f, 725f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.InfantrySquad, "ija_hmg_section", new Vector3(805f, 0f, 768f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.InfantrySquad, "ija_rifle_squad_23rd", new Vector3(945f, 0f, 538f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.InfantrySquad, "ija_rifle_squad_23rd", new Vector3(925f, 0f, 585f), westFacing);

            SpawnUnitInternal(FactionId.IJA, UnitCategory.Tank, "ija_type97_chiha", new Vector3(895f, 0f, 560f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.Tank, "ija_type95_heavy", new Vector3(855f, 0f, 640f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.Tank, "ija_type95_hago", new Vector3(795f, 0f, 712f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.Tank, "ija_type95_hago", new Vector3(615f, 0f, 622f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.FieldArtillery, "ija_type94_37mm_at", new Vector3(915f, 0f, 558f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.FieldArtillery, "ija_type90_75mm_field", new Vector3(1055f, 0f, 505f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.Aircraft, "ija_ki27_nate", new Vector3(940f, 185f, 560f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.InfantrySquad, "ija_smg_assault_squad", new Vector3(835f, 0f, 595f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.InfantrySquad, "ija_engineer_battalion", new Vector3(875f, 0f, 515f), westFacing);
        }

        private void SpawnHailarUrbanOrderOfBattle()
        {
            Quaternion eastFacing = Quaternion.Euler(0f, 90f, 0f);
            Quaternion westFacing = Quaternion.Euler(0f, -90f, 0f);

            // USSR Attacking Force (West staging & outer approach, balanced 8 squads + 4 armor + 5 artillery + 1 aircraft)
            Vector3[] ussrInfPos =
            {
                new Vector3(185f, 0f, 580f), new Vector3(220f, 0f, 470f), new Vector3(220f, 0f, 690f),
                new Vector3(265f, 0f, 540f), new Vector3(265f, 0f, 620f), new Vector3(295f, 0f, 580f),
                new Vector3(250f, 0f, 420f), new Vector3(250f, 0f, 740f)
            };
            string[] ussrSquads =
            {
                "ussr_rifle_squad_1st", "ussr_sniper_at_team", "ussr_rifle_squad_1st",
                "ussr_smg_assault_squad", "ussr_maxim_section", "ussr_engineer_battalion",
                "ussr_rifle_squad_1st", "ussr_rifle_squad_1st"
            };
            for (int i = 0; i < ussrInfPos.Length; i++)
            {
                SpawnUnitInternal(FactionId.USSR, UnitCategory.InfantrySquad, ussrSquads[i], FindSafeSpawnPosition(FactionId.USSR, ussrInfPos[i], 70f), eastFacing);
            }

            SpawnUnitInternal(FactionId.USSR, UnitCategory.Tank, "ussr_bt7_1937", FindSafeSpawnPosition(FactionId.USSR, new Vector3(215f, 0f, 580f), 70f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.Tank, "ussr_t35_heavy", FindSafeSpawnPosition(FactionId.USSR, new Vector3(245f, 0f, 560f), 70f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.Tank, "ussr_t26_1933", FindSafeSpawnPosition(FactionId.USSR, new Vector3(240f, 0f, 720f), 70f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.ArmoredCar, "ussr_ba10_ac", FindSafeSpawnPosition(FactionId.USSR, new Vector3(240f, 0f, 440f), 70f), eastFacing);

            SpawnUnitInternal(FactionId.USSR, UnitCategory.FieldArtillery, "ussr_m1936_76mm_f22", FindSafeSpawnPosition(FactionId.USSR, new Vector3(150f, 0f, 530f), 70f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.FieldArtillery, "ussr_m1936_76mm_f22", FindSafeSpawnPosition(FactionId.USSR, new Vector3(150f, 0f, 640f), 70f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.FieldArtillery, "ussr_m1937_45mm_at", FindSafeSpawnPosition(FactionId.USSR, new Vector3(205f, 0f, 510f), 70f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.FieldArtillery, "ussr_m1937_45mm_at", FindSafeSpawnPosition(FactionId.USSR, new Vector3(205f, 0f, 650f), 70f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.FieldArtillery, "ussr_61k_37mm_aa", FindSafeSpawnPosition(FactionId.USSR, new Vector3(175f, 0f, 680f), 70f), eastFacing);
            SpawnUnitInternal(FactionId.USSR, UnitCategory.Aircraft, "ussr_i16_type10", new Vector3(240f, 195f, 580f), eastFacing);

            // IJA Defending Force (Balanced 8 squads across Station/Plaza/Fortress + 4 armor + 5 artillery + 1 aircraft, ALL safely outside walls!)
            Vector3[] ijaInfPos =
            {
                new Vector3(485f, 0f, 580f), new Vector3(535f, 0f, 580f), new Vector3(610f, 0f, 625f),
                new Vector3(635f, 0f, 660f), new Vector3(740f, 0f, 580f), new Vector3(868f, 0f, 580f),
                new Vector3(885f, 0f, 640f), new Vector3(975f, 0f, 580f)
            };
            string[] ijaSquads =
            {
                "ija_rifle_squad_23rd", "ija_smg_assault_squad", "ija_rifle_squad_23rd",
                "ija_hmg_section", "ija_engineer_battalion", "ija_rifle_squad_23rd",
                "ija_sniper_at_team", "ija_rifle_squad_23rd"
            };
            for (int i = 0; i < ijaInfPos.Length; i++)
            {
                SpawnUnitInternal(FactionId.IJA, UnitCategory.InfantrySquad, ijaSquads[i], FindSafeSpawnPosition(FactionId.IJA, ijaInfPos[i], 70f), westFacing);
            }

            SpawnUnitInternal(FactionId.IJA, UnitCategory.Tank, "ija_type97_chiha", FindSafeSpawnPosition(FactionId.IJA, new Vector3(610f, 0f, 580f), 70f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.Tank, "ija_type95_heavy", FindSafeSpawnPosition(FactionId.IJA, new Vector3(868f, 0f, 565f), 70f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.Tank, "ija_type95_hago", FindSafeSpawnPosition(FactionId.IJA, new Vector3(740f, 0f, 720f), 70f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.Tank, "ija_type95_hago", FindSafeSpawnPosition(FactionId.IJA, new Vector3(740f, 0f, 440f), 70f), westFacing);

            SpawnUnitInternal(FactionId.IJA, UnitCategory.FieldArtillery, "ija_type90_75mm_field", FindSafeSpawnPosition(FactionId.IJA, new Vector3(995f, 0f, 520f), 70f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.FieldArtillery, "ija_type90_75mm_field", FindSafeSpawnPosition(FactionId.IJA, new Vector3(995f, 0f, 640f), 70f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.FieldArtillery, "ija_type94_37mm_at", FindSafeSpawnPosition(FactionId.IJA, new Vector3(750f, 0f, 595f), 70f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.FieldArtillery, "ija_type94_37mm_at", FindSafeSpawnPosition(FactionId.IJA, new Vector3(865f, 0f, 615f), 70f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.FieldArtillery, "ija_type98_20mm_aa", FindSafeSpawnPosition(FactionId.IJA, new Vector3(975f, 0f, 660f), 70f), westFacing);
            SpawnUnitInternal(FactionId.IJA, UnitCategory.Aircraft, "ija_ki27_nate", new Vector3(950f, 195f, 580f), westFacing);
        }

        private void PossessInitialPlayerLeader()
        {
            for (int i = 0; i < _entities.Count; i++)
            {
                IPossessableEntity ent = _entities[i];
                if (ent != null && ent.IsAlive && ent.Faction == PlayerFaction && ent.Category == UnitCategory.InfantrySquad)
                {
                    PossessExistingUnit(ent.RuntimeUnitId);
                    return;
                }
            }

            for (int i = 0; i < _entities.Count; i++)
            {
                IPossessableEntity ent = _entities[i];
                if (ent != null && ent.IsAlive && ent.Faction == PlayerFaction)
                {
                    PossessExistingUnit(ent.RuntimeUnitId);
                    return;
                }
            }
        }

        private void TickAiReinforcementWaves()
        {
            MaintainFactionForceFloor(FactionId.IJA);
            MaintainFactionForceFloor(FactionId.USSR);
        }

        private void MaintainFactionForceFloor(FactionId faction)
        {
            int aliveInfantry = 0;
            int aliveArmor = 0;
            for (int i = 0; i < _entities.Count; i++)
            {
                IPossessableEntity e = _entities[i];
                if (e == null || !e.IsAlive || e.Faction != faction) continue;
                if (e.Category == UnitCategory.InfantrySquad) aliveInfantry++;
                else if (e.Category == UnitCategory.Tank || e.Category == UnitCategory.ArmoredCar) aliveArmor++;
            }

            if (aliveInfantry < 72 && ((faction == FactionId.IJA ? Director.IjaTickets : Director.UssrTickets) > 65))
            {
                string squadId = _nextRuntimeUnitId % 4 == 0
                    ? (faction == FactionId.IJA ? "ija_motorized_rifle_squad" : "ussr_motorized_rifle_squad")
                    : (_nextRuntimeUnitId % 3 == 0
                        ? (faction == FactionId.IJA ? "ija_sniper_at_team" : "ussr_sniper_at_team")
                        : (faction == FactionId.IJA ? "ija_rifle_squad_23rd" : "ussr_rifle_squad_1st"));
                int cost = LookupTicketCost(UnitCategory.InfantrySquad, squadId);
                if (Director.TrySpendTicketAmount(faction, cost))
                {
                    string targetSec = ChooseAiReinforcementSector(faction);
                    Vector3 pos = ComputeTacticalSpawnPosition(faction, UnitCategory.InfantrySquad, targetSec);
                    SpawnUnitInternal(faction, UnitCategory.InfantrySquad, squadId, pos, ComputeSpawnFacing(faction, pos, targetSec));
                }
            }

            if (aliveArmor < 4 && ((faction == FactionId.IJA ? Director.IjaTickets : Director.UssrTickets) > 110))
            {
                string tankId = faction == FactionId.IJA ? "ija_type95_hago" : "ussr_t26_1933";
                int cost = LookupTicketCost(UnitCategory.Tank, tankId);
                if (Director.TrySpendTicketAmount(faction, cost))
                {
                    string targetSec = ChooseAiReinforcementSector(faction);
                    Vector3 pos = ComputeTacticalSpawnPosition(faction, UnitCategory.Tank, targetSec);
                    SpawnUnitInternal(faction, UnitCategory.Tank, tankId, pos, ComputeSpawnFacing(faction, pos, targetSec));
                }
            }
        }

        private string ChooseAiReinforcementSector(FactionId faction)
        {
            if (Director == null || Director.Sectors.Count == 0)
            {
                return BattleDirector.SectorBainTsaganId;
            }
            if (Director.IsProgressiveMode && !string.IsNullOrEmpty(Director.ActiveStageSectorId))
            {
                return Director.ActiveStageSectorId;
            }
            int idx = (_nextRuntimeUnitId + (faction == FactionId.IJA ? 1 : 0)) % Director.Sectors.Count;
            return Director.Sectors[idx].SectorId;
        }

        private void HandleStageAdvanced(int newStageIndex, string newSectorId)
        {
            if (Director == null) return;
            string stageTitle = Director.ActiveStageTitle;
            OnStageAdvancedNotice?.Invoke(newStageIndex, stageTitle);
            OnKillFeedMessage?.Invoke(
                string.Format("★ 阶段推进：{0}（前沿部署与支援火力已解锁）", stageTitle),
                Director.AttackingFaction);
        }

        public void SetAiTargetClaim(int unitId, int targetId)
        {
            int prevTarget;
            if (_aiTargetClaims.TryGetValue(unitId, out prevTarget))
            {
                if (prevTarget == targetId) return;
                if (_aiClaimCountByTarget.TryGetValue(prevTarget, out int c) && c > 0)
                {
                    _aiClaimCountByTarget[prevTarget] = c - 1;
                }
            }
            _aiTargetClaims[unitId] = targetId;
            if (targetId > 0)
            {
                _aiClaimCountByTarget.TryGetValue(targetId, out int cur);
                _aiClaimCountByTarget[targetId] = cur + 1;
            }
        }

        public int GetAiTargetClaimCount(int targetId)
        {
            return targetId > 0 && _aiClaimCountByTarget.TryGetValue(targetId, out int count) ? count : 0;
        }

        public IPossessableEntity FindSpottedHighValueTarget(
            FactionId requesterFaction,
            float minFriendlyClearanceMeters,
            Vector3 searchOrigin,
            float maxRangeMeters = 900f)
        {
            IPossessableEntity best = null;
            float bestScore = float.MinValue;

            for (int i = 0; i < _entities.Count; i++)
            {
                IPossessableEntity cand = _entities[i];
                if (cand == null || !cand.IsAlive || cand.Faction == requesterFaction || cand.EntityTransform == null) continue;
                if (cand.Category == UnitCategory.Aircraft) continue;

                Vector3 pos = cand.EntityTransform.position;
                if (Vector3.Distance(searchOrigin, pos) > maxRangeMeters) continue;

                bool spottedByFriendly = false;
                bool friendlyTooClose = false;
                for (int j = 0; j < _entities.Count; j++)
                {
                    IPossessableEntity ally = _entities[j];
                    if (ally == null || !ally.IsAlive || ally.Faction != requesterFaction || ally.EntityTransform == null) continue;
                    float d = Vector3.Distance(ally.EntityTransform.position, pos);
                    if (d < minFriendlyClearanceMeters)
                    {
                        friendlyTooClose = true;
                        break;
                    }
                    if (d <= 270f)
                    {
                        spottedByFriendly = true;
                    }
                }

                if (friendlyTooClose || !spottedByFriendly) continue;

                float value = 0f;
                if (cand.Category == UnitCategory.Tank) value = 160f;
                else if (cand.Category == UnitCategory.FieldArtillery) value = 145f;
                else if (cand.Category == UnitCategory.ArmoredCar) value = 120f;
                else if (cand.Category == UnitCategory.InfantrySquad)
                {
                    value = (cand is SoldierController sc && (sc.RequiresDeployment || sc.IsSquadLeader)) ? 95f : 55f;
                }

                float score = value - Vector3.Distance(searchOrigin, pos) * 0.08f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cand;
                }
            }

            return best;
        }

        public Vector3 FindSafeSpawnPosition(FactionId faction, Vector3 desiredPos, float minEnemyDist = 85f)
        {
            float rearSign = faction == FactionId.IJA ? 1f : -1f;
            Vector3 candidate = desiredPos;

            for (int attempt = 0; attempt < 6; attempt++)
            {
                candidate.x = Mathf.Clamp(candidate.x, 45f, 1155f);
                candidate.z = Mathf.Clamp(candidate.z, 45f, 1155f);

                if (NavGrid != null && !NavGrid.IsWalkableWorld(candidate.x, candidate.z))
                {
                    if (NavGrid.FindNearestWalkable(candidate.x, candidate.z, out float wx, out float wz, 14))
                    {
                        candidate.x = wx;
                        candidate.z = wz;
                    }
                }

                candidate.y = SampleTerrainHeight(candidate.x, candidate.z);

                bool inDeepWater = CurrentMapType == BattleMapType.KhalkhinGolSteppe && TerrainHeightSampler != null && candidate.y < 11.4f - 1.1f;
                bool insideWall = CombatAim.IsInsideStaticWall(candidate + Vector3.up * 1.1f, 2.2f, out _);
                bool enemyTooClose = false;
                for (int i = 0; i < _entities.Count; i++)
                {
                    IPossessableEntity e = _entities[i];
                    if (e == null || !e.IsAlive || e.Faction == faction || e.EntityTransform == null) continue;
                    if (e.Category == UnitCategory.Aircraft) continue;
                    if (Vector3.Distance(e.EntityTransform.position, candidate) < minEnemyDist)
                    {
                        enemyTooClose = true;
                        break;
                    }
                }

                if (!inDeepWater && !insideWall && !enemyTooClose)
                {
                    return candidate;
                }

                candidate += new Vector3(rearSign * 38f, 0f, ((attempt % 2 == 0) ? 1f : -1f) * 24f);
            }

            return candidate;
        }

        public void NotifyKillFeedPublic(string message, FactionId faction)
        {
            OnKillFeedMessage?.Invoke(message, faction);
        }

        public bool BuildEngineerEmplacement(SoldierController builder, int kind)
        {
            if (builder == null || !builder.IsAlive || !builder.CanBuildEmplacements || builder.OwningSquad == null)
            {
                return false;
            }
            if (builder.OwningSquad.EmplacementsRemaining <= 0)
            {
                NotifyKillFeedPublic("工兵营阵地补给已用尽！", builder.Faction);
                return false;
            }

            Vector3 buildPos = builder.transform.position + builder.transform.forward * 4.2f;
            buildPos.y = SampleTerrainHeight(buildPos.x, buildPos.z);
            Quaternion facing = builder.transform.rotation;

            builder.OwningSquad.EmplacementsRemaining--;

            if (kind == 0)
            {
                string atId = builder.Faction == FactionId.IJA ? "ija_type94_37mm_at" : "ussr_m1937_45mm_at";
                SpawnUnitInternal(builder.Faction, UnitCategory.FieldArtillery, atId, buildPos, facing);
                NotifyKillFeedPublic("工兵架设完成：反坦克炮阵地！", builder.Faction);
            }
            else if (kind == 1)
            {
                string aaId = builder.Faction == FactionId.IJA ? "ija_type98_20mm_aa" : "ussr_61k_37mm_aa";
                SpawnUnitInternal(builder.Faction, UnitCategory.FieldArtillery, aaId, buildPos, facing);
                NotifyKillFeedPublic("工兵架设完成：防空炮阵地！", builder.Faction);
            }
            else
            {
                string hmgSquadId = builder.Faction == FactionId.IJA ? "ija_hmg_section" : "ussr_maxim_section";
                IPossessableEntity spawned = SpawnUnitInternal(builder.Faction, UnitCategory.InfantrySquad, hmgSquadId, buildPos, facing);
                if (spawned is SoldierController gunner)
                {
                    gunner.SetWeaponDeployed(true);
                }
                NotifyKillFeedPublic("工兵架设完成：重机枪阵地！", builder.Faction);
            }

            if (NomonhanAudioManager.Instance != null)
            {
                NomonhanAudioManager.Instance.PlayHitConfirm2D(true);
            }
            return true;
        }

        private IPossessableEntity SpawnUnitInternal(
            FactionId faction,
            UnitCategory category,
            string definitionId,
            Vector3 worldPos,
            Quaternion facing)
        {
            if (category != UnitCategory.Aircraft && TerrainHeightSampler != null)
            {
                worldPos.y = TerrainHeightSampler(worldPos);
            }

            switch (category)
            {
                case UnitCategory.InfantrySquad:
                {
                    SquadLoadoutDefinition squadDef = ResolveSquadDefinition(faction, definitionId);
                    GameObject squadGo = new GameObject(string.Format("Squad_{0}_{1}", faction, _nextSquadRuntimeId));
                    squadGo.transform.SetParent(_unitsContainer, false);
                    squadGo.transform.position = worldPos;
                    SquadController squad = squadGo.AddComponent<SquadController>();
                    SoldierController leader = squad.SpawnSquadMembers(
                        _nextSquadRuntimeId++,
                        faction,
                        squadDef,
                        Database,
                        worldPos,
                        facing,
                        this);
                    _squads.Add(squad);

                    if (squadDef != null && !string.IsNullOrEmpty(squadDef.Id) && squadDef.Id.Contains("motorized"))
                    {
                        float rearSign = faction == FactionId.IJA ? 1f : -1f;
                        Vector3 frontlineTarget = worldPos + new Vector3(-rearSign * 110f, 0f, 0f);
                        if (Director != null && Director.ActiveStageSector != null)
                        {
                            Vector3 secCenter = GameplayHierarchyUtil.ToUnityVector3(Director.ActiveStageSector.Center);
                            frontlineTarget = secCenter + new Vector3(rearSign * 55f, 0f, ((_nextSquadRuntimeId % 3) - 1) * 22f);
                        }
                        string truckId = faction == FactionId.IJA ? "ija_type94_truck" : "ussr_zis5_truck";
                        GameObject truckGo = BuildEntityVisualObject(truckId, faction, string.Format("{0}_{1}", truckId, _nextSquadRuntimeId));
                        truckGo.transform.SetParent(_unitsContainer, false);
                        truckGo.transform.position = worldPos;
                        truckGo.transform.rotation = facing;
                        TransportTruckController truck = truckGo.AddComponent<TransportTruckController>();
                        truck.Initialize(faction, squad, frontlineTarget);
                    }

                    return leader;
                }

                case UnitCategory.Tank:
                case UnitCategory.ArmoredCar:
                {
                    VehicleDefinition vehDef = ResolveVehicleDefinition(faction, category, definitionId);
                    string id = vehDef != null ? vehDef.Id : definitionId;
                    int unitId = AllocateRuntimeUnitId();
                    GameObject go = BuildEntityVisualObject(id, faction, string.Format("{0}_{1}", id, unitId));
                    go.transform.SetParent(_unitsContainer, true);
                    go.transform.position = worldPos;
                    go.transform.rotation = facing;

                    MultiCrewGroundVehicle ctrl = go.GetComponent<MultiCrewGroundVehicle>();
                    if (ctrl == null) ctrl = go.AddComponent<MultiCrewGroundVehicle>();
                    ctrl.Configure(unitId, faction, vehDef, Database);
                    RegisterSpawnedEntity(ctrl);
                    return ctrl;
                }

                case UnitCategory.FieldArtillery:
                {
                    ArtilleryDefinition artDef = ResolveArtilleryDefinition(faction, definitionId);
                    string id = artDef != null ? artDef.Id : definitionId;
                    int unitId = AllocateRuntimeUnitId();
                    GameObject go = BuildEntityVisualObject(id, faction, string.Format("{0}_{1}", id, unitId));
                    go.transform.SetParent(_unitsContainer, true);
                    go.transform.position = worldPos;
                    go.transform.rotation = facing;

                    FieldArtilleryController ctrl = go.GetComponent<FieldArtilleryController>();
                    if (ctrl == null) ctrl = go.AddComponent<FieldArtilleryController>();
                    ctrl.Configure(unitId, faction, artDef, Database);
                    RegisterSpawnedEntity(ctrl);
                    return ctrl;
                }

                case UnitCategory.Aircraft:
                {
                    AircraftDefinition airDef = ResolveAircraftDefinition(faction, definitionId);
                    string id = airDef != null ? airDef.Id : definitionId;
                    int unitId = AllocateRuntimeUnitId();
                    Vector3 airPos = new Vector3(worldPos.x, Mathf.Max(worldPos.y, 185f), worldPos.z);
                    GameObject go = BuildEntityVisualObject(id, faction, string.Format("{0}_{1}", id, unitId));
                    go.transform.SetParent(_unitsContainer, true);
                    go.transform.position = airPos;
                    go.transform.rotation = facing;

                    FighterAircraftController ctrl = go.GetComponent<FighterAircraftController>();
                    if (ctrl == null) ctrl = go.AddComponent<FighterAircraftController>();
                    ctrl.Configure(unitId, faction, airDef, Database);
                    RegisterSpawnedEntity(ctrl);
                    return ctrl;
                }
            }

            return null;
        }

        private void SyncPossessionRecords()
        {
            if (Possession == null)
            {
                return;
            }

            for (int i = 0; i < _entities.Count; i++)
            {
                IPossessableEntity e = _entities[i];
                if (e == null) continue;
                RuntimeUnitRecord rec = Possession.GetUnit(e.RuntimeUnitId);
                if (rec != null)
                {
                    rec.Health = e.IsAlive ? e.Health : 0f;
                    if (e.EntityTransform != null)
                    {
                        rec.Position = GameplayHierarchyUtil.ToCoreVec3(e.EntityTransform.position);
                    }
                }
            }
        }

        private int LookupTicketCost(UnitCategory category, string definitionId)
        {
            if (Database != null && !string.IsNullOrEmpty(definitionId))
            {
                if (category == UnitCategory.InfantrySquad && Database.Squads.TryGetValue(definitionId, out SquadLoadoutDefinition sq))
                    return sq.TicketCost;
                if ((category == UnitCategory.Tank || category == UnitCategory.ArmoredCar) && Database.Vehicles.TryGetValue(definitionId, out VehicleDefinition veh))
                    return veh.TicketCost;
                if (category == UnitCategory.FieldArtillery && Database.Artillery.TryGetValue(definitionId, out ArtilleryDefinition art))
                    return art.TicketCost;
                if (category == UnitCategory.Aircraft && Database.Aircraft.TryGetValue(definitionId, out AircraftDefinition air))
                    return air.TicketCost;
            }
            return BattleDirector.GetCategoryTicketCost(category);
        }

        public const string HomeBaseSectorId = "sector_home_base";

        private Vector3 ComputeTacticalSpawnPosition(FactionId faction, UnitCategory category, string sectorId)
        {
            if (category == UnitCategory.Aircraft)
            {
                return faction == FactionId.IJA
                    ? new Vector3(940f, 185f, 580f)
                    : new Vector3(260f, 185f, 600f);
            }

            if (string.Equals(sectorId, HomeBaseSectorId, StringComparison.Ordinal))
            {
                float homeJitterZ = ((_nextRuntimeUnitId % 7) - 3) * 14f;
                Vector3 homePos = faction == FactionId.IJA
                    ? new Vector3(1010f, 0f, (CurrentMapType == BattleMapType.HailarUrban ? 580f : 540f) + homeJitterZ)
                    : new Vector3(175f, 0f, (CurrentMapType == BattleMapType.HailarUrban ? 580f : 595f) + homeJitterZ);
                return FindSafeSpawnPosition(faction, homePos, 75f);
            }

            CaptureSectorState sector = Director != null ? Director.GetSector(sectorId) : null;
            if (sector != null)
            {
                Vector3 c = GameplayHierarchyUtil.ToUnityVector3(sector.Center);
                float rearSign = faction == FactionId.IJA ? 1f : -1f;
                float standoff = sector.Owner == faction
                    ? 34f
                    : (sector.Owner == FactionId.Neutral ? 200f : 240f);
                float lateralZ = ((_nextRuntimeUnitId % 5) - 2) * 8f;
                Vector3 tacticalPos = c + new Vector3(rearSign * standoff, 0f, lateralZ);

                // Keep ground spawns safely outside the Khalkhin Gol river channel (X ~ 340..420)
                if (CurrentMapType == BattleMapType.KhalkhinGolSteppe && tacticalPos.x > 332f && tacticalPos.x < 428f)
                {
                    tacticalPos.x = faction == FactionId.IJA ? 436f : 324f;
                }
                tacticalPos.x = Mathf.Clamp(tacticalPos.x, 45f, 1155f);
                tacticalPos.z = Mathf.Clamp(tacticalPos.z, 45f, 1155f);
                return FindSafeSpawnPosition(faction, tacticalPos, sector.Owner == faction ? 45f : 85f);
            }

            // Friendly forward staging line
            float jitterZ = ((_nextRuntimeUnitId % 7) - 3) * 14f;
            Vector3 fallbackPos = faction == FactionId.IJA
                ? new Vector3(895f, 0f, 550f + jitterZ)
                : new Vector3(305f, 0f, 600f + jitterZ);
            return FindSafeSpawnPosition(faction, fallbackPos, 85f);
        }

        private Quaternion ComputeSpawnFacing(FactionId faction, Vector3 spawnPos, string sectorId = null)
        {
            Vector3 targetPt = new Vector3(600f, spawnPos.y, 630f);
            CaptureSectorState sector = Director != null && !string.IsNullOrEmpty(sectorId)
                ? Director.GetSector(sectorId)
                : null;
            if (sector != null)
            {
                targetPt = GameplayHierarchyUtil.ToUnityVector3(sector.Center);
            }

            Vector3 toTarget = targetPt - spawnPos;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 1f)
            {
                return Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            }
            return faction == FactionId.IJA ? Quaternion.Euler(0f, -90f, 0f) : Quaternion.Euler(0f, 90f, 0f);
        }

        private SquadLoadoutDefinition ResolveSquadDefinition(FactionId faction, string id)
        {
            if (Database != null)
            {
                if (!string.IsNullOrEmpty(id) && Database.Squads.TryGetValue(id, out SquadLoadoutDefinition found))
                    return found;
                string fallbackId = faction == FactionId.IJA ? "ija_rifle_squad_23rd" : "ussr_rifle_squad_1st";
                if (Database.Squads.TryGetValue(fallbackId, out found))
                    return found;
            }
            return null;
        }

        private VehicleDefinition ResolveVehicleDefinition(FactionId faction, UnitCategory category, string id)
        {
            if (Database != null)
            {
                if (!string.IsNullOrEmpty(id) && Database.Vehicles.TryGetValue(id, out VehicleDefinition found))
                    return found;
                string fallbackId = category == UnitCategory.ArmoredCar
                    ? "ussr_ba10_ac"
                    : (faction == FactionId.IJA ? "ija_type97_chiha" : "ussr_bt7_1937");
                if (Database.Vehicles.TryGetValue(fallbackId, out found))
                    return found;
            }
            return null;
        }

        private ArtilleryDefinition ResolveArtilleryDefinition(FactionId faction, string id)
        {
            if (Database != null)
            {
                if (!string.IsNullOrEmpty(id) && Database.Artillery.TryGetValue(id, out ArtilleryDefinition found))
                    return found;
                string fallbackId = faction == FactionId.IJA ? "ija_type94_37mm_at" : "ussr_m1937_45mm_at";
                if (Database.Artillery.TryGetValue(fallbackId, out found))
                    return found;
            }
            return null;
        }

        private AircraftDefinition ResolveAircraftDefinition(FactionId faction, string id)
        {
            if (Database != null)
            {
                if (!string.IsNullOrEmpty(id) && Database.Aircraft.TryGetValue(id, out AircraftDefinition found))
                    return found;
                string fallbackId = faction == FactionId.IJA ? "ija_ki27_nate" : "ussr_i16_type10";
                if (Database.Aircraft.TryGetValue(fallbackId, out found))
                    return found;
            }
            return null;
        }

        private static List<CaptureSectorState> BuildSectorsForMap(HistoricalDatabase db, BattleMapType mapType)
        {
            if (mapType == BattleMapType.HailarUrban)
            {
                return new List<CaptureSectorState>
                {
                    new CaptureSectorState
                    {
                        SectorId = "sector_urban_station",
                        DisplayName = "外城火车站 (Outer Rail Station)",
                        Center = new Vec3(370f, 19.5f, 560f),
                        RadiusMeters = 68f,
                        Owner = FactionId.Neutral,
                        ControlValue = 0f
                    },
                    new CaptureSectorState
                    {
                        SectorId = "sector_urban_plaza",
                        DisplayName = "中央市政广场 (Central Plaza)",
                        Center = new Vec3(610f, 26.5f, 650f),
                        RadiusMeters = 74f,
                        Owner = FactionId.Neutral,
                        ControlValue = 0f
                    },
                    new CaptureSectorState
                    {
                        SectorId = "sector_urban_fortress",
                        DisplayName = "海拉尔要塞主堡 (Hailar Fortress)",
                        Center = new Vec3(885f, 50.0f, 580f),
                        RadiusMeters = 80f,
                        Owner = FactionId.Neutral,
                        ControlValue = 0f
                    }
                };
            }
            return BuildSectorsFromDatabase(db);
        }

        private static List<CaptureSectorState> BuildSectorsFromDatabase(HistoricalDatabase db)
        {
            var list = new List<CaptureSectorState>();
            if (db == null || db.Sectors.Count == 0)
            {
                return list;
            }

            string[] orderedIds =
            {
                BattleDirector.SectorKhalkhinFordId,
                BattleDirector.SectorBainTsaganId,
                BattleDirector.SectorNomonhanDunesId
            };

            for (int i = 0; i < orderedIds.Length; i++)
            {
                if (db.Sectors.TryGetValue(orderedIds[i], out SectorDefinition s))
                {
                    list.Add(new CaptureSectorState
                    {
                        SectorId = s.Id,
                        DisplayName = s.Name,
                        Center = new Vec3(s.CenterX, s.CenterY, s.CenterZ),
                        RadiusMeters = s.Radius,
                        Owner = FactionId.Neutral,
                        ControlValue = 0f
                    });
                }
            }

            return list;
        }

        private static string ResolveNomonhanDataDirectory(string overrideDir)
        {
            if (!string.IsNullOrEmpty(overrideDir) && Directory.Exists(overrideDir))
            {
                return overrideDir;
            }

            string streaming = Path.Combine(Application.streamingAssetsPath ?? string.Empty, "NomonhanData");
            if (Directory.Exists(streaming))
            {
                return streaming;
            }

            string relative = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Nomonhan1939", "Assets", "StreamingAssets", "NomonhanData"));
            if (Directory.Exists(relative))
            {
                return relative;
            }

            string expRelative = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "experiments", "T-010-nomonhan-demo", "Nomonhan1939", "Assets", "StreamingAssets", "NomonhanData"));
            if (Directory.Exists(expRelative))
            {
                return expRelative;
            }

            return streaming;
        }

        private static GameObject BuildFallbackArticulatedVisual(string definitionId, FactionId faction, string name)
        {
            GameObject root = new GameObject(name);
            Color baseColor = faction == FactionId.IJA
                ? new Color(0.66f, 0.56f, 0.34f)
                : new Color(0.28f, 0.36f, 0.22f);
            Material mat = GameplayHierarchyUtil.CreateColoredMaterial(baseColor);

            string idLower = (definitionId ?? string.Empty).ToLowerInvariant();
            bool isAircraft = idLower.Contains("ki27") || idLower.Contains("i16");
            bool isArtillery = idLower.Contains("_at") || idLower.Contains("_field") || idLower.Contains("f22");
            bool isVehicle = idLower.Contains("hago") || idLower.Contains("chiha") || idLower.Contains("bt7") || idLower.Contains("t26") || idLower.Contains("ba10");

            if (isAircraft)
            {
                CreateVisualPart(PrimitiveType.Capsule, "Hull", root.transform, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(1.1f, 3.2f, 1.1f), mat);
                CreateVisualPart(PrimitiveType.Cube, "MainWing", root.transform, new Vector3(0f, -0.1f, 0.3f), Vector3.zero, new Vector3(8.6f, 0.14f, 1.6f), mat);
                GameObject prop = new GameObject("PropellerPivot");
                prop.transform.SetParent(root.transform, false);
                prop.transform.localPosition = new Vector3(0f, 0f, 3.3f);
                CreateVisualPart(PrimitiveType.Cube, "PropBlade", prop.transform, Vector3.zero, Vector3.zero, new Vector3(2.2f, 0.16f, 0.08f), mat);

                GameObject pylons = new GameObject("BombPylons");
                pylons.transform.SetParent(root.transform, false);
                pylons.transform.localPosition = new Vector3(0f, -0.55f, 0.2f);
                for (int b = 0; b < 4; b++)
                {
                    float bx = (b - 1.5f) * 0.75f;
                    CreateVisualPart(PrimitiveType.Capsule, "Bomb_" + b, pylons.transform, new Vector3(bx, 0f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.22f, 0.45f, 0.22f), mat);
                }
                return root;
            }

            if (isVehicle || isArtillery)
            {
                CreateVisualPart(PrimitiveType.Cube, "Hull", root.transform, new Vector3(0f, 0.65f, 0f), Vector3.zero, isArtillery ? new Vector3(1.6f, 0.5f, 2.2f) : new Vector3(2.1f, 0.95f, 4.4f), mat);
                CreateVisualPart(PrimitiveType.Cube, "LeftTrack", root.transform, new Vector3(-0.95f, 0.42f, 0f), Vector3.zero, new Vector3(0.35f, 0.65f, 4.2f), mat);
                CreateVisualPart(PrimitiveType.Cube, "RightTrack", root.transform, new Vector3(0.95f, 0.42f, 0f), Vector3.zero, new Vector3(0.35f, 0.65f, 4.2f), mat);
                GameObject wheels = new GameObject("WheelsRoot");
                wheels.transform.SetParent(root.transform, false);

                GameObject turret = new GameObject("TurretPivot");
                turret.transform.SetParent(root.transform, false);
                turret.transform.localPosition = new Vector3(0f, isArtillery ? 0.95f : 1.35f, 0.1f);
                CreateVisualPart(PrimitiveType.Cube, "TurretBox", turret.transform, Vector3.zero, Vector3.zero, isArtillery ? new Vector3(1.4f, 0.85f, 0.25f) : new Vector3(1.45f, 0.65f, 1.75f), mat);

                GameObject hatch = new GameObject("CommanderHatch");
                hatch.transform.SetParent(turret.transform, false);
                hatch.transform.localPosition = new Vector3(-0.25f, 0.45f, -0.2f);

                GameObject barrelPivot = new GameObject("GunBarrelPivot");
                barrelPivot.transform.SetParent(turret.transform, false);
                barrelPivot.transform.localPosition = new Vector3(0f, 0.05f, isArtillery ? 0.15f : 0.85f);
                CreateVisualPart(PrimitiveType.Cylinder, "BarrelMesh", barrelPivot.transform, new Vector3(0f, 0f, 1.1f), new Vector3(90f, 0f, 0f), new Vector3(0.14f, 1.1f, 0.14f), mat);

                GameObject muzzle = new GameObject("MuzzlePoint");
                muzzle.transform.SetParent(barrelPivot.transform, false);
                muzzle.transform.localPosition = new Vector3(0f, 0f, 2.25f);
                return root;
            }

            // Soldier fallback hierarchy
            GameObject bodyRoot = new GameObject("SoldierVisualRoot");
            bodyRoot.transform.SetParent(root.transform, false);
            CreateVisualPart(PrimitiveType.Capsule, "Torso", bodyRoot.transform, new Vector3(0f, 0.9f, 0f), Vector3.zero, new Vector3(0.52f, 0.85f, 0.38f), mat);
            CreateVisualPart(PrimitiveType.Cube, "Rifle", bodyRoot.transform, new Vector3(0.22f, 1.15f, 0.38f), Vector3.zero, new Vector3(0.08f, 0.10f, 0.85f), mat);
            GameObject soldierMuzzle = new GameObject("MuzzlePoint");
            soldierMuzzle.transform.SetParent(bodyRoot.transform, false);
            soldierMuzzle.transform.localPosition = new Vector3(0.22f, 1.15f, 0.85f);
            return root;
        }

        private static GameObject CreateVisualPart(
            PrimitiveType primitive,
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Material sharedMat)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            Collider col = part.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localEulerAngles = localEuler;
            part.transform.localScale = localScale;
            Renderer rend = part.GetComponent<Renderer>();
            if (rend != null && sharedMat != null)
            {
                rend.sharedMaterial = sharedMat;
            }
            return part;
        }
    }
}
