using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.World
{
    /// <summary>
    /// Ceiling-mounted spiked crusher pillar that telegraphs, slams down, holds, and winches back up.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class CrusherPillarTrap2D : MonoBehaviour
    {
        public float dropDistance = 3.2f;
        public float idleDuration = 1.15f;
        public float telegraphDuration = 0.45f;
        public float slamSpeed = 22f;
        public float holdDuration = 0.55f;
        public float retractSpeed = 5.5f;
        public float phaseOffset = 0f;
        public int damage = 28;

        private enum State { IdleTop, Telegraph, Slam, HoldBottom, Retract }
        private State _state = State.IdleTop;
        private Vector3 _topPos;
        private Vector3 _bottomPos;
        private float _timer;
        private float _hitCooldown;
        private SpriteRenderer _sr;
        private Transform _player;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _topPos = transform.position;
            _bottomPos = _topPos + Vector3.down * dropDistance;
            _timer = Mathf.Max(0.15f, idleDuration - (phaseOffset % Mathf.Max(0.5f, idleDuration)));
        }

        private void Update()
        {
            if (_hitCooldown > 0f) _hitCooldown -= Time.deltaTime;
            if (_player == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) _player = p.transform;
            }

            switch (_state)
            {
                case State.IdleTop:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        _state = State.Telegraph;
                        _timer = telegraphDuration;
                    }
                    break;

                case State.Telegraph:
                    _timer -= Time.deltaTime;
                    transform.position = _topPos + new Vector3(Mathf.Sin(Time.time * 60f) * 0.06f, 0f, 0f);
                    if (_sr != null) _sr.color = new Color(1f, 0.45f, 0.35f, 1f);
                    if (_timer <= 0f)
                    {
                        transform.position = _topPos;
                        if (_sr != null) _sr.color = Color.white;
                        _state = State.Slam;
                    }
                    break;

                case State.Slam:
                    transform.position = Vector3.MoveTowards(transform.position, _bottomPos, slamSpeed * Time.deltaTime);
                    if ((transform.position - _bottomPos).sqrMagnitude < 0.001f)
                    {
                        transform.position = _bottomPos;
                        _state = State.HoldBottom;
                        _timer = holdDuration;
                        if (_player != null && Vector2.Distance(transform.position, _player.position) <= 14f)
                        {
                            GameEvents.RaiseScreenShakeRequested(0.16f);
                            GameEvents.RaiseSfxRequested(SfxId.TrapTrigger);
                        }
                    }
                    break;

                case State.HoldBottom:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f) _state = State.Retract;
                    break;

                case State.Retract:
                    transform.position = Vector3.MoveTowards(transform.position, _topPos, retractSpeed * Time.deltaTime);
                    if ((transform.position - _topPos).sqrMagnitude < 0.001f)
                    {
                        transform.position = _topPos;
                        _state = State.IdleTop;
                        _timer = idleDuration;
                    }
                    break;
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (_state != State.Slam && _state != State.HoldBottom) return;
            if (_hitCooldown > 0f || !other.CompareTag("Player")) return;
            var dmg = other.GetComponent<IDamageable>();
            if (dmg == null) return;

            float pushDir = Mathf.Sign(other.transform.position.x - transform.position.x);
            if (Mathf.Approximately(pushDir, 0f)) pushDir = 1f;
            bool hit = dmg.TakeDamage(new DamageInfo
            {
                amount = damage,
                knockback = new Vector2(pushDir * 8.2f, 4.5f),
                hitPoint = other.transform.position + Vector3.up * 0.6f,
                attacker = gameObject,
                isHeavy = true,
                isParryable = false
            });
            if (hit) _hitCooldown = 0.65f;
        }
    }
}
