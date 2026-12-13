using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Progression;

namespace GothicRunner.Combat
{
    /// <summary>
    /// 5-hit distinct light combo with post-chain ABCD rating, mandatory charged heavy with cooldown,
    /// and enhanced timed parry with ParrySuccess SFX & vulnerability debuff.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor2D), typeof(SpriteSheetAnimator))]
    public class PlayerCombat : MonoBehaviour
    {
        [Header("Sprites")]
        public Sprite[] attack1Frames;
        public Sprite[] attack2Frames;
        public Sprite[] attack3Frames;
        public Sprite[] heavyAttackFrames;

        [Header("Hitbox")]
        [SerializeField] private LayerMask enemyMask;
        [SerializeField] private float attackRange = 1.65f;
        [SerializeField] private Vector2 attackBoxSize = new Vector2(2.25f, 1.75f);

        private PlayerMotor2D _motor;
        private PlayerHealth _health;
        private PlayerProgression _progression;
        private InventoryEquipmentManager _inventory;
        private SpriteSheetAnimator _anim;
        private SpriteRimAndFlash _rim;
        private Rigidbody2D _rb;

        private int _comboCount;
        private int _completedChains;
        private float _comboMomentumTimer;
        private bool _nextHitGuaranteedCrit;
        public int ComboCount => _comboCount;
        public int CompletedComboChains => _completedChains;
        public int CurrentComboStep => _comboStep;
        public string CurrentComboGrade
        {
            get
            {
                if (_completedChains >= 4) return "A";
                if (_completedChains == 3) return "B";
                if (_completedChains == 2) return "C";
                if (_completedChains == 1) return "D";
                return "";
            }
        }

        public const float HeavyHoldThreshold = 0.62f;
        public const float HeavyCooldownDuration = 3.8f;

        private bool _isAttacking;
        private bool _isCurrentSwingHeavy;
        private float _attackWatchdog;
        private int _comboStep;
        private float _comboResetTimer;
        private bool _comboBuffered;
        private bool _isPlunging;
        private bool _step5HitLanded;

        private bool _trackingHold;
        private float _holdTimer;
        private bool _heavyTriggeredThisHold;
        private float _heavyCooldownTimer;
        private float _cdToastCooldown;

        private float _parryActiveTimer;
        private float _parryCooldownTimer;
        private readonly HashSet<Collider2D> _hitThisSwing = new HashSet<Collider2D>();
        private readonly HashSet<string> _modalLocks = new HashSet<string>();
        private bool _legacyInputBlocked;

        private GameObject _chargeBarRoot;
        private Image _chargeBarFill;

        public bool IsAttacking => _isAttacking;
        public bool IsHeavyAttacking => _isAttacking && _isCurrentSwingHeavy;
        public bool IsParrying => _parryActiveTimer > 0f;
        public float ParryCooldownRemaining => Mathf.Max(0f, _parryCooldownTimer);
        public float ParryCooldownRatio => Mathf.Clamp01(_parryCooldownTimer / 0.55f);
        public float HeavyCooldownRemaining => Mathf.Max(0f, _heavyCooldownTimer);
        public float HeavyCooldownRatio => Mathf.Clamp01(_heavyCooldownTimer / HeavyCooldownDuration);

        public bool InputBlocked
        {
            get => _modalLocks.Count > 0 || _legacyInputBlocked;
            set => _legacyInputBlocked = value;
        }

        public void SetModalLock(string source, bool locked)
        {
            if (string.IsNullOrEmpty(source)) return;
            if (locked) _modalLocks.Add(source);
            else _modalLocks.Remove(source);
            if (locked) CancelAttackState();
        }

        public void ClearModalLocks()
        {
            _modalLocks.Clear();
            _legacyInputBlocked = false;
        }

        public void CancelAttackState()
        {
            _isAttacking = false;
            _isCurrentSwingHeavy = false;
            _isPlunging = false;
            _comboBuffered = false;
            _attackWatchdog = 0f;
            _trackingHold = false;
            _heavyTriggeredThisHold = false;
            VirtualInput.AttackChargeProgress = 0f;
            UpdateWorldChargeBar(0f, false);
            if (_motor != null) _motor.SetCombatAnimationActive(false);
        }

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor2D>();
            _health = GetComponent<PlayerHealth>();
            _progression = GetComponent<PlayerProgression>();
            _inventory = GetComponent<InventoryEquipmentManager>();
            _anim = GetComponent<SpriteSheetAnimator>();
            _rim = GetComponent<SpriteRimAndFlash>();
            _rb = GetComponent<Rigidbody2D>();

            if (enemyMask.value == 0)
                enemyMask = LayerMask.GetMask("Enemy", "Projectile");

            CreateWorldChargeBar();
        }

        private void CreateWorldChargeBar()
        {
            _chargeBarRoot = new GameObject("PlayerChargeBar");
            _chargeBarRoot.transform.SetParent(transform, false);
            _chargeBarRoot.transform.localPosition = new Vector3(0f, 2.08f, 0f);
            var canvas = _chargeBarRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingLayerName = "Foreground";
            canvas.sortingOrder = 26;
            var rt = _chargeBarRoot.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1.45f, 0.20f);

            var bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(_chargeBarRoot.transform, false);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.08f, 0.05f, 0.12f, 0.94f);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(_chargeBarRoot.transform, false);
            _chargeBarFill = fillGo.AddComponent<Image>();
            _chargeBarFill.sprite = GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();
            _chargeBarFill.color = new Color(1f, 0.72f, 0.18f, 1f);
            _chargeBarFill.type = Image.Type.Filled;
            _chargeBarFill.fillMethod = Image.FillMethod.Horizontal;
            var fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(0.03f, 0.03f); fRt.offsetMax = new Vector2(-0.03f, -0.03f);

            _chargeBarRoot.SetActive(false);
        }

        private void UpdateWorldChargeBar(float progress, bool visible)
        {
            if (_chargeBarRoot == null) return;
            _chargeBarRoot.SetActive(visible);
            if (!visible) return;
            _chargeBarRoot.transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x), 1f, 1f);
            if (_chargeBarFill != null)
            {
                _chargeBarFill.fillAmount = Mathf.Clamp01(progress);
                _chargeBarFill.color = progress >= 0.85f
                    ? new Color(1f, 0.28f, 0.16f, 1f)
                    : new Color(1f, 0.72f, 0.18f, 1f);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerDashed += HandlePlayerDashed;
        }

        private void OnDisable()
        {
            GameEvents.OnPlayerDashed -= HandlePlayerDashed;
        }

        public void RegisterExternalComboHit() => AddCombo(1);
        public void GrantPerfectCritBuff() { _nextHitGuaranteedCrit = true; _rim?.TriggerTemporaryRim(new Color(1f, 0.88f, 0.25f, 1f), 0.6f); }

        private void HandlePlayerDashed()
        {
            Collider2D[] near = Physics2D.OverlapCircleAll(transform.position + Vector3.up * 0.8f, 2.75f, enemyMask);
            if (near != null && near.Length > 0)
            {
                _motor?.RefundDashCooldown(0.35f);
                _nextHitGuaranteedCrit = true;
                AddCombo(2);
                _rim?.TriggerTemporaryRim(new Color(0.35f, 0.95f, 1f, 1f), 0.45f);
                GameEvents.RaiseHitstopRequested(0.055f);
                GameEvents.RaiseBannerMessage("极限闪避！下击必暴击");
            }
        }

        private void AddCombo(int amount)
        {
            _comboCount += amount;
            _comboMomentumTimer = 5.2f;
            GameEvents.RaiseComboChanged(_comboCount, GetComboRankLabel());
        }

        private void CompleteFiveHitCombo()
        {
            _completedChains++;
            _comboMomentumTimer = 5.8f;
            string grade = CurrentComboGrade;
            if (grade == "A")
                _health?.Heal(4);
            GameEvents.RaiseComboChanged(_comboCount, GetComboRankLabel());
            GameEvents.RaiseBannerMessage($"五连击达成！连击评级：【{grade} 级】");
        }

        public void ResetCombo()
        {
            if (_comboCount == 0 && _completedChains == 0) return;
            _comboCount = 0;
            _completedChains = 0;
            _comboMomentumTimer = 0f;
            GameEvents.RaiseComboChanged(0, "");
        }

        private string GetComboRankLabel()
        {
            if (_completedChains >= 4) return "评级 A · 绝影断罪 (+54%伤)";
            if (_completedChains == 3) return "评级 B · 破阵狂舞 (+38%伤)";
            if (_completedChains == 2) return "评级 C · 疾刃连绵 (+24%伤)";
            if (_completedChains == 1) return "评级 D · 初窥剑势 (+12%伤)";
            return _comboCount > 0 ? $"五连蓄势 ({_comboStep}/5)" : "";
        }

        private float GetComboMultiplier()
        {
            if (_completedChains >= 4) return 1.54f;
            if (_completedChains == 3) return 1.38f;
            if (_completedChains == 2) return 1.24f;
            if (_completedChains == 1) return 1.12f;
            return 1.0f;
        }

        private float GetComboSpeedBonus()
        {
            if (_completedChains >= 4) return 1.22f;
            if (_completedChains == 3) return 1.15f;
            if (_completedChains == 2) return 1.08f;
            return 1.0f;
        }

        private string GetWeaponArchetype()
        {
            var w = _inventory != null ? _inventory.GetEquipped(EquipSlot.Weapon) : null;
            if (w == null) return "Cleaver";
            if (w.itemId.Contains("Katana") || w.itemId.Contains("Dagger")) return "FastBlade";
            if (w.itemId.Contains("Staff") || w.itemId.Contains("Crossbow")) return "ArcaneRanged";
            return "Cleaver";
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_comboMomentumTimer > 0f)
            {
                _comboMomentumTimer -= dt;
                if (_comboMomentumTimer <= 0f) ResetCombo();
            }
            if (_comboResetTimer > 0f)
            {
                _comboResetTimer -= dt;
                if (_comboResetTimer <= 0f)
                    _comboStep = 0;
            }
            if (_parryActiveTimer > 0f) _parryActiveTimer -= dt;
            if (_parryCooldownTimer > 0f) _parryCooldownTimer -= dt;
            if (_heavyCooldownTimer > 0f) _heavyCooldownTimer = Mathf.Max(0f, _heavyCooldownTimer - dt);
            if (_cdToastCooldown > 0f) _cdToastCooldown -= dt;
            VirtualInput.HeavyCooldownProgress = HeavyCooldownRatio;

            if (_isAttacking)
            {
                _attackWatchdog += dt;
                float maxDur = _isPlunging ? 1.6f : 0.62f;
                if (_attackWatchdog > maxDur || (!_isPlunging && _anim != null && !_anim.IsPlaying))
                {
                    CancelAttackState();
                }
            }

            if (_isPlunging)
            {
                _rb.linearVelocity = new Vector2(_rb.linearVelocity.x * 0.5f, -22f);
                PerformOverlapHit(1.25f, true, new Vector2(_motor.FacingDir * 5.8f, 3.8f), attackBoxSize, 0.65f);
                if (_motor.IsGrounded)
                {
                    _isPlunging = false;
                    _isAttacking = false;
                    _isCurrentSwingHeavy = false;
                    _attackWatchdog = 0f;
                    _motor.SetCombatAnimationActive(false);
                    PerformOverlapHit(1.30f, true, new Vector2(_motor.FacingDir * 6.5f, 4.2f), attackBoxSize, 0.65f);
                    GameEvents.RaiseScreenShakeRequested(0.28f);
                    GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                }
                return;
            }

            if (InputBlocked || _motor.IsDashing)
            {
                VirtualInput.AttackChargeProgress = 0f;
                UpdateWorldChargeBar(0f, false);
                return;
            }

            bool allowMouse = IsMouseAttackAllowed();

            if ((Input.GetKeyDown(KeyCode.L) || Input.GetKeyDown(KeyCode.Q) || VirtualInput.ConsumeParryPressed()) && _parryCooldownTimer <= 0f && !_isAttacking)
            {
                StartParry();
                return;
            }

            if (VirtualInput.ConsumeHeavyAttackPressed())
            {
                if (!_isAttacking && _heavyCooldownTimer <= 0f)
                    StartHeavyOrPlunge();
                else if (_heavyCooldownTimer > 0f && _cdToastCooldown <= 0f)
                {
                    _cdToastCooldown = 0.85f;
                    GameEvents.RaiseBannerMessage($"重击冷却中 ({_heavyCooldownTimer:0.1}s)");
                }
                return;
            }

            if (VirtualInput.ConsumeLightAttackPressed())
            {
                if (_isAttacking)
                    _comboBuffered = true;
                else
                    StartLightAttack();
                return;
            }

            // Unified Short-Press Light / Mandatory Long-Hold Charged Heavy (J / Left Mouse / U / Right Mouse / Mobile Attack Medallion)
            bool holdDown = Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.U)
                || (allowMouse && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)))
                || VirtualInput.ConsumeAttackPointerDown();
            bool holdActive = Input.GetKey(KeyCode.J) || Input.GetKey(KeyCode.U)
                || (allowMouse && (Input.GetMouseButton(0) || Input.GetMouseButton(1)))
                || VirtualInput.AttackPointerHeld;
            bool holdUp = Input.GetKeyUp(KeyCode.J) || Input.GetKeyUp(KeyCode.U)
                || (allowMouse && (Input.GetMouseButtonUp(0) || Input.GetMouseButtonUp(1)))
                || VirtualInput.ConsumeAttackPointerUp();

            if (holdDown)
            {
                if (!_motor.IsGrounded && (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || VirtualInput.DownHeld)
                    && !_isAttacking && _heavyCooldownTimer <= 0f)
                {
                    _trackingHold = false;
                    _heavyTriggeredThisHold = true;
                    VirtualInput.AttackChargeProgress = 0f;
                    UpdateWorldChargeBar(0f, false);
                    StartHeavyOrPlunge();
                    return;
                }
                _trackingHold = true;
                _holdTimer = 0f;
                _heavyTriggeredThisHold = false;
                VirtualInput.AttackChargeProgress = 0f;
            }

            if (_trackingHold && holdActive && !holdUp)
            {
                _holdTimer += dt;
                bool canChargeHeavy = _heavyCooldownTimer <= 0f;
                if (canChargeHeavy)
                {
                    float prog = Mathf.Clamp01(_holdTimer / HeavyHoldThreshold);
                    VirtualInput.AttackChargeProgress = prog;
                    bool showBar = _holdTimer > 0.10f;
                    UpdateWorldChargeBar(prog, showBar);
                    if (showBar)
                        _rim?.TriggerTemporaryRim(new Color(1f, 0.72f, 0.18f, 0.7f), 0.08f);

                    if (_holdTimer >= HeavyHoldThreshold && !_heavyTriggeredThisHold)
                    {
                        _heavyTriggeredThisHold = true;
                        _trackingHold = false;
                        VirtualInput.AttackChargeProgress = 0f;
                        UpdateWorldChargeBar(0f, false);
                        _comboBuffered = false;
                        StartHeavyOrPlunge();
                    }
                }
                else
                {
                    VirtualInput.AttackChargeProgress = 0f;
                    UpdateWorldChargeBar(0f, false);
                    if (_holdTimer > 0.22f && _cdToastCooldown <= 0f)
                    {
                        _cdToastCooldown = 0.85f;
                        GameEvents.RaiseBannerMessage($"重击冷却中 ({_heavyCooldownTimer:0.1}s)");
                    }
                }
            }
            else if (_trackingHold && (holdUp || !holdActive))
            {
                _trackingHold = false;
                VirtualInput.AttackChargeProgress = 0f;
                UpdateWorldChargeBar(0f, false);
                if (!_heavyTriggeredThisHold)
                {
                    if (_isAttacking)
                        _comboBuffered = true;
                    else
                        StartLightAttack();
                }
            }
        }

        private static bool IsMouseAttackAllowed()
        {
            if (Application.isMobilePlatform || Input.touchCount > 0)
                return false;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return false;
            return true;
        }

        private void StartParry()
        {
            _parryActiveTimer = 0.25f;
            _parryCooldownTimer = 0.55f;
            _rim?.TriggerTemporaryRim(new Color(1f, 0.85f, 0.28f, 0.95f), 0.25f);
            GameEvents.RaiseSfxRequested(SfxId.SlashLight);
        }

        public bool TryParryIncoming(DamageInfo info)
        {
            if (_parryActiveTimer <= 0f || !info.isParryable)
                return false;

            _parryActiveTimer = 0f;
            _parryCooldownTimer = 0.06f;
            _heavyCooldownTimer = Mathf.Max(0f, _heavyCooldownTimer - 1.5f);
            _motor?.GrantInvulnerability(0.60f);
            _rim?.TriggerTemporaryRim(new Color(1f, 0.92f, 0.35f, 1f), 0.45f);
            AddCombo(5);
            float waveDmg = (_progression != null ? _progression.Stats.attack : 12) * 2.4f;
            PlayerSlashWave.Spawn(transform.position + new Vector3(_motor.FacingDir * 0.8f, 0.9f, 0f),
                new Vector2(_motor.FacingDir, 0f), 15.5f, waveDmg, 0.40f, new Color(1f, 0.90f, 0.30f, 0.95f), gameObject, true, true, new Vector2(1.6f, 1.4f));
            GameEvents.RaiseParrySucceeded(info.attacker);
            GameEvents.RaiseHitstopRequested(0.11f);
            GameEvents.RaiseScreenShakeRequested(0.32f);
            GameEvents.RaiseSfxRequested(SfxId.ParrySuccess);
            GameEvents.RaiseBannerMessage("完美弹反！敌人破防易伤 (+35%伤)");
            return true;
        }

        private Sprite[] BuildComboStepFrames(int step)
        {
            var dash = _motor != null ? _motor.dashFrames : null;
            var jump = _motor != null ? _motor.jumpFrames : null;
            switch (step)
            {
                case 1:
                    return attack1Frames;
                case 2:
                    return attack2Frames;
                case 3:
                    if (dash != null && dash.Length >= 3 && attack1Frames != null && attack1Frames.Length >= 3)
                        return new[] { dash[1], attack1Frames[1], attack1Frames[2], dash[2] };
                    return attack1Frames;
                case 4:
                    if (jump != null && jump.Length >= 1 && attack2Frames != null && attack2Frames.Length >= 4 && attack3Frames != null && attack3Frames.Length >= 2)
                        return new[] { jump[0], attack2Frames[2], attack3Frames[1], attack2Frames[3] };
                    return attack2Frames;
                default:
                    if (attack3Frames != null && attack3Frames.Length >= 4 && heavyAttackFrames != null && heavyAttackFrames.Length >= 3)
                        return new[] { attack3Frames[0], attack3Frames[2], heavyAttackFrames[2], attack3Frames[3] };
                    return attack3Frames;
            }
        }

        private void StartLightAttack()
        {
            _isAttacking = true;
            _isCurrentSwingHeavy = false;
            _attackWatchdog = 0f;
            _comboBuffered = false;
            _hitThisSwing.Clear();
            _motor.SetCombatAnimationActive(true);
            _motor.LockMovementForAttack(0.18f);

            _comboStep = (_comboStep % 5) + 1;
            _comboResetTimer = 0.85f;
            _step5HitLanded = false;
            int stepCaptured = _comboStep;

            string arch = GetWeaponArchetype();
            Sprite[] frames = BuildComboStepFrames(stepCaptured);
            float mult = stepCaptured switch
            {
                1 => 0.90f,
                2 => 1.02f,
                3 => 1.15f,
                4 => 1.30f,
                _ => 1.58f
            };
            float lungeSpeed = stepCaptured switch
            {
                1 => 3.4f,
                2 => 4.0f,
                3 => 6.8f,
                4 => 2.6f,
                _ => 5.4f
            };
            Vector2 box = stepCaptured switch
            {
                3 => new Vector2(2.75f, 1.45f),
                4 => new Vector2(3.10f, 1.85f),
                5 => new Vector2(2.55f, 1.95f),
                _ => attackBoxSize
            };
            float centerOffsetX = stepCaptured == 4 ? 0.25f : (stepCaptured == 3 ? 0.92f : 0.65f);
            float fps = (stepCaptured == 5 ? 15f : 17f) * (arch == "FastBlade" ? 1.22f : 1.0f) * GetComboSpeedBonus();

            if (_motor.IsGrounded && _rb != null)
                _rb.linearVelocity = new Vector2(_motor.FacingDir * lungeSpeed * (arch == "FastBlade" ? 1.15f : 1f), _rb.linearVelocity.y);

            GameEvents.RaiseSfxRequested(SfxId.SlashLight);

            _anim.Play(frames, fps, false,
                frameIdx =>
                {
                    if (frameIdx == 1)
                    {
                        CombatVfxSpawner.SpawnWeaponSwingVfx(transform.position, arch, stepCaptured, _motor.FacingDir);
                        bool landed = PerformOverlapHit(mult, false, new Vector2(_motor.FacingDir * (stepCaptured == 5 ? 5.6f : 3.8f), 2.4f), box, centerOffsetX);

                        if (stepCaptured == 5)
                        {
                            float finDmg = (_progression != null ? _progression.Stats.attack : 12) * 0.65f * GetComboMultiplier();
                            PlayerSlashWave.Spawn(transform.position + new Vector3(_motor.FacingDir * 0.85f, 0.9f, 0f),
                                new Vector2(_motor.FacingDir, 0f), 13.5f, finDmg, 0.30f, new Color(1f, 0.56f, 0.18f, 0.95f), gameObject, true, false, new Vector2(0.85f, 1.25f));
                            if (landed && !_step5HitLanded)
                            {
                                _step5HitLanded = true;
                                CompleteFiveHitCombo();
                            }
                        }

                        if (arch == "ArcaneRanged")
                        {
                            float boltDmg = (_progression != null ? _progression.Stats.attack : 12) * 0.72f * GetComboMultiplier();
                            PlayerSlashWave.Spawn(transform.position + new Vector3(_motor.FacingDir * 0.8f, 0.95f, 0f),
                                new Vector2(_motor.FacingDir, 0f), 15.5f, boltDmg, 0.50f, new Color(0.68f, 0.45f, 1f, 0.95f), gameObject, false, false, new Vector2(0.85f, 0.35f));
                        }
                    }
                },
                () =>
                {
                    _isAttacking = false;
                    _isCurrentSwingHeavy = false;
                    _attackWatchdog = 0f;
                    _motor.SetCombatAnimationActive(false);
                    if (_comboBuffered)
                        StartLightAttack();
                }, true);
        }

        private void StartHeavyOrPlunge()
        {
            _hitThisSwing.Clear();
            _isAttacking = true;
            _isCurrentSwingHeavy = true;
            _attackWatchdog = 0f;
            _motor.SetCombatAnimationActive(true);

            if (!_motor.IsGrounded)
            {
                _heavyCooldownTimer = 2.6f;
                _isPlunging = true;
                _anim.Play(heavyAttackFrames, 14f, false, null, null, true);
                GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                return;
            }

            _heavyCooldownTimer = HeavyCooldownDuration;
            string arch = GetWeaponArchetype();
            if (arch == "FastBlade" && _rb != null)
            {
                _motor.GrantInvulnerability(0.22f);
                _rb.linearVelocity = new Vector2(_motor.FacingDir * 14.5f, _rb.linearVelocity.y);
            }
            _motor.LockMovementForAttack(0.32f);
            GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);

            float mult = _progression != null ? _progression.Stats.heavyMultiplier : 1.28f;
            _anim.Play(heavyAttackFrames, arch == "FastBlade" ? 15f : 12f, false,
                frameIdx =>
                {
                    if (frameIdx == 2)
                    {
                        CombatVfxSpawner.SpawnWeaponSwingVfx(transform.position, arch, 5, _motor.FacingDir);
                        PerformOverlapHit(mult, true, new Vector2(_motor.FacingDir * 7.5f, 4.0f), attackBoxSize, 0.65f);
                        if (arch == "Cleaver")
                        {
                            float wDmg = (_progression != null ? _progression.Stats.attack : 12) * 0.55f * GetComboMultiplier();
                            PlayerSlashWave.Spawn(transform.position + new Vector3(_motor.FacingDir * 0.9f, 0.9f, 0f),
                                new Vector2(_motor.FacingDir, 0f), 13.5f, wDmg, 0.42f, new Color(0.95f, 0.22f, 0.30f, 0.95f), gameObject, true, true, new Vector2(0.75f, 1.35f));
                        }
                    }
                },
                () =>
                {
                    _isAttacking = false;
                    _isCurrentSwingHeavy = false;
                    _attackWatchdog = 0f;
                    _motor.SetCombatAnimationActive(false);
                }, true);
        }

        private bool PerformOverlapHit(float multiplier, bool isHeavy, Vector2 knockback, Vector2 boxSize, float centerOffsetFactor)
        {
            Vector2 center = (Vector2)transform.position + new Vector2(_motor.FacingDir * (attackRange * centerOffsetFactor), 0.9f);
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, boxSize, 0f, enemyMask);

            bool landedAny = false;
            foreach (var col in hits)
            {
                if (col == null || _hitThisSwing.Contains(col))
                    continue;
                _hitThisSwing.Add(col);

                var proj = col.GetComponent<CursedProjectile>();
                if (proj != null && !proj.ReflectedByPlayer)
                {
                    proj.ReflectFromPlayer(gameObject);
                    landedAny = true;
                    continue;
                }

                var dmgTarget = col.GetComponentInParent<IDamageable>();
                if (dmgTarget == null || col.CompareTag("Player"))
                    continue;

                RuntimeStats stats = _progression != null ? _progression.Stats : new RuntimeStats { attack = 12, critChance = 0.08f, bossDamageMultiplier = 1f };
                bool crit = _nextHitGuaranteedCrit || Random.value < stats.critChance;
                _nextHitGuaranteedCrit = false;
                float dmg = stats.attack * multiplier * GetComboMultiplier() * (crit ? 1.45f : 1f);
                if (col.GetComponentInParent<GothicRunner.AI.ExecutionerBossAI>() != null)
                    dmg *= stats.bossDamageMultiplier;

                var info = new DamageInfo
                {
                    amount = dmg,
                    knockback = knockback,
                    hitPoint = col.ClosestPoint(center),
                    attacker = gameObject,
                    isHeavy = isHeavy,
                    isParryable = false,
                    isCrit = crit
                };

                if (dmgTarget.TakeDamage(info))
                {
                    landedAny = true;
                    AddCombo(1);
                    if (stats.lifestealOnHit > 0)
                        _health?.Heal(stats.lifestealOnHit);
                }
            }

            if (landedAny)
            {
                GameEvents.RaiseHitstopRequested(isHeavy ? 0.075f : 0.040f);
                GameEvents.RaiseScreenShakeRequested(isHeavy ? 0.30f : 0.14f);
                GameEvents.RaiseSfxRequested(SfxId.HitEnemy);
            }
            return landedAny;
        }
    }
}
