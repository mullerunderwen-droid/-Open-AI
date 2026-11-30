using System.Collections.Generic;
using Nomonhan.Core;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    /// <summary>
    /// Interactive, drivable WWII troop transport truck (ZiS-5 / Type 94).
    /// Drives motorized infantry squads all the way to the frontline via NavGrid,
    /// and allows players to board/dismount anytime with [E] and drive with [WASD].
    /// </summary>
    public sealed class TransportTruckController : MonoBehaviour
    {
        private static readonly List<TransportTruckController> _activeTrucks = new List<TransportTruckController>(16);
        public static IReadOnlyList<TransportTruckController> ActiveTrucks => _activeTrucks;

        private FactionId _faction;
        private SquadController _mountedSquad;
        private readonly List<SoldierController> _occupants = new List<SoldierController>(10);
        private SoldierController _playerDriver;
        private Vector3 _dismountTarget;
        private bool _aiAutoDriveActive = true;
        private float _health = 240f;
        private float _maxHealth = 240f;
        private float _currentSpeedMs;
        private const float MaxForwardSpeedMs = 15.5f; // ~56 km/h
        private const float MaxReverseSpeedMs = 6.0f;

        private readonly List<Vec3> _navPath = new List<Vec3>(32);
        private int _navIdx;
        private float _replanTimer;
        private float _boardCooldown;

        public FactionId Faction => _faction;
        public bool IsAlive => _health > 0f;
        public float SpeedKmh => Mathf.Abs(_currentSpeedMs) * 3.6f;
        public bool HasPlayerOccupant => _playerDriver != null && _playerDriver.IsAlive && _playerDriver.IsPlayerControlled;
        public int OccupantCount => _occupants.Count;

        private void OnEnable()
        {
            if (!_activeTrucks.Contains(this)) _activeTrucks.Add(this);
        }

        private void OnDisable()
        {
            _activeTrucks.Remove(this);
        }

        public static TransportTruckController FindNearestFriendlyTruck(FactionId faction, Vector3 worldPos, float maxDist = 7.5f)
        {
            TransportTruckController best = null;
            float bestDist = maxDist;
            for (int i = 0; i < _activeTrucks.Count; i++)
            {
                TransportTruckController t = _activeTrucks[i];
                if (t == null || !t.IsAlive || t.Faction != faction) continue;
                float d = Vector3.Distance(t.transform.position, worldPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = t;
                }
            }
            return best;
        }

        public void Initialize(FactionId faction, SquadController squad, Vector3 dismountTarget)
        {
            _faction = faction;
            _mountedSquad = squad;
            _dismountTarget = dismountTarget;
            _health = 240f;
            _maxHealth = 240f;
            _aiAutoDriveActive = true;
            _occupants.Clear();

            if (_mountedSquad != null)
            {
                for (int i = 0; i < _mountedSquad.Members.Count; i++)
                {
                    SoldierController m = _mountedSquad.Members[i];
                    if (m != null && m.IsAlive)
                    {
                        BoardSoldier(m, m.IsPlayerControlled);
                    }
                }
            }
        }

        public bool BoardSoldier(SoldierController soldier, bool takeDriverSeat)
        {
            if (!IsAlive || soldier == null || !soldier.IsAlive || soldier.Faction != _faction) return false;
            if (_occupants.Count >= 10 && !_occupants.Contains(soldier)) return false;

            if (!_occupants.Contains(soldier))
            {
                _occupants.Add(soldier);
            }
            soldier.IsMountedOnTruck = true;
            soldier.MountedTruck = this;
            if (takeDriverSeat || soldier.IsPlayerControlled)
            {
                _playerDriver = soldier;
                _boardCooldown = 0.35f;
                // Auto-load nearby alive squadmates into the cargo bed when player boards
                if (soldier.IsPlayerControlled && soldier.OwningSquad != null)
                {
                    _mountedSquad = soldier.OwningSquad;
                    for (int i = 0; i < _mountedSquad.Members.Count; i++)
                    {
                        SoldierController mate = _mountedSquad.Members[i];
                        if (mate == null || !mate.IsAlive || mate == soldier || mate.IsMountedOnTruck) continue;
                        if (Vector3.Distance(mate.transform.position, transform.position) <= 22f && _occupants.Count < 10)
                        {
                            _occupants.Add(mate);
                            mate.IsMountedOnTruck = true;
                            mate.MountedTruck = this;
                        }
                    }
                }
            }
            return true;
        }

        public void DismountAll(bool notifyPlayer = true)
        {
            _aiAutoDriveActive = false;
            _currentSpeedMs = 0f;
            NomonhanBattleManager mgr = NomonhanBattleManager.Instance;
            bool hadPlayer = HasPlayerOccupant;

            int idx = 0;
            for (int i = _occupants.Count - 1; i >= 0; i--)
            {
                SoldierController m = _occupants[i];
                if (m != null)
                {
                    m.IsMountedOnTruck = false;
                    m.MountedTruck = null;
                    if (m.IsAlive)
                    {
                        float side = (idx % 2 == 0 ? -1f : 1f) * 2.6f;
                        float back = -1.5f - (idx / 2) * 1.6f;
                        Vector3 dropPos = transform.position + transform.right * side + transform.forward * back;
                        if (mgr != null && mgr.TerrainHeightSampler != null)
                        {
                            dropPos.y = mgr.TerrainHeightSampler(dropPos);
                        }
                        m.transform.position = dropPos;
                        idx++;
                    }
                }
            }
            _occupants.Clear();
            _playerDriver = null;
            _boardCooldown = 0.45f;

            if (notifyPlayer && hadPlayer && mgr != null)
            {
                mgr.NotifyKillFeedPublic("已下车展开作战！（靠近卡车按 [E] 可重新上车驾驶）", _faction);
            }
        }

        public void ApplyTruckDamage(float amount)
        {
            if (!IsAlive) return;
            _health -= amount;
            if (_health <= _maxHealth * 0.35f && _occupants.Count > 0 && !HasPlayerOccupant)
            {
                DismountAll(true);
            }
            if (_health <= 0f)
            {
                DismountAll(true);
            }
        }

        private void Update()
        {
            if (!IsAlive) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (_boardCooldown > 0f) _boardCooldown -= dt;

            // Prune dead occupants and refresh active player driver reference
            _playerDriver = null;
            for (int i = _occupants.Count - 1; i >= 0; i--)
            {
                SoldierController m = _occupants[i];
                if (m == null || !m.IsAlive || !m.IsMountedOnTruck)
                {
                    if (m != null && m.MountedTruck == this) m.MountedTruck = null;
                    _occupants.RemoveAt(i);
                    continue;
                }
                if (m.IsPlayerControlled)
                {
                    _playerDriver = m;
                }
            }

            if (_occupants.Count == 0)
            {
                _currentSpeedMs = Mathf.MoveTowards(_currentSpeedMs, 0f, 12f * dt);
                return;
            }

            if (HasPlayerOccupant)
            {
                if (_boardCooldown <= 0f && !NomonhanBattleManager.IsGameplayInputBlocked && Input.GetKeyDown(KeyCode.E))
                {
                    DismountAll(true);
                    return;
                }

                float throttle = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
                float steer = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);

                if (Mathf.Abs(throttle) > 0.01f || Mathf.Abs(steer) > 0.01f)
                {
                    _aiAutoDriveActive = false;
                }

                if (!_aiAutoDriveActive && !NomonhanBattleManager.IsGameplayInputBlocked)
                {
                    StepDriving(throttle, steer, dt);
                }
                else if (_aiAutoDriveActive)
                {
                    StepAiFrontlineDrive(dt);
                }
            }
            else if (_aiAutoDriveActive)
            {
                StepAiFrontlineDrive(dt);
            }

            SyncOccupantPositions();
        }

        private void StepAiFrontlineDrive(float dt)
        {
            Vector3 toTarget = _dismountTarget - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude < 22f)
            {
                DismountAll(true);
                return;
            }

            NomonhanBattleManager mgr = NomonhanBattleManager.Instance;
            if (mgr != null)
            {
                var all = mgr.GetAllEntities();
                for (int i = 0; i < all.Count; i++)
                {
                    IPossessableEntity e = all[i];
                    if (e == null || !e.IsAlive || e.Faction == _faction || e.Category == UnitCategory.Aircraft) continue;
                    if (e.EntityTransform != null && Vector3.Distance(transform.position, e.EntityTransform.position) < 26f)
                    {
                        DismountAll(true);
                        return;
                    }
                }
            }

            Vector3 steerTarget = _dismountTarget;
            TacticalNavGrid nav = mgr != null ? mgr.NavGrid : null;
            if (nav != null)
            {
                _replanTimer -= dt;
                if (_navPath.Count == 0 || _navIdx >= _navPath.Count || _replanTimer <= 0f)
                {
                    _replanTimer = 4.5f;
                    nav.FindPath(
                        GameplayHierarchyUtil.ToCoreVec3(transform.position),
                        GameplayHierarchyUtil.ToCoreVec3(_dismountTarget),
                        _navPath,
                        0);
                    _navIdx = 0;
                }
                while (_navIdx < _navPath.Count)
                {
                    Vector3 wp = GameplayHierarchyUtil.ToUnityVector3(_navPath[_navIdx]);
                    Vector3 d = wp - transform.position;
                    d.y = 0f;
                    if (d.magnitude < 9f && _navIdx < _navPath.Count - 1)
                    {
                        _navIdx++;
                        continue;
                    }
                    steerTarget = wp;
                    break;
                }
            }

            Vector3 dir = steerTarget - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.2f)
            {
                float signedAngle = Vector3.SignedAngle(transform.forward, dir.normalized, Vector3.up);
                float steer = Mathf.Clamp(signedAngle / 35f, -1f, 1f);
                float throttle = Mathf.Abs(signedAngle) > 70f ? 0.35f : 0.90f;
                StepDriving(throttle, steer, dt);
            }
        }

        private void StepDriving(float throttle, float steer, float dt)
        {
            float targetSpeed = throttle >= 0f ? throttle * MaxForwardSpeedMs : throttle * MaxReverseSpeedMs;
            float accel = Mathf.Abs(targetSpeed) > Mathf.Abs(_currentSpeedMs) ? 6.5f : 11.0f;
            _currentSpeedMs = Mathf.MoveTowards(_currentSpeedMs, targetSpeed, accel * dt);

            if (Mathf.Abs(_currentSpeedMs) > 0.25f)
            {
                float reverseSign = _currentSpeedMs >= 0f ? 1f : -1f;
                transform.Rotate(0f, steer * 58f * reverseSign * dt, 0f, Space.Self);
            }

            Vector3 desiredMove = transform.forward * (_currentSpeedMs * dt);
            Vector3 safeMove = CombatAim.SlideMoveAgainstWalls(transform.position, desiredMove, 1.55f, 1.15f, transform);
            if (safeMove.sqrMagnitude < desiredMove.sqrMagnitude * 0.15f && Mathf.Abs(_currentSpeedMs) > 0.5f)
            {
                _currentSpeedMs = 0f;
                return;
            }

            Vector3 nextPos = transform.position + safeMove;
            nextPos.x = Mathf.Clamp(nextPos.x, 25f, 1175f);
            nextPos.z = Mathf.Clamp(nextPos.z, 25f, 1175f);

            NomonhanBattleManager mgr = NomonhanBattleManager.Instance;
            if (mgr != null && mgr.TerrainHeightSampler != null)
            {
                nextPos.y = mgr.TerrainHeightSampler(nextPos);
            }
            transform.position = nextPos;
        }

        private void SyncOccupantPositions()
        {
            int cargoIdx = 0;
            for (int i = 0; i < _occupants.Count; i++)
            {
                SoldierController m = _occupants[i];
                if (m == null || !m.IsAlive) continue;

                if (m == _playerDriver)
                {
                    // Driver sits in cab left seat
                    m.transform.position = transform.TransformPoint(new Vector3(-0.42f, 0.92f, 1.35f));
                }
                else
                {
                    // Squad rides in two neat rows in the cargo bed
                    float side = (cargoIdx % 2 == 0) ? -0.58f : 0.58f;
                    float zOff = -0.35f - (cargoIdx / 2) * 0.70f;
                    m.transform.position = transform.TransformPoint(new Vector3(side, 0.85f, zOff));
                    m.transform.rotation = transform.rotation;
                    cargoIdx++;
                }
            }
        }
    }
}
