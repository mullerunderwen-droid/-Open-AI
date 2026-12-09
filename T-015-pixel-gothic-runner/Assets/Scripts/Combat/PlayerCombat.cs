using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using GothicRunner.Core;
using GothicRunner.Player;
using GothicRunner.Progression;

namespace GothicRunner.Combat
{
    /// <summary>
    /// 3-hit light combo, heavy / air plunge cleave, and timed parry/deflect with hitstop & juice.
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
        private SpriteSheetAnimator _anim;
        private SpriteRimAndFlash _rim;
        private Rigidbody2D _rb;

        public const float HeavyHoldThreshold = 0.26f;

        private bool _isAttacking;
        private bool _isCurrentSwingHeavy;
        private float _attackWatchdog;
        private int _comboStep;
        private float _comboResetTimer;
        private bool _comboBuffered;
        private bool _isPlunging;

        private bool _trackingHold;
        private float _holdTimer;
        private bool _heavyTriggeredThisHold;

        private float _parryActiveTimer;
        private float _parryCooldownTimer;
        private readonly HashSet<Collider2D> _hitThisSwing = new HashSet<Collider2D>();
        private readonly HashSet<string> _modalLocks = new HashSet<string>();
        private bool _legacyInputBlocked;

        public bool IsAttacking => _isAttacking;
        public bool IsHeavyAttacking => _isAttacking && _isCurrentSwingHeavy;
        public bool IsParrying => _parryActiveTimer > 0f;
        public float ParryCooldownRemaining => Mathf.Max(0f, _parryCooldownTimer);
        public float ParryCooldownRatio => Mathf.Clamp01(_parryCooldownTimer / 0.55f);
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
            if (_motor != null) _motor.SetCombatAnimationActive(false);
        }

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor2D>();
            _health = GetComponent<PlayerHealth>();
            _progression = GetComponent<PlayerProgression>();
            _anim = GetComponent<SpriteSheetAnimator>();
            _rim = GetComponent<SpriteRimAndFlash>();
            _rb = GetComponent<Rigidbody2D>();

            if (enemyMask.value == 0)
                enemyMask = LayerMask.GetMask("Enemy", "Projectile");
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_comboResetTimer > 0f)
            {
                _comboResetTimer -= dt;
                if (_comboResetTimer <= 0f)
                    _comboStep = 0;
            }
            if (_parryActiveTimer > 0f) _parryActiveTimer -= dt;
            if (_parryCooldownTimer > 0f) _parryCooldownTimer -= dt;

            // Watchdog: guarantees _isAttacking can NEVER deadlock if an animation is interrupted
            if (_isAttacking)
            {
                _attackWatchdog += dt;
                float maxDur = _isPlunging ? 1.6f : 0.58f;
                if (_attackWatchdog > maxDur || (!_isPlunging && _anim != null && !_anim.IsPlaying))
                {
                    CancelAttackState();
                }
            }

            if (_isPlunging)
            {
                _rb.linearVelocity = new Vector2(_rb.linearVelocity.x * 0.5f, -22f);
                PerformOverlapHit(1.75f, true, new Vector2(_motor.FacingDir * 6.5f, 4f));
                if (_motor.IsGrounded)
                {
                    _isPlunging = false;
                    _isAttacking = false;
                    _isCurrentSwingHeavy = false;
                    _attackWatchdog = 0f;
                    _motor.SetCombatAnimationActive(false);
                    PerformOverlapHit(1.85f, true, new Vector2(_motor.FacingDir * 7f, 4.5f));
                    GameEvents.RaiseScreenShakeRequested(0.32f);
                    GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                }
                return;
            }

            if (InputBlocked || _motor.IsDashing)
            {
                VirtualInput.AttackChargeProgress = 0f;
                return;
            }

            bool allowMouse = IsMouseAttackAllowed();

            if ((Input.GetKeyDown(KeyCode.L) || Input.GetKeyDown(KeyCode.Q) || VirtualInput.ConsumeParryPressed()) && _parryCooldownTimer <= 0f && !_isAttacking)
            {
                StartParry();
                return;
            }

            if (Input.GetKeyDown(KeyCode.U) || (allowMouse && Input.GetMouseButtonDown(1)) || VirtualInput.ConsumeHeavyAttackPressed())
            {
                if (!_isAttacking)
                    StartHeavyOrPlunge();
                return;
            }

            if (VirtualInput.ConsumeLightAttackPressed())
            {
                if (!_motor.IsGrounded && (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || VirtualInput.DownHeld) && !_isAttacking)
                    StartHeavyOrPlunge();
                else if (_isAttacking)
                    _comboBuffered = true;
                else
                    StartLightAttack();
                return;
            }

            // Unified Short-Press Light / Long-Press Heavy (Mobile Attack Medallion + Keyboard J / Left Mouse)
            bool holdDown = Input.GetKeyDown(KeyCode.J) || (allowMouse && Input.GetMouseButtonDown(0)) || VirtualInput.ConsumeAttackPointerDown();
            bool holdActive = Input.GetKey(KeyCode.J) || (allowMouse && Input.GetMouseButton(0)) || VirtualInput.AttackPointerHeld;
            bool holdUp = Input.GetKeyUp(KeyCode.J) || (allowMouse && Input.GetMouseButtonUp(0)) || VirtualInput.ConsumeAttackPointerUp();

            if (holdDown)
            {
                if (!_motor.IsGrounded && (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || VirtualInput.DownHeld) && !_isAttacking)
                {
                    _trackingHold = false;
                    _heavyTriggeredThisHold = true;
                    VirtualInput.AttackChargeProgress = 0f;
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
                VirtualInput.AttackChargeProgress = Mathf.Clamp01(_holdTimer / HeavyHoldThreshold);
                if (_holdTimer > 0.12f)
                    _rim?.TriggerTemporaryRim(new Color(1f, 0.72f, 0.18f, 0.7f), 0.08f);

                if (_holdTimer >= HeavyHoldThreshold && !_heavyTriggeredThisHold)
                {
                    _heavyTriggeredThisHold = true;
                    _trackingHold = false;
                    VirtualInput.AttackChargeProgress = 0f;
                    _comboBuffered = false;
                    StartHeavyOrPlunge();
                }
            }
            else if (_trackingHold && (holdUp || !holdActive))
            {
                _trackingHold = false;
                VirtualInput.AttackChargeProgress = 0f;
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
            _parryActiveTimer = 0.24f;
            _parryCooldownTimer = 0.55f;
            _rim?.TriggerTemporaryRim(new Color(1f, 0.85f, 0.28f, 0.95f), 0.24f);
            GameEvents.RaiseSfxRequested(SfxId.SlashLight);
        }

        public bool TryParryIncoming(DamageInfo info)
        {
            if (_parryActiveTimer <= 0f || !info.isParryable)
                return false;

            _parryActiveTimer = 0f;
            _parryCooldownTimer = 0.08f; // refund cooldown on success
            _motor?.GrantInvulnerability(0.45f);
            _rim?.TriggerTemporaryRim(new Color(1f, 0.92f, 0.35f, 1f), 0.35f);
            GameEvents.RaiseParrySucceeded(info.attacker);
            GameEvents.RaiseHitstopRequested(0.09f);
            GameEvents.RaiseScreenShakeRequested(0.28f);
            GameEvents.RaiseSfxRequested(SfxId.ParryClang);
            GameEvents.RaiseBannerMessage("完美弹反！");
            return true;
        }

        private void StartLightAttack()
        {
            _isAttacking = true;
            _isCurrentSwingHeavy = false;
            _attackWatchdog = 0f;
            _comboBuffered = false;
            _hitThisSwing.Clear();
            _motor.SetCombatAnimationActive(true);
            _motor.LockMovementForAttack(0.20f);

            _comboStep = (_comboStep % 3) + 1;
            _comboResetTimer = 0.65f;

            Sprite[] frames = _comboStep == 1 ? attack1Frames : (_comboStep == 2 ? attack2Frames : attack3Frames);
            float mult = _comboStep == 1 ? 1.0f : (_comboStep == 2 ? 1.18f : 1.45f);
            float fps = _comboStep == 3 ? 15f : 16f;

            if (_motor.IsGrounded && _rb != null)
                _rb.linearVelocity = new Vector2(_motor.FacingDir * 3.8f, _rb.linearVelocity.y);

            GameEvents.RaiseSfxRequested(SfxId.SlashLight);

            _anim.Play(frames, fps, false,
                frameIdx =>
                {
                    if (frameIdx == 1)
                        PerformOverlapHit(mult, false, new Vector2(_motor.FacingDir * 4.2f, 2.5f));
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
                _isPlunging = true;
                _anim.Play(heavyAttackFrames, 14f, false, null, null, true);
                GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                return;
            }

            _motor.LockMovementForAttack(0.36f);
            GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);

            float mult = _progression != null ? _progression.Stats.heavyMultiplier : 1.85f;
            _anim.Play(heavyAttackFrames, 12f, false,
                frameIdx =>
                {
                    if (frameIdx == 2)
                        PerformOverlapHit(mult, true, new Vector2(_motor.FacingDir * 8.2f, 4.2f));
                },
                () =>
                {
                    _isAttacking = false;
                    _isCurrentSwingHeavy = false;
                    _attackWatchdog = 0f;
                    _motor.SetCombatAnimationActive(false);
                }, true);
        }

        private void PerformOverlapHit(float multiplier, bool isHeavy, Vector2 knockback)
        {
            Vector2 center = (Vector2)transform.position + new Vector2(_motor.FacingDir * (attackRange * 0.65f), 0.9f);
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, attackBoxSize, 0f, enemyMask);

            bool landedAny = false;
            foreach (var col in hits)
            {
                if (col == null || _hitThisSwing.Contains(col))
                    continue;
                _hitThisSwing.Add(col);

                // Reflect enemy projectile if hit by swing or parry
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

                RuntimeStats stats = _progression != null ? _progression.Stats : new RuntimeStats { attack = 24, critChance = 0.1f, bossDamageMultiplier = 1f };
                bool crit = Random.value < stats.critChance;
                float dmg = stats.attack * multiplier * (crit ? 1.5f : 1f);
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
                    if (stats.lifestealOnHit > 0)
                        _health?.Heal(stats.lifestealOnHit);
                }
            }

            if (landedAny)
            {
                GameEvents.RaiseHitstopRequested(isHeavy ? 0.08f : 0.045f);
                GameEvents.RaiseScreenShakeRequested(isHeavy ? 0.34f : 0.16f);
                GameEvents.RaiseSfxRequested(SfxId.HitEnemy);
            }
        }
    }
}
