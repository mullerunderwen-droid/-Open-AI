using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Combat;

namespace GothicRunner.UI
{
    public enum DialoguePortraitKind
    {
        Hero,
        Oracle,
        OpusBoss,
        OpusMelee,
        OpusRanged,
        Custom
    }

    [Serializable]
    public class StoryDialogueLine
    {
        public string speakerName;
        public string speakerTitle;
        public DialoguePortraitKind portraitKind = DialoguePortraitKind.Oracle;
        public Sprite customPortrait;
        public Color portraitTint = Color.white;
        public Color speakerColor = new Color(1f, 0.85f, 0.45f, 1f);
        [TextArea(2, 4)]
        public string text;
    }

    /// <summary>
    /// Pixel-art Gothic Story Dialogue Box built with Claude Opus Assets (UI_Frames.png + Opus pixel portraits).
    /// Pauses combat cleanly while open, supports typewriter reveal, click/Space/J advance, and Skip.
    /// </summary>
    public class StoryDialogueUI : MonoBehaviour
    {
        [Header("Opus Asset Sprites (Wired by Scene Builder)")]
        public Sprite opusBarFrame;
        public Sprite opusCapLeft;
        public Sprite opusCapRight;
        public Sprite heroPortrait;
        public Sprite oraclePortrait;
        public Sprite opusBossPortrait;
        public Sprite opusMeleePortrait;
        public Sprite opusRangedPortrait;

        [Header("Opening Dialogue (Played Once On Chapter Start)")]
        public string openingDialogueId;
        public List<StoryDialogueLine> openingLines = new List<StoryDialogueLine>();

        private GameObject _root;
        private Image _portraitImg;
        private Text _speakerText;
        private Text _titleText;
        private Text _bodyText;
        private Text _promptText;
        private Image _topTrimImg;
        private Image _botTrimImg;
        private Image _leftCapImg;
        private Image _rightCapImg;

        private PlayerMotor2D _motor;
        private PlayerCombat _combat;
        private StartAndSaveMenuUI _startMenu;
        private InventoryWindowUI _invUi;

        private readonly List<StoryDialogueLine> _activeLines = new List<StoryDialogueLine>();
        private int _lineIndex;
        private float _visibleChars;
        private bool _lineFinished;
        private bool _isOpen;
        private bool _openingPlayed;
        private bool _isBossIntro;
        private Action _onComplete;
        private float _inputLockUntil;

        public bool IsOpen => _isOpen;
        public bool HasOpusFrameSprite => opusBarFrame != null;
        public int TotalDialoguesPlayed { get; private set; }
        public string LastPlayedDialogueId { get; private set; }

        public void ConfigureOpusSprites(
            Sprite barFrame, Sprite capLeft, Sprite capRight,
            Sprite hero, Sprite oracle, Sprite boss, Sprite melee, Sprite ranged)
        {
            opusBarFrame = barFrame;
            opusCapLeft = capLeft;
            opusCapRight = capRight;
            heroPortrait = hero;
            oraclePortrait = oracle;
            opusBossPortrait = boss;
            opusMeleePortrait = melee;
            opusRangedPortrait = ranged;
            ApplyOpusFrameSprites();
        }

        private void Awake()
        {
            BuildUi();
            ApplyOpusFrameSprites();
        }

        private void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                _motor = p.GetComponent<PlayerMotor2D>();
                _combat = p.GetComponent<PlayerCombat>();
            }
            _startMenu = GetComponent<StartAndSaveMenuUI>();
            _invUi = GetComponent<InventoryWindowUI>();
        }

        private void Update()
        {
            // Auto-trigger chapter opening dialogue once the title/start menu has been dismissed
            if (!_openingPlayed && !_isOpen && openingLines != null && openingLines.Count > 0)
            {
                if (_startMenu == null || !_startMenu.IsOpen)
                {
                    _openingPlayed = true;
                    PlayDialogue(openingDialogueId, openingLines, false, null);
                    return;
                }
            }

            if (!_isOpen) return;

            var cur = _activeLines[_lineIndex];
            if (!_lineFinished)
            {
                _visibleChars += Time.unscaledDeltaTime * 52f;
                int count = Mathf.Clamp(Mathf.FloorToInt(_visibleChars), 0, cur.text.Length);
                _bodyText.text = cur.text.Substring(0, count);
                if (count >= cur.text.Length)
                {
                    _lineFinished = true;
                    UpdatePromptText();
                }
            }
            else if (_promptText != null)
            {
                float pulse = 0.62f + 0.38f * Mathf.Sin(Time.unscaledTime * 5.2f);
                var c = _promptText.color;
                _promptText.color = new Color(c.r, c.g, c.b, pulse);
            }

            if (Time.unscaledTime >= _inputLockUntil)
            {
                bool advanceKey = Input.GetKeyDown(KeyCode.Space) ||
                                  Input.GetKeyDown(KeyCode.Return) ||
                                  Input.GetKeyDown(KeyCode.J) ||
                                  Input.GetKeyDown(KeyCode.E);
                if (advanceKey)
                {
                    AdvanceLine();
                }
                else if (Input.GetKeyDown(KeyCode.Tab))
                {
                    SkipDialogue();
                }
            }
        }

        public void PlayDialogue(string dialogueId, List<StoryDialogueLine> lines, bool isBossIntro, Action onComplete)
        {
            if (lines == null || lines.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            if (_invUi != null && _invUi.IsOpen)
                _invUi.Toggle(false);

            _activeLines.Clear();
            _activeLines.AddRange(lines);
            _lineIndex = 0;
            _isBossIntro = isBossIntro;
            _onComplete = onComplete;
            _isOpen = true;
            _inputLockUntil = Time.unscaledTime + 0.14f;
            LastPlayedDialogueId = string.IsNullOrEmpty(dialogueId) ? "Dialogue" : dialogueId;
            TotalDialoguesPlayed++;

            if (_root != null) _root.SetActive(true);
            Time.timeScale = 0f;
            _motor?.SetModalLock("StoryDialogue", true);
            _combat?.SetModalLock("StoryDialogue", true);

            ShowCurrentLine();
            GameEvents.RaiseSfxRequested(SfxId.ChestOpen);
        }

        public void AdvanceLine()
        {
            if (!_isOpen) return;
            var cur = _activeLines[_lineIndex];
            if (!_lineFinished)
            {
                _visibleChars = cur.text.Length;
                _bodyText.text = cur.text;
                _lineFinished = true;
                UpdatePromptText();
                return;
            }

            _lineIndex++;
            if (_lineIndex >= _activeLines.Count)
            {
                CloseDialogue();
            }
            else
            {
                _inputLockUntil = Time.unscaledTime + 0.08f;
                ShowCurrentLine();
            }
        }

        public void SkipDialogue()
        {
            if (!_isOpen) return;
            CloseDialogue();
        }

        private void CloseDialogue()
        {
            _isOpen = false;
            if (_root != null) _root.SetActive(false);
            _motor?.SetModalLock("StoryDialogue", false);
            _combat?.SetModalLock("StoryDialogue", false);
            if (_startMenu == null || !_startMenu.IsOpen)
                Time.timeScale = 1f;

            var cb = _onComplete;
            _onComplete = null;
            cb?.Invoke();
        }

        private void ShowCurrentLine()
        {
            var line = _activeLines[_lineIndex];
            _visibleChars = 0f;
            _lineFinished = false;

            _speakerText.text = string.IsNullOrEmpty(line.speakerName) ? "无名行者" : $"【{line.speakerName}】";
            _speakerText.color = line.speakerColor;
            _titleText.text = string.IsNullOrEmpty(line.speakerTitle)
                ? $"({(_lineIndex + 1)}/{_activeLines.Count})"
                : $"{line.speakerTitle}   ·   {(_lineIndex + 1)}/{_activeLines.Count}";
            _bodyText.text = "";

            Sprite sp = ResolvePortrait(line);
            _portraitImg.sprite = sp;
            _portraitImg.color = sp != null ? line.portraitTint : Color.clear;
            _portraitImg.enabled = sp != null;

            UpdatePromptText();
        }

        private Sprite ResolvePortrait(StoryDialogueLine line)
        {
            if (line.customPortrait != null) return line.customPortrait;
            return line.portraitKind switch
            {
                DialoguePortraitKind.Hero => heroPortrait,
                DialoguePortraitKind.Oracle => oraclePortrait,
                DialoguePortraitKind.OpusBoss => opusBossPortrait,
                DialoguePortraitKind.OpusMelee => opusMeleePortrait,
                DialoguePortraitKind.OpusRanged => opusRangedPortrait,
                _ => oraclePortrait
            };
        }

        private void UpdatePromptText()
        {
            if (_promptText == null) return;
            bool isLast = _lineIndex >= _activeLines.Count - 1;
            if (!_lineFinished)
                _promptText.text = "点击 / 空格 显示全文";
            else if (isLast && _isBossIntro)
                _promptText.text = "⚔ 点击 / 空格 开始首领决战 ▶";
            else if (isLast)
                _promptText.text = "点击 / 空格 结束对话 ▶";
            else
                _promptText.text = "点击 / 空格 继续 ▶";
            _promptText.color = _isBossIntro && isLast
                ? new Color(1f, 0.42f, 0.34f, 1f)
                : new Color(1f, 0.86f, 0.46f, 1f);
        }

        private void ApplyOpusFrameSprites()
        {
            if (opusBarFrame != null)
            {
                if (_topTrimImg != null) { _topTrimImg.sprite = opusBarFrame; _topTrimImg.type = Image.Type.Sliced; }
                if (_botTrimImg != null) { _botTrimImg.sprite = opusBarFrame; _botTrimImg.type = Image.Type.Sliced; }
            }
            if (opusCapLeft != null && _leftCapImg != null)
            {
                _leftCapImg.sprite = opusCapLeft;
                _leftCapImg.enabled = true;
            }
            if (opusCapRight != null && _rightCapImg != null)
            {
                _rightCapImg.sprite = opusCapRight;
                _rightCapImg.enabled = true;
            }
        }

        private void BuildUi()
        {
            // Fullscreen click-catcher with soft cinematic vignette
            var root = new GameObject("StoryDialogueOverlay");
            root.transform.SetParent(transform, false);
            var rRt = root.AddComponent<RectTransform>();
            rRt.anchorMin = Vector2.zero; rRt.anchorMax = Vector2.one;
            rRt.offsetMin = Vector2.zero; rRt.offsetMax = Vector2.zero;
            var rImg = root.AddComponent<Image>();
            rImg.color = new Color(0.02f, 0.015f, 0.04f, 0.42f);
            var bgBtn = root.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(AdvanceLine);
            _root = root;

            // Main Pixel-Art Gothic Dialogue Box (bottom-center)
            var box = new GameObject("DialogueBox");
            box.transform.SetParent(root.transform, false);
            var bRt = box.AddComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 0f);
            bRt.anchorMax = new Vector2(0.5f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = new Vector2(0f, 30f);
            bRt.sizeDelta = new Vector2(1260f, 252f);
            var boxBg = box.AddComponent<Image>();
            boxBg.sprite = GothicUiTheme.GetPanelSprite();
            boxBg.type = Image.Type.Sliced;
            boxBg.color = new Color(0.055f, 0.045f, 0.095f, 0.96f);

            // Opus UI_Frames.png Ornate Top & Bottom Trim Bars
            var topTrim = new GameObject("OpusTopTrim");
            topTrim.transform.SetParent(box.transform, false);
            var ttRt = topTrim.AddComponent<RectTransform>();
            ttRt.anchorMin = new Vector2(0f, 1f); ttRt.anchorMax = new Vector2(1f, 1f);
            ttRt.pivot = new Vector2(0.5f, 0.5f); ttRt.anchoredPosition = new Vector2(0f, 2f);
            ttRt.sizeDelta = new Vector2(28f, 34f);
            _topTrimImg = topTrim.AddComponent<Image>();
            _topTrimImg.color = new Color(0.95f, 0.86f, 0.72f, 1f);
            _topTrimImg.raycastTarget = false;

            var botTrim = new GameObject("OpusBotTrim");
            botTrim.transform.SetParent(box.transform, false);
            var btRt = botTrim.AddComponent<RectTransform>();
            btRt.anchorMin = new Vector2(0f, 0f); btRt.anchorMax = new Vector2(1f, 0f);
            btRt.pivot = new Vector2(0.5f, 0.5f); btRt.anchoredPosition = new Vector2(0f, -2f);
            btRt.sizeDelta = new Vector2(28f, 34f);
            _botTrimImg = botTrim.AddComponent<Image>();
            _botTrimImg.color = new Color(0.95f, 0.86f, 0.72f, 1f);
            _botTrimImg.raycastTarget = false;

            // Opus Gothic Finial Caps on Left & Right Edges
            var leftCap = new GameObject("OpusCapLeft");
            leftCap.transform.SetParent(box.transform, false);
            var lcRt = leftCap.AddComponent<RectTransform>();
            lcRt.anchorMin = new Vector2(0f, 0.5f); lcRt.anchorMax = new Vector2(0f, 0.5f);
            lcRt.pivot = new Vector2(0.65f, 0.5f); lcRt.anchoredPosition = new Vector2(0f, 0f);
            lcRt.sizeDelta = new Vector2(68f, 44f);
            _leftCapImg = leftCap.AddComponent<Image>();
            _leftCapImg.preserveAspect = true;
            _leftCapImg.color = new Color(0.92f, 0.82f, 0.66f, 0.95f);
            _leftCapImg.raycastTarget = false;
            _leftCapImg.enabled = false;

            var rightCap = new GameObject("OpusCapRight");
            rightCap.transform.SetParent(box.transform, false);
            var rcRt = rightCap.AddComponent<RectTransform>();
            rcRt.anchorMin = new Vector2(1f, 0.5f); rcRt.anchorMax = new Vector2(1f, 0.5f);
            rcRt.pivot = new Vector2(0.35f, 0.5f); rcRt.anchoredPosition = new Vector2(0f, 0f);
            rcRt.sizeDelta = new Vector2(68f, 44f);
            _rightCapImg = rightCap.AddComponent<Image>();
            _rightCapImg.preserveAspect = true;
            _rightCapImg.color = new Color(0.92f, 0.82f, 0.66f, 0.95f);
            _rightCapImg.raycastTarget = false;
            _rightCapImg.enabled = false;

            // Left Pixel Portrait Frame
            var portFrame = new GameObject("PortraitFrame");
            portFrame.transform.SetParent(box.transform, false);
            var pfRt = portFrame.AddComponent<RectTransform>();
            pfRt.anchorMin = new Vector2(0f, 0.5f); pfRt.anchorMax = new Vector2(0f, 0.5f);
            pfRt.pivot = new Vector2(0f, 0.5f); pfRt.anchoredPosition = new Vector2(34f, 0f);
            pfRt.sizeDelta = new Vector2(186f, 186f);
            var pfImg = portFrame.AddComponent<Image>();
            pfImg.sprite = GothicUiTheme.GetPanelSprite();
            pfImg.type = Image.Type.Sliced;
            pfImg.color = new Color(0.11f, 0.09f, 0.17f, 0.98f);
            pfImg.raycastTarget = false;

            var portGo = new GameObject("PortraitImage");
            portGo.transform.SetParent(portFrame.transform, false);
            var pRt = portGo.AddComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f); pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(162f, 162f);
            _portraitImg = portGo.AddComponent<Image>();
            _portraitImg.preserveAspect = true;
            _portraitImg.raycastTarget = false;

            // Speaker Name + Title Row
            _speakerText = UiFontProvider.CreateText(box.transform, "SpeakerName", "【灰烬猎手】", 26, new Color(1f, 0.85f, 0.45f), TextAnchor.MiddleLeft);
            _speakerText.fontStyle = FontStyle.Bold;
            _speakerText.raycastTarget = false;
            var snRt = _speakerText.GetComponent<RectTransform>();
            snRt.anchorMin = new Vector2(0f, 1f); snRt.anchorMax = new Vector2(0f, 1f);
            snRt.pivot = new Vector2(0f, 1f); snRt.anchoredPosition = new Vector2(242f, -26f);
            snRt.sizeDelta = new Vector2(420f, 36f);

            _titleText = UiFontProvider.CreateText(box.transform, "SpeakerTitle", "序幕 · 1/3", 17, new Color(0.75f, 0.72f, 0.86f), TextAnchor.MiddleLeft);
            _titleText.raycastTarget = false;
            var stRt = _titleText.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 1f); stRt.anchorMax = new Vector2(1f, 1f);
            stRt.pivot = new Vector2(0f, 1f); stRt.anchoredPosition = new Vector2(640f, -30f);
            stRt.sizeDelta = new Vector2(-810f, 30f);

            // Pixel Dialogue Body
            _bodyText = UiFontProvider.CreateText(box.transform, "DialogueBody", "", 24, new Color(0.95f, 0.93f, 0.88f), TextAnchor.UpperLeft);
            _bodyText.lineSpacing = 1.28f;
            _bodyText.raycastTarget = false;
            var bdRt = _bodyText.GetComponent<RectTransform>();
            bdRt.anchorMin = new Vector2(0f, 0f); bdRt.anchorMax = new Vector2(1f, 1f);
            bdRt.offsetMin = new Vector2(246f, 52f);
            bdRt.offsetMax = new Vector2(-38f, -72f);

            // Bottom-Right Advance Prompt
            _promptText = UiFontProvider.CreateText(box.transform, "AdvancePrompt", "点击 / 空格 继续 ▶", 18, new Color(1f, 0.86f, 0.46f), TextAnchor.MiddleRight);
            _promptText.fontStyle = FontStyle.Bold;
            _promptText.raycastTarget = false;
            var prRt = _promptText.GetComponent<RectTransform>();
            prRt.anchorMin = new Vector2(1f, 0f); prRt.anchorMax = new Vector2(1f, 0f);
            prRt.pivot = new Vector2(1f, 0f); prRt.anchoredPosition = new Vector2(-34f, 18f);
            prRt.sizeDelta = new Vector2(380f, 30f);

            // Top-Right Skip Button
            var skipGo = new GameObject("SkipDialogueBtn");
            skipGo.transform.SetParent(box.transform, false);
            var skRt = skipGo.AddComponent<RectTransform>();
            skRt.anchorMin = new Vector2(1f, 1f); skRt.anchorMax = new Vector2(1f, 1f);
            skRt.pivot = new Vector2(1f, 1f); skRt.anchoredPosition = new Vector2(-28f, -24f);
            skRt.sizeDelta = new Vector2(126f, 36f);
            var skImg = skipGo.AddComponent<Image>();
            skImg.sprite = GothicUiTheme.GetPanelSprite();
            skImg.type = Image.Type.Sliced;
            skImg.color = new Color(0.24f, 0.14f, 0.22f, 0.94f);
            var skBtn = skipGo.AddComponent<Button>();
            skBtn.onClick.AddListener(SkipDialogue);
            var skTxt = UiFontProvider.CreateText(skipGo.transform, "Text", "跳过 ⏭", 16, new Color(0.95f, 0.88f, 0.78f), TextAnchor.MiddleCenter);
            var sktRt = skTxt.GetComponent<RectTransform>();
            sktRt.anchorMin = Vector2.zero; sktRt.anchorMax = Vector2.one;
            sktRt.offsetMin = Vector2.zero; sktRt.offsetMax = Vector2.zero;

            root.SetActive(false);
        }
    }
}
