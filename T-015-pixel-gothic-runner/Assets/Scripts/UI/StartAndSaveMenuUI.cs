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
            if (Input.GetKeyDown(KeyCode.P) || (Input.GetKeyDown(KeyCode.Escape) && (_invUi == null || !_invUi.IsOpen)))
            {
                if (_gameplayStarted || _isOpen)
                    SetOpen(!_isOpen);
            }
        }

        public void SetOpen(bool open)
        {
            if (open && _invUi != null && _invUi.IsOpen)
                _invUi.Toggle(false);

            _isOpen = open;
            if (_menuRoot != null) _menuRoot.SetActive(open);
            Time.timeScale = open ? 0f : 1f;
            _motor?.SetModalLock("SaveMenu", open);
            _combat?.SetModalLock("SaveMenu", open);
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
            // Modal Backdrop & Gothic Panel (Menu button lives in GameHudUI TopUtilityBar)
            var backdrop = new GameObject("StartAndSaveMenu");
            backdrop.transform.SetParent(transform, false);
            var bdRt = backdrop.AddComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero; bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero; bdRt.offsetMax = Vector2.zero;
            backdrop.AddComponent<Image>().color = new Color(0.02f, 0.02f, 0.05f, 0.80f);
            _menuRoot = backdrop;

            var panel = new GameObject("Panel");
            panel.transform.SetParent(backdrop.transform, false);
            var pRt = panel.AddComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f); pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(920f, 640f);
            var pImg = panel.AddComponent<Image>();
            pImg.sprite = GothicUiTheme.GetPanelSprite();
            pImg.type = Image.Type.Sliced;
            pImg.color = new Color(0.07f, 0.06f, 0.11f, 0.97f);

            string activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            bool isDemo = activeScene == "DemoScene";
            string modeLabel = activeScene switch
            {
                "Chapter2Scene" => "《哥特像素跑酷 · 第二章：猩红钟渊》",
                "Chapter3Scene" => "《哥特像素跑酷 · 第三章：蚀月深渊》",
                "Chapter4Scene" => "《哥特像素跑酷 · 第四章：寒渊古墓》",
                "Chapter5Scene" => "《哥特像素跑酷 · 第五章：灰烬王庭》",
                "DemoScene" => "《哥特像素跑酷 · 经典 Demo》",
                _ => "《哥特像素跑酷 · 第一章：灰烬大教堂》"
            };
            var title = UiFontProvider.CreateText(panel.transform, "Title", modeLabel, 25, new Color(1f, 0.85f, 0.42f), TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            var tRt = title.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f); tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f); tRt.anchoredPosition = new Vector2(0f, -18f);
            tRt.sizeDelta = new Vector2(0f, 40f);

            CreateBtn(panel.transform, "StartNewBtn", "▶ 从头开始（新游戏）", new Vector2(0.5f, 1f), new Vector2(-130f, -76f), new Vector2(240f, 48f),
                new Color(0.56f, 0.16f, 0.20f, 1f), 18, OnClickStartFromBeginning);

            _continueLatestBtn = CreateBtn(panel.transform, "ContinueBtn", "⚡ 继续最近存档", new Vector2(0.5f, 1f), new Vector2(130f, -76f), new Vector2(240f, 48f),
                new Color(0.18f, 0.42f, 0.62f, 1f), 18, OnClickContinueLatest).gameObject;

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
                var cImg = card.AddComponent<Image>();
                cImg.sprite = GothicUiTheme.GetPanelSprite();
                cImg.type = Image.Type.Sliced;
                cImg.color = new Color(0.12f, 0.11f, 0.18f, 0.96f);

                _slotSummaries[i] = UiFontProvider.CreateText(card.transform, "Summary", $"存档位 {i + 1}：空存档", 17, Color.white, TextAnchor.MiddleLeft);
                var sRt = _slotSummaries[i].GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0f, 0f); sRt.anchorMax = new Vector2(0f, 1f);
                sRt.pivot = new Vector2(0f, 0.5f); sRt.anchoredPosition = new Vector2(20f, 0f);
                sRt.sizeDelta = new Vector2(450f, 0f);

                _saveButtons[i] = CreateBtn(card.transform, "SaveBtn", "保存", new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(115f, 48f),
                    new Color(0.22f, 0.46f, 0.28f, 1f), 16, () => { _saveMgr?.SaveToSlot(slotIdx); RefreshSlots(); }, new Vector2(0.5f, 0.5f));

                _loadButtons[i] = CreateBtn(card.transform, "LoadBtn", "读取", new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(115f, 48f),
                    new Color(0.22f, 0.36f, 0.58f, 1f), 16, () => _saveMgr?.LoadFromSlot(slotIdx), new Vector2(0.5f, 0.5f));
            }

            _resumeBtn = CreateBtn(panel.transform, "ResumeBtn", "▶ 返回游戏", new Vector2(0.5f, 0f), new Vector2(-140f, 134f), new Vector2(210f, 40f),
                new Color(0.20f, 0.45f, 0.32f, 1f), 17, () => SetOpen(false), new Vector2(0.5f, 0.5f)).gameObject;

            CreateBtn(panel.transform, "QuitBtn", "✕ 退出游戏", new Vector2(0.5f, 0f), new Vector2(140f, 134f), new Vector2(210f, 40f),
                new Color(0.38f, 0.14f, 0.18f, 1f), 17, () => Application.Quit(), new Vector2(0.5f, 0.5f));

            var chBtns = new (string scene, string label, float x, float y)[]
            {
                ("Chapter1Scene", "第一章 · 大教堂", -280f, 82f),
                ("Chapter2Scene", "第二章 · 钟渊", 0f, 82f),
                ("Chapter3Scene", "第三章 · 蚀月", 280f, 82f),
                ("Chapter4Scene", "第四章 · 寒渊(双分支)", -280f, 34f),
                ("Chapter5Scene", "第五章 · 王庭(终局)", 0f, 34f),
                ("DemoScene", "经典 Demo", 280f, 34f)
            };
            foreach (var cb in chBtns)
            {
                bool current = activeScene == cb.scene;
                var b = CreateBtn(panel.transform, $"Switch_{cb.scene}", current ? $"★ {cb.label}" : cb.label,
                    new Vector2(0.5f, 0f), new Vector2(cb.x, cb.y), new Vector2(256f, 38f),
                    current ? new Color(0.34f, 0.28f, 0.56f, 1f) : new Color(0.18f, 0.20f, 0.34f, 1f),
                    15, () => _saveMgr?.SwitchModeScene(cb.scene), new Vector2(0.5f, 0.5f));
                b.interactable = !current;
            }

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
            var img = go.AddComponent<Image>();
            img.sprite = GothicUiTheme.GetPanelSprite();
            img.type = Image.Type.Sliced;
            img.color = bg;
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
