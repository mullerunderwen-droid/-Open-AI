using System.Collections.Generic;
using Nomonhan.Core;
using Nomonhan.Data;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public sealed class FieldArtilleryController : MonoBehaviour, IPossessableEntity
    {
        private ArtilleryDefinition _definition;
        private VehicleDamageController _damage;
        private readonly List<ShellDefinition> _shells = new List<ShellDefinition>(4);
        private int _selectedShellIndex;

        private float _reloadTimer;
        private float _traverseOffsetDeg;
        private float _elevationDeg;
        private bool _indirectFireMode;
        private float _indirectTargetRangeMeters = 450f;

        private float _aiScanTimer;
        private IPossessableEntity _aiDirectTarget;

        public Transform TurretPivot { get; private set; }
        public Transform GunBarrelPivot { get; private set; }
        public Transform MuzzlePoint { get; private set; }

        public int RuntimeUnitId { get; private set; }
        public FactionId Faction { get; private set; }
        public UnitCategory Category => UnitCategory.FieldArtillery;
        public string DefinitionId { get; private set; } = string.Empty;
        public string DisplayName { get; private set; } = "Field Artillery";
        public float Health => _damage != null ? _damage.Health : 0f;
        public float MaxHealth => _damage != null ? _damage.MaxHealth : 140f;
        public float SuppressionLevel { get; private set; }
        public bool IsAlive => _damage != null && _damage.IsAlive;
        public bool IsPlayerControlled { get; private set; }
        public int? SquadId => null;
        public Transform EntityTransform => transform;

        public CrewSeatRole ActiveSeat { get; private set; } = CrewSeatRole.Commander;
        public SquadOrderType ActiveSquadOrder => SquadOrderType.HoldPosition;
        public int SquadAliveCount => IsAlive ? 4 : 0;

        public ShellDefinition CurrentShell =>
            (_shells.Count > 0 && _selectedShellIndex >= 0 && _selectedShellIndex < _shells.Count)
                ? _shells[_selectedShellIndex]
                : null;

        public string ActiveWeaponOrShellName => CurrentShell != null ? CurrentShell.Name : "Artillery Shell";
        public AmmoShellType ActiveShellType => CurrentShell != null
            ? GameplayHierarchyUtil.ParseShellType(CurrentShell.ShellType)
            : AmmoShellType.HE;
        public int CurrentAmmo { get; private set; } = 36;
        public int MaxAmmo => 36;
        public int BombsRemaining => 0;
        public bool IsReloading => _reloadTimer > 0f;
        public float ReloadProgress01
        {
            get
            {
                float reloadSec = GetReloadDurationSec();
                if (_reloadTimer <= 0f || reloadSec <= 0.01f)
                {
                    return 1f;
                }
                return Mathf.Clamp01(1f - (_reloadTimer / reloadSec));
            }
        }
        public float SpeedKmh => 0f;
        public float AltitudeMeters => transform.position.y;
        public float TurretYawDeg => _traverseOffsetDeg;
        public float GunPitchDeg => _elevationDeg;
        public float IndirectRangeOrElevation => _indirectFireMode ? _indirectTargetRangeMeters : _elevationDeg;
        public bool IsIndirectFireMode => _indirectFireMode;
        public bool IsEngineDamaged => false;
        public bool IsMobilityDamaged => false;
        public bool IsTurretDamaged => _damage != null && _damage.IsTurretJammed;
        public bool SupportsIndirectFire => _definition != null && _definition.SupportsIndirectFire;

        public void Configure(
            int runtimeUnitId,
            FactionId faction,
            ArtilleryDefinition def,
            HistoricalDatabase db)
        {
            RuntimeUnitId = runtimeUnitId;
            Faction = faction;
            _definition = def;
            DefinitionId = def != null ? def.Id : "artillery";
            DisplayName = def != null ? def.Name : "Field Artillery";

            TurretPivot = GameplayHierarchyUtil.FindChildRecursive(transform, "TurretPivot");
            GunBarrelPivot = GameplayHierarchyUtil.FindChildRecursive(transform, "GunBarrelPivot");
            MuzzlePoint = GameplayHierarchyUtil.FindChildRecursive(transform, "MuzzlePoint");

            _shells.Clear();
            if (def != null && db != null && def.CompatibleShellIds != null)
            {
                for (int i = 0; i < def.CompatibleShellIds.Count; i++)
                {
                    ShellDefinition sDef;
                    if (db.Shells.TryGetValue(def.CompatibleShellIds[i], out sDef))
                    {
                        _shells.Add(sDef);
                    }
                }
            }

            BoxCollider col = GetComponent<BoxCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<BoxCollider>();
                col.size = new Vector3(1.9f, 1.55f, 3.2f);
                col.center = new Vector3(0f, 0.8f, 0f);
            }

            _damage = GetComponent<VehicleDamageController>();
            if (_damage == null)
            {
                _damage = gameObject.AddComponent<VehicleDamageController>();
            }
            _damage.ConfigureForArtillery(def, faction, TurretPivot, 150f);
            _damage.OnVehicleDestroyed -= HandleDestroyed;
            _damage.OnVehicleDestroyed += HandleDestroyed;

            ActiveSeat = CrewSeatRole.Commander;
            CurrentAmmo = MaxAmmo;
            _indirectFireMode = false;
            _elevationDeg = 2f;
        }

        public void OnPossessedByPlayer(Camera cam)
        {
            IsPlayerControlled = true;
            ActiveSeat = CrewSeatRole.Commander;
        }

        public void OnReleasedToAI()
        {
            IsPlayerControlled = false;
        }

        public void SwitchSeat(CrewSeatRole seat)
        {
            if (seat == CrewSeatRole.Gunner || seat == CrewSeatRole.Commander)
            {
                ActiveSeat = seat;
            }
        }

        public void CycleShellType()
        {
            if (_shells.Count <= 1)
            {
                return;
            }
            _selectedShellIndex = (_selectedShellIndex + 1) % _shells.Count;
            _reloadTimer = GetReloadDurationSec() * 0.6f;
        }

        public bool ToggleFireMode()
        {
            if (!SupportsIndirectFire)
            {
                _indirectFireMode = false;
                return false;
            }

            _indirectFireMode = !_indirectFireMode;
            if (_indirectFireMode)
            {
                SelectShellByType(AmmoShellType.HE);
                SyncElevationToIndirectRange();
            }
            return _indirectFireMode;
        }

        public void ApplySuppression(float delta)
        {
            SuppressionLevel = 0f;
        }

        public void ApplyDirectDamage(float amount, Vector3 worldHitPoint, FactionId attackerFaction)
        {
            if (_damage != null && attackerFaction != Faction)
            {
                _damage.ApplyRawDamage(amount, attackerFaction);
            }
        }

        private void Update()
        {
            if (!IsAlive)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_reloadTimer > 0f)
            {
                _reloadTimer = Mathf.Max(0f, _reloadTimer - dt);
            }
            SuppressionLevel = Mathf.Max(0f, SuppressionLevel - 0.30f * dt);

            if (IsPlayerControlled)
            {
                if (!NomonhanBattleManager.IsGameplayInputBlocked)
                {
                    TickPlayerControl(dt);
                }
            }
            else
            {
                TickAiControl(dt);
            }

            ApplyPivots();
            SnapToGround();
        }

        private const KeyCode KeySeatGunnerF2 = (KeyCode)283;
        private const KeyCode KeySeatCommanderF3 = (KeyCode)284;

        private void TickPlayerControl(float dt)
        {
            if (Input.GetKeyDown(KeySeatGunnerF2))
            {
                SwitchSeat(CrewSeatRole.Gunner);
            }
            else if (Input.GetKeyDown(KeySeatCommanderF3))
            {
                SwitchSeat(CrewSeatRole.Commander);
            }

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                CycleShellType();
            }

            if (Input.GetKeyDown(KeyCode.V))
            {
                ToggleFireMode();
            }

            // Crew trail-shifting with A / D allows re-laying the carriage beyond its fine traverse arc
            float carriageTurn = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            if (Mathf.Abs(carriageTurn) > 0.01f)
            {
                transform.Rotate(0f, carriageTurn * 16f * dt, 0f, Space.Self);
            }

            float halfArc = (_definition != null && _definition.TraverseRangeDeg > 5f ? _definition.TraverseRangeDeg : 55f) * 0.5f;
            float minElev = _definition != null ? _definition.ElevationMinDeg : -8f;
            float maxElev = _definition != null ? _definition.ElevationMaxDeg : 40f;

            if (ActiveSeat == CrewSeatRole.Gunner || ActiveSeat == CrewSeatRole.Commander)
            {
                float mouseX = Input.GetAxis("Mouse X") * 1.4f;
                _traverseOffsetDeg = Mathf.Clamp(_traverseOffsetDeg + mouseX, -halfArc, halfArc);

                if (_indirectFireMode)
                {
                    float rangeDelta = Input.GetAxis("Mouse ScrollWheel") * 400f;
                    if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) rangeDelta += 95f * dt;
                    if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) rangeDelta -= 95f * dt;

                    _indirectTargetRangeMeters = Mathf.Clamp(_indirectTargetRangeMeters + rangeDelta, 150f, 1150f);
                    SyncElevationToIndirectRange();
                }
                else
                {
                    float mouseY = Input.GetAxis("Mouse Y") * 1.3f;
                    _elevationDeg = Mathf.Clamp(_elevationDeg + mouseY, minElev, maxElev);
                }

                if (Input.GetMouseButtonDown(0))
                {
                    TryFireGun();
                }
            }
        }

        private float _indirectScanTimer;
        private IPossessableEntity _indirectSpotted;
        private void TickAiControl(float dt)
        {
            _aiScanTimer -= dt;
            if (_aiScanTimer <= 0f)
            {
                _aiScanTimer = 0.85f + (RuntimeUnitId % 4) * 0.15f;
                _aiDirectTarget = ScanDirectArmorOrInfantryTarget();
            }

            float halfArc = (_definition != null && _definition.TraverseRangeDeg > 5f ? _definition.TraverseRangeDeg : 55f) * 0.5f;
            float minElev = _definition != null ? _definition.ElevationMinDeg : -8f;
            float maxElev = _definition != null ? _definition.ElevationMaxDeg : 40f;

            if (_aiDirectTarget != null && _aiDirectTarget.IsAlive && _aiDirectTarget.EntityTransform != null)
            {
                _indirectFireMode = false;
                bool armored = _aiDirectTarget.Category == UnitCategory.Tank || _aiDirectTarget.Category == UnitCategory.ArmoredCar;
                SelectShellByType(armored ? AmmoShellType.AP : AmmoShellType.HE);

                Vector3 targetPos = _aiDirectTarget.EntityTransform.position + Vector3.up * 1.0f;
                Vector3 toTarget = targetPos - GetMuzzleWorldPosition();
                float dist = toTarget.magnitude;

                Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z);
                if (flatDir.sqrMagnitude > 0.01f)
                {
                    float worldAngleDiff = Vector3.SignedAngle(transform.forward, flatDir.normalized, Vector3.up);
                    if (Mathf.Abs(worldAngleDiff) > halfArc)
                    {
                        transform.Rotate(0f, Mathf.Sign(worldAngleDiff) * 14f * dt, 0f);
                    }
                    _traverseOffsetDeg = Mathf.MoveTowards(_traverseOffsetDeg, Mathf.Clamp(worldAngleDiff, -halfArc, halfArc), 18f * dt);
                }

                float v0 = CurrentShell != null && CurrentShell.MuzzleVelocityMs > 50f ? CurrentShell.MuzzleVelocityMs : 680f;
                float tof = dist / v0;
                float drop = 0.5f * 9.81f * tof * tof;
                float reqPitch = Mathf.Atan2(toTarget.y + drop, Mathf.Max(1f, flatDir.magnitude)) * Mathf.Rad2Deg;
                _elevationDeg = Mathf.MoveTowards(_elevationDeg, Mathf.Clamp(reqPitch, minElev, maxElev), 16f * dt);

                if (Mathf.Abs(_elevationDeg - reqPitch) < 2.5f && dist < 950f)
                {
                    TryFireGun();
                }
            }
            else if (SupportsIndirectFire && NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.Director != null)
            {
                var battle = NomonhanBattleManager.Instance;
                _indirectScanTimer -= dt;
                IPossessableEntity spotted = _indirectSpotted;
                if (_indirectScanTimer <= 0f)
                {
                    _indirectScanTimer = 1.8f + RuntimeUnitId % 4 * 0.2f;
                    spotted = battle.FindSpottedHighValueTarget(Faction, 28f, transform.position, 1100f);
                    if (spotted != null && Vector3.Distance(transform.position, spotted.EntityTransform.position) < 180f)
                    {
                        spotted = null;
                    }
                    _indirectSpotted = spotted;
                }
                if (spotted != null && spotted.IsAlive)
                {
                    _indirectFireMode = true; SelectShellByType(AmmoShellType.HE);
                    Vector3 delta = spotted.EntityTransform.position - GetMuzzleWorldPosition();
                    Vector3 flat = new Vector3(delta.x, 0f, delta.z);
                    Quaternion face = Quaternion.LookRotation(flat.normalized);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, face, 20f * dt);
                    _traverseOffsetDeg = 0f;
                    // Solve the low arc with target height, rather than shelling an empty flag.
                    float speed = 145f, x = flat.magnitude;
                    float discriminant = speed * speed * speed * speed - 9.81f * (9.81f * x * x + 2f * delta.y * speed * speed);
                    if (discriminant >= 0f)
                    {
                        _elevationDeg = Mathf.Atan((speed * speed - Mathf.Sqrt(discriminant)) / (9.81f * x)) * Mathf.Rad2Deg;
                        _indirectTargetRangeMeters = x;
                        if (_elevationDeg >= minElev && _elevationDeg <= maxElev && Quaternion.Angle(transform.rotation, face) < 3f) TryFireGun();
                    }
                }
            }
        }

        public bool TryFireGun()
        {
            if (!IsAlive || IsReloading || CurrentAmmo <= 0 || CurrentShell == null)
            {
                return false;
            }

            ApplyPivots();
            CurrentAmmo--;
            _reloadTimer = GetReloadDurationSec();

            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.Projectiles != null)
            {
                Vector3 muzzlePos = GetMuzzleWorldPosition();
                Vector3 fireDir = GetBarrelForwardDirection();
                if (IsPlayerControlled && !IsIndirectFireMode && NomonhanBattleManager.Instance.CameraRig != null)
                    fireDir = NomonhanBattleManager.Instance.CameraRig.GetFireDirection(muzzlePos, CurrentShell.MuzzleVelocityMs);
                // Indirect howitzer/field-gun fire uses reduced charge velocity (~210 m/s) for plunging arc onto 1200m map
                float speedOverride = _indirectFireMode ? 145f : 0f;
                NomonhanBattleManager.Instance.Projectiles.SpawnShell(
                    CurrentShell,
                    muzzlePos,
                    fireDir,
                    Faction,
                    RuntimeUnitId,
                    speedOverride);
            }

            if (NomonhanAudioManager.Instance != null)
            {
                float cal = CurrentShell != null ? CurrentShell.CaliberMm : 75f;
                NomonhanAudioManager.Instance.PlayCannonFire3D(GetMuzzleWorldPosition(), cal, IsPlayerControlled);
            }

            return true;
        }

        private void SyncElevationToIndirectRange()
        {
            const float reducedChargeVelocityMs = 145f;
            float minElev = _definition != null ? _definition.ElevationMinDeg : -5f;
            float maxElev = _definition != null ? _definition.ElevationMaxDeg : 45f;
            float ratio = Mathf.Clamp((9.81f * _indirectTargetRangeMeters) / (reducedChargeVelocityMs * reducedChargeVelocityMs), 0.1f, 0.99f);
            float lowArcDeg = 0.5f * Mathf.Asin(ratio) * Mathf.Rad2Deg;
            _elevationDeg = Mathf.Clamp(lowArcDeg, Mathf.Max(8f, minElev), maxElev);
        }

        private void SelectShellByType(AmmoShellType desired)
        {
            for (int i = 0; i < _shells.Count; i++)
            {
                if (GameplayHierarchyUtil.ParseShellType(_shells[i].ShellType) == desired)
                {
                    _selectedShellIndex = i;
                    return;
                }
            }
        }

        private void ApplyPivots()
        {
            if (TurretPivot != null)
            {
                TurretPivot.localRotation = Quaternion.Euler(0f, _traverseOffsetDeg, 0f);
            }
            if (GunBarrelPivot != null)
            {
                GunBarrelPivot.localRotation = Quaternion.Euler(-_elevationDeg, 0f, 0f);
            }
        }

        private void SnapToGround()
        {
            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.TerrainHeightSampler != null)
            {
                Vector3 p = transform.position;
                p.y = NomonhanBattleManager.Instance.TerrainHeightSampler(p);
                transform.position = p;
            }
        }

        private Vector3 GetMuzzleWorldPosition()
        {
            if (MuzzlePoint != null)
            {
                return MuzzlePoint.position;
            }
            if (GunBarrelPivot != null)
            {
                return GunBarrelPivot.position + GunBarrelPivot.forward * 1.9f;
            }
            return transform.position + Vector3.up * 1.1f + transform.forward * 2.0f;
        }

        private Vector3 GetBarrelForwardDirection()
        {
            if (GunBarrelPivot != null)
            {
                return GunBarrelPivot.forward.normalized;
            }
            Quaternion rot = transform.rotation * Quaternion.Euler(-_elevationDeg, _traverseOffsetDeg, 0f);
            return (rot * Vector3.forward).normalized;
        }

        private float GetReloadDurationSec()
        {
            return _definition != null && _definition.ReloadSec > 0.3f ? _definition.ReloadSec : 4.0f;
        }

        private IPossessableEntity ScanDirectArmorOrInfantryTarget()
        {
            if (NomonhanBattleManager.Instance == null)
            {
                return null;
            }

            List<IPossessableEntity> all = NomonhanBattleManager.Instance.GetAllEntities();
            IPossessableEntity best = null;
            float bestScore = float.MaxValue;

            bool isAaGun = _definition != null && string.Equals(_definition.ArtilleryType, "AntiAircraftGun", System.StringComparison.OrdinalIgnoreCase);

            for (int i = 0; i < all.Count; i++)
            {
                IPossessableEntity ent = all[i];
                if (ent == null || !ent.IsAlive || ent.Faction == Faction || ent.Faction == FactionId.Neutral)
                {
                    continue;
                }
                if (ent.EntityTransform == null) continue;
                if (!isAaGun && ent.Category == UnitCategory.Aircraft)
                {
                    continue;
                }

                float d = Vector3.Distance(transform.position, ent.EntityTransform.position);
                if (d > 950f || !CombatAim.CanSee(GetMuzzleWorldPosition(), ent, RuntimeUnitId))
                {
                    continue;
                }

                float bonus = 0f;
                if (isAaGun && ent.Category == UnitCategory.Aircraft) bonus = -520f;
                else if (ent.Category == UnitCategory.Tank || ent.Category == UnitCategory.ArmoredCar) bonus = -300f;

                if (d + bonus < bestScore)
                {
                    bestScore = d + bonus;
                    best = ent;
                }
            }

            return best;
        }

        private void HandleDestroyed(FactionId attacker, bool detonated)
        {
            bool wasPlayer = IsPlayerControlled;
            IsPlayerControlled = false;

            if (NomonhanBattleManager.Instance != null)
            {
                NomonhanBattleManager.Instance.NotifyEntityKilled(this, wasPlayer);
            }

            gameObject.SetActive(false);
        }
    }
}
