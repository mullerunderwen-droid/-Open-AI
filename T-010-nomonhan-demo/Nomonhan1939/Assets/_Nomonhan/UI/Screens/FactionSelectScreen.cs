using System;
using UnityEngine;
using UnityEngine.UI;
using Nomonhan.Core;

namespace Nomonhan.UI
{
    /// <summary>
    /// Initial campaign briefing and historical faction selection screen.
    /// Provides authentic 1939 Khalkhin Gol context for IJA vs USSR forces.
    /// </summary>
    public sealed class FactionSelectScreen : MonoBehaviour
    {
        private IBattleHudBridge _bridge;
        private RawImage _ijaEmblemRaw;
        private RawImage _ussrEmblemRaw;
        private Image _steppeMapBtnBg;
        private Image _urbanMapBtnBg;

        public static FactionSelectScreen Create(Transform parent, IBattleHudBridge bridge)
        {
            GameObject rootGo = new GameObject("FactionSelectScreen", typeof(RectTransform));
            rootGo.transform.SetParent(parent, false);

            RectTransform rootRt = rootGo.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            FactionSelectScreen screen = rootGo.AddComponent<FactionSelectScreen>();
            screen._bridge = bridge;
            screen.BuildUi(rootRt);
            return screen;
        }

        public void SetEmblems(Texture2D ijaEmblem, Texture2D ussrEmblem)
        {
            if (_ijaEmblemRaw != null && ijaEmblem != null)
            {
                _ijaEmblemRaw.texture = ijaEmblem;
                _ijaEmblemRaw.color = Color.white;
            }

            if (_ussrEmblemRaw != null && ussrEmblem != null)
            {
                _ussrEmblemRaw.texture = ussrEmblem;
                _ussrEmblemRaw.color = Color.white;
            }
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }

        private void BuildUi(RectTransform root)
        {
            // Dark vignette full-screen background
            UiBuilder.CreatePanel(
                root,
                "Backdrop",
                new Color(0.05f, 0.06f, 0.08f, 0.95f),
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            // Top Header & Historical Campaign Briefing
            RectTransform headerPanel = UiBuilder.CreatePanel(
                root,
                "HeaderPanel",
                new Color(0.10f, 0.12f, 0.14f, 0.90f),
                new Vector2(0.10f, 0.72f),
                new Vector2(0.90f, 0.95f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateText(
                headerPanel,
                "TitleZh",
                "1939 诺门罕 / 哈拉哈河战役 — 阵营决断",
                32,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleCenter,
                new Vector2(0f, 0.60f),
                new Vector2(1f, 0.95f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateText(
                headerPanel,
                "TitleEn",
                "BATTLE OF KHALKHIN GOL 1939 — FACTION SELECTION",
                16,
                UiBuilder.ColorTextMuted,
                TextAnchor.MiddleCenter,
                new Vector2(0f, 0.40f),
                new Vector2(1f, 0.60f),
                Vector2.zero,
                Vector2.zero);

            string briefingText =
                "1939年5月至9月，日本帝国关东军与苏联红军及蒙古军在外蒙古边界哈拉哈河沿岸展开了激烈的大规模立体交锋。\n" +
                "这是二战爆发前规模空前的装甲装具与步炮空多兵种协同作战。请选择您指挥的阵营，投入这场决定远东战局的历史会战！";

            UiBuilder.CreateText(
                headerPanel,
                "Briefing",
                briefingText,
                15,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleCenter,
                new Vector2(0.04f, 0.05f),
                new Vector2(0.96f, 0.40f),
                Vector2.zero,
                Vector2.zero);

            // Map / Theater selector bar
            BuildMapSelectorBar(root);

            // Faction Choice Cards Container
            // Left Card: IJA (关东军第23师团 / 安冈支队)
            BuildIjaCard(root);

            // Right Card: USSR (苏联工农红军 第1集团军群)
            BuildUssrCard(root);
        }

        private void BuildMapSelectorBar(RectTransform root)
        {
            RectTransform bar = UiBuilder.CreatePanel(
                root,
                "MapSelectorBar",
                new Color(0.10f, 0.12f, 0.14f, 0.92f),
                new Vector2(0.18f, 0.675f),
                new Vector2(0.82f, 0.72f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateText(
                bar,
                "MapLbl",
                "选择战场：",
                14,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleLeft,
                new Vector2(0.02f, 0f),
                new Vector2(0.18f, 1f),
                Vector2.zero,
                Vector2.zero);

            Button steppeBtn = UiBuilder.CreateButton(
                bar,
                "BtnMapSteppe",
                "诺门坎草原 (Khalkhin Gol 1939)",
                14,
                new Color(0.22f, 0.42f, 0.25f, 1f),
                Color.white,
                new Vector2(0.19f, 0.10f),
                new Vector2(0.58f, 0.90f),
                Vector2.zero,
                Vector2.zero,
                () =>
                {
                    if (_bridge != null) _bridge.SelectedMapType = BattleMapType.KhalkhinGolSteppe;
                    RefreshMapButtons();
                });
            _steppeMapBtnBg = steppeBtn.GetComponent<Image>();

            Button urbanBtn = UiBuilder.CreateButton(
                bar,
                "BtnMapUrban",
                "海拉尔城市战 (Urban Combat · 新地图)",
                14,
                new Color(0.18f, 0.20f, 0.24f, 1f),
                Color.white,
                new Vector2(0.60f, 0.10f),
                new Vector2(0.98f, 0.90f),
                Vector2.zero,
                Vector2.zero,
                () =>
                {
                    if (_bridge != null) _bridge.SelectedMapType = BattleMapType.HailarUrban;
                    RefreshMapButtons();
                });
            _urbanMapBtnBg = urbanBtn.GetComponent<Image>();
            RefreshMapButtons();
        }

        private void RefreshMapButtons()
        {
            bool isUrban = _bridge != null && _bridge.SelectedMapType == BattleMapType.HailarUrban;
            if (_steppeMapBtnBg != null)
                _steppeMapBtnBg.color = !isUrban ? new Color(0.24f, 0.50f, 0.26f, 1f) : new Color(0.18f, 0.20f, 0.24f, 1f);
            if (_urbanMapBtnBg != null)
                _urbanMapBtnBg.color = isUrban ? new Color(0.24f, 0.50f, 0.26f, 1f) : new Color(0.18f, 0.20f, 0.24f, 1f);
        }

        private void BuildIjaCard(RectTransform root)
        {
            RectTransform card = UiBuilder.CreatePanel(
                root,
                "IjaCard",
                new Color(0.13f, 0.11f, 0.10f, 0.92f),
                new Vector2(0.12f, 0.08f),
                new Vector2(0.48f, 0.68f),
                Vector2.zero,
                Vector2.zero);

            // Gold accent border bar
            UiBuilder.CreatePanel(
                card,
                "TopBar",
                UiBuilder.ColorIjaGold,
                new Vector2(0f, 0.96f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            // Emblem placeholder / RawImage
            _ijaEmblemRaw = UiBuilder.CreateRawImage(
                card,
                "Emblem",
                null,
                new Vector2(0.35f, 0.74f),
                new Vector2(0.65f, 0.94f),
                Vector2.zero,
                Vector2.zero);
            _ijaEmblemRaw.color = new Color(1f, 1f, 1f, 0.15f);

            UiBuilder.CreateText(
                card,
                "FactionName",
                "大日本帝国陆军\n关东军第23师团 / 安冈支队",
                22,
                UiBuilder.ColorIjaGold,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.58f),
                new Vector2(0.95f, 0.74f),
                Vector2.zero,
                Vector2.zero);

            string ijaDetails =
                "【编成部队】\n" +
                "• 第23师团步兵联队 (小松原道太郎 中将)\n" +
                "• 战车第3/第4联队 (安冈正臣 中将)\n\n" +
                "【主力装备】\n" +
                "• 步兵武器：三八式步枪、十一年式轻机枪、八九式重掷弹筒\n" +
                "• 装甲战车：八九式中战车、九五式轻战车 Ha-Go、九七式 Chi-Ha\n" +
                "• 火炮空援：九四式37mm战防炮、九〇式75mm野炮、九七式战斗机 Ki-27\n\n" +
                "【战术特征】\n" +
                "高机动近身突击、精良掷弹筒曲射压制、轻步兵夜袭作战。";

            UiBuilder.CreateText(
                card,
                "Details",
                ijaDetails,
                14,
                UiBuilder.ColorTextWhite,
                TextAnchor.UpperLeft,
                new Vector2(0.08f, 0.18f),
                new Vector2(0.92f, 0.58f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateButton(
                card,
                "SelectIjaButton",
                "选择关东军出击 (DEPLOY IJA)",
                18,
                UiBuilder.ColorIjaGold,
                Color.black,
                new Vector2(0.15f, 0.04f),
                new Vector2(0.85f, 0.14f),
                Vector2.zero,
                Vector2.zero,
                () => OnFactionSelected(FactionId.IJA));
        }

        private void BuildUssrCard(RectTransform root)
        {
            RectTransform card = UiBuilder.CreatePanel(
                root,
                "UssrCard",
                new Color(0.11f, 0.11f, 0.14f, 0.92f),
                new Vector2(0.52f, 0.08f),
                new Vector2(0.88f, 0.68f),
                Vector2.zero,
                Vector2.zero);

            // Red accent border bar
            UiBuilder.CreatePanel(
                card,
                "TopBar",
                UiBuilder.ColorUssrRed,
                new Vector2(0f, 0.96f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            // Emblem placeholder / RawImage
            _ussrEmblemRaw = UiBuilder.CreateRawImage(
                card,
                "Emblem",
                null,
                new Vector2(0.35f, 0.74f),
                new Vector2(0.65f, 0.94f),
                Vector2.zero,
                Vector2.zero);
            _ussrEmblemRaw.color = new Color(1f, 1f, 1f, 0.15f);

            UiBuilder.CreateText(
                card,
                "FactionName",
                "苏联工农红军\n第1集团军群",
                22,
                UiBuilder.ColorUssrRed,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.58f),
                new Vector2(0.95f, 0.74f),
                Vector2.zero,
                Vector2.zero);

            string ussrDetails =
                "【编成部队】\n" +
                "• 第57特别军 / 第1集团军群 (朱可夫 军级指挥员)\n" +
                "• 第11装甲旅、第36摩托化步枪师、第24摩托化骑兵团\n\n" +
                "【主力装备】\n" +
                "• 步兵武器：莫辛-纳甘 M1891/30、DP-27 轻机枪、马克沁重机枪\n" +
                "• 装甲战车：BT-7 快速战车、T-26 双炮塔/45mm坦克、BA-10 装甲车\n" +
                "• 火炮空援：M1937 45mm反坦克炮、M1936 76mm加农炮、伊-16战斗机\n\n" +
                "【战术特征】\n" +
                "强大的装甲集群正面突击、大口径速射反坦克炮与雄厚炮兵火力。";

            UiBuilder.CreateText(
                card,
                "Details",
                ussrDetails,
                14,
                UiBuilder.ColorTextWhite,
                TextAnchor.UpperLeft,
                new Vector2(0.08f, 0.18f),
                new Vector2(0.92f, 0.58f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateButton(
                card,
                "SelectUssrButton",
                "选择苏联红军出击 (DEPLOY USSR)",
                18,
                UiBuilder.ColorUssrRed,
                Color.white,
                new Vector2(0.15f, 0.04f),
                new Vector2(0.85f, 0.14f),
                Vector2.zero,
                Vector2.zero,
                () => OnFactionSelected(FactionId.USSR));
        }

        private void OnFactionSelected(FactionId faction)
        {
            if (_bridge != null)
            {
                _bridge.SelectFactionAndStart(faction);
            }
            SetVisible(false);
        }
    }
}
