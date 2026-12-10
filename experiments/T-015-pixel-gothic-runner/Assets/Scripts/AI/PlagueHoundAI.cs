using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    public class PlagueHoundAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;

        [SerializeField] private float runSpeed = 5.6f;
        [SerializeField] private float pounceRange = 4.0f;
        [SerializeField] private int pounceDamage = 21;

        private enum State { Patrol, Stalk, Crouch, Pounce, Recover }
        private State _state = State.Patrol;
        private float _timer;
        private float _pounceDir = 1f;
        private Vector3 _spawnPos;
        private int _patrolDir = 1;

        protected override void Awake()
        {
            maxHp = 72;
            expReward = 45;
            enemyTitle = "瘟疫猎犬";
            aggroRange = 13f;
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
                    if (Mathf.Abs(transform.position.x - _spawnPos.x) > 3f) _patrolDir = -_patrolDir;
                    transform.localScale = new Vector3(_patrolDir, 1f, 1f);
                    Rb.linearVelocity = new Vector2(_patrolDir * runSpeed * 0.45f, Rb.linearVelocity.y);
                    Anim.Play(moveFrames, 8f, true);
                    break;

                case State.Stalk:
                    if (!inAggro) { _state = State.Patrol; break; }
                    FaceTarget();
                    if (dist <= pounceRange)
                    {
                        _state = State.Crouch;
                        _timer = 0.42f;
                        _pounceDir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        Rb.linearVelocity = Vector2.zero;
                        ShowTelegraph(true, "扑咬!");
                        Rim?.TriggerTemporaryRim(new Color(0.35f, 1f, 0.55f, 0.95f), 0.42f);
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        Rb.linearVelocity = new Vector2(dir * runSpeed, Rb.linearVelocity.y);
                        Anim.Play(moveFrames, 11f, true);
                    }
                    break;

                case State.Crouch:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        _state = State.Pounce;
                        _timer = 0.34f;
                        Rb.linearVelocity = new Vector2(_pounceDir * 13.5f, 4.2f);
                        if (attackFrames != null && attackFrames.Length > 0)
                            Anim.Play(attackFrames, 10f, false, null, null, true);
                    }
                    break;

                case State.Pounce:
                    _timer -= Time.deltaTime;
                    if (Vector2.Distance(transform.position, PlayerTarget.position) < 1.35f)
                    {
                        PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                        {
                            amount = pounceDamage * damageMultiplier,
                            knockback = new Vector2(_pounceDir * 5.8f, 3.0f),
                            hitPoint = PlayerTarget.position + Vector3.up * 0.6f,
                            attacker = gameObject,
                            isParryable = true
                        });
                        _state = State.Recover;
                        _timer = 0.72f;
                    }
                    else if (_timer <= 0f)
                    {
                        _state = State.Recover;
                        _timer = 0.65f;
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(0f, Rb.linearVelocity.y);
                    if (_timer <= 0f) _state = State.Stalk;
                    break;
            }
        }

        protected override void OnDamaged(DamageInfo info) => Anim.Play(hitFrames, 10f, false, null, null, true);
        protected override void OnStaggerEnded() => _state = State.Stalk;
        protected override void Die()
        {
            base.Die();
            Anim.Play(deathFrames, 8f, false, null, () => Destroy(gameObject, 1.2f), true);
        }
    }
}
