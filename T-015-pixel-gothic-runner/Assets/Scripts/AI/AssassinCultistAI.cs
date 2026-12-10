using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    /// <summary>
    /// Fast shadow assassin that telegraphs a blink-step behind the player and strikes.
    /// </summary>
    public class AssassinCultistAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;

        [SerializeField] private float moveSpeed = 6.2f;
        [SerializeField] private float blinkTriggerRange = 4.6f;
        [SerializeField] private int strikeDamage = 24;

        private enum State { Patrol, Stalk, BlinkWindup, Recover }
        private State _state = State.Patrol;
        private float _timer;
        private Vector3 _spawnPos;
        private int _patrolDir = 1;

        protected override void Awake()
        {
            maxHp = 115;
            expReward = 85;
            enemyTitle = "暗影割喉者";
            aggroRange = 14f;
            base.Awake();
            _spawnPos = transform.position;
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsStaggered) return;
            if (PlayerTarget == null) { Anim.Play(idleFrames, 6f, true); return; }

            float dist = Vector2.Distance(transform.position, PlayerTarget.position);
            bool inAggro = dist <= aggroRange && Mathf.Abs(PlayerTarget.position.y - transform.position.y) < 4.5f;
            SetCombatAggro(inAggro);

            switch (_state)
            {
                case State.Patrol:
                    if (inAggro) { _state = State.Stalk; break; }
                    if (Mathf.Abs(transform.position.x - _spawnPos.x) > 2.6f) _patrolDir = -_patrolDir;
                    transform.localScale = new Vector3(_patrolDir, 1f, 1f);
                    Rb.linearVelocity = new Vector2(_patrolDir * moveSpeed * 0.4f, Rb.linearVelocity.y);
                    Anim.Play(moveFrames, 8f, true);
                    break;

                case State.Stalk:
                    if (!inAggro) { _state = State.Patrol; break; }
                    FaceTarget();
                    if (dist <= blinkTriggerRange)
                    {
                        _state = State.BlinkWindup;
                        _timer = 0.40f;
                        Rb.linearVelocity = Vector2.zero;
                        ShowTelegraph(true, "瞬斩!");
                        Rim?.TriggerTemporaryRim(new Color(0.85f, 0.2f, 1f, 0.95f), 0.40f);
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        Rb.linearVelocity = new Vector2(dir * moveSpeed, Rb.linearVelocity.y);
                        Anim.Play(moveFrames, 11f, true);
                    }
                    break;

                case State.BlinkWindup:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        ExecuteBlinkStrike();
                        _state = State.Recover;
                        _timer = 0.95f;
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(Mathf.MoveTowards(Rb.linearVelocity.x, 0f, 18f * Time.deltaTime), Rb.linearVelocity.y);
                    if (_timer <= 0f) _state = State.Stalk;
                    break;
            }
        }

        private void ExecuteBlinkStrike()
        {
            if (PlayerTarget == null) return;
            float behindDir = -Mathf.Sign(PlayerTarget.localScale.x);
            if (Mathf.Approximately(behindDir, 0f)) behindDir = -1f;
            Vector3 candidate = PlayerTarget.position + new Vector3(behindDir * 1.3f, 0.1f, 0f);
            int groundMask = LayerMask.GetMask("Ground");
            var groundHit = Physics2D.Raycast(candidate + Vector3.up * 1.2f, Vector2.down, 2.5f, groundMask);
            if (groundHit.collider != null && !Physics2D.OverlapCircle(candidate + Vector3.up * 0.6f, 0.28f, groundMask))
            {
                CombatVfxSpawner.SpawnBurst(transform.position + Vector3.up * 0.7f, new Color(0.75f, 0.25f, 1f, 1f), 6);
                transform.position = new Vector3(candidate.x, groundHit.point.y + 0.05f, 0f);
                CombatVfxSpawner.SpawnBurst(transform.position + Vector3.up * 0.7f, new Color(1f, 0.25f, 0.65f, 1f), 6);
            }

            FaceTarget();
            if (attackFrames != null && attackFrames.Length > 0)
                Anim.Play(attackFrames, 12f, false, null, null, true);
            GameEvents.RaiseSfxRequested(SfxId.SlashLight);

            if (Vector2.Distance(transform.position, PlayerTarget.position) <= 2.3f)
            {
                float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                {
                    amount = strikeDamage * damageMultiplier,
                    knockback = new Vector2(dir * 6f, 3.2f),
                    hitPoint = PlayerTarget.position + Vector3.up * 0.8f,
                    attacker = gameObject,
                    isParryable = true
                });
            }
        }

        protected override void OnDamaged(DamageInfo info)
        {
            if (hitFrames != null && hitFrames.Length > 0)
                Anim.Play(hitFrames, 10f, false, null, null, true);
        }

        protected override void OnStaggerEnded() => _state = State.Stalk;

        protected override void Die()
        {
            base.Die();
            Anim.Play(deathFrames, 8f, false, null, null, true);
        }
    }
}
