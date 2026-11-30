using System;
using UnityEngine;
using UnityEngine.UI;
using Nomonhan.Core;

namespace Nomonhan.UI
{
    /// <summary>
    /// Final battle outcome and statistical scoreboard screen.
    /// Displayed automatically upon battle conclusion (ticket depletion or timer expiration).
    /// Renders comprehensive BattleEndSummary with full casualty, armor, and sector capture metrics.
    /// </summary>
    public sealed class BattleEndScoreboardView : MonoBehaviour
    {
        private IBattleHudBridge _bridge;

        private Text _outcomeTitleText;
        private Text _outcomeSubText;
        private Text _reasonText;
        private Text _durationText;

        // Statistics comparison texts
        private Text _ijaTicketsStat;
        private Text _ussrTicketsStat;
        private Text _ijaSectorsStat;
        private Text _ussrSectorsStat;
        private Text _ijaInfantryStat;
        private Text _ussrInfantryStat;
        private Text _ijaVehiclesStat;
        private Text _ussrVehiclesStat;

        public static BattleEndScoreboardView Create(Transform parent, IBattleHudBridge bridge)
        {
            GameObject rootGo = new GameObject("BattleEndScoreboardView", typeof(RectTransform));
            rootGo.transform.SetParent(parent, false);

            RectTransform rootRt = rootGo.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            BattleEndScoreboardView view = rootGo.AddComponent<BattleEndScoreboardView>();
            view._bridge = bridge;
            view.BuildUi(rootRt);
            view.SetVisible(false);
            return view;
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }

        public void Refresh(HudPlayerTelemetry telemetry)
        {
            if (_bridge == null || _bridge.Director == null)
            {
                SetVisible(false);
                return;
            }

            bool isEnded = _bridge.Director.CurrentOutcome != BattleOutcome.Ongoing;
            if (gameObject.activeSelf != isEnded)
            {
                SetVisible(isEnded);
            }

            if (isEnded)
            {
                PopulateSummary(_bridge.Director.LastSummary, _bridge.Director.CurrentOutcome);
            }
        }

        private void BuildUi(RectTransform root)
        {
            // Dark atmospheric full-screen backdrop
            UiBuilder.CreatePanel(
                root,
                "Backdrop",
                new Color(0.06f, 0.07f, 0.08f, 0.95f),
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            // Center Scoreboard Card
            RectTransform card = UiBuilder.CreatePanel(
                root,
                "ScoreboardCard",
                UiBuilder.ColorPanelBg,
                new Vector2(0.18f, 0.08f),
                new Vector2(0.82f, 0.92f),
                Vector2.zero,
                Vector2.zero);

            // Gold accent top bar
            UiBuilder.CreatePanel(
                card,
                "TopBar",
                UiBuilder.ColorAccentGold,
                new Vector2(0f, 0.97f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            // Outcome Header
            _outcomeTitleText = UiBuilder.CreateText(
                card,
                "OutcomeTitle",
                "关东军胜利 / IJA VICTORY",
                32,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.82f),
                new Vector2(0.95f, 0.95f),
                Vector2.zero,
                Vector2.zero);

            _outcomeSubText = UiBuilder.CreateText(
                card,
                "OutcomeSub",
                "1939 诺门罕 / 哈拉哈河战事告一段落",
                16,
                UiBuilder.ColorTextMuted,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.76f),
                new Vector2(0.95f, 0.82f),
                Vector2.zero,
                Vector2.zero);

            _reasonText = UiBuilder.CreateText(
                card,
                "Reason",
                "结算原因: 苏联红军战备票数归零",
                15,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.69f),
                new Vector2(0.95f, 0.75f),
                Vector2.zero,
                Vector2.zero);

            _durationText = UiBuilder.CreateText(
                card,
                "Duration",
                "战斗用时: 12分45秒",
                14,
                UiBuilder.ColorTextMuted,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.63f),
                new Vector2(0.95f, 0.68f),
                Vector2.zero,
                Vector2.zero);

            // Statistics Grid Container
            RectTransform grid = UiBuilder.CreatePanel(
                card,
                "StatsGrid",
                new Color(0.10f, 0.11f, 0.13f, 0.90f),
                new Vector2(0.06f, 0.18f),
                new Vector2(0.94f, 0.60f),
                Vector2.zero,
                Vector2.zero);

            // Columns Header: [战事统计指标] | [关东军 第23师团] | [苏联工农红军 第1集团军群]
            UiBuilder.CreateText(grid, "ColHeader1", "战事战果指标", 16, UiBuilder.ColorAccentGold, TextAnchor.MiddleLeft, new Vector2(0.05f, 0.82f), new Vector2(0.40f, 0.95f), Vector2.zero, Vector2.zero);
            UiBuilder.CreateText(grid, "ColHeader2", "关东军 (IJA)", 16, UiBuilder.ColorIjaGold, TextAnchor.MiddleCenter, new Vector2(0.40f, 0.82f), new Vector2(0.68f, 0.95f), Vector2.zero, Vector2.zero);
            UiBuilder.CreateText(grid, "ColHeader3", "苏联红军 (USSR)", 16, UiBuilder.ColorUssrRed, TextAnchor.MiddleCenter, new Vector2(0.68f, 0.82f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero);

            // Row 1: 剩余战备票数
            BuildStatRow(grid, "RowTickets", "剩余战备票数 (Tickets)", 0.62f, out _ijaTicketsStat, out _ussrTicketsStat);
            // Row 2: 占领战略阵地数
            BuildStatRow(grid, "RowSectors", "控制据点数 (Sectors Held)", 0.44f, out _ijaSectorsStat, out _ussrSectorsStat);
            // Row 3: 步兵战损兵力
            BuildStatRow(grid, "RowInfantry", "步兵战损数 (Infantry Lost)", 0.26f, out _ijaInfantryStat, out _ussrInfantryStat);
            // Row 4: 装甲战车折损
            BuildStatRow(grid, "RowVehicles", "装甲战车折损 (Vehicles Lost)", 0.08f, out _ijaVehiclesStat, out _ussrVehiclesStat);

            // Restart Button
            UiBuilder.CreateButton(
                card,
                "RestartBtn",
                "重新开始战役 (RESTART BATTLE)",
                20,
                UiBuilder.ColorAccentGold,
                Color.black,
                new Vector2(0.25f, 0.04f),
                new Vector2(0.75f, 0.14f),
                Vector2.zero,
                Vector2.zero,
                OnRestartClicked);
        }

        private void BuildStatRow(
            Transform parent,
            string name,
            string metricName,
            float yNorm,
            out Text ijaText,
            out Text ussrText)
        {
            RectTransform row = UiBuilder.CreatePanel(
                parent,
                name,
                UiBuilder.ColorCardBg,
                new Vector2(0.03f, yNorm),
                new Vector2(0.97f, yNorm + 0.14f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateText(row, "Metric", metricName, 14, UiBuilder.ColorTextWhite, TextAnchor.MiddleLeft, new Vector2(0.04f, 0f), new Vector2(0.40f, 1f), Vector2.zero, Vector2.zero);
            ijaText = UiBuilder.CreateText(row, "Ija", "0", 16, UiBuilder.ColorIjaGold, TextAnchor.MiddleCenter, new Vector2(0.40f, 0f), new Vector2(0.68f, 1f), Vector2.zero, Vector2.zero);
            ussrText = UiBuilder.CreateText(row, "Ussr", "0", 16, UiBuilder.ColorUssrRed, TextAnchor.MiddleCenter, new Vector2(0.68f, 0f), new Vector2(0.95f, 1f), Vector2.zero, Vector2.zero);
        }

        private void PopulateSummary(BattleEndSummary summary, BattleOutcome outcome)
        {
            if (_outcomeTitleText != null)
            {
                switch (outcome)
                {
                    case BattleOutcome.IJAVictory:
                        _outcomeTitleText.text = "关东军胜利 / IJA VICTORY";
                        _outcomeTitleText.color = UiBuilder.ColorIjaGold;
                        break;
                    case BattleOutcome.USSRVictory:
                        _outcomeTitleText.text = "苏联工农红军胜利 / SOVIET VICTORY";
                        _outcomeTitleText.color = UiBuilder.ColorUssrRed;
                        break;
                    default:
                        _outcomeTitleText.text = "战局僵持平局 / STALEMATE";
                        _outcomeTitleText.color = UiBuilder.ColorNeutral;
                        break;
                }
            }

            if (summary == null)
            {
                return;
            }

            if (_reasonText != null)
            {
                _reasonText.text = "结算原因: " + (summary.Reason ?? string.Empty);
            }

            if (_durationText != null)
            {
                int min = Mathf.FloorToInt(summary.DurationSeconds / 60f);
                int sec = Mathf.FloorToInt(summary.DurationSeconds % 60f);
                _durationText.text = string.Format("战斗总历时: {0}分{1}秒", min, sec);
            }

            if (_ijaTicketsStat != null) _ijaTicketsStat.text = summary.IjaRemainingTickets.ToString();
            if (_ussrTicketsStat != null) _ussrTicketsStat.text = summary.UssrRemainingTickets.ToString();
            if (_ijaSectorsStat != null) _ijaSectorsStat.text = summary.IjaSectorsHeld.ToString();
            if (_ussrSectorsStat != null) _ussrSectorsStat.text = summary.UssrSectorsHeld.ToString();
            if (_ijaInfantryStat != null) _ijaInfantryStat.text = summary.IjaInfantryLost.ToString();
            if (_ussrInfantryStat != null) _ussrInfantryStat.text = summary.UssrInfantryLost.ToString();
            if (_ijaVehiclesStat != null) _ijaVehiclesStat.text = summary.IjaVehiclesLost.ToString();
            if (_ussrVehiclesStat != null) _ussrVehiclesStat.text = summary.UssrVehiclesLost.ToString();
        }

        private void OnRestartClicked()
        {
            if (_bridge != null)
            {
                _bridge.RequestRestartBattle();
            }
            SetVisible(false);
        }
    }
}
