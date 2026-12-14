using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    /// <summary>
    /// Chapter 3 Trilogy Final Boss: Fallen Eclipse Seraph-Archon with 3 distinct escalating phases.
    /// </summary>
    public class EclipseArchonBossAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackAFrames;
        public Sprite[] attackBFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;
        public Sprite shockwaveSprite;

        [SerializeField] private float moveSpeed = 4.5f;
        [SerializeField] private float attackRange = 3.2f;

        private enum State { Dormant, Approach, WindupTeleportSlash, WindupStarburst, WindupJudgement, Recover }
        private State _state = State.Dormant;
        private float _timer;
        private int _phase = 1;
        private bool _encounterStarted;
        private Vector3 _bossSpawnPos;
        private int _patternIndex;

        protected override void Awake()
        {
            isChapterFinalBoss = true;
            maxHp = 2250;
            expReward = 1100;
            enemyTitle = "蚀月堕天圣主 · 阿斯托利亚";
            aggroRange = 22f;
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
            Rim?.SetDefaultRimColor(new Color(0.75f, 0.48f, 1f, 0.5f));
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

        protected override float GetKnockbackScale() => 0.10f;

        public override void BeginEncounter()
        {
            if (_encounterStarted || IsDead) return;
            _encounterStarted = true;
            _state = State.Approach;
            CombatEncounterTracker.SetBossActive(true);
            GameEvents.RaiseBossEncounterStarted(enemyTitle, maxHp);
            GameEvents.RaiseBossHealthChanged(CurrentHp, maxHp, false);
            GameEvents.RaiseBannerMessage($"终局 Boss 战：{enemyTitle}");
        }

        public override bool TakeDamage(DamageInfo info)
        {
            bool ok = base.TakeDamage(info);
            if (ok)
            {
                if (_phase < 2 && CurrentHp > 0 && CurrentHp <= maxHp * 0.65f)
                {
                    _phase = 2;
                    Rim?.SetDefaultRimColor(new Color(0.95f, 0.32f, 1f, 0.72f));
                    GameEvents.RaiseBannerMessage("二阶段：蚀月降临！");
                    GameEvents.RaiseScreenShakeRequested(0.32f);
                }
                if (_phase < 3 && CurrentHp > 0 && CurrentHp <= maxHp * 0.30f)
                {
                    _phase = 3;
                    Rim?.SetDefaultRimColor(new Color(1f, 0.16f, 0.42f, 0.88f));
                    GameEvents.RaiseBannerMessage("最终阶段：终焉狂暴！");
                    GameEvents.RaiseScreenShakeRequested(0.42f);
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
                    if (dist <= attackRange || _patternIndex % 3 == 1)
                    {
                        int pick = _patternIndex % 3;
                        _patternIndex++;
                        float speedScale = _phase == 3 ? 0.66f : (_phase == 2 ? 0.80f : 0.94f);
                        if (pick == 0)
                        {
                            _state = State.WindupTeleportSlash;
                            _timer = 0.50f * speedScale;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, "幻影剑闪!");
                            Rim?.TriggerTemporaryRim(new Color(0.8f, 0.4f, 1f, 1f), _timer);
                            if (attackAFrames != null && attackAFrames.Length >= 2)
                                Anim.Play(new[] { attackAFrames[0], attackAFrames[1] }, 7f, false, null, null, true);
                        }
                        else if (pick == 1)
                        {
                            _state = State.WindupStarburst;
                            _timer = 0.54f * speedScale;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, "星穹裂波!");
                            Rim?.TriggerTemporaryRim(new Color(0.45f, 0.85f, 1f, 1f), _timer);
                        }
                        else
                        {
                            _state = State.WindupJudgement;
                            _timer = 0.62f * speedScale;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, _phase >= 2 ? "破防!闪避!" : "圣裁重劈!");
                            Rim?.TriggerTemporaryRim(new Color(1f, 0.18f, 0.35f, 1f), _timer);
                            if (attackBFrames != null && attackBFrames.Length >= 2)
                                Anim.Play(new[] { attackBFrames[0], attackBFrames[1] }, 7f, false, null, null, true);
                        }
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        float spd = moveSpeed * (_phase == 3 ? 1.35f : (_phase == 2 ? 1.18f : 1f));
                        Rb.linearVelocity = new Vector2(dir * spd, Rb.linearVelocity.y);
                        Anim.Play(moveFrames, 9f, true);
                    }
                    break;

                case State.WindupTeleportSlash:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        float behind = -Mathf.Sign(PlayerTarget.localScale.x);
                        if (Mathf.Approximately(behind, 0f)) behind = -1f;
                        Vector3 targetPos = new Vector3(Mathf.Clamp(PlayerTarget.position.x + behind * 2.1f, _bossSpawnPos.x - 24f, _bossSpawnPos.x + 8f), _bossSpawnPos.y, 0f);
                        CombatVfxSpawner.SpawnBurst(transform.position + Vector3.up * 1.0f, new Color(0.8f, 0.45f, 1f, 1f), 8);
                        transform.position = targetPos;
                        FaceTarget();
                        if (attackAFrames != null && attackAFrames.Length >= 4)
                            Anim.Play(new[] { attackAFrames[2], attackAFrames[3] }, 11f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                        TryMeleeHit(38f * damageMultiplier, attackRange + 0.8f, true);
                        if (_phase >= 3)
                        {
                            SpawnWave(Vector2.left, 11.5f, 24f * damageMultiplier, true, new Color(0.85f, 0.35f, 1f, 1f));
                            SpawnWave(Vector2.right, 11.5f, 24f * damageMultiplier, true, new Color(0.85f, 0.35f, 1f, 1f));
                        }
                        _state = State.Recover;
                        _timer = _phase == 3 ? 0.48f : 0.74f;
                    }
                    break;

                case State.WindupStarburst:
                    FaceTarget();
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        GameEvents.RaiseSfxRequested(SfxId.ProjectileCast);
                        Vector2 baseDir = ((PlayerTarget.position + Vector3.up * 0.8f) - (transform.position + Vector3.up * 1.2f)).normalized;
                        float[] angles = _phase >= 2 ? new[] { -26f, -13f, 0f, 13f, 26f } : new[] { -12f, 12f };
                        foreach (float ang in angles)
                            SpawnWave(Quaternion.Euler(0f, 0f, ang) * baseDir, 11.5f, 22f * damageMultiplier, _phase < 3, new Color(0.75f, 0.42f, 1f, 1f));
                        _state = State.Recover;
                        _timer = _phase == 3 ? 0.54f : 0.80f;
                    }
                    break;

                case State.WindupJudgement:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        if (attackBFrames != null && attackBFrames.Length >= 4)
                            Anim.Play(new[] { attackBFrames[2], attackBFrames[3] }, 10f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                        GameEvents.RaiseScreenShakeRequested(0.36f);
                        TryMeleeHit(40f * damageMultiplier, attackRange + 1.1f, _phase == 1);
                        SpawnWave(Vector2.left, 12.2f, 28f * damageMultiplier, false, new Color(1f, 0.22f, 0.48f, 1f));
                        SpawnWave(Vector2.right, 12.2f, 28f * damageMultiplier, false, new Color(1f, 0.22f, 0.48f, 1f));
                        _state = State.Recover;
                        _timer = _phase == 3 ? 0.58f : 0.86f;
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(Mathf.MoveTowards(Rb.linearVelocity.x, 0f, 22f * Time.deltaTime), Rb.linearVelocity.y);
                    if (_timer <= 0f) _state = State.Approach;
                    break;
            }
        }

        private void SpawnWave(Vector2 dir, float spd, float dmg, bool parryable, Color tint)
        {
            var go = new GameObject("EclipseWave");
            go.layer = LayerMask.NameToLayer("Projectile");
            go.transform.position = transform.position + new Vector3(dir.x * 0.9f, 0.85f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = shockwaveSprite;
            sr.color = tint;
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 15;
            go.transform.localScale = Vector3.one * 1.55f;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.30f;
            var proj = go.AddComponent<CursedProjectile>();
            proj.isParryable = parryable;
            proj.Launch(dir, spd, dmg, gameObject);
        }

        private void TryMeleeHit(float damage, float range, bool parryable)
        {
            if (PlayerTarget == null) return;
            float dx = PlayerTarget.position.x - transform.position.x;
            float dy = Mathf.Abs(PlayerTarget.position.y - transform.position.y);
            if (Mathf.Abs(dx) <= range && dy <= 2.5f)
            {
                PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                {
                    amount = damage,
                    knockback = new Vector2(Mathf.Sign(dx) * 8.5f, 4.6f),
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
            GameEvents.RaiseBannerMessage("三部曲终局达成！蚀月堕天圣主已伏诛！");
            Anim.Play(deathFrames, 7f, false, null, null, true);
        }
    }
}
