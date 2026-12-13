using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Combat;
using GothicRunner.Progression;

namespace GothicRunner.UI
{
    /// <summary>
    /// Character equipment, stats & scrollable unlimited inventory window (supports PC mouse wheel + scrollbar + touch drag).
    /// </summary>
    public class InventoryWindowUI : MonoBehaviour
    {
        private GameObject _windowRoot;
        private Text _statsText;
        private Text _skillPointsText;
        private Text _inspectorText;
        private Text _bagCountText;

        private ScrollRect _bagScrollRect;
        private RectTransform _bagContent;

        private readonly Image[] _equipBorders = new Image[3];
        private readonly Image[] _equipIcons = new Image[3];
        private readonly Text[] _equipNames = new Text[3];
        private readonly Text[] _equipStats = new Text[3];

        private readonly List<Image> _gridIcons = new List<Image>();
        private readonly List<Image> _gridBorders = new List<Image>();
        private readonly List<Text> _gridLabels = new List<Text>();
        private readonly List<Text> _gridStats = new List<Text>();

        private PlayerProgression _progression;
        private InventoryEquipmentManager _inventory;
        private PlayerMotor2D _motor;
        private PlayerCombat _combat;
        private StartAndSaveMenuUI _saveMenu;
        private EquipmentItemSO _lastInspected;
        private bool _isOpen;

        public bool IsOpen => _isOpen;
        public int RenderedCellCount => _gridIcons.Count;
        public bool HasScrollRect => _bagScrollRect != null;

        public void BuildWindow()
        {
            var panel = new GameObject("InventoryWindow");
            panel.transform.SetParent(transform, false);
            var rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(960f, 575f);
            var bg = panel.AddComponent<Image>();
            bg.sprite = GothicUiTheme.GetPanelSprite();
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.06f, 0.05f, 0.10f, 0.96f);
            _windowRoot = panel;

            var title = UiFontProvider.CreateText(panel.transform, "Title", "角色装备与属性成长 [Tab / Esc 关闭 · 滚轮/拖动翻页背包]", 19, new Color(1f, 0.85f, 0.42f), TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            var tRt = title.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f); tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f); tRt.anchoredPosition = new Vector2(-36f, -12f);
            tRt.sizeDelta = new Vector2(-90f, 32f);

            CreateColorButton(panel.transform, "✕ 关闭", new Vector2(1f, 1f), new Vector2(-120f, -10f), new Vector2(104f, 36f),
                new Color(0.60f, 0.14f, 0.18f, 1f), () => Toggle(false));

            // Left Column: 3 Detailed Equipped Cards + Total Stat Breakdown + Skill Points
            string[] slotTitles = { "武器", "防具", "饰品" };
            for (int i = 0; i < 3; i++)
                CreateEquipCard(panel.transform, i, slotTitles[i], new Vector2(20f, -54f - i * 64f));

            _statsText = UiFontProvider.CreateText(panel.transform, "Stats", "", 14, Color.white, TextAnchor.UpperLeft);
            var sRt = _statsText.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 1f); sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 1f); sRt.anchoredPosition = new Vector2(22f, -252f);
            sRt.sizeDelta = new Vector2(340f, 152f);

            _skillPointsText = UiFontProvider.CreateText(panel.transform, "SP", "可用技能点: 0", 15, new Color(0.55f, 0.9f, 1f));
            _skillPointsText.fontStyle = FontStyle.Bold;
            var spRt = _skillPointsText.GetComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0f, 1f); spRt.anchorMax = new Vector2(0f, 1f);
            spRt.pivot = new Vector2(0f, 1f); spRt.anchoredPosition = new Vector2(22f, -412f);
            spRt.sizeDelta = new Vector2(340f, 24f);

            CreateStatButton(panel.transform, "+ 力量 (攻击 +3)", new Vector2(22f, -442f), () => Allocate(0));
            CreateStatButton(panel.transform, "+ 体质 (生命 +14 · 防御 +1)", new Vector2(22f, -476f), () => Allocate(1));
            CreateStatButton(panel.transform, "+ 敏捷 (暴击 +3% · 移速 +0.4)", new Vector2(22f, -510f), () => Allocate(2));

            // Right Column Header + Scrollable Unlimited Inventory Grid + Vertical Scrollbar
            _bagCountText = UiFontProvider.CreateText(panel.transform, "BagCount", "背包物品 (可滚轮 / 拖动上下滚动)", 13, new Color(0.75f, 0.88f, 1f), TextAnchor.MiddleLeft);
            var bcRt = _bagCountText.GetComponent<RectTransform>();
            bcRt.anchorMin = new Vector2(0f, 1f); bcRt.anchorMax = new Vector2(0f, 1f);
            bcRt.pivot = new Vector2(0f, 1f); bcRt.anchoredPosition = new Vector2(382f, -50f);
            bcRt.sizeDelta = new Vector2(540f, 22f);

            BuildScrollableBagArea(panel.transform);

            var inspBox = new GameObject("InspectorBox");
            inspBox.transform.SetParent(panel.transform, false);
            var iRt = inspBox.AddComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 1f); iRt.anchorMax = new Vector2(0f, 1f);
            iRt.pivot = new Vector2(0f, 1f); iRt.anchoredPosition = new Vector2(382f, -468f);
            iRt.sizeDelta = new Vector2(556f, 88f);
            var iImg = inspBox.AddComponent<Image>();
            iImg.sprite = GothicUiTheme.GetPanelSprite();
            iImg.type = Image.Type.Sliced;
            iImg.color = new Color(0.09f, 0.08f, 0.15f, 0.96f);

            _inspectorText = UiFontProvider.CreateText(inspBox.transform, "InspectorTxt",
                "点击右侧背包格子即可装备或使用道具，支持鼠标滚轮与触屏拖动浏览全部装备。", 13, new Color(0.92f, 0.92f, 0.96f), TextAnchor.MiddleLeft);
            var itRt = _inspectorText.GetComponent<RectTransform>();
            itRt.anchorMin = Vector2.zero; itRt.anchorMax = Vector2.one;
            itRt.offsetMin = new Vector2(12f, 6f); itRt.offsetMax = new Vector2(-12f, -6f);

            _windowRoot.SetActive(false);
        }

        private void BuildScrollableBagArea(Transform parent)
        {
            var scrollGo = new GameObject("BagScrollView");
            scrollGo.transform.SetParent(parent, false);
            var sRt = scrollGo.AddComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 1f); sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 1f); sRt.anchoredPosition = new Vector2(382f, -76f);
            sRt.sizeDelta = new Vector2(536f, 384f);
            scrollGo.AddComponent<Image>().color = new Color(0.04f, 0.04f, 0.08f, 0.72f);

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 42f;
            scroll.inertia = true;
            scroll.decelerationRate = 0.12f;
            _bagScrollRect = scroll;

            var viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollGo.transform, false);
            var vRt = viewport.AddComponent<RectTransform>();
            vRt.anchorMin = Vector2.zero; vRt.anchorMax = Vector2.one;
            vRt.offsetMin = new Vector2(4f, 4f); vRt.offsetMax = new Vector2(-4f, -4f);
            viewport.AddComponent<RectMask2D>();
            var vImg = viewport.AddComponent<Image>();
            vImg.color = new Color(0f, 0f, 0f, 0.01f);
            scroll.viewport = vRt;

            var content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            var cRt = content.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f); cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(0f, 400f);

            var grid = content.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(168f, 90f);
            grid.spacing = new Vector2(8f, 8f);
            grid.padding = new RectOffset(4, 4, 4, 4);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;

            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = cRt;
            _bagContent = cRt;

            // Visible Vertical Scrollbar on right edge
            var sbGo = new GameObject("BagScrollbar");
            sbGo.transform.SetParent(parent, false);
            var sbRt = sbGo.AddComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0f, 1f); sbRt.anchorMax = new Vector2(0f, 1f);
            sbRt.pivot = new Vector2(0f, 1f); sbRt.anchoredPosition = new Vector2(922f, -76f);
            sbRt.sizeDelta = new Vector2(16f, 384f);
            sbGo.AddComponent<Image>().color = new Color(0.12f, 0.11f, 0.18f, 0.92f);

            var slideArea = new GameObject("SlidingArea");
            slideArea.transform.SetParent(sbGo.transform, false);
            var saRt = slideArea.AddComponent<RectTransform>();
            saRt.anchorMin = Vector2.zero; saRt.anchorMax = Vector2.one;
            saRt.offsetMin = new Vector2(2f, 2f); saRt.offsetMax = new Vector2(-2f, -2f);

            var handle = new GameObject("Handle");
            handle.transform.SetParent(slideArea.transform, false);
            var hRt = handle.AddComponent<RectTransform>();
            hRt.anchorMin = Vector2.zero; hRt.anchorMax = Vector2.one;
            hRt.offsetMin = Vector2.zero; hRt.offsetMax = Vector2.zero;
            var hImg = handle.AddComponent<Image>();
            hImg.color = new Color(0.75f, 0.62f, 0.30f, 0.95f);

            var sb = sbGo.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = hRt;
            sb.targetGraphic = hImg;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            EnsureCellCapacity(15);
        }

        private void EnsureCellCapacity(int desiredCount)
        {
            if (_bagContent == null) return;
            int target = Mathf.Max(15, ((desiredCount + 2) / 3) * 3);
            while (_gridIcons.Count < target)
                CreateInventoryCell(_bagContent, _gridIcons.Count);
        }

        private void Awake()
        {
            if (_windowRoot == null)
                BuildWindow();
        }

        private void Start()
        {
            _saveMenu = GetComponent<StartAndSaveMenuUI>();
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                _progression = p.GetComponent<PlayerProgression>();
                _inventory = p.GetComponent<InventoryEquipmentManager>();
                _motor = p.GetComponent<PlayerMotor2D>();
                _combat = p.GetComponent<PlayerCombat>();
            }
            Refresh();
        }

        private void OnEnable()
        {
            GameEvents.OnStatsChanged += HandleStats;
            GameEvents.OnEquipmentChanged += Refresh;
            GameEvents.OnInventoryChanged += Refresh;
        }

        private void OnDisable()
        {
            GameEvents.OnStatsChanged -= HandleStats;
            GameEvents.OnEquipmentChanged -= Refresh;
            GameEvents.OnInventoryChanged -= Refresh;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I) || VirtualInput.ConsumeInventoryPressed())
                Toggle();
            else if (_isOpen && Input.GetKeyDown(KeyCode.Escape))
                Toggle(false);

            // Direct mouse wheel scrolling anywhere while Inventory is open!
            if (_isOpen && _bagScrollRect != null)
            {
                float wheel = Input.mouseScrollDelta.y;
                if (Mathf.Abs(wheel) > 0.01f)
                {
                    _bagScrollRect.verticalNormalizedPosition = Mathf.Clamp01(
                        _bagScrollRect.verticalNormalizedPosition + wheel * 0.16f);
                }
            }
        }

        public void Toggle() => Toggle(!_isOpen);

        public void Toggle(bool open)
        {
            if (open && _saveMenu != null && _saveMenu.IsOpen)
                return;

            _isOpen = open;
            if (_windowRoot != null) _windowRoot.SetActive(_isOpen);
            _motor?.SetModalLock("Inventory", _isOpen);
            _combat?.SetModalLock("Inventory", _isOpen);
            if (_isOpen) Refresh();
        }

        private void Allocate(int idx)
        {
            if (_progression != null && _progression.AllocateSkillPoint(idx))
                Refresh();
        }

        private void HandleStats(RuntimeStats s) => Refresh();

        private void Refresh()
        {
            if (_progression == null || _inventory == null) return;
            var s = _progression.Stats;

            int gearAtk = 0, gearDef = 0, gearHp = 0;
            foreach (var eq in _inventory.GetEquippedItems())
            {
                if (eq == null) continue;
                gearAtk += eq.bonusAttack;
                gearDef += eq.bonusDefense;
                gearHp += eq.bonusMaxHp;
            }

            if (_statsText != null)
            {
                _statsText.text =
                    $"等级: Lv.{_progression.Level}\n" +
                    $"总攻击力: {s.attack}  <color=#FFD264>(装备 +{gearAtk})</color>\n" +
                    $"总防御力: {s.defense}  <color=#8ED8FF>(装备 +{gearDef})</color>\n" +
                    $"最大生命: {s.maxHp}  <color=#9BF09B>(装备 +{gearHp})</color>\n" +
                    $"暴击率: {Mathf.RoundToInt(s.critChance * 100)}%   移速: {s.moveSpeed:0.1}\n" +
                    $"重击倍率: {s.heavyMultiplier:0.2}x   命中吸血: +{s.lifestealOnHit}\n" +
                    $"对 Boss 伤害加成: +{Mathf.RoundToInt((s.bossDamageMultiplier - 1f) * 100)}%";
            }
            if (_skillPointsText != null)
                _skillPointsText.text = $"可用技能点: {_progression.SkillPoints}";

            UpdateEquipCard(0, "武器", _inventory.GetEquipped(EquipSlot.Weapon));
            UpdateEquipCard(1, "防具", _inventory.GetEquipped(EquipSlot.Armor));
            UpdateEquipCard(2, "饰品", _inventory.GetEquipped(EquipSlot.Accessory));

            var slots = _inventory.Slots;
            EnsureCellCapacity(slots.Count + 3);
            if (_bagCountText != null)
                _bagCountText.text = $"背包物品：{slots.Count} 件 (滚轮 / 拖动上下滚动)";

            for (int i = 0; i < _gridIcons.Count; i++)
            {
                if (i < slots.Count && slots[i].item != null)
                {
                    var item = slots[i].item;
                    _gridIcons[i].sprite = item.icon;
                    _gridIcons[i].enabled = item.icon != null;
                    _gridBorders[i].color = item.GetRarityColor();
                    _gridLabels[i].text = slots[i].count > 1 ? $"{item.itemName} x{slots[i].count}" : item.itemName;
                    _gridLabels[i].color = item.GetRarityColor();
                    _gridStats[i].text = item.GetCompactStatsText();
                }
                else
                {
                    _gridIcons[i].enabled = false;
                    _gridBorders[i].color = new Color(0.22f, 0.22f, 0.28f, 0.9f);
                    _gridLabels[i].text = "";
                    _gridStats[i].text = "";
                }
            }

            if (_bagContent != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(_bagContent);

            if (_inspectorText != null && _lastInspected != null)
                _inspectorText.text = $"{_lastInspected.itemName}\n{_lastInspected.GetDetailedStatsText()}";
        }

        private void UpdateEquipCard(int idx, string slotLabel, EquipmentItemSO item)
        {
            if (_equipIcons[idx] != null)
            {
                _equipIcons[idx].sprite = item != null ? item.icon : null;
                _equipIcons[idx].enabled = item != null && item.icon != null;
            }
            if (_equipBorders[idx] != null)
                _equipBorders[idx].color = item != null ? item.GetRarityColor() : new Color(0.26f, 0.25f, 0.34f, 0.9f);
            if (_equipNames[idx] != null)
            {
                _equipNames[idx].text = item != null ? $"{slotLabel}：{item.itemName} [{item.GetRarityLabel()}]" : $"{slotLabel}：未装备";
                _equipNames[idx].color = item != null ? item.GetRarityColor() : new Color(0.62f, 0.64f, 0.70f);
            }
            if (_equipStats[idx] != null)
                _equipStats[idx].text = item != null ? item.GetCompactStatsText() : "击杀怪物或开启宝箱获取装备";
        }

        private void CreateEquipCard(Transform parent, int idx, string slotLabel, Vector2 pos)
        {
            var card = new GameObject($"EquipCard_{slotLabel}");
            card.transform.SetParent(parent, false);
            var rt = card.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(342f, 58f);

            var border = card.AddComponent<Image>();
            border.color = new Color(0.26f, 0.25f, 0.34f, 0.9f);
            _equipBorders[idx] = border;

            var inner = new GameObject("Inner");
            inner.transform.SetParent(card.transform, false);
            var inRt = inner.AddComponent<RectTransform>();
            inRt.anchorMin = Vector2.zero; inRt.anchorMax = Vector2.one;
            inRt.offsetMin = new Vector2(2f, 2f); inRt.offsetMax = new Vector2(-2f, -2f);
            inner.AddComponent<Image>().color = new Color(0.11f, 0.10f, 0.16f, 0.96f);

            var ic = new GameObject("Icon");
            ic.transform.SetParent(inner.transform, false);
            var iRt = ic.AddComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 0.5f); iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f); iRt.anchoredPosition = new Vector2(8f, 0f);
            iRt.sizeDelta = new Vector2(40f, 40f);
            var img = ic.AddComponent<Image>();
            img.preserveAspect = true;
            _equipIcons[idx] = img;

            var nameTxt = UiFontProvider.CreateText(inner.transform, "Name", $"{slotLabel}：未装备", 14, Color.white);
            var nRt = nameTxt.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0f, 1f); nRt.anchorMax = new Vector2(1f, 1f);
            nRt.pivot = new Vector2(0f, 1f); nRt.anchoredPosition = new Vector2(56f, -5f);
            nRt.sizeDelta = new Vector2(-62f, 22f);
            _equipNames[idx] = nameTxt;

            var statTxt = UiFontProvider.CreateText(inner.transform, "Stats", "", 12, new Color(1f, 0.88f, 0.52f));
            var stRt = statTxt.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 0f); stRt.anchorMax = new Vector2(1f, 0f);
            stRt.pivot = new Vector2(0f, 0f); stRt.anchoredPosition = new Vector2(56f, 5f);
            stRt.sizeDelta = new Vector2(-62f, 22f);
            _equipStats[idx] = statTxt;
        }

        private void CreateColorButton(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject($"Btn_{text}");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = GothicUiTheme.GetPanelSprite();
            img.type = Image.Type.Sliced;
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var txt = UiFontProvider.CreateText(go.transform, "Txt", text, 14, Color.white, TextAnchor.MiddleCenter);
            var tRt = txt.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;
        }

        private void CreateStatButton(Transform parent, string text, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("StatBtn");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(342f, 28f);
            var img = go.AddComponent<Image>();
            img.sprite = GothicUiTheme.GetPanelSprite();
            img.type = Image.Type.Sliced;
            img.color = new Color(0.18f, 0.16f, 0.28f, 1f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var txt = UiFontProvider.CreateText(go.transform, "Txt", text, 13, Color.white, TextAnchor.MiddleCenter);
            var tRt = txt.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;
        }

        private void CreateInventoryCell(Transform parent, int index)
        {
            var cell = new GameObject($"InvCell_{index}");
            cell.transform.SetParent(parent, false);
            var rt = cell.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(168f, 90f);

            var border = cell.AddComponent<Image>();
            border.color = new Color(0.22f, 0.22f, 0.28f, 0.9f);
            _gridBorders.Add(border);

            var inner = new GameObject("Inner");
            inner.transform.SetParent(cell.transform, false);
            var inRt = inner.AddComponent<RectTransform>();
            inRt.anchorMin = Vector2.zero; inRt.anchorMax = Vector2.one;
            inRt.offsetMin = new Vector2(2f, 2f); inRt.offsetMax = new Vector2(-2f, -2f);
            inner.AddComponent<Image>().color = new Color(0.10f, 0.09f, 0.15f, 0.96f);

            var btn = cell.AddComponent<Button>();
            int captured = index;
            btn.onClick.AddListener(() =>
            {
                if (_inventory == null) return;
                if (captured < _inventory.Slots.Count)
                    _lastInspected = _inventory.Slots[captured].item;
                _inventory.EquipOrUse(captured);
                Refresh();
            });

            var ic = new GameObject("Icon");
            ic.transform.SetParent(inner.transform, false);
            var iRt = ic.AddComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 1f); iRt.anchorMax = new Vector2(0f, 1f);
            iRt.pivot = new Vector2(0f, 1f); iRt.anchoredPosition = new Vector2(6f, -6f);
            iRt.sizeDelta = new Vector2(36f, 36f);
            var img = ic.AddComponent<Image>();
            img.preserveAspect = true;
            _gridIcons.Add(img);

            var lbl = UiFontProvider.CreateText(inner.transform, "Name", "", 13, Color.white, TextAnchor.MiddleLeft);
            var lRt = lbl.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 1f); lRt.anchorMax = new Vector2(1f, 1f);
            lRt.pivot = new Vector2(0f, 1f); lRt.anchoredPosition = new Vector2(46f, -6f);
            lRt.sizeDelta = new Vector2(-50f, 36f);
            _gridLabels.Add(lbl);

            var statLbl = UiFontProvider.CreateText(inner.transform, "Stats", "", 11, new Color(1f, 0.88f, 0.52f), TextAnchor.LowerLeft);
            var slRt = statLbl.GetComponent<RectTransform>();
            slRt.anchorMin = new Vector2(0f, 0f); slRt.anchorMax = new Vector2(1f, 0f);
            slRt.pivot = new Vector2(0f, 0f); slRt.anchoredPosition = new Vector2(6f, 5f);
            slRt.sizeDelta = new Vector2(-12f, 34f);
            _gridStats.Add(statLbl);
        }
    }
}
