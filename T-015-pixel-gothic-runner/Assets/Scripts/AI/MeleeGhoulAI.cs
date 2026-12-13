using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    public class MeleeGhoulAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;

        [Header("Tuning")]
        [SerializeField] private float moveSpeed = 4.1f;
        [SerializeField] private float attackRange = 1.65f;
        [SerializeField] private int attackDamage = 26;
        [SerializeField] private float windupDuration = 0.44f;
        [SerializeField] private float recoverDuration = 0.50f;

        private enum State { Patrol, Chase, Windup, Recover }
        private State _state = State.Patrol;
        private float _stateTimer;
        private Vector3 _spawnPos;
        private int _patrolDir = 1;

        protected override void Awake()
        {
            maxHp = 88;
            expReward = 35;
            enemyTitle = "腐朽食尸鬼";
            base.Awake();
            _spawnPos = transform.position;
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsStaggered) return;
            if (PlayerTarget == null)
            {
                Anim.Play(idleFrames, 6f, true);
                return;
            }

            float dist = Vector2.Distance(transform.position, PlayerTarget.position);
            bool inAggro = dist <= aggroRange && Mathf.Abs(PlayerTarget.position.y - transform.position.y) < 4.5f;
            SetCombatAggro(inAggro);

            switch (_state)
            {
                case State.Patrol:
                    if (inAggro) { _state = State.Chase; break; }
                    if (Mathf.Abs(transform.position.x - _spawnPos.x) > 2.4f || !HasGroundAhead(_patrolDir))
                        _patrolDir = -_patrolDir;
                    transform.localScale = new Vector3(_patrolDir, 1f, 1f);
                    Rb.linearVelocity = new Vector2(_patrolDir * (moveSpeed * 0.45f), Rb.linearVelocity.y);
                    Anim.Play(moveFrames, 7f, true);
                    break;

                case State.Chase:
                    if (!inAggro) { _state = State.Patrol; break; }
                    FaceTarget();
                    if (dist <= attackRange)
                    {
                        _state = State.Windup;
                        _stateTimer = windupDuration;
                        Rb.linearVelocity = new Vector2(0f, Rb.linearVelocity.y);
                        ShowTelegraph(true, "!");
                        Rim?.TriggerTemporaryRim(new Color(1f, 0.35f, 0.15f, 0.9f), windupDuration);
                        if (attackFrames != null && attackFrames.Length >= 2)
                            Anim.Play(new[] { attackFrames[0], attackFrames[1] }, 4f, false, null, null, true);
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        float vx = HasGroundAhead((int)dir) ? dir * moveSpeed : 0f;
                        Rb.linearVelocity = new Vector2(vx, Rb.linearVelocity.y);
                        Anim.Play(vx != 0f ? moveFrames : idleFrames, 9f, true);
                    }
                    break;

                case State.Windup:
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        ShowTelegraph(false);
                        ExecuteStrike();
                        _state = State.Recover;
                        _stateTimer = recoverDuration;
                    }
                    break;

                case State.Recover:
                    _stateTimer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(0f, Rb.linearVelocity.y);
                    if (_stateTimer <= 0f)
                        _state = State.Chase;
                    break;
            }
        }

        private bool HasGroundAhead(int dir)
        {
            Vector2 origin = (Vector2)transform.position + new Vector2(dir * 0.65f, 0.25f);
            return Physics2D.Raycast(origin, Vector2.down, 0.8f, LayerMask.GetMask("Ground", "OneWayPlatform")).collider != null;
        }

        private void ExecuteStrike()
        {
            if (attackFrames != null && attackFrames.Length >= 4)
                Anim.Play(new[] { attackFrames[2], attackFrames[3] }, 10f, false, null, null, true);

            if (PlayerTarget == null) return;
            float dx = PlayerTarget.position.x - transform.position.x;
            float dy = Mathf.Abs(PlayerTarget.position.y - transform.position.y);
            if (Mathf.Abs(dx) <= attackRange + 0.45f && dy <= 1.6f)
            {
                var dmg = PlayerTarget.GetComponent<IDamageable>();
                dmg?.TakeDamage(new DamageInfo
                {
                    amount = attackDamage * damageMultiplier,
                    knockback = new Vector2(Mathf.Sign(dx) * 5.2f, 3.2f),
                    hitPoint = PlayerTarget.position + Vector3.up * 0.8f,
                    attacker = gameObject,
                    isParryable = true
                });
            }
        }

        protected override void OnDamaged(DamageInfo info)
        {
            // Attack Commitment Poise: light attacks do NOT cancel an active windup — must Dodge, Jump, Parry, or Heavy-break!
            if (_state == State.Windup && !info.isHeavy)
                return;
            _state = State.Recover;
            _stateTimer = 0.25f;
            ShowTelegraph(false);
            Anim.Play(hitFrames, 10f, false, null, null, true);
        }

        protected override void OnStaggerEnded()
        {
            _state = State.Chase;
        }

        protected override void Die()
        {
            base.Die();
            Anim.Play(deathFrames, 8f, false, null, () => Destroy(gameObject, 1.4f), true);
        }
    }
}
