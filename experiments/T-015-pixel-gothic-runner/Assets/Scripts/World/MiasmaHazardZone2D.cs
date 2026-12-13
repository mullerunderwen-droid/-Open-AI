using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.World
{
    /// <summary>
    /// Toxic / abyssal miasma pool that ticks damage every 0.55s and breaks player combo.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class MiasmaHazardZone2D : MonoBehaviour
    {
        public int tickDamage = 12;
        public float tickInterval = 0.55f;
        private float _tickTimer;

        private void OnTriggerStay2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;
            _tickTimer -= Time.deltaTime;
            if (_tickTimer > 0f) return;

            _tickTimer = tickInterval;
            other.GetComponent<PlayerCombat>()?.ResetCombo();
            other.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
            {
                amount = tickDamage,
                knockback = new Vector2(0f, 3.2f),
                hitPoint = other.transform.position + Vector3.up * 0.4f,
                attacker = gameObject,
                isHeavy = false,
                isParryable = false
            });
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.CompareTag("Player"))
                _tickTimer = 0f;
        }
    }
}
