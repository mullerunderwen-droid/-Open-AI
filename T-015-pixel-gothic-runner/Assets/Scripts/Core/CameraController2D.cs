using UnityEngine;

namespace GothicRunner.Core
{
    public class CameraController2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 followOffset = new Vector2(2.2f, 1.8f);
        [SerializeField] private float smoothTimeX = 0.14f;
        [SerializeField] private float smoothTimeY = 0.18f;
        [SerializeField] private Vector2 minBounds = new Vector2(8f, -1f);
        [SerializeField] private Vector2 maxBounds = new Vector2(448f, 26f);

        public void SetWorldBounds(Vector2 min, Vector2 max)
        {
            minBounds = min;
            maxBounds = max;
        }

        private float _velX;
        private float _velY;
        private float _trauma;
        private bool _bossLocked;
        private Vector2 _bossLockCenter;
        private float _facingSign = 1f;

        private void Awake()
        {
            if (Application.isMobilePlatform)
            {
                var uac = GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (uac != null) uac.renderPostProcessing = false;
            }
        }

        public void SetTarget(Transform t) => target = t;

        public void LockToBossArena(Vector2 center)
        {
            _bossLocked = true;
            _bossLockCenter = center;
        }

        public void UnlockBossArena()
        {
            _bossLocked = false;
        }

        public void AddTrauma(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        private void OnEnable()
        {
            GameEvents.OnScreenShakeRequested += AddTrauma;
        }

        private void OnDisable()
        {
            GameEvents.OnScreenShakeRequested -= AddTrauma;
        }

        private void LateUpdate()
        {
            if (target == null)
                return;

            if (Mathf.Abs(target.localScale.x) > 0.01f)
                _facingSign = Mathf.Sign(target.localScale.x);

            Vector2 desired = _bossLocked
                ? _bossLockCenter
                : new Vector2(target.position.x + followOffset.x * _facingSign, target.position.y + followOffset.y);

            desired.x = Mathf.Clamp(desired.x, minBounds.x, maxBounds.x);
            desired.y = Mathf.Clamp(desired.y, minBounds.y, maxBounds.y);

            float nx = Mathf.SmoothDamp(transform.position.x, desired.x, ref _velX, smoothTimeX, Mathf.Infinity, Time.unscaledDeltaTime);
            float ny = Mathf.SmoothDamp(transform.position.y, desired.y, ref _velY, smoothTimeY, Mathf.Infinity, Time.unscaledDeltaTime);

            Vector3 shakeOffset = Vector3.zero;
            if (_trauma > 0.001f)
            {
                float shake = _trauma * _trauma * 0.45f;
                float t = Time.unscaledTime * 28f;
                shakeOffset = new Vector3(
                    (Mathf.PerlinNoise(t, 0f) * 2f - 1f) * shake,
                    (Mathf.PerlinNoise(0f, t) * 2f - 1f) * shake,
                    0f);
                _trauma = Mathf.Max(0f, _trauma - Time.unscaledDeltaTime * 2.2f);
            }

            transform.position = new Vector3(nx, ny, -10f) + shakeOffset;
        }
    }
}
