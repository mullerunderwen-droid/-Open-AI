using System;
using UnityEngine;
using UnityEngine.UI;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Combat;

namespace GothicRunner.UI
{
    /// <summary>
    /// Title Screen + In-Game Menu offering "Start From Beginning" and 3-slot Save / Load.
    /// </summary>
    public class StartAndSaveMenuUI : MonoBehaviour
    {
        private GameObject _menuRoot;
        private GameObject _continueLatestBtn;
        private GameObject _resumeBtn;
        private readonly Text[] _slotSummaries = new Text[3];
        private readonly Button[] _saveButtons = new Button[3];
        private readonly Button[] _loadButtons = new Button[3];

        private SaveLoadManager _saveMgr;
        private PlayerMotor2D _motor;
        private PlayerCombat _combat;
        private InventoryWindowUI _invUi;

        private bool _isOpen;
        private bool _gameplayStarted;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            BuildMenu();
        }

        private void Start()
        {
            _saveMgr = FindFirstObjectByType<SaveLoadManager>();
            _invUi = GetComponent<InventoryWindowUI>();
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                _motor = p.GetComponent<PlayerMotor2D>();
                _combat = p.GetComponent<PlayerCombat>();
            }

            bool isSmoke = false;
            foreach (var a in Environment.GetCommandLineArgs())
                if (string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase)) { isSmoke = true; break; }

            bool bypass = SaveLoadManager.BypassTitleOnNextLoad || isSmoke;
            SaveLoadManager.BypassTitleOnNextLoad = false;

            if (bypass)
            {
                _gameplayStarted = true;
                SetOpen(false);
            }
            else
            {
                _gameplayStarted = false;
                SetOpen(true);
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.P) || (Input.GetKeyDown(KeyCode.Escape) && (_invUi == null || !_invUi.gameObject.activeInHierarchy || !IsInventoryOpen())))
            {
                if (_gameplayStarted || _isOpen)
                    SetOpen(!_isOpen);
            }
        }

        private bool IsInventoryOpen()
        {
            var invWin = transform.Find("InventoryWindow");
            return invWin != null && invWin.gameObject.activeSelf;
        }

        public void SetOpen(bool open)
        {
            _isOpen = open;
            if (_menuRoot != null) _menuRoot.SetActive(open);
            Time.timeScale = open ? 0f : 1f;
            if (_motor != null) _motor.InputBlocked = open;
            if (_combat != null) _combat.InputBlocked = open;
            if (open) RefreshSlots();
        }

        private void RefreshSlots()
        {
            if (_saveMgr == null) _saveMgr = FindFirstObjectByType<SaveLoadManager>();
            if (_saveMgr == null) return;

            if (_continueLatestBtn != null)
                _continueLatestBtn.SetActive(!_gameplayStarted && _saveMgr.HasAnySave());
            if (_resumeBtn != null)
                _resumeBtn.SetActive(_gameplayStarted);

            for (int i = 0; i < 3; i++)
            {
                if (_slotSummaries[i] != null)
                    _slotSummaries[i].text = $"存档位 {i + 1}：{_saveMgr.GetSlotSummary(i)}";
                if (_saveButtons[i] != null)
                    _saveButtons[i].interactable = _gameplayStarted;
                if (_loadButtons[i] != null)
                    _loadButtons[i].interactable = _saveMgr.HasSlotData(i);
            }
        }

        private void OnClickStartFromBeginning()
        {
            if (!_gameplayStarted)
            {
                _gameplayStarted = true;
                SetOpen(false);
                GameEvents.RaiseBannerMessage("冒险开始！前往大教堂击败断罪骑士");
            }
            else
            {
                _saveMgr?.StartNewGameFromBeginning();
            }
        }

        private void OnClickContinueLatest()
        {
            if (_saveMgr == null) return;
            int idx = _saveMgr.GetLatestSlotIndex();
            if (idx >= 0) _saveMgr.LoadFromSlot(idx);
        }

        private void BuildMenu()
        {
            // Persistent Top-Right Menu / Save HUD Button (left of QuestTracker)
            CreateBtn(transform, "MenuHudBtn", "⚙ 菜单/存档", new Vector2(1f, 1f), new Vector2(-392f, -18f), new Vector2(148f, 44f),
                new Color(0.14f, 0.12f, 0.22f, 0.90f), 16, () => SetOpen(!_isOpen));

            // Modal Backdrop & Panel
            var backdrop = new GameObject("StartAndSaveMenu");
            backdrop.transform.SetParent(transform, false);
            var bdRt = backdrop.AddComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero; bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero; bdRt.offsetMax = Vector2.zero;
            backdrop.AddComponent<Image>().color = new Color(0.02f, 0.02f, 0.04f, 0.78f);
            _menuRoot = backdrop;

            var panel = new GameObject("Panel");
            panel.transform.SetParent(backdrop.transform, false);
            var pRt = panel.AddComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f); pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(860f, 540f);
            panel.AddComponent<Image>().color = new Color(0.07f, 0.06f, 0.11f, 0.96f);

            var title = UiFontProvider.CreateText(panel.transform, "Title", "《哥特像素跑酷 · PIXEL GOTHIC RUNNER》", 26, new Color(1f, 0.85f, 0.42f), TextAnchor.MiddleCenter);
            var tRt = title.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f); tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f); tRt.anchoredPosition = new Vector2(0f, -18f);
            tRt.sizeDelta = new Vector2(0f, 40f);

            // Top Primary Actions
            CreateBtn(panel.transform, "StartNewBtn", "▶ 从头开始（新游戏）", new Vector2(0.5f, 1f), new Vector2(-130f, -76f), new Vector2(240f, 48f),
                new Color(0.56f, 0.16f, 0.20f, 1f), 18, OnClickStartFromBeginning);

            _continueLatestBtn = CreateBtn(panel.transform, "ContinueBtn", "⚡ 继续最近存档", new Vector2(0.5f, 1f), new Vector2(130f, -76f), new Vector2(240f, 48f),
                new Color(0.18f, 0.42f, 0.62f, 1f), 18, OnClickContinueLatest).gameObject;

            // 3 Save/Load Slot Cards
            for (int i = 0; i < 3; i++)
            {
                int slotIdx = i;
                float y = -152f - i * 96f;
                var card = new GameObject($"SaveCard_{i}");
                card.transform.SetParent(panel.transform, false);
                var cRt = card.AddComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0.5f, 1f); cRt.anchorMax = new Vector2(0.5f, 1f);
                cRt.pivot = new Vector2(0.5f, 1f); cRt.anchoredPosition = new Vector2(0f, y);
                cRt.sizeDelta = new Vector2(760f, 80f);
                card.AddComponent<Image>().color = new Color(0.12f, 0.11f, 0.18f, 0.95f);

                _slotSummaries[i] = UiFontProvider.CreateText(card.transform, "Summary", $"存档位 {i + 1}：空存档", 17, Color.white, TextAnchor.MiddleLeft);
                var sRt = _slotSummaries[i].GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0f, 0f); sRt.anchorMax = new Vector2(0f, 1f);
                sRt.pivot = new Vector2(0f, 0.5f); sRt.anchoredPosition = new Vector2(20f, 0f);
                sRt.sizeDelta = new Vector2(450f, 0f);

                _saveButtons[i] = CreateBtn(card.transform, "SaveBtn", "💾 保存", new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(115f, 48f),
                    new Color(0.22f, 0.46f, 0.28f, 1f), 16, () => { _saveMgr?.SaveToSlot(slotIdx); RefreshSlots(); }, new Vector2(0.5f, 0.5f));

                _loadButtons[i] = CreateBtn(card.transform, "LoadBtn", "📂 读取", new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(115f, 48f),
                    new Color(0.22f, 0.36f, 0.58f, 1f), 16, () => _saveMgr?.LoadFromSlot(slotIdx), new Vector2(0.5f, 0.5f));
            }

            // Footer Actions
            _resumeBtn = CreateBtn(panel.transform, "ResumeBtn", "▶ 返回游戏", new Vector2(0.5f, 0f), new Vector2(-120f, 48f), new Vector2(210f, 46f),
                new Color(0.20f, 0.45f, 0.32f, 1f), 18, () => SetOpen(false), new Vector2(0.5f, 0.5f)).gameObject;

            CreateBtn(panel.transform, "QuitBtn", "✕ 退出游戏", new Vector2(0.5f, 0f), new Vector2(120f, 48f), new Vector2(210f, 46f),
                new Color(0.38f, 0.14f, 0.18f, 1f), 18, () => Application.Quit(), new Vector2(0.5f, 0.5f));

            _menuRoot.SetActive(false);
        }

        private static Button CreateBtn(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, int fontSize, Action onClick, Vector2? pivot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.AddComponent<Image>().color = bg;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = UiFontProvider.CreateText(go.transform, "Text", label, fontSize, Color.white, TextAnchor.MiddleCenter);
            var tRt = txt.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;
            return btn;
        }
    }
}
