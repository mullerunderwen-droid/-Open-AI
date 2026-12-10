using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Combat;

namespace GothicRunner.AI
{
    /// <summary>
    /// Hovering astral wraith alternating parryable scythe dives and unparryable twin astral waves.
    /// </summary>
    public class AbyssWraithAI : EnemyBase
    {
        public Sprite[] idleFrames;
        public Sprite[] moveFrames;
        public Sprite[] attackFrames;
        public Sprite[] hitFrames;
        public Sprite[] deathFrames;
        public Sprite projectileSprite;

        [SerializeField] private float hoverSpeed = 4.6f;
        [SerializeField] private float diveDamage = 28f;

        private enum State { Hover, DiveWindup, DiveStrike, WaveWindup, Recover }
        private State _state = State.Hover;
        private float _timer;
        private Vector3 _originPos;
        private Vector2 _diveDir;
        private bool _useWaveNext;

        protected override void Awake()
        {
            maxHp = 165;
            expReward = 135;
            enemyTitle = "深渊怨灵死神";
            aggroRange = 16f;
            base.Awake();
            _originPos = transform.position;
            if (Rb != null)
            {
                Rb.gravityScale = 0f;
                Rb.bodyType = RigidbodyType2D.Kinematic;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || IsStaggered) return;
            if (PlayerTarget == null) { Anim.Play(idleFrames, 6f, true); return; }

            float dist = Vector2.Distance(transform.position, PlayerTarget.position);
            bool inAggro = dist <= aggroRange && Mathf.Abs(PlayerTarget.position.y - transform.position.y) < 10f;
            SetCombatAggro(inAggro);

            switch (_state)
            {
                case State.Hover:
                    if (!inAggro)
                    {
                        float bobY = _originPos.y + Mathf.Sin(Time.time * 2.2f) * 0.45f;
                        transform.position = Vector3.MoveTowards(transform.position, new Vector3(_originPos.x, bobY, 0f), hoverSpeed * 0.5f * Time.deltaTime);
                        Anim.Play(idleFrames, 6f, true);
                        break;
                    }
                    FaceTarget();
                    Vector3 perch = PlayerTarget.position + new Vector3(Mathf.Sign(transform.position.x - PlayerTarget.position.x) * 3.8f, 2.2f, 0f);
                    transform.position = Vector3.MoveTowards(transform.position, perch, hoverSpeed * Time.deltaTime);
                    Anim.Play(moveFrames, 8f, true);

                    if (dist <= 6.2f)
                    {
                        if (_useWaveNext)
                        {
                            _state = State.WaveWindup;
                            _timer = 0.52f;
                            ShowTelegraph(true, "破防!闪避!");
                            Rim?.TriggerTemporaryRim(new Color(1f, 0.25f, 0.45f, 0.95f), 0.52f);
                        }
                        else
                        {
                            _state = State.DiveWindup;
                            _timer = 0.44f;
                            _diveDir = ((PlayerTarget.position + Vector3.up * 0.7f) - transform.position).normalized;
                            ShowTelegraph(true, "冥斩!");
                            Rim?.TriggerTemporaryRim(new Color(0.75f, 0.45f, 1f, 0.95f), 0.44f);
                        }
                        _useWaveNext = !_useWaveNext;
                    }
                    break;

                case State.DiveWindup:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        _state = State.DiveStrike;
                        _timer = 0.40f;
                        if (attackFrames != null && attackFrames.Length > 0)
                            Anim.Play(attackFrames, 10f, false, null, null, true);
                        GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);
                    }
                    break;

                case State.DiveStrike:
                    _timer -= Time.deltaTime;
                    transform.position += (Vector3)(_diveDir * 13.5f * Time.deltaTime);
                    if (Vector2.Distance(transform.position, PlayerTarget.position + Vector3.up * 0.6f) < 1.45f)
                    {
                        PlayerTarget.GetComponent<IDamageable>()?.TakeDamage(new DamageInfo
                        {
                            amount = diveDamage * damageMultiplier,
                            knockback = new Vector2(Mathf.Sign(_diveDir.x) * 6.5f, 3.8f),
                            hitPoint = PlayerTarget.position + Vector3.up * 0.7f,
                            attacker = gameObject,
                            isParryable = true
                        });
                        _state = State.Recover;
                        _timer = 0.9f;
                    }
                    else if (_timer <= 0f)
                    {
                        _state = State.Recover;
                        _timer = 0.8f;
                    }
                    break;

                case State.WaveWindup:
                    FaceTarget();
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f)
                    {
                        ShowTelegraph(false);
                        FireUnparryableTwinWaves();
                        _state = State.Recover;
                        _timer = 1.15f;
                    }
                    break;

                case State.Recover:
                    _timer -= Time.deltaTime;
                    transform.position = Vector3.MoveTowards(transform.position, transform.position + Vector3.up * 1.2f, 2.2f * Time.deltaTime);
                    if (_timer <= 0f) _state = State.Hover;
                    break;
            }
        }

        private void FireUnparryableTwinWaves()
        {
            if (PlayerTarget == null) return;
            GameEvents.RaiseSfxRequested(SfxId.ProjectileCast);
            Vector2 dir = ((PlayerTarget.position + Vector3.up * 0.7f) - transform.position).normalized;
            foreach (float ang in new[] { -7f, 7f })
            {
                var go = new GameObject("AstralWave");
                go.layer = LayerMask.NameToLayer("Projectile");
                go.transform.position = transform.position;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = projectileSprite;
                sr.color = new Color(0.85f, 0.32f, 1f, 1f);
                sr.sortingLayerName = "Actors";
                sr.sortingOrder = 15;
                go.transform.localScale = Vector3.one * 1.25f;
                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.28f;
                var proj = go.AddComponent<CursedProjectile>();
                proj.isParryable = false;
                proj.Launch(Quaternion.Euler(0f, 0f, ang) * dir, 10.8f, 26f * damageMultiplier, gameObject);
            }
        }

        protected override void OnDamaged(DamageInfo info)
        {
            if (hitFrames != null && hitFrames.Length > 0)
                Anim.Play(hitFrames, 10f, false, null, null, true);
        }

        protected override void OnStaggerEnded() => _state = State.Hover;

        protected override void Die()
        {
            base.Die();
            Anim.Play(deathFrames, 8f, false, null, null, true);
        }
    }
}
