using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Combat;
using GothicRunner.Progression;

namespace GothicRunner.UI
{
    public class InventoryWindowUI : MonoBehaviour
    {
        private GameObject _windowRoot;
        private Text _statsText;
        private Text _skillPointsText;
        private Image _weaponSlotImg;
        private Image _armorSlotImg;
        private Image _accSlotImg;
        private readonly List<Image> _gridIcons = new List<Image>();
        private readonly List<Image> _gridBorders = new List<Image>();
        private readonly List<Text> _gridLabels = new List<Text>();

        private PlayerProgression _progression;
        private InventoryEquipmentManager _inventory;
        private PlayerMotor2D _motor;
        private PlayerCombat _combat;
        private bool _isOpen;

        public void BuildWindow()
        {
            var panel = new GameObject("InventoryWindow");
            panel.transform.SetParent(transform, false);
            var rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(820f, 500f);
            panel.AddComponent<Image>().color = new Color(0.06f, 0.05f, 0.09f, 0.95f);
            _windowRoot = panel;

            var title = UiFontProvider.CreateText(panel.transform, "Title", "角色装备与属性成长 [Tab / Esc 关闭]", 18, new Color(1f, 0.85f, 0.42f), TextAnchor.MiddleCenter);
            var tRt = title.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f); tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f); tRt.anchoredPosition = new Vector2(0f, -12f);
            tRt.sizeDelta = new Vector2(0f, 30f);

            CreateColorButton(panel.transform, "✕ 关闭", new Vector2(1f, 1f), new Vector2(-118f, -10f), new Vector2(100f, 36f), new Color(0.65f, 0.16f, 0.20f, 1f), () => Toggle(false));

            // Left: Equipped + Stats + Skill Points
            _statsText = UiFontProvider.CreateText(panel.transform, "Stats", "", 14, Color.white, TextAnchor.UpperLeft);
            var sRt = _statsText.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 1f); sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 1f); sRt.anchoredPosition = new Vector2(22f, -140f);
            sRt.sizeDelta = new Vector2(260f, 160f);

            _skillPointsText = UiFontProvider.CreateText(panel.transform, "SP", "可用技能点: 0", 15, new Color(0.55f, 0.9f, 1f));
            var spRt = _skillPointsText.GetComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0f, 1f); spRt.anchorMax = new Vector2(0f, 1f);
            spRt.pivot = new Vector2(0f, 1f); spRt.anchoredPosition = new Vector2(22f, -305f);
            spRt.sizeDelta = new Vector2(260f, 26f);

            CreateStatButton(panel.transform, "+ 力量 (攻击+5)", new Vector2(22f, -338f), () => Allocate(0));
            CreateStatButton(panel.transform, "+ 体质 (生命+22 防+2)", new Vector2(22f, -372f), () => Allocate(1));
            CreateStatButton(panel.transform, "+ 敏捷 (移速/暴击)", new Vector2(22f, -406f), () => Allocate(2));
            CreateColorButton(panel.transform, "退出游戏", new Vector2(0f, 1f), new Vector2(22f, -448f), new Vector2(220f, 32f), new Color(0.32f, 0.14f, 0.18f, 1f), () => Application.Quit());

            _weaponSlotImg = CreateEquipBox(panel.transform, "武器", new Vector2(24f, -58f));
            _armorSlotImg = CreateEquipBox(panel.transform, "防具", new Vector2(104f, -58f));
            _accSlotImg = CreateEquipBox(panel.transform, "饰品", new Vector2(184f, -58f));

            // Right: 12-slot clickable inventory grid
            _gridIcons.Clear(); _gridBorders.Clear(); _gridLabels.Clear();
            for (int i = 0; i < 12; i++)
            {
                int col = i % 3;
                int row = i / 3;
                float x = 315f + col * 114f;
                float y = -58f - row * 92f;
                CreateInventoryCell(panel.transform, i, new Vector2(x, y));
            }

            _windowRoot.SetActive(false);
        }

        private void Awake()
        {
            if (_windowRoot == null)
                BuildWindow();
        }

        private void Start()
        {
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
        }

        public void Toggle() => Toggle(!_isOpen);

        public void Toggle(bool open)
        {
            _isOpen = open;
            if (_windowRoot != null) _windowRoot.SetActive(_isOpen);
            if (_motor != null) _motor.InputBlocked = _isOpen;
            if (_combat != null) _combat.InputBlocked = _isOpen;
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
            if (_statsText != null)
            {
                _statsText.text =
                    $"等级: Lv.{_progression.Level}\n" +
                    $"攻击力: {s.attack}   防御力: {s.defense}\n" +
                    $"最大生命: {s.maxHp}\n" +
                    $"暴击率: {Mathf.RoundToInt(s.critChance * 100)}%\n" +
                    $"移动速度: {s.moveSpeed:0.1}\n" +
                    $"对Boss加成: {Mathf.RoundToInt((s.bossDamageMultiplier - 1f) * 100)}%";
            }
            if (_skillPointsText != null)
                _skillPointsText.text = $"可用技能点: {_progression.SkillPoints}";

            SetSlotIcon(_weaponSlotImg, _inventory.GetEquipped(EquipSlot.Weapon));
            SetSlotIcon(_armorSlotImg, _inventory.GetEquipped(EquipSlot.Armor));
            SetSlotIcon(_accSlotImg, _inventory.GetEquipped(EquipSlot.Accessory));

            var slots = _inventory.Slots;
            for (int i = 0; i < _gridIcons.Count; i++)
            {
                if (i < slots.Count && slots[i].item != null)
                {
                    var item = slots[i].item;
                    _gridIcons[i].sprite = item.icon;
                    _gridIcons[i].enabled = item.icon != null;
                    _gridBorders[i].color = item.GetRarityColor();
                    _gridLabels[i].text = slots[i].count > 1 ? $"{item.itemName} x{slots[i].count}" : item.itemName;
                }
                else
                {
                    _gridIcons[i].enabled = false;
                    _gridBorders[i].color = new Color(0.22f, 0.22f, 0.28f, 0.9f);
                    _gridLabels[i].text = "";
                }
            }
        }

        private static void SetSlotIcon(Image img, EquipmentItemSO item)
        {
            if (img == null) return;
            img.sprite = item != null ? item.icon : null;
            img.enabled = item != null && item.icon != null;
        }

        private Image CreateEquipBox(Transform parent, string label, Vector2 pos)
        {
            var box = new GameObject($"Equip_{label}");
            box.transform.SetParent(parent, false);
            var rt = box.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(68f, 68f);
            box.AddComponent<Image>().color = new Color(0.15f, 0.13f, 0.20f, 0.95f);

            var ic = new GameObject("Icon");
            ic.transform.SetParent(box.transform, false);
            var iRt = ic.AddComponent<RectTransform>();
            iRt.anchorMin = Vector2.zero; iRt.anchorMax = Vector2.one;
            iRt.offsetMin = new Vector2(8f, 14f); iRt.offsetMax = new Vector2(-8f, -4f);
            var img = ic.AddComponent<Image>();
            img.preserveAspect = true;

            var lbl = UiFontProvider.CreateText(box.transform, "Lbl", label, 11, new Color(0.8f, 0.8f, 0.85f), TextAnchor.LowerCenter);
            var lRt = lbl.GetComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero; lRt.anchorMax = Vector2.one;
            lRt.offsetMin = Vector2.zero; lRt.offsetMax = Vector2.zero;
            return img;
        }

        private void CreateColorButton(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject($"Btn_{text}");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.AddComponent<Image>().color = bg;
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
            rt.sizeDelta = new Vector2(220f, 26f);
            go.AddComponent<Image>().color = new Color(0.18f, 0.16f, 0.26f, 1f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var txt = UiFontProvider.CreateText(go.transform, "Txt", text, 13, Color.white, TextAnchor.MiddleCenter);
            var tRt = txt.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;
        }

        private void CreateInventoryCell(Transform parent, int index, Vector2 pos)
        {
            var cell = new GameObject($"InvCell_{index}");
            cell.transform.SetParent(parent, false);
            var rt = cell.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(106f, 84f);

            var border = cell.AddComponent<Image>();
            border.color = new Color(0.22f, 0.22f, 0.28f, 0.9f);
            _gridBorders.Add(border);

            var inner = new GameObject("Inner");
            inner.transform.SetParent(cell.transform, false);
            var inRt = inner.AddComponent<RectTransform>();
            inRt.anchorMin = Vector2.zero; inRt.anchorMax = Vector2.one;
            inRt.offsetMin = new Vector2(2f, 2f); inRt.offsetMax = new Vector2(-2f, -2f);
            inner.AddComponent<Image>().color = new Color(0.10f, 0.09f, 0.14f, 0.96f);

            var btn = cell.AddComponent<Button>();
            int captured = index;
            btn.onClick.AddListener(() => _inventory?.EquipOrUse(captured));

            var ic = new GameObject("Icon");
            ic.transform.SetParent(inner.transform, false);
            var iRt = ic.AddComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 1f); iRt.anchorMax = new Vector2(0.5f, 1f);
            iRt.pivot = new Vector2(0.5f, 1f); iRt.anchoredPosition = new Vector2(0f, -6f);
            iRt.sizeDelta = new Vector2(44f, 44f);
            var img = ic.AddComponent<Image>();
            img.preserveAspect = true;
            _gridIcons.Add(img);

            var lbl = UiFontProvider.CreateText(inner.transform, "Name", "", 11, Color.white, TextAnchor.LowerCenter);
            var lRt = lbl.GetComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero; lRt.anchorMax = Vector2.one;
            lRt.offsetMin = new Vector2(2f, 2f); lRt.offsetMax = new Vector2(-2f, -2f);
            _gridLabels.Add(lbl);
        }
    }
}
