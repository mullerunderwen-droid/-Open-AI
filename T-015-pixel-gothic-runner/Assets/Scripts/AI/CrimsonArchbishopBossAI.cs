using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    /// <summary>
    /// Chapter 2 Final Boss: Crimson Plague Archbishop with 2 phases, venom fans, and unparryable guillotine drops.
    /// </summary>
    public class CrimsonArchbishopBossAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackAFrames;
        public Sprite[] attackBFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;
        public Sprite shockwaveSprite;

        [SerializeField] private float moveSpeed = 3.9f;
        [SerializeField] private float attackRange = 3.0f;

        private enum State { Dormant, Approach, WindupSlam, WindupCharge, WindupFan, Recover }
        private State _state = State.Dormant;
        private float _timer;
        private bool _phase2;
        private bool _encounterStarted;
        private Vector3 _bossSpawnPos;
        private int _patternIndex;

        protected override void Awake()
        {
            isChapterFinalBoss = true;
            maxHp = 1120;
            expReward = 580;
            enemyTitle = "猩红疫病大主教 · 玛尔基特";
            aggroRange = 20f;
            base.Awake();
            _bossSpawnPos = transform.position;
            HideWorldHealthBar();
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
            Rim?.SetDefaultRimColor(new Color(0.95f, 0.28f, 0.35f, 0.45f));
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

        protected override float GetKnockbackScale() => 0.12f;

        public override void BeginEncounter()
        {
            if (_encounterStarted || IsDead) return;
            _encounterStarted = true;
            _state = State.Approach;
            CombatEncounterTracker.SetBossActive(true);
            GameEvents.RaiseBossEncounterStarted(enemyTitle, maxHp);
            GameEvents.RaiseBossHealthChanged(CurrentHp, maxHp, false);
            GameEvents.RaiseBannerMessage($"Boss 战：{enemyTitle}");
        }

        public override bool TakeDamage(DamageInfo info)
        {
            bool ok = base.TakeDamage(info);
            if (ok)
            {
                if (!_phase2 && CurrentHp > 0 && CurrentHp <= maxHp * 0.55f)
                {
                    _phase2 = true;
                    Rim?.SetDefaultRimColor(new Color(1f, 0.15f, 0.25f, 0.78f));
                    GameEvents.RaiseBannerMessage("二阶段：血疫狂热！");
                    GameEvents.RaiseScreenShakeRequested(0.35f);
                }
                GameEvents.RaiseBossHealthChanged(CurrentHp, maxHp, _phase2);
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
                    if (dist <= attackRange || _patternIndex % 3 == 2)
                    {
                        int pick = _patternIndex % 3;
                        _patternIndex++;
                        if (pick == 0)
                        {
                            _state = State.WindupSlam;
                            _timer = _phase2 ? 0.46f : 0.60f;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, _phase2 ? "破防!闪避!" : "圣炉重砸!");
                            Rim?.TriggerTemporaryRim(_phase2 ? Color.red : new Color(1f, 0.55f, 0.2f, 1f), _timer);
                            if (attackAFrames != null && attackAFrames.Length >= 2)
                                Anim.Play(new[] { attackAFrames[0], attackAFrames[1] }, 6f, false, null, null, true);
                        }
                        else if (pick == 1)
                        {
                            _state = State.WindupCharge;
                            _timer = _phase2 ? 0.42f : 0.52f;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, "血镰突进!");
                            Rim?.TriggerTemporaryRim(new Color(1f, 0.35f, 0.25f, 1f), _timer);
                            if (attackBFrames != null && attackBFrames.Length >= 2)
                                Anim.Play(new[] { attackBFrames[0], attackBFrames[1] }, 6f, false, null, null, true);
                        }
                        else
                        {
                            _state = State.WindupFan;
                            _timer = _phase2 ? 0.44f : 0.56f;
                            Rb.linearVelocity = Vector2.zero;
                            ShowTelegraph(true, "疫病扇弹!");
                            Rim?.TriggerTemporaryRim(new Color(0.35f, 1f, 0.42f, 1f), _timer);
                        }
                    }
                    else
                    {
                        float dir = Mathf.Sign(PlayerTarget.position.x - transform.position.x);
                        Rb.linearVelocity = new Vector2(dir * (_phase2 ? moveSpeed * 1.25f : moveSpeed), Rb.linearVelocity.y);
                        Anim.Play(moveFrames, 8f, true);
                    }
                    break;

                case State.WindupSlam:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        if (attackAFrames != null && attackAFrames.Length >= 4)
                            Anim.Play(new[] { attackAFrames[2], attackAFrames[3] }, 10f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                        GameEvents.RaiseScreenShakeRequested(0.30f);
                        TryMeleeHit(26f * damageMultiplier, attackRange + 0.8f, !_phase2);
                        SpawnOrb(Vector2.left, 11.5f, 20f * damageMultiplier, true, new Color(1f, 0.28f, 0.22f, 1f));
                        SpawnOrb(Vector2.right, 11.5f, 20f * damageMultiplier, true, new Color(1f, 0.28f, 0.22f, 1f));
                        _state = State.Recover;
                        _timer = _phase2 ? 0.72f : 1.0f;
                    }
                    break;

                case State.WindupCharge:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        float dir = Mathf.Sign(transform.localScale.x);
                        Rb.linearVelocity = new Vector2(dir * 13.0f, Rb.linearVelocity.y);
                        if (attackBFrames != null && attackBFrames.Length >= 4)
                            Anim.Play(new[] { attackBFrames[2], attackBFrames[3] }, 10f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashLight);
                        TryMeleeHit(24f * damageMultiplier, attackRange + 1.0f, true);
                        _state = State.Recover;
                        _timer = _phase2 ? 0.70f : 0.95f;
                    }
                    break;

                case State.WindupFan:
                    FaceTarget();
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        GameEvents.RaiseSfxRequested(SfxId.ProjectileCast);
                        Vector2 baseDir = ((PlayerTarget.position + Vector3.up * 0.7f) - (transform.position + Vector3.up * 1.1f)).normalized;
                        float[] angles = _phase2 ? new[] { -22f, -8f, 8f, 22f } : new[] { -15f, 0f, 15f };
                        foreach (float ang in angles)
                            SpawnOrb(Quaternion.Euler(0f, 0f, ang) * baseDir, 10.5f, 19f * damageMultiplier, !_phase2, new Color(0.45f, 1f, 0.38f, 1f));
                        _state = State.Recover;
                        _timer = _phase2 ? 0.75f : 1.05f;
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    Rb.linearVelocity = new Vector2(Mathf.MoveTowards(Rb.linearVelocity.x, 0f, 20f * Time.deltaTime), Rb.linearVelocity.y);
                    if (_timer <= 0f) _state = State.Approach;
                    break;
            }
        }

        private void SpawnOrb(Vector2 dir, float spd, float dmg, bool parryable, Color tint)
        {
            var go = new GameObject("ArchbishopOrb");
            go.layer = LayerMask.NameToLayer("Projectile");
            go.transform.position = transform.position + new Vector3(dir.x * 0.9f, 0.8f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = shockwaveSprite;
            sr.color = tint;
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 15;
            go.transform.localScale = Vector3.one * 1.45f;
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
            if (Mathf.Abs(dx) <= range && dy <= 2.4f)
            {
                PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                {
                    amount = damage,
                    knockback = new Vector2(Mathf.Sign(dx) * 8f, 4.4f),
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
            GameEvents.RaiseBossHealthChanged(0, maxHp, _phase2);
            GameEvents.RaiseBossDefeated();
            GameEvents.RaiseBannerMessage("猩红大主教已伏诛！前往第三章的传送门已开启");
            Anim.Play(deathFrames, 7f, false, null, null, true);
        }
    }
}
