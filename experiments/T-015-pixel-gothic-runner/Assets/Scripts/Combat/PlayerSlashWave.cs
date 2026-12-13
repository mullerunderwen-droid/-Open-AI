using System.Collections.Generic;
using UnityEngine;
using GothicRunner.Core;

namespace GothicRunner.Combat
{
    /// <summary>
    /// Traveling sword-wave, arcane bolt, or parry counter-wave fired by player weapon archetypes.
    /// </summary>
    public class PlayerSlashWave : MonoBehaviour
    {
        private Vector2 _velocity;
        private float _damage;
        private float _lifetime = 0.65f;
        private bool _piercing;
        private bool _isHeavy;
        private GameObject _owner;
        private readonly HashSet<Collider2D> _hit = new HashSet<Collider2D>();

        public static PlayerSlashWave Spawn(Vector3 pos, Vector2 dir, float speed, float damage, float lifetime, Color color, GameObject owner, bool piercing, bool isHeavy, Vector2 scale)
        {
            var go = new GameObject("PlayerSlashWave");
            go.transform.position = pos;
            go.transform.localScale = new Vector3(scale.x * (dir.x >= 0 ? 1f : -1f), scale.y, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            Sprite drawn = null;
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
            sr.sprite = drawn != null ? drawn : GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();
            sr.color = drawn != null ? Color.white : color;
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 16;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.0f, 1.0f);

            var wave = go.AddComponent<PlayerSlashWave>();
            wave._velocity = dir.normalized * speed;
            wave._damage = damage;
            wave._lifetime = lifetime;
            wave._piercing = piercing;
            wave._isHeavy = isHeavy;
            wave._owner = owner;
            return wave;
        }

        private void Update()
        {
            transform.position += (Vector3)(_velocity * Time.deltaTime);
            _lifetime -= Time.deltaTime;
            if (_lifetime <= 0f)
                Destroy(gameObject);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null || _hit.Contains(other) || other.CompareTag("Player")) return;
            if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
            {
                if (!_piercing) Destroy(gameObject);
                return;
            }
            _hit.Add(other);

            var proj = other.GetComponent<CursedProjectile>();
            if (proj != null && !proj.ReflectedByPlayer)
            {
                proj.ReflectFromPlayer(_owner);
                return;
            }

            var dmg = other.GetComponentInParent<IDamageable>();
            if (dmg == null) return;

            dmg.TakeDamage(new DamageInfo
            {
                amount = _damage,
                knockback = new Vector2(Mathf.Sign(_velocity.x) * (_isHeavy ? 6.5f : 3.2f), 2.5f),
                hitPoint = other.ClosestPoint(transform.position),
                attacker = _owner,
                isHeavy = _isHeavy,
                isParryable = false,
                isCrit = _isHeavy
            });
            GameEvents.RaiseSfxRequested(SfxId.HitEnemy);
            if (!_piercing) Destroy(gameObject);
        }
    }
}
