using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Progression;

namespace GothicRunner.Player
{
    /// <summary>
    /// High-mobility 2D parkour controller: Coyote Time, Jump Buffer, Double Jump,
    /// Wall Slide/Jump, Dash i-frames with afterimages, and One-Way Platform drop-through.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(SpriteSheetAnimator))]
    public class PlayerMotor2D : MonoBehaviour
    {
        [Header("Sprites")]
        public Sprite[] idleFrames;
        public Sprite[] runFrames;
        public Sprite[] jumpFrames;
        public Sprite[] fallFrames;
        public Sprite[] dashFrames;
        public Sprite[] hitFrames;

        [Header("Movement")]
        [SerializeField] private float baseMoveSpeed = 7.5f;
        [SerializeField] private float acceleration = 68f;
        [SerializeField] private float deceleration = 78f;

        public const float DefaultGravityScale = 3.55f;

        [Header("Jump & Parkour")]
        [SerializeField] private float jumpVelocity = 12.6f;
        [SerializeField] private float doubleJumpVelocity = 11.8f;
        [SerializeField] private float coyoteTime = 0.14f;
        [SerializeField] private float jumpBufferTime = 0.16f;
        [SerializeField] private float wallSlideMaxSpeed = -3.2f;
        [SerializeField] private Vector2 wallJumpForce = new Vector2(9.8f, 13.6f);

        [Header("Dash")]
        [SerializeField] private float dashSpeed = 19.5f;
        [SerializeField] private float dashDuration = 0.16f;
        [SerializeField] private float dashCooldown = 0.55f;
        [SerializeField] private float dashIframeDuration = 0.22f;

        [Header("Collision Layers")]
        [SerializeField] private LayerMask groundMask;
        [SerializeField] private LayerMask oneWayMask;

        private Rigidbody2D _rb;
        private BoxCollider2D _col;
        private SpriteSheetAnimator _anim;
        private SpriteRenderer _sr;
        private SpriteRimAndFlash _rim;
        private PlayerProgression _progression;
        private PlayerHealth _health;

        private float _inputX;
        private bool _isGrounded;
        private bool _wasGrounded;
        private bool _isWallSliding;
        private int _wallDir; // -1 left wall, +1 right wall
        private float _wallCoyoteTimer;
        private int _lastWallDir;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private int _airJumpsLeft = 1;
        private float _wallJumpLockTimer;
        private Vector3 _lastSafeGroundPos;

        private bool _isDashing;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private float _iframeTimer;
        private float _afterimageTimer;
        private int _dashDir = 1;

        private float _actionLockTimer;
        private float _hitAnimTimer;
        private bool _combatAnimActive;
        private float _dropThroughCooldown;
        private readonly HashSet<string> _modalLocks = new HashSet<string>();
        private bool _legacyInputBlocked;

        public bool IsGrounded => _isGrounded;
        public bool IsDashing => _isDashing;
        public bool IsInvulnerable => _iframeTimer > 0f;
        public Vector3 LastSafeGroundPos => _lastSafeGroundPos;
        public float DashCooldownRemaining => Mathf.Max(0f, _dashCooldownTimer);
        public float DashCooldownRatio => dashCooldown > 0.01f ? Mathf.Clamp01(_dashCooldownTimer / dashCooldown) : 0f;
        public int FacingDir => transform.localScale.x >= 0f ? 1 : -1;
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
        }

        public void ClearModalLocks()
        {
            _modalLocks.Clear();
            _legacyInputBlocked = false;
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;

            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = DefaultGravityScale;
            _col = GetComponent<BoxCollider2D>();
            _anim = GetComponent<SpriteSheetAnimator>();
            _sr = GetComponent<SpriteRenderer>();
            _rim = GetComponent<SpriteRimAndFlash>();
            _progression = GetComponent<PlayerProgression>();
            _health = GetComponent<PlayerHealth>();
            _lastSafeGroundPos = new Vector3(4f, 2.2f, 0f);

            if (groundMask.value == 0)
                groundMask = LayerMask.GetMask("Ground");
            if (oneWayMask.value == 0)
                oneWayMask = LayerMask.GetMask("OneWayPlatform");

            int pLayer = LayerMask.NameToLayer("Player");
            int eLayer = LayerMask.NameToLayer("Enemy");
            int projLayer = LayerMask.NameToLayer("Projectile");
            int owLayer = LayerMask.NameToLayer("OneWayPlatform");
            if (pLayer >= 0 && eLayer >= 0) Physics2D.IgnoreLayerCollision(pLayer, eLayer, true);
            if (eLayer >= 0) Physics2D.IgnoreLayerCollision(eLayer, eLayer, true);
            if (eLayer >= 0 && projLayer >= 0) Physics2D.IgnoreLayerCollision(eLayer, projLayer, true);
            if (owLayer >= 0 && projLayer >= 0) Physics2D.IgnoreLayerCollision(owLayer, projLayer, true);
        }

        public void SetCombatAnimationActive(bool active)
        {
            _combatAnimActive = active;
        }

        public void LockMovementForAttack(float duration)
        {
            _actionLockTimer = Mathf.Max(_actionLockTimer, duration);
        }

        public void TriggerHitStagger(float duration)
        {
            _hitAnimTimer = Mathf.Max(_hitAnimTimer, duration);
            _actionLockTimer = Mathf.Max(_actionLockTimer, duration * 0.7f);
            GetComponent<GothicRunner.Combat.PlayerCombat>()?.CancelAttackState();
            if (hitFrames != null && hitFrames.Length > 0)
                _anim.Play(hitFrames, 10f, false, null, null, true);
        }

        public void GrantInvulnerability(float duration)
        {
            _iframeTimer = Mathf.Max(_iframeTimer, duration);
        }

        public void RefundDashCooldown(float amount)
        {
            _dashCooldownTimer = Mathf.Max(0f, _dashCooldownTimer - amount);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_dashCooldownTimer > 0f) _dashCooldownTimer -= dt;
            if (_iframeTimer > 0f) _iframeTimer -= dt;
            if (_wallJumpLockTimer > 0f) _wallJumpLockTimer -= dt;
            if (_wallCoyoteTimer > 0f) _wallCoyoteTimer -= dt;
            if (_actionLockTimer > 0f) _actionLockTimer -= dt;
            if (_hitAnimTimer > 0f) _hitAnimTimer -= dt;
            if (_dropThroughCooldown > 0f) _dropThroughCooldown -= dt;

            if (transform.position.y < -3.5f && _health != null)
            {
                _health.HandleAbyssFall(_lastSafeGroundPos);
                return;
            }

            if (InputBlocked)
            {
                _inputX = 0f;
                UpdateAnimation();
                return;
            }

            float kbX = Input.GetAxisRaw("Horizontal");
            _inputX = Mathf.Abs(VirtualInput.HorizontalAxis) > 0.05f ? VirtualInput.HorizontalAxis : kbX;

            bool jumpDown = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || VirtualInput.ConsumeJumpPressed();
            bool downHeld = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || VirtualInput.DownHeld;
            bool downPressed = Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) || VirtualInput.ConsumeDropPressed();

            if (jumpDown)
            {
                if (downHeld && TryDropThroughOneWay())
                    return;
                _jumpBufferTimer = jumpBufferTime;
            }
            else if (downPressed)
            {
                if (_isGrounded && _dropThroughCooldown <= 0f)
                    TryDropThroughOneWay();
            }

            if (_jumpBufferTimer > 0f)
                _jumpBufferTimer -= dt;

            // Drain mobile jump release without cutting height so quick taps on phone always reach full height
            VirtualInput.ConsumeJumpReleased();
            if (Input.GetKeyUp(KeyCode.Space) && _rb.linearVelocity.y > 0f && !_isDashing)
                _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, _rb.linearVelocity.y * 0.68f);

            if ((Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.K) || VirtualInput.ConsumeDashPressed()) && _dashCooldownTimer <= 0f && !_isDashing)
                StartDash();

            if (_isDashing)
            {
                _dashTimer -= dt;
                _afterimageTimer -= dt;
                if (_afterimageTimer <= 0f)
                {
                    SpawnAfterimage();
                    _afterimageTimer = 0.035f;
                }
                if (_dashTimer <= 0f)
                {
                    _isDashing = false;
                    _rb.gravityScale = DefaultGravityScale;
                    _rb.linearVelocity = new Vector2(_dashDir * GetMoveSpeed() * 0.65f, 0f);
                }
            }
            else
            {
                CheckEnvironment();
                HandleJumpExecution();
                UpdateFacing();
            }

            UpdateAnimation();
        }

        private void FixedUpdate()
        {
            if (_isDashing)
            {
                _rb.linearVelocity = new Vector2(_dashDir * dashSpeed, 0f);
                return;
            }

            if (_wallJumpLockTimer > 0f)
                return;

            float speed = GetMoveSpeed();
            float targetVx = (_actionLockTimer > 0f) ? _inputX * speed * 0.35f : _inputX * speed;
            float accel = Mathf.Abs(targetVx) > 0.05f ? acceleration : deceleration;
            float newVx = Mathf.MoveTowards(_rb.linearVelocity.x, targetVx, accel * Time.fixedDeltaTime);
            float newVy = _rb.linearVelocity.y;

            if (_isWallSliding && newVy < wallSlideMaxSpeed)
                newVy = wallSlideMaxSpeed;

            _rb.linearVelocity = new Vector2(newVx, newVy);
        }

        private float GetMoveSpeed()
        {
            return _progression != null ? _progression.Stats.moveSpeed : baseMoveSpeed;
        }

        private void CheckEnvironment()
        {
            Bounds b = _col.bounds;
            Vector2 footSize = new Vector2(b.size.x * 0.85f, 0.10f);
            Vector2 footOrigin = new Vector2(b.center.x, b.min.y - 0.02f);

            LayerMask combinedGround = groundMask | oneWayMask;
            RaycastHit2D hitGround = Physics2D.BoxCast(footOrigin, footSize, 0f, Vector2.down, 0.06f, combinedGround);
            _isGrounded = hitGround.collider != null && _rb.linearVelocity.y <= 0.15f;

            if (_isGrounded)
            {
                _coyoteTimer = coyoteTime;
                _airJumpsLeft = 1;
                if (!_wasGrounded)
                    GameEvents.RaisePlayerLanded();

                // Record safe solid ground position when both left and right edges of feet have ground
                if (Physics2D.Raycast(new Vector2(b.center.x - 0.55f, b.min.y + 0.1f), Vector2.down, 0.4f, groundMask).collider != null &&
                    Physics2D.Raycast(new Vector2(b.center.x + 0.55f, b.min.y + 0.1f), Vector2.down, 0.4f, groundMask).collider != null)
                {
                    _lastSafeGroundPos = transform.position;
                }
            }
            else
            {
                _coyoteTimer -= Time.deltaTime;
            }
            _wasGrounded = _isGrounded;

            // Wall check against solid Ground (both slide and wall coyote time)
            _isWallSliding = false;
            _wallDir = 0;
            if (!_isGrounded)
            {
                Vector2 sideSize = new Vector2(0.10f, b.size.y * 0.65f);
                bool touchR = Physics2D.BoxCast(new Vector2(b.max.x, b.center.y), sideSize, 0f, Vector2.right, 0.08f, groundMask).collider != null;
                bool touchL = Physics2D.BoxCast(new Vector2(b.min.x, b.center.y), sideSize, 0f, Vector2.left, 0.08f, groundMask).collider != null;
                if (touchR) { _lastWallDir = 1; _wallCoyoteTimer = 0.16f; _airJumpsLeft = 1; }
                else if (touchL) { _lastWallDir = -1; _wallCoyoteTimer = 0.16f; _airJumpsLeft = 1; }

                if (_rb.linearVelocity.y <= 0.5f && ((touchR && _inputX > 0.1f) || (touchL && _inputX < -0.1f)))
                {
                    _isWallSliding = true;
                    _wallDir = touchR ? 1 : -1;
                }
            }
        }

        private void HandleJumpExecution()
        {
            if (_jumpBufferTimer <= 0f)
                return;

            if (_coyoteTimer > 0f)
            {
                _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, jumpVelocity);
                _coyoteTimer = 0f;
                _jumpBufferTimer = 0f;
                GameEvents.RaisePlayerJumped();
                GameEvents.RaiseSfxRequested(SfxId.Jump);
            }
            else if ((_isWallSliding && _wallDir != 0) || (_wallCoyoteTimer > 0f && _lastWallDir != 0))
            {
                int wDir = _wallDir != 0 ? _wallDir : _lastWallDir;
                _rb.linearVelocity = new Vector2(-wDir * wallJumpForce.x, wallJumpForce.y);
                transform.localScale = new Vector3(-wDir, 1f, 1f);
                _wallJumpLockTimer = 0.14f;
                _wallCoyoteTimer = 0f;
                _jumpBufferTimer = 0f;
                _airJumpsLeft = 1;
                GameEvents.RaisePlayerJumped();
                GameEvents.RaiseSfxRequested(SfxId.Jump);
            }
            else if (_airJumpsLeft > 0)
            {
                _airJumpsLeft--;
                _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, doubleJumpVelocity);
                _jumpBufferTimer = 0f;
                GameEvents.RaisePlayerJumped();
                GameEvents.RaiseSfxRequested(SfxId.Jump);
            }
        }

        private void StartDash()
        {
            GetComponent<GothicRunner.Combat.PlayerCombat>()?.CancelAttackState();
            _isDashing = true;
            _dashTimer = dashDuration;
            _dashCooldownTimer = dashCooldown;
            _iframeTimer = Mathf.Max(_iframeTimer, dashIframeDuration);
            _dashDir = Mathf.Abs(_inputX) > 0.1f ? (int)Mathf.Sign(_inputX) : FacingDir;
            transform.localScale = new Vector3(_dashDir, 1f, 1f);
            _rb.gravityScale = 0f;
            _rb.linearVelocity = new Vector2(_dashDir * dashSpeed, 0f);
            _afterimageTimer = 0f;
            _rim?.TriggerTemporaryRim(new Color(0.4f, 0.95f, 1f, 0.85f), dashIframeDuration);
            GameEvents.RaisePlayerDashed();
            GameEvents.RaiseSfxRequested(SfxId.Dash);
        }

        private bool TryDropThroughOneWay()
        {
            Bounds b = _col.bounds;
            Collider2D plat = Physics2D.OverlapBox(new Vector2(b.center.x, b.min.y - 0.08f), new Vector2(b.size.x * 0.8f, 0.18f), 0f, oneWayMask);
            if (plat == null)
                return false;

            _dropThroughCooldown = 0.30f;
            StartCoroutine(IgnorePlatformTemporarily(plat));
            return true;
        }

        private IEnumerator IgnorePlatformTemporarily(Collider2D plat)
        {
            Physics2D.IgnoreCollision(_col, plat, true);
            yield return new WaitForSeconds(0.28f);
            if (_col != null && plat != null)
                Physics2D.IgnoreCollision(_col, plat, false);
        }

        private void UpdateFacing()
        {
            if (_actionLockTimer > 0f || _wallJumpLockTimer > 0f)
                return;
            if (_inputX > 0.1f)
                transform.localScale = new Vector3(1f, 1f, 1f);
            else if (_inputX < -0.1f)
                transform.localScale = new Vector3(-1f, 1f, 1f);
        }

        private void UpdateAnimation()
        {
            if (_combatAnimActive || _hitAnimTimer > 0f)
                return;

            if (_isDashing)
                _anim.Play(dashFrames, 16f, false);
            else if (!_isGrounded)
            {
                if (_rb.linearVelocity.y > 0.4f)
                    _anim.Play(jumpFrames, 10f, false);
                else
                    _anim.Play(fallFrames, 10f, false);
            }
            else if (Mathf.Abs(_inputX) > 0.1f)
                _anim.Play(runFrames, 12f, true);
            else
                _anim.Play(idleFrames, 7f, true);
        }

        private void SpawnAfterimage()
        {
            if (_sr == null || _sr.sprite == null)
                return;
            var ghost = new GameObject("DashGhost");
            ghost.transform.position = transform.position;
            ghost.transform.localScale = transform.localScale;
            var sr = ghost.AddComponent<SpriteRenderer>();
            sr.sprite = _sr.sprite;
            sr.sortingLayerID = _sr.sortingLayerID;
            sr.sortingOrder = _sr.sortingOrder - 2;
            sr.color = new Color(0.35f, 0.85f, 1f, 0.55f);
            ghost.AddComponent<FadeAndDestroy>();
        }
    }

    public class FadeAndDestroy : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private float _alpha = 0.55f;
        private void Awake() => _sr = GetComponent<SpriteRenderer>();
        private void Update()
        {
            _alpha -= Time.deltaTime * 2.8f;
            if (_alpha <= 0f) { Destroy(gameObject); return; }
            if (_sr != null) _sr.color = new Color(0.35f, 0.85f, 1f, _alpha);
        }
    }
}
