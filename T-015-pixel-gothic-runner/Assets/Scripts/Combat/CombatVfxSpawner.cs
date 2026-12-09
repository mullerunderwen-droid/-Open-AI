using UnityEngine;
using GothicRunner.Core;

namespace GothicRunner.Combat
{
    /// <summary>
    /// Procedural pixel hit-sparks & parry flash bursts for visceral combat feedback.
    /// </summary>
    public class CombatVfxSpawner : MonoBehaviour
    {
        private void OnEnable()
        {
            GameEvents.OnDamageDealt += HandleDamage;
            GameEvents.OnParrySucceeded += HandleParry;
        }

        private void OnDisable()
        {
            GameEvents.OnDamageDealt -= HandleDamage;
            GameEvents.OnParrySucceeded -= HandleParry;
        }

        private static void HandleDamage(DamageInfo info, GameObject target)
        {
            if (target == null) return;
            Vector3 pos = info.hitPoint.sqrMagnitude > 0.01f ? (Vector3)info.hitPoint : target.transform.position + Vector3.up * 0.9f;
            Color c = info.isCrit ? new Color(1f, 0.85f, 0.22f, 1f) : new Color(1f, 0.42f, 0.32f, 1f);
            SpawnBurst(pos, c, info.isHeavy ? 8 : 5);
        }

        private static void HandleParry(GameObject attacker)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
                SpawnBurst(p.transform.position + Vector3.up * 0.9f, new Color(1f, 0.92f, 0.35f, 1f), 10);
        }

        public static void SpawnBurst(Vector3 pos, Color col, int count)
        {
            var sp = GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("SparkVfx");
                go.transform.position = pos;
                go.transform.localScale = Vector3.one * Random.Range(0.10f, 0.22f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.color = col;
                sr.sortingLayerName = "Foreground";
                sr.sortingOrder = 22;
                var spark = go.AddComponent<SparkParticle>();
                float ang = Random.Range(0f, Mathf.PI * 2f);
                spark.vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(3.5f, 8.5f);
            }
        }
    }

    public class SparkParticle : MonoBehaviour
    {
        public Vector2 vel;
        private float _life = 0.24f;
        private SpriteRenderer _sr;

        private void Awake() => _sr = GetComponent<SpriteRenderer>();

        private void Update()
        {
            transform.position += (Vector3)(vel * Time.deltaTime);
            vel *= 0.92f;
            _life -= Time.deltaTime;
            if (_sr != null)
            {
                var c = _sr.color;
                c.a = Mathf.Clamp01(_life / 0.24f);
                _sr.color = c;
            }
            if (_life <= 0f) Destroy(gameObject);
        }
    }
}
