using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    public class FlyingGargoyleAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;

        [SerializeField] private float hoverSpeed = 4.2f;
        [SerializeField] private float diveSpeed = 12.5f;
        [SerializeField] private int diveDamage = 22;

        private enum State { Hover, Windup, Dive, Recover }
        private State _state = State.Hover;
        private float _timer;
        private Vector3 _homePos;
        private Vector2 _diveDir;

        protected override void Awake()
        {
            maxHp = 76;
            expReward = 45;
            enemyTitle = "石像鬼蝠";
            aggroRange = 13f;
            base.Awake();
            _homePos = transform.position;
            if (Rb != null) Rb.gravityScale = 0f;
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsStaggered) return;
            if (PlayerTarget == null) { Anim.Play(idleFrames, 7f, true); return; }

            float dist = Vector2.Distance(transform.position, PlayerTarget.position);
            bool inAggro = dist <= aggroRange;
            SetCombatAggro(inAggro);

            switch (_state)
            {
                case State.Hover:
                    Anim.Play(moveFrames, 9f, true);
                    if (!inAggro)
                    {
                        Vector3 target = _homePos + new Vector3(Mathf.Sin(Time.time * 1.6f) * 2.2f, Mathf.Cos(Time.time * 2.2f) * 0.6f, 0f);
                        Rb.linearVelocity = (target - transform.position) * 2.2f;
                        break;
                    }
                    FaceTarget();
                    Vector3 perch = PlayerTarget.position + new Vector3(Mathf.Sign(transform.position.x - PlayerTarget.position.x) * 3.8f, 3.2f, 0f);
                    Rb.linearVelocity = Vector2.ClampMagnitude((perch - transform.position) * 3f, hoverSpeed);
                    if (dist < 6.5f)
                    {
                        _state = State.Windup;
                        _timer = 0.55f;
                        Rb.linearVelocity = Vector2.zero;
                        ShowTelegraph(true, "俯冲!");
                        Rim?.TriggerTemporaryRim(new Color(1f, 0.35f, 0.2f, 0.95f), 0.55f);
                    }
                    break;

                case State.Windup:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        _diveDir = ((PlayerTarget.position + Vector3.up * 0.7f) - transform.position).normalized;
                        _state = State.Dive;
                        _timer = 0.45f;
                        if (attackFrames != null && attackFrames.Length >= 2)
                            Anim.Play(attackFrames, 10f, false, null, null, true);
                    }
                    break;

                case State.Dive:
                    Rb.linearVelocity = _diveDir * diveSpeed;
                    _timer -= Time.deltaTime;
                    if (Vector2.Distance(transform.position, PlayerTarget.position + Vector3.up * 0.8f) < 1.35f)
                    {
                        PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                        {
                            amount = diveDamage * damageMultiplier,
                            knockback = new Vector2(Mathf.Sign(_diveDir.x) * 5.5f, 3.2f),
                            hitPoint = PlayerTarget.position + Vector3.up * 0.8f,
                            attacker = gameObject,
                            isParryable = true
                        });
                        _state = State.Recover;
                        _timer = 0.85f;
                        Rb.linearVelocity = Vector2.zero;
                    }
                    else if (_timer <= 0f)
                    {
                        _state = State.Recover;
                        _timer = 0.80f;
                        Rb.linearVelocity = Vector2.zero;
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(0f, 1.5f);
                    if (_timer <= 0f) _state = State.Hover;
                    break;
            }
        }

        protected override void OnDamaged(DamageInfo info)
        {
            ShowTelegraph(false);
            _state = State.Recover;
            _timer = 0.35f;
            Anim.Play(hitFrames, 10f, false, null, null, true);
        }

        protected override void OnStaggerEnded() => _state = State.Hover;

        protected override void Die()
        {
            base.Die();
            Anim.Play(deathFrames, 8f, false, null, () => Destroy(gameObject, 1.2f), true);
        }
    }
}
