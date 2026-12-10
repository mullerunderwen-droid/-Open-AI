using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    /// <summary>
    /// Plague alchemist firing 2-orb spread venom and unparryable close-range toxic bursts.
    /// </summary>
    public class PlagueAlchemistAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;
        public Sprite projectileSprite;

        [SerializeField] private float projectileSpeed = 9.8f;
        [SerializeField] private float attackDamage = 20f;

        private enum State { Idle, CastWindup, BlastWindup, Cooldown }
        private State _state = State.Idle;
        private float _timer;

        protected override void Awake()
        {
            maxHp = 105;
            expReward = 90;
            enemyTitle = "疫病炼金师";
            aggroRange = 14.5f;
            base.Awake();
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsStaggered) return;
            if (PlayerTarget == null) { Anim.Play(idleFrames, 6f, true); return; }

            float dist = Vector2.Distance(transform.position, PlayerTarget.position);
            bool inAggro = dist <= aggroRange && Mathf.Abs(PlayerTarget.position.y - transform.position.y) < 5.5f;
            SetCombatAggro(inAggro);

            switch (_state)
            {
                case State.Idle:
                    Anim.Play(idleFrames, 6f, true);
                    if (inAggro)
                    {
                        FaceTarget();
                        if (dist <= 2.8f)
                        {
                            _state = State.BlastWindup;
                            _timer = 0.48f;
                            ShowTelegraph(true, "毒爆!闪避!");
                            Rim?.TriggerTemporaryRim(new Color(1f, 0.28f, 0.28f, 0.95f), 0.48f);
                        }
                        else
                        {
                            _state = State.CastWindup;
                            _timer = 0.56f;
                            ShowTelegraph(true, "毒瓶!");
                            Rim?.TriggerTemporaryRim(new Color(0.35f, 1f, 0.42f, 0.95f), 0.56f);
                        }
                        if (attackFrames != null && attackFrames.Length >= 2)
                            Anim.Play(new[] { attackFrames[0], attackFrames[1] }, 6f, false, null, null, true);
                    }
                    break;

                case State.CastWindup:
                    FaceTarget();
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        FireVenomSpread();
                        _state = State.Cooldown;
                        _timer = 1.65f;
                    }
                    break;

                case State.BlastWindup:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        ExecuteUnparryableBlast();
                        _state = State.Cooldown;
                        _timer = 1.45f;
                    }
                    break;

                case State.Cooldown:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f) _state = State.Idle;
                    break;
            }
        }

        private void FireVenomSpread()
        {
            if (PlayerTarget == null) return;
            if (attackFrames != null && attackFrames.Length >= 4)
                Anim.Play(new[] { attackFrames[2], attackFrames[3] }, 9f, false, null, null, true);
            GameEvents.RaiseSfxRequested(SfxId.ProjectileCast);

            Vector3 spawnPos = transform.position + new Vector3(Mathf.Sign(transform.localScale.x) * 0.65f, 1.05f, 0f);
            Vector2 baseDir = ((PlayerTarget.position + Vector3.up * 0.7f) - spawnPos).normalized;
            foreach (float ang in new[] { -8f, 8f })
            {
                Vector2 dir = Quaternion.Euler(0f, 0f, ang) * baseDir;
                SpawnVenomOrb(spawnPos, dir, projectileSpeed, attackDamage * damageMultiplier, true);
            }
        }

        private void ExecuteUnparryableBlast()
        {
            CombatVfxSpawner.SpawnBurst(transform.position + Vector3.up * 0.7f, new Color(0.45f, 1f, 0.35f, 1f), 12);
            GameEvents.RaiseSfxRequested(SfxId.ProjectileCast);

            if (PlayerTarget != null && Vector2.Distance(transform.position, PlayerTarget.position) <= 3.0f)
            {
                float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                {
                    amount = (attackDamage + 6f) * damageMultiplier,
                    knockback = new Vector2(dir * 7.5f, 4.2f),
                    hitPoint = PlayerTarget.position + Vector3.up * 0.7f,
                    attacker = gameObject,
                    isHeavy = true,
                    isParryable = false
                });
            }
            float backDir = PlayerTarget != null ? -Mathf.Sign(PlayerTarget.position.x - transform.position.x) : -1f;
            Rb.linearVelocity = new Vector2(backDir * 5.8f, Rb.linearVelocity.y);
        }

        private void SpawnVenomOrb(Vector3 pos, Vector2 dir, float spd, float dmg, bool parryable)
        {
            var go = new GameObject("VenomFlask");
            go.layer = LayerMask.NameToLayer("Projectile");
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = projectileSprite;
            sr.color = new Color(0.38f, 1f, 0.42f, 1f);
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 15;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.25f;
            var proj = go.AddComponent<CursedProjectile>();
            proj.isParryable = parryable;
            proj.Launch(dir, spd, dmg, gameObject);
        }

        protected override void OnDamaged(DamageInfo info)
        {
            if (hitFrames != null && hitFrames.Length > 0)
                Anim.Play(hitFrames, 10f, false, null, null, true);
        }

        protected override void OnStaggerEnded() => _state = State.Idle;

        protected override void Die()
        {
            base.Die();
            Anim.Play(deathFrames, 8f, false, null, null, true);
        }
    }
}
