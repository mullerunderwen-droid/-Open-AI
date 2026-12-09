using UnityEngine;
using GothicRunner.Core;

namespace GothicRunner.World
{
    public class QuestManager : MonoBehaviour
    {
        private bool _mainCompleted;
        private bool _scholarRescued;
        private bool _hiddenChestOpened;

        private void OnEnable()
        {
            GameEvents.OnBossDefeated += HandleBossDefeated;
        }

        private void OnDisable()
        {
            GameEvents.OnBossDefeated -= HandleBossDefeated;
        }

        private void Start()
        {
            Broadcast();
        }

        public void MarkScholarRescued()
        {
            if (_scholarRescued) return;
            _scholarRescued = true;
            Broadcast();
        }

        public void MarkHiddenChestOpened()
        {
            if (_hiddenChestOpened) return;
            _hiddenChestOpened = true;
            Broadcast();
        }

        public void ApplySavedState(bool mainDone, bool scholarDone, bool chestDone)
        {
            _mainCompleted = mainDone;
            _scholarRescued = scholarDone;
            _hiddenChestOpened = chestDone;
            Broadcast();
        }

        private void HandleBossDefeated()
        {
            _mainCompleted = true;
            Broadcast();
        }

        public QuestStateSnapshot GetSnapshot()
        {
            bool isCh1 = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Chapter1Scene";
            return new QuestStateSnapshot
            {
                mainCompleted = _mainCompleted,
                scholarRescued = _scholarRescued,
                hiddenChestOpened = _hiddenChestOpened,
                mainObjectiveText = _mainCompleted ? "[✓] 击败大教堂深处的断罪骑士" : (isCh1 ? "[ ] 穿越五区击败断罪处刑骑士" : "[ ] 前往大教堂祭坛击败断罪骑士"),
                branch1Text = _scholarRescued ? "[✓] 支线：登顶钟楼解救被困学者 (+15%Boss伤)" : "[ ] 支线：登顶钟楼竖井解救学者",
                branch2Text = _hiddenChestOpened ? "[✓] 支线：讨伐墓穴守墓人 / 开启秘宝" : (isCh1 ? "[ ] 支线：击败地下墓穴精英守墓人" : "[ ] 支线：搜寻钟楼隐秘宝箱")
            };
        }

        private void Broadcast()
        {
            GameEvents.RaiseQuestUpdated(GetSnapshot());
        }
    }
}
