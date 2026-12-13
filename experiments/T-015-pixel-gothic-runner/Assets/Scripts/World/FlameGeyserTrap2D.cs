using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.World
{
    /// <summary>
    /// Floor-mounted flame/void geyser vent that warns with glowing embers before erupting a vertical column.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class FlameGeyserTrap2D : MonoBehaviour
    {
        public float dormantDuration = 1.45f;
        public float warningDuration = 0.65f;
        public float eruptDuration = 0.95f;
        public float phaseOffset = 0f;
        public int damage = 22;
        public Color eruptColor = new Color(1f, 0.42f, 0.14f, 0.88f);

        private enum State { Dormant, Warning, Erupting }
        private State _state = State.Dormant;
        private float _timer;
        private float _hitCooldown;
        private SpriteRenderer _sr;
        private BoxCollider2D _col;
        private GameObject _columnGo;
        private SpriteRenderer _colSr;
        private Transform _player;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _col = GetComponent<BoxCollider2D>();
            _col.isTrigger = true;
            _col.enabled = false;

            _columnGo = new GameObject("GeyserColumn");
            _columnGo.transform.SetParent(transform, false);
            _columnGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            _columnGo.transform.localScale = new Vector3(1.1f, 3.2f, 1f);
            _colSr = _columnGo.AddComponent<SpriteRenderer>();
            _colSr.sprite = GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();
            _colSr.color = eruptColor;
            _colSr.sortingLayerName = "Actors";
            _colSr.sortingOrder = 14;
            _columnGo.SetActive(false);

            _timer = Mathf.Max(0.15f, dormantDuration - (phaseOffset % Mathf.Max(0.5f, dormantDuration)));
        }

        private void Update()
        {
            if (_hitCooldown > 0f) _hitCooldown -= Time.deltaTime;
            if (_player == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) _player = p.transform;
            }

            _timer -= Time.deltaTime;
            switch (_state)
            {
                case State.Dormant:
                    if (_timer <= 0f)
                    {
                        _state = State.Warning;
                        _timer = warningDuration;
                        if (_sr != null) _sr.color = new Color(1f, 0.82f, 0.25f, 1f);
                    }
                    break;

                case State.Warning:
                    if (_sr != null)
                    {
                        float pulse = 0.65f + Mathf.PingPong(Time.time * 8f, 0.35f);
                        _sr.color = new Color(1f, pulse, 0.20f, 1f);
                    }
                    if (_timer <= 0f)
                    {
                        _state = State.Erupting;
                        _timer = eruptDuration;
                        _col.enabled = true;
                        _columnGo.SetActive(true);
                        if (_player != null && Vector2.Distance(transform.position, _player.position) <= 15f)
                            GameEvents.RaiseSfxRequested(SfxId.TrapTrigger);
                    }
                    break;

                case State.Erupting:
                    if (_colSr != null)
                    {
                        Color c = eruptColor;
                        c.a = 0.68f + Mathf.PingPong(Time.time * 12f, 0.28f);
                        _colSr.color = c;
                    }
                    if (_timer <= 0f)
                    {
                        _state = State.Dormant;
                        _timer = dormantDuration;
                        _col.enabled = false;
                        _columnGo.SetActive(false);
                        if (_sr != null) _sr.color = Color.white;
                    }
                    break;
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (_state != State.Erupting || _hitCooldown > 0f || !other.CompareTag("Player")) return;
            var dmg = other.GetComponent<IDamageable>();
            if (dmg == null) return;

            bool hit = dmg.TakeDamage(new DamageInfo
            {
                amount = damage,
                knockback = new Vector2(0f, 7.2f),
                hitPoint = other.transform.position + Vector3.up * 0.5f,
                attacker = gameObject,
                isHeavy = true,
                isParryable = false
            });
            if (hit) _hitCooldown = 0.55f;
        }
    }
}
