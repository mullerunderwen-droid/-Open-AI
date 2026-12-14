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
            string s = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (s == "Chapter2Scene")
            {
                return new QuestStateSnapshot
                {
                    mainCompleted = _mainCompleted,
                    scholarRescued = _scholarRescued,
                    hiddenChestOpened = _hiddenChestOpened,
                    mainObjectiveText = _mainCompleted ? "[✓] 击败猩红疫病大主教" : "[ ] 穿越疫病水道击败猩红大主教",
                    branch1Text = _scholarRescued ? "[✓] 支线：攀登熔炉竖井解救炼金学者" : "[ ] 支线：攀登熔炉竖井解救学者",
                    branch2Text = _hiddenChestOpened ? "[✓] 支线：讨伐血狱典狱官" : "[ ] 支线：讨伐血狱典狱官（精英）"
                };
            }
            if (s == "Chapter3Scene")
            {
                return new QuestStateSnapshot
                {
                    mainCompleted = _mainCompleted,
                    scholarRescued = _scholarRescued,
                    hiddenChestOpened = _hiddenChestOpened,
                    mainObjectiveText = _mainCompleted ? "[✓] 击败蚀月堕天圣主（前往第四章）" : "[ ] 登临蚀月王座击败堕天圣主",
                    branch1Text = _scholarRescued ? "[✓] 支线：跨越虚空双塔解救星象先知" : "[ ] 支线：跨越虚空双塔解救先知",
                    branch2Text = _hiddenChestOpened ? "[✓] 支线：讨伐蚀月审判长" : "[ ] 支线：讨伐蚀月审判长（精英）"
                };
            }
            if (s == "Chapter4Scene")
            {
                return new QuestStateSnapshot
                {
                    mainCompleted = _mainCompleted,
                    scholarRescued = _scholarRescued,
                    hiddenChestOpened = _hiddenChestOpened,
                    mainObjectiveText = _mainCompleted ? "[✓] 击败霜骸教皇 · 维尔加（前往第五章）" : "[ ] 穿越双岔寒渊击败霜骸教皇",
                    branch1Text = "[分支] 上路：天穹冰桥（封印T4·霜牙影匕）",
                    branch2Text = _hiddenChestOpened ? "[✓] 已解封上路高台传奇秘宝" : "[分支] 下路：沉渊寒窟（封印T4·永冻冰霜杖）"
                };
            }
            if (s == "Chapter5Scene")
            {
                return new QuestStateSnapshot
                {
                    mainCompleted = _mainCompleted,
                    scholarRescued = _scholarRescued,
                    hiddenChestOpened = _hiddenChestOpened,
                    mainObjectiveText = _mainCompleted ? "[✓] 击败初火余烬君王 · 五章史诗通关！" : "[ ] 攻破王庭击败初火余烬君王",
                    branch1Text = "[分支] 上路：外城熔岩壁垒（封印T5·蚀日巨剑）",
                    branch2Text = _hiddenChestOpened ? "[✓] 已解封王庭封印传奇秘宝" : "[分支] 下路：内殿暗影回廊（封印T5·断世重斧）"
                };
            }
            bool isCh1 = s == "Chapter1Scene";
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
