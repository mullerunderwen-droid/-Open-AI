using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;
using GothicRunner.World;

namespace GothicRunner.AI
{
    public class GravekeeperEliteAI : EnemyBase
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

        private enum State { Dormant, Approach, WindupA, WindupB, Recover }
        private State _state = State.Dormant;
        private float _timer;
        private Vector3 _spawnPos;

        protected override void Awake()
        {
            maxHp = 380;
            expReward = 140;
            enemyTitle = "墓穴守墓人（精英）";
            aggroRange = 12f;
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
            if (entranceLockWall != null) entranceLockWall.enabled = false;
            if (exitLockWall != null) exitLockWall.enabled = false;
            ShowTelegraph(false);
        }

        protected override float GetKnockbackScale() => 0.25f;

        public void BeginEncounter()
        {
            if (_state != State.Dormant || IsDead) return;
            _state = State.Approach;
            if (entranceLockWall != null) entranceLockWall.enabled = true;
            if (exitLockWall != null) exitLockWall.enabled = true;
            GameEvents.RaiseBannerMessage("精英遭遇战：墓穴守墓人");
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsStaggered) return;
            if (_state == State.Dormant)
            {
                Anim.Play(idleFrames, 6f, true);
                if (PlayerTarget != null && Vector2.Distance(transform.position, PlayerTarget.position) < 9.5f)
                    BeginEncounter();
                return;
            }
            if (PlayerTarget == null) return;

            float dist = Mathf.Abs(PlayerTarget.position.x - transform.position.x);
            SetCombatAggro(true);

            switch (_state)
            {
                case State.Approach:
                    FaceTarget();
                    if (dist <= 2.3f)
                    {
                        bool wave = Random.value < 0.45f;
                        _state = wave ? State.WindupB : State.WindupA;
                        _timer = 0.62f;
                        Rb.linearVelocity = Vector2.zero;
                        ShowTelegraph(true, wave ? "骨浪!" : "重铲!");
                        Rim?.TriggerTemporaryRim(new Color(0.45f, 1f, 0.55f, 0.95f), _timer);
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        Rb.linearVelocity = new Vector2(dir * 3.4f, Rb.linearVelocity.y);
                        Anim.Play(moveFrames, 8f, true);
                    }
                    break;

                case State.WindupA:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        if (attackAFrames != null && attackAFrames.Length >= 4)
                            Anim.Play(attackAFrames, 9f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                        if (Mathf.Abs(PlayerTarget.position.x - transform.position.x) <= 2.8f && Mathf.Abs(PlayerTarget.position.y - transform.position.y) <= 2.1f)
                        {
                            PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                            {
                                amount = 28f * damageMultiplier,
                                knockback = new Vector2(Mathf.Sign(PlayerTarget.position.x - transform.position.x) * 7f, 4f),
                                hitPoint = PlayerTarget.position + Vector3.up * 0.8f,
                                attacker = gameObject,
                                isHeavy = true,
                                isParryable = true
                            });
                        }
                        _state = State.Recover;
                        _timer = 0.95f;
                    }
                    break;

                case State.WindupB:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        if (attackBFrames != null && attackBFrames.Length >= 4)
                            Anim.Play(attackBFrames, 9f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.ProjectileCast);
                        SpawnBoneWave(-1f);
                        SpawnBoneWave(1f);
                        _state = State.Recover;
                        _timer = 1.05f;
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(0f, Rb.linearVelocity.y);
                    if (_timer <= 0f) _state = State.Approach;
                    break;
            }
        }

        private void SpawnBoneWave(float dir)
        {
            if (waveSprite == null) return;
            var go = new GameObject("GravekeeperWave");
            go.layer = LayerMask.NameToLayer("Projectile");
            go.transform.position = transform.position + new Vector3(dir * 0.9f, 0.55f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = waveSprite;
            sr.color = new Color(0.45f, 0.96f, 0.60f, 1f);
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 15;
            go.transform.localScale = Vector3.one * 1.35f;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.3f;
            go.AddComponent<CursedProjectile>().Launch(new Vector2(dir, 0f), 9.5f, 22f * damageMultiplier, gameObject);
        }

        protected override void OnDamaged(DamageInfo info)
        {
            if (_state == State.Dormant) BeginEncounter();
        }

        protected override void OnStaggerEnded() => _state = State.Approach;

        protected override void Die()
        {
            base.Die();
            if (entranceLockWall != null) entranceLockWall.enabled = false;
            if (exitLockWall != null) exitLockWall.enabled = false;
            Object.FindFirstObjectByType<QuestManager>()?.MarkHiddenChestOpened();
            GameEvents.RaiseBannerMessage("墓穴守墓人已伏诛！墓穴闸门开启");
            Anim.Play(deathFrames, 7f, false, null, () => Destroy(gameObject, 1.5f), true);
        }
    }
}
