using UnityEngine;
using UnityEngine.UI;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Combat;
using GothicRunner.Progression;
using GothicRunner.Audio;

namespace GothicRunner.UI
{
    public class GameHudUI : MonoBehaviour
    {
        [Header("Assets")]
        public Sprite uiBarFrameSprite;

        private Image _hpFill;
        private Image _hpTrailFill;
        private float _hpTargetRatio = 1f;
        private float _hpTrailRatio = 1f;
        private Text _hpText;

        private Image _expFill;
        private Text _levelText;
        private Text _statsStripText;

        private readonly Image[] _gearBorders = new Image[3];
        private readonly Image[] _gearIcons = new Image[3];
        private readonly Text[] _gearNames = new Text[3];
        private readonly Text[] _gearStats = new Text[3];

        private Text _potionBtnText;
        private Text _invBadgeText;
        private Text _bgmBtnText;

        private Text _questMainText;
        private Text _questBranch1Text;
        private Text _questBranch2Text;

        private GameObject _bossBarRoot;
        private Image _bossHpFill;
        private Image _bossHpTrail;
        private float _bossTargetRatio = 1f;
        private float _bossTrailRatio = 1f;
        private Text _bossTitleText;
        private Text _bossHpText;

        private GameObject _bannerRoot;
        private Text _bannerText;
        private float _bannerTimer;
        private GameObject _comboRoot;
        private Text _comboText;
        private Text _heavyCdHudText;
        private GameObject _controlsFooterGo;

        private PlayerProgression _progression;
        private PlayerCombat _combat;
        private InventoryEquipmentManager _inventory;
        private MobileTouchControlsUI _touchUi;
        private InventoryWindowUI _invUi;
        private StartAndSaveMenuUI _saveMenuUi;
        private AudioManager _audioMgr;

        public void BuildHud(Sprite barFrame)
        {
            uiBarFrameSprite = barFrame;
            BuildTopLeftPanel();
            BuildTopRightQuestPanel();
            BuildTopUtilityBar();
            BuildTopCenterBossBar();
            BuildCenterBanner();
            BuildComboBadge();
            BuildBottomControlsHint();
        }

        private void Awake()
        {
            FloatingDamagePopup.EnsureListenerOn(gameObject);
            if (_hpFill == null)
                BuildHud(uiBarFrameSprite);
        }

        private void Start()
        {
            _touchUi = GetComponent<MobileTouchControlsUI>();
            _invUi = GetComponent<InventoryWindowUI>();
            _saveMenuUi = GetComponent<StartAndSaveMenuUI>();
            _audioMgr = FindFirstObjectByType<AudioManager>();

            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                _progression = p.GetComponent<PlayerProgression>();
                _combat = p.GetComponent<PlayerCombat>();
                _inventory = p.GetComponent<InventoryEquipmentManager>();
                RefreshStatsStrip();
                RefreshQuickSlots();
            }
            RefreshBgmLabel();
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerHealthChanged += HandleHpChanged;
            GameEvents.OnExpGained += HandleExpChanged;
            GameEvents.OnLevelUp += HandleLevelUp;
            GameEvents.OnStatsChanged += HandleStatsChanged;
            GameEvents.OnEquipmentChanged += RefreshQuickSlots;
            GameEvents.OnInventoryChanged += RefreshQuickSlots;
            GameEvents.OnQuestUpdated += HandleQuestUpdated;
            GameEvents.OnBannerMessage += ShowBanner;
            GameEvents.OnBossEncounterStarted += HandleBossStart;
            GameEvents.OnBossHealthChanged += HandleBossHp;
            GameEvents.OnBossDefeated += HandleBossDefeated;
            GameEvents.OnBossEncounterReset += HandleBossDefeated;
            GameEvents.OnComboChanged += HandleComboChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerHealthChanged -= HandleHpChanged;
            GameEvents.OnExpGained -= HandleExpChanged;
            GameEvents.OnLevelUp -= HandleLevelUp;
            GameEvents.OnStatsChanged -= HandleStatsChanged;
            GameEvents.OnEquipmentChanged -= RefreshQuickSlots;
            GameEvents.OnInventoryChanged -= RefreshQuickSlots;
            GameEvents.OnQuestUpdated -= HandleQuestUpdated;
            GameEvents.OnBannerMessage -= ShowBanner;
            GameEvents.OnBossEncounterStarted -= HandleBossStart;
            GameEvents.OnBossHealthChanged -= HandleBossHp;
            GameEvents.OnBossDefeated -= HandleBossDefeated;
            GameEvents.OnBossEncounterReset -= HandleBossDefeated;
            GameEvents.OnComboChanged -= HandleComboChanged;
        }

        private void HandleComboChanged(int combo, string rank)
        {
            if (_comboRoot == null || _comboText == null) return;
            _comboRoot.SetActive(combo >= 1);
            if (combo >= 1)
                _comboText.text = $"{combo} 连击 · {rank}";
        }

        private void BuildComboBadge()
        {
            var panel = CreateGothicPanel("ComboBadge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -210f), new Vector2(315f, 40f), new Color(0.18f, 0.05f, 0.09f, 0.92f));
            _comboRoot = panel.gameObject;
            _comboText = UiFontProvider.CreateText(panel, "ComboTxt", "", 15, new Color(1f, 0.86f, 0.34f), TextAnchor.MiddleCenter);
            _comboText.fontStyle = FontStyle.Bold;
            var rt = _comboText.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            _comboRoot.SetActive(false);

            var heavyPanel = CreateGothicPanel("HeavyCdBadge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -256f), new Vector2(215f, 30f), new Color(0.08f, 0.07f, 0.14f, 0.88f));
            _heavyCdHudText = UiFontProvider.CreateText(heavyPanel, "HeavyCdTxt", "重击：蓄力就绪", 13, new Color(0.75f, 0.95f, 0.82f), TextAnchor.MiddleCenter);
            _heavyCdHudText.fontStyle = FontStyle.Bold;
            var hrt = _heavyCdHudText.GetComponent<RectTransform>();
            hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one;
            hrt.offsetMin = Vector2.zero; hrt.offsetMax = Vector2.zero;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= dt;
                if (_bannerTimer <= 0f && _bannerRoot != null)
                    _bannerRoot.SetActive(false);
            }

            if (_hpTrailFill != null)
            {
                if (_hpTrailRatio > _hpTargetRatio)
                    _hpTrailRatio = Mathf.MoveTowards(_hpTrailRatio, _hpTargetRatio, dt * 0.65f);
                else
                    _hpTrailRatio = _hpTargetRatio;
                _hpTrailFill.fillAmount = _hpTrailRatio;
            }

            if (_bossHpTrail != null && _bossBarRoot != null && _bossBarRoot.activeSelf)
            {
                if (_bossTrailRatio > _bossTargetRatio)
                    _bossTrailRatio = Mathf.MoveTowards(_bossTrailRatio, _bossTargetRatio, dt * 0.55f);
                else
                    _bossTrailRatio = _bossTargetRatio;
                _bossHpTrail.fillAmount = _bossTrailRatio;
            }

            if (_controlsFooterGo != null && _touchUi != null)
            {
                bool showFooter = !_touchUi.IsVisible;
                if (_controlsFooterGo.activeSelf != showFooter)
                    _controlsFooterGo.SetActive(showFooter);
            }

            if (_heavyCdHudText != null && _combat != null)
            {
                if (_combat.HeavyCooldownRemaining > 0.05f)
                {
                    _heavyCdHudText.text = $"重击冷却：{_combat.HeavyCooldownRemaining:0.1}s";
                    _heavyCdHudText.color = new Color(0.72f, 0.74f, 0.80f);
                }
                else if (VirtualInput.AttackChargeProgress > 0.02f)
                {
                    _heavyCdHudText.text = $"重击蓄力：{Mathf.RoundToInt(VirtualInput.AttackChargeProgress * 100)}%";
                    _heavyCdHudText.color = new Color(1f, 0.78f, 0.25f);
                }
                else
                {
                    _heavyCdHudText.text = "重击：长按蓄力就绪";
                    _heavyCdHudText.color = new Color(0.75f, 0.95f, 0.82f);
                }
            }
        }

        private void HandleHpChanged(int cur, int max)
        {
            _hpTargetRatio = Mathf.Clamp01((float)cur / Mathf.Max(1, max));
            if (_hpFill != null) _hpFill.fillAmount = _hpTargetRatio;
            if (_hpText != null) _hpText.text = $"HP  {cur} / {max}";
        }

        private void HandleExpChanged(int cur, int next, int lv)
        {
            if (_expFill != null) _expFill.fillAmount = Mathf.Clamp01((float)cur / Mathf.Max(1, next));
            RefreshLevelText(cur, next, lv);
        }

        private void HandleLevelUp(int lv, int sp)
        {
            if (_progression != null)
                RefreshLevelText(_progression.CurrentExp, _progression.ExpToNextLevel, lv);
            RefreshSkillBadge();
        }

        private void RefreshLevelText(int cur, int next, int lv)
        {
            if (_levelText == null) return;
            int sp = _progression != null ? _progression.SkillPoints : 0;
            _levelText.text = sp > 0
                ? $"Lv.{lv}   EXP {cur}/{next}   [有 {sp} 技能点!]"
                : $"Lv.{lv}   EXP {cur}/{next}";
            _levelText.color = sp > 0 ? new Color(1f, 0.86f, 0.36f) : new Color(0.84f, 0.92f, 1f);
            RefreshSkillBadge();
        }

        private void RefreshSkillBadge()
        {
            if (_invBadgeText == null) return;
            int sp = _progression != null ? _progression.SkillPoints : 0;
            _invBadgeText.text = sp > 0 ? $"背包/加点 ({sp})" : "背包/加点";
            _invBadgeText.color = sp > 0 ? new Color(1f, 0.88f, 0.36f) : Color.white;
        }

        private void HandleStatsChanged(RuntimeStats s)
        {
            RefreshStatsStrip();
            if (_progression != null)
                RefreshLevelText(_progression.CurrentExp, _progression.ExpToNextLevel, _progression.Level);
        }

        private void RefreshStatsStrip()
        {
            if (_statsStripText == null || _progression == null) return;
            var s = _progression.Stats;
            string ls = s.lifestealOnHit > 0 ? $"  吸血{s.lifestealOnHit}" : "";
            _statsStripText.text = $"攻 {s.attack}   防 {s.defense}   暴 {Mathf.RoundToInt(s.critChance * 100)}%   速 {s.moveSpeed:0.1}{ls}";
        }

        private void RefreshQuickSlots()
        {
            if (_inventory == null) return;
            UpdateGearCard(0, "武器", _inventory.GetEquipped(EquipSlot.Weapon));
            UpdateGearCard(1, "防具", _inventory.GetEquipped(EquipSlot.Armor));
            UpdateGearCard(2, "饰品", _inventory.GetEquipped(EquipSlot.Accessory));

            if (_potionBtnText != null)
                _potionBtnText.text = $"药水 x{_inventory.GetPotionCount()}";
        }

        private void UpdateGearCard(int idx, string slotName, EquipmentItemSO item)
        {
            if (_gearIcons[idx] != null)
            {
                _gearIcons[idx].sprite = item != null ? item.icon : null;
                _gearIcons[idx].enabled = item != null && item.icon != null;
            }
            if (_gearBorders[idx] != null)
            {
                _gearBorders[idx].color = item != null ? item.GetRarityColor() : new Color(0.28f, 0.26f, 0.34f, 0.85f);
            }
            if (_gearNames[idx] != null)
            {
                _gearNames[idx].text = item != null ? item.itemName : $"{slotName}: 未装备";
                _gearNames[idx].color = item != null ? item.GetRarityColor() : new Color(0.60f, 0.62f, 0.68f);
            }
            if (_gearStats[idx] != null)
            {
                _gearStats[idx].text = item != null ? item.GetCompactStatsText() : "点击背包装备";
                _gearStats[idx].color = item != null ? new Color(0.92f, 0.94f, 0.98f) : new Color(0.48f, 0.50f, 0.56f);
            }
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
            _bossTargetRatio = 1f;
            _bossTrailRatio = 1f;
            if (_bossHpFill != null) _bossHpFill.fillAmount = 1f;
            if (_bossHpTrail != null) _bossHpTrail.fillAmount = 1f;
            if (_bossHpText != null) _bossHpText.text = $"{maxHp} / {maxHp}";
        }

        private void HandleBossHp(int cur, int max, bool phase2)
        {
            _bossTargetRatio = Mathf.Clamp01((float)cur / Mathf.Max(1, max));
            if (_bossHpFill != null)
            {
                _bossHpFill.fillAmount = _bossTargetRatio;
                _bossHpFill.color = phase2 ? new Color(1f, 0.25f, 0.12f, 1f) : new Color(0.86f, 0.14f, 0.22f, 1f);
            }
            if (_bossHpText != null)
                _bossHpText.text = $"{cur} / {max}";
        }

        private void HandleBossDefeated()
        {
            if (_bossBarRoot != null) _bossBarRoot.SetActive(false);
        }

        private void RefreshBgmLabel()
        {
            if (_bgmBtnText == null) return;
            bool muted = _audioMgr != null && _audioMgr.IsMuted;
            _bgmBtnText.text = muted ? "音乐: 关" : "音乐: 开";
            _bgmBtnText.color = muted ? new Color(0.68f, 0.68f, 0.72f) : new Color(0.75f, 0.96f, 0.78f);
        }

        private void BuildTopLeftPanel()
        {
            var panel = CreateGothicPanel("TopLeftHUD", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(468f, 184f), new Color(0.06f, 0.05f, 0.10f, 0.90f));

            // Prominent Unobstructed Player HP Bar
            var hpBg = new GameObject("HpBg");
            hpBg.transform.SetParent(panel, false);
            var hpBgRt = hpBg.AddComponent<RectTransform>();
            hpBgRt.anchorMin = new Vector2(0f, 1f);
            hpBgRt.anchorMax = new Vector2(0f, 1f);
            hpBgRt.pivot = new Vector2(0f, 1f);
            hpBgRt.anchoredPosition = new Vector2(14f, -12f);
            hpBgRt.sizeDelta = new Vector2(440f, 34f);
            hpBg.AddComponent<Image>().color = new Color(0.11f, 0.04f, 0.06f, 0.98f);

            // Delayed Damage Trail
            var trailGo = new GameObject("HpTrail");
            trailGo.transform.SetParent(hpBg.transform, false);
            var trRt = trailGo.AddComponent<RectTransform>();
            trRt.anchorMin = Vector2.zero; trRt.anchorMax = Vector2.one;
            trRt.offsetMin = new Vector2(4f, 4f); trRt.offsetMax = new Vector2(-4f, -4f);
            _hpTrailFill = trailGo.AddComponent<Image>();
            _hpTrailFill.sprite = GothicUiTheme.GetSolidWhiteSprite();
            _hpTrailFill.color = new Color(1f, 0.85f, 0.45f, 0.95f);
            _hpTrailFill.type = Image.Type.Filled;
            _hpTrailFill.fillMethod = Image.FillMethod.Horizontal;

            // Main Vivid Crimson Fill
            var hpFillGo = new GameObject("HpFill");
            hpFillGo.transform.SetParent(hpBg.transform, false);
            var hpFRt = hpFillGo.AddComponent<RectTransform>();
            hpFRt.anchorMin = Vector2.zero; hpFRt.anchorMax = Vector2.one;
            hpFRt.offsetMin = new Vector2(4f, 4f); hpFRt.offsetMax = new Vector2(-4f, -4f);
            _hpFill = hpFillGo.AddComponent<Image>();
            _hpFill.sprite = GothicUiTheme.GetSolidWhiteSprite();
            _hpFill.color = new Color(0.92f, 0.14f, 0.22f, 1f);
            _hpFill.type = Image.Type.Filled;
            _hpFill.fillMethod = Image.FillMethod.Horizontal;

            // Subtle top gloss strip
            var glossGo = new GameObject("Gloss");
            glossGo.transform.SetParent(hpBg.transform, false);
            var gRt = glossGo.AddComponent<RectTransform>();
            gRt.anchorMin = new Vector2(0f, 0.60f); gRt.anchorMax = new Vector2(1f, 1f);
            gRt.offsetMin = new Vector2(4f, 0f); gRt.offsetMax = new Vector2(-4f, -4f);
            glossGo.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.16f);

            // Clean Gold Rim Frame with transparent center
            var frameGo = new GameObject("BarFrame");
            frameGo.transform.SetParent(hpBg.transform, false);
            var fRt = frameGo.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero; fRt.offsetMax = Vector2.zero;
            var fImg = frameGo.AddComponent<Image>();
            fImg.sprite = GothicUiTheme.GetBarFrameSprite();
            fImg.type = Image.Type.Sliced;

            _hpText = UiFontProvider.CreateText(hpBg.transform, "HpText", "HP  120 / 120", 17, Color.white, TextAnchor.MiddleCenter);
            _hpText.fontStyle = FontStyle.Bold;
            var htRt = _hpText.GetComponent<RectTransform>();
            htRt.anchorMin = Vector2.zero; htRt.anchorMax = Vector2.one;
            htRt.offsetMin = Vector2.zero; htRt.offsetMax = Vector2.zero;

            // EXP Bar
            var expBg = new GameObject("ExpBg");
            expBg.transform.SetParent(panel, false);
            var expRt = expBg.AddComponent<RectTransform>();
            expRt.anchorMin = new Vector2(0f, 1f); expRt.anchorMax = new Vector2(0f, 1f);
            expRt.pivot = new Vector2(0f, 1f);
            expRt.anchoredPosition = new Vector2(14f, -52f);
            expRt.sizeDelta = new Vector2(440f, 10f);
            expBg.AddComponent<Image>().color = new Color(0.08f, 0.10f, 0.18f, 0.95f);

            var expFillGo = new GameObject("ExpFill");
            expFillGo.transform.SetParent(expBg.transform, false);
            var efRt = expFillGo.AddComponent<RectTransform>();
            efRt.anchorMin = Vector2.zero; efRt.anchorMax = Vector2.one;
            efRt.offsetMin = new Vector2(1f, 1f); efRt.offsetMax = new Vector2(-1f, -1f);
            _expFill = expFillGo.AddComponent<Image>();
            _expFill.sprite = GothicUiTheme.GetSolidWhiteSprite();
            _expFill.color = new Color(0.32f, 0.76f, 1.0f, 1f);
            _expFill.type = Image.Type.Filled;
            _expFill.fillMethod = Image.FillMethod.Horizontal;

            _levelText = UiFontProvider.CreateText(panel, "LevelText", "Lv.1   EXP 0/90", 15, new Color(0.86f, 0.92f, 1f));
            var ltRt = _levelText.GetComponent<RectTransform>();
            ltRt.anchorMin = new Vector2(0f, 1f); ltRt.anchorMax = new Vector2(0f, 1f);
            ltRt.pivot = new Vector2(0f, 1f);
            ltRt.anchoredPosition = new Vector2(14f, -66f);
            ltRt.sizeDelta = new Vector2(440f, 22f);

            // Live Stats Strip
            _statsStripText = UiFontProvider.CreateText(panel, "StatsStrip", "攻 24   防 2   暴 10%   速 7.5", 15, new Color(1f, 0.88f, 0.54f));
            _statsStripText.fontStyle = FontStyle.Bold;
            var ssRt = _statsStripText.GetComponent<RectTransform>();
            ssRt.anchorMin = new Vector2(0f, 1f); ssRt.anchorMax = new Vector2(0f, 1f);
            ssRt.pivot = new Vector2(0f, 1f);
            ssRt.anchoredPosition = new Vector2(14f, -90f);
            ssRt.sizeDelta = new Vector2(440f, 22f);

            // 3 Clickable Equipped Gear Cards (Weapon / Armor / Accessory)
            string[] labels = { "武器", "防具", "饰品" };
            for (int i = 0; i < 3; i++)
                BuildHudGearCard(panel, i, labels[i], new Vector2(14f + i * 148f, -118f));
        }

        private void BuildHudGearCard(Transform parent, int idx, string slotLabel, Vector2 pos)
        {
            var card = new GameObject($"GearCard_{slotLabel}");
            card.transform.SetParent(parent, false);
            var rt = card.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(144f, 54f);

            var borderImg = card.AddComponent<Image>();
            borderImg.color = new Color(0.28f, 0.26f, 0.34f, 0.9f);
            _gearBorders[idx] = borderImg;

            var inner = new GameObject("Inner");
            inner.transform.SetParent(card.transform, false);
            var inRt = inner.AddComponent<RectTransform>();
            inRt.anchorMin = Vector2.zero; inRt.anchorMax = Vector2.one;
            inRt.offsetMin = new Vector2(2f, 2f); inRt.offsetMax = new Vector2(-2f, -2f);
            inner.AddComponent<Image>().color = new Color(0.08f, 0.07f, 0.13f, 0.96f);

            var btn = card.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                if (_saveMenuUi == null || !_saveMenuUi.IsOpen)
                    _invUi?.Toggle(true);
            });

            var icGo = new GameObject("Icon");
            icGo.transform.SetParent(inner.transform, false);
            var icRt = icGo.AddComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0f, 0.5f); icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.pivot = new Vector2(0f, 0.5f); icRt.anchoredPosition = new Vector2(5f, 0f);
            icRt.sizeDelta = new Vector2(34f, 34f);
            var icImg = icGo.AddComponent<Image>();
            icImg.preserveAspect = true;
            _gearIcons[idx] = icImg;

            var nameTxt = UiFontProvider.CreateText(inner.transform, "Name", $"{slotLabel}: 未装备", 12, Color.white);
            var nRt = nameTxt.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0f, 1f); nRt.anchorMax = new Vector2(1f, 1f);
            nRt.pivot = new Vector2(0f, 1f); nRt.anchoredPosition = new Vector2(42f, -4f);
            nRt.sizeDelta = new Vector2(-46f, 20f);
            _gearNames[idx] = nameTxt;

            var statTxt = UiFontProvider.CreateText(inner.transform, "Stats", "", 11, new Color(0.92f, 0.94f, 0.98f));
            var stRt = statTxt.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 0f); stRt.anchorMax = new Vector2(1f, 0f);
            stRt.pivot = new Vector2(0f, 0f); stRt.anchoredPosition = new Vector2(42f, 4f);
            stRt.sizeDelta = new Vector2(-46f, 22f);
            _gearStats[idx] = statTxt;
        }

        private void BuildTopRightQuestPanel()
        {
            var panel = CreateGothicPanel("QuestTracker", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(356f, 124f), new Color(0.06f, 0.05f, 0.10f, 0.88f));

            var title = UiFontProvider.CreateText(panel, "Title", "任务追踪", 15, new Color(1f, 0.84f, 0.40f));
            title.fontStyle = FontStyle.Bold;
            var tRt = title.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f); tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f); tRt.anchoredPosition = new Vector2(0f, -8f);
            tRt.sizeDelta = new Vector2(-22f, 24f);

            _questMainText = UiFontProvider.CreateText(panel, "MainQ", "[ ] 前往大教堂祭坛击败断罪骑士", 13, Color.white);
            PositionLine(_questMainText, -36f);

            _questBranch1Text = UiFontProvider.CreateText(panel, "Branch1", "[ ] 支线：蹬墙跳登钟楼解救学者", 13, new Color(0.65f, 0.88f, 1f));
            PositionLine(_questBranch1Text, -62f);

            _questBranch2Text = UiFontProvider.CreateText(panel, "Branch2", "[ ] 支线：搜寻钟楼隐秘宝箱", 13, new Color(0.85f, 0.75f, 1f));
            PositionLine(_questBranch2Text, -88f);
        }

        private void BuildTopUtilityBar()
        {
            // Clean pill bar aligned left of QuestTracker (never overlapping HUD or touch controls)
            var bar = new GameObject("TopUtilityBar");
            bar.transform.SetParent(transform, false);
            var bRt = bar.AddComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 1f); bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(1f, 1f);
            bRt.anchoredPosition = new Vector2(-386f, -18f);
            bRt.sizeDelta = new Vector2(540f, 44f);

            _potionBtnText = CreateUtilityPill(bar.transform, "PotionBtn", "药水 x2", new Vector2(-416f, 0f), new Vector2(120f, 44f),
                new Color(0.42f, 0.11f, 0.16f, 0.94f), () => _inventory?.UseQuickPotion());

            _invBadgeText = CreateUtilityPill(bar.transform, "InventoryBtn", "背包/加点", new Vector2(-276f, 0f), new Vector2(134f, 44f),
                new Color(0.18f, 0.14f, 0.28f, 0.94f), () =>
                {
                    if (_saveMenuUi != null && _saveMenuUi.IsOpen) _saveMenuUi.SetOpen(false);
                    _invUi?.Toggle();
                });

            CreateUtilityPill(bar.transform, "SaveMenuBtn", "菜单/存档", new Vector2(-134f, 0f), new Vector2(136f, 44f),
                new Color(0.14f, 0.15f, 0.24f, 0.94f), () =>
                {
                    if (_saveMenuUi != null) _saveMenuUi.SetOpen(!_saveMenuUi.IsOpen);
                });

            _bgmBtnText = CreateUtilityPill(bar.transform, "BgmBtn", "音乐: 开", new Vector2(0f, 0f), new Vector2(128f, 44f),
                new Color(0.12f, 0.18f, 0.16f, 0.94f), () =>
                {
                    _audioMgr?.ToggleMute();
                    RefreshBgmLabel();
                });
        }

        private Text CreateUtilityPill(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f); rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.sprite = GothicUiTheme.GetPanelSprite();
            img.type = Image.Type.Sliced;
            img.color = bg;

            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);

            var txt = UiFontProvider.CreateText(go.transform, "Txt", label, 15, Color.white, TextAnchor.MiddleCenter);
            txt.fontStyle = FontStyle.Bold;
            var tRt = txt.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(4f, 0f); tRt.offsetMax = new Vector2(-4f, 0f);
            return txt;
        }

        private static void PositionLine(Text t, float y)
        {
            var rt = t.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f); rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(-22f, 24f);
        }

        private void BuildTopCenterBossBar()
        {
            var panel = CreateGothicPanel("BossBarRoot", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(560f, 58f), new Color(0.06f, 0.03f, 0.07f, 0.92f));
            panel.pivot = new Vector2(0.5f, 1f);
            _bossBarRoot = panel.gameObject;

            _bossTitleText = UiFontProvider.CreateText(panel, "BossTitle", "处决者·断罪骑士", 16, new Color(1f, 0.80f, 0.44f), TextAnchor.MiddleCenter);
            _bossTitleText.fontStyle = FontStyle.Bold;
            var btRt = _bossTitleText.GetComponent<RectTransform>();
            btRt.anchorMin = new Vector2(0f, 1f); btRt.anchorMax = new Vector2(1f, 1f);
            btRt.pivot = new Vector2(0.5f, 1f); btRt.anchoredPosition = new Vector2(0f, -4f);
            btRt.sizeDelta = new Vector2(0f, 24f);

            var fillBg = new GameObject("FillBg");
            fillBg.transform.SetParent(panel, false);
            var bgRt = fillBg.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0f); bgRt.anchorMax = new Vector2(1f, 0f);
            bgRt.pivot = new Vector2(0.5f, 0f); bgRt.anchoredPosition = new Vector2(0f, 8f);
            bgRt.sizeDelta = new Vector2(-28f, 22f);
            fillBg.AddComponent<Image>().color = new Color(0.14f, 0.04f, 0.06f, 1f);

            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(fillBg.transform, false);
            var tRt = trailGo.AddComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(2f, 2f); tRt.offsetMax = new Vector2(-2f, -2f);
            _bossHpTrail = trailGo.AddComponent<Image>();
            _bossHpTrail.sprite = GothicUiTheme.GetSolidWhiteSprite();
            _bossHpTrail.color = new Color(1f, 0.86f, 0.50f, 0.95f);
            _bossHpTrail.type = Image.Type.Filled;
            _bossHpTrail.fillMethod = Image.FillMethod.Horizontal;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(fillBg.transform, false);
            var fRt = fillGo.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(2f, 2f); fRt.offsetMax = new Vector2(-2f, -2f);
            _bossHpFill = fillGo.AddComponent<Image>();
            _bossHpFill.sprite = GothicUiTheme.GetSolidWhiteSprite();
            _bossHpFill.color = new Color(0.86f, 0.14f, 0.22f, 1f);
            _bossHpFill.type = Image.Type.Filled;
            _bossHpFill.fillMethod = Image.FillMethod.Horizontal;

            _bossHpText = UiFontProvider.CreateText(fillBg.transform, "BossHpTxt", "", 13, Color.white, TextAnchor.MiddleCenter);
            var bhtRt = _bossHpText.GetComponent<RectTransform>();
            bhtRt.anchorMin = Vector2.zero; bhtRt.anchorMax = Vector2.one;
            bhtRt.offsetMin = Vector2.zero; bhtRt.offsetMax = Vector2.zero;

            _bossBarRoot.SetActive(false);
        }

        private void BuildCenterBanner()
        {
            var panel = CreateGothicPanel("BannerToast", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(600f, 44f), new Color(0.06f, 0.04f, 0.10f, 0.92f));
            panel.pivot = new Vector2(0.5f, 1f);
            _bannerRoot = panel.gameObject;
            _bannerText = UiFontProvider.CreateText(panel, "BannerText", "", 17, new Color(1f, 0.88f, 0.52f), TextAnchor.MiddleCenter);
            var rt = _bannerText.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(12f, 0f); rt.offsetMax = new Vector2(-12f, 0f);
            _bannerRoot.SetActive(false);
        }

        private void BuildBottomControlsHint()
        {
            var txt = UiFontProvider.CreateText(transform, "ControlsFooter",
                "A/D 移动 | Space 跳跃/二段跳/蹬墙跳 | S 下落 | Shift 冲刺 | J/左键 五连轻击·长按蓄力重劈 | L/Q 弹反 | H 喝药 | Tab 背包 | F2 触屏",
                13, new Color(0.82f, 0.84f, 0.90f, 0.92f), TextAnchor.MiddleCenter);
            _controlsFooterGo = txt.gameObject;
            var rt = txt.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(0f, 10f);
            rt.sizeDelta = new Vector2(1240f, 26f);
        }

        private RectTransform CreateGothicPanel(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = GothicUiTheme.GetPanelSprite();
            img.type = Image.Type.Sliced;
            img.color = bg;
            return rt;
        }
    }
}
