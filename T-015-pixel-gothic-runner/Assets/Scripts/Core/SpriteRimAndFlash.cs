using UnityEngine;

namespace GothicRunner.Core
{
    /// <summary>
    /// Adds a cool moonlight rim-light silhouette behind pixel sprites and white hit-flash feedback.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteRimAndFlash : MonoBehaviour
    {
        [SerializeField] private Color defaultRimColor = new Color(0.35f, 0.77f, 1.0f, 0.42f);
        [SerializeField] private Vector2 rimOffset = new Vector2(0f, 0.045f);
        [SerializeField] private Material rimMaterial;

        private SpriteRenderer _mainRenderer;
        private SpriteRenderer _rimRenderer;
        private Color _baseTint = Color.white;
        private Color _activeRimColor;
        private float _flashTimer;
        private float _rimOverrideTimer;

        private void Awake()
        {
            _mainRenderer = GetComponent<SpriteRenderer>();
            _baseTint = _mainRenderer.color;
            _activeRimColor = defaultRimColor;

            var rimGo = new GameObject("RimSilhouette");
            rimGo.transform.SetParent(transform, false);
            rimGo.transform.localPosition = new Vector3(rimOffset.x, rimOffset.y, 0.01f);
            rimGo.transform.localScale = Vector3.one * 1.03f;

            _rimRenderer = rimGo.AddComponent<SpriteRenderer>();
            _rimRenderer.sortingLayerID = _mainRenderer.sortingLayerID;
            _rimRenderer.sortingOrder = _mainRenderer.sortingOrder - 1;
            _rimRenderer.color = _activeRimColor;
            if (rimMaterial != null)
                _rimRenderer.sharedMaterial = rimMaterial;
        }

        public void SetRimMaterial(Material mat)
        {
            rimMaterial = mat;
            if (_rimRenderer != null && mat != null)
                _rimRenderer.sharedMaterial = mat;
        }

        public void SetDefaultRimColor(Color c)
        {
            defaultRimColor = c;
            if (_rimOverrideTimer <= 0f)
                _activeRimColor = defaultRimColor;
        }

        public void TriggerHitFlash(float duration = 0.09f)
        {
            _flashTimer = Mathf.Max(_flashTimer, duration);
            if (_mainRenderer != null)
                _mainRenderer.color = new Color(2.2f, 2.2f, 2.2f, 1f);
        }

        public void TriggerTemporaryRim(Color c, float duration)
        {
            _activeRimColor = c;
            _rimOverrideTimer = Mathf.Max(_rimOverrideTimer, duration);
        }

        private void LateUpdate()
        {
            if (_mainRenderer == null)
                return;

            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.unscaledDeltaTime;
                if (_flashTimer <= 0f)
                    _mainRenderer.color = _baseTint;
            }

            if (_rimOverrideTimer > 0f)
            {
                _rimOverrideTimer -= Time.unscaledDeltaTime;
                if (_rimOverrideTimer <= 0f)
                    _activeRimColor = defaultRimColor;
            }

            if (_rimRenderer != null)
            {
                _rimRenderer.sprite = _mainRenderer.sprite;
                _rimRenderer.flipX = _mainRenderer.flipX;
                _rimRenderer.color = _activeRimColor;
                _rimRenderer.enabled = _mainRenderer.enabled;
            }
        }
    }
}
