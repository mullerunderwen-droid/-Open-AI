using Nomonhan.Core;
using Nomonhan.Data;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public sealed class FighterAircraftController : MonoBehaviour, IPossessableEntity
    {
        private AircraftDefinition _definition;
        private ShellDefinition _bombShellDef;
        private WeaponDefinition _aircraftMgDef;

        private Transform _propellerPivot;
        private Transform _bombPylonsRoot;

        private float _throttle01 = 0.78f;
        private float _currentSpeedMs = 82f;
        private float _mgCooldownTimer;
        private float _bombDropCooldownTimer;
        private float _mgReloadTimer;
        private float _aiOrbitAngleRad;
        private IPossessableEntity _groundTarget;
        private Vector3 _runDirection;
        private int _attackStage;
        private float _sortieTimer;
        private float _engineSoundTimer;
        public int AiStrafingBursts { get; private set; }
        public int AiBombsReleased { get; private set; }
        private float _smoothedMouseX;
        private float _smoothedMouseY;

        public int RuntimeUnitId { get; private set; }
        public FactionId Faction { get; private set; }
        public UnitCategory Category => UnitCategory.Aircraft;
        public string DefinitionId { get; private set; } = string.Empty;
        public string DisplayName { get; private set; } = "Fighter";
        public float Health { get; private set; } = 180f;
        public float MaxHealth { get; private set; } = 180f;
        public float SuppressionLevel => 0f;
        public bool IsAlive => Health > 0f;
        public bool IsPlayerControlled { get; private set; }
        public int? SquadId => null;
        public Transform EntityTransform => transform;

        public CrewSeatRole ActiveSeat => CrewSeatRole.Pilot;
        public SquadOrderType ActiveSquadOrder => SquadOrderType.AttackTarget;
        public int SquadAliveCount => IsAlive ? 1 : 0;
        public string ActiveWeaponOrShellName => string.Format(
            "{0}x {1:F2}mm MG + {2}",
            _definition != null ? _definition.GunCount : 2,
            _definition != null ? _definition.GunCaliberMm : 7.7f,
            _bombShellDef != null ? _bombShellDef.Name : "Bombs");
        public AmmoShellType ActiveShellType => BombsRemaining > 0 ? AmmoShellType.AerialBomb : AmmoShellType.Bullet;
        public int CurrentAmmo { get; private set; } = 600;
        public int MaxAmmo => 600;
        public int BombsRemaining { get; private set; } = 2;
        public bool IsReloading => _mgReloadTimer > 0f;
        public float ReloadProgress01 => _mgReloadTimer <= 0f ? 1f : Mathf.Clamp01(1f - (_mgReloadTimer / 5.0f));
        public float SpeedKmh => _currentSpeedMs * 3.6f;
        public float AltitudeMeters
        {
            get
            {
                float ground = 0f;
                if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.TerrainHeightSampler != null)
                {
                    ground = NomonhanBattleManager.Instance.TerrainHeightSampler(transform.position);
                }
                return Mathf.Max(0f, transform.position.y - ground);
            }
        }
        public float TurretYawDeg => transform.eulerAngles.y;
        public float GunPitchDeg => -NormalizeSignedAngle(transform.eulerAngles.x);
        public float IndirectRangeOrElevation => AltitudeMeters;
        public bool IsIndirectFireMode => false;
        public bool IsEngineDamaged => Health < MaxHealth * 0.3f;
        public bool IsMobilityDamaged => false;
        public bool IsTurretDamaged => false;

        public void Configure(
            int runtimeUnitId,
            FactionId faction,
            AircraftDefinition def,
            HistoricalDatabase db)
        {
            RuntimeUnitId = runtimeUnitId;
            Faction = faction;
            _definition = def;
            DefinitionId = def != null ? def.Id : "aircraft";
            DisplayName = def != null ? def.Name : "Fighter Aircraft";

            MaxHealth = 180f;
            Health = MaxHealth;
            CurrentAmmo = MaxAmmo;
            BombsRemaining = def != null ? def.BombCount : 2;

            if (db != null && def != null && !string.IsNullOrEmpty(def.BombShellId))
            {
                db.Shells.TryGetValue(def.BombShellId, out _bombShellDef);
            }

            _aircraftMgDef = new WeaponDefinition
            {
                Id = DefinitionId + "_mg",
                Name = DisplayName + " Synchronized MG",
                Faction = faction.ToString(),
                Category = "AircraftMG",
                CaliberMm = def != null && def.GunCaliberMm > 0f ? def.GunCaliberMm : 7.7f,
                MuzzleVelocityMs = 920f,
                FireRateRpm = 900f,
                MagazineCapacity = MaxAmmo,
                ReloadTimeSec = 5.0f,
                EffectiveRangeMeters = 850f
            };

            _propellerPivot = GameplayHierarchyUtil.FindChildRecursive(transform, "PropellerPivot");
            _bombPylonsRoot = GameplayHierarchyUtil.FindChildRecursive(transform, "BombPylons");

            BoxCollider col = GetComponent<BoxCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<BoxCollider>();
                col.size = new Vector3(8.5f, 2.1f, 6.8f);
                col.center = Vector3.zero;
            }

            _throttle01 = 0.78f;
            _currentSpeedMs = 82f;
            _aiOrbitAngleRad = (runtimeUnitId % 8) * 0.78f;
        }

        public void OnPossessedByPlayer(Camera cam)
        {
            IsPlayerControlled = true;
        }

        public void OnReleasedToAI()
        {
            IsPlayerControlled = false;
        }

        public void ApplySuppression(float delta)
        {
        }

        public void ApplyDirectDamage(float amount, Vector3 worldHitPoint, FactionId attackerFaction)
        {
            if (!IsAlive || amount <= 0f || attackerFaction == Faction)
            {
                return;
            }

            Health = Mathf.Max(0f, Health - amount);
            if (Health <= 0f)
            {
                CrashOrDestroy();
            }
        }

        private void Update()
        {
            StepFlight(Time.deltaTime);
        }

        public void StepFlight(float dt)
        {
            if (!IsAlive || dt <= 0f)
            {
                return;
            }

            if (_mgCooldownTimer > 0f) _mgCooldownTimer = Mathf.Max(0f, _mgCooldownTimer - dt);
            if (_bombDropCooldownTimer > 0f) _bombDropCooldownTimer = Mathf.Max(0f, _bombDropCooldownTimer - dt);
            if (_mgReloadTimer > 0f)
            {
                _mgReloadTimer -= dt;
                if (_mgReloadTimer <= 0f)
                {
                    _mgReloadTimer = 0f;
                    CurrentAmmo = MaxAmmo;
                }
            }

            if (IsPlayerControlled)
            {
                if (!NomonhanBattleManager.IsGameplayInputBlocked)
                {
                    TickPlayerFlight(dt);
                }
                else
                {
                    StepAirspeedAndPosition(dt);
                    EnforceAirspaceSoftBoundary(dt);
                }
            }
            else
            {
                TickAiFlight(dt);
            }

            if (_propellerPivot != null)
            {
                float propRpmSpeed = Mathf.Lerp(900f, 2800f, _throttle01);
                _propellerPivot.Rotate(0f, 0f, propRpmSpeed * dt, Space.Self);
            }

            CheckTerrainCollision();
        }

        private void TickPlayerFlight(float dt)
        {
            if (Input.GetKey(KeyCode.LeftShift))
            {
                _throttle01 = Mathf.Clamp01(_throttle01 + 0.40f * dt);
            }
            if (Input.GetKey(KeyCode.LeftControl))
            {
                _throttle01 = Mathf.Clamp(_throttle01 - 0.40f * dt, 0.35f, 1.0f);
            }

            float turnAgility = _definition != null && _definition.TurnTimeSec > 4f
                ? (360f / _definition.TurnTimeSec)
                : 36f;

            // Smoothly damped mouse-aim + W/S pitch + A/D roll + Q/E precision rudder for effortless strafing/bombing
            float rawMouseX = Mathf.Clamp(Input.GetAxis("Mouse X"), -2.5f, 2.5f);
            float rawMouseY = Mathf.Clamp(Input.GetAxis("Mouse Y"), -2.5f, 2.5f);
            float damp = Mathf.Clamp01(dt * 12f);
            _smoothedMouseX = Mathf.Lerp(_smoothedMouseX, rawMouseX, damp);
            _smoothedMouseY = Mathf.Lerp(_smoothedMouseY, rawMouseY, damp);

            float pitchKey = (Input.GetKey(KeyCode.S) ? -1f : 0f) + (Input.GetKey(KeyCode.W) ? 1f : 0f);
            float rollKey = (Input.GetKey(KeyCode.A) ? 1f : 0f) - (Input.GetKey(KeyCode.D) ? 1f : 0f);
            float yawKey = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);

            float pitchRate = (-_smoothedMouseY * 0.85f + pitchKey * 0.95f) * turnAgility;
            float yawRate = (_smoothedMouseX * 0.65f + yawKey * 0.90f) * (turnAgility * 0.72f);
            float rollRate = (rollKey * 95f - _smoothedMouseX * 16f);

            Vector3 eul = transform.eulerAngles;
            float curPitch = NormalizeSignedAngle(eul.x);
            float nextPitch = Mathf.Clamp(curPitch + pitchRate * dt, -68f, 68f);
            float nextYaw = eul.y + yawRate * dt;
            float curRoll = NormalizeSignedAngle(eul.z);
            float nextRoll = Mathf.Abs(rollKey) < 0.01f && Mathf.Abs(_smoothedMouseX) < 0.05f
                ? Mathf.MoveTowards(curRoll, 0f, 18f * dt)
                : Mathf.Clamp(curRoll + rollRate * dt, -75f, 75f);

            transform.rotation = Quaternion.Euler(nextPitch, nextYaw, nextRoll);

            StepAirspeedAndPosition(dt);
            EnforceAirspaceSoftBoundary(dt);

            if (Input.GetMouseButton(0))
            {
                TryFireMachineGuns();
            }

            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.B))
            {
                TryReleaseBomb();
            }
        }

        private void TickAiFlight(float dt)
        {
            _throttle01 = 0.72f;
            _sortieTimer -= dt; _engineSoundTimer -= dt;
            var battle = NomonhanBattleManager.Instance;
            if (battle == null) { StepAirspeedAndPosition(dt); return; }
            if (_groundTarget == null || !_groundTarget.IsAlive)
            {
                _groundTarget = FindGroundTarget(); _attackStage = 0;
                if (_groundTarget != null)
                {
                    Vector3 approach = _groundTarget.EntityTransform.position - transform.position; approach.y = 0f;
                    _runDirection = approach.sqrMagnitude > 1f ? approach.normalized : Vector3.forward;
                }
            }
            if (_groundTarget == null) { EnforceAirspaceSoftBoundary(dt); StepAirspeedAndPosition(dt); return; }
            Vector3 target = _groundTarget.EntityTransform.position + Vector3.up;
            Vector3 waypoint;
            if (_attackStage == 0)
            {
                waypoint = target - _runDirection * 520f + Vector3.up * 145f;
                if (Vector3.Distance(transform.position, waypoint) < 100f) _attackStage = 1;
            }
            else if (_attackStage == 1)
            {
                float flatDistance = new Vector2(target.x - transform.position.x, target.z - transform.position.z).magnitude;
                waypoint = BombsRemaining > 0 && flatDistance > 240f ? target + Vector3.up * 125f : target;
                float distance = Vector3.Distance(transform.position, target);
                Vector3 direction = (target - transform.position).normalized;
                if (distance < 650f && distance > 100f && Vector3.Dot(transform.forward, direction) > 0.97f)
                    if (TryFireMachineGuns()) AiStrafingBursts++;
                Vector3 impact = PredictBombImpact(transform.position, transform.forward * _currentSpeedMs, battle.TerrainHeightSampler);
                if (new Vector2(impact.x - target.x, impact.z - target.z).magnitude < 42f && SafeBombTarget(target))
                    if (TryReleaseBomb()) AiBombsReleased++;
                if (AltitudeMeters < 50f || distance < 110f || Vector3.Dot(target - transform.position, _runDirection) < -25f) _attackStage = 2;
            }
            else
            {
                waypoint = target + _runDirection * 550f + Vector3.up * 200f;
                if (Vector3.Distance(transform.position, waypoint) < 140f)
                {
                    _groundTarget = null;
                    if (_sortieTimer <= 0f && BombsRemaining == 0)
                    {
                        BombsRemaining = _definition != null ? _definition.BombCount : 2;
                        if (_bombPylonsRoot != null) for (int i = 0; i < _bombPylonsRoot.childCount; i++) _bombPylonsRoot.GetChild(i).gameObject.SetActive(true);
                        _sortieTimer = 55f;
                    }
                }
            }
            Vector3 toward = waypoint - transform.position;
            if (toward.sqrMagnitude > 1f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toward.normalized, Vector3.up), (_attackStage == 2 ? 58f : 38f) * dt);
            if (AltitudeMeters < 55f && _attackStage != 1) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation((_runDirection + Vector3.up * 0.7f).normalized), 90f * dt);
            StepAirspeedAndPosition(dt);
            if (_engineSoundTimer <= 0f && NomonhanAudioManager.Instance != null)
            { NomonhanAudioManager.Instance.PlayAircraftPass3D(transform.position); _engineSoundTimer = 0.6f; }
        }

        private IPossessableEntity FindGroundTarget()
        {
            if (NomonhanBattleManager.Instance != null)
            {
                IPossessableEntity hvt = NomonhanBattleManager.Instance.FindSpottedHighValueTarget(Faction, 35f, transform.position, 1400f);
                if (hvt != null) return hvt;
            }
            IPossessableEntity best = null; float score = float.MaxValue;
            foreach (var entity in NomonhanBattleManager.Instance.GetAllEntities())
            {
                if (!entity.IsAlive || entity.Faction == Faction || entity.Faction == FactionId.Neutral || entity.Category == UnitCategory.Aircraft) continue;
                float value = Vector3.Distance(entity.EntityTransform.position, transform.position);
                if (entity.Category == UnitCategory.Tank || entity.Category == UnitCategory.FieldArtillery) value -= 220f;
                if (value < score) { score = value; best = entity; }
            }
            return best;
        }
        private bool SafeBombTarget(Vector3 target)
        {
            foreach (var entity in NomonhanBattleManager.Instance.GetAllEntities())
                if (entity.IsAlive && entity.Faction == Faction && entity.Category != UnitCategory.Aircraft && Vector3.Distance(entity.EntityTransform.position, target) < 35f) return false;
            return true;
        }
        public static Vector3 PredictBombImpact(Vector3 origin, Vector3 velocity, System.Func<Vector3, float> height)
        {
            ProjectileState state = new ProjectileState(GameplayHierarchyUtil.ToCoreVec3(origin), GameplayHierarchyUtil.ToCoreVec3(velocity + Vector3.down * 2.5f), 0.0008f);
            var solver = new BallisticsSolver();
            for (int i = 0; i < 240; i++)
            {
                state = solver.Step(state, 0.05f).NextState;
                Vector3 point = GameplayHierarchyUtil.ToUnityVector3(state.Position);
                if (point.y <= (height != null ? height(point) : 0f)) return point;
            }
            return GameplayHierarchyUtil.ToUnityVector3(state.Position);
        }

        private void StepAirspeedAndPosition(float dt)
        {
            // Scaled tactical battlefield airspeed so 1200m Khalkhin Gol airspace allows comfortable strafing runs
            float maxHistoricalMs = (_definition != null && _definition.MaxSpeedKmh > 100f ? _definition.MaxSpeedKmh : 460f) / 3.6f;
            float scaledMaxMs = Mathf.Min(105f, maxHistoricalMs * 0.78f);
            float stallSpeedMs = 38f;

            float climbFactor = Vector3.Dot(transform.forward, Vector3.up);
            float targetSpeed = Mathf.Lerp(stallSpeedMs, scaledMaxMs, _throttle01) - climbFactor * 18f;
            targetSpeed = Mathf.Clamp(targetSpeed, stallSpeedMs, scaledMaxMs * 1.15f);

            _currentSpeedMs = Mathf.MoveTowards(_currentSpeedMs, targetSpeed, 22f * dt);
            transform.position += transform.forward * (_currentSpeedMs * dt);
        }

        private void EnforceAirspaceSoftBoundary(float dt)
        {
            Vector3 p = transform.position;
            if (p.x < -220f || p.x > 1420f || p.z < -220f || p.z > 1420f)
            {
                Vector3 backToBattle = (new Vector3(600f, Mathf.Max(140f, p.y), 600f) - p).normalized;
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.LookRotation(backToBattle, Vector3.up),
                    Mathf.Clamp01(dt * 2.2f));
            }
        }

        public bool TryFireMachineGuns()
        {
            if (!IsAlive || IsReloading || _mgCooldownTimer > 0f)
            {
                return false;
            }
            if (CurrentAmmo <= 0)
            {
                _mgReloadTimer = 5.0f;
                return false;
            }

            int guns = _definition != null && _definition.GunCount > 0 ? _definition.GunCount : 2;
            int shots = Mathf.Min(guns, CurrentAmmo);
            CurrentAmmo -= shots;
            _mgCooldownTimer = 0.075f;

            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.Projectiles != null)
            {
                for (int g = 0; g < shots; g++)
                {
                    float wingOffset = (g - (shots - 1) * 0.5f) * 0.85f;
                    Vector3 muzzle = transform.position + transform.forward * 2.8f + transform.right * wingOffset;
                    NomonhanBattleManager.Instance.Projectiles.SpawnWeaponBullet(
                        _aircraftMgDef,
                        muzzle,
                        transform.forward,
                        Faction,
                        RuntimeUnitId,
                        32f);
                }
            }

            if (NomonhanAudioManager.Instance != null && shots > 0)
            {
                NomonhanAudioManager.Instance.PlayAircraftGuns3D(transform.position);
            }

            if (CurrentAmmo <= 0)
            {
                _mgReloadTimer = 5.0f;
            }
            return true;
        }

        public bool TryReleaseBomb()
        {
            if (!IsAlive || BombsRemaining <= 0 || _bombDropCooldownTimer > 0f)
            {
                return false;
            }

            BombsRemaining--;
            _bombDropCooldownTimer = 0.65f;

            if (_bombPylonsRoot != null && BombsRemaining >= 0 && BombsRemaining < _bombPylonsRoot.childCount)
            {
                _bombPylonsRoot.GetChild(BombsRemaining).gameObject.SetActive(false);
            }

            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.Projectiles != null)
            {
                Vector3 dropPos = _bombPylonsRoot != null
                    ? _bombPylonsRoot.position - transform.up * 0.45f
                    : transform.position - transform.up * 0.9f;
                Vector3 aircraftVel = transform.forward * _currentSpeedMs;
                NomonhanBattleManager.Instance.Projectiles.SpawnAerialBomb(
                    _bombShellDef,
                    dropPos,
                    aircraftVel,
                    Faction,
                    RuntimeUnitId);
            }

            return true;
        }

        private void CheckTerrainCollision()
        {
            float groundY = 0f;
            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.TerrainHeightSampler != null)
            {
                groundY = NomonhanBattleManager.Instance.TerrainHeightSampler(transform.position);
            }

            if (transform.position.y <= groundY + 1.2f)
            {
                Health = 0f;
                CrashOrDestroy();
            }
        }

        private void CrashOrDestroy()
        {
            bool wasPlayer = IsPlayerControlled;
            IsPlayerControlled = false;

            if (NomonhanBattleManager.Instance != null)
            {
                NomonhanBattleManager.Instance.NotifyEntityKilled(this, wasPlayer);
            }

            gameObject.SetActive(false);
        }

        private static float NormalizeSignedAngle(float deg)
        {
            deg %= 360f;
            if (deg > 180f) deg -= 360f;
            if (deg < -180f) deg += 360f;
            return deg;
        }
    }
}
