using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    /// <summary>
    /// Chapter 4 Boss: Frost Ossuary Archlich Velgar (Opus Boss_Elite Frost Variant).
    /// Distinct kit: Frost-Lance Fan, Blink Glacial Slam, and Phase-2 Overhead Ice Rain + Frost Nova.
    /// </summary>
    public class OssuaryArchlichBossAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackAFrames;
        public Sprite[] attackBFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;
        public Sprite frostProjectileSprite;

        [SerializeField] private float moveSpeed = 4.2f;
        [SerializeField] private float attackRange = 3.4f;

        private enum State { Dormant, Approach, WindupFrostVolley, WindupGlacialBlink, WindupIceRain, Recover }
        private State _state = State.Dormant;
        private float _timer;
        private int _phase = 1;
        private bool _encounterStarted;
        private Vector3 _bossSpawnPos;
        private int _patternIndex;

        protected override void Awake()
        {
            isChapterFinalBoss = true;
            maxHp = 2850;
            expReward = 1400;
            enemyTitle = "霜骸教皇 · 维尔加";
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
            Rim?.SetDefaultRimColor(new Color(0.45f, 0.88f, 1f, 0.55f));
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
            GameEvents.RaiseBannerMessage($"第四章首领战：{enemyTitle}");
        }

        public override bool TakeDamage(DamageInfo info)
        {
            bool ok = base.TakeDamage(info);
            if (ok)
            {
                if (_phase < 2 && CurrentHp > 0 && CurrentHp <= maxHp * 0.65f)
                {
                    _phase = 2;
                    Rim?.SetDefaultRimColor(new Color(0.25f, 0.96f, 1f, 0.85f));
                    GameEvents.RaiseBannerMessage("二阶段：绝对零度 · 霜骸觉醒！");
                    GameEvents.RaiseScreenShakeRequested(0.36f);
                }
                if (_phase < 3 && CurrentHp > 0 && CurrentHp <= maxHp * 0.32f)
                {
                    _phase = 3;
                    Rim?.SetDefaultRimColor(new Color(0.58f, 0.98f, 1f, 0.96f));
                    GameEvents.RaiseBannerMessage("三阶段：永冻绝域 · 冰枪狂潮！");
                    GameEvents.RaiseScreenShakeRequested(0.45f);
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
                    if (dist <= attackRange || _patternIndex % 3 != 1)
                    {
                        int pick = _patternIndex % 3;
                        _patternIndex++;
                        float spdScale = _phase == 3 ? 0.66f : (_phase == 2 ? 0.78f : 0.94f);

                        if (pick == 0)
                        {
                            _state = State.WindupFrostVolley;
                            _timer = 0.56f * spdScale;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, "冰枪齐射!");
                            Rim?.TriggerTemporaryRim(new Color(0.45f, 0.92f, 1f, 1f), _timer);
                            if (attackAFrames != null && attackAFrames.Length >= 2)
                                Anim.Play(new[] { attackAFrames[0], attackAFrames[1] }, 7f, false, null, null, true);
                        }
                        else if (pick == 1)
                        {
                            _state = State.WindupGlacialBlink;
                            _timer = 0.58f * spdScale;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, "瞬步冰斩!");
                            Rim?.TriggerTemporaryRim(new Color(0.70f, 0.96f, 1f, 1f), _timer);
                            if (attackBFrames != null && attackBFrames.Length >= 2)
                                Anim.Play(new[] { attackBFrames[0], attackBFrames[1] }, 7f, false, null, null, true);
                        }
                        else
                        {
                            _state = State.WindupIceRain;
                            _timer = 0.66f * spdScale;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, _phase >= 2 ? "冰锥天降!跑动!" : "寒潮冲击!");
                            Rim?.TriggerTemporaryRim(new Color(0.28f, 0.72f, 1f, 1f), _timer);
                        }
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        float spd = moveSpeed * (_phase >= 2 ? 1.22f : 1f);
                        Rb.linearVelocity = new Vector2(dir * spd, Rb.linearVelocity.y);
                        Anim.Play(moveFrames, 8f, true);
                    }
                    break;

                case State.WindupFrostVolley:
                    FaceTarget();
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        if (attackAFrames != null && attackAFrames.Length >= 4)
                            Anim.Play(new[] { attackAFrames[2], attackAFrames[3] }, 10f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.ProjectileCast);
                        Vector2 aim = ((PlayerTarget.position + Vector3.up * 0.8f) - (transform.position + Vector3.up * 1.2f)).normalized;
                        float[] spread = _phase >= 3 ? new[] { -30f, -18f, -6f, 6f, 18f, 30f } : (_phase >= 2 ? new[] { -24f, -12f, 0f, 12f, 24f } : new[] { -14f, 0f, 14f });
                        foreach (float ang in spread)
                            SpawnFrostBolt(transform.position + Vector3.up * 1.15f, Quaternion.Euler(0f, 0f, ang) * aim, _phase >= 3 ? 13.0f : 11.8f, 27f * damageMultiplier, true, new Color(0.55f, 0.94f, 1f, 1f));
                        _state = State.Recover;
                        _timer = _phase == 3 ? 0.54f : (_phase == 2 ? 0.66f : 0.86f);
                    }
                    break;

                case State.WindupGlacialBlink:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        float side = PlayerTarget.position.x >= _bossSpawnPos.x - 10f ? -2.2f : 2.2f;
                        Vector3 dest = new Vector3(Mathf.Clamp(PlayerTarget.position.x + side, _bossSpawnPos.x - 24f, _bossSpawnPos.x + 8f), _bossSpawnPos.y, 0f);
                        CombatVfxSpawner.SpawnBurst(transform.position + Vector3.up * 1.0f, new Color(0.55f, 0.95f, 1f, 1f), 10);
                        transform.position = dest;
                        FaceTarget();
                        if (attackBFrames != null && attackBFrames.Length >= 4)
                            Anim.Play(new[] { attackBFrames[2], attackBFrames[3] }, 11f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                        GameEvents.RaiseScreenShakeRequested(0.30f);
                        TryMeleeHit(40f * damageMultiplier, attackRange + 0.9f, true);
                        if (_phase >= 2)
                        {
                            SpawnFrostBolt(transform.position + Vector3.up * 0.75f, Vector2.left, 11.5f, 25f * damageMultiplier, true, new Color(0.45f, 0.85f, 1f, 1f));
                            SpawnFrostBolt(transform.position + Vector3.up * 0.75f, Vector2.right, 11.5f, 25f * damageMultiplier, true, new Color(0.45f, 0.85f, 1f, 1f));
                        }
                        _state = State.Recover;
                        _timer = _phase == 3 ? 0.52f : (_phase == 2 ? 0.64f : 0.84f);
                    }
                    break;

                case State.WindupIceRain:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        GameEvents.RaiseSfxRequested(SfxId.TrapTrigger);
                        GameEvents.RaiseScreenShakeRequested(0.28f);
                        float px = PlayerTarget.position.x;
                        float[] offsets = _phase >= 3 ? new[] { -9f, -6f, -3f, 0f, 3f, 6f, 9f } : (_phase >= 2 ? new[] { -6f, -3f, 0f, 3f, 6f } : new[] { -3.5f, 0f, 3.5f });
                        foreach (float ox in offsets)
                        {
                            Vector3 skyOrigin = new Vector3(Mathf.Clamp(px + ox, _bossSpawnPos.x - 26f, _bossSpawnPos.x + 10f), _bossSpawnPos.y + 8.5f, 0f);
                            SpawnFrostBolt(skyOrigin, Vector2.down, _phase >= 3 ? 12.6f : 11.2f, 28f * damageMultiplier, false, new Color(0.68f, 0.96f, 1f, 1f));
                        }
                        _state = State.Recover;
                        _timer = _phase == 3 ? 0.58f : (_phase == 2 ? 0.70f : 0.92f);
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(Mathf.MoveTowards(Rb.linearVelocity.x, 0f, 20f * Time.deltaTime), Rb.linearVelocity.y);
                    if (_timer <= 0f) _state = State.Approach;
                    break;
            }
        }

        private void SpawnFrostBolt(Vector3 origin, Vector2 dir, float spd, float dmg, bool parryable, Color tint)
        {
            var go = new GameObject("FrostLance");
            go.layer = LayerMask.NameToLayer("Projectile");
            go.transform.position = origin;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frostProjectileSprite;
            sr.color = tint;
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 15;
            go.transform.localScale = Vector3.one * 1.45f;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.28f;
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
                    knockback = new Vector2(Mathf.Sign(dx) * 8.5f, 4.5f),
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
            GameEvents.RaiseBannerMessage("霜骸教皇已伏诛！通往终章「灰烬王庭」的传送门已开启！");
            Anim.Play(deathFrames, 7f, false, null, null, true);
        }
    }
}
