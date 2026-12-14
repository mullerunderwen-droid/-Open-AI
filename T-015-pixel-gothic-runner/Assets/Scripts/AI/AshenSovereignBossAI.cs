using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    /// <summary>
    /// Chapter 5 True Final Boss: Ashen Sovereign Solaris (Opus Boss_Elite Molten-Gold Variant).
    /// 3 escalating phases: Royal Greatsword Dash-Slash, Cross-Arena Solar Sweep, and Phase-3 Ember Nova Storm.
    /// </summary>
    public class AshenSovereignBossAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackAFrames;
        public Sprite[] attackBFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;
        public Sprite flameWaveSprite;

        [SerializeField] private float moveSpeed = 4.8f;
        [SerializeField] private float attackRange = 3.5f;

        private enum State { Dormant, Approach, WindupRoyalDash, WindupSolarSweep, WindupEmberSlam, Recover }
        private State _state = State.Dormant;
        private float _timer;
        private int _phase = 1;
        private bool _encounterStarted;
        private Vector3 _bossSpawnPos;
        private int _patternIndex;

        protected override void Awake()
        {
            isChapterFinalBoss = true;
            maxHp = 3650;
            expReward = 2200;
            enemyTitle = "初火余烬君王 · 索拉里斯";
            aggroRange = 24f;
            base.Awake();
            _bossSpawnPos = transform.position;
            HideWorldHealthBar();
        }

        public override void ResetEncounter()
        {
            if (IsDead) return;
            _encounterStarted = false;
            _phase = 1;
            _state = State.Dormant;
            CurrentHp = maxHp;
            transform.position = _bossSpawnPos;
            if (Rb != null) Rb.linearVelocity = Vector2.zero;
            ShowTelegraph(false);
            Rim?.SetDefaultRimColor(new Color(1f, 0.72f, 0.25f, 0.65f));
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

        protected override float GetKnockbackScale() => 0.08f;

        public override void BeginEncounter()
        {
            if (_encounterStarted || IsDead) return;
            _encounterStarted = true;
            _state = State.Approach;
            CombatEncounterTracker.SetBossActive(true);
            GameEvents.RaiseBossEncounterStarted(enemyTitle, maxHp);
            GameEvents.RaiseBossHealthChanged(CurrentHp, maxHp, false);
            GameEvents.RaiseBannerMessage($"终局决战：{enemyTitle}");
        }

        public override bool TakeDamage(DamageInfo info)
        {
            bool ok = base.TakeDamage(info);
            if (ok)
            {
                if (_phase < 2 && CurrentHp > 0 && CurrentHp <= maxHp * 0.65f)
                {
                    _phase = 2;
                    Rim?.SetDefaultRimColor(new Color(1f, 0.45f, 0.14f, 0.82f));
                    GameEvents.RaiseBannerMessage("二阶段：初火重燃 · 君王剑舞！");
                    GameEvents.RaiseScreenShakeRequested(0.36f);
                }
                if (_phase < 3 && CurrentHp > 0 && CurrentHp <= maxHp * 0.35f)
                {
                    _phase = 3;
                    Rim?.SetDefaultRimColor(new Color(1f, 0.18f, 0.12f, 0.95f));
                    GameEvents.RaiseBannerMessage("最终阶段：终焉余烬爆发！");
                    GameEvents.RaiseScreenShakeRequested(0.46f);
                }
                GameEvents.RaiseBossHealthChanged(CurrentHp, maxHp, _phase >= 2);
            }
            return ok;
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsStaggered) return;
            if (!_encounterStarted) { Anim.Play(idleFrames, 6f, true); return; }
            if (PlayerTarget == null) return;

            float dist = Mathf.Abs(PlayerTarget.position.x - transform.position.x);

            switch (_state)
            {
                case State.Approach:
                    FaceTarget();
                    if (dist <= attackRange + 1.2f || _patternIndex % 3 == 1)
                    {
                        int pick = _patternIndex % 3;
                        _patternIndex++;
                        float spdScale = _phase == 3 ? 0.62f : (_phase == 2 ? 0.76f : 0.92f);

                        if (pick == 0)
                        {
                            _state = State.WindupRoyalDash;
                            _timer = 0.50f * spdScale;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, "君王突斩!(可弹反)");
                            Rim?.TriggerTemporaryRim(new Color(1f, 0.82f, 0.25f, 1f), _timer);
                            if (attackAFrames != null && attackAFrames.Length >= 2)
                                Anim.Play(new[] { attackAFrames[0], attackAFrames[1] }, 8f, false, null, null, true);
                        }
                        else if (pick == 1)
                        {
                            _state = State.WindupSolarSweep;
                            _timer = 0.54f * spdScale;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, "炽日剑气!");
                            Rim?.TriggerTemporaryRim(new Color(1f, 0.52f, 0.18f, 1f), _timer);
                        }
                        else
                        {
                            _state = State.WindupEmberSlam;
                            _timer = 0.62f * spdScale;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, _phase >= 2 ? "终焉裂地!闪避!" : "余烬重砸!");
                            Rim?.TriggerTemporaryRim(new Color(1f, 0.22f, 0.12f, 1f), _timer);
                            if (attackBFrames != null && attackBFrames.Length >= 2)
                                Anim.Play(new[] { attackBFrames[0], attackBFrames[1] }, 7f, false, null, null, true);
                        }
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        float spd = moveSpeed * (_phase == 3 ? 1.32f : (_phase == 2 ? 1.16f : 1f));
                        Rb.linearVelocity = new Vector2(dir * spd, Rb.linearVelocity.y);
                        Anim.Play(moveFrames, 9f, true);
                    }
                    break;

                case State.WindupRoyalDash:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        if (Mathf.Approximately(dir, 0f)) dir = -1f;
                        Rb.linearVelocity = new Vector2(dir * 16.5f, 0f);
                        if (attackAFrames != null && attackAFrames.Length >= 4)
                            Anim.Play(new[] { attackAFrames[2], attackAFrames[3] }, 12f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                        CombatVfxSpawner.SpawnBurst(transform.position + Vector3.up * 1.1f, new Color(1f, 0.72f, 0.22f, 1f), 10);
                        TryMeleeHit(42f * damageMultiplier, attackRange + 1.5f, true);
                        if (_phase >= 2)
                            SpawnSolarWave(new Vector2(dir, 0f), 13.5f, 26f * damageMultiplier, true, new Color(1f, 0.74f, 0.22f, 1f));
                        _state = State.Recover;
                        _timer = _phase == 3 ? 0.46f : (_phase == 2 ? 0.68f : 0.80f);
                    }
                    break;

                case State.WindupSolarSweep:
                    FaceTarget();
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        GameEvents.RaiseSfxRequested(SfxId.ProjectileCast);
                        float dirX = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        if (Mathf.Approximately(dirX, 0f)) dirX = -1f;
                        Vector2 fwd = new Vector2(dirX, 0f);
                        float[] angles = _phase == 3 ? new[] { -28f, -14f, 0f, 14f, 28f } : (_phase == 2 ? new[] { -18f, -6f, 6f, 18f } : new[] { -10f, 10f });
                        foreach (float ang in angles)
                            SpawnSolarWave(Quaternion.Euler(0f, 0f, ang) * fwd, _phase == 3 ? 13.8f : 12.6f, 28f * damageMultiplier, true, new Color(1f, 0.62f, 0.18f, 1f));
                        _state = State.Recover;
                        _timer = _phase == 3 ? 0.50f : (_phase == 2 ? 0.70f : 0.84f);
                    }
                    break;

                case State.WindupEmberSlam:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        if (attackBFrames != null && attackBFrames.Length >= 4)
                            Anim.Play(new[] { attackBFrames[2], attackBFrames[3] }, 10f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                        GameEvents.RaiseScreenShakeRequested(0.42f);
                        CombatVfxSpawner.SpawnBurst(transform.position + Vector3.up * 0.6f, new Color(1f, 0.35f, 0.12f, 1f), 14);
                        TryMeleeHit(48f * damageMultiplier, attackRange + 1.3f, _phase == 1);
                        SpawnSolarWave(Vector2.left, 13.5f, 34f * damageMultiplier, false, new Color(1f, 0.30f, 0.12f, 1f));
                        SpawnSolarWave(Vector2.right, 13.5f, 34f * damageMultiplier, false, new Color(1f, 0.30f, 0.12f, 1f));
                        if (_phase >= 2)
                        {
                            SpawnSolarWave(new Vector2(-0.7f, 0.55f).normalized, 12.0f, 26f * damageMultiplier, true, new Color(1f, 0.76f, 0.28f, 1f));
                            SpawnSolarWave(new Vector2(0.7f, 0.55f).normalized, 12.0f, 26f * damageMultiplier, true, new Color(1f, 0.76f, 0.28f, 1f));
                        }
                        if (_phase >= 3)
                        {
                            SpawnSolarWave(new Vector2(-0.35f, 0.85f).normalized, 12.2f, 26f * damageMultiplier, true, new Color(1f, 0.88f, 0.36f, 1f));
                            SpawnSolarWave(new Vector2(0.35f, 0.85f).normalized, 12.2f, 26f * damageMultiplier, true, new Color(1f, 0.88f, 0.36f, 1f));
                        }
                        _state = State.Recover;
                        _timer = _phase == 3 ? 0.58f : (_phase == 2 ? 0.78f : 0.94f);
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(Mathf.MoveTowards(Rb.linearVelocity.x, 0f, 24f * Time.deltaTime), Rb.linearVelocity.y);
                    if (_timer <= 0f) _state = State.Approach;
                    break;
            }
        }

        private void SpawnSolarWave(Vector2 dir, float spd, float dmg, bool parryable, Color tint)
        {
            var go = new GameObject("SolarEmberWave");
            go.layer = LayerMask.NameToLayer("Projectile");
            go.transform.position = transform.position + new Vector3(dir.x * 0.9f, 0.9f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = flameWaveSprite;
            sr.color = tint;
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 15;
            go.transform.localScale = Vector3.one * 1.65f;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.30f;
            var proj = go.AddComponent<CursedProjectile>();
            proj.isParryable = parryable;
            proj.Launch(dir.normalized, spd, dmg, gameObject);
        }

        private void TryMeleeHit(float damage, float range, bool parryable)
        {
            if (PlayerTarget == null) return;
            float dx = PlayerTarget.position.x - transform.position.x;
            float dy = Mathf.Abs(PlayerTarget.position.y - transform.position.y);
            if (Mathf.Abs(dx) <= range && dy <= 2.6f)
            {
                PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                {
                    amount = damage,
                    knockback = new Vector2(Mathf.Sign(dx) * 9.0f, 4.8f),
                    hitPoint = PlayerTarget.position + Vector3.up * 0.9f,
                    attacker = gameObject,
                    isHeavy = !parryable,
                    isParryable = parryable
                });
            }
        }

        protected override void OnDamaged(DamageInfo info)
        {
            if (_state == State.Dormant) BeginEncounter();
        }

        protected override void OnStaggerEnded() => _state = State.Approach;

        protected override void Die()
        {
            base.Die();
            CombatEncounterTracker.SetBossActive(false);
            GameEvents.RaiseBossHealthChanged(0, maxHp, true);
            GameEvents.RaiseBossDefeated();
            GameEvents.RaiseBannerMessage("★ 初火重燃！初火余烬君王已伏诛，五章史诗终结！ ★");
            Anim.Play(deathFrames, 7f, false, null, null, true);
        }
    }
}
