using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Nomonhan.Core;

namespace Nomonhan.UI
{
    /// <summary>
    /// Death takeover panel shown when the player's possessed unit is killed in battle.
    /// In accordance with Easy Red 2 seamless possession mechanics, allows immediate
    /// 0-ticket takeover of surviving squadmates or friendly units via Space hotkey or UI list.
    /// </summary>
    public sealed class DeathTakeoverPanel : MonoBehaviour
    {
        private IBattleHudBridge _bridge;
        private Action _onOpenDeploymentMap;

        private RectTransform _candidatesContainer;
        private readonly List<GameObject> _candidateGos = new List<GameObject>();
        private readonly List<int> _renderedCandidateIds = new List<int>();
        private readonly List<Text> _renderedCandidateTexts = new List<Text>();
        private GameObject _emptyNoticeGo;
        private Text _candidateCountText;

        public static DeathTakeoverPanel Create(
            Transform parent,
            IBattleHudBridge bridge,
            Action onOpenDeploymentMap)
        {
            GameObject rootGo = new GameObject("DeathTakeoverPanel", typeof(RectTransform));
            rootGo.transform.SetParent(parent, false);

            RectTransform rootRt = rootGo.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            DeathTakeoverPanel panel = rootGo.AddComponent<DeathTakeoverPanel>();
            panel._bridge = bridge;
            panel._onOpenDeploymentMap = onOpenDeploymentMap;
            panel.BuildUi(rootRt);
            panel.SetVisible(false);
            return panel;
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
            if (visible)
            {
                ClearCandidateButtons();
                RefreshCandidates();
            }
        }

        public void Refresh(HudPlayerTelemetry telemetry)
        {
            if (_bridge == null || !_bridge.IsCampaignStarted)
            {
                SetVisible(false);
                return;
            }

            bool playerDead = telemetry == null || !telemetry.HasAlivePlayerUnit;
            bool shouldBeVisible = playerDead && (telemetry == null || !telemetry.IsDeathReplayPlaying) && _bridge.Director != null && _bridge.Director.CurrentOutcome == BattleOutcome.Ongoing;

            if (gameObject.activeSelf != shouldBeVisible)
            {
                SetVisible(shouldBeVisible);
            }
            else if (shouldBeVisible)
            {
                RefreshCandidates();
            }
        }

        private void BuildUi(RectTransform root)
        {
            // Dark red-tinted vignette backdrop
            UiBuilder.CreatePanel(
                root,
                "Backdrop",
                new Color(0.12f, 0.04f, 0.04f, 0.85f),
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            // Center Modal Panel
            RectTransform modal = UiBuilder.CreatePanel(
                root,
                "Modal",
                UiBuilder.ColorPanelBg,
                new Vector2(0.25f, 0.15f),
                new Vector2(0.75f, 0.85f),
                Vector2.zero,
                Vector2.zero);

            // Red warning top bar
            UiBuilder.CreatePanel(
                modal,
                "WarningBar",
                UiBuilder.ColorDamageRed,
                new Vector2(0f, 0.96f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            // KIA Banner Title
            UiBuilder.CreateText(
                modal,
                "KiaTitle",
                "阵亡 / KIA — 本作战单位已被击毁",
                26,
                UiBuilder.ColorDamageRed,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.82f),
                new Vector2(0.95f, 0.95f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateText(
                modal,
                "KiaSub",
                "请迅速接管存活友军或重新部署，保持前线攻势！(无缝接管消耗 0 战备票数)",
                14,
                UiBuilder.ColorTextMuted,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.74f),
                new Vector2(0.95f, 0.82f),
                Vector2.zero,
                Vector2.zero);

            // Action Buttons Row: [Space] 立即接管最近友军 | [M] 打开战术地图
            UiBuilder.CreateButton(
                modal,
                "QuickTakeoverBtn",
                "[Space] 立即接管最近友军 (0票数)",
                18,
                UiBuilder.ColorHealthGreen,
                Color.black,
                new Vector2(0.08f, 0.60f),
                new Vector2(0.50f, 0.70f),
                Vector2.zero,
                Vector2.zero,
                OnQuickTakeoverClicked);

            UiBuilder.CreateButton(
                modal,
                "OpenMapBtn",
                "[M] 打开战术地图重新部署",
                18,
                UiBuilder.ColorCardBg,
                UiBuilder.ColorTextWhite,
                new Vector2(0.52f, 0.60f),
                new Vector2(0.92f, 0.70f),
                Vector2.zero,
                Vector2.zero,
                OnOpenMapClicked);

            // Surviving Friendly Candidates List Header
            _candidateCountText = UiBuilder.CreateText(
                modal,
                "ListHeader",
                "【前线存活可接管友军序列】",
                16,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleLeft,
                new Vector2(0.08f, 0.52f),
                new Vector2(0.92f, 0.58f),
                Vector2.zero,
                Vector2.zero);

            // Candidates Container
            _candidatesContainer = UiBuilder.CreatePanel(
                modal,
                "CandidatesScroll",
                new Color(0.10f, 0.11f, 0.13f, 0.90f),
                new Vector2(0.08f, 0.05f),
                new Vector2(0.92f, 0.50f),
                Vector2.zero,
                Vector2.zero);
        }

        private void OnQuickTakeoverClicked()
        {
            if (_bridge != null)
            {
                bool success = _bridge.RequestPossessNearestOnDeath();
                if (success)
                {
                    SetVisible(false);
                }
            }
        }

        private void OnOpenMapClicked()
        {
            SetVisible(false);
            if (_onOpenDeploymentMap != null)
            {
                _onOpenDeploymentMap.Invoke();
            }
        }

        private void RefreshCandidates()
        {
            if (_candidatesContainer == null || _bridge == null)
            {
                return;
            }

            List<RuntimeUnitRecord> candidates = _bridge.GetDeathTakeoverCandidates();
            int count = candidates != null ? candidates.Count : 0;

            if (_candidateCountText != null)
            {
                _candidateCountText.text = string.Format("【前线存活可接管友军序列 — 共 {0} 个单位】", count);
            }

            if (candidates == null || candidates.Count == 0)
            {
                if (_renderedCandidateIds.Count > 0)
                {
                    ClearCandidateButtons();
                }
                if (_emptyNoticeGo == null)
                {
                    Text emptyTxt = UiBuilder.CreateText(
                        _candidatesContainer,
                        "EmptyNotice",
                        "当前区域附近暂无可接管友军，请按 [M] 打开战术地图从后方战备部署！",
                        14,
                        UiBuilder.ColorTextMuted,
                        TextAnchor.MiddleCenter,
                        Vector2.zero,
                        Vector2.one,
                        Vector2.zero,
                        Vector2.zero);
                    _emptyNoticeGo = emptyTxt.gameObject;
                }
                return;
            }

            if (_emptyNoticeGo != null)
            {
                Destroy(_emptyNoticeGo);
                _emptyNoticeGo = null;
            }

            // Keep currently displayed alive candidates pinned in stable button slots so distance rank changes never destroy a clicked Button!
            if (_renderedCandidateIds.Count > 0)
            {
                var byId = new Dictionary<int, RuntimeUnitRecord>(candidates.Count);
                for (int i = 0; i < candidates.Count; i++)
                {
                    byId[candidates[i].UnitId] = candidates[i];
                }

                bool allRenderedStillAlive = true;
                for (int i = 0; i < _renderedCandidateIds.Count; i++)
                {
                    if (!byId.ContainsKey(_renderedCandidateIds[i]))
                    {
                        allRenderedStillAlive = false;
                        break;
                    }
                }

                if (allRenderedStillAlive)
                {
                    for (int i = 0; i < _renderedCandidateIds.Count; i++)
                    {
                        if (i < _renderedCandidateTexts.Count && _renderedCandidateTexts[i] != null)
                        {
                            _renderedCandidateTexts[i].text = FormatCandidateDescription(byId[_renderedCandidateIds[i]]);
                        }
                    }
                    return;
                }
            }

            int maxToShow = Mathf.Min(candidates.Count, 6);
            ClearCandidateButtons();

            float itemHeight = 48f;
            float spacing = 6f;

            for (int i = 0; i < maxToShow; i++)
            {
                RuntimeUnitRecord record = candidates[i];
                float topOffset = i * (itemHeight + spacing) + 8f;

                RectTransform item = UiBuilder.CreatePanel(
                    _candidatesContainer,
                    "Candidate_" + record.UnitId,
                    UiBuilder.ColorCardBg,
                    new Vector2(0.02f, 1f),
                    new Vector2(0.98f, 1f),
                    new Vector2(0f, -topOffset - itemHeight),
                    new Vector2(0f, -topOffset));

                Text descText = UiBuilder.CreateText(
                    item,
                    "Desc",
                    FormatCandidateDescription(record),
                    14,
                    UiBuilder.ColorTextWhite,
                    TextAnchor.MiddleLeft,
                    new Vector2(0.04f, 0f),
                    new Vector2(0.70f, 1f),
                    Vector2.zero,
                    Vector2.zero);

                int unitId = record.UnitId;
                UiBuilder.CreateButton(
                    item,
                    "PossessBtn",
                    "接管 (0票)",
                    14,
                    UiBuilder.ColorHealthGreen,
                    Color.black,
                    new Vector2(0.75f, 0.15f),
                    new Vector2(0.96f, 0.85f),
                    Vector2.zero,
                    Vector2.zero,
                    () =>
                    {
                        if (_bridge != null)
                        {
                            bool ok = _bridge.RequestPossessUnit(unitId);
                            if (ok)
                            {
                                SetVisible(false);
                            }
                        }
                    });

                _candidateGos.Add(item.gameObject);
                _renderedCandidateIds.Add(unitId);
                _renderedCandidateTexts.Add(descText);
            }
        }

        private void ClearCandidateButtons()
        {
            for (int i = 0; i < _candidateGos.Count; i++)
            {
                if (_candidateGos[i] != null)
                {
                    Destroy(_candidateGos[i]);
                }
            }
            _candidateGos.Clear();
            _renderedCandidateIds.Clear();
            _renderedCandidateTexts.Clear();
        }

        private string FormatCandidateDescription(RuntimeUnitRecord record)
        {
            string catStr;
            switch (record.Category)
            {
                case UnitCategory.InfantrySquad: catStr = "步兵"; break;
                case UnitCategory.Tank: catStr = "战车"; break;
                case UnitCategory.ArmoredCar: catStr = "装甲车"; break;
                case UnitCategory.FieldArtillery: catStr = "火炮"; break;
                case UnitCategory.Aircraft: catStr = "战机"; break;
                default: catStr = "作战单位"; break;
            }

            if (record.Category == UnitCategory.InfantrySquad && _bridge.Database != null)
            {
                Nomonhan.Data.WeaponDefinition weapon;
                if (_bridge.Database.Weapons.TryGetValue(record.DefinitionId, out weapon))
                    catStr = weapon.Category == "AntiTank" ? "反坦克手" : weapon.Category == "Sniper" ? "狙击手" : weapon.FireRateRpm >= 200f ? "机枪手" : weapon.IsIndirectFire ? "掷弹手" : "步枪手";
            }
            return string.Format("[{0}] ID:{1} | 生命: {2:F0}/{3:F0} | 阵地坐标: ({4:F0}, {5:F0})",
                catStr, record.UnitId, record.Health, record.MaxHealth, record.Position.X, record.Position.Z);
        }
    }
}
