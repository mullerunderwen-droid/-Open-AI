using Nomonhan.Core;
using UnityEngine;

namespace Nomonhan.Gameplay
{
    public sealed class PlayerPossessionRig : MonoBehaviour
    {
        public const float TransitionDurationSeconds = 0.60f;

        private Camera _camera;
        private IPossessableEntity _targetEntity;
        private bool _inTransition;
        private float _transitionElapsed;
        private Vector3 _transitionStartPos;
        private Quaternion _transitionStartRot;
        private float _transitionStartFov = 60f;

        private bool _infantryThirdPerson = true;
        private bool _aircraftCockpitView;
        private bool _inDeathCam;
        private Transform _killer;
        private Vector3 _deathStart;
        private float _deathElapsed;
        public const float DeathReplayDurationSeconds = 3.4f;
        public bool IsDeathReplayPlaying => _inDeathCam && _deathElapsed < DeathReplayDurationSeconds;
        public Transform DeathCameraKiller => _killer;
        private Vector3 _deathFocusPos;
        private float _deathOrbitAngleDeg;

        public Camera ActiveCamera => _camera;
        public IPossessableEntity CurrentTarget => _targetEntity;
        public bool IsTransitioning => _inTransition;
        public bool IsInDeathCam => _inDeathCam;
        public bool IsInfantryThirdPerson => _infantryThirdPerson;

        public void Initialize(Camera targetCamera)
        {
            if (targetCamera == null)
            {
                Camera existing = Camera.main;
                if (existing == null)
                {
                    GameObject camGo = new GameObject("NomonhanPlayerCamera");
                    camGo.tag = "MainCamera";
                    existing = camGo.AddComponent<Camera>();
                }
                _camera = existing;
            }
            else
            {
                _camera = targetCamera;
            }

            _camera.nearClipPlane = 0.12f;
            _camera.farClipPlane = 1800f;
            _camera.fieldOfView = 60f;
        }

        public void TransitionToEntity(IPossessableEntity nextEntity)
        {
            if (_camera == null)
            {
                Initialize(null);
            }

            bool hadPreviousEntity = _targetEntity != null;
            if (_targetEntity != null && _targetEntity != nextEntity)
            {
                _targetEntity.OnReleasedToAI();
            }

            _targetEntity = nextEntity;
            _inDeathCam = nextEntity == null;

            if (nextEntity == null)
            {
                return;
            }

            nextEntity.OnPossessedByPlayer(_camera);

            Vector3 targetDesiredPos;
            Quaternion targetDesiredRot;
            float targetDesiredFov;
            ComputeDesiredCameraPose(nextEntity, 0.016f, out targetDesiredPos, out targetDesiredRot, out targetDesiredFov);

            float distFromCam = Vector3.Distance(_camera.transform.position, targetDesiredPos);
            if (!hadPreviousEntity || distFromCam > 140f)
            {
                // Long-range deployment or initial spawn: tactical drop-in right behind the unit instead of sweeping across empty map
                _transitionStartPos = targetDesiredPos + Vector3.up * 5.5f - (targetDesiredRot * Vector3.forward) * 6.5f;
                _transitionStartRot = targetDesiredRot;
                _transitionStartFov = targetDesiredFov + 6f;
                _camera.transform.position = _transitionStartPos;
                _camera.transform.rotation = _transitionStartRot;
            }
            else
            {
                _transitionStartPos = _camera.transform.position;
                _transitionStartRot = _camera.transform.rotation;
                _transitionStartFov = _camera.fieldOfView;
            }

            _transitionElapsed = 0f;
            _inTransition = true;
        }

        public void EnterDeathOverview(Vector3 deathWorldPos, Transform killer = null)
        {
            if (_camera == null)
            {
                Initialize(null);
            }

            if (_targetEntity != null)
            {
                _targetEntity.OnReleasedToAI();
                _targetEntity = null;
            }

            _inDeathCam = true;
            _inTransition = false;
            _deathFocusPos = deathWorldPos;
            _killer = killer; _deathElapsed = 0f;
            _deathStart = deathWorldPos + Vector3.up * 1.6f;
            _camera.transform.position = _deathStart;
        }

        private void LateUpdate()
        {
            if (_camera == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_targetEntity == null || !_targetEntity.IsAlive || _targetEntity.EntityTransform == null)
            {
                if (_targetEntity != null && !_targetEntity.IsAlive)
                {
                    Vector3 lastPos = _targetEntity.EntityTransform != null
                        ? _targetEntity.EntityTransform.position
                        : _camera.transform.position;
                    EnterDeathOverview(lastPos);
                }

                UpdateDeathCamera(dt);
                return;
            }

            HandleCameraViewToggles();

            Vector3 desiredPos;
            Quaternion desiredRot;
            float desiredFov;
            ComputeDesiredCameraPose(_targetEntity, dt, out desiredPos, out desiredRot, out desiredFov);

            // Prevent camera from ever clipping below the Nomonhan terrain surface
            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.TerrainHeightSampler != null)
            {
                float groundY = NomonhanBattleManager.Instance.TerrainHeightSampler(desiredPos);
                if (desiredPos.y < groundY + 0.65f)
                {
                    desiredPos.y = groundY + 0.65f;
                }
            }

            if (_inTransition)
            {
                _transitionElapsed += dt;
                float rawT = Mathf.Clamp01(_transitionElapsed / TransitionDurationSeconds);
                float smoothT = rawT * rawT * (3f - 2f * rawT);

                _camera.transform.position = Vector3.Lerp(_transitionStartPos, desiredPos, smoothT);
                _camera.transform.rotation = Quaternion.Slerp(_transitionStartRot, desiredRot, smoothT);
                _camera.fieldOfView = Mathf.Lerp(_transitionStartFov, desiredFov, smoothT);

                if (rawT >= 1f)
                {
                    _inTransition = false;
                }
            }
            else
            {
                _camera.transform.position = desiredPos;
                _camera.transform.rotation = desiredRot;
                _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, desiredFov, Mathf.Clamp01(dt * 14f));
            }
        }

        public Vector3 GetFireDirection(Vector3 muzzle, float speed)
        {
            if (_targetEntity == null) return _camera.transform.forward;
            Vector3 eye; Quaternion look; float fov;
            ComputeDesiredCameraPose(_targetEntity, 0f, out eye, out look, out fov);
            if (NomonhanBattleManager.Instance != null && NomonhanBattleManager.Instance.TerrainHeightSampler != null)
                eye.y = Mathf.Max(eye.y, NomonhanBattleManager.Instance.TerrainHeightSampler(eye) + 0.65f);
            return CombatAim.Converge(eye, look * Vector3.forward, muzzle, _targetEntity.RuntimeUnitId, speed);
        }

        private void HandleCameraViewToggles()
        {
            if (NomonhanBattleManager.IsGameplayInputBlocked)
            {
                return;
            }

            if (_targetEntity.Category == UnitCategory.InfantrySquad && Input.GetKeyDown(KeyCode.V))
            {
                _infantryThirdPerson = !_infantryThirdPerson;
            }
            else if (_targetEntity.Category == UnitCategory.Aircraft && Input.GetKeyDown(KeyCode.V))
            {
                _aircraftCockpitView = !_aircraftCockpitView;
            }
        }

        private void ComputeDesiredCameraPose(
            IPossessableEntity entity,
            float dt,
            out Vector3 pos,
            out Quaternion rot,
            out float fov)
        {
            Transform root = entity.EntityTransform;
            bool adsZoom = !NomonhanBattleManager.IsGameplayInputBlocked && Input.GetMouseButton(1);

            switch (entity.Category)
            {
                case UnitCategory.InfantrySquad:
                {
                    SoldierController soldier = entity as SoldierController;
                    float eyeHeight = 1.62f;
                    float pitch = 0f;
                    if (soldier != null)
                    {
                        eyeHeight = soldier.CurrentEyeHeight;
                        pitch = soldier.LookPitchDeg;
                    }

                    Quaternion lookRot = Quaternion.Euler(pitch, root.eulerAngles.y, 0f);
                    Vector3 eyeWorld = root.position + Vector3.up * eyeHeight;

                    if (_infantryThirdPerson && !adsZoom)
                    {
                        pos = eyeWorld - (lookRot * Vector3.forward) * 2.6f + root.right * 0.55f + Vector3.up * 0.35f;
                        rot = lookRot;
                        fov = 62f;
                    }
                    else
                    {
                        pos = eyeWorld + root.forward * 0.14f;
                        rot = lookRot;
                        bool isSniper = soldier != null && soldier.MemberRole == SquadMemberRole.Sniper;
                        fov = adsZoom ? (isSniper ? 22f : 38f) : 60f;
                    }
                    return;
                }

                case UnitCategory.Tank:
                case UnitCategory.ArmoredCar:
                {
                    MultiCrewGroundVehicle vehicle = entity as MultiCrewGroundVehicle;
                    CrewSeatRole seat = entity.ActiveSeat;
                    Transform turret = vehicle != null && vehicle.TurretPivot != null ? vehicle.TurretPivot : root;
                    Transform barrel = vehicle != null && vehicle.GunBarrelPivot != null ? vehicle.GunBarrelPivot : turret;

                    if (seat == CrewSeatRole.Driver)
                    {
                        pos = root.TransformPoint(new Vector3(-0.35f, 1.35f, 1.35f));
                        rot = root.rotation;
                        fov = adsZoom ? 42f : 62f;
                    }
                    else if (seat == CrewSeatRole.Gunner)
                    {
                        pos = barrel.position + barrel.forward * 0.65f + barrel.up * 0.18f + barrel.right * 0.22f;
                        rot = barrel.rotation;
                        fov = adsZoom ? 20f : 48f;
                    }
                    else
                    {
                        float gunPitch = vehicle != null ? vehicle.GunPitchDeg : 0f;
                        float viewPitch = -gunPitch;
                        Quaternion cupolaRot = Quaternion.Euler(
                            viewPitch,
                            turret.eulerAngles.y,
                            0f);
                        cupolaRot = barrel.rotation;
                        Vector3 hatchAnchor = turret.position + Vector3.up * 1.15f;
                        pos = hatchAnchor - (cupolaRot * Vector3.forward) * 5.2f + Vector3.up * 1.05f;
                        rot = cupolaRot;
                        fov = adsZoom ? 32f : 60f;
                    }
                    return;
                }

                case UnitCategory.FieldArtillery:
                {
                    FieldArtilleryController gun = entity as FieldArtilleryController;
                    Transform turret = gun != null && gun.TurretPivot != null ? gun.TurretPivot : root;
                    Transform barrel = gun != null && gun.GunBarrelPivot != null ? gun.GunBarrelPivot : turret;
                    if (entity.ActiveSeat == CrewSeatRole.Gunner && !entity.IsIndirectFireMode)
                    {
                        pos = barrel.position - barrel.forward * 0.35f + barrel.up * 0.28f - barrel.right * 0.28f;
                        rot = barrel.rotation;
                        fov = adsZoom ? 22f : 50f;
                    }
                    else
                    {
                        float gunPitch = gun != null ? gun.GunPitchDeg : 0f;
                        float viewPitch = (gun != null && gun.IsIndirectFireMode)
                            ? 16f
                            : -gunPitch;
                        Quaternion obsRot = Quaternion.Euler(viewPitch, turret.eulerAngles.y, 0f);
                        pos = root.position - (obsRot * Vector3.forward) * 3.8f + Vector3.up * 2.0f;
                        rot = obsRot;
                        fov = adsZoom ? 36f : 60f;
                    }
                    return;
                }

                case UnitCategory.Aircraft:
                default:
                {
                    if (_aircraftCockpitView)
                    {
                        pos = root.TransformPoint(new Vector3(0f, 0.72f, -0.25f));
                        rot = root.rotation;
                        fov = adsZoom ? 42f : 66f;
                    }
                    else
                    {
                        pos = root.position - root.forward * 11.5f + root.up * 3.8f;
                        rot = Quaternion.LookRotation((root.position + root.forward * 45f - Vector3.up * 2.5f) - pos, Vector3.up);
                        fov = adsZoom ? 42f : 64f;
                    }
                    return;
                }
            }
        }

        public void UpdateDeathCamera(float dt)
        {
            _deathElapsed += dt;
            if (_killer != null)
            {
                float t = Mathf.Clamp01(_deathElapsed / 2.3f); t = t * t * (3f - 2f * t);
                Vector3 focus = _killer.position + Vector3.up * 1.2f;
                Vector3 end = focus - _killer.forward * 6f + Vector3.up * 3f;
                _camera.transform.position = Vector3.Lerp(_deathStart, end, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 6f);
                Vector3 look = focus - _camera.transform.position;
                if (look.sqrMagnitude > 0.01f) _camera.transform.rotation = Quaternion.LookRotation(look.normalized);
                _camera.fieldOfView = 58f;
                return;
            }
            _deathOrbitAngleDeg += dt * 16f;
            float rad = _deathOrbitAngleDeg * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Cos(rad) * 18f, 14f, Mathf.Sin(rad) * 18f);
            Vector3 targetPos = _deathFocusPos + offset;

            _camera.transform.position = Vector3.Lerp(_camera.transform.position, targetPos, Mathf.Clamp01(dt * 3.5f));
            Vector3 lookDir = (_deathFocusPos + Vector3.up * 1.2f) - _camera.transform.position;
            if (lookDir.sqrMagnitude > 0.01f)
            {
                _camera.transform.rotation = Quaternion.Slerp(
                    _camera.transform.rotation,
                    Quaternion.LookRotation(lookDir.normalized, Vector3.up),
                    Mathf.Clamp01(dt * 5f));
            }
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, 62f, Mathf.Clamp01(dt * 4f));
        }
    }
}
