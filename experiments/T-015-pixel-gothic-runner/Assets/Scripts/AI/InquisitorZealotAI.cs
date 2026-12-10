using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    public class InquisitorZealotAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] shootFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;
        public Sprite projectileSprite;

        [SerializeField] private float projectileSpeed = 10.2f;
        [SerializeField] private float attackDamage = 23f;

        private enum State { Idle, CastWindup, Cooldown }
        private State _state = State.Idle;
        private float _timer;

        protected override void Awake()
        {
            maxHp = 96;
            expReward = 65;
            enemyTitle = "审判狂信徒";
            aggroRange = 15f;
            base.Awake();
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsStaggered) return;
            if (PlayerTarget == null) { Anim.Play(idleFrames, 6f, true); return; }

            float dist = Vector2.Distance(transform.position, PlayerTarget.position);
            bool inAggro = dist <= aggroRange && Mathf.Abs(PlayerTarget.position.y - transform.position.y) < 6f;
            SetCombatAggro(inAggro);

            switch (_state)
            {
                case State.Idle:
                    Anim.Play(idleFrames, 6f, true);
                    if (inAggro)
                    {
                        FaceTarget();
                        _state = State.CastWindup;
                        _timer = 0.68f;
                        ShowTelegraph(true, "审判!");
                        Rim?.TriggerTemporaryRim(new Color(1f, 0.78f, 0.28f, 0.95f), 0.68f);
                        if (shootFrames != null && shootFrames.Length >= 2)
                            Anim.Play(new[] { shootFrames[0], shootFrames[1] }, 4f, false, null, null, true);
                    }
                    break;

                case State.CastWindup:
                    FaceTarget();
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        CastVolley();
                        _state = State.Cooldown;
                        _timer = 1.95f;
                    }
                    break;

                case State.Cooldown:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f) _state = State.Idle;
                    break;
            }
        }

        private void CastVolley()
        {
            if (shootFrames != null && shootFrames.Length >= 4)
                Anim.Play(new[] { shootFrames[2], shootFrames[3] }, 9f, false, null, null, true);
            if (PlayerTarget == null) return;

            Vector3 spawnPos = transform.position + new Vector3(Mathf.Sign(transform.localScale.x) * 0.7f, 1.1f, 0f);
            Vector2 baseDir = ((PlayerTarget.position + Vector3.up * 0.8f) - spawnPos).normalized;
            float[] angles = { -10f, 10f };
            foreach (float ang in angles)
            {
                Vector2 dir = Quaternion.Euler(0f, 0f, ang) * baseDir;
                var go = new GameObject("JudgementOrb");
                go.layer = LayerMask.NameToLayer("Projectile");
                go.transform.position = spawnPos;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = projectileSprite;
                sr.color = new Color(1f, 0.78f, 0.32f, 1f);
                sr.sortingLayerName = "Actors";
                sr.sortingOrder = 15;
                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.25f;
                go.AddComponent<CursedProjectile>().Launch(dir, projectileSpeed, attackDamage * damageMultiplier, gameObject);
            }
            GameEvents.RaiseSfxRequested(SfxId.ProjectileCast);
        }

        protected override void OnDamaged(DamageInfo info)
        {
            ShowTelegraph(false);
            _state = State.Cooldown;
            _timer = 0.55f;
            Anim.Play(hitFrames, 10f, false, null, null, true);
        }

        protected override void OnStaggerEnded() => _state = State.Idle;
        protected override void Die()
        {
            base.Die();
            Anim.Play(deathFrames, 8f, false, null, () => Destroy(gameObject, 1.3f), true);
        }
    }
}
