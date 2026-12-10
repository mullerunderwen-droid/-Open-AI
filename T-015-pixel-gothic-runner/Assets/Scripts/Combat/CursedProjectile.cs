using UnityEngine;
using GothicRunner.Core;

namespace GothicRunner.Combat
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class CursedProjectile : MonoBehaviour
    {
        private Vector2 _velocity;
        private float _damage;
        private float _lifetime = 4f;
        private GameObject _owner;
        private SpriteRenderer _sr;

        public bool isParryable = true;
        public bool ReflectedByPlayer { get; private set; }

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
        }

        public void Launch(Vector2 direction, float speed, float damage, GameObject owner)
        {
            _velocity = direction.normalized * speed;
            _damage = damage;
            _owner = owner;
            ReflectedByPlayer = false;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        public void ReflectFromPlayer(GameObject player)
        {
            ReflectedByPlayer = true;
            _owner = player;
            _velocity = -_velocity * 1.65f;
            _damage *= 1.9f;
            _lifetime = 3.5f;
            gameObject.layer = LayerMask.NameToLayer("Default");
            if (_sr != null)
                _sr.color = new Color(1f, 0.85f, 0.25f, 1f);
            float angle = Mathf.Atan2(_velocity.y, _velocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void Update()
        {
            transform.position += (Vector3)(_velocity * Time.deltaTime);
            _lifetime -= Time.deltaTime;
            if (_lifetime <= 0f)
                Destroy(gameObject);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null)
                return;

            if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
            {
                Destroy(gameObject);
                return;
            }

            if (!ReflectedByPlayer)
            {
                if (!other.CompareTag("Player"))
                    return;

                var dmgTarget = other.GetComponentInParent<IDamageable>();
                if (dmgTarget != null)
                {
                    var info = new DamageInfo
                    {
                        amount = _damage,
                        knockback = new Vector2(Mathf.Sign(_velocity.x) * 4.5f, 3f),
                        hitPoint = transform.position,
                        attacker = gameObject,
                        isHeavy = !isParryable,
                        isParryable = isParryable,
                        isCrit = false
                    };
                    bool hit = dmgTarget.TakeDamage(info);
                    if (!hit)
                    {
                        // Check if parried by player
                        var combat = other.GetComponentInParent<PlayerCombat>();
                        if (combat != null)
                        {
                            ReflectFromPlayer(other.gameObject);
                            return;
                        }
                    }
                    Destroy(gameObject);
                }
            }
            else
            {
                if (other.CompareTag("Player"))
                    return;

                var dmgTarget = other.GetComponentInParent<IDamageable>();
                if (dmgTarget != null)
                {
                    var info = new DamageInfo
                    {
                        amount = _damage,
                        knockback = new Vector2(Mathf.Sign(_velocity.x) * 6f, 3f),
                        hitPoint = transform.position,
                        attacker = _owner,
                        isHeavy = true,
                        isParryable = false,
                        isCrit = true
                    };
                    dmgTarget.TakeDamage(info);
                    GameEvents.RaiseSfxRequested(SfxId.HitEnemy);
                    Destroy(gameObject);
                }
            }
        }
    }
}
