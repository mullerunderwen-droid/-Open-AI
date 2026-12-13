using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.World
{
    /// <summary>
    /// Wall-mounted dart/crossbow launcher that telegraphs with a rune flash then fires a parryable trap projectile.
    /// </summary>
    public class WallDartTrap2D : MonoBehaviour
    {
        public Vector2 fireDirection = Vector2.left;
        public float fireInterval = 2.3f;
        public float phaseOffset = 0f;
        public float dartSpeed = 11.5f;
        public float dartDamage = 20f;
        public Sprite projectileSprite;
        public Color tintColor = new Color(0.95f, 0.35f, 0.25f, 1f);

        private SpriteRenderer _sr;
        private Transform _player;
        private float _timer;
        private bool _warned;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _timer = fireInterval - (phaseOffset % Mathf.Max(0.5f, fireInterval));
        }

        private void Update()
        {
            if (_player == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) _player = p.transform;
            }

            _timer -= Time.deltaTime;
            if (!_warned && _timer <= 0.45f)
            {
                _warned = true;
                if (_sr != null) _sr.color = new Color(1f, 0.85f, 0.28f, 1f);
            }

            if (_timer <= 0f)
            {
                _timer = fireInterval;
                _warned = false;
                if (_sr != null) _sr.color = Color.white;

                if (_player != null && Vector2.Distance(transform.position, _player.position) <= 21f)
                    FireDart();
            }
        }

        private void FireDart()
        {
            var go = new GameObject("TrapDart");
            go.layer = LayerMask.NameToLayer("Projectile");
            Vector2 dir = fireDirection.sqrMagnitude > 0.01f ? fireDirection.normalized : Vector2.left;
            go.transform.position = transform.position + (Vector3)(dir * 0.65f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = projectileSprite != null ? projectileSprite : GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();
            sr.color = tintColor;
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 15;
            go.transform.localScale = projectileSprite != null ? Vector3.one * 1.1f : new Vector3(0.55f, 0.16f, 1f);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.22f;

            var proj = go.AddComponent<CursedProjectile>();
            proj.isParryable = true;
            proj.Launch(dir, dartSpeed, dartDamage, gameObject);
            GameEvents.RaiseSfxRequested(SfxId.TrapTrigger);
        }
    }
}
