using UnityEngine;
using UnityEngine.UI;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Combat;
using GothicRunner.Progression;

namespace GothicRunner.UI
{
    public class GameHudUI : MonoBehaviour
    {
        [Header("Assets")]
        public Sprite uiBarFrameSprite;

        private Image _hpFill;
        private Text _hpText;
        private Image _expFill;
        private Text _levelText;
        private Image _weaponIcon;
        private Text _potionCountText;
        private Text _cooldownText;

        private Text _questMainText;
        private Text _questBranch1Text;
        private Text _questBranch2Text;

        private GameObject _bossBarRoot;
        private Image _bossHpFill;
        private Text _bossTitleText;

        private GameObject _bannerRoot;
        private Text _bannerText;
        private float _bannerTimer;
        private GameObject _controlsFooterGo;

        private PlayerMotor2D _playerMotor;
        private PlayerCombat _playerCombat;
        private InventoryEquipmentManager _inventory;
        private MobileTouchControlsUI _touchUi;

        public void BuildHud(Sprite barFrame)
        {
            uiBarFrameSprite = barFrame;
            BuildTopLeftPanel();
            BuildTopRightQuestPanel();
            BuildBottomBossBar();
            BuildCenterBanner();
            BuildBottomControlsHint();
        }

        private void Awake()
        {
            if (_hpFill == null)
                BuildHud(uiBarFrameSprite);
        }

        private void Start()
        {
            _touchUi = GetComponent<MobileTouchControlsUI>();
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                _playerMotor = p.GetComponent<PlayerMotor2D>();
                _playerCombat = p.GetComponent<PlayerCombat>();
                _inventory = p.GetComponent<InventoryEquipmentManager>();
                RefreshQuickSlots();
            }
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerHealthChanged += HandleHpChanged;
            GameEvents.OnExpGained += HandleExpChanged;
            GameEvents.OnLevelUp += HandleLevelUp;
            GameEvents.OnEquipmentChanged += RefreshQuickSlots;
            GameEvents.OnInventoryChanged += RefreshQuickSlots;
            GameEvents.OnQuestUpdated += HandleQuestUpdated;
            GameEvents.OnBannerMessage += ShowBanner;
            GameEvents.OnBossEncounterStarted += HandleBossStart;
            GameEvents.OnBossHealthChanged += HandleBossHp;
            GameEvents.OnBossDefeated += HandleBossDefeated;
            GameEvents.OnBossEncounterReset += HandleBossDefeated;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerHealthChanged -= HandleHpChanged;
            GameEvents.OnExpGained -= HandleExpChanged;
            GameEvents.OnLevelUp -= HandleLevelUp;
            GameEvents.OnEquipmentChanged -= RefreshQuickSlots;
            GameEvents.OnInventoryChanged -= RefreshQuickSlots;
            GameEvents.OnQuestUpdated -= HandleQuestUpdated;
            GameEvents.OnBannerMessage -= ShowBanner;
            GameEvents.OnBossEncounterStarted -= HandleBossStart;
            GameEvents.OnBossHealthChanged -= HandleBossHp;
            GameEvents.OnBossDefeated -= HandleBossDefeated;
            GameEvents.OnBossEncounterReset -= HandleBossDefeated;
        }

        private void Update()
        {
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                if (_bannerTimer <= 0f && _bannerRoot != null)
                    _bannerRoot.SetActive(false);
            }

            if (_controlsFooterGo != null && _touchUi != null)
            {
                bool showFooter = !_touchUi.IsVisible;
                if (_controlsFooterGo.activeSelf != showFooter)
                    _controlsFooterGo.SetActive(showFooter);
            }

            if (_cooldownText != null && _playerMotor != null && _playerCombat != null)
            {
                string dash = _playerMotor.DashCooldownRemaining <= 0.01f ? "就绪" : $"{_playerMotor.DashCooldownRemaining:0.1}s";
                string parry = _playerCombat.ParryCooldownRemaining <= 0.01f ? "就绪" : $"{_playerCombat.ParryCooldownRemaining:0.1}s";
                _cooldownText.text = $"冲刺[Shift]: {dash}   弹反[L/Q]: {parry}";
            }
        }

        private void HandleHpChanged(int cur, int max)
        {
            if (_hpFill != null) _hpFill.fillAmount = Mathf.Clamp01((float)cur / Mathf.Max(1, max));
            if (_hpText != null) _hpText.text = $"HP {cur} / {max}";
        }

        private void HandleExpChanged(int cur, int next, int lv)
        {
            if (_expFill != null) _expFill.fillAmount = Mathf.Clamp01((float)cur / Mathf.Max(1, next));
            if (_levelText != null) _levelText.text = $"Lv.{lv}  EXP {cur}/{next}";
        }

        private void HandleLevelUp(int lv, int sp)
        {
            if (_levelText != null) _levelText.text = $"Lv.{lv}  (技能点: {sp} 按Tab分配)";
        }

        private void RefreshQuickSlots()
        {
            if (_inventory == null) return;
            var w = _inventory.GetEquipped(EquipSlot.Weapon);
            if (_weaponIcon != null)
            {
                _weaponIcon.sprite = w != null ? w.icon : null;
                _weaponIcon.enabled = w != null && w.icon != null;
            }
            if (_potionCountText != null)
                _potionCountText.text = $"药水[H]: {_inventory.GetPotionCount()}";
        }

        private void HandleQuestUpdated(QuestStateSnapshot q)
        {
            if (_questMainText != null) _questMainText.text = q.mainObjectiveText;
            if (_questBranch1Text != null) _questBranch1Text.text = q.branch1Text;
            if (_questBranch2Text != null) _questBranch2Text.text = q.branch2Text;
        }

        private void ShowBanner(string msg)
        {
            if (_bannerRoot == null || _bannerText == null) return;
            _bannerText.text = msg;
            _bannerRoot.SetActive(true);
            _bannerTimer = 2.8f;
        }

        private void HandleBossStart(string title, int maxHp)
        {
            if (_bossBarRoot != null) _bossBarRoot.SetActive(true);
            if (_bossTitleText != null) _bossTitleText.text = title;
            if (_bossHpFill != null) _bossHpFill.fillAmount = 1f;
        }

        private void HandleBossHp(int cur, int max, bool phase2)
        {
            if (_bossHpFill != null)
            {
                _bossHpFill.fillAmount = Mathf.Clamp01((float)cur / Mathf.Max(1, max));
                _bossHpFill.color = phase2 ? new Color(1f, 0.25f, 0.12f, 1f) : new Color(0.78f, 0.12f, 0.2f, 1f);
            }
        }

        private void HandleBossDefeated()
        {
            if (_bossBarRoot != null) _bossBarRoot.SetActive(false);
        }

        private void BuildTopLeftPanel()
        {
            var panel = CreatePanel("TopLeftHUD", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(360f, 145f), new Color(0.05f, 0.04f, 0.08f, 0.72f));

            // HP Bar with 9-sliced Gothic Frame
            var hpBg = new GameObject("HpBg");
            hpBg.transform.SetParent(panel, false);
            var hpBgRt = hpBg.AddComponent<RectTransform>();
            hpBgRt.anchorMin = new Vector2(0f, 1f);
            hpBgRt.anchorMax = new Vector2(0f, 1f);
            hpBgRt.pivot = new Vector2(0f, 1f);
            hpBgRt.anchoredPosition = new Vector2(14f, -14f);
            hpBgRt.sizeDelta = new Vector2(280f, 38f);
            hpBg.AddComponent<Image>().color = new Color(0.12f, 0.06f, 0.08f, 0.9f);

            var hpFillGo = new GameObject("HpFill");
            hpFillGo.transform.SetParent(hpBg.transform, false);
            var hpFRt = hpFillGo.AddComponent<RectTransform>();
            hpFRt.anchorMin = Vector2.zero; hpFRt.anchorMax = Vector2.one;
            hpFRt.offsetMin = new Vector2(24f, 8f); hpFRt.offsetMax = new Vector2(-24f, -8f);
            _hpFill = hpFillGo.AddComponent<Image>();
            _hpFill.color = new Color(0.80f, 0.16f, 0.20f, 1f);
            _hpFill.type = Image.Type.Filled;
            _hpFill.fillMethod = Image.FillMethod.Horizontal;

            if (uiBarFrameSprite != null)
            {
                var frameGo = new GameObject("GothicFrame");
                frameGo.transform.SetParent(hpBg.transform, false);
                var fRt = frameGo.AddComponent<RectTransform>();
                fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
                fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
                var fImg = frameGo.AddComponent<Image>();
                fImg.sprite = uiBarFrameSprite;
                fImg.type = Image.Type.Sliced;
            }

            _hpText = UiFontProvider.CreateText(hpBg.transform, "HpText", "HP 120 / 120", 14, Color.white, TextAnchor.MiddleCenter);
            var htRt = _hpText.GetComponent<RectTransform>();
            htRt.anchorMin = Vector2.zero; htRt.anchorMax = Vector2.one;
            htRt.offsetMin = Vector2.zero; htRt.offsetMax = Vector2.zero;

            // EXP Bar
            var expBg = new GameObject("ExpBg");
            expBg.transform.SetParent(panel, false);
            var expRt = expBg.AddComponent<RectTransform>();
            expRt.anchorMin = new Vector2(0f, 1f); expRt.anchorMax = new Vector2(0f, 1f);
            expRt.pivot = new Vector2(0f, 1f);
            expRt.anchoredPosition = new Vector2(14f, -54f);
            expRt.sizeDelta = new Vector2(260f, 10f);
            expBg.AddComponent<Image>().color = new Color(0.1f, 0.1f, 0.16f, 0.9f);

            var expFillGo = new GameObject("ExpFill");
            expFillGo.transform.SetParent(expBg.transform, false);
            var efRt = expFillGo.AddComponent<RectTransform>();
            efRt.anchorMin = Vector2.zero; efRt.anchorMax = Vector2.one;
            efRt.offsetMin = Vector2.zero; efRt.offsetMax = Vector2.zero;
            _expFill = expFillGo.AddComponent<Image>();
            _expFill.color = new Color(0.32f, 0.68f, 0.96f, 1f);
            _expFill.type = Image.Type.Filled;
            _expFill.fillMethod = Image.FillMethod.Horizontal;

            _levelText = UiFontProvider.CreateText(panel, "LevelText", "Lv.1  EXP 0/90", 14, new Color(0.86f, 0.92f, 1f));
            var ltRt = _levelText.GetComponent<RectTransform>();
            ltRt.anchorMin = new Vector2(0f, 1f); ltRt.anchorMax = new Vector2(0f, 1f);
            ltRt.pivot = new Vector2(0f, 1f);
            ltRt.anchoredPosition = new Vector2(14f, -70f);
            ltRt.sizeDelta = new Vector2(260f, 24f);

            _cooldownText = UiFontProvider.CreateText(panel, "CooldownText", "冲刺[Shift]: 就绪   弹反[L/Q]: 就绪", 13, new Color(0.75f, 0.85f, 0.92f));
            var cdRt = _cooldownText.GetComponent<RectTransform>();
            cdRt.anchorMin = new Vector2(0f, 1f); cdRt.anchorMax = new Vector2(0f, 1f);
            cdRt.pivot = new Vector2(0f, 1f);
            cdRt.anchoredPosition = new Vector2(14f, -96f);
            cdRt.sizeDelta = new Vector2(260f, 22f);

            _potionCountText = UiFontProvider.CreateText(panel, "PotionText", "药水[H]: 2", 14, new Color(1f, 0.65f, 0.65f));
            var ptRt = _potionCountText.GetComponent<RectTransform>();
            ptRt.anchorMin = new Vector2(0f, 1f); ptRt.anchorMax = new Vector2(0f, 1f);
            ptRt.pivot = new Vector2(0f, 1f);
            ptRt.anchoredPosition = new Vector2(14f, -118f);
            ptRt.sizeDelta = new Vector2(200f, 22f);

            // Weapon Slot Box on right of TopLeft panel
            var wBox = new GameObject("WeaponBox");
            wBox.transform.SetParent(panel, false);
            var wbRt = wBox.AddComponent<RectTransform>();
            wbRt.anchorMin = new Vector2(1f, 1f); wbRt.anchorMax = new Vector2(1f, 1f);
            wbRt.pivot = new Vector2(1f, 1f);
            wbRt.anchoredPosition = new Vector2(-14f, -18f);
            wbRt.sizeDelta = new Vector2(60f, 60f);
            wBox.AddComponent<Image>().color = new Color(0.14f, 0.12f, 0.18f, 0.95f);

            var wIconGo = new GameObject("Icon");
            wIconGo.transform.SetParent(wBox.transform, false);
            var wiRt = wIconGo.AddComponent<RectTransform>();
            wiRt.anchorMin = Vector2.zero; wiRt.anchorMax = Vector2.one;
            wiRt.offsetMin = new Vector2(6f, 6f); wiRt.offsetMax = new Vector2(-6f, -6f);
            _weaponIcon = wIconGo.AddComponent<Image>();
            _weaponIcon.preserveAspect = true;
        }

        private void BuildTopRightQuestPanel()
        {
            var panel = CreatePanel("QuestTracker", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(360f, 125f), new Color(0.05f, 0.04f, 0.08f, 0.72f));

            var title = UiFontProvider.CreateText(panel, "Title", "任务追踪 [Tab 背包/加点]", 15, new Color(1f, 0.82f, 0.38f));
            var tRt = title.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f); tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f); tRt.anchoredPosition = new Vector2(0f, -8f);
            tRt.sizeDelta = new Vector2(-20f, 24f);

            _questMainText = UiFontProvider.CreateText(panel, "MainQ", "[ ] 前往大教堂祭坛击败断罪骑士", 13, Color.white);
            PositionLine(_questMainText, -36f);

            _questBranch1Text = UiFontProvider.CreateText(panel, "Branch1", "[ ] 支线：蹬墙跳登钟楼解救学者", 13, new Color(0.65f, 0.88f, 1f));
            PositionLine(_questBranch1Text, -62f);

            _questBranch2Text = UiFontProvider.CreateText(panel, "Branch2", "[ ] 支线：搜寻钟楼隐秘宝箱", 13, new Color(0.85f, 0.75f, 1f));
            PositionLine(_questBranch2Text, -88f);
        }

        private static void PositionLine(Text t, float y)
        {
            var rt = t.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(-20f, 24f);
        }

        private void BuildBottomBossBar()
        {
            var panel = CreatePanel("BossBarRoot", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(560f, 56f), new Color(0.05f, 0.03f, 0.06f, 0.82f));
            _bossBarRoot = panel.gameObject;

            _bossTitleText = UiFontProvider.CreateText(panel, "BossTitle", "处决者·断罪骑士", 16, new Color(1f, 0.75f, 0.45f), TextAnchor.MiddleCenter);
            var btRt = _bossTitleText.GetComponent<RectTransform>();
            btRt.anchorMin = new Vector2(0f, 1f); btRt.anchorMax = new Vector2(1f, 1f);
            btRt.pivot = new Vector2(0.5f, 1f); btRt.anchoredPosition = new Vector2(0f, -4f);
            btRt.sizeDelta = new Vector2(0f, 24f);

            var fillBg = new GameObject("FillBg");
            fillBg.transform.SetParent(panel, false);
            var bgRt = fillBg.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0f); bgRt.anchorMax = new Vector2(1f, 0f);
            bgRt.pivot = new Vector2(0.5f, 0f); bgRt.anchoredPosition = new Vector2(0f, 8f);
            bgRt.sizeDelta = new Vector2(-28f, 18f);
            fillBg.AddComponent<Image>().color = new Color(0.16f, 0.06f, 0.08f, 1f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(fillBg.transform, false);
            var fRt = fillGo.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(2f, 2f); fRt.offsetMax = new Vector2(-2f, -2f);
            _bossHpFill = fillGo.AddComponent<Image>();
            _bossHpFill.color = new Color(0.78f, 0.12f, 0.2f, 1f);
            _bossHpFill.type = Image.Type.Filled;
            _bossHpFill.fillMethod = Image.FillMethod.Horizontal;

            _bossBarRoot.SetActive(false);
        }

        private void BuildCenterBanner()
        {
            var panel = CreatePanel("BannerToast", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(540f, 44f), new Color(0.06f, 0.04f, 0.09f, 0.85f));
            _bannerRoot = panel.gameObject;
            _bannerText = UiFontProvider.CreateText(panel, "BannerText", "", 18, new Color(1f, 0.88f, 0.55f), TextAnchor.MiddleCenter);
            var rt = _bannerText.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(10f, 0f); rt.offsetMax = new Vector2(-10f, 0f);
            _bannerRoot.SetActive(false);
        }

        private void BuildBottomControlsHint()
        {
            var txt = UiFontProvider.CreateText(transform, "ControlsFooter",
                "A/D 移动 | Space 跳跃/二段跳/蹬墙跳 | S 下落平台 | Shift 冲刺 | J/左键 连击 | U/右键 重击/下劈 | L/Q 弹反 | H 喝药 | Tab 背包 | F2 触屏开关",
                13, new Color(0.82f, 0.82f, 0.88f, 0.9f), TextAnchor.MiddleCenter);
            _controlsFooterGo = txt.gameObject;
            var rt = txt.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(0f, 10f);
            rt.sizeDelta = new Vector2(1100f, 26f);
        }

        private RectTransform CreatePanel(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.AddComponent<Image>().color = bg;
            return rt;
        }
    }
}
