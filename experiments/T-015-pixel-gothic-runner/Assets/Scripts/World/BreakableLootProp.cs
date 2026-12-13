using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;
using GothicRunner.Progression;
using GothicRunner.Player;

namespace GothicRunner.World
{
    public class BreakableLootProp : MonoBehaviour, IDamageable
    {
        public int expValue = 18;
        public int healAmount = 10;
        private bool _broken;

        public bool TakeDamage(DamageInfo info)
        {
            if (_broken) return false;
            _broken = true;

            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                p.GetComponent<PlayerProgression>()?.AddExp(expValue);
                p.GetComponent<PlayerHealth>()?.Heal(healAmount);
                p.GetComponent<PlayerCombat>()?.RegisterExternalComboHit();
            }
            CombatVfxSpawner.SpawnBurst(transform.position + Vector3.up * 0.4f, new Color(0.55f, 0.92f, 1f, 1f), 7);
            GameEvents.RaiseSfxRequested(SfxId.ChestOpen);
            Destroy(gameObject);
            return true;
        }
    }
}
