using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;
using GothicRunner.Progression;
using GothicRunner.Player;

namespace GothicRunner.World
{
    public class BloodAltarInteractable : MonoBehaviour
    {
        public string altarName = "鲜血祭坛";
        private bool _used;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_used || !other.CompareTag("Player")) return;
            _used = true;

            other.GetComponent<PlayerProgression>()?.AddExp(95);
            other.GetComponent<PlayerHealth>()?.Heal(50);
            other.GetComponent<PlayerCombat>()?.GrantPerfectCritBuff();

            var sr = GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = new Color(0.5f, 0.5f, 0.55f, 1f);

            GameEvents.RaiseSfxRequested(SfxId.LevelUp);
            GameEvents.RaiseBannerMessage($"激活【{altarName}】：获得 +95 EXP、+50 生命与必暴击祝福！");
        }
    }
}
