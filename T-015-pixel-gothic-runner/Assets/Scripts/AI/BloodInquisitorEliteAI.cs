using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;
using GothicRunner.World;

namespace GothicRunner.AI
{
    /// <summary>
    /// Mid-chapter elite guardian for Chapters 2 & 3 with arena lock walls and 3-attack kit.
    /// </summary>
    public class BloodInquisitorEliteAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackAFrames;
        public Sprite[] attackBFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;
        public Sprite waveSprite;
        public Collider2D entranceLockWall;
        public Collider2D exitLockWall;
        public bool isChapter3Variant;

        private enum State { Dormant, Approach, WindupA, WindupB, Recover }
        private State _state = State.Dormant;
        private float _timer;
        private Vector3 _spawnPos;

        protected override void Awake()
        {
            maxHp = isChapter3Variant ? 920 : 620;
            expReward = isChapter3Variant ? 340 : 220;
            enemyTitle = isChapter3Variant ? "蚀月审判长（精英）" : "血狱典狱官（精英）";
            aggroRange = 13f;
            base.Awake();
            _spawnPos = transform.position;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            GameEvents.OnPlayerRespawned += HandlePlayerRespawn;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            GameEvents.OnPlayerRespawned -= HandlePlayerRespawn;
        }

        private void HandlePlayerRespawn()
        {
            if (IsDead) return;
            _state = State.Dormant;
            CurrentHp = maxHp;
            transform.position = _spawnPos;
            if (Rb != null) Rb.linearVelocity = Vector2.zero;
            ShowTelegraph(false);
            if (entranceLockWall != null) entranceLockWall.enabled = false;
            if (exitLockWall != null) exitLockWall.enabled = false;
        }

        protected override float GetKnockbackScale() => 0.2f;

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsStaggered) return;
            if (PlayerTarget == null) { Anim.Play(idleFrames, 6f, true); return; }

            float dist = Mathf.Abs(PlayerTarget.position.x - transform.position.x);
            bool inAggro = dist <= aggroRange && Mathf.Abs(PlayerTarget.position.y - transform.position.y) < 5f;
            SetCombatAggro(inAggro || _state != State.Dormant);

            switch (_state)
            {
                case State.Dormant:
                    Anim.Play(idleFrames, 6f, true);
                    if (inAggro)
                    {
                        _state = State.Approach;
                        if (entranceLockWall != null) entranceLockWall.enabled = true;
                        if (exitLockWall != null) exitLockWall.enabled = true;
                        GameEvents.RaiseBannerMessage($"精英遭遇战：{enemyTitle}");
                    }
                    break;

                case State.Approach:
                    FaceTarget();
                    if (dist <= 3.0f)
                    {
                        if (Random.value < 0.52f)
                        {
                            _state = State.WindupA;
                            _timer = 0.50f;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, "双连斩!");
                            Rim?.TriggerTemporaryRim(new Color(1f, 0.45f, 0.22f, 0.95f), 0.50f);
                            if (attackAFrames != null && attackAFrames.Length >= 2)
                                Anim.Play(new[] { attackAFrames[0], attackAFrames[1] }, 6f, false, null, null, true);
                        }
                        else
                        {
                            _state = State.WindupB;
                            _timer = 0.58f;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, "破防!跳避!");
                            Rim?.TriggerTemporaryRim(new Color(1f, 0.18f, 0.35f, 0.98f), 0.58f);
                            if (attackBFrames != null && attackBFrames.Length >= 2)
                                Anim.Play(new[] { attackBFrames[0], attackBFrames[1] }, 6f, false, null, null, true);
                        }
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        Rb.linearVelocity = new Vector2(dir * 3.8f, Rb.linearVelocity.y);
                        Anim.Play(moveFrames, 8f, true);
                    }
                    break;

                case State.WindupA:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        float dir = Mathf.Sign(transform.localScale.x);
                        Rb.linearVelocity = new Vector2(dir * 9.5f, Rb.linearVelocity.y);
                        if (attackAFrames != null && attackAFrames.Length >= 4)
                            Anim.Play(new[] { attackAFrames[2], attackAFrames[3] }, 10f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                        TryHit((isChapter3Variant ? 28f : 22f) * damageMultiplier, 2.7f, true);
                        _state = State.Recover;
                        _timer = 0.85f;
                    }
                    break;

                case State.WindupB:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        if (attackBFrames != null && attackBFrames.Length >= 4)
                            Anim.Play(new[] { attackBFrames[2], attackBFrames[3] }, 9f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                        GameEvents.RaiseScreenShakeRequested(0.30f);
                        TryHit((isChapter3Variant ? 32f : 26f) * damageMultiplier, 3.0f, false);
                        SpawnWave(Vector2.left);
                        SpawnWave(Vector2.right);
                        if (CurrentHp <= maxHp * 0.5f)
                        {
                            SpawnWave(new Vector2(-0.85f, 0.45f).normalized);
                            SpawnWave(new Vector2(0.85f, 0.45f).normalized);
                        }
                        _state = State.Recover;
                        _timer = 1.05f;
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(Mathf.MoveTowards(Rb.linearVelocity.x, 0f, 18f * Time.deltaTime), Rb.linearVelocity.y);
                    if (_timer <= 0f) _state = State.Approach;
                    break;
            }
        }

        private void TryHit(float dmgAmount, float range, bool parryable)
        {
            if (PlayerTarget == null) return;
            float dx = PlayerTarget.position.x - transform.position.x;
            float dy = Mathf.Abs(PlayerTarget.position.y - transform.position.y);
            if (Mathf.Abs(dx) <= range && dy <= 2.3f)
            {
                PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                {
                    amount = dmgAmount,
                    knockback = new Vector2(Mathf.Sign(dx) * 7f, 3.8f),
                    hitPoint = PlayerTarget.position + Vector3.up * 0.8f,
                    attacker = gameObject,
                    isHeavy = !parryable,
                    isParryable = parryable
                });
            }
        }

        private void SpawnWave(Vector2 dir)
        {
            var go = new GameObject("InquisitorWave");
            go.layer = LayerMask.NameToLayer("Projectile");
            go.transform.position = transform.position + new Vector3(dir.x * 0.8f, 0.55f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = waveSprite;
            sr.color = isChapter3Variant ? new Color(0.82f, 0.45f, 1f, 1f) : new Color(1f, 0.25f, 0.25f, 1f);
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 15;
            go.transform.localScale = Vector3.one * 1.45f;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.28f;
            var proj = go.AddComponent<CursedProjectile>();
            proj.isParryable = true;
            proj.Launch(dir, 10.2f, 20f * damageMultiplier, gameObject);
        }

        protected override void OnStaggerEnded() => _state = State.Approach;

        protected override void Die()
        {
            base.Die();
            if (entranceLockWall != null) entranceLockWall.enabled = false;
            if (exitLockWall != null) exitLockWall.enabled = false;
            FindFirstObjectByType<QuestManager>()?.MarkHiddenChestOpened();
            GameEvents.RaiseBannerMessage($"精英战胜利！击败【{enemyTitle}】");
            Anim.Play(deathFrames, 7f, false, null, null, true);
        }
    }
}
