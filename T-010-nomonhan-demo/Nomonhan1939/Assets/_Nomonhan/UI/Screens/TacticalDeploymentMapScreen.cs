using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Nomonhan.Core;
using Nomonhan.Data;

namespace Nomonhan.UI
{
    /// <summary>
    /// Tactical Deployment & Strategic Minimap Screen.
    /// Toggleable via 'M' hotkey. Projects 1200m x 1200m Khalkhin Gol world coordinates into tactical UI,
    /// displays live sector capture progression, friendly unit positions with 0-ticket click takeover,
    /// and dynamic loadout deployment across all 5 combat categories.
    /// </summary>
    public sealed class TacticalDeploymentMapScreen : MonoBehaviour
    {
        private const float WorldMapSizeMeters = 1200f;

        private IBattleHudBridge _bridge;
        private RawImage _mapRawImage;
        private RectTransform _mapRect;
        private RectTransform _advanceLine;
        private RectTransform _landmarksContainer;
        private BattleMapType _landmarksBuiltForMap = (BattleMapType)(-1);
        private Text _mapObjectiveText;
        private RectTransform _markerContainer;
        private readonly Dictionary<string, Image> _sectorMarkerImages = new Dictionary<string, Image>(StringComparer.Ordinal);
        private readonly Dictionary<int, RectTransform> _unitMarkerRects = new Dictionary<int, RectTransform>();
        private readonly Dictionary<int, Image> _unitMarkerImages = new Dictionary<int, Image>();
        private readonly List<int> _staleMarkerIds = new List<int>(32);

        private const string HomeBaseSectorId = "sector_home_base";
        private string _selectedSectorId = HomeBaseSectorId;
        private UnitCategory _selectedCategory = UnitCategory.InfantrySquad;
        private string _selectedDefinitionId = string.Empty;

        private Text _statusText;
        private Text _ticketInfoText;
        private Text _selectedSectorText;
        private Text _selectedLoadoutText;
        private RectTransform _loadoutCardsContainer;
        private readonly List<GameObject> _loadoutCardGos = new List<GameObject>();

        // Sector HUD indicators
        private Text _fordLabelText;
        private Text _fordSectorText;
        private Image _fordFillImage;
        private Text _bainLabelText;
        private Text _bainSectorText;
        private Image _bainFillImage;
        private Text _dunesLabelText;
        private Text _dunesSectorText;
        private Image _dunesFillImage;

        public bool IsVisible
        {
            get { return gameObject.activeSelf; }
        }

        public static TacticalDeploymentMapScreen Create(Transform parent, IBattleHudBridge bridge)
        {
            GameObject rootGo = new GameObject("TacticalDeploymentMapScreen", typeof(RectTransform));
            rootGo.transform.SetParent(parent, false);

            RectTransform rootRt = rootGo.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            TacticalDeploymentMapScreen screen = rootGo.AddComponent<TacticalDeploymentMapScreen>();
            screen._bridge = bridge;
            screen.BuildUi(rootRt);
            screen.SetVisible(false);
            return screen;
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
            if (visible)
            {
                RebuildLoadoutCards();
                RefreshMapMarkers();
            }
        }

        public void SetMapTexture(Texture2D mapTex)
        {
            if (_mapRawImage != null && mapTex != null)
            {
                _mapRawImage.texture = mapTex;
                _mapRawImage.color = Color.white;
            }
        }

        public void Refresh(HudPlayerTelemetry telemetry)
        {
            if (!IsVisible || _bridge == null)
            {
                return;
            }

            // Update ticket readouts
            if (_bridge.Director != null && _ticketInfoText != null)
            {
                _ticketInfoText.text = string.Format(
                    "关东军战备票数: {0}   |   苏联红军战备票数: {1}   |   剩余时间: {2:00}:{3:00}",
                    _bridge.Director.IjaTickets,
                    _bridge.Director.UssrTickets,
                    Mathf.FloorToInt(_bridge.Director.RemainingTimeSeconds / 60f),
                    Mathf.FloorToInt(_bridge.Director.RemainingTimeSeconds % 60f));
            }

            // Update sector bars
            UpdateSectorIndicators();

            // Refresh friendly map dots
            RefreshMapMarkers();
        }

        private void BuildUi(RectTransform root)
        {
            // Dimmed semi-transparent backdrop
            UiBuilder.CreatePanel(
                root,
                "Backdrop",
                new Color(0.06f, 0.07f, 0.08f, 0.88f),
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);

            // Top Header Bar
            RectTransform header = UiBuilder.CreatePanel(
                root,
                "TopHeader",
                UiBuilder.ColorPanelBg,
                new Vector2(0.02f, 0.92f),
                new Vector2(0.98f, 0.99f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateText(
                header,
                "Title",
                "1939 诺门罕战区 — 战术指挥与战备部署地图 (TACTICAL DEPLOYMENT MAP) [M键收起]",
                20,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleLeft,
                new Vector2(0.02f, 0f),
                new Vector2(0.60f, 1f),
                Vector2.zero,
                Vector2.zero);

            _ticketInfoText = UiBuilder.CreateText(
                header,
                "TicketInfo",
                "关东军战备票数: 1000   |   苏联红军战备票数: 1000   |   剩余时间: 15:00",
                16,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleRight,
                new Vector2(0.40f, 0f),
                new Vector2(0.95f, 1f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateButton(
                header,
                "CloseBtn",
                "✕",
                16,
                UiBuilder.ColorCardBg,
                Color.white,
                new Vector2(0.96f, 0.15f),
                new Vector2(0.99f, 0.85f),
                Vector2.zero,
                Vector2.zero,
                () => SetVisible(false));

            // Left Section: 1200m x 1200m Map Frame (Aspect ratio square-ish)
            BuildMapViewport(root);

            // Right Section: Sector Selector, Unit Category Filters, Loadout Cards, Deploy Button
            BuildRightDeploymentPanel(root);
        }

        private void BuildMapViewport(RectTransform root)
        {
            RectTransform mapContainer = UiBuilder.CreatePanel(
                root,
                "MapContainer",
                new Color(0.10f, 0.12f, 0.13f, 0.95f),
                new Vector2(0.02f, 0.03f),
                new Vector2(0.56f, 0.90f),
                Vector2.zero,
                Vector2.zero);

            // Inner Map Projection Rect (1:1 square) using a single RawImage Graphic
            _mapRawImage = UiBuilder.CreateRawImage(
                mapContainer,
                "MapFrame",
                null,
                new Vector2(0.03f, 0.08f),
                new Vector2(0.97f, 0.97f),
                Vector2.zero,
                Vector2.zero);
            _mapRect = _mapRawImage.rectTransform;
            _mapRawImage.color = new Color(0.35f, 0.38f, 0.32f, 1f); // Muted topographical khaki/green

            _advanceLine = UiBuilder.CreatePanel(_mapRect, "AdvanceDirection", new Color(1f, 0.78f, 0.15f, 0.85f), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            _advanceLine.GetComponent<Image>().raycastTarget = false;
            _advanceLine.pivot = new Vector2(0f, 0.5f);
            GameObject lmRoot = new GameObject("MapLandmarksContainer", typeof(RectTransform));
            lmRoot.transform.SetParent(_mapRect, false);
            _landmarksContainer = lmRoot.GetComponent<RectTransform>();
            _landmarksContainer.anchorMin = Vector2.zero;
            _landmarksContainer.anchorMax = Vector2.one;
            _landmarksContainer.offsetMin = Vector2.zero;
            _landmarksContainer.offsetMax = Vector2.zero;
            RefreshMapLandmarksForMap(BattleMapType.KhalkhinGolSteppe);
            _mapObjectiveText = UiBuilder.CreateText(mapContainer, "MapObjective", "", 16, Color.white, TextAnchor.UpperLeft,
                new Vector2(0.05f, 0.80f), new Vector2(0.95f, 0.97f), Vector2.zero, Vector2.zero);
            _mapObjectiveText.raycastTarget = false;
            Outline outline = _mapObjectiveText.gameObject.AddComponent<Outline>(); outline.effectColor = Color.black;
            // Map grid overlay lines or markers container
            GameObject markerRoot = new GameObject("MarkerContainer", typeof(RectTransform));
            markerRoot.transform.SetParent(_mapRect, false);
            _markerContainer = markerRoot.GetComponent<RectTransform>();
            _markerContainer.anchorMin = Vector2.zero;
            _markerContainer.anchorMax = Vector2.one;
            _markerContainer.offsetMin = Vector2.zero;
            _markerContainer.offsetMax = Vector2.zero;

            // Map Footer Legend
            RectTransform legend = UiBuilder.CreatePanel(
                mapContainer,
                "Legend",
                new Color(0.08f, 0.09f, 0.10f, 0.9f),
                new Vector2(0.03f, 0.01f),
                new Vector2(0.97f, 0.07f),
                Vector2.zero,
                Vector2.zero);

            string legendStr = "■ 金框: 当前单位  ● 绿: 同班组  ● 青: 友军  — 棕线: 可通行道路  — 黄线: 方向参考(非安全直行)  [1200m×1200m]";
            UiBuilder.CreateText(
                legend,
                "LegendText",
                legendStr,
                13,
                UiBuilder.ColorTextMuted,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);
        }

        private void BuildRightDeploymentPanel(RectTransform root)
        {
            RectTransform rightPanel = UiBuilder.CreatePanel(
                root,
                "RightPanel",
                UiBuilder.ColorPanelBg,
                new Vector2(0.58f, 0.03f),
                new Vector2(0.98f, 0.90f),
                Vector2.zero,
                Vector2.zero);

            // Sub-header: 3 Sector Live Status & Spawn Picker
            RectTransform sectorPanel = UiBuilder.CreatePanel(
                rightPanel,
                "SectorSection",
                UiBuilder.ColorCardBg,
                new Vector2(0.02f, 0.76f),
                new Vector2(0.98f, 0.98f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateText(
                sectorPanel,
                "SecLabel",
                "【前线战略据点控制与部署区域选择】",
                16,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleLeft,
                new Vector2(0.03f, 0.78f),
                new Vector2(0.97f, 0.98f),
                Vector2.zero,
                Vector2.zero);

            // 4 Spawn Point Buttons: Initial Home Base + 3 Flag Sectors
            BuildHomeBaseButton(sectorPanel, new Vector2(0.01f, 0.08f), new Vector2(0.24f, 0.74f));

            BuildSectorButton(
                sectorPanel,
                "FordBtn",
                0,
                "哈拉哈河渡口 (Ford)",
                BattleDirector.SectorKhalkhinFordId,
                new Vector2(0.26f, 0.08f),
                new Vector2(0.49f, 0.74f),
                out _fordLabelText,
                out _fordSectorText,
                out _fordFillImage);

            BuildSectorButton(
                sectorPanel,
                "BainBtn",
                1,
                "巴音察冈山高地 (Bain Tsagan)",
                BattleDirector.SectorBainTsaganId,
                new Vector2(0.51f, 0.08f),
                new Vector2(0.74f, 0.74f),
                out _bainLabelText,
                out _bainSectorText,
                out _bainFillImage);

            BuildSectorButton(
                sectorPanel,
                "DunesBtn",
                2,
                "诺门罕沙丘阵地 (Dunes)",
                BattleDirector.SectorNomonhanDunesId,
                new Vector2(0.76f, 0.08f),
                new Vector2(0.99f, 0.74f),
                out _dunesLabelText,
                out _dunesSectorText,
                out _dunesFillImage);

            // Category Tabs Row: InfantrySquad, Tank, ArmoredCar, FieldArtillery, Aircraft
            RectTransform catRow = UiBuilder.CreatePanel(
                rightPanel,
                "CategoryTabs",
                UiBuilder.ColorCardBg,
                new Vector2(0.02f, 0.69f),
                new Vector2(0.98f, 0.75f),
                Vector2.zero,
                Vector2.zero);

            BuildCategoryTab(catRow, "TabInf", "步兵班组", UnitCategory.InfantrySquad, new Vector2(0f, 0f), new Vector2(0.20f, 1f));
            BuildCategoryTab(catRow, "TabTank", "主力战车", UnitCategory.Tank, new Vector2(0.20f, 0f), new Vector2(0.40f, 1f));
            BuildCategoryTab(catRow, "TabAc", "轻装侦察", UnitCategory.ArmoredCar, new Vector2(0.40f, 0f), new Vector2(0.60f, 1f));
            BuildCategoryTab(catRow, "TabArt", "野战火炮", UnitCategory.FieldArtillery, new Vector2(0.60f, 0f), new Vector2(0.80f, 1f));
            BuildCategoryTab(catRow, "TabAir", "航空战机", UnitCategory.Aircraft, new Vector2(0.80f, 0f), new Vector2(1f, 1f));

            // Scrollable / Dynamic Loadout Cards Container
            _loadoutCardsContainer = UiBuilder.CreatePanel(
                rightPanel,
                "LoadoutCards",
                new Color(0.10f, 0.11f, 0.13f, 0.85f),
                new Vector2(0.02f, 0.20f),
                new Vector2(0.98f, 0.68f),
                Vector2.zero,
                Vector2.zero);

            // Deploy Action & Summary Bar
            RectTransform actionPanel = UiBuilder.CreatePanel(
                rightPanel,
                "ActionPanel",
                UiBuilder.ColorCardBg,
                new Vector2(0.02f, 0.02f),
                new Vector2(0.98f, 0.18f),
                Vector2.zero,
                Vector2.zero);

            _selectedSectorText = UiBuilder.CreateText(
                actionPanel,
                "SectorInfo",
                "选定部署区域: 巴音察冈山高地",
                15,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.55f),
                new Vector2(0.55f, 0.95f),
                Vector2.zero,
                Vector2.zero);

            _selectedLoadoutText = UiBuilder.CreateText(
                actionPanel,
                "LoadoutInfo",
                "选定编组: 请选择作战装备",
                15,
                UiBuilder.ColorAccentGold,
                TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0.10f),
                new Vector2(0.55f, 0.50f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateButton(
                actionPanel,
                "ResumeFrontlineBtn",
                "直接操控当前单位 (0票)",
                15,
                UiBuilder.ColorCardHover,
                UiBuilder.ColorAccentGold,
                new Vector2(0.54f, 0.16f),
                new Vector2(0.75f, 0.84f),
                Vector2.zero,
                Vector2.zero,
                () => SetVisible(false));

            UiBuilder.CreateButton(
                actionPanel,
                "DeployBtn",
                "增援部署出击",
                18,
                UiBuilder.ColorHealthGreen,
                Color.black,
                new Vector2(0.77f, 0.16f),
                new Vector2(0.98f, 0.84f),
                Vector2.zero,
                Vector2.zero,
                OnDeployClicked);

            _statusText = UiBuilder.CreateText(
                actionPanel,
                "Status",
                string.Empty,
                14,
                UiBuilder.ColorWarningOrange,
                TextAnchor.MiddleCenter,
                new Vector2(0.04f, -0.25f),
                new Vector2(0.96f, 0.05f),
                Vector2.zero,
                Vector2.zero);
        }

        private void BuildHomeBaseButton(Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            RectTransform panel = UiBuilder.CreatePanel(parent, "HomeBaseBtn", new Color(0.16f, 0.28f, 0.18f, 0.95f), anchorMin, anchorMax, Vector2.zero, Vector2.zero);
            Button btn = panel.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                _selectedSectorId = HomeBaseSectorId;
                if (_selectedSectorText != null)
                {
                    _selectedSectorText.text = "选定部署点: 【初始大本营】 (安全集结区)";
                }
                if (_statusText != null) _statusText.text = string.Empty;
            });

            UiBuilder.CreateText(panel, "Label", "初始大本营", 13, UiBuilder.ColorAccentGold, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.48f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero);
            UiBuilder.CreateText(panel, "Sub", "始终可部署", 11, UiBuilder.ColorHealthGreen, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.10f), new Vector2(0.95f, 0.48f), Vector2.zero, Vector2.zero);
        }

        private void BuildSectorButton(
            Transform parent,
            string name,
            int sectorIndex,
            string label,
            string fallbackSectorId,
            Vector2 anchorMin,
            Vector2 anchorMax,
            out Text labelText,
            out Text statusText,
            out Image fillImage)
        {
            RectTransform panel = UiBuilder.CreatePanel(parent, name, UiBuilder.ColorCardBg, anchorMin, anchorMax, Vector2.zero, Vector2.zero);

            Button btn = panel.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                string resolvedId = fallbackSectorId;
                string resolvedLabel = label;
                bool isCapturedByMe = false;
                if (_bridge != null && _bridge.Director != null && sectorIndex < _bridge.Director.Sectors.Count)
                {
                    CaptureSectorState s = _bridge.Director.Sectors[sectorIndex];
                    resolvedId = s.SectorId;
                    resolvedLabel = s.DisplayName;
                    isCapturedByMe = s.Owner == _bridge.SelectedFaction;
                }

                if (_selectedCategory == UnitCategory.InfantrySquad && !isCapturedByMe)
                {
                    if (_statusText != null)
                    {
                        _statusText.text = "该旗帜尚未占领！步兵只能选择【初始大本营】或【已占领旗帜】部署";
                    }
                    _selectedSectorId = HomeBaseSectorId;
                    if (_selectedSectorText != null)
                    {
                        _selectedSectorText.text = "选定部署点: 【初始大本营】 (该旗帜尚未占领)";
                    }
                    return;
                }

                _selectedSectorId = resolvedId;
                if (_statusText != null) _statusText.text = string.Empty;
                if (_selectedSectorText != null)
                {
                    _selectedSectorText.text = isCapturedByMe
                        ? "选定部署点: 【已占领旗帜】" + resolvedLabel
                        : "选定部署区域: " + resolvedLabel;
                }
            });

            labelText = UiBuilder.CreateText(
                panel,
                "Label",
                label,
                13,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.50f),
                new Vector2(0.95f, 0.95f),
                Vector2.zero,
                Vector2.zero);

            statusText = UiBuilder.CreateText(
                panel,
                "Status",
                "中立",
                12,
                UiBuilder.ColorNeutral,
                TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.22f),
                new Vector2(0.95f, 0.50f),
                Vector2.zero,
                Vector2.zero);

            UiBuilder.CreateProgressBar(
                panel,
                "Bar",
                new Color(0.2f, 0.2f, 0.2f, 1f),
                UiBuilder.ColorNeutral,
                new Vector2(0.10f, 0.08f),
                new Vector2(0.90f, 0.20f),
                Vector2.zero,
                Vector2.zero,
                out fillImage);
        }

        private void BuildCategoryTab(
            Transform parent,
            string name,
            string label,
            UnitCategory category,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            UiBuilder.CreateButton(
                parent,
                name,
                label,
                14,
                UiBuilder.ColorCardBg,
                UiBuilder.ColorTextWhite,
                anchorMin,
                anchorMax,
                Vector2.zero,
                Vector2.zero,
                () =>
                {
                    _selectedCategory = category;
                    RebuildLoadoutCards();
                });
        }

        private void RebuildLoadoutCards()
        {
            if (_loadoutCardsContainer == null || _bridge == null || _bridge.Database == null)
            {
                return;
            }

            // Clear previous cards
            for (int i = 0; i < _loadoutCardGos.Count; i++)
            {
                if (_loadoutCardGos[i] != null)
                {
                    Destroy(_loadoutCardGos[i]);
                }
            }
            _loadoutCardGos.Clear();

            FactionId faction = _bridge.SelectedFaction;
            string factionStr = faction == FactionId.IJA ? "IJA" : "USSR";

            var items = new List<Tuple<string, string, int, string>>(); // Id, Name, TicketCost, ArmamentSummary

            switch (_selectedCategory)
            {
                case UnitCategory.InfantrySquad:
                    foreach (var kv in _bridge.Database.Squads)
                    {
                        if (string.Equals(kv.Value.Faction, factionStr, StringComparison.OrdinalIgnoreCase))
                        {
                            string arms = string.Join(", ", kv.Value.WeaponIds);
                            items.Add(new Tuple<string, string, int, string>(
                                kv.Value.Id,
                                kv.Value.Name,
                                kv.Value.TicketCost > 0 ? kv.Value.TicketCost : 15,
                                string.Format("班组规模: {0}人 | 配备: {1}", kv.Value.SquadSize, arms)));
                        }
                    }
                    break;

                case UnitCategory.Tank:
                case UnitCategory.ArmoredCar:
                    foreach (var kv in _bridge.Database.Vehicles)
                    {
                        if (string.Equals(kv.Value.Faction, factionStr, StringComparison.OrdinalIgnoreCase))
                        {
                            bool isTank = string.Equals(kv.Value.VehicleType, "Tank", StringComparison.OrdinalIgnoreCase);
                            if ((_selectedCategory == UnitCategory.Tank && isTank) ||
                                (_selectedCategory == UnitCategory.ArmoredCar && !isTank && !kv.Value.Id.Contains("truck")))
                            {
                                string shells = string.Join("/", kv.Value.MainShellIds);
                                string summary = string.Format("装甲: 前{0}mm 侧{1}mm | 主炮: {2} | 航速: {3}km/h",
                                    kv.Value.ArmorFrontMm, kv.Value.ArmorSideMm, shells, kv.Value.TopSpeedKmh);
                                items.Add(new Tuple<string, string, int, string>(
                                    kv.Value.Id,
                                    kv.Value.Name,
                                    kv.Value.TicketCost > 0 ? kv.Value.TicketCost : (_selectedCategory == UnitCategory.Tank ? 50 : 30),
                                    summary));
                            }
                        }
                    }
                    // Historical IJA recon detachment fallback: Type 95 Ha-Go light tank served in Kwantung Army recon regiments
                    if (items.Count == 0 && _selectedCategory == UnitCategory.ArmoredCar && faction == FactionId.IJA)
                    {
                        VehicleDefinition hago;
                        if (_bridge.Database.Vehicles.TryGetValue("ija_type95_hago", out hago))
                        {
                            string shells = string.Join("/", hago.MainShellIds);
                            string summary = string.Format("搜索联队轻装甲侦察编制 | 装甲: 前{0}mm | 主炮: {1} | 航速: {2}km/h",
                                hago.ArmorFrontMm, shells, hago.TopSpeedKmh);
                            items.Add(new Tuple<string, string, int, string>(
                                hago.Id,
                                hago.Name + " (搜索联队侦察车)",
                                hago.TicketCost > 0 ? hago.TicketCost : 35,
                                summary));
                        }
                    }
                    break;

                case UnitCategory.FieldArtillery:
                    foreach (var kv in _bridge.Database.Artillery)
                    {
                        if (string.Equals(kv.Value.Faction, factionStr, StringComparison.OrdinalIgnoreCase))
                        {
                            string shells = string.Join("/", kv.Value.CompatibleShellIds);
                            string fireModes = (kv.Value.SupportsDirectFire ? "直瞄" : "") + (kv.Value.SupportsIndirectFire ? "/间瞄曲射" : "");
                            string summary = string.Format("口径: {0}mm | 弹药: {1} | 射击模式: {2}",
                                kv.Value.CaliberMm, shells, fireModes);
                            items.Add(new Tuple<string, string, int, string>(
                                kv.Value.Id,
                                kv.Value.Name,
                                kv.Value.TicketCost > 0 ? kv.Value.TicketCost : 25,
                                summary));
                        }
                    }
                    break;

                case UnitCategory.Aircraft:
                    foreach (var kv in _bridge.Database.Aircraft)
                    {
                        if (string.Equals(kv.Value.Faction, factionStr, StringComparison.OrdinalIgnoreCase))
                        {
                            string summary = string.Format("机炮: {0}×{1}mm | 航空炸弹: {2}枚 ({3}) | 极速: {4}km/h",
                                kv.Value.GunCount, kv.Value.GunCaliberMm, kv.Value.BombCount, kv.Value.BombShellId, kv.Value.MaxSpeedKmh);
                            items.Add(new Tuple<string, string, int, string>(
                                kv.Value.Id,
                                kv.Value.Name,
                                kv.Value.TicketCost > 0 ? kv.Value.TicketCost : 50,
                                summary));
                        }
                    }
                    break;
            }

            if (items.Count == 0)
            {
                // Fallback card
                items.Add(new Tuple<string, string, int, string>("default", "历史作战编成", 3, "标准野战编制"));
            }

            // Auto-select first if none selected
            if (string.IsNullOrEmpty(_selectedDefinitionId) || !items.Exists(it => it.Item1 == _selectedDefinitionId))
            {
                _selectedDefinitionId = items[0].Item1;
                if (_selectedLoadoutText != null)
                {
                    _selectedLoadoutText.text = string.Format("选定编组: {0} (消耗 {1} 票数)", items[0].Item2, items[0].Item3);
                }
            }

            float cardHeight = 72f;
            float spacing = 8f;

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                float topOffset = i * (cardHeight + spacing) + 8f;

                RectTransform card = UiBuilder.CreatePanel(
                    _loadoutCardsContainer,
                    "Card_" + item.Item1,
                    string.Equals(_selectedDefinitionId, item.Item1, StringComparison.Ordinal)
                        ? UiBuilder.ColorCardHover
                        : UiBuilder.ColorCardBg,
                    new Vector2(0.02f, 1f),
                    new Vector2(0.98f, 1f),
                    new Vector2(0f, -topOffset - cardHeight),
                    new Vector2(0f, -topOffset));

                Button btn = card.gameObject.AddComponent<Button>();
                string defId = item.Item1;
                string defName = item.Item2;
                int cost = item.Item3;
                btn.onClick.AddListener(() =>
                {
                    _selectedDefinitionId = defId;
                    if (_selectedLoadoutText != null)
                    {
                        _selectedLoadoutText.text = string.Format("选定编组: {0} (消耗 {1} 票数)", defName, cost);
                    }
                    RebuildLoadoutCards();
                });

                UiBuilder.CreateText(
                    card,
                    "Title",
                    item.Item2,
                    16,
                    UiBuilder.ColorAccentGold,
                    TextAnchor.MiddleLeft,
                    new Vector2(0.03f, 0.50f),
                    new Vector2(0.70f, 0.95f),
                    Vector2.zero,
                    Vector2.zero);

                UiBuilder.CreateText(
                    card,
                    "Cost",
                    string.Format("消耗 {0} 票数", item.Item3),
                    14,
                    UiBuilder.ColorWarningOrange,
                    TextAnchor.MiddleRight,
                    new Vector2(0.70f, 0.50f),
                    new Vector2(0.96f, 0.95f),
                    Vector2.zero,
                    Vector2.zero);

                UiBuilder.CreateText(
                    card,
                    "Summary",
                    item.Item4,
                    13,
                    UiBuilder.ColorTextMuted,
                    TextAnchor.MiddleLeft,
                    new Vector2(0.03f, 0.05f),
                    new Vector2(0.96f, 0.50f),
                    Vector2.zero,
                    Vector2.zero);

                _loadoutCardGos.Add(card.gameObject);
            }
        }

        private void OnDeployClicked()
        {
            if (_bridge == null)
            {
                return;
            }

            bool success = _bridge.RequestDeployUnit(_selectedCategory, _selectedDefinitionId, _selectedSectorId);
            if (success)
            {
                if (_statusText != null)
                {
                    _statusText.color = UiBuilder.ColorHealthGreen;
                    _statusText.text = "部署指令下达成功！正在投入前线战场...";
                }
                SetVisible(false);
            }
            else
            {
                if (_statusText != null)
                {
                    _statusText.color = UiBuilder.ColorDamageRed;
                    _statusText.text = "部署失败：阵营剩余战备票数不足，请直接点击左侧地图绿点/青点 0 票接管前线友军！";
                }
            }
        }

        private void UpdateSectorIndicators()
        {
            if (_bridge == null || _bridge.Director == null)
            {
                return;
            }

            var sectors = _bridge.Director.Sectors;
            if (sectors.Count >= 3)
            {
                if (_fordLabelText != null) _fordLabelText.text = sectors[0].DisplayName;
                if (_bainLabelText != null) _bainLabelText.text = sectors[1].DisplayName;
                if (_dunesLabelText != null) _dunesLabelText.text = sectors[2].DisplayName;
                UpdateSingleSector(sectors[0].SectorId, _fordSectorText, _fordFillImage);
                UpdateSingleSector(sectors[1].SectorId, _bainSectorText, _bainFillImage);
                UpdateSingleSector(sectors[2].SectorId, _dunesSectorText, _dunesFillImage);
                if (_selectedSectorId != HomeBaseSectorId && _bridge.Director.GetSector(_selectedSectorId) == null)
                {
                    _selectedSectorId = HomeBaseSectorId;
                }
            }
            else
            {
                UpdateSingleSector(BattleDirector.SectorKhalkhinFordId, _fordSectorText, _fordFillImage);
                UpdateSingleSector(BattleDirector.SectorBainTsaganId, _bainSectorText, _bainFillImage);
                UpdateSingleSector(BattleDirector.SectorNomonhanDunesId, _dunesSectorText, _dunesFillImage);
            }
        }

        private void UpdateSingleSector(string sectorId, Text text, Image bar)
        {
            if (text == null || bar == null)
            {
                return;
            }

            CaptureSectorState sec = _bridge.Director.GetSector(sectorId);
            if (sec == null)
            {
                return;
            }

            string ownerStr;
            Color ownerCol;

            if (sec.Owner == FactionId.IJA)
            {
                ownerStr = "关东军控制";
                ownerCol = UiBuilder.ColorIjaGold;
            }
            else if (sec.Owner == FactionId.USSR)
            {
                ownerStr = "红军控制";
                ownerCol = UiBuilder.ColorUssrRed;
            }
            else
            {
                ownerStr = "交战中立";
                ownerCol = UiBuilder.ColorNeutral;
            }

            text.text = string.Format("{0} ({1:P0})", ownerStr, Mathf.Abs(sec.ControlValue));
            text.color = ownerCol;
            bar.color = ownerCol;
            bar.fillAmount = Mathf.Clamp01(Mathf.Abs(sec.ControlValue));
        }

        private void RefreshMapMarkers()
        {
            if (_markerContainer == null || _bridge == null)
            {
                return;
            }

            // Update sector markers in-place (zero Destroy per frame!)
            if (_bridge.Director != null)
            {
                foreach (var sec in _bridge.Director.Sectors)
                {
                    UpsertSectorMapMarker(sec);
                }
            }

            // Update friendly unit Button dots & spotted red enemy markers in-place!
            List<HudMapMarker> markers = _bridge.GetFriendlyMapMarkers();
            List<HudMapMarker> enemies = _bridge.GetEnemySpottedMapMarkers();
            if (_advanceLine != null && _bridge.Director != null)
            {
                CaptureSectorState selected = _bridge.Director.GetSector(_selectedSectorId);
                bool hasPlayer = false;
                if (selected != null && markers != null) foreach (var marker in markers) if (marker.IsPlayer)
                {
                    hasPlayer = true;
                    Vector2 start = new Vector2(marker.WorldPos.X / WorldMapSizeMeters, marker.WorldPos.Z / WorldMapSizeMeters);
                    Vector2 delta = new Vector2((selected.Center.X / WorldMapSizeMeters - start.x) * _mapRect.rect.width,
                        (selected.Center.Z / WorldMapSizeMeters - start.y) * _mapRect.rect.height);
                    _advanceLine.anchorMin = start; _advanceLine.anchorMax = start;
                    _advanceLine.anchoredPosition = Vector2.zero;
                    _advanceLine.sizeDelta = new Vector2(delta.magnitude, 4f);
                    _advanceLine.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                    float dx = selected.Center.X - marker.WorldPos.X, dz = selected.Center.Z - marker.WorldPos.Z;
                    string stagePrefix = _bridge.Director.IsProgressiveMode
                        ? string.Format("{0} ({1})\n", _bridge.Director.ActiveStageTitle, _bridge.Director.ActiveStageCondition)
                        : string.Empty;
                    _mapObjectiveText.text = string.Format(
                        "北 N ↑   {0}选定据点：{1} · {2:0}m\n黄色连线：方向参考（非安全直行路线，请沿棕色道路/渡口/战壕口推进）",
                        stagePrefix,
                        selected.DisplayName,
                        Mathf.Sqrt(dx * dx + dz * dz));
                    break;
                }
                _advanceLine.gameObject.SetActive(hasPlayer);
                if (!hasPlayer)
                {
                    string stagePrefix = _bridge.Director.IsProgressiveMode
                        ? string.Format("{0} · ", _bridge.Director.ActiveStageTitle)
                        : string.Empty;
                    _mapObjectiveText.text = "北 N ↑   " + stagePrefix + "点击据点选择部署方向；点击友军可直接接管";
                }
            }
            var aliveSet = new HashSet<int>();
            if (markers != null)
            {
                for (int i = 0; i < markers.Count; i++)
                {
                    aliveSet.Add(markers[i].UnitId);
                    UpsertUnitMapMarker(markers[i], true);
                }
            }
            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    aliveSet.Add(enemies[i].UnitId);
                    UpsertUnitMapMarker(enemies[i], false);
                }
            }

            _staleMarkerIds.Clear();
            foreach (var kv in _unitMarkerRects)
            {
                if (!aliveSet.Contains(kv.Key))
                {
                    _staleMarkerIds.Add(kv.Key);
                }
            }

            for (int i = 0; i < _staleMarkerIds.Count; i++)
            {
                int deadId = _staleMarkerIds[i];
                RectTransform deadRt;
                if (_unitMarkerRects.TryGetValue(deadId, out deadRt) && deadRt != null)
                {
                    Destroy(deadRt.gameObject);
                }
                _unitMarkerRects.Remove(deadId);
                _unitMarkerImages.Remove(deadId);
            }
        }

        private void UpsertSectorMapMarker(CaptureSectorState sector)
        {
            Color secColor = sector.Owner == FactionId.IJA
                ? new Color(UiBuilder.ColorIjaGold.r, UiBuilder.ColorIjaGold.g, UiBuilder.ColorIjaGold.b, 0.42f)
                : sector.Owner == FactionId.USSR
                    ? new Color(UiBuilder.ColorUssrRed.r, UiBuilder.ColorUssrRed.g, UiBuilder.ColorUssrRed.b, 0.42f)
                    : new Color(0.7f, 0.7f, 0.7f, 0.30f);

            Image existingImg;
            if (_sectorMarkerImages.TryGetValue(sector.SectorId, out existingImg) && existingImg != null)
            {
                existingImg.color = secColor;
                return;
            }

            float normX = Mathf.Clamp01(sector.Center.X / WorldMapSizeMeters);
            float normY = Mathf.Clamp01(sector.Center.Z / WorldMapSizeMeters);

            GameObject go = new GameObject("SecMarker_" + sector.SectorId, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(_markerContainer, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(normX, normY);
            rt.anchorMax = new Vector2(normX, normY);
            rt.sizeDelta = new Vector2(38f, 38f);
            rt.anchoredPosition = Vector2.zero;

            Image img = go.GetComponent<Image>();
            img.sprite = UiBuilder.GetWhiteSprite();
            img.color = secColor;

            string secId = sector.SectorId;
            string secTitle = sector.DisplayName;
            Button secBtn = go.GetComponent<Button>();
            secBtn.onClick.AddListener(() =>
            {
                _selectedSectorId = secId;
                if (_selectedSectorText != null)
                {
                    _selectedSectorText.text = "选定部署区域: " + secTitle;
                }
            });

            Text lbl = UiBuilder.CreateText(
                go.transform,
                "Name",
                sector.DisplayName,
                11,
                UiBuilder.ColorTextWhite,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(-56f, -18f),
                new Vector2(56f, 0f));
            lbl.raycastTarget = false;

            _sectorMarkerImages[sector.SectorId] = img;
        }

        private void UpsertUnitMapMarker(HudMapMarker marker, bool isFriendly)
        {
            float normX = Mathf.Clamp01(marker.WorldPos.X / WorldMapSizeMeters);
            float normY = Mathf.Clamp01(marker.WorldPos.Z / WorldMapSizeMeters);
            float size = !isFriendly
                ? (marker.Category == UnitCategory.InfantrySquad ? 9f : 13f)
                : (marker.IsPlayer ? 17f : (marker.IsSameSquad ? 13f : 11f));

            Color dotCol;
            if (!isFriendly)
            {
                dotCol = new Color(0.95f, 0.22f, 0.18f, 0.92f);
            }
            else if (marker.IsPlayer)
            {
                dotCol = UiBuilder.ColorAccentGold;
            }
            else if (marker.IsSameSquad)
            {
                dotCol = UiBuilder.ColorHealthGreen;
            }
            else
            {
                dotCol = UiBuilder.ColorUssrCyan;
            }

            RectTransform rt;
            Image img;
            if (_unitMarkerRects.TryGetValue(marker.UnitId, out rt) && rt != null &&
                _unitMarkerImages.TryGetValue(marker.UnitId, out img) && img != null)
            {
                rt.anchorMin = new Vector2(normX, normY);
                rt.anchorMax = new Vector2(normX, normY);
                rt.sizeDelta = new Vector2(size, size);
                img.color = dotCol;
                return;
            }

            GameObject dotGo = new GameObject(
                (isFriendly ? "UnitMarker_" : "EnemyMarker_") + marker.UnitId,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            dotGo.transform.SetParent(_markerContainer, false);

            rt = dotGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(normX, normY);
            rt.anchorMax = new Vector2(normX, normY);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);

            img = dotGo.GetComponent<Image>();
            img.sprite = UiBuilder.GetWhiteSprite();
            img.color = dotCol;
            img.raycastTarget = isFriendly;

            Button btn = dotGo.GetComponent<Button>();
            btn.interactable = isFriendly;
            if (isFriendly)
            {
                int unitId = marker.UnitId;
                btn.onClick.AddListener(() =>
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
            }

            _unitMarkerRects[marker.UnitId] = rt;
            _unitMarkerImages[marker.UnitId] = img;
        }

        public void RefreshMapLandmarksForMap(BattleMapType mapType)
        {
            if (_landmarksContainer == null || _landmarksBuiltForMap == mapType) return;
            _landmarksBuiltForMap = mapType;

            for (int i = _landmarksContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_landmarksContainer.GetChild(i).gameObject);
            }

            if (mapType == BattleMapType.HailarUrban)
            {
                DrawMapRoadSegment(_landmarksContainer, new Vector2(180f, 580f), new Vector2(370f, 560f));
                DrawMapRoadSegment(_landmarksContainer, new Vector2(370f, 560f), new Vector2(610f, 650f));
                DrawMapRoadSegment(_landmarksContainer, new Vector2(610f, 650f), new Vector2(775f, 580f));
                DrawMapRoadSegment(_landmarksContainer, new Vector2(775f, 580f), new Vector2(885f, 580f));
                DrawMapRoadSegment(_landmarksContainer, new Vector2(610f, 650f), new Vector2(775f, 720f));
                DrawMapRoadSegment(_landmarksContainer, new Vector2(775f, 720f), new Vector2(885f, 580f));

                AddMapLandmarkBox(_landmarksContainer, "UssrUrbanDeploy", new Vector2(165f, 580f), new Vector2(90f, 180f), new Color(0.25f, 0.55f, 0.85f, 0.22f), "苏军进攻集结区", new Color(0.65f, 0.86f, 1f));
                AddMapLandmarkBox(_landmarksContainer, "IjaFortressDeploy", new Vector2(1015f, 580f), new Vector2(95f, 190f), new Color(0.85f, 0.32f, 0.25f, 0.22f), "海拉尔要塞守备区", new Color(1f, 0.72f, 0.65f));

                AddMapLandmarkLabel(_landmarksContainer, "Urban_Station", new Vector2(370f, 515f), "◈ ① 外城火车站与货场", new Color(0.60f, 0.92f, 1f));
                AddMapLandmarkLabel(_landmarksContainer, "Urban_Plaza", new Vector2(610f, 705f), "◈ ② 中央市政广场", new Color(1f, 0.90f, 0.55f));
                AddMapLandmarkLabel(_landmarksContainer, "Urban_Ditch", new Vector2(775f, 520f), "◇ 要塞反坦克壕 / 突击坡道", new Color(0.95f, 0.78f, 0.45f));
                AddMapLandmarkLabel(_landmarksContainer, "Urban_Fortress", new Vector2(910f, 635f), "⚑ ③ 海拉尔要塞主堡 (高地50m)", new Color(1f, 0.65f, 0.55f));
                return;
            }

            // Passable main steppe roads (brown solid segments)
            DrawMapRoadSegment(_landmarksContainer, new Vector2(185f, 600f), new Vector2(380f, 600f));
            DrawMapRoadSegment(_landmarksContainer, new Vector2(380f, 600f), new Vector2(580f, 760f));
            DrawMapRoadSegment(_landmarksContainer, new Vector2(580f, 760f), new Vector2(840f, 540f));
            DrawMapRoadSegment(_landmarksContainer, new Vector2(840f, 540f), new Vector2(985f, 540f));
            DrawMapRoadSegment(_landmarksContainer, new Vector2(380f, 600f), new Vector2(685f, 540f));
            DrawMapRoadSegment(_landmarksContainer, new Vector2(685f, 540f), new Vector2(840f, 540f));

            // Deployment zones
            AddMapLandmarkBox(_landmarksContainer, "UssrDeployZone", new Vector2(160f, 600f), new Vector2(90f, 180f), new Color(0.25f, 0.55f, 0.85f, 0.20f), "苏军部署区", new Color(0.65f, 0.86f, 1f));
            AddMapLandmarkBox(_landmarksContainer, "IjaDeployZone", new Vector2(1010f, 540f), new Vector2(90f, 180f), new Color(0.85f, 0.32f, 0.25f, 0.20f), "日军部署区", new Color(1f, 0.72f, 0.65f));

            // Key terrain & tactical landmarks
            AddMapLandmarkLabel(_landmarksContainer, "Landmark_Ford", new Vector2(380f, 560f), "◈ 哈拉哈河渡口(可涉水)", new Color(0.55f, 0.92f, 1f));
            AddMapLandmarkLabel(_landmarksContainer, "Landmark_TrenchW", new Vector2(325f, 645f), "◇ 战壕入口", new Color(0.86f, 0.86f, 0.72f));
            AddMapLandmarkLabel(_landmarksContainer, "Landmark_TrenchE", new Vector2(610f, 720f), "◇ 战壕入口", new Color(0.86f, 0.86f, 0.72f));
            AddMapLandmarkLabel(_landmarksContainer, "Landmark_CP0", new Vector2(240f, 630f), "⚑ 苏军前沿指挥所", new Color(0.70f, 0.90f, 1f));
            AddMapLandmarkLabel(_landmarksContainer, "Landmark_CP1", new Vector2(685f, 850f), "⚑ 高地炮兵观测所", new Color(1f, 0.88f, 0.55f));
            AddMapLandmarkLabel(_landmarksContainer, "Landmark_CP2", new Vector2(985f, 540f), "⚑ 日军核心指挥所", new Color(1f, 0.75f, 0.68f));
        }

        private static void DrawMapRoadSegment(RectTransform mapRect, Vector2 worldA, Vector2 worldB)
        {
            Vector2 a = new Vector2(worldA.x / WorldMapSizeMeters, worldA.y / WorldMapSizeMeters);
            Vector2 b = new Vector2(worldB.x / WorldMapSizeMeters, worldB.y / WorldMapSizeMeters);
            Vector2 mid = (a + b) * 0.5f;
            Vector2 d = b - a;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

            RectTransform rt = UiBuilder.CreatePanel(mapRect, "RoadSeg", new Color(0.62f, 0.45f, 0.26f, 0.65f), mid, mid, Vector2.zero, Vector2.zero);
            rt.GetComponent<Image>().raycastTarget = false;
            float approxLen = d.magnitude * 620f;
            rt.sizeDelta = new Vector2(approxLen, 3f);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private static void AddMapLandmarkBox(RectTransform mapRect, string name, Vector2 worldPos, Vector2 worldSize, Color bgColor, string label, Color textColor)
        {
            Vector2 norm = new Vector2(worldPos.x / WorldMapSizeMeters, worldPos.y / WorldMapSizeMeters);
            Vector2 halfNorm = new Vector2(worldSize.x / WorldMapSizeMeters * 0.5f, worldSize.y / WorldMapSizeMeters * 0.5f);
            RectTransform rt = UiBuilder.CreatePanel(mapRect, name, bgColor, norm - halfNorm, norm + halfNorm, Vector2.zero, Vector2.zero);
            rt.GetComponent<Image>().raycastTarget = false;
            Text t = UiBuilder.CreateText(rt, "Lbl", label, 11, textColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            t.raycastTarget = false;
        }

        private static void AddMapLandmarkLabel(RectTransform mapRect, string name, Vector2 worldPos, string label, Color textColor)
        {
            Vector2 norm = new Vector2(worldPos.x / WorldMapSizeMeters, worldPos.y / WorldMapSizeMeters);
            Text t = UiBuilder.CreateText(mapRect, name, label, 11, textColor, TextAnchor.MiddleCenter,
                norm - new Vector2(0.08f, 0.02f), norm + new Vector2(0.08f, 0.02f), Vector2.zero, Vector2.zero);
            t.raycastTarget = false;
            Outline ol = t.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.85f);
        }
    }
}
