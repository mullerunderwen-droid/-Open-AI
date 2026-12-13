using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    public class RangedCultistAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] shootFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;
        public Sprite projectileSprite;

        [Header("Tuning")]
        [SerializeField] private float attackDamage = 20f;
        [SerializeField] private float projectileSpeed = 9.5f;
        [SerializeField] private float chargeDuration = 0.65f;
        [SerializeField] private float cooldownDuration = 1.65f;

        private enum State { Idle, Charge, Cooldown }
        private State _state = State.Idle;
        private float _timer;

        protected override void Awake()
        {
            maxHp = 68;
            expReward = 40;
            enemyTitle = "骸骨邪教射手";
            aggroRange = 14f;
            base.Awake();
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
            bool inAggro = dist <= aggroRange && Mathf.Abs(PlayerTarget.position.y - transform.position.y) < 5.5f;
            SetCombatAggro(inAggro);

            switch (_state)
            {
                case State.Idle:
                    Anim.Play(idleFrames, 6f, true);
                    if (inAggro)
                    {
                        FaceTarget();
                        _state = State.Charge;
                        _timer = chargeDuration;
                        ShowTelegraph(true, "!");
                        Rim?.TriggerTemporaryRim(new Color(0.75f, 0.35f, 1f, 0.9f), chargeDuration);
                        if (shootFrames != null && shootFrames.Length >= 2)
                            Anim.Play(new[] { shootFrames[0], shootFrames[1] }, 4f, false, null, null, true);
                    }
                    break;

                case State.Charge:
                    FaceTarget();
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        FireBolt();
                        _state = State.Cooldown;
                        _timer = cooldownDuration;
                    }
                    break;

                case State.Cooldown:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                        _state = State.Idle;
                    break;
            }
        }

        private void FireBolt()
        {
            if (shootFrames != null && shootFrames.Length >= 4)
                Anim.Play(new[] { shootFrames[2], shootFrames[3] }, 9f, false, null, null, true);

            if (PlayerTarget == null) return;
            Vector3 spawnPos = transform.position + new Vector3(Mathf.Sign(transform.localScale.x) * 0.7f, 0.95f, 0f);
            Vector2 dir = ((PlayerTarget.position + Vector3.up * 0.8f) - spawnPos).normalized;

            var projGo = new GameObject("CursedBolt");
            projGo.layer = LayerMask.NameToLayer("Projectile");
            projGo.transform.position = spawnPos;
            var sr = projGo.AddComponent<SpriteRenderer>();
            sr.sprite = projectileSprite;
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 15;

            var rb = projGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = projGo.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.24f;

            var proj = projGo.AddComponent<CursedProjectile>();
            proj.Launch(dir, projectileSpeed, attackDamage * damageMultiplier, gameObject);
            GameEvents.RaiseSfxRequested(SfxId.ProjectileCast);
        }

        protected override void OnDamaged(DamageInfo info)
        {
            if (_state == State.Charge && !info.isHeavy)
                return;
            ShowTelegraph(false);
            _state = State.Cooldown;
            _timer = 0.5f;
            Anim.Play(hitFrames, 10f, false, null, null, true);
        }

        protected override void OnStaggerEnded()
        {
            _state = State.Idle;
        }

        protected override void Die()
        {
            base.Die();
            Anim.Play(deathFrames, 8f, false, null, () => Destroy(gameObject, 1.4f), true);
        }
    }
}
