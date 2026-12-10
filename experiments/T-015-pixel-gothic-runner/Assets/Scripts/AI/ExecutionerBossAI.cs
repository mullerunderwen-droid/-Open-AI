using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    /// <summary>
    /// End-of-level Elite Boss: clear dual-telegraph attacks (Overhead Slam A & Lunging Sweep B),
    /// fair punish windows, Phase 2 escalation at 50% HP, and legendary loot drop.
    /// </summary>
    public class ExecutionerBossAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackAFrames; // Overhead slam
        public Sprite[] attackBFrames; // Lunging sweep
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;
        public Sprite shockwaveSprite;

        [Header("Boss Tuning")]
        public bool isChapter1FullBoss;
        [SerializeField] private float moveSpeed = 3.5f;
        [SerializeField] private float attackRange = 2.6f;

        private enum State { Dormant, Approach, WindupA, WindupB, Recover }
        private State _state = State.Dormant;
        private float _timer;
        private bool _phase2;
        private bool _encounterStarted;
        private Vector3 _bossSpawnPos;

        protected override void Awake()
        {
            isChapterFinalBoss = true;
            maxHp = isChapter1FullBoss ? 760 : 520;
            expReward = isChapter1FullBoss ? 360 : 220;
            enemyTitle = isChapter1FullBoss ? "断罪处刑骑士 · 第一章终局" : "处决者·断罪骑士";
            aggroRange = 18f;
            base.Awake();
            _bossSpawnPos = transform.position;
            HideWorldHealthBar(); // Boss uses the dedicated HUD bar
        }

        public override void ResetEncounter()
        {
            if (IsDead) return;
            _encounterStarted = false;
            _phase2 = false;
            _state = State.Dormant;
            CurrentHp = maxHp;
            transform.position = _bossSpawnPos;
            if (Rb != null) Rb.linearVelocity = Vector2.zero;
            ShowTelegraph(false);
            Rim?.SetDefaultRimColor(new Color(1f, 0.45f, 0.25f, 0.45f));
            CombatEncounterTracker.SetBossActive(false);
            GameEvents.RaiseBossEncounterReset();
            GameEvents.RaiseBgmRequested(BgmTrack.Exploration);
        }

        public override void MarkDefeatedFromSave()
        {
            IsDead = true;
            _encounterStarted = true;
            ShowTelegraph(false);
            HideWorldHealthBar();
            foreach (var col in GetComponentsInChildren<Collider2D>())
                col.enabled = false;
            gameObject.SetActive(false);
        }

        protected override float GetKnockbackScale() => 0.15f;

        public override void BeginEncounter()
        {
            if (_encounterStarted || IsDead) return;
            _encounterStarted = true;
            _state = State.Approach;
            CombatEncounterTracker.SetBossActive(true);
            GameEvents.RaiseBossEncounterStarted(enemyTitle, maxHp);
            GameEvents.RaiseBossHealthChanged(CurrentHp, maxHp, false);
            GameEvents.RaiseBannerMessage("Boss 战：处决者·断罪骑士");
        }

        public override bool TakeDamage(DamageInfo info)
        {
            bool ok = base.TakeDamage(info);
            if (ok)
            {
                if (!_phase2 && CurrentHp > 0 && CurrentHp <= maxHp * 0.5f)
                {
                    _phase2 = true;
                    Rim?.SetDefaultRimColor(new Color(1f, 0.22f, 0.22f, 0.72f));
                    GameEvents.RaiseBannerMessage("断罪骑士进入二阶段：狂怒处刑！");
                    GameEvents.RaiseScreenShakeRequested(0.32f);
                }
                GameEvents.RaiseBossHealthChanged(CurrentHp, maxHp, _phase2);
            }
            return ok;
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsStaggered) return;
            if (!_encounterStarted)
            {
                Anim.Play(idleFrames, 6f, true);
                return;
            }
            if (PlayerTarget == null) return;

            float dist = Mathf.Abs(PlayerTarget.position.x - transform.position.x);

            switch (_state)
            {
                case State.Approach:
                    FaceTarget();
                    if (dist <= attackRange)
                    {
                        bool useB = Random.value < 0.5f;
                        if (useB) StartWindupB();
                        else StartWindupA();
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        float spd = _phase2 ? moveSpeed * 1.25f : moveSpeed;
                        Rb.linearVelocity = new Vector2(dir * spd, Rb.linearVelocity.y);
                        Anim.Play(moveFrames, 8f, true);
                    }
                    break;

                case State.WindupA:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        ExecuteSlamA();
                        _state = State.Recover;
                        _timer = _phase2 ? 0.85f : 1.15f;
                    }
                    break;

                case State.WindupB:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        ExecuteSweepB();
                        _state = State.Recover;
                        _timer = _phase2 ? 0.80f : 1.10f;
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(Mathf.MoveTowards(Rb.linearVelocity.x, 0f, 20f * Time.deltaTime), Rb.linearVelocity.y);
                    if (_timer <= 0f)
                        _state = State.Approach;
                    break;
            }
        }

        private void StartWindupA()
        {
            _state = State.WindupA;
            _timer = _phase2 ? 0.55f : 0.70f;
            Rb.linearVelocity = Vector2.zero;
            ShowTelegraph(true, "重劈!");
            Rim?.TriggerTemporaryRim(new Color(1f, 0.35f, 0.1f, 0.95f), _timer);
            if (attackAFrames != null && attackAFrames.Length >= 2)
                Anim.Play(new[] { attackAFrames[0], attackAFrames[1] }, 4f, false, null, null, true);
        }

        private void StartWindupB()
        {
            _state = State.WindupB;
            _timer = _phase2 ? 0.48f : 0.60f;
            Rb.linearVelocity = Vector2.zero;
            ShowTelegraph(true, "突进!");
            Rim?.TriggerTemporaryRim(new Color(1f, 0.78f, 0.2f, 0.95f), _timer);
            if (attackBFrames != null && attackBFrames.Length >= 2)
                Anim.Play(new[] { attackBFrames[0], attackBFrames[1] }, 4f, false, null, null, true);
        }

        private void ExecuteSlamA()
        {
            if (attackAFrames != null && attackAFrames.Length >= 4)
                Anim.Play(new[] { attackAFrames[2], attackAFrames[3] }, 8f, false, null, null, true);

            GameEvents.RaiseScreenShakeRequested(0.36f);
            GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
            TryMeleeHit(32f * damageMultiplier, attackRange + 0.5f, false);

            // Spawn low ground shockwave in both directions or toward player
            if (PlayerTarget != null && shockwaveSprite != null)
            {
                float dir = Mathf.Sign(transform.localScale.x);
                var waveGo = new GameObject("BossShockwave");
                waveGo.layer = LayerMask.NameToLayer("Projectile");
                waveGo.transform.position = transform.position + new Vector3(dir * 1.1f, 0.55f, 0f);
                var sr = waveGo.AddComponent<SpriteRenderer>();
                sr.sprite = shockwaveSprite;
                sr.color = new Color(1f, 0.38f, 0.18f, 1f);
                sr.sortingLayerName = "Actors";
                sr.sortingOrder = 15;
                waveGo.transform.localScale = Vector3.one * 1.6f;

                var rb = waveGo.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                var col = waveGo.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.32f;

                var proj = waveGo.AddComponent<CursedProjectile>();
                proj.Launch(new Vector2(dir, 0f), 11f, 24f * damageMultiplier, gameObject);
                if (isChapter1FullBoss && _phase2)
                    SpawnWaveAt(-dir);
            }
        }

        private void SpawnWaveAt(float dir)
        {
            var waveGo = new GameObject("BossShockwaveRev");
            waveGo.layer = LayerMask.NameToLayer("Projectile");
            waveGo.transform.position = transform.position + new Vector3(dir * 1.1f, 0.55f, 0f);
            var sr = waveGo.AddComponent<SpriteRenderer>();
            sr.sprite = shockwaveSprite;
            sr.color = new Color(1f, 0.28f, 0.16f, 1f);
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 15;
            waveGo.transform.localScale = Vector3.one * 1.6f;
            var rb = waveGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = waveGo.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.32f;
            waveGo.AddComponent<CursedProjectile>().Launch(new Vector2(dir, 0f), 11.5f, 24f * damageMultiplier, gameObject);
        }

        private void ExecuteSweepB()
        {
            float dir = Mathf.Sign(transform.localScale.x);
            Rb.linearVelocity = new Vector2(dir * 11.5f, Rb.linearVelocity.y);
            if (attackBFrames != null && attackBFrames.Length >= 4)
                Anim.Play(new[] { attackBFrames[2], attackBFrames[3] }, 9f, false, null, null, true);

            GameEvents.RaiseSfxRequested(SfxId.SlashLight);
            TryMeleeHit(28f * damageMultiplier, attackRange + 0.8f, true);
        }

        private void TryMeleeHit(float damage, float range, bool parryable)
        {
            if (PlayerTarget == null) return;
            float dx = PlayerTarget.position.x - transform.position.x;
            float dy = Mathf.Abs(PlayerTarget.position.y - transform.position.y);
            if (Mathf.Abs(dx) <= range && dy <= 2.3f)
            {
                var dmg = PlayerTarget.GetComponent<IDamageable>();
                dmg?.TakeDamage(new DamageInfo
                {
                    amount = damage,
                    knockback = new Vector2(Mathf.Sign(dx) * 7.5f, 4.2f),
                    hitPoint = PlayerTarget.position + Vector3.up * 0.9f,
                    attacker = gameObject,
                    isHeavy = true,
                    isParryable = parryable
                });
            }
        }

        protected override void OnDamaged(DamageInfo info)
        {
            if (_state == State.Dormant)
                BeginEncounter();
        }

        protected override void OnStaggerEnded()
        {
            _state = State.Approach;
        }

        protected override void Die()
        {
            base.Die();
            CombatEncounterTracker.SetBossActive(false);
            GameEvents.RaiseBossHealthChanged(0, maxHp, _phase2);
            GameEvents.RaiseBossDefeated();
            GameEvents.RaiseBannerMessage("断罪骑士已伏诛！主线目标达成");
            Anim.Play(deathFrames, 7f, false, null, null, true);
        }
    }
}
