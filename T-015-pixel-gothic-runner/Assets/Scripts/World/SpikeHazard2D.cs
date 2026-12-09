using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.World
{
    public class SpikeHazard2D : MonoBehaviour
    {
        public int damage = 18;
        public Vector2 knockback = new Vector2(-4.5f, 8.5f);
        private float _cooldown;

        private void Update()
        {
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_cooldown > 0f || !other.CompareTag("Player")) return;
            _cooldown = 0.45f;
            var dmg = other.GetComponent<IDamageable>();
            if (dmg != null)
            {
                float dir = other.transform.position.x >= transform.position.x ? 1f : -1f;
                dmg.TakeDamage(new DamageInfo
                {
                    amount = damage,
                    knockback = new Vector2(dir * Mathf.Abs(knockback.x), knockback.y),
                    hitPoint = other.transform.position,
                    attacker = gameObject,
                    isHeavy = false,
                    isParryable = false
                });
            }
        }
    }
}
