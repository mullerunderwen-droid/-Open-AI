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
            {
                Vector3 center = p.transform.position + Vector3.up * 0.9f;
                SpawnBurst(center, new Color(1f, 0.92f, 0.35f, 1f), 16);
                SpawnSlashArc(center, 5, p.transform.localScale.x >= 0f ? 1 : -1, true);
            }
        }

        public static void SpawnSlashArc(Vector3 pos, int comboStep, int facingDir, bool isParryFlash = false)
        {
            var sp = GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();
            var go = new GameObject($"SlashArc_Step{comboStep}");
            go.transform.position = pos + new Vector3(facingDir * (comboStep == 3 ? 1.15f : 0.75f), 0.85f, 0f);

            Color col;
            Vector3 scale;
            float angle;
            if (isParryFlash)
            {
                col = new Color(1f, 0.92f, 0.28f, 0.95f);
                scale = new Vector3(2.2f, 2.2f, 1f);
                angle = 45f;
            }
            else
            {
                switch (comboStep)
                {
                    case 1: // Horizontal crimson sweep
                        col = new Color(1f, 0.35f, 0.32f, 0.88f);
                        scale = new Vector3(1.85f, 0.24f, 1f);
                        angle = -6f * facingDir;
                        break;
                    case 2: // Rising reverse cyan-gold slash
                        col = new Color(0.42f, 0.92f, 1f, 0.90f);
                        scale = new Vector3(1.95f, 0.26f, 1f);
                        angle = 36f * facingDir;
                        break;
                    case 3: // Forward piercing lance thrust
                        col = new Color(1f, 0.82f, 0.25f, 0.92f);
                        scale = new Vector3(2.65f, 0.18f, 1f);
                        angle = 0f;
                        break;
                    case 4: // Dual-spin whirlwind cleave
                        col = new Color(0.82f, 0.42f, 1f, 0.90f);
                        scale = new Vector3(2.45f, 0.52f, 1f);
                        angle = -22f * facingDir;
                        break;
                    default: // Step 5: Executioner blazing finisher
                        col = new Color(1f, 0.52f, 0.14f, 0.96f);
                        scale = new Vector3(2.55f, 0.68f, 1f);
                        angle = 28f * facingDir;
                        break;
                }
            }

            go.transform.localScale = scale;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.color = col;
            sr.sortingLayerName = "Foreground";
            sr.sortingOrder = 21;
            var fx = go.AddComponent<SlashArcFade>();
            fx.expandRate = isParryFlash ? 6.5f : 3.2f;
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

    public class SlashArcFade : MonoBehaviour
    {
        public float expandRate = 3.2f;
        private float _life = 0.16f;
        private SpriteRenderer _sr;

        private void Awake() => _sr = GetComponent<SpriteRenderer>();

        private void Update()
        {
            _life -= Time.deltaTime;
            transform.localScale += new Vector3(expandRate * Time.deltaTime, 0f, 0f);
            if (_sr != null)
            {
                var c = _sr.color;
                c.a = Mathf.Clamp01(_life / 0.16f);
                _sr.color = c;
            }
            if (_life <= 0f) Destroy(gameObject);
        }
    }
}
