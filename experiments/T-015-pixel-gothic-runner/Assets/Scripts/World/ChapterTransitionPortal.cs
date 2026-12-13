using UnityEngine;
using UnityEngine.Rendering.Universal;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Progression;

namespace GothicRunner.World
{
    /// <summary>
    /// End-of-chapter transition altar unlocked when the chapter boss falls.
    /// Carries player stats & gear to the next chapter, or celebrates Trilogy Victory in Chapter 3.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ChapterTransitionPortal : MonoBehaviour
    {
        public string targetSceneName;
        public string portalTitle = "前往下一章";
        public bool unlockedByDefault;

        private bool _unlocked;
        private bool _triggered;
        private SpriteRenderer _sr;
        private Light2D _light;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _light = GetComponentInChildren<Light2D>();
            SetVisualState(unlockedByDefault);
        }

        private void OnEnable()
        {
            GameEvents.OnBossDefeated += HandleBossDefeated;
        }

        private void OnDisable()
        {
            GameEvents.OnBossDefeated -= HandleBossDefeated;
        }

        private void HandleBossDefeated()
        {
            SetVisualState(true);
            GameEvents.RaiseBannerMessage($"章节传送门已开启！踏入【{portalTitle}】");
        }

        public void SetVisualState(bool unlocked)
        {
            _unlocked = unlocked;
            if (_sr != null)
            {
                var c = string.IsNullOrEmpty(targetSceneName)
                    ? new Color(1f, 0.85f, 0.35f, unlocked ? 1f : 0.28f)
                    : new Color(0.55f, 0.82f, 1f, unlocked ? 1f : 0.28f);
                _sr.color = c;
            }
            if (_light != null)
                _light.intensity = unlocked ? 1.8f : 0.25f;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_unlocked || _triggered || !other.CompareTag("Player")) return;
            _triggered = true;

            if (!string.IsNullOrEmpty(targetSceneName))
            {
                FindFirstObjectByType<SaveLoadManager>()?.TransitionToChapterWithCarryOver(targetSceneName);
            }
            else
            {
                other.GetComponent<PlayerHealth>()?.Heal(999);
                other.GetComponent<PlayerProgression>()?.AddExp(500);
                GameEvents.RaiseSfxRequested(SfxId.LevelUp);
                GameEvents.RaiseBannerMessage("★ 恭喜通关《哥特像素跑酷》全部三章史诗试炼！可在菜单随时自由选章挑战 ★");
            }
        }
    }
}
