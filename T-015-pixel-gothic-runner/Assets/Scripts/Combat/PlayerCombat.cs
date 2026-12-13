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

        public static WeaponClass ResolveWeaponClass(EquipmentItemSO w)
        {
            if (w == null || string.IsNullOrEmpty(w.itemId)) return WeaponClass.Sword;
            if (w.itemId.Contains("Crossbow")) return WeaponClass.Crossbow;
            if (w.itemId.Contains("Staff")) return WeaponClass.Staff;
            if (w.itemId.Contains("Dagger")) return WeaponClass.Dagger;
            if (w.itemId.Contains("Katana")) return WeaponClass.Katana;
            if (w.itemId.Contains("BattleAxe") || w.itemId.Contains("PlagueCleaver")) return WeaponClass.Axe;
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

            WeaponClass cls = GetWeaponClass();
            float lockDur = cls switch
            {
                WeaponClass.Dagger => 0.11f,
                WeaponClass.Katana => 0.14f,
                WeaponClass.Axe => 0.24f,
                WeaponClass.Crossbow => 0.14f,
                WeaponClass.Staff => 0.16f,
                _ => 0.18f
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

            // Per-weapon-class kinematics & frame tuning
            switch (cls)
            {
                case WeaponClass.Axe:
                    fps *= 0.86f;
                    mult *= 1.18f;
                    box = new Vector2(box.x * 1.25f, box.y * 1.18f);
                    lungeSpeed *= 0.78f;
                    break;
                case WeaponClass.Katana:
                    fps *= 1.22f;
                    box = new Vector2(Mathf.Max(box.x, 2.95f), 1.65f);
                    centerOffsetX = 0.88f;
                    lungeSpeed = stepCaptured == 5 ? 13.5f : lungeSpeed * 1.20f;
                    if (stepCaptured == 5) _motor.GrantInvulnerability(0.15f);
                    break;
                case WeaponClass.Dagger:
                    fps *= 1.45f;
                    box = new Vector2(1.85f, 1.45f);
                    centerOffsetX = 0.52f;
                    lungeSpeed *= 1.18f;
                    bonusCrit = 0.12f;
                    break;
                case WeaponClass.Staff:
                    fps *= 1.04f;
                    lungeSpeed = 1.2f;
                    break;
                case WeaponClass.Crossbow:
                    fps *= 1.12f;
                    lungeSpeed = stepCaptured == 5 ? -2.8f : -1.0f;
                    break;
            }

            if (_motor.IsGrounded && _rb != null)
                _rb.linearVelocity = new Vector2(_motor.FacingDir * lungeSpeed, _rb.linearVelocity.y);

            GameEvents.RaiseSfxRequested(cls == WeaponClass.Axe && stepCaptured == 5 ? SfxId.SlashHeavy : SfxId.SlashLight);

            _anim.Play(frames, fps, false,
                frameIdx =>
                {
                    // Dagger performs a signature double-hit flurry on BOTH frame 1 and frame 2!
                    if (cls == WeaponClass.Dagger && (frameIdx == 1 || frameIdx == 2))
                    {
                        if (frameIdx == 2) _hitThisSwing.Clear();
                        CombatVfxSpawner.SpawnWeaponSwingVfx(transform.position, cls, stepCaptured, _motor.FacingDir);
                        bool landedDagger = PerformOverlapHit(mult * 0.62f, false, new Vector2(_motor.FacingDir * 2.8f, 1.8f), box, centerOffsetX, bonusCrit);
                        if (stepCaptured == 5 && frameIdx == 1)
                        {
                            float baseAtk = (_progression != null ? _progression.Stats.attack : 12) * GetComboMultiplier();
                            Sprite dagSp = GetVfxSprite(WeaponClass.Dagger, 0);
                            Vector3 origin = transform.position + new Vector3(_motor.FacingDir * 0.75f, 0.92f, 0f);
                            PlayerSlashWave.Spawn(origin, RotateVec(new Vector2(_motor.FacingDir, 0f), 7f), 19f, baseAtk * 0.55f, 0.36f, new Color(0.28f, 1f, 0.72f, 0.95f), gameObject, true, false, new Vector2(0.85f, 0.85f), dagSp);
                            PlayerSlashWave.Spawn(origin, RotateVec(new Vector2(_motor.FacingDir, 0f), -7f), 19f, baseAtk * 0.55f, 0.36f, new Color(0.68f, 0.35f, 1f, 0.95f), gameObject, true, false, new Vector2(0.85f, 0.85f), dagSp);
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
                            landed = PerformOverlapHit(mult, false, new Vector2(_motor.FacingDir * (stepCaptured == 5 ? 5.8f : 3.8f), 2.4f), box, centerOffsetX);
                            if (stepCaptured == 5)
                            {
                                PlayerSlashWave.Spawn(spawnPos, new Vector2(_motor.FacingDir, 0f), 14.5f, atk * 0.68f, 0.34f,
                                    new Color(1f, 0.45f, 0.22f, 0.95f), gameObject, true, false, new Vector2(1.05f, 1.35f), GetVfxSprite(WeaponClass.Sword, 2));
                            }
                            break;

                        case WeaponClass.Axe:
                            bool axeBreak = stepCaptured == 5;
                            landed = PerformOverlapHit(mult, axeBreak, new Vector2(_motor.FacingDir * (axeBreak ? 7.4f : 4.8f), 3.0f), box, centerOffsetX);
                            if (axeBreak)
                            {
                                GameEvents.RaiseScreenShakeRequested(0.24f);
                                PlayerSlashWave.Spawn(spawnPos + Vector3.down * 0.15f, new Vector2(_motor.FacingDir, 0f), 11.5f, atk * 0.82f, 0.36f,
                                    new Color(1f, 0.48f, 0.12f, 0.96f), gameObject, true, true, new Vector2(1.25f, 1.45f), GetVfxSprite(WeaponClass.Axe, 2));
                            }
                            break;

                        case WeaponClass.Katana:
                            landed = PerformOverlapHit(mult * 1.04f, false, new Vector2(_motor.FacingDir * (stepCaptured == 5 ? 5.2f : 3.4f), 2.2f), box, centerOffsetX, 0.08f);
                            if (stepCaptured == 5)
                            {
                                PlayerSlashWave.Spawn(spawnPos, new Vector2(_motor.FacingDir, 0f), 18.5f, atk * 0.78f, 0.32f,
                                    new Color(0.55f, 0.95f, 1f, 0.96f), gameObject, true, false, new Vector2(1.25f, 1.25f), GetVfxSprite(WeaponClass.Katana, 2));
                            }
                            break;

                        case WeaponClass.Staff:
                            // Distinct Arcane Spellcasting 5-hit progression!
                            landed = PerformOverlapHit(mult * 0.45f, false, new Vector2(_motor.FacingDir * 2.5f, 1.8f), new Vector2(1.75f, 1.45f), 0.5f);
                            if (stepCaptured == 1 || stepCaptured == 2)
                            {
                                var orb = PlayerSlashWave.Spawn(spawnPos, new Vector2(_motor.FacingDir, stepCaptured == 2 ? 0.08f : 0f),
                                    13.5f, atk * (stepCaptured == 1 ? 0.78f : 0.86f), 0.78f,
                                    new Color(0.72f, 0.42f, 1f, 0.96f), gameObject, false, false, new Vector2(0.95f, 0.95f), GetVfxSprite(WeaponClass.Staff, 1));
                                orb.EnableHoming(8.5f);
                            }
                            else if (stepCaptured == 3)
                            {
                                Sprite orbSp = GetVfxSprite(WeaponClass.Staff, 1);
                                PlayerSlashWave.Spawn(spawnPos, RotateVec(new Vector2(_motor.FacingDir, 0f), 14f), 13.5f, atk * 0.62f, 0.78f,
                                    new Color(0.78f, 0.48f, 1f, 0.96f), gameObject, false, false, new Vector2(0.85f, 0.85f), orbSp).EnableHoming(9.5f);
                                PlayerSlashWave.Spawn(spawnPos, RotateVec(new Vector2(_motor.FacingDir, 0f), -14f), 13.5f, atk * 0.62f, 0.78f,
                                    new Color(0.52f, 0.78f, 1f, 0.96f), gameObject, false, false, new Vector2(0.85f, 0.85f), orbSp).EnableHoming(9.5f);
                            }
                            else if (stepCaptured == 4)
                            {
                                // 360-degree Arcane Pushback Nova
                                CombatVfxSpawner.SpawnMagicCircle(transform.position + Vector3.up * 0.45f, new Color(0.75f, 0.42f, 1f, 0.95f), 0.35f);
                                landed |= PerformRadialNovaHit(3.4f, 1.15f, 6.2f);
                            }
                            else // Step 5: Piercing Eclipse Starburst Beam
                            {
                                PlayerSlashWave.Spawn(spawnPos, new Vector2(_motor.FacingDir, 0f), 17.5f, atk * 1.25f, 0.55f,
                                    new Color(0.90f, 0.52f, 1f, 0.98f), gameObject, true, false, new Vector2(1.55f, 1.35f), GetVfxSprite(WeaponClass.Staff, 3));
                                CompleteFiveHitCombo();
                                _step5HitLanded = true;
                            }
                            break;

                        case WeaponClass.Crossbow:
                            // High-velocity mechanical bolt salvo using clean drawn comet-bolt sprite tinted metallic gold-steel!
                            Sprite boltSp = GetVfxSprite(WeaponClass.Crossbow, 1);
                            if (stepCaptured == 3)
                            {
                                StartCoroutine(CrossbowDoubleShotRoutine(atk * 0.66f, boltSp));
                            }
                            else if (stepCaptured == 5)
                            {
                                foreach (float deg in new[] { -10f, 0f, 10f })
                                {
                                    PlayerSlashWave.Spawn(spawnPos, RotateVec(new Vector2(_motor.FacingDir, 0f), deg),
                                        24f, atk * 0.72f, 0.55f, new Color(1f, 0.92f, 0.62f, 0.98f), gameObject, false, false, new Vector2(1.05f, 0.42f), boltSp);
                                }
                                CompleteFiveHitCombo();
                                _step5HitLanded = true;
                            }
                            else
                            {
                                float boltMult = stepCaptured == 4 ? 1.05f : (stepCaptured == 2 ? 0.92f : 0.82f);
                                PlayerSlashWave.Spawn(spawnPos, new Vector2(_motor.FacingDir, 0f),
                                    23f, atk * boltMult, 0.55f, new Color(1f, 0.92f, 0.62f, 0.98f), gameObject, false, false, new Vector2(1.05f, 0.42f), boltSp);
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

        private bool PerformRadialNovaHit(float radius, float multiplier, float pushForce)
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
                    proj.ReflectFromPlayer(gameObject);
                    landed = true;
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

            _heavyCooldownTimer = HeavyCooldownDuration;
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
                            // 裂地崩山斩: Heavy radial slam + bi-directional left & right fiery shockwaves
                            PerformRadialNovaHit(3.4f, mult * 1.25f, 8.2f);
                            GameEvents.RaiseScreenShakeRequested(0.42f);
                            Sprite axeSp = GetVfxSprite(WeaponClass.Axe, 2);
                            Vector3 floorPos = transform.position + Vector3.up * 0.62f;
                            PlayerSlashWave.Spawn(floorPos + Vector3.right * 0.6f, Vector2.right, 12.5f, baseAtk * 0.95f, 0.45f,
                                new Color(1f, 0.46f, 0.12f, 0.98f), gameObject, true, true, new Vector2(1.45f, 1.45f), axeSp);
                            PlayerSlashWave.Spawn(floorPos + Vector3.left * 0.6f, Vector2.left, 12.5f, baseAtk * 0.95f, 0.45f,
                                new Color(1f, 0.46f, 0.12f, 0.98f), gameObject, true, true, new Vector2(1.45f, 1.45f), axeSp);
                            break;

                        case WeaponClass.Katana:
                            // 居合·一闪: Dash-cut + 0.20s delayed twin silver cross-cut
                            PerformOverlapHit(mult * 1.15f, true, new Vector2(_motor.FacingDir * 6.0f, 3.2f), new Vector2(3.45f, 1.85f), 0.75f, 0.25f);
                            StartCoroutine(KatanaDelayedCrossCutRoutine(transform.position + new Vector3(_motor.FacingDir * 1.4f, 0.95f, 0f), baseAtk * 0.85f, _motor.FacingDir));
                            break;

                        case WeaponClass.Dagger:
                            // 暗影飞刃扇: 5-dagger piercing fan volley
                            Sprite dagSp = GetVfxSprite(WeaponClass.Dagger, 0);
                            foreach (float deg in new[] { -18f, -9f, 0f, 9f, 18f })
                            {
                                PlayerSlashWave.Spawn(origin, RotateVec(new Vector2(_motor.FacingDir, 0f), deg),
                                    20.5f, baseAtk * 0.52f, 0.45f, new Color(0.28f, 1f, 0.72f, 0.96f), gameObject, true, true, new Vector2(0.95f, 0.95f), dagSp);
                            }
                            break;

                        case WeaponClass.Staff:
                            // 星穹陨落法阵: Summons magic circle ahead + drops 3 angled exploding sky-meteors
                            Vector3 targetZone = transform.position + new Vector3(_motor.FacingDir * 3.8f, 0.35f, 0f);
                            CombatVfxSpawner.SpawnMagicCircle(targetZone, new Color(0.80f, 0.42f, 1f, 0.96f), 1.15f);
                            StartCoroutine(StaffMeteorStormRoutine(targetZone, baseAtk * 0.95f, _motor.FacingDir));
                            break;

                        case WeaponClass.Crossbow:
                            // 猎魔穿甲狙击: High-caliber 30u/s piercing golden-steel rail-bolt (guard-breaks at range!)
                            GameEvents.RaiseScreenShakeRequested(0.30f);
                            PlayerSlashWave.Spawn(origin, new Vector2(_motor.FacingDir, 0f), 30f, baseAtk * 1.75f, 0.65f,
                                new Color(1f, 0.92f, 0.48f, 0.98f), gameObject, true, true, new Vector2(1.65f, 0.55f), GetVfxSprite(WeaponClass.Crossbow, 1));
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

        private bool PerformOverlapHit(float multiplier, bool isHeavy, Vector2 knockback, Vector2 boxSize, float centerOffsetFactor, float bonusCritChance = 0f)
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
                bool crit = _nextHitGuaranteedCrit || Random.value < (stats.critChance + bonusCritChance);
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
