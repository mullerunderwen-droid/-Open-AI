using System;
using System.Collections.Generic;
using Nomonhan.Core;
using Nomonhan.Data;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public sealed class SoldierController : MonoBehaviour, IPossessableEntity
    {
        private static readonly List<SoldierController> _activeSoldiers = new List<SoldierController>(128);
        public static IReadOnlyList<SoldierController> ActiveSoldiers => _activeSoldiers;

        private readonly IBallisticsSolver _ballisticsHelper = new BallisticsSolver();
        private readonly SquadAiStateMachine _aiFsm = new SquadAiStateMachine();

        private CapsuleCollider _capsule;
        private Transform _muzzleTransform;
        private Transform _visualBodyRoot;
        private Transform _leftHipPivot;
        private Transform _rightHipPivot;
        private Transform _leftArmPivot;
        private Transform _rightArmPivot;
        private Transform _weaponMountPivot;
        private Transform _heavyWeaponRoot;
        private Transform _heavyGunPivot;
        private float _deployTimer;
        private float _deployYaw;
        private float _reactionTimer;
        private float _aiGrenadeTimer = 3f;
        private Vector3 _roamOffset;
        private float _roamTimer;
        private uint _navigationSeed;
        private float _stuckTimer;
        private Vector3 _progressPosition;
        private readonly List<Vec3> _navPath = new List<Vec3>(32);
        private int _navWaypointIdx;
        private Vector3 _navGoal;
        private float _navReplanTimer;
        private float NavRandom()
        {
            _navigationSeed = _navigationSeed * 1664525u + 1013904223u;
            return (_navigationSeed & 0x00ffffffu) / 16777216f;
        }
        private Vector3 _blastThreat;
        private float _dangerUntil;
        public void NotifyBlastThreat(Vector3 origin) { if (!IsPlayerControlled) { _blastThreat = origin; _dangerUntil = Time.time + 1.6f; } }
        public bool RequiresDeployment => DefinitionId == "ussr_maxim_m1910" || DefinitionId == "ija_type92_hmg";
        public bool IsWeaponDeployed { get; private set; }
        public bool IsDeploying => _deployTimer > 0f;
        public bool IsMountedOnTruck { get; set; }
        public TransportTruckController MountedTruck { get; set; }
        public bool CanBuildEmplacements => MemberRole == SquadMemberRole.Engineer || (OwningSquad != null && OwningSquad.IsEngineerSquad);
        public string MeleeWeaponName => MemberRole == SquadMemberRole.Engineer ? "工兵铲" : (Faction == FactionId.IJA ? "三〇式刺刀" : "四棱刺刀");
        public string DeploymentHint
        {
            get
            {
                if (IsMountedOnTruck && MountedTruck != null)
                {
                    return string.Format("运兵卡车驾驶中 ({0:0} km/h · 车内{1}人) [WASD 驾驶 · E 下车展开]", MountedTruck.SpeedKmh, MountedTruck.OccupantCount);
                }
                string baseHint = !RequiresDeployment
                    ? string.Format("[F] {0}", MeleeWeaponName)
                    : (IsDeploying ? "重机枪架设中…" : IsWeaponDeployed ? "重机枪已架设 [B 收起]" : "重机枪已收起 [B 架设后开火]");
                if (TransportTruckController.FindNearestFriendlyTruck(Faction, transform.position, 7.5f) != null)
                {
                    baseHint = "[E] 上车驾驶卡车 | " + baseHint;
                }
                if (CanBuildEmplacements && OwningSquad != null)
                {
                    baseHint += string.Format(" | 工兵({0}): [4]反坦克炮 [5]防空炮 [6]机枪阵地", OwningSquad.EmplacementsRemaining);
                }
                return baseHint;
            }
        }
        private float _walkCyclePhase;
        private WeaponDefinition _weapon;
        private ShellDefinition _mortarShellDef;

        private float _fireCooldownTimer;
        private float _reloadTimer;
        private float _underFireHoldTimer;
        private float _aiTargetScanTimer;
        private float _aiBurstTimer;
        private IPossessableEntity _cachedAiEnemy;
        private float _smoothedEyeHeight = 1.62f;
        private Vector3 _lastFramePos;
        private float _currentSpeedKmh;

        public int RuntimeUnitId { get; private set; }
        public FactionId Faction { get; private set; }
        public UnitCategory Category => UnitCategory.InfantrySquad;
        public string DefinitionId { get; private set; } = string.Empty;
        public string DisplayName { get; private set; } = "Infantryman";
        public float Health { get; private set; } = 100f;
        public float MaxHealth { get; private set; } = 100f;
        public float SuppressionLevel { get; private set; }
        public bool IsAlive => Health > 0f;
        public bool IsPlayerControlled { get; private set; }
        public int? SquadId => OwningSquad != null ? (int?)OwningSquad.SquadRuntimeId : null;
        public Transform EntityTransform => transform;

        public SquadController OwningSquad { get; private set; }
        public SquadMemberRole MemberRole { get; private set; } = SquadMemberRole.Rifleman;
        public bool IsSquadLeader
        {
            get
            {
                if (MemberRole == SquadMemberRole.SquadLeader) return true;
                if (OwningSquad == null) return false;
                // Only inherit command authority if the dedicated SquadLeader has been KIA
                var origLeader = OwningSquad.GetMemberByRole(SquadMemberRole.SquadLeader);
                return origLeader == null && OwningSquad.Leader == this;
            }
        }
        public int MedkitsRemaining { get; private set; } = 2;
        public int GrenadesRemaining { get; private set; } = 2;
        private float _grenadeCooldownTimer;
        private float _medkitCooldownTimer;
        private float _meleeCooldownTimer;
        private float _meleeAnimTimer;
        public Vector3 FormationLocalOffset { get; set; }
        public SoldierStance CurrentStance { get; private set; } = SoldierStance.Standing;
        public SquadAiState CurrentAiState => _aiFsm.CurrentState;
        public bool IsInCover { get; private set; }
        public float LookPitchDeg { get; private set; }
        public float CurrentEyeHeight => _smoothedEyeHeight;
        public float IndirectDialRangeMeters { get; private set; } = 180f;

        // IPossessableEntity extended HUD telemetry
        public CrewSeatRole ActiveSeat => CrewSeatRole.Driver;
        public SquadOrderType ActiveSquadOrder => OwningSquad != null ? OwningSquad.ActiveOrder : SquadOrderType.FollowLeader;
        public int SquadAliveCount => OwningSquad != null ? OwningSquad.AliveMemberCount : (IsAlive ? 1 : 0);
        public string ActiveWeaponOrShellName => _weapon != null ? _weapon.Name : "Rifle";
        public AmmoShellType ActiveShellType => IsIndirectFireMode ? AmmoShellType.MortarHE : AmmoShellType.Bullet;
        public int CurrentAmmo { get; private set; } = 5;
        public int MaxAmmo => _weapon != null && _weapon.MagazineCapacity > 0 ? _weapon.MagazineCapacity : 5;
        public int BombsRemaining => 0;
        public bool IsReloading => _reloadTimer > 0f;
        public float ReloadProgress01
        {
            get
            {
                if (_reloadTimer <= 0f || _weapon == null || _weapon.ReloadTimeSec <= 0.01f)
                {
                    return 1f;
                }
                return Mathf.Clamp01(1f - (_reloadTimer / _weapon.ReloadTimeSec));
            }
        }
        public float SpeedKmh => _currentSpeedKmh;
        public float AltitudeMeters => transform.position.y;
        public float TurretYawDeg => transform.eulerAngles.y;
        public float GunPitchDeg => -LookPitchDeg;
        public float IndirectRangeOrElevation => IsIndirectFireMode ? IndirectDialRangeMeters : 0f;
        public bool IsIndirectFireMode => _weapon != null && _weapon.IsIndirectFire;
        public bool IsEngineDamaged => false;
        public bool IsMobilityDamaged => false;
        public bool IsTurretDamaged => false;

        public void Configure(
            int runtimeUnitId,
            FactionId faction,
            SquadController squad,
            WeaponDefinition weapon,
            ShellDefinition mortarShell,
            string displayName,
            SquadMemberRole memberRole = SquadMemberRole.Rifleman)
        {
            RuntimeUnitId = runtimeUnitId;
            _navigationSeed = (uint)(runtimeUnitId * 7919 + 1939);
            _progressPosition = transform.position;
            Faction = faction;
            OwningSquad = squad;
            MemberRole = memberRole;
            _weapon = weapon;
            _mortarShellDef = mortarShell;
            DefinitionId = weapon != null ? weapon.Id : "infantry_rifle";
            DisplayName = !string.IsNullOrEmpty(displayName) ? displayName : "Infantryman";

            Health = 100f;
            MaxHealth = 100f;
            MedkitsRemaining = 2;
            GrenadesRemaining = 2;
            CurrentAmmo = MaxAmmo;
            CurrentStance = SoldierStance.Standing;
            _smoothedEyeHeight = 1.62f;
            _lastFramePos = transform.position;

            _capsule = GetComponent<CapsuleCollider>();
            if (_capsule == null)
            {
                _capsule = gameObject.AddComponent<CapsuleCollider>();
            }
            UpdateColliderForStance(SoldierStance.Standing);

            _muzzleTransform = GameplayHierarchyUtil.FindChildRecursive(transform, "MuzzlePoint");
            _visualBodyRoot = GameplayHierarchyUtil.FindChildRecursive(transform, "Hull")
                           ?? (transform.childCount > 0 ? transform.GetChild(0) : null);
            _leftHipPivot = GameplayHierarchyUtil.FindChildRecursive(transform, "LeftHipPivot");
            _rightHipPivot = GameplayHierarchyUtil.FindChildRecursive(transform, "RightHipPivot");
            _leftArmPivot = GameplayHierarchyUtil.FindChildRecursive(transform, "LeftArm");
            _rightArmPivot = GameplayHierarchyUtil.FindChildRecursive(transform, "RightArm");
            _weaponMountPivot = GameplayHierarchyUtil.FindChildRecursive(transform, "WeaponMount");
            if (RequiresDeployment && _weaponMountPivot != null && _weaponMountPivot.childCount > 0)
            {
                _heavyWeaponRoot = _weaponMountPivot.GetChild(0);
                _heavyGunPivot = GameplayHierarchyUtil.FindChildRecursive(_heavyWeaponRoot, "GunBarrelPivot");
                _heavyWeaponRoot.SetParent(transform, false);
                _heavyWeaponRoot.localPosition = new Vector3(0f, 0f, 0.85f);
                _heavyWeaponRoot.localRotation = Quaternion.identity;
                _heavyWeaponRoot.gameObject.SetActive(false);
            }
            _walkCyclePhase = (runtimeUnitId % 7) * 0.9f;

            if (!_activeSoldiers.Contains(this))
            {
                _activeSoldiers.Add(this);
            }
        }

        private void OnDisable()
        {
            _activeSoldiers.Remove(this);
        }

        private void OnDestroy()
        {
            _activeSoldiers.Remove(this);
        }

        public void OnPossessedByPlayer(Camera cam)
        {
            IsPlayerControlled = true;
            if (OwningSquad != null)
            {
                OwningSquad.NotifyMemberPossessed(this);
            }
        }

        public void OnReleasedToAI()
        {
            IsPlayerControlled = false;
        }

        public void SetWeaponDeployed(bool deployed)
        {
            if (!RequiresDeployment || IsWeaponDeployed == deployed) return;
            IsWeaponDeployed = deployed;
            _deployTimer = deployed ? 1.5f : 0f;
            _deployYaw = transform.eulerAngles.y;
            if (_heavyWeaponRoot != null) _heavyWeaponRoot.gameObject.SetActive(deployed);
            if (deployed)
            {
                SetStance(SoldierStance.Crouching);
                if (IsPlayerControlled && NomonhanAudioManager.Instance != null) NomonhanAudioManager.Instance.PlayUnitVoice("deploy", this);
            }
        }

        public void SetStance(SoldierStance nextStance)
        {
            if (CurrentStance == nextStance)
            {
                return;
            }
            CurrentStance = nextStance;
            UpdateColliderForStance(nextStance);
        }

        public void DialIndirectRange(float deltaMeters)
        {
            float maxRange = _weapon != null && _weapon.EffectiveRangeMeters > 50f ? _weapon.EffectiveRangeMeters : 650f;
            IndirectDialRangeMeters = Mathf.Clamp(IndirectDialRangeMeters + deltaMeters, 50f, maxRange);
        }

        public static float ComputeIndirectElevationDeg(float targetRangeMeters, float muzzleVelocityMs, float gravity = 9.81f)
        {
            float v2 = Mathf.Max(100f, muzzleVelocityMs * muzzleVelocityMs);
            float ratio = Mathf.Clamp((gravity * Mathf.Max(25f, targetRangeMeters)) / v2, 0.12f, 0.995f);
            float twoThetaRad = Mathf.Asin(ratio);
            // High-angle knee-mortar / indirect plunge trajectory: 90 deg - 0.5 * asin(gR/v^2)
            float highAngleDeg = 90f - 0.5f * (twoThetaRad * Mathf.Rad2Deg);
            return Mathf.Clamp(highAngleDeg, 45f, 82f);
        }

        public void ApplySuppression(float delta)
        {
            SuppressionLevel = 0f;
        }

        public void ApplyDirectDamage(float amount, Vector3 worldHitPoint, FactionId attackerFaction)
        {
            if (!IsAlive || amount <= 0f)
            {
                return;
            }

            Health = Mathf.Max(0f, Health - amount);
            ApplySuppression(0.25f);

            if (Health <= 0f)
            {
                HandleDeath();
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

            _deployTimer = Mathf.Max(0f, _deployTimer - dt);
            _reactionTimer = Mathf.Max(0f, _reactionTimer - dt);
            UpdateTimersAndSuppression(dt);
            UpdateCoverCheck();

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

            SnapToGround();

            float targetEye = CurrentStance == SoldierStance.Standing
                ? 1.62f
                : (CurrentStance == SoldierStance.Crouching ? 1.08f : 0.42f);
            _smoothedEyeHeight = Mathf.Lerp(_smoothedEyeHeight, targetEye, Mathf.Clamp01(dt * 10f));

            float movedDist = Vector3.Distance(transform.position, _lastFramePos);
            _currentSpeedKmh = (movedDist / dt) * 3.6f;
            _lastFramePos = transform.position;

            AnimateSoldierBody(dt);
        }

        private void UpdateTimersAndSuppression(float dt)
        {
            if (_fireCooldownTimer > 0f)
            {
                _fireCooldownTimer = Mathf.Max(0f, _fireCooldownTimer - dt);
            }
            if (_grenadeCooldownTimer > 0f)
            {
                _grenadeCooldownTimer = Mathf.Max(0f, _grenadeCooldownTimer - dt);
            }
            if (_medkitCooldownTimer > 0f)
            {
                _medkitCooldownTimer = Mathf.Max(0f, _medkitCooldownTimer - dt);
            }

            if (_reloadTimer > 0f)
            {
                _reloadTimer -= dt;
                if (_reloadTimer <= 0f)
                {
                    _reloadTimer = 0f;
                    CurrentAmmo = MaxAmmo;
                }
            }

            if (_underFireHoldTimer > 0f)
            {
                _underFireHoldTimer = Mathf.Max(0f, _underFireHoldTimer - dt);
            }

            SuppressionLevel = _ballisticsHelper.DecaySuppression(SuppressionLevel, dt, _underFireHoldTimer > 0f);
        }

        private void UpdateCoverCheck()
        {
            if (CurrentStance == SoldierStance.Prone)
            {
                IsInCover = true;
                return;
            }

            Vector3 origin = transform.position + Vector3.up * 0.75f;
            RaycastHit hit;
            bool nearbyObstacle =
                Physics.Raycast(origin, transform.forward, out hit, 1.8f) ||
                Physics.Raycast(origin, -transform.forward, out hit, 1.8f) ||
                Physics.Raycast(origin, transform.right, out hit, 1.8f) ||
                Physics.Raycast(origin, -transform.right, out hit, 1.8f);

            IsInCover = nearbyObstacle || CurrentStance == SoldierStance.Crouching;
        }

        private void TickPlayerControl(float dt)
        {
            if (Input.GetKeyDown(KeyCode.C))
            {
                SetStance(CurrentStance == SoldierStance.Crouching ? SoldierStance.Standing : SoldierStance.Crouching);
            }
            else if (Input.GetKeyDown(KeyCode.Z))
            {
                SetStance(CurrentStance == SoldierStance.Prone ? SoldierStance.Standing : SoldierStance.Prone);
            }
            else if (Input.GetKeyDown(KeyCode.Space) && CurrentStance != SoldierStance.Standing)
            {
                SetStance(SoldierStance.Standing);
            }

            float mouseX = Input.GetAxis("Mouse X") * 2.3f;
            float mouseY = Input.GetAxis("Mouse Y") * 2.0f;
            float swayYaw = SuppressionLevel > 0.15f
                ? Mathf.Sin(Time.time * 7.3f) * SuppressionLevel * 0.45f
                : 0f;
            float swayPitch = SuppressionLevel > 0.15f
                ? Mathf.Cos(Time.time * 5.9f) * SuppressionLevel * 0.35f
                : 0f;

            transform.Rotate(0f, mouseX + swayYaw, 0f);
            LookPitchDeg = Mathf.Clamp(LookPitchDeg - mouseY + swayPitch, -75f, 75f);

            if (IsMountedOnTruck)
            {
                // While driving/riding truck, TransportTruckController handles WASD driving and E dismount
                return;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                TransportTruckController nearTruck = TransportTruckController.FindNearestFriendlyTruck(Faction, transform.position, 7.5f);
                if (nearTruck != null && nearTruck.BoardSoldier(this, true))
                {
                    if (NomonhanBattleManager.Instance != null)
                    {
                        NomonhanBattleManager.Instance.NotifyKillFeedPublic("已登车驾驶！[WASD 驾驶 · E 下车]", Faction);
                    }
                    return;
                }
            }

            if (RequiresDeployment && Input.GetKeyDown(KeyCode.B)) SetWeaponDeployed(!IsWeaponDeployed);
            if (IsWeaponDeployed)
            {
                float offset = Mathf.Clamp(Mathf.DeltaAngle(_deployYaw, transform.eulerAngles.y), -60f, 60f);
                transform.rotation = Quaternion.Euler(0f, _deployYaw + offset, 0f);
                SetStance(SoldierStance.Crouching);
            }
            float moveX = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float moveZ = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            Vector3 wishLocal = new Vector3(moveX, 0f, moveZ);
            if (wishLocal.sqrMagnitude > 1f)
            {
                wishLocal.Normalize();
            }

            bool sprinting = Input.GetKey(KeyCode.LeftShift) && CurrentStance == SoldierStance.Standing && !Input.GetMouseButton(1);
            float speedMs = CurrentStance == SoldierStance.Standing
                ? (sprinting ? 6.1f : 4.2f)
                : (CurrentStance == SoldierStance.Crouching ? 2.4f : 1.15f);

            if (SuppressionLevel >= 0.7f)
            {
                speedMs *= 0.65f;
            }

            Vector3 worldVel = transform.TransformDirection(wishLocal) * (IsWeaponDeployed ? 0f : speedMs);
            Vector3 safeMove = CombatAim.SlideMoveAgainstWalls(transform.position, worldVel * dt, 0.42f, 0.85f, transform);
            transform.position += safeMove;

            if (IsIndirectFireMode)
            {
                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.001f)
                {
                    DialIndirectRange(scroll * 250f);
                }
                if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown((KeyCode)280))
                {
                    DialIndirectRange(25f);
                }
                if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown((KeyCode)281))
                {
                    DialIndirectRange(-25f);
                }
            }

            if (Input.GetKeyDown(KeyCode.R) && !IsReloading && CurrentAmmo < MaxAmmo)
            {
                StartReload();
            }

            if (Input.GetKeyDown(KeyCode.H))
            {
                UseMedkit();
            }

            if (Input.GetKeyDown(KeyCode.G))
            {
                ThrowGrenade();
            }

            // Live switching between alive members of the same infantry squad (T = cycle, F5-F8 = role direct)
            if (Input.GetKeyDown(KeyCode.T) && NomonhanBattleManager.Instance != null)
            {
                NomonhanBattleManager.Instance.CycleSquadMember();
                return;
            }
            if (NomonhanBattleManager.Instance != null)
            {
                if (Input.GetKeyDown((KeyCode)286)) { NomonhanBattleManager.Instance.SwitchToSquadRole(SquadMemberRole.SquadLeader); return; }
                if (Input.GetKeyDown((KeyCode)287)) { NomonhanBattleManager.Instance.SwitchToSquadRole(SquadMemberRole.MachineGunner); return; }
                if (Input.GetKeyDown((KeyCode)288)) { NomonhanBattleManager.Instance.SwitchToSquadRole(SquadMemberRole.Sniper); return; }
                if (Input.GetKeyDown((KeyCode)289)) { NomonhanBattleManager.Instance.SwitchToSquadRole(SquadMemberRole.AntiTank); return; }
            }

            bool fireTrigger = IsAutomaticWeapon() ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);
            if (fireTrigger)
            {
                TryFireWeapon(ComputePlayerFireDirection());
            }

            if (OwningSquad != null && NomonhanBattleManager.Instance != null)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1))
                {
                    NomonhanBattleManager.Instance.IssuePlayerSquadOrder(SquadOrderType.FollowLeader, transform.position);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha2))
                {
                    Vector3 orderPos = ComputeCrosshairOrderPoint();
                    NomonhanBattleManager.Instance.IssuePlayerSquadOrder(SquadOrderType.AttackTarget, orderPos);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha3))
                {
                    NomonhanBattleManager.Instance.IssuePlayerSquadOrder(SquadOrderType.HoldPosition, transform.position);
                }
            }

            if (Input.GetKeyDown(KeyCode.F))
            {
                TryMeleeAttack();
            }
            if (_meleeCooldownTimer > 0f) _meleeCooldownTimer = Mathf.Max(0f, _meleeCooldownTimer - dt);
            if (_meleeAnimTimer > 0f) _meleeAnimTimer = Mathf.Max(0f, _meleeAnimTimer - dt);

            if (CanBuildEmplacements && NomonhanBattleManager.Instance != null)
            {
                if (Input.GetKeyDown(KeyCode.Alpha4)) NomonhanBattleManager.Instance.BuildEngineerEmplacement(this, 0);
                else if (Input.GetKeyDown(KeyCode.Alpha5)) NomonhanBattleManager.Instance.BuildEngineerEmplacement(this, 1);
                else if (Input.GetKeyDown(KeyCode.Alpha6)) NomonhanBattleManager.Instance.BuildEngineerEmplacement(this, 2);
            }
        }

        public bool TryMeleeAttack()
        {
            if (!IsAlive || _meleeCooldownTimer > 0f || IsMountedOnTruck) return false;
            _meleeCooldownTimer = 0.72f;
            _meleeAnimTimer = 0.35f;

            if (NomonhanAudioManager.Instance != null)
            {
                NomonhanAudioManager.Instance.PlayHitConfirm2D(false);
            }

            SoldierController bestTarget = null;
            float bestDist = 2.65f;
            Vector3 origin = transform.position + Vector3.up * 1.0f;
            for (int i = 0; i < _activeSoldiers.Count; i++)
            {
                SoldierController other = _activeSoldiers[i];
                if (other == null || !other.IsAlive || other.Faction == Faction || other.Faction == FactionId.Neutral) continue;
                float d = Vector3.Distance(transform.position, other.transform.position);
                if (d < bestDist)
                {
                    Vector3 toOther = (other.transform.position - transform.position).normalized;
                    if (Vector3.Dot(transform.forward, toOther) > 0.25f || d < 1.2f)
                    {
                        bestDist = d;
                        bestTarget = other;
                    }
                }
            }

            if (bestTarget != null)
            {
                if (NomonhanBattleManager.Instance != null)
                {
                    NomonhanBattleManager.Instance.RecordDamageSource(bestTarget.RuntimeUnitId, RuntimeUnitId);
                    if (IsPlayerControlled)
                    {
                        NomonhanBattleManager.Instance.NotifyPlayerMeleeHit(bestTarget.Health <= 68f, bestTarget.DisplayName);
                    }
                }
                bestTarget.ApplyDirectDamage(68f, origin + transform.forward * 1.1f, Faction);
                return true;
            }
            return false;
        }

        private void TickAiControl(float dt)
        {
            if (_meleeCooldownTimer > 0f) _meleeCooldownTimer = Mathf.Max(0f, _meleeCooldownTimer - dt);
            if (_meleeAnimTimer > 0f) _meleeAnimTimer = Mathf.Max(0f, _meleeAnimTimer - dt);
            if (IsMountedOnTruck)
            {
                AnimateSoldierBody(dt);
                return;
            }
            if (_cachedAiEnemy != null && _cachedAiEnemy.IsAlive && _cachedAiEnemy is SoldierController &&
                Vector3.Distance(transform.position, _cachedAiEnemy.EntityTransform.position) < 2.2f)
            {
                TryMeleeAttack();
            }
            _aiTargetScanTimer -= dt;
            if (_aiTargetScanTimer <= 0f)
            {
                _aiTargetScanTimer = 0.28f + (RuntimeUnitId % 4) * 0.05f;
                var next = ScanNearestEnemy();
                if (next != _cachedAiEnemy) _reactionTimer = 0.65f + (RuntimeUnitId % 5) * 0.12f;
                _cachedAiEnemy = next;
                if (NomonhanBattleManager.Instance != null)
                {
                    NomonhanBattleManager.Instance.SetAiTargetClaim(RuntimeUnitId, next != null ? next.RuntimeUnitId : 0);
                }
            }

            float nearestDist = _cachedAiEnemy != null && _cachedAiEnemy.IsAlive && _cachedAiEnemy.EntityTransform != null
                ? Vector3.Distance(transform.position, _cachedAiEnemy.EntityTransform.position)
                : 9999f;
            bool hasEnemy = nearestDist < (_weapon != null ? _weapon.EffectiveRangeMeters : 380f);

            if (RequiresDeployment) SetWeaponDeployed(hasEnemy && _dangerUntil <= Time.time);
            _aiGrenadeTimer -= dt;
            if (hasEnemy && _cachedAiEnemy != null && _aiGrenadeTimer <= 0f && nearestDist > 12f && nearestDist < 42f)
            {
                if (ThrowGrenadeAt(_cachedAiEnemy.EntityTransform.position + Vector3.up)) _aiGrenadeTimer = 12f + RuntimeUnitId % 8;
            }
            Vector3 leaderPos = OwningSquad != null && OwningSquad.Leader != null && OwningSquad.Leader != this
                ? OwningSquad.Leader.transform.position + OwningSquad.Leader.transform.TransformDirection(FormationLocalOffset)
                : transform.position;

            Vector3 orderTarget = OwningSquad != null
                ? OwningSquad.OrderTargetWorldPos
                : transform.position;

            orderTarget = TacticalDestination(orderTarget, hasEnemy);
            SquadContext ctx = new SquadContext
            {
                ActiveOrder = OwningSquad != null ? OwningSquad.ActiveOrder : SquadOrderType.HoldPosition,
                LeaderPosition = GameplayHierarchyUtil.ToCoreVec3(leaderPos),
                OrderTargetPosition = GameplayHierarchyUtil.ToCoreVec3(orderTarget),
                CurrentPosition = GameplayHierarchyUtil.ToCoreVec3(transform.position),
                HasVisibleEnemy = hasEnemy,
                NearestEnemyDistance = nearestDist,
                SuppressionLevel = SuppressionLevel,
                HasNearbyCover = IsInCover
            };

            SquadAiState state = _aiFsm.Evaluate(ctx);

            switch (state)
            {
                case SquadAiState.PinnedDown:
                    SetStance(SoldierStance.Crouching);
                    break;

                case SquadAiState.HoldingCover:
                    SetStance(SoldierStance.Crouching);
                    if (hasEnemy && _cachedAiEnemy != null)
                    {
                        AimAndFireAtEnemy(_cachedAiEnemy, nearestDist, dt);
                    }
                    break;

                case SquadAiState.Engaging:
                    SetStance(SuppressionLevel > 0.35f ? SoldierStance.Crouching : SoldierStance.Standing);
                    if (!RequiresDeployment && (_dangerUntil > Time.time || (nearestDist > 35f && RuntimeUnitId % 3 != 0)))
                    {
                        // Bounding tactical advance toward objective while firing instead of freezing in place
                        MoveTowardWorldPoint(orderTarget + FormationLocalOffset, 2.5f, dt);
                    }
                    if (hasEnemy && _cachedAiEnemy != null)
                    {
                        AimAndFireAtEnemy(_cachedAiEnemy, nearestDist, dt);
                    }
                    break;

                case SquadAiState.Advancing:
                    SetStance(SoldierStance.Standing);
                    MoveTowardWorldPoint(orderTarget + FormationLocalOffset, 3.9f, dt);
                    if (hasEnemy && _cachedAiEnemy != null && nearestDist < 220f)
                    {
                        AimAndFireAtEnemy(_cachedAiEnemy, nearestDist, dt);
                    }
                    break;

                case SquadAiState.Following:
                default:
                    SetStance(SoldierStance.Standing);
                    if (OwningSquad != null && OwningSquad.Leader == this && !OwningSquad.HasPlayerMember)
                    {
                        MoveTowardWorldPoint(orderTarget, 3.8f, dt);
                    }
                    else
                    {
                        MoveTowardWorldPoint(leaderPos, 4.3f, dt);
                    }
                    break;
            }
        }

        private Vector3 TacticalDestination(Vector3 objective, bool hasEnemy)
        {
            if (_dangerUntil > Time.time) return transform.position + (transform.position - _blastThreat).normalized * 18f;
            _roamTimer -= Time.deltaTime;
            if (_roamTimer <= 0f)
            {
                float angle = NavRandom() * Mathf.PI * 2f;
                float radius = 6f + NavRandom() * 14f;
                _roamOffset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                _roamTimer = 4.5f + NavRandom() * 4.5f;
            }

            Vector3 forward = objective - transform.position;
            forward.y = 0f;
            float distance = forward.magnitude;
            Vector3 fwdDir = distance > 0.1f ? forward / distance : transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, fwdDir);
            int squad = SquadId ?? RuntimeUnitId;
            int memberSlot = RuntimeUnitId % 6;
            float sideSign = (memberSlot % 2 == 0) ? 1f : -1f;

            // Per-role & per-member spread around the shared squad objective
            if (MemberRole == SquadMemberRole.MachineGunner || MemberRole == SquadMemberRole.Sniper)
            {
                float standoff = MemberRole == SquadMemberRole.Sniper ? 65f : 42f;
                objective = objective - fwdDir * Mathf.Min(standoff, distance * 0.4f) + side * (sideSign * 18f);
            }
            else if (MemberRole == SquadMemberRole.Mortarman)
            {
                objective = objective - fwdDir * Mathf.Min(95f, distance * 0.55f) + side * (sideSign * 22f);
            }
            else
            {
                objective += side * (sideSign * (6f + (memberSlot / 2) * 6f)) + _roamOffset;
            }

            // Alternate squads use distinct approach lanes when far from objective
            if (distance > 55f)
            {
                objective += side * ((squad % 3 - 1) * Mathf.Min(65f, distance * 0.30f));
            }

            if (hasEnemy && _cachedAiEnemy != null && _cachedAiEnemy.EntityTransform != null)
            {
                Vector3 enemy = _cachedAiEnemy.EntityTransform.position;
                if (MemberRole == SquadMemberRole.AntiTank)
                {
                    objective = enemy - (enemy - transform.position).normalized * 115f + side * ((squad % 2 == 0 ? 1f : -1f) * 36f);
                }
                else if (_cachedAiEnemy.Category == UnitCategory.Tank || _cachedAiEnemy.Category == UnitCategory.ArmoredCar)
                {
                    objective = transform.position + (transform.position - enemy).normalized * 25f + side * 30f;
                }
            }

            // Avoid standing directly in front of or behind moving friendly/enemy armor tracks
            if (NomonhanBattleManager.Instance != null)
            {
                var entities = NomonhanBattleManager.Instance.GetAllEntities();
                for (int i = 0; i < entities.Count; i++)
                {
                    var entity = entities[i];
                    if (entity == null || !entity.IsAlive || entity.EntityTransform == null) continue;
                    if (entity.Category != UnitCategory.Tank && entity.Category != UnitCategory.ArmoredCar) continue;
                    Vector3 toMe = transform.position - entity.EntityTransform.position;
                    toMe.y = 0f;
                    float d = toMe.magnitude;
                    if (d < 16f)
                    {
                        Vector3 tankRight = entity.EntityTransform.right;
                        float pushSign = Vector3.Dot(toMe, tankRight) >= 0f ? 1f : -1f;
                        objective = transform.position + tankRight * (pushSign * 16f);
                        break;
                    }
                    if (!hasEnemy && entity.Faction == Faction && RuntimeUnitId % 3 == 0 && d < 85f)
                    {
                        objective = entity.EntityTransform.position - entity.EntityTransform.forward * 14f + entity.EntityTransform.right * ((RuntimeUnitId % 2 == 0 ? 1f : -1f) * 14f);
                        break;
                    }
                }
            }
            return objective;
        }

        private void MoveTowardWorldPoint(Vector3 destination, float speedMs, float dt)
        {
            if (IsWeaponDeployed) return;
            Vector3 flatDelta = destination - transform.position;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;
            if (dist < 1.35f)
            {
                return;
            }

            Vector3 steerTarget = destination;
            TacticalNavGrid nav = NomonhanBattleManager.Instance != null ? NomonhanBattleManager.Instance.NavGrid : null;
            if (nav != null && dist > 8f)
            {
                _navReplanTimer -= dt;
                bool goalMoved = Vector3.Distance(_navGoal, destination) > 12f;
                if (_navPath.Count == 0 || _navWaypointIdx >= _navPath.Count || goalMoved || _navReplanTimer <= 0f)
                {
                    _navGoal = destination;
                    _navReplanTimer = 3.8f + (RuntimeUnitId % 5) * 0.45f;
                    int laneBias = (RuntimeUnitId % 3) - 1;
                    nav.FindPath(
                        GameplayHierarchyUtil.ToCoreVec3(transform.position),
                        GameplayHierarchyUtil.ToCoreVec3(destination),
                        _navPath,
                        laneBias);
                    _navWaypointIdx = 0;
                }

                while (_navWaypointIdx < _navPath.Count)
                {
                    Vector3 wp = GameplayHierarchyUtil.ToUnityVector3(_navPath[_navWaypointIdx]);
                    Vector3 wpDelta = wp - transform.position;
                    wpDelta.y = 0f;
                    if (wpDelta.magnitude < 4.5f && _navWaypointIdx < _navPath.Count - 1)
                    {
                        _navWaypointIdx++;
                        continue;
                    }
                    steerTarget = wp;
                    break;
                }
            }

            Vector3 wpFlat = steerTarget - transform.position;
            wpFlat.y = 0f;
            float wpDist = wpFlat.magnitude;
            Vector3 dir = wpDist > 0.05f ? (wpFlat / wpDist) : (flatDelta / dist);

            Vector3 separation = Vector3.zero;
            foreach (var other in _activeSoldiers)
            {
                if (other == this || !other.IsAlive) continue;
                Vector3 away = transform.position - other.transform.position; away.y = 0f;
                if (away.sqrMagnitude > 0.01f && away.sqrMagnitude < 49f) separation += away.normalized * (1f - away.magnitude / 7f);
            }
            // Keep forward progress even when surrounded: separation steers laterally.
            if (separation.sqrMagnitude > 1f) separation.Normalize();
            Vector3 lateral = separation - dir * Vector3.Dot(separation, dir);
            dir = (dir + lateral * 1.7f + separation * 0.25f).normalized;

            _stuckTimer += dt;
            if (_stuckTimer > 1.8f)
            {
                Vector3 progress = transform.position - _progressPosition; progress.y = 0f;
                if (progress.magnitude < speedMs * 0.42f)
                {
                    _roamTimer = 0f;
                    if (nav != null)
                    {
                        if (CombatAim.IsInsideStaticWall(transform.position + Vector3.up * 0.85f, 0.35f, out _, transform) &&
                            nav.FindNearestWalkable(transform.position.x, transform.position.z, out float freeX, out float freeZ, 10))
                        {
                            Vector3 popped = new Vector3(freeX, transform.position.y, freeZ);
                            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.TerrainHeightSampler != null)
                                popped.y = NomonhanBattleManager.Instance.TerrainHeightSampler(popped);
                            transform.position = popped;
                        }
                        Vector3 ahead = transform.position + dir * 4.5f;
                        nav.AddDynamicBlockPenalty(ahead.x, ahead.z, 8f);
                        _navReplanTimer = 0f;
                    }
                    dir = Quaternion.AngleAxis((NavRandom() > 0.5f ? 1f : -1f) * (45f + NavRandom() * 45f), Vector3.up) * dir;
                }
                _progressPosition = transform.position; _stuckTimer = 0f;
            }

            RaycastHit obstacle;
            Vector3 probe = transform.position + Vector3.up * 0.75f;
            if (CombatAim.Cast(probe, dir, 2.5f, RuntimeUnitId, out obstacle) && obstacle.normal.y < 0.5f && !(obstacle.collider is TerrainCollider) && CombatAim.Owner(obstacle.collider.transform) == null)
            {
                Vector3 tangent = Vector3.Cross(Vector3.up, obstacle.normal).normalized;
                if (Vector3.Dot(tangent, dir) < 0f) tangent = -tangent;
                dir = (tangent + obstacle.normal * 0.35f).normalized;
            }
            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 260f * dt);
            Vector3 aiSafeMove = CombatAim.SlideMoveAgainstWalls(transform.position, dir * speedMs * dt, 0.42f, 0.85f, transform);
            transform.position += aiSafeMove;
        }

        private void AimAndFireAtEnemy(IPossessableEntity enemy, float distanceMeters, float dt)
        {
            if (_reactionTimer > 0f || enemy == null || enemy.EntityTransform == null || !CombatAim.CanSee(GetMuzzleWorldPosition(), enemy, RuntimeUnitId))
            {
                return;
            }

            if (CurrentAmmo <= 0)
            {
                if (!IsReloading)
                {
                    StartReload();
                }
                return;
            }

            Vector3 targetPoint = enemy.EntityTransform.position + Vector3.up * 1.0f;
            Vector3 toEnemy = targetPoint - GetMuzzleWorldPosition();
            Vector3 flatToEnemy = new Vector3(toEnemy.x, 0f, toEnemy.z);
            if (flatToEnemy.sqrMagnitude > 0.01f)
            {
                Quaternion desiredYaw = Quaternion.LookRotation(flatToEnemy.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredYaw, 280f * dt);
            }

            _aiBurstTimer -= dt;
            if (_aiBurstTimer > 0f)
            {
                return;
            }

            if (IsIndirectFireMode)
            {
                if (distanceMeters < 45f || distanceMeters > 620f)
                {
                    return;
                }
                IndirectDialRangeMeters = distanceMeters;
                float elevDeg = ComputeIndirectElevationDeg(distanceMeters, _weapon.MuzzleVelocityMs);
                Vector3 horiz = flatToEnemy.normalized;
                Vector3 mortarDir = Quaternion.AngleAxis(-elevDeg, Vector3.Cross(horiz, Vector3.up)) * horiz;
                mortarDir = (horiz * Mathf.Cos(elevDeg * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(elevDeg * Mathf.Deg2Rad)).normalized;
                if (TryFireWeapon(mortarDir))
                {
                    _aiBurstTimer = 3.2f;
                }
                return;
            }

            if ((enemy.Category == UnitCategory.Tank || enemy.Category == UnitCategory.ArmoredCar) &&
                MemberRole != SquadMemberRole.AntiTank)
            {
                // Non-AT infantry conserve rifle ammo vs heavy armor
                _aiBurstTimer = 2.0f;
                return;
            }

            float ballisticLeadDrop = 0.5f * 9.81f * Mathf.Pow(distanceMeters / Mathf.Max(300f, _weapon != null ? _weapon.MuzzleVelocityMs : 750f), 2f);
            Vector3 aimedPoint = targetPoint + Vector3.up * ballisticLeadDrop;
            bool isSmg = _weapon != null && string.Equals(_weapon.Category, "SMG", StringComparison.OrdinalIgnoreCase);
            float baseSpread = MemberRole == SquadMemberRole.Sniper ? 0.0025f : (isSmg ? 0.024f : 0.0055f);
            float spread = baseSpread + SuppressionLevel * 0.032f + (_currentSpeedKmh > 1f ? 0.008f : 0f);
            Vector3 jitter = new Vector3(
                Mathf.Sin(Time.time * 13.7f + RuntimeUnitId) * spread,
                Mathf.Cos(Time.time * 11.3f + RuntimeUnitId) * spread * 0.6f,
                Mathf.Sin(Time.time * 9.1f + RuntimeUnitId) * spread);

            Vector3 fireDir = ((aimedPoint - GetMuzzleWorldPosition()).normalized + jitter).normalized;
            if (TryFireWeapon(fireDir))
            {
                _aiBurstTimer = IsAutomaticWeapon() ? 0.10f : 0.62f;
            }
        }

        public bool TryFireWeapon(Vector3 worldFireDirection)
        {
            if (!IsAlive || IsReloading || _fireCooldownTimer > 0f || (RequiresDeployment && (!IsWeaponDeployed || IsDeploying)))
            {
                return false;
            }

            if (CurrentAmmo <= 0)
            {
                StartReload();
                return false;
            }

            BallisticProjectileManager projMgr = NomonhanBattleManager.Instance != null
                ? NomonhanBattleManager.Instance.Projectiles
                : null;

            CurrentAmmo--;
            float rpm = _weapon != null && _weapon.FireRateRpm > 1f ? _weapon.FireRateRpm : 30f;
            _fireCooldownTimer = 60f / rpm;

            if (projMgr != null)
            {
                Vector3 muzzlePos = GetMuzzleWorldPosition();
                if (IsIndirectFireMode)
                {
                    projMgr.SpawnShell(_mortarShellDef, muzzlePos, worldFireDirection, Faction, RuntimeUnitId);
                }
                else if (MemberRole == SquadMemberRole.AntiTank || (_weapon != null && string.Equals(_weapon.Category, "AntiTank", StringComparison.OrdinalIgnoreCase)))
                {
                    float speed = _weapon != null && _weapon.MuzzleVelocityMs > 100f ? _weapon.MuzzleVelocityMs : 820f;
                    ShellSpec atSpec = new ShellSpec
                    {
                        Id = _weapon != null ? _weapon.Id : "at_rifle_ap",
                        ShellType = AmmoShellType.AP,
                        CaliberMm = _weapon != null && _weapon.CaliberMm > 0f ? _weapon.CaliberMm : 14.5f,
                        MuzzleVelocityMs = speed,
                        PenAt100mMm = 36f,
                        PenAt500mMm = 24f,
                        PenAt1000mMm = 14f,
                        BaseDamage = 88f,
                        BlastRadiusMeters = 0f
                    };
                    projMgr.SpawnOrdnance(atSpec, muzzlePos, worldFireDirection.normalized * speed, Faction, RuntimeUnitId, 0.0006f);
                }
                else
                {
                    Vector3 finalDir = worldFireDirection;
                    if (_weapon != null && string.Equals(_weapon.Category, "SMG", StringComparison.OrdinalIgnoreCase))
                    {
                        float spread = 0.018f;
                        Vector3 cone = new Vector3(
                            Mathf.Sin(Time.time * 47.3f + CurrentAmmo * 3.1f) * spread,
                            Mathf.Cos(Time.time * 39.7f + CurrentAmmo * 2.7f) * spread * 0.85f,
                            Mathf.Sin(Time.time * 53.1f + CurrentAmmo * 1.9f) * spread);
                        finalDir = (finalDir.normalized + cone).normalized;
                        if (IsPlayerControlled)
                        {
                            LookPitchDeg = Mathf.Clamp(LookPitchDeg - 0.55f, -65f, 65f);
                        }
                    }
                    float dmgOverride = MemberRole == SquadMemberRole.Sniper ? 78f : 0f;
                    projMgr.SpawnWeaponBullet(_weapon, muzzlePos, finalDir, Faction, RuntimeUnitId, dmgOverride);
                }
            }

            if (NomonhanAudioManager.Instance != null)
            {
                float cal = _weapon != null ? _weapon.CaliberMm : 7.62f;
                if (IsIndirectFireMode)
                {
                    NomonhanAudioManager.Instance.PlayCannonFire3D(GetMuzzleWorldPosition(), 50f, IsPlayerControlled);
                }
                else
                {
                    NomonhanAudioManager.Instance.PlayWeaponShot3D(GetMuzzleWorldPosition(), IsAutomaticWeapon(), cal, IsPlayerControlled);
                }
            }

            if (CurrentAmmo <= 0)
            {
                StartReload();
            }

            return true;
        }

        public bool UseMedkit()
        {
            if (!IsAlive || MedkitsRemaining <= 0 || _medkitCooldownTimer > 0f || Health >= MaxHealth - 0.5f)
            {
                return false;
            }
            MedkitsRemaining--;
            _medkitCooldownTimer = 1.2f;
            Health = Mathf.Min(MaxHealth, Health + 55f);
            SuppressionLevel = Mathf.Max(0f, SuppressionLevel - 0.35f);
            if (NomonhanAudioManager.Instance != null)
            {
                NomonhanAudioManager.Instance.PlayUiClick2D();
            }
            return true;
        }

        public bool ThrowGrenadeAt(Vector3 target)
        {
            if (!IsAlive || GrenadesRemaining <= 0 || _grenadeCooldownTimer > 0f) return false;
            var manager = NomonhanBattleManager.Instance;
            if (manager == null || manager.Projectiles == null) return false;
            Vector3 origin = transform.position + Vector3.up * 1.2f;
            Vector3 delta = target - origin;
            float distance = new Vector2(delta.x, delta.z).magnitude;
            if (distance < 10f || distance > 45f) return false;
            foreach (var friendly in _activeSoldiers)
                if (friendly != this && friendly.IsAlive && friendly.Faction == Faction && Vector3.Distance(friendly.transform.position, target) < 9f) return false;
            float flight = Mathf.Max(0.8f, distance / 18f);
            Vector3 velocity = delta / flight + Vector3.up * (4.905f * flight);
            GrenadesRemaining--; _grenadeCooldownTimer = 10f;
            manager.Projectiles.SpawnOrdnance(new ShellSpec { Id = "ai_grenade", ShellType = AmmoShellType.MortarHE, CaliberMm = 50f, BaseDamage = 155f, BlastRadiusMeters = 7f }, origin, velocity, Faction, RuntimeUnitId, 0.0001f);
            return true;
        }

        public bool ThrowGrenade()
        {
            if (!IsAlive || GrenadesRemaining <= 0 || _grenadeCooldownTimer > 0f)
            {
                return false;
            }
            BallisticProjectileManager projMgr = NomonhanBattleManager.Instance != null
                ? NomonhanBattleManager.Instance.Projectiles
                : null;
            if (projMgr == null)
            {
                return false;
            }

            GrenadesRemaining--;
            _grenadeCooldownTimer = 1.4f;

            Vector3 throwOrigin = transform.position + Vector3.up * (_smoothedEyeHeight - 0.1f) + transform.forward * 0.45f;
            Quaternion throwRot = Quaternion.Euler(Mathf.Clamp(LookPitchDeg - 14f, -75f, 45f), transform.eulerAngles.y, 0f);
            Vector3 throwVel = (throwRot * Vector3.forward) * 21f;

            ShellSpec fragSpec = new ShellSpec
            {
                Id = Faction == FactionId.IJA ? "ija_type97_grenade" : "ussr_rgd33_grenade",
                ShellType = AmmoShellType.MortarHE,
                CaliberMm = 50f,
                MuzzleVelocityMs = 21f,
                PenAt100mMm = 10f,
                PenAt500mMm = 10f,
                PenAt1000mMm = 10f,
                BaseDamage = 155f,
                BlastRadiusMeters = 7.5f
            };
            projMgr.SpawnOrdnance(fragSpec, throwOrigin, throwVel, Faction, RuntimeUnitId, 0.002f);
            if (NomonhanAudioManager.Instance != null)
            {
                NomonhanAudioManager.Instance.PlayUiClick2D();
            }
            return true;
        }

        public void StartReload()
        {
            if (IsReloading || CurrentAmmo >= MaxAmmo)
            {
                return;
            }
            _reloadTimer = _weapon != null && _weapon.ReloadTimeSec > 0.1f ? _weapon.ReloadTimeSec : 2.8f;
        }

        private Vector3 ComputePlayerFireDirection()
        {
            if (IsIndirectFireMode)
            {
                float elevDeg = ComputeIndirectElevationDeg(
                    IndirectDialRangeMeters,
                    _weapon != null && _weapon.MuzzleVelocityMs > 10f ? _weapon.MuzzleVelocityMs : 158f);
                Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
                if (flatForward.sqrMagnitude < 0.01f)
                {
                    flatForward = Vector3.forward;
                }
                return (flatForward * Mathf.Cos(elevDeg * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(elevDeg * Mathf.Deg2Rad)).normalized;
            }

            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.CameraRig != null)
                return NomonhanBattleManager.Instance.CameraRig.GetFireDirection(GetMuzzleWorldPosition(), _weapon != null ? _weapon.MuzzleVelocityMs : 750f);
            Quaternion aimRot = Quaternion.Euler(LookPitchDeg, transform.eulerAngles.y, 0f);
            return (aimRot * Vector3.forward).normalized;
        }

        private Vector3 ComputeCrosshairOrderPoint()
        {
            Vector3 eye = transform.position + Vector3.up * _smoothedEyeHeight;
            Vector3 dir = (Quaternion.Euler(LookPitchDeg, transform.eulerAngles.y, 0f) * Vector3.forward).normalized;
            RaycastHit hit;
            if (Physics.Raycast(eye, dir, out hit, 600f))
            {
                return hit.point;
            }

            Vector3 fallback = eye + dir * 90f;
            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.TerrainHeightSampler != null)
            {
                fallback.y = NomonhanBattleManager.Instance.TerrainHeightSampler(fallback);
            }
            else
            {
                fallback.y = transform.position.y;
            }
            return fallback;
        }

        private Vector3 GetMuzzleWorldPosition()
        {
            if (_muzzleTransform != null)
            {
                return _muzzleTransform.position;
            }
            return transform.position + Vector3.up * (_smoothedEyeHeight - 0.12f) + transform.forward * 0.55f;
        }

        private bool IsAutomaticWeapon()
        {
            return _weapon != null && _weapon.FireRateRpm >= 200f;
        }

        private IPossessableEntity ScanNearestEnemy()
        {
            IPossessableEntity best = null;
            float bestDistSq = float.MaxValue;

            if (NomonhanBattleManager.Instance != null)
            {
                var all = NomonhanBattleManager.Instance.GetAllEntities();
                for (int i = 0; i < all.Count; i++)
                {
                    IPossessableEntity ent = all[i];
                    if (ent == null || !ent.IsAlive || ent.Faction == Faction || ent.Faction == FactionId.Neutral) continue;
                    if (ent.Category != UnitCategory.FieldArtillery && !(MemberRole == SquadMemberRole.AntiTank && (ent.Category == UnitCategory.Tank || ent.Category == UnitCategory.ArmoredCar))) continue;
                    if (ent.EntityTransform == null) continue;
                    float dSq = (ent.EntityTransform.position - transform.position).sqrMagnitude;
                    if (dSq < 500f * 500f && dSq < bestDistSq && CombatAim.CanSee(GetMuzzleWorldPosition(), ent, RuntimeUnitId))
                    {
                        bestDistSq = dSq;
                        best = ent;
                    }
                }
                if (best != null) return best;
            }

            var mgr = NomonhanBattleManager.Instance;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _activeSoldiers.Count; i++)
            {
                SoldierController other = _activeSoldiers[i];
                if (other == null || !other.IsAlive || other.Faction == Faction || other.Faction == FactionId.Neutral)
                {
                    continue;
                }
                float d = Vector3.Distance(other.transform.position, transform.position);
                if (d >= 650f) continue;
                int claims = mgr != null ? mgr.GetAiTargetClaimCount(other.RuntimeUnitId) : 0;
                float crowdPenalty = claims > 2 ? (claims - 2) * 28f : 0f;
                float score = d + crowdPenalty;
                if (score < bestScore && CombatAim.CanSee(GetMuzzleWorldPosition(), other, RuntimeUnitId))
                {
                    bestScore = score;
                    best = other;
                }
            }

            return best;
        }

        private void AnimateSoldierBody(float dt)
        {
            if (_visualBodyRoot != null)
            {
                if (CurrentStance == SoldierStance.Prone)
                {
                    _visualBodyRoot.localScale = Vector3.one;
                    _visualBodyRoot.localPosition = new Vector3(0f, 0.20f, -0.55f);
                    _visualBodyRoot.localRotation = Quaternion.Euler(82f, 0f, 0f);
                }
                else
                {
                    float scaleY = (CurrentStance == SoldierStance.Standing && !IsWeaponDeployed && !IsDeploying) ? 1.0f : 0.74f;
                    float bobY = _currentSpeedKmh > 0.5f
                        ? Mathf.Abs(Mathf.Sin(_walkCyclePhase)) * 0.045f
                        : 0f;
                    _visualBodyRoot.localScale = new Vector3(1f, scaleY, 1f);
                    _visualBodyRoot.localPosition = new Vector3(0f, bobY, 0f);
                    _visualBodyRoot.localRotation = Quaternion.identity;
                }
            }

            float strideAmplitude = 0f;
            if (_currentSpeedKmh > 0.4f && CurrentStance != SoldierStance.Prone)
            {
                float freq = Mathf.Clamp(_currentSpeedKmh * 1.55f, 4.2f, 12.5f);
                _walkCyclePhase += dt * freq;
                strideAmplitude = CurrentStance == SoldierStance.Standing
                    ? Mathf.Clamp(_currentSpeedKmh * 1.6f, 12f, 34f)
                    : 18f;
            }

            float legSwing = strideAmplitude > 0.01f ? Mathf.Sin(_walkCyclePhase) * strideAmplitude : 0f;
            if (_leftHipPivot != null)
            {
                _leftHipPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
            }
            if (_rightHipPivot != null)
            {
                _rightHipPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
            }

            if (IsWeaponDeployed && _heavyGunPivot != null)
                _heavyGunPivot.localRotation = Quaternion.Euler(Mathf.Clamp(LookPitchDeg, -25f, 25f), 0f, 0f);
            float aimPitch = IsPlayerControlled && CurrentStance != SoldierStance.Prone
                ? Mathf.Clamp(LookPitchDeg * 0.55f, -30f, 30f)
                : 0f;
            float armBob = strideAmplitude > 0.01f ? Mathf.Cos(_walkCyclePhase) * 3.5f : 0f;

            if (IsReloading)
            {
                float reloadWave = Mathf.Sin(ReloadProgress01 * Mathf.PI * 2f) * 18f;
                if (_weaponMountPivot != null)
                {
                    _weaponMountPivot.localRotation = Quaternion.Euler(-26f, 12f, 22f);
                }
                if (_leftArmPivot != null)
                {
                    _leftArmPivot.localRotation = Quaternion.Euler(34f + reloadWave, 22f, 0f);
                }
                if (_rightArmPivot != null)
                {
                    _rightArmPivot.localRotation = Quaternion.Euler(18f, -12f, 0f);
                }
            }
            else if (IsWeaponDeployed || IsDeploying)
            {
                if (_weaponMountPivot != null)
                {
                    _weaponMountPivot.localRotation = Quaternion.identity;
                }
                if (_leftArmPivot != null)
                {
                    _leftArmPivot.localRotation = Quaternion.Euler(46f, 10f, 0f);
                }
                if (_rightArmPivot != null)
                {
                    _rightArmPivot.localRotation = Quaternion.Euler(46f, -10f, 0f);
                }
            }
            else
            {
                if (_weaponMountPivot != null)
                {
                    _weaponMountPivot.localRotation = Quaternion.Euler(aimPitch + armBob * 0.35f, 0f, 0f);
                }
                if (_leftArmPivot != null)
                {
                    _leftArmPivot.localRotation = Quaternion.Euler(12f + aimPitch + armBob, 14f, 0f);
                }
                if (_rightArmPivot != null)
                {
                    _rightArmPivot.localRotation = Quaternion.Euler(10f + aimPitch - armBob, -8f, 0f);
                }
            }
        }

        private void SnapToGround()
        {
            if (IsMountedOnTruck) return;
            Vector3 p = transform.position;
            p.x = Mathf.Clamp(p.x, 15f, 1185f);
            p.z = Mathf.Clamp(p.z, 15f, 1185f);

            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.TerrainHeightSampler != null)
            {
                p.y = NomonhanBattleManager.Instance.TerrainHeightSampler(p);
            }
            transform.position = p;
        }

        private void UpdateColliderForStance(SoldierStance stance)
        {
            if (_capsule == null)
            {
                return;
            }

            switch (stance)
            {
                case SoldierStance.Standing:
                    _capsule.height = 1.8f;
                    _capsule.radius = 0.32f;
                    _capsule.center = new Vector3(0f, 0.9f, 0f);
                    break;
                case SoldierStance.Crouching:
                    _capsule.height = 1.2f;
                    _capsule.radius = 0.34f;
                    _capsule.center = new Vector3(0f, 0.6f, 0f);
                    break;
                case SoldierStance.Prone:
                    _capsule.height = 0.55f;
                    _capsule.radius = 0.35f;
                    _capsule.center = new Vector3(0f, 0.28f, 0f);
                    break;
            }
        }

        private void HandleDeath()
        {
            _activeSoldiers.Remove(this);
            bool wasPlayer = IsPlayerControlled;
            IsPlayerControlled = false;

            if (OwningSquad != null)
            {
                OwningSquad.NotifyMemberDied(this);
            }

            if (NomonhanBattleManager.Instance != null)
            {
                NomonhanBattleManager.Instance.NotifyEntityKilled(this, wasPlayer);
            }

            gameObject.SetActive(false);
        }
    }
}
