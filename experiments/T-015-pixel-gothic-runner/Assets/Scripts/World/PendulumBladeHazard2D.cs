using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.World
{
    /// <summary>
    /// Pivoting executioner pendulum blade that swings across platforming gaps.
    /// Deals unparryable damage (respects dash i-frames).
    /// </summary>
    public class PendulumBladeHazard2D : MonoBehaviour
    {
        public float swingAngle = 52f;
        public float swingSpeed = 2.4f;
        public float phaseOffset = 0f;
        public int damage = 24;
        private float _cooldown;

        private void Update()
        {
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;
            float angle = Mathf.Sin(Time.time * swingSpeed + phaseOffset) * swingAngle;
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void OnTriggerEnter2D(Collider2D other) => HandleBladeTrigger(other);

        public void HandleBladeTrigger(Collider2D other)
        {
            if (_cooldown > 0f || !other.CompareTag("Player")) return;
            var dmg = other.GetComponent<IDamageable>();
            if (dmg == null) return;

            float pushDir = Mathf.Sign(other.transform.position.x - transform.position.x);
            if (Mathf.Approximately(pushDir, 0f)) pushDir = 1f;
            bool hit = dmg.TakeDamage(new DamageInfo
            {
                amount = damage,
                knockback = new Vector2(pushDir * 7.2f, 4.5f),
                hitPoint = other.transform.position + Vector3.up * 0.7f,
                attacker = gameObject,
                isHeavy = true,
                isParryable = false
            });
            if (hit)
                _cooldown = 0.65f;
        }
    }
}
