using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    public class ShieldSkeletonAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;

        [SerializeField] private float moveSpeed = 2.6f;
        [SerializeField] private float attackRange = 1.75f;
        [SerializeField] private int attackDamage = 25;

        private enum State { Patrol, Chase, Windup, Recover }
        private State _state = State.Patrol;
        private float _timer;
        private float _guardBrokenTimer;
        private Vector3 _spawnPos;
        private int _patrolDir = 1;

        public bool IsGuardBroken => _guardBrokenTimer > 0f;

        protected override void Awake()
        {
            maxHp = 120;
            expReward = 55;
            enemyTitle = "骸骨盾卫";
            base.Awake();
            _spawnPos = transform.position;
        }

        public override bool TakeDamage(DamageInfo info)
        {
            if (IsDead) return false;
            bool frontal = info.attacker != null &&
                Mathf.Sign(info.attacker.transform.position.x - transform.position.x) == Mathf.Sign(transform.localScale.x);

            if (frontal && !info.isHeavy && !IsGuardBroken && !IsStaggered)
            {
                info.amount = Mathf.Max(2f, info.amount * 0.28f);
                info.knockback *= 0.25f;
                GameEvents.RaiseSfxRequested(SfxId.ParryClang);
                Rim?.TriggerTemporaryRim(new Color(0.75f, 0.85f, 1f, 0.9f), 0.16f);
            }
            else if (info.isHeavy && !IsGuardBroken)
            {
                _guardBrokenTimer = 1.8f;
                ApplyParryStagger(1.35f);
                GameEvents.RaiseBannerMessage("重击破防！骸骨盾卫陷入硬直");
            }
            return base.TakeDamage(info);
        }

        protected override void Update()
        {
            base.Update();
            if (_guardBrokenTimer > 0f) _guardBrokenTimer -= Time.deltaTime;
            if (IsDead || IsStaggered) return;
            if (PlayerTarget == null) { Anim.Play(idleFrames, 6f, true); return; }

            float dist = Vector2.Distance(transform.position, PlayerTarget.position);
            bool inAggro = dist <= aggroRange && Mathf.Abs(PlayerTarget.position.y - transform.position.y) < 4.5f;
            SetCombatAggro(inAggro);

            switch (_state)
            {
                case State.Patrol:
                    if (inAggro) { _state = State.Chase; break; }
                    if (Mathf.Abs(transform.position.x - _spawnPos.x) > 2.2f) _patrolDir = -_patrolDir;
                    transform.localScale = new Vector3(_patrolDir, 1f, 1f);
                    Rb.linearVelocity = new Vector2(_patrolDir * moveSpeed * 0.5f, Rb.linearVelocity.y);
                    Anim.Play(moveFrames, 6f, true);
                    break;

                case State.Chase:
                    if (!inAggro) { _state = State.Patrol; break; }
                    FaceTarget();
                    if (dist <= attackRange)
                    {
                        _state = State.Windup;
                        _timer = 0.56f;
                        Rb.linearVelocity = Vector2.zero;
                        ShowTelegraph(true, "盾击!");
                        Rim?.TriggerTemporaryRim(new Color(1f, 0.45f, 0.18f, 0.9f), 0.56f);
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        Rb.linearVelocity = new Vector2(dir * moveSpeed, Rb.linearVelocity.y);
                        Anim.Play(moveFrames, 7f, true);
                    }
                    break;

                case State.Windup:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        if (attackFrames != null && attackFrames.Length >= 2)
                            Anim.Play(attackFrames, 9f, false, null, null, true);
                        if (Vector2.Distance(transform.position, PlayerTarget.position) <= attackRange + 0.5f)
                        {
                            PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                            {
                                amount = attackDamage * damageMultiplier,
                                knockback = new Vector2(Mathf.Sign(PlayerTarget.position.x - transform.position.x) * 6f, 3.5f),
                                hitPoint = PlayerTarget.position + Vector3.up * 0.8f,
                                attacker = gameObject,
                                isParryable = true
                            });
                        }
                        _state = State.Recover;
                        _timer = 0.75f;
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(0f, Rb.linearVelocity.y);
                    if (_timer <= 0f) _state = State.Chase;
                    break;
            }
        }

        protected override void OnDamaged(DamageInfo info) => Anim.Play(hitFrames, 10f, false, null, null, true);
        protected override void OnStaggerEnded() => _state = State.Chase;
        protected override void Die()
        {
            base.Die();
            Anim.Play(deathFrames, 8f, false, null, () => Destroy(gameObject, 1.3f), true);
        }
    }
}
