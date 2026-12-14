using System.Collections;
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
        private PlayerEquippedWeaponVisual _weaponVisual;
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

        // Ranged weapon cadence & resource mechanics (prevents Staff/Crossbow spam)
        private int _staffHeatCasts;
        private float _staffOverloadTimer;
        private const int MaxCrossbowAmmo = 6;
        private int _crossbowAmmo = MaxCrossbowAmmo;
        private float _crossbowReloadTimer;
        private float _rangedToastTimer;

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
        public bool HasAxeHyperArmor => _isAttacking && GetWeaponClass() == WeaponClass.Axe;
        public bool IsParrying => _parryActiveTimer > 0f;
        public int CrossbowAmmo => _crossbowAmmo;
        public bool IsStaffOverloaded => _staffOverloadTimer > 0f;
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
            _weaponVisual = GetComponent<PlayerEquippedWeaponVisual>();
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
                _staffHeatCasts = 0;
                _staffOverloadTimer = 0f;
                _crossbowAmmo = 4;
                _crossbowReloadTimer = 0f;
                AddCombo(2);
                _rim?.TriggerTemporaryRim(new Color(0.35f, 0.95f, 1f, 1f), 0.45f);
                GameEvents.RaiseHitstopRequested(0.055f);
                GameEvents.RaiseBannerMessage("极限闪避！下击必暴击 + 重置远程冷却");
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

        public static WeaponClass ResolveWeaponClass(EquipmentItemSO w)
        {
            if (w == null || string.IsNullOrEmpty(w.itemId)) return WeaponClass.Sword;
            if (w.itemId.Contains("Crossbow") || w.itemId.Contains("Repeater")) return WeaponClass.Crossbow;
            if (w.itemId.Contains("Staff")) return WeaponClass.Staff;
            if (w.itemId.Contains("Dagger")) return WeaponClass.Dagger;
            if (w.itemId.Contains("Katana")) return WeaponClass.Katana;
            if (w.itemId.Contains("Axe") || w.itemId.Contains("PlagueCleaver")) return WeaponClass.Axe;
            return WeaponClass.Sword;
        }

        public WeaponClass GetWeaponClass()
        {
            var w = _inventory != null ? _inventory.GetEquipped(EquipSlot.Weapon) : null;
            return ResolveWeaponClass(w);
        }

        public void ForceLightAttackForSmoke()
        {
            CancelAttackState();
            _staffHeatCasts = 0;
            _staffOverloadTimer = 0f;
            _crossbowAmmo = MaxCrossbowAmmo;
            _crossbowReloadTimer = 0f;
            StartLightAttack();
        }

        public void ForceHeavyAttackForSmoke()
        {
            CancelAttackState();
            _heavyCooldownTimer = 0f;
            StartHeavyOrPlunge();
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
            if (_rangedToastTimer > 0f) _rangedToastTimer -= dt;
            if (_staffOverloadTimer > 0f)
            {
                _staffOverloadTimer = Mathf.Max(0f, _staffOverloadTimer - dt);
                if (_staffOverloadTimer <= 0f) _staffHeatCasts = 0;
            }
            if (_crossbowReloadTimer > 0f)
            {
                _crossbowReloadTimer = Mathf.Max(0f, _crossbowReloadTimer - dt);
                if (_crossbowReloadTimer <= 0f) _crossbowAmmo = MaxCrossbowAmmo;
            }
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

            if ((Input.GetKeyDown(KeyCode.L) || Input.GetKeyDown(KeyCode.Q) || VirtualInput.ConsumeParryPressed()) && _parryCooldownTimer <= 0f && (!_isAttacking || GetWeaponClass() == WeaponClass.Sword))
            {
                if (_isAttacking && GetWeaponClass() == WeaponClass.Sword) CancelAttackState();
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
                float holdNeeded = GetWeaponClass() == WeaponClass.Katana ? 0.46f : HeavyHoldThreshold;
                if (canChargeHeavy)
                {
                    float prog = Mathf.Clamp01(_holdTimer / holdNeeded);
                    VirtualInput.AttackChargeProgress = prog;
                    bool showBar = _holdTimer > 0.10f;
                    UpdateWorldChargeBar(prog, showBar);
                    if (showBar)
                        _rim?.TriggerTemporaryRim(new Color(1f, 0.72f, 0.18f, 0.7f), 0.08f);

                    if (_holdTimer >= holdNeeded && !_heavyTriggeredThisHold)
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
            // Sword Passive: +45% wider parry window (0.36s vs 0.24s)
            bool isSword = GetWeaponClass() == WeaponClass.Sword;
            _parryActiveTimer = isSword ? 0.36f : 0.24f;
            _parryCooldownTimer = isSword ? 0.48f : 0.58f;
            _rim?.TriggerTemporaryRim(new Color(1f, 0.85f, 0.28f, 0.95f), _parryActiveTimer);
            GameEvents.RaiseSfxRequested(SfxId.SlashLight);
        }

        public bool TryParryIncoming(DamageInfo info)
        {
            if (_parryActiveTimer <= 0f || !info.isParryable)
                return false;

            bool isSword = GetWeaponClass() == WeaponClass.Sword;
            _parryActiveTimer = 0f;
            _parryCooldownTimer = 0.06f;
            _heavyCooldownTimer = Mathf.Max(0f, _heavyCooldownTimer - (isSword ? 2.4f : 1.5f));
            _crossbowAmmo = MaxCrossbowAmmo;
            _crossbowReloadTimer = 0f;
            _staffHeatCasts = 0;
            _staffOverloadTimer = 0f;
            _motor?.GrantInvulnerability(0.60f);
            _rim?.TriggerTemporaryRim(new Color(1f, 0.92f, 0.35f, 1f), 0.45f);
            AddCombo(5);
            float waveDmg = (_progression != null ? _progression.Stats.attack : 12) * (isSword ? 3.35f : 2.35f);
            PlayerSlashWave.Spawn(transform.position + new Vector3(_motor.FacingDir * 0.8f, 0.9f, 0f),
                new Vector2(_motor.FacingDir, 0f), 15.5f, waveDmg, 0.42f, new Color(1f, 0.90f, 0.30f, 0.95f), gameObject, true, true, new Vector2(1.65f, 1.45f), null, true);
            GameEvents.RaiseParrySucceeded(info.attacker);
            GameEvents.RaiseHitstopRequested(0.11f);
            GameEvents.RaiseScreenShakeRequested(0.32f);
            GameEvents.RaiseSfxRequested(SfxId.ParrySuccess);
            GameEvents.RaiseBannerMessage(isSword ? "剑士完美弹反！+40%反击波 + 敌人易伤" : "完美弹反！敌人破防易伤 (+35%伤)");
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

        private Sprite GetVfxSprite(WeaponClass cls, int idx)
        {
            var vfx = CombatVfxSpawner.Instance;
            if (cls == WeaponClass.Dagger)
            {
                // Throw Claude Opus's actual drawn Dagger icon for flying dagger volleys!
                var eq = _inventory != null ? _inventory.GetEquipped(EquipSlot.Weapon) : null;
                if (eq != null && eq.icon != null) return eq.icon;
            }
            if (vfx == null) return null;
            Sprite[] arr = cls switch
            {
                WeaponClass.Axe => vfx.swordSlashFrames,
                WeaponClass.Katana => vfx.katanaSlashFrames,
                WeaponClass.Dagger => vfx.katanaSlashFrames,
                WeaponClass.Staff => vfx.arcaneCastFrames,
                WeaponClass.Crossbow => vfx.arcaneCastFrames,
                _ => vfx.swordSlashFrames
            };
            if (arr != null && idx >= 0 && idx < arr.Length) return arr[idx];
            return null;
        }

        private static Vector2 RotateVec(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        private void StartLightAttack()
        {
            WeaponClass cls = GetWeaponClass();

            // Staff Arcane Overload & Crossbow Magazine Reload gates
            if (cls == WeaponClass.Staff && _staffOverloadTimer > 0f)
            {
                if (_rangedToastTimer <= 0f)
                {
                    _rangedToastTimer = 0.65f;
                    GameEvents.RaiseBannerMessage($"灵能过载回气中 ({_staffOverloadTimer:0.1}s · 闪避可瞬清)");
                }
                return;
            }
            if (cls == WeaponClass.Crossbow && _crossbowReloadTimer > 0f)
            {
                if (_rangedToastTimer <= 0f)
                {
                    _rangedToastTimer = 0.65f;
                    GameEvents.RaiseBannerMessage($"手弩换弹中 ({_crossbowReloadTimer:0.1}s · 闪避可瞬满)");
                }
                return;
            }

            _isAttacking = true;
            _isCurrentSwingHeavy = false;
            _attackWatchdog = 0f;
            _comboBuffered = false;
            _hitThisSwing.Clear();
            _motor.SetCombatAnimationActive(true);

            _comboStep = (_comboStep % 5) + 1;
            _comboResetTimer = 0.85f;
            _step5HitLanded = false;
            int stepCaptured = _comboStep;

            float lockDur = cls switch
            {
                WeaponClass.Dagger => 0.10f,
                WeaponClass.Katana => 0.11f,   // 高攻速轻快收招
                WeaponClass.Crossbow => 0.11f, // 高攻速快射走位
                WeaponClass.Axe => 0.34f,      // 低攻速沉重挥斧
                WeaponClass.Staff => 0.40f,    // 低攻速长吟唱高爆发
                _ => 0.16f                     // 短剑/长剑：中等攻速
            };
            _motor.LockMovementForAttack(lockDur);
            _weaponVisual?.TriggerAttackMotion(cls, stepCaptured, false);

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
            float fps = (stepCaptured == 5 ? 15f : 17f) * GetComboSpeedBonus();
            float bonusCrit = 0f;

            // Per-weapon-class kinematics & distinct tactical feel
            switch (cls)
            {
                case WeaponClass.Axe:
                    // 斧头：攻速低、伤害高、可对群（宽域前后横扫 + 3/5段360°群体震荡）
                    fps *= 0.62f;
                    mult *= 1.52f;
                    box = new Vector2(Mathf.Max(box.x * 1.55f, 3.90f), 2.35f);
                    centerOffsetX = 0.45f; // Covers enemies crowded in front AND directly behind!
                    lungeSpeed *= 0.62f;
                    break;
                case WeaponClass.Katana:
                    // 太刀：攻速高、伤害低、范围大（超广剑距叠居合印记，第5段瞬步引爆）
                    fps *= 1.38f;
                    mult *= 0.66f;
                    box = new Vector2(Mathf.Max(box.x, 3.85f), 2.05f);
                    centerOffsetX = 1.15f;
                    lungeSpeed = stepCaptured == 5 ? 15.5f : lungeSpeed * 1.22f;
                    if (stepCaptured == 5) _motor.GrantInvulnerability(0.22f);
                    break;
                case WeaponClass.Dagger:
                    // 匕首：极速短距背刺流血
                    fps *= 1.48f;
                    mult *= 0.86f;
                    box = new Vector2(1.75f, 1.40f);
                    centerOffsetX = 0.48f;
                    lungeSpeed *= 1.24f;
                    bonusCrit = 0.14f;
                    break;
                case WeaponClass.Staff:
                    // 法杖：攻速低、单发高爆发奥术伤害（不可反弹子弹，4发过载1.05s）
                    fps *= 0.48f;
                    lungeSpeed = 0.35f;
                    _staffHeatCasts++;
                    if (_staffHeatCasts >= 4)
                        _staffOverloadTimer = 1.05f;
                    break;
                case WeaponClass.Crossbow:
                    // 弩：攻速高、伤害中低（6发快装速射，不可反弹子弹）
                    fps *= 1.36f;
                    lungeSpeed = stepCaptured == 5 ? -2.2f : -0.8f;
                    _crossbowAmmo--;
                    if (_crossbowAmmo <= 0)
                        _crossbowReloadTimer = 0.75f;
                    break;
            }

            if (_motor.IsGrounded && _rb != null)
                _rb.linearVelocity = new Vector2(_motor.FacingDir * lungeSpeed, _rb.linearVelocity.y);

            GameEvents.RaiseSfxRequested(cls == WeaponClass.Axe && (stepCaptured == 3 || stepCaptured == 5) ? SfxId.SlashHeavy : SfxId.SlashLight);

            _anim.Play(frames, fps, false,
                frameIdx =>
                {
                    // Dagger: blazing double-hit flurry on BOTH frame 1 & 2, applies Bleed, backstab 100% crit, refunds Dash CD!
                    if (cls == WeaponClass.Dagger && (frameIdx == 1 || frameIdx == 2))
                    {
                        if (frameIdx == 2) _hitThisSwing.Clear();
                        CombatVfxSpawner.SpawnWeaponSwingVfx(transform.position, cls, stepCaptured, _motor.FacingDir);
                        bool landedDagger = PerformOverlapHit(mult * 0.56f, false, new Vector2(_motor.FacingDir * 2.4f, 1.6f), box, centerOffsetX, bonusCrit, cls, stepCaptured);
                        if (stepCaptured == 5 && frameIdx == 1)
                        {
                            float baseAtk = (_progression != null ? _progression.Stats.attack : 12) * GetComboMultiplier();
                            Sprite dagSp = GetVfxSprite(WeaponClass.Dagger, 0);
                            Vector3 origin = transform.position + new Vector3(_motor.FacingDir * 0.75f, 0.92f, 0f);
                            PlayerSlashWave.Spawn(origin, RotateVec(new Vector2(_motor.FacingDir, 0f), 7f), 19f, baseAtk * 0.48f, 0.34f, new Color(0.28f, 1f, 0.72f, 0.95f), gameObject, true, false, new Vector2(0.80f, 0.80f), dagSp, false);
                            PlayerSlashWave.Spawn(origin, RotateVec(new Vector2(_motor.FacingDir, 0f), -7f), 19f, baseAtk * 0.48f, 0.34f, new Color(0.68f, 0.35f, 1f, 0.95f), gameObject, true, false, new Vector2(0.80f, 0.80f), dagSp, false);
                        }
                        if (stepCaptured == 5 && landedDagger && !_step5HitLanded)
                        {
                            _step5HitLanded = true;
                            CompleteFiveHitCombo();
                        }
                        return;
                    }

                    if (frameIdx != 1) return;

                    CombatVfxSpawner.SpawnWeaponSwingVfx(transform.position, cls, stepCaptured, _motor.FacingDir);
                    float atk = (_progression != null ? _progression.Stats.attack : 12) * GetComboMultiplier();
                    Vector3 spawnPos = transform.position + new Vector3(_motor.FacingDir * 0.88f, 0.95f, 0f);
                    bool landed = false;

                    switch (cls)
                    {
                        case WeaponClass.Sword:
                            landed = PerformOverlapHit(mult, false, new Vector2(_motor.FacingDir * (stepCaptured == 5 ? 5.8f : 3.8f), 2.4f), box, centerOffsetX, 0f, cls, stepCaptured);
                            if (stepCaptured == 5)
                            {
                                PlayerSlashWave.Spawn(spawnPos, new Vector2(_motor.FacingDir, 0f), 14.5f, atk * 0.65f, 0.34f,
                                    new Color(1f, 0.45f, 0.22f, 0.95f), gameObject, true, false, new Vector2(1.05f, 1.35f), GetVfxSprite(WeaponClass.Sword, 2), true);
                            }
                            break;

                        case WeaponClass.Axe:
                            // 斧头：慢速高伤大范围对群！第3/5段触发360°群体震荡与破盾碎甲
                            bool axeBreak = stepCaptured == 3 || stepCaptured == 5;
                            landed = PerformOverlapHit(mult, axeBreak, new Vector2(_motor.FacingDir * (axeBreak ? 8.2f : 5.4f), 3.2f), box, centerOffsetX, 0f, cls, stepCaptured);
                            if (axeBreak)
                            {
                                landed |= PerformRadialNovaHit(3.4f, stepCaptured == 5 ? 1.15f : 0.75f, 6.8f, false);
                                GameEvents.RaiseScreenShakeRequested(stepCaptured == 5 ? 0.32f : 0.18f);
                            }
                            if (stepCaptured == 5)
                            {
                                PlayerSlashWave.Spawn(spawnPos + Vector3.down * 0.15f, new Vector2(_motor.FacingDir, 0f), 11.5f, atk * 0.98f, 0.38f,
                                    new Color(1f, 0.48f, 0.12f, 0.96f), gameObject, true, true, new Vector2(1.40f, 1.55f), GetVfxSprite(WeaponClass.Axe, 2), false);
                            }
                            break;

                        case WeaponClass.Katana:
                            // 太刀：高攻速、低单伤、大范围横扫，第5段瞬步穿身引爆居合印记
                            landed = PerformOverlapHit(mult, false, new Vector2(_motor.FacingDir * (stepCaptured == 5 ? 4.4f : 3.0f), 2.0f), box, centerOffsetX, 0.08f, cls, stepCaptured);
                            if (stepCaptured == 5)
                            {
                                PlayerSlashWave.Spawn(spawnPos, new Vector2(_motor.FacingDir, 0f), 19.5f, atk * 0.56f, 0.32f,
                                    new Color(0.55f, 0.95f, 1f, 0.96f), gameObject, true, false, new Vector2(1.45f, 1.30f), GetVfxSprite(WeaponClass.Katana, 2), true);
                            }
                            break;

                        case WeaponClass.Staff:
                            // 法杖：低攻速但单发奥术伤害高（绝对不反弹敌方子弹，需走位与控过载！）
                            landed = PerformOverlapHit(mult * 0.40f, false, new Vector2(_motor.FacingDir * 2.4f, 1.6f), new Vector2(1.70f, 1.45f), 0.5f, 0f, cls, stepCaptured);
                            if (stepCaptured == 1 || stepCaptured == 2)
                            {
                                var orb = PlayerSlashWave.Spawn(spawnPos, new Vector2(_motor.FacingDir, stepCaptured == 2 ? 0.05f : 0f),
                                    13.0f, atk * (stepCaptured == 1 ? 1.18f : 1.28f), 0.78f,
                                    new Color(0.72f, 0.42f, 1f, 0.96f), gameObject, false, false, new Vector2(0.95f, 0.95f), GetVfxSprite(WeaponClass.Staff, 1), false);
                                orb.EnableHoming(2.8f);
                            }
                            else if (stepCaptured == 3)
                            {
                                Sprite orbSp = GetVfxSprite(WeaponClass.Staff, 1);
                                PlayerSlashWave.Spawn(spawnPos, RotateVec(new Vector2(_motor.FacingDir, 0f), 13f), 13.0f, atk * 0.78f, 0.78f,
                                    new Color(0.78f, 0.48f, 1f, 0.96f), gameObject, false, false, new Vector2(0.84f, 0.84f), orbSp, false).EnableHoming(2.8f);
                                PlayerSlashWave.Spawn(spawnPos, RotateVec(new Vector2(_motor.FacingDir, 0f), -13f), 13.0f, atk * 0.78f, 0.78f,
                                    new Color(0.52f, 0.78f, 1f, 0.96f), gameObject, false, false, new Vector2(0.84f, 0.84f), orbSp, false).EnableHoming(2.8f);
                            }
                            else if (stepCaptured == 4)
                            {
                                CombatVfxSpawner.SpawnMagicCircle(transform.position + Vector3.up * 0.45f, new Color(0.75f, 0.42f, 1f, 0.95f), 0.40f);
                                landed |= PerformRadialNovaHit(3.6f, 1.35f, 7.2f, false);
                            }
                            else // Step 5: High-burst Piercing Eclipse Beam (NO bullet reflect)
                            {
                                PlayerSlashWave.Spawn(spawnPos, new Vector2(_motor.FacingDir, 0f), 17.0f, atk * 1.75f, 0.54f,
                                    new Color(0.90f, 0.52f, 1f, 0.98f), gameObject, true, false, new Vector2(1.50f, 1.32f), GetVfxSprite(WeaponClass.Staff, 2), false);
                                CompleteFiveHitCombo();
                                _step5HitLanded = true;
                            }
                            break;

                        case WeaponClass.Crossbow:
                            // 弩：高攻速、伤害中低（6发快射机动压制，不反弹敌弹）
                            Sprite boltSp = GetVfxSprite(WeaponClass.Crossbow, 1);
                            if (stepCaptured == 3)
                            {
                                StartCoroutine(CrossbowDoubleShotRoutine(atk * 0.36f, boltSp));
                            }
                            else if (stepCaptured == 5)
                            {
                                foreach (float deg in new[] { -9f, 0f, 9f })
                                {
                                    PlayerSlashWave.Spawn(spawnPos, RotateVec(new Vector2(_motor.FacingDir, 0f), deg),
                                        25f, atk * 0.42f, 0.50f, new Color(1f, 0.92f, 0.62f, 0.98f), gameObject, false, false, new Vector2(1.00f, 0.38f), boltSp, false);
                                }
                                CompleteFiveHitCombo();
                                _step5HitLanded = true;
                            }
                            else
                            {
                                float boltMult = stepCaptured == 4 ? 0.62f : (stepCaptured == 2 ? 0.54f : 0.50f);
                                PlayerSlashWave.Spawn(spawnPos, new Vector2(_motor.FacingDir, 0f),
                                    25f, atk * boltMult, 0.50f, new Color(1f, 0.92f, 0.62f, 0.98f), gameObject, false, false, new Vector2(1.00f, 0.38f), boltSp, false);
                            }
                            break;
                    }

                    if (stepCaptured == 5 && landed && !_step5HitLanded)
                    {
                        _step5HitLanded = true;
                        CompleteFiveHitCombo();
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

        private IEnumerator CrossbowDoubleShotRoutine(float dmgPerBolt, Sprite boltSp)
        {
            int dir = _motor.FacingDir;
            Vector3 p1 = transform.position + new Vector3(dir * 0.92f, 0.95f, 0f);
            PlayerSlashWave.Spawn(p1, new Vector2(dir, 0f), 24f, dmgPerBolt, 0.52f, new Color(1f, 0.92f, 0.62f, 0.98f), gameObject, false, false, new Vector2(1.0f, 0.40f), boltSp);
            yield return new WaitForSeconds(0.08f);
            if (this == null) yield break;
            Vector3 p2 = transform.position + new Vector3(dir * 0.92f, 1.03f, 0f);
            GameEvents.RaiseSfxRequested(SfxId.SlashLight);
            PlayerSlashWave.Spawn(p2, new Vector2(dir, 0f), 25f, dmgPerBolt, 0.52f, new Color(1f, 0.92f, 0.62f, 0.98f), gameObject, false, false, new Vector2(1.0f, 0.40f), boltSp);
        }

        private bool PerformRadialNovaHit(float radius, float multiplier, float pushForce, bool allowReflect = false)
        {
            Vector2 center = (Vector2)transform.position + Vector2.up * 0.85f;
            Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius, enemyMask);
            bool landed = false;
            var hitSet = new HashSet<IDamageable>();
            RuntimeStats stats = _progression != null ? _progression.Stats : new RuntimeStats { attack = 12, critChance = 0.08f, bossDamageMultiplier = 1f };

            foreach (var col in hits)
            {
                if (col == null || col.CompareTag("Player")) continue;
                var proj = col.GetComponent<CursedProjectile>();
                if (proj != null && !proj.ReflectedByPlayer)
                {
                    if (allowReflect)
                    {
                        proj.ReflectFromPlayer(gameObject);
                        landed = true;
                    }
                    continue;
                }
                var dmgTarget = col.GetComponentInParent<IDamageable>();
                if (dmgTarget == null || !hitSet.Add(dmgTarget)) continue;

                float dirX = Mathf.Sign(col.transform.position.x - transform.position.x);
                if (Mathf.Approximately(dirX, 0f)) dirX = _motor.FacingDir;
                float dmg = stats.attack * multiplier * GetComboMultiplier();
                if (dmgTarget.TakeDamage(new DamageInfo
                {
                    amount = dmg,
                    knockback = new Vector2(dirX * pushForce, 3.2f),
                    hitPoint = col.ClosestPoint(center),
                    attacker = gameObject,
                    isHeavy = false,
                    isParryable = false,
                    isCrit = false
                }))
                {
                    landed = true;
                    AddCombo(1);
                }
            }
            if (landed)
            {
                GameEvents.RaiseScreenShakeRequested(0.18f);
                GameEvents.RaiseSfxRequested(SfxId.HitEnemy);
            }
            return landed;
        }

        private void StartHeavyOrPlunge()
        {
            _hitThisSwing.Clear();
            _isAttacking = true;
            _isCurrentSwingHeavy = true;
            _attackWatchdog = 0f;
            _motor.SetCombatAnimationActive(true);

            WeaponClass cls = GetWeaponClass();
            _weaponVisual?.TriggerAttackMotion(cls, 5, true);

            if (!_motor.IsGrounded && cls != WeaponClass.Staff && cls != WeaponClass.Crossbow && cls != WeaponClass.Dagger)
            {
                _heavyCooldownTimer = 2.6f;
                _isPlunging = true;
                _anim.Play(heavyAttackFrames, 14f, false, null, null, true);
                GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                return;
            }

            _heavyCooldownTimer = cls == WeaponClass.Staff ? 5.5f : HeavyCooldownDuration;
            _motor.LockMovementForAttack(cls == WeaponClass.Katana ? 0.26f : 0.32f);
            GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);

            // Immediate pre-swing weapon-class mobility
            if (cls == WeaponClass.Katana && _rb != null)
            {
                _motor.GrantInvulnerability(0.28f);
                _rb.linearVelocity = new Vector2(_motor.FacingDir * 19.0f, _rb.linearVelocity.y);
            }
            else if (cls == WeaponClass.Dagger && _rb != null)
            {
                _motor.GrantInvulnerability(0.22f);
                _rb.linearVelocity = new Vector2(-_motor.FacingDir * 7.5f, 3.2f);
            }
            else if (cls == WeaponClass.Crossbow && _rb != null)
            {
                _rb.linearVelocity = new Vector2(-_motor.FacingDir * 6.0f, 2.2f);
            }

            float mult = _progression != null ? _progression.Stats.heavyMultiplier : 1.28f;
            float animFps = cls switch
            {
                WeaponClass.Katana => 16f,
                WeaponClass.Dagger => 17f,
                WeaponClass.Axe => 10.5f,
                _ => 12.5f
            };

            _anim.Play(heavyAttackFrames, animFps, false,
                frameIdx =>
                {
                    if (frameIdx != 2) return;

                    CombatVfxSpawner.SpawnWeaponSwingVfx(transform.position, cls, 5, _motor.FacingDir);
                    float baseAtk = (_progression != null ? _progression.Stats.attack : 12) * GetComboMultiplier();
                    Vector3 origin = transform.position + new Vector3(_motor.FacingDir * 0.95f, 0.92f, 0f);

                    switch (cls)
                    {
                        case WeaponClass.Sword:
                            // 圣裁重劈: High-poise cleave + large blazing crimson-gold piercing wave
                            PerformOverlapHit(mult * 1.10f, true, new Vector2(_motor.FacingDir * 7.5f, 4.0f), new Vector2(2.75f, 1.95f), 0.72f);
                            PlayerSlashWave.Spawn(origin, new Vector2(_motor.FacingDir, 0f), 14.5f, baseAtk * 0.85f, 0.46f,
                                new Color(1f, 0.35f, 0.25f, 0.96f), gameObject, true, true, new Vector2(1.35f, 1.55f), GetVfxSprite(WeaponClass.Sword, 2));
                            break;

                        case WeaponClass.Axe:
                            // 裂地崩山斩: Heavy radial AOE slam (4.0u!) + bi-directional left & right fiery shockwaves
                            PerformRadialNovaHit(4.0f, mult * 1.48f, 8.8f, false);
                            GameEvents.RaiseScreenShakeRequested(0.45f);
                            Sprite axeSp = GetVfxSprite(WeaponClass.Axe, 2);
                            Vector3 floorPos = transform.position + Vector3.up * 0.62f;
                            PlayerSlashWave.Spawn(floorPos + Vector3.right * 0.6f, Vector2.right, 12.5f, baseAtk * 1.15f, 0.48f,
                                new Color(1f, 0.46f, 0.12f, 0.98f), gameObject, true, true, new Vector2(1.55f, 1.55f), axeSp, false);
                            PlayerSlashWave.Spawn(floorPos + Vector3.left * 0.6f, Vector2.left, 12.5f, baseAtk * 1.15f, 0.48f,
                                new Color(1f, 0.46f, 0.12f, 0.98f), gameObject, true, true, new Vector2(1.55f, 1.55f), axeSp, false);
                            break;

                        case WeaponClass.Katana:
                            // 居合·一闪: Wide fast dash-cut + 0.20s delayed twin silver cross-cut
                            PerformOverlapHit(mult * 0.92f, true, new Vector2(_motor.FacingDir * 5.8f, 3.0f), new Vector2(4.20f, 2.05f), 0.95f, 0.25f);
                            StartCoroutine(KatanaDelayedCrossCutRoutine(transform.position + new Vector3(_motor.FacingDir * 1.6f, 0.95f, 0f), baseAtk * 0.72f, _motor.FacingDir));
                            break;

                        case WeaponClass.Dagger:
                            // 暗影飞刃扇: 5-dagger piercing fan volley
                            Sprite dagSp = GetVfxSprite(WeaponClass.Dagger, 0);
                            foreach (float deg in new[] { -18f, -9f, 0f, 9f, 18f })
                            {
                                PlayerSlashWave.Spawn(origin, RotateVec(new Vector2(_motor.FacingDir, 0f), deg),
                                    20.5f, baseAtk * 0.50f, 0.45f, new Color(0.28f, 1f, 0.72f, 0.96f), gameObject, true, true, new Vector2(0.95f, 0.95f), dagSp, false);
                            }
                            break;

                        case WeaponClass.Staff:
                            // 星穹陨落法阵: High-burst 3 sky-meteors (slow CD 5.5s, NO bullet reflect!)
                            Vector3 targetZone = transform.position + new Vector3(_motor.FacingDir * 3.8f, 0.35f, 0f);
                            CombatVfxSpawner.SpawnMagicCircle(targetZone, new Color(0.80f, 0.42f, 1f, 0.96f), 1.15f);
                            StartCoroutine(StaffMeteorStormRoutine(targetZone, baseAtk * 0.92f, _motor.FacingDir));
                            break;

                        case WeaponClass.Crossbow:
                            // 猎魔穿甲狙击: Guard-breaking fast rail-bolt (mid-low sniper burst, NO bullet reflect!)
                            GameEvents.RaiseScreenShakeRequested(0.24f);
                            PlayerSlashWave.Spawn(origin, new Vector2(_motor.FacingDir, 0f), 31f, baseAtk * 1.18f, 0.62f,
                                new Color(1f, 0.92f, 0.48f, 0.98f), gameObject, true, true, new Vector2(1.55f, 0.50f), GetVfxSprite(WeaponClass.Crossbow, 1), false);
                            break;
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

        private IEnumerator KatanaDelayedCrossCutRoutine(Vector3 pos, float dmg, int dir)
        {
            yield return new WaitForSeconds(0.20f);
            if (this == null) yield break;
            Sprite katSp = GetVfxSprite(WeaponClass.Katana, 2);
            CombatVfxSpawner.SpawnBurst(pos, new Color(0.65f, 0.95f, 1f, 1f), 10, 1);
            GameEvents.RaiseSfxRequested(SfxId.SlashLight);
            PlayerSlashWave.Spawn(pos, RotateVec(new Vector2(dir, 0f), 35f), 16f, dmg, 0.24f, new Color(0.70f, 0.96f, 1f, 0.98f), gameObject, true, true, new Vector2(1.45f, 1.35f), katSp);
            PlayerSlashWave.Spawn(pos, RotateVec(new Vector2(dir, 0f), -35f), 16f, dmg, 0.24f, new Color(0.85f, 0.98f, 1f, 0.98f), gameObject, true, true, new Vector2(1.45f, 1.35f), katSp);
        }

        private IEnumerator StaffMeteorStormRoutine(Vector3 targetZone, float dmgPerMeteor, int dir)
        {
            Sprite meteorSp = GetVfxSprite(WeaponClass.Staff, 3);
            float[] offsets = { -1.2f, 0.1f, 1.4f };
            for (int i = 0; i < offsets.Length; i++)
            {
                if (this == null) yield break;
                Vector3 impactPos = targetZone + new Vector3(offsets[i], 0f, 0f);
                Vector3 skySpawn = impactPos + new Vector3(-dir * 2.4f, 8.2f, 0f);
                Vector2 fallDir = (impactPos - skySpawn).normalized;
                var meteor = PlayerSlashWave.Spawn(skySpawn, fallDir, 18.5f, dmgPerMeteor * 0.7f, 0.62f,
                    new Color(0.86f, 0.45f, 1f, 0.98f), gameObject, false, true, new Vector2(1.35f, 1.35f), meteorSp);
                meteor.EnableMeteorExplode(2.85f, dmgPerMeteor);
                yield return new WaitForSeconds(0.22f);
            }
        }

        private bool PerformOverlapHit(float multiplier, bool isHeavy, Vector2 knockback, Vector2 boxSize, float centerOffsetFactor, float bonusCritChance = 0f, WeaponClass cls = WeaponClass.Sword, int comboStep = 1)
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
                    // ONLY Melee swings can deflect bullets — Staff & Crossbow cannot auto-reflect!
                    if (cls != WeaponClass.Staff && cls != WeaponClass.Crossbow)
                    {
                        proj.ReflectFromPlayer(gameObject);
                        landedAny = true;
                    }
                    continue;
                }

                var dmgTarget = col.GetComponentInParent<IDamageable>();
                if (dmgTarget == null || col.CompareTag("Player"))
                    continue;

                var enemy = col.GetComponentInParent<GothicRunner.AI.EnemyBase>();
                RuntimeStats stats = _progression != null ? _progression.Stats : new RuntimeStats { attack = 12, critChance = 0.08f, bossDamageMultiplier = 1f };

                // Dagger Backstab Passive: 100% Crit (1.70x) when striking behind an enemy!
                bool isBackstab = cls == WeaponClass.Dagger && enemy != null && enemy.IsAttackingFromBehind(transform.position);
                bool crit = isBackstab || _nextHitGuaranteedCrit || Random.value < (stats.critChance + bonusCritChance);
                _nextHitGuaranteedCrit = false;
                float critMul = isBackstab ? 1.70f : (crit ? 1.45f : 1f);
                float dmg = stats.attack * multiplier * GetComboMultiplier() * critMul;

                // Katana Iaido Mark Detonation on Step 5!
                if (cls == WeaponClass.Katana && enemy != null)
                {
                    if (comboStep == 5)
                    {
                        int marks = enemy.ConsumeIaidoMarks();
                        if (marks > 0)
                        {
                            dmg += stats.attack * (0.55f * marks);
                            CombatVfxSpawner.SpawnBurst(enemy.transform.position + Vector3.up * 0.9f, new Color(0.55f, 0.95f, 1f, 1f), 10, 1);
                            GameEvents.RaiseBannerMessage($"居合引爆！{marks}层印记斩杀");
                        }
                    }
                    else
                    {
                        enemy.AddIaidoMark(1);
                    }
                }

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

                    // Distinct Melee Class Post-Hit Passives!
                    if (cls == WeaponClass.Dagger && enemy != null)
                    {
                        enemy.ApplyBleed(1, 3.5f);
                        _motor?.RefundDashCooldown(0.14f);
                        if (isBackstab) GameEvents.RaiseBannerMessage("暗影背刺！100%暴击 + 叠毒流血");
                    }
                    else if (cls == WeaponClass.Axe && enemy != null)
                    {
                        enemy.ApplyArmorSunder(4.5f);
                    }

                    if (stats.lifestealOnHit > 0 && cls != WeaponClass.Staff && cls != WeaponClass.Crossbow)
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
