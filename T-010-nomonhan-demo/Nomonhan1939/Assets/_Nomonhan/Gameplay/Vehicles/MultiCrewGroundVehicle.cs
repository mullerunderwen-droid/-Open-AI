using System.Collections.Generic;
using Nomonhan.Core;
using Nomonhan.Data;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public sealed class MultiCrewGroundVehicle : MonoBehaviour, IPossessableEntity
    {
        private VehicleDefinition _definition;
        private VehicleDamageController _damage;
        private readonly List<ShellDefinition> _shells = new List<ShellDefinition>(4);
        private WeaponDefinition _coaxMg;
        private int _selectedShellIndex;

        private float _reloadTimer;
        private float _coaxCooldownTimer;
        private float _currentSpeedMs;
        private float _turretLocalYawDeg;
        private float _gunElevationDeg;
        private float _wheelSpinAngleDeg;

        private float _aiScanTimer;
        private IPossessableEntity _aiTarget;
        private readonly List<Vec3> _navPath = new List<Vec3>(32);
        private int _navWaypointIdx;
        private Vector3 _navGoal;
        private float _navReplanTimer;
        private float _aiStuckTimer;
        private float _aiReverseTimer;
        private Vector3 _aiProgressPos;

        public Transform TurretPivot { get; private set; }
        public Transform GunBarrelPivot { get; private set; }
        public Transform MuzzlePoint { get; private set; }
        public Transform WheelsRoot { get; private set; }
        public Transform LeftTrack { get; private set; }
        public Transform RightTrack { get; private set; }

        public int RuntimeUnitId { get; private set; }
        public FactionId Faction { get; private set; }
        public UnitCategory Category { get; private set; } = UnitCategory.Tank;
        public string DefinitionId { get; private set; } = string.Empty;
        public string DisplayName { get; private set; } = "Tank";
        public float Health => _damage != null ? _damage.Health : 0f;
        public float MaxHealth => _damage != null ? _damage.MaxHealth : 260f;
        public float SuppressionLevel { get; private set; }
        public bool IsAlive => _damage != null && _damage.IsAlive;
        public bool IsPlayerControlled { get; private set; }
        public int? SquadId => null;
        public Transform EntityTransform => transform;

        public CrewSeatRole ActiveSeat { get; private set; } = CrewSeatRole.Commander;
        public SquadOrderType ActiveSquadOrder => SquadOrderType.AttackTarget;
        public int SquadAliveCount => IsAlive ? 3 : 0;

        public ShellDefinition CurrentShell =>
            (_shells.Count > 0 && _selectedShellIndex >= 0 && _selectedShellIndex < _shells.Count)
                ? _shells[_selectedShellIndex]
                : null;

        public string ActiveWeaponOrShellName => CurrentShell != null ? CurrentShell.Name : "Cannon";
        public AmmoShellType ActiveShellType => CurrentShell != null
            ? GameplayHierarchyUtil.ParseShellType(CurrentShell.ShellType)
            : AmmoShellType.AP;
        public int CurrentAmmo { get; private set; } = 48;
        public int MaxAmmo => 48;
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
        public float SpeedKmh => Mathf.Abs(_currentSpeedMs) * 3.6f;
        public float AltitudeMeters => transform.position.y;
        public float TurretYawDeg => _turretLocalYawDeg;
        public float GunPitchDeg => _gunElevationDeg;
        public float IndirectRangeOrElevation => _gunElevationDeg;
        public bool IsIndirectFireMode => false;
        public bool IsEngineDamaged => _damage != null && _damage.IsEngineDestroyed;
        public bool IsMobilityDamaged => _damage != null && _damage.IsMobilityDestroyed;
        public bool IsTurretDamaged => _damage != null && _damage.IsTurretJammed;
        public VehicleDamageController DamageController => _damage;

        public void Configure(
            int runtimeUnitId,
            FactionId faction,
            VehicleDefinition def,
            HistoricalDatabase db)
        {
            RuntimeUnitId = runtimeUnitId;
            Faction = faction;
            _definition = def;
            DefinitionId = def != null ? def.Id : "vehicle";
            DisplayName = def != null ? def.Name : "Armored Vehicle";
            Category = (def != null && string.Equals(def.VehicleType, "ArmoredCar", System.StringComparison.OrdinalIgnoreCase))
                ? UnitCategory.ArmoredCar
                : UnitCategory.Tank;

            TurretPivot = GameplayHierarchyUtil.FindChildRecursive(transform, "TurretPivot");
            GunBarrelPivot = GameplayHierarchyUtil.FindChildRecursive(transform, "GunBarrelPivot");
            MuzzlePoint = GameplayHierarchyUtil.FindChildRecursive(transform, "MuzzlePoint");
            WheelsRoot = GameplayHierarchyUtil.FindChildRecursive(transform, "WheelsRoot");
            LeftTrack = GameplayHierarchyUtil.FindChildRecursive(transform, "LeftTrack");
            RightTrack = GameplayHierarchyUtil.FindChildRecursive(transform, "RightTrack");

            _shells.Clear();
            if (def != null && db != null && def.MainShellIds != null)
            {
                for (int i = 0; i < def.MainShellIds.Count; i++)
                {
                    ShellDefinition sDef;
                    if (db.Shells.TryGetValue(def.MainShellIds[i], out sDef))
                    {
                        _shells.Add(sDef);
                    }
                }
            }
            if (def != null && db != null && !string.IsNullOrEmpty(def.CoaxialMgId))
            {
                db.Weapons.TryGetValue(def.CoaxialMgId, out _coaxMg);
            }

            BoxCollider hullCol = GetComponent<BoxCollider>();
            if (hullCol == null)
            {
                hullCol = gameObject.AddComponent<BoxCollider>();
                hullCol.size = new Vector3(2.25f, 1.95f, 4.65f);
                hullCol.center = new Vector3(0f, 1.0f, 0f);
            }

            _damage = GetComponent<VehicleDamageController>();
            if (_damage == null)
            {
                _damage = gameObject.AddComponent<VehicleDamageController>();
            }
            float hp = Category == UnitCategory.ArmoredCar ? 190f : (def != null && def.ArmorFrontMm >= 22f ? 320f : 250f);
            _damage.ConfigureForVehicle(def, faction, TurretPivot, hp);
            _damage.OnVehicleDestroyed -= HandleVehicleDestroyed;
            _damage.OnVehicleDestroyed += HandleVehicleDestroyed;

            ActiveSeat = CrewSeatRole.Commander;
            CurrentAmmo = MaxAmmo;
            _selectedShellIndex = 0;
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
            if (seat == CrewSeatRole.Driver || seat == CrewSeatRole.Gunner || seat == CrewSeatRole.Commander)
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
            _reloadTimer = GetReloadDurationSec() * 0.65f;
        }

        public void SelectShellType(AmmoShellType desiredType)
        {
            for (int i = 0; i < _shells.Count; i++)
            {
                if (GameplayHierarchyUtil.ParseShellType(_shells[i].ShellType) == desiredType)
                {
                    if (_selectedShellIndex != i)
                    {
                        _selectedShellIndex = i;
                        _reloadTimer = GetReloadDurationSec() * 0.5f;
                    }
                    return;
                }
            }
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
            if (_coaxCooldownTimer > 0f)
            {
                _coaxCooldownTimer = Mathf.Max(0f, _coaxCooldownTimer - dt);
            }
            SuppressionLevel = Mathf.Max(0f, SuppressionLevel - 0.35f * dt);

            if (IsPlayerControlled)
            {
                if (!NomonhanBattleManager.IsGameplayInputBlocked)
                {
                    TickPlayerControl(dt);
                }
                else
                {
                    StepHullDriving(0f, 0f, dt);
                }
            }
            else
            {
                TickAiControl(dt);
            }

            ApplyArticulatedPivots(dt);
            ConformToTerrain(dt);
        }

        private const KeyCode KeySeatDriverF1 = (KeyCode)282;
        private const KeyCode KeySeatGunnerF2 = (KeyCode)283;
        private const KeyCode KeySeatCommanderF3 = (KeyCode)284;

        private void TickPlayerControl(float dt)
        {
            if (Input.GetKeyDown(KeySeatDriverF1))
            {
                SwitchSeat(CrewSeatRole.Driver);
            }
            else if (Input.GetKeyDown(KeySeatGunnerF2))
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

            // Hull driving works in Driver, Gunner, and Commander seats for fluid single-player control
            float throttleInput = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            float steerInput = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            StepHullDriving(throttleInput, steerInput, dt);

            if (ActiveSeat == CrewSeatRole.Gunner || ActiveSeat == CrewSeatRole.Commander)
            {
                float traverseRate = GetTurretTraverseRateDegPerSec();
                float mouseYawInput = Input.GetAxis("Mouse X") * 2.2f;
                float mousePitchInput = Input.GetAxis("Mouse Y") * 1.8f;

                if (!IsTurretDamaged)
                {
                    float maxStep = traverseRate * dt;
                    _turretLocalYawDeg = NormalizeSignedAngle(_turretLocalYawDeg + Mathf.Clamp(mouseYawInput, -maxStep * 2.5f, maxStep * 2.5f));
                }

                float minElev = _definition != null ? _definition.GunElevationMinDeg : -10f;
                float maxElev = _definition != null ? _definition.GunElevationMaxDeg : 20f;
                _gunElevationDeg = Mathf.Clamp(_gunElevationDeg + mousePitchInput, minElev, maxElev);

                if (Input.GetMouseButtonDown(0))
                {
                    TryFireMainCannon();
                }

                if (Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftAlt))
                {
                    TryFireCoaxialMg();
                }
            }
        }

        private void TickAiControl(float dt)
        {
            _aiScanTimer -= dt;
            if (_aiScanTimer <= 0f)
            {
                _aiScanTimer = 0.65f + (RuntimeUnitId % 4) * 0.12f;
                _aiTarget = AcquireBestEnemyTarget();
            }

            // Advance toward contested sector while keeping combat standoff distance
            Vector3 desiredMovePoint = ChooseSectorAdvancePoint();
            Vector3 toDest = desiredMovePoint - transform.position;
            toDest.y = 0f;

            bool supportPosition = _aiTarget != null && _aiTarget.IsAlive && Vector3.Distance(transform.position, _aiTarget.EntityTransform.position) < 210f;
            if (_aiReverseTimer > 0f)
            {
                _aiReverseTimer -= dt;
                StepHullDriving(-0.65f, (RuntimeUnitId % 2 == 0) ? 0.85f : -0.85f, dt);
            }
            else if (toDest.magnitude > 28f && !supportPosition)
            {
                _aiStuckTimer += dt;
                if (_aiStuckTimer > 2.8f)
                {
                    if (Vector3.Distance(transform.position, _aiProgressPos) < 1.2f)
                    {
                        _aiReverseTimer = 1.0f;
                        _navReplanTimer = 0f;
                        TacticalNavGrid navStuck = NomonhanBattleManager.Instance != null ? NomonhanBattleManager.Instance.NavGrid : null;
                        if (navStuck != null)
                        {
                            Vector3 ahead = transform.position + transform.forward * 6f;
                            navStuck.AddDynamicBlockPenalty(ahead.x, ahead.z, 12f);
                        }
                    }
                    _aiProgressPos = transform.position;
                    _aiStuckTimer = 0f;
                }
                Vector3 steerTarget = desiredMovePoint;
                TacticalNavGrid nav = NomonhanBattleManager.Instance != null ? NomonhanBattleManager.Instance.NavGrid : null;
                if (nav != null)
                {
                    _navReplanTimer -= dt;
                    if (_navPath.Count == 0 || _navWaypointIdx >= _navPath.Count || Vector3.Distance(_navGoal, desiredMovePoint) > 18f || _navReplanTimer <= 0f)
                    {
                        _navGoal = desiredMovePoint;
                        _navReplanTimer = 5.0f;
                        nav.FindPath(GameplayHierarchyUtil.ToCoreVec3(transform.position), GameplayHierarchyUtil.ToCoreVec3(desiredMovePoint), _navPath, (RuntimeUnitId % 3) - 1);
                        _navWaypointIdx = 0;
                    }
                    while (_navWaypointIdx < _navPath.Count)
                    {
                        Vector3 wp = GameplayHierarchyUtil.ToUnityVector3(_navPath[_navWaypointIdx]);
                        Vector3 wpDelta = wp - transform.position;
                        wpDelta.y = 0f;
                        if (wpDelta.magnitude < 9f && _navWaypointIdx < _navPath.Count - 1)
                        {
                            _navWaypointIdx++;
                            continue;
                        }
                        steerTarget = wp;
                        break;
                    }
                }

                Vector3 steerDelta = steerTarget - transform.position;
                steerDelta.y = 0f;
                Vector3 desiredDir = steerDelta.sqrMagnitude > 0.25f ? steerDelta.normalized : toDest.normalized;
                float signedAngle = Vector3.SignedAngle(transform.forward, desiredDir, Vector3.up);
                float steer = Mathf.Clamp(signedAngle / 35f, -1f, 1f);
                float throttle = Mathf.Abs(signedAngle) > 65f ? 0.25f : 0.75f;
                StepHullDriving(throttle, steer, dt);
            }
            else
            {
                StepHullDriving(0f, 0f, dt);
            }

            if (_aiTarget != null && _aiTarget.IsAlive && _aiTarget.EntityTransform != null)
            {
                bool targetIsArmored = _aiTarget.Category == UnitCategory.Tank || _aiTarget.Category == UnitCategory.ArmoredCar;
                SelectShellType(targetIsArmored ? AmmoShellType.AP : AmmoShellType.HE);

                Vector3 targetWorld = _aiTarget.EntityTransform.position + Vector3.up * 1.1f;
                Vector3 muzzleOrigin = GetMuzzleWorldPosition();
                float dist = Vector3.Distance(muzzleOrigin, targetWorld);
                float shellSpeed = CurrentShell != null && CurrentShell.MuzzleVelocityMs > 50f ? CurrentShell.MuzzleVelocityMs : 650f;
                float timeOfFlight = dist / shellSpeed;
                Vector3 compensatedTarget = targetWorld + Vector3.up * (0.5f * 9.81f * timeOfFlight * timeOfFlight);

                Vector3 localAimDir = transform.InverseTransformDirection((compensatedTarget - muzzleOrigin).normalized);
                float desiredYaw = Mathf.Atan2(localAimDir.x, localAimDir.z) * Mathf.Rad2Deg;
                float horizMag = Mathf.Sqrt(localAimDir.x * localAimDir.x + localAimDir.z * localAimDir.z);
                float desiredPitch = Mathf.Atan2(localAimDir.y, Mathf.Max(0.001f, horizMag)) * Mathf.Rad2Deg;

                if (!IsTurretDamaged)
                {
                    _turretLocalYawDeg = Mathf.MoveTowardsAngle(_turretLocalYawDeg, desiredYaw, GetTurretTraverseRateDegPerSec() * dt);
                }

                float minElev = _definition != null ? _definition.GunElevationMinDeg : -10f;
                float maxElev = _definition != null ? _definition.GunElevationMaxDeg : 20f;
                _gunElevationDeg = Mathf.MoveTowards(_gunElevationDeg, Mathf.Clamp(desiredPitch, minElev, maxElev), 18f * dt);

                float yawErr = Mathf.Abs(Mathf.DeltaAngle(_turretLocalYawDeg, desiredYaw));
                if (yawErr < 1.5f && Mathf.Abs(_gunElevationDeg - desiredPitch) < 1f && dist < 850f)
                {
                    if (!TryFireMainCannon() && !targetIsArmored && dist < 350f)
                    {
                        TryFireCoaxialMg();
                    }
                }
            }
        }

        private void StepHullDriving(float throttleInput, float steerInput, float dt)
        {
            float maxSpeedMs = (_definition != null && _definition.TopSpeedKmh > 5f ? _definition.TopSpeedKmh : 38f) / 3.6f;
            if (IsEngineDamaged)
            {
                maxSpeedMs = 0f;
            }
            else if (IsMobilityDamaged)
            {
                maxSpeedMs *= 0.22f;
            }

            float targetSpeed = throttleInput * (throttleInput >= 0f ? maxSpeedMs : maxSpeedMs * 0.45f);
            float accel = Mathf.Abs(targetSpeed) > Mathf.Abs(_currentSpeedMs) ? 4.8f : 8.5f;
            _currentSpeedMs = Mathf.MoveTowards(_currentSpeedMs, targetSpeed, accel * dt);

            float turnDegPerSec = Category == UnitCategory.ArmoredCar ? 42f : 34f;
            if (IsMobilityDamaged)
            {
                turnDegPerSec *= 0.35f;
            }
            if (!IsEngineDamaged)
            {
                float reverseFlip = _currentSpeedMs < -0.2f ? -1f : 1f;
                transform.Rotate(0f, steerInput * turnDegPerSec * reverseFlip * dt, 0f, Space.Self);
            }

            Vector3 before = transform.position;
            Vector3 desiredMove = transform.forward * (_currentSpeedMs * dt);
            Vector3 safeMove = CombatAim.SlideMoveAgainstWalls(before, desiredMove, 1.85f, 1.15f, transform);
            if (safeMove.sqrMagnitude < desiredMove.sqrMagnitude * 0.15f && Mathf.Abs(_currentSpeedMs) > 0.5f)
            {
                _currentSpeedMs = 0f;
            }
            transform.position += safeMove;
            ResolveRunOver(before, transform.position);
        }

        public void ResolveRunOver(Vector3 from, Vector3 to)
        {
            Vector3 travel = to - from;
            if (travel.sqrMagnitude < 0.0001f) return;
            var soldiers = SoldierController.ActiveSoldiers;
            for (int i = soldiers.Count - 1; i >= 0; i--)
            {
                var soldier = soldiers[i];
                if (!soldier.IsAlive || soldier.Faction == Faction) continue;
                Vector3 center = soldier.transform.position;
                float t = Mathf.Clamp01(Vector3.Dot(center - from, travel) / travel.sqrMagnitude);
                Vector3 closest = from + travel * t;
                Vector3 local = transform.InverseTransformDirection(center - closest);
                if (Mathf.Abs(local.x) > 1.55f || Mathf.Abs(local.z) > 2.5f || Mathf.Abs(local.y) > 1.8f) continue;
                if (NomonhanBattleManager.Instance != null) NomonhanBattleManager.Instance.RecordDamageSource(soldier.RuntimeUnitId, RuntimeUnitId);
                soldier.ApplyDirectDamage(200f, closest, Faction);
            }
        }

        public bool TryFireMainCannon()
        {
            if (!IsAlive || IsReloading || CurrentAmmo <= 0 || CurrentShell == null)
            {
                return false;
            }

            ApplyArticulatedPivots(0f);
            CurrentAmmo--;
            _reloadTimer = GetReloadDurationSec();

            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.Projectiles != null)
            {
                Vector3 muzzlePos = GetMuzzleWorldPosition();
                Vector3 fireDir = GetBarrelForwardDirection();
                if (IsPlayerControlled && !IsIndirectFireMode && NomonhanBattleManager.Instance.CameraRig != null)
                    fireDir = NomonhanBattleManager.Instance.CameraRig.GetFireDirection(muzzlePos, CurrentShell.MuzzleVelocityMs);
                NomonhanBattleManager.Instance.Projectiles.SpawnShell(
                    CurrentShell,
                    muzzlePos,
                    fireDir,
                    Faction,
                    RuntimeUnitId);
            }

            if (NomonhanAudioManager.Instance != null)
            {
                float cal = CurrentShell != null ? CurrentShell.CaliberMm : 45f;
                NomonhanAudioManager.Instance.PlayCannonFire3D(GetMuzzleWorldPosition(), cal, IsPlayerControlled);
            }

            return true;
        }

        public bool TryFireCoaxialMg()
        {
            if (!IsAlive || _coaxCooldownTimer > 0f || _coaxMg == null)
            {
                return false;
            }

            ApplyArticulatedPivots(0f);
            float rpm = _coaxMg.FireRateRpm > 60f ? _coaxMg.FireRateRpm : 500f;
            _coaxCooldownTimer = 60f / rpm;

            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.Projectiles != null)
            {
                Vector3 muzzlePos = GetMuzzleWorldPosition() + transform.right * 0.18f;
                Vector3 fireDir = GetBarrelForwardDirection();
                if (IsPlayerControlled && NomonhanBattleManager.Instance.CameraRig != null)
                    fireDir = NomonhanBattleManager.Instance.CameraRig.GetFireDirection(muzzlePos, _coaxMg.MuzzleVelocityMs);
                NomonhanBattleManager.Instance.Projectiles.SpawnWeaponBullet(
                    _coaxMg,
                    muzzlePos,
                    fireDir,
                    Faction,
                    RuntimeUnitId);
            }

            if (NomonhanAudioManager.Instance != null)
            {
                NomonhanAudioManager.Instance.PlayWeaponShot3D(GetMuzzleWorldPosition(), true, 7.62f, IsPlayerControlled);
            }

            return true;
        }

        private void ApplyArticulatedPivots(float dt)
        {
            if (TurretPivot != null)
            {
                TurretPivot.localRotation = Quaternion.Euler(0f, _turretLocalYawDeg, 0f);
            }

            if (GunBarrelPivot != null)
            {
                GunBarrelPivot.localRotation = Quaternion.Euler(-_gunElevationDeg, 0f, 0f);
            }

            if (Mathf.Abs(_currentSpeedMs) > 0.05f && WheelsRoot != null)
            {
                _wheelSpinAngleDeg = (_wheelSpinAngleDeg + _currentSpeedMs * 180f * dt) % 360f;
                int childCount = WheelsRoot.childCount;
                for (int i = 0; i < childCount; i++)
                {
                    WheelsRoot.GetChild(i).localRotation = Quaternion.Euler(_wheelSpinAngleDeg, 0f, 0f);
                }
            }
        }

        private void ConformToTerrain(float dt)
        {
            Vector3 p = transform.position;
            p.x = Mathf.Clamp(p.x, 20f, 1180f);
            p.z = Mathf.Clamp(p.z, 20f, 1180f);

            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.TerrainHeightSampler != null)
            {
                System.Func<Vector3, float> sampler = NomonhanBattleManager.Instance.TerrainHeightSampler;
                p.y = sampler(p);

                Vector3 fwdPt = p + transform.forward * 2.0f;
                Vector3 backPt = p - transform.forward * 2.0f;
                Vector3 rightPt = p + transform.right * 1.1f;
                Vector3 leftPt = p - transform.right * 1.1f;
                fwdPt.y = sampler(fwdPt);
                backPt.y = sampler(backPt);
                rightPt.y = sampler(rightPt);
                leftPt.y = sampler(leftPt);

                Vector3 tangentFwd = (fwdPt - backPt).normalized;
                Vector3 tangentRight = (rightPt - leftPt).normalized;
                Vector3 terrainUp = Vector3.Cross(tangentFwd, tangentRight).normalized;
                if (terrainUp.y < 0f)
                {
                    terrainUp = -terrainUp;
                }
                if (terrainUp.sqrMagnitude > 0.2f)
                {
                    Vector3 projectedFwd = Vector3.ProjectOnPlane(transform.forward, terrainUp).normalized;
                    if (projectedFwd.sqrMagnitude > 0.1f)
                    {
                        Quaternion aligned = Quaternion.LookRotation(projectedFwd, terrainUp);
                        transform.rotation = Quaternion.Slerp(transform.rotation, aligned, Mathf.Clamp01(dt * 8f));
                    }
                }
            }

            transform.position = p;
        }

        private Vector3 GetMuzzleWorldPosition()
        {
            if (MuzzlePoint != null)
            {
                return MuzzlePoint.position;
            }
            if (GunBarrelPivot != null)
            {
                return GunBarrelPivot.position + GunBarrelPivot.forward * 1.8f;
            }
            return transform.position + Vector3.up * 1.55f + transform.forward * 2.4f;
        }

        private Vector3 GetBarrelForwardDirection()
        {
            if (GunBarrelPivot != null)
            {
                return GunBarrelPivot.forward.normalized;
            }
            Quaternion worldRot = transform.rotation * Quaternion.Euler(-_gunElevationDeg, _turretLocalYawDeg, 0f);
            return (worldRot * Vector3.forward).normalized;
        }

        private float GetReloadDurationSec()
        {
            if (_definition != null && _definition.ReloadSec > 0.2f)
            {
                return _definition.ReloadSec;
            }
            return CurrentShell != null && CurrentShell.ReloadTimeSec > 0.2f ? CurrentShell.ReloadTimeSec : 3.5f;
        }

        private float GetTurretTraverseRateDegPerSec()
        {
            return _definition != null && _definition.TurretTraverseDegPerSec > 1f
                ? _definition.TurretTraverseDegPerSec
                : 14f;
        }

        private IPossessableEntity AcquireBestEnemyTarget()
        {
            if (NomonhanBattleManager.Instance == null)
            {
                return null;
            }

            List<IPossessableEntity> all = NomonhanBattleManager.Instance.GetAllEntities();
            IPossessableEntity best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < all.Count; i++)
            {
                IPossessableEntity ent = all[i];
                if (ent == null || !ent.IsAlive || ent.Faction == Faction || ent.Faction == FactionId.Neutral)
                {
                    continue;
                }
                if (ent.Category == UnitCategory.Aircraft || ent.EntityTransform == null)
                {
                    continue;
                }

                float dist = Vector3.Distance(transform.position, ent.EntityTransform.position);
                if (dist > 880f || !CombatAim.CanSee(GetMuzzleWorldPosition(), ent, RuntimeUnitId))
                {
                    continue;
                }

                float armorPriorityBonus = (ent.Category == UnitCategory.Tank || ent.Category == UnitCategory.ArmoredCar || ent.Category == UnitCategory.FieldArtillery)
                    ? -220f
                    : 0f;
                float score = dist + armorPriorityBonus;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = ent;
                }
            }

            return best;
        }

        private Vector3 ChooseSectorAdvancePoint()
        {
            if (NomonhanBattleManager.Instance == null || NomonhanBattleManager.Instance.Director == null)
            {
                return transform.position;
            }

            IReadOnlyList<CaptureSectorState> sectors = NomonhanBattleManager.Instance.Director.Sectors;
            CaptureSectorState best = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < sectors.Count; i++)
            {
                CaptureSectorState sec = sectors[i];
                if (sec.Owner == Faction)
                {
                    continue;
                }
                float d = Vector3.Distance(transform.position, GameplayHierarchyUtil.ToUnityVector3(sec.Center));
                if (d < bestDist)
                {
                    bestDist = d;
                    best = sec;
                }
            }

            if (best == null && sectors.Count > 0)
            {
                best = sectors[1 % sectors.Count];
            }

            return best != null ? GameplayHierarchyUtil.ToUnityVector3(best.Center) : transform.position;
        }

        private void HandleVehicleDestroyed(FactionId attackerFaction, bool ammoDetonated)
        {
            bool wasPlayer = IsPlayerControlled;
            IsPlayerControlled = false;

            if (NomonhanBattleManager.Instance != null)
            {
                NomonhanBattleManager.Instance.NotifyEntityKilled(this, wasPlayer);
            }

            gameObject.SetActive(false);
        }

        private static float NormalizeSignedAngle(float angleDeg)
        {
            angleDeg %= 360f;
            if (angleDeg > 180f) angleDeg -= 360f;
            if (angleDeg < -180f) angleDeg += 360f;
            return angleDeg;
        }
    }
}
