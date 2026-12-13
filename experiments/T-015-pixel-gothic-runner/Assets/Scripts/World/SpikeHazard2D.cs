using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;
using GothicRunner.Player;

namespace GothicRunner.World
{
    public class SpikeHazard2D : MonoBehaviour
    {
        public int damage = 18;
        private float _cooldown;

        private void Update()
        {
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_cooldown > 0f || !other.CompareTag("Player")) return;
            _cooldown = 0.65f;

            var dmg = other.GetComponent<IDamageable>();
            var motor = other.GetComponent<PlayerMotor2D>();
            var rb = other.GetComponent<Rigidbody2D>();
            if (dmg != null)
            {
                dmg.TakeDamage(new DamageInfo
                {
                    amount = damage,
                    knockback = Vector2.zero,
                    hitPoint = other.transform.position,
                    attacker = gameObject,
                    isHeavy = false,
                    isParryable = false
                });
            }
            if (motor != null)
            {
                other.transform.position = motor.LastSafeGroundPos + Vector3.up * 0.35f;
                if (rb != null) rb.linearVelocity = Vector2.zero;
                motor.GrantInvulnerability(0.85f);
                GameEvents.RaiseBannerMessage("触发尖刺陷阱！已返回安全落脚点");
            }
        }
    }
}
