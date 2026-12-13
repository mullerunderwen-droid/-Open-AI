using System.Collections.Generic;
using UnityEngine;
using GothicRunner.Core;
using GothicRunner.AI;

namespace GothicRunner.Combat
{
    /// <summary>
    /// Traveling weapon projectile: sword waves, axe earthshatter quakes, katana crescents,
    /// dagger fans, homing arcane orbs/meteors, and high-velocity crossbow bolts.
    /// </summary>
    public class PlayerSlashWave : MonoBehaviour
    {
        private Vector2 _velocity;
        private float _speed;
        private float _damage;
        private float _lifetime = 0.65f;
        private bool _piercing;
        private bool _isHeavy;
        private bool _canReflectProjectiles;
        private GameObject _owner;
        private bool _homing;
        private float _homingTurnRate;
        private bool _meteorExplode;
        private float _meteorRadius;
        private float _meteorAoeDamage;
        private readonly HashSet<Collider2D> _hit = new HashSet<Collider2D>();

        public static PlayerSlashWave Spawn(
            Vector3 pos,
            Vector2 dir,
            float speed,
            float damage,
            float lifetime,
            Color color,
            GameObject owner,
            bool piercing,
            bool isHeavy,
            Vector2 scale,
            Sprite overrideSprite = null,
            bool canReflectProjectiles = false)
        {
            var go = new GameObject("PlayerSlashWave");
            go.transform.position = pos;
            Vector2 normDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            float angle = Mathf.Atan2(normDir.y, normDir.x) * Mathf.Rad2Deg;
            go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);

            var sr = go.AddComponent<SpriteRenderer>();
            Sprite drawn = overrideSprite;
            if (drawn == null)
            {
                var vfx = CombatVfxSpawner.Instance;
                if (vfx != null)
                {
                    if (!piercing && vfx.arcaneCastFrames != null && vfx.arcaneCastFrames.Length > 1)
                        drawn = vfx.arcaneCastFrames[1];
                    else if (isHeavy && vfx.parryCrossFrames != null && vfx.parryCrossFrames.Length > 1 && color.g > 0.7f)
                        drawn = vfx.parryCrossFrames[1];
                    else if (vfx.swordSlashFrames != null && vfx.swordSlashFrames.Length > 2)
                        drawn = vfx.swordSlashFrames[2];
                }
            }
            sr.sprite = drawn != null ? drawn : GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();
            sr.color = drawn != null ? (overrideSprite != null ? Color.Lerp(Color.white, color, 0.25f) : Color.white) : color;
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 16;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.95f, 0.85f);

            var wave = go.AddComponent<PlayerSlashWave>();
            wave._speed = speed;
            wave._velocity = normDir * speed;
            wave._damage = damage;
            wave._lifetime = lifetime;
            wave._piercing = piercing;
            wave._isHeavy = isHeavy;
            wave._canReflectProjectiles = canReflectProjectiles;
            wave._owner = owner;
            return wave;
        }

        public PlayerSlashWave EnableHoming(float turnRate = 7.5f)
        {
            _homing = true;
            _homingTurnRate = turnRate;
            return this;
        }

        public PlayerSlashWave EnableMeteorExplode(float radius, float aoeDamage)
        {
            _meteorExplode = true;
            _meteorRadius = radius;
            _meteorAoeDamage = aoeDamage;
            return this;
        }

        private void Update()
        {
            if (_homing)
            {
                EnemyBase best = null;
                float bestDist = 14f;
                var enemies = FindObjectsByType<EnemyBase>(FindObjectsSortMode.None);
                foreach (var e in enemies)
                {
                    if (e == null || e.IsDeadState) continue;
                    float d = Vector2.Distance(transform.position, e.transform.position + Vector3.up * 0.9f);
                    if (d < bestDist) { bestDist = d; best = e; }
                }
                if (best != null)
                {
                    Vector2 toTarget = ((Vector2)(best.transform.position + Vector3.up * 0.9f) - (Vector2)transform.position).normalized;
                    Vector2 curDir = _velocity.normalized;
                    Vector2 newDir = Vector2.Lerp(curDir, toTarget, Mathf.Clamp01(_homingTurnRate * Time.deltaTime)).normalized;
                    _velocity = newDir * _speed;
                    float angle = Mathf.Atan2(newDir.y, newDir.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0f, 0f, angle);
                }
            }

            transform.position += (Vector3)(_velocity * Time.deltaTime);
            _lifetime -= Time.deltaTime;
            if (_lifetime <= 0f)
            {
                if (_meteorExplode) TriggerMeteorBlast();
                Destroy(gameObject);
            }
        }

        private void TriggerMeteorBlast()
        {
            _meteorExplode = false;
            CombatVfxSpawner.SpawnBurst(transform.position, new Color(0.80f, 0.42f, 1f, 1f), 12, 5);
            CombatVfxSpawner.SpawnBurst(transform.position, new Color(1f, 0.72f, 0.25f, 1f), 8, 6);
            GameEvents.RaiseScreenShakeRequested(0.24f);
            GameEvents.RaiseSfxRequested(SfxId.SlashHeavy);

            int enemyMask = LayerMask.GetMask("Enemy");
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, _meteorRadius, enemyMask);
            var hitSet = new HashSet<IDamageable>();
            foreach (var c in hits)
            {
                if (c == null || c.CompareTag("Player")) continue;
                var dmg = c.GetComponentInParent<IDamageable>();
                if (dmg == null || !hitSet.Add(dmg)) continue;
                dmg.TakeDamage(new DamageInfo
                {
                    amount = _meteorAoeDamage,
                    knockback = new Vector2(Mathf.Sign(c.transform.position.x - transform.position.x) * 4.5f, 3.8f),
                    hitPoint = c.ClosestPoint(transform.position),
                    attacker = _owner,
                    isHeavy = true,
                    isParryable = false,
                    isCrit = true
                });
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null || _hit.Contains(other) || other.CompareTag("Player")) return;
            if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
            {
                if (_meteorExplode)
                {
                    TriggerMeteorBlast();
                    Destroy(gameObject);
                    return;
                }
                if (!_piercing) Destroy(gameObject);
                return;
            }
            _hit.Add(other);

            var proj = other.GetComponent<CursedProjectile>();
            if (proj != null && !proj.ReflectedByPlayer)
            {
                if (_canReflectProjectiles)
                    proj.ReflectFromPlayer(_owner);
                return;
            }

            var dmg = other.GetComponentInParent<IDamageable>();
            if (dmg == null) return;

            dmg.TakeDamage(new DamageInfo
            {
                amount = _damage,
                knockback = new Vector2(Mathf.Sign(_velocity.x == 0f ? 1f : _velocity.x) * (_isHeavy ? 6.5f : 3.2f), 2.5f),
                hitPoint = other.ClosestPoint(transform.position),
                attacker = _owner,
                isHeavy = _isHeavy,
                isParryable = false,
                isCrit = _isHeavy
            });
            GameEvents.RaiseSfxRequested(SfxId.HitEnemy);

            if (_meteorExplode)
            {
                TriggerMeteorBlast();
                Destroy(gameObject);
                return;
            }
            if (!_piercing) Destroy(gameObject);
        }
    }
}
