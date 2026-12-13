using UnityEngine;

namespace GothicRunner.World
{
    /// <summary>
    /// Seamless 3-panel horizontal parallax layer (60 world units wide per 1920px @ PPU 32).
    /// </summary>
    public class ParallaxLayerController : MonoBehaviour
    {
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float parallaxFactorX = 0.2f;
        [SerializeField] private float parallaxFactorY = 0.05f;
        [SerializeField] private float tileWidthWorld = 60f;
        [SerializeField] private float yOffset = 6f;

        private Transform[] _panels;
        private Vector3 _startCamPos;

        public void Configure(Transform cam, Sprite sprite, float factorX, float factorY, string sortingLayer, int sortingOrder, Color tint, float yPos)
        {
            cameraTransform = cam;
            parallaxFactorX = factorX;
            parallaxFactorY = factorY;
            yOffset = yPos;
            tileWidthWorld = sprite != null ? sprite.bounds.size.x : 60f;

            _panels = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                var p = new GameObject($"Panel_{i}");
                p.transform.SetParent(transform, false);
                p.transform.localPosition = new Vector3((i - 1) * tileWidthWorld, 0f, 0f);
                var sr = p.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingLayerName = sortingLayer;
                sr.sortingOrder = sortingOrder;
                sr.color = tint;
                _panels[i] = p.transform;
            }
        }

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;
            if (cameraTransform != null)
                _startCamPos = cameraTransform.position;
        }

        private void LateUpdate()
        {
            if (cameraTransform == null || tileWidthWorld <= 0.1f)
                return;

            float camX = cameraTransform.position.x;
            float camY = cameraTransform.position.y;
            float distX = (camX - _startCamPos.x) * parallaxFactorX;
            float distY = (camY - _startCamPos.y) * parallaxFactorY;

            // Keep the layer anchored relative to camera while scrolling seamlessly
            float rel = (camX - _startCamPos.x) * (1f - parallaxFactorX);
            float centerX = _startCamPos.x + distX + Mathf.Floor(rel / tileWidthWorld + 0.5f) * tileWidthWorld;
            transform.position = new Vector3(centerX, yOffset + distY, 0f);
        }
    }
}
