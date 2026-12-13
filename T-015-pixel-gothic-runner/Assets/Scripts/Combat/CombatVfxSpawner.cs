using UnityEngine;
using GothicRunner.Core;

namespace GothicRunner.Combat
{
    /// <summary>
    /// Drawn pixel-art weapon slash VFX & particle bursts for visceral weapon-differentiated combat feedback.
    /// </summary>
    public class CombatVfxSpawner : MonoBehaviour
    {
        public static CombatVfxSpawner Instance { get; private set; }

        [Header("Drawn VFX Sheets")]
        public Sprite[] swordSlashFrames;
        public Sprite[] katanaSlashFrames;
        public Sprite[] arcaneCastFrames;
        public Sprite[] parryCrossFrames;
        public Sprite[] axeCleaveFrames;
        public Sprite[] daggerCrossFrames;
        public Sprite[] crossbowBoltFrames;
        public Sprite[] particleSprites; // 0:HitSpark, 1:CritStar, 2:BloodDrop, 3:DashMote, 4:ParryRing, 5:ArcaneRune, 6:Ember, 7:Miasma

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            GameEvents.OnDamageDealt += HandleDamage;
            GameEvents.OnParrySucceeded += HandleParry;
            GameEvents.OnPlayerDashed += HandleDash;
        }

        private void OnDisable()
        {
            GameEvents.OnDamageDealt -= HandleDamage;
            GameEvents.OnParrySucceeded -= HandleParry;
            GameEvents.OnPlayerDashed -= HandleDash;
        }

        private static void HandleDamage(DamageInfo info, GameObject target)
        {
            if (target == null) return;
            Vector3 pos = info.hitPoint.sqrMagnitude > 0.01f ? (Vector3)info.hitPoint : target.transform.position + Vector3.up * 0.9f;
            int pIdx = info.isCrit ? 1 : (info.isHeavy ? 2 : 0);
            Color c = info.isCrit ? new Color(1f, 0.92f, 0.45f, 1f) : Color.white;
            SpawnBurst(pos, c, info.isHeavy ? 9 : 6, pIdx);
        }

        private static void HandleParry(GameObject attacker)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                Vector3 center = p.transform.position + Vector3.up * 0.9f;
                SpawnBurst(center, Color.white, 14, 4);
                SpawnBurst(center, new Color(1f, 0.92f, 0.35f, 1f), 8, 1);
                SpawnWeaponSwingVfx(p.transform.position, "Parry", 5, p.transform.localScale.x >= 0f ? 1 : -1);
            }
        }

        private static void HandleDash()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
                SpawnBurst(p.transform.position + Vector3.up * 0.6f, new Color(0.75f, 0.95f, 1f, 0.95f), 7, 3);
        }

        public static void SpawnWeaponSwingVfx(Vector3 pos, WeaponClass weaponClass, int comboStep, int facingDir)
        {
            var inst = Instance;
            Sprite[] frames = null;
            float scaleMul = comboStep == 5 ? 1.95f : (comboStep == 4 ? 1.78f : 1.55f);
            float fps = 20f;
            float reachX = comboStep == 3 ? 1.25f : 0.88f;
            Color tint = Color.white;
            int burstIdx = -1;
            Color burstCol = Color.white;

            if (inst != null)
            {
                switch (weaponClass)
                {
                    case WeaponClass.Axe:
                        frames = inst.axeCleaveFrames != null && inst.axeCleaveFrames.Length > 0 && inst.axeCleaveFrames[0] != null
                            ? inst.axeCleaveFrames : inst.swordSlashFrames;
                        scaleMul *= 1.28f;
                        fps = 16f;
                        reachX = 1.05f;
                        burstIdx = 6; // Ember
                        burstCol = new Color(1f, 0.52f, 0.16f, 0.95f);
                        break;
                    case WeaponClass.Katana:
                        frames = inst.katanaSlashFrames;
                        scaleMul *= 1.15f;
                        fps = 26f;
                        reachX = 1.32f;
                        burstIdx = 3; // DashMote
                        burstCol = new Color(0.70f, 0.95f, 1f, 0.95f);
                        break;
                    case WeaponClass.Dagger:
                        frames = inst.daggerCrossFrames != null && inst.daggerCrossFrames.Length > 0 && inst.daggerCrossFrames[0] != null
                            ? inst.daggerCrossFrames : inst.katanaSlashFrames;
                        scaleMul *= 0.88f;
                        fps = 30f;
                        reachX = 0.72f;
                        burstIdx = 7; // Miasma
                        burstCol = new Color(0.32f, 1f, 0.72f, 0.92f);
                        break;
                    case WeaponClass.Staff:
                        frames = inst.arcaneCastFrames;
                        scaleMul *= 1.12f;
                        fps = 22f;
                        reachX = 1.08f;
                        burstIdx = 5; // ArcaneRune
                        burstCol = new Color(0.76f, 0.48f, 1f, 0.95f);
                        break;
                    case WeaponClass.Crossbow:
                        frames = inst.crossbowBoltFrames != null && inst.crossbowBoltFrames.Length > 0 && inst.crossbowBoltFrames[0] != null
                            ? inst.crossbowBoltFrames : inst.parryCrossFrames;
                        scaleMul *= 0.92f;
                        fps = 28f;
                        reachX = 0.98f;
                        burstIdx = 0; // HitSpark
                        burstCol = new Color(1f, 0.88f, 0.42f, 0.95f);
                        break;
                    default: // Sword
                        frames = inst.swordSlashFrames;
                        burstIdx = 6;
                        burstCol = new Color(1f, 0.45f, 0.32f, 0.92f);
                        break;
                }
            }

            if (frames == null || frames.Length == 0 || frames[0] == null)
            {
                SpawnSlashArc(pos, comboStep, facingDir, false);
                return;
            }

            var go = new GameObject($"WeaponVfx_{weaponClass}_S{comboStep}");
            go.transform.position = pos + new Vector3(facingDir * reachX, 0.95f, 0f);
            float tilt = comboStep == 2 ? 24f * facingDir : (comboStep == 4 ? -18f * facingDir : 0f);
            if (weaponClass == WeaponClass.Crossbow) tilt = 0f;
            go.transform.localScale = new Vector3(facingDir * scaleMul, (comboStep == 2 && weaponClass != WeaponClass.Crossbow ? -1f : 1f) * scaleMul, 1f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, tilt);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.color = tint;
            sr.sortingLayerName = "Foreground";
            sr.sortingOrder = 22;
            var player = go.AddComponent<AnimatedVfxOnce>();
            player.frames = frames;
            player.fps = fps;

            if (burstIdx >= 0)
                SpawnBurst(go.transform.position, burstCol, comboStep == 5 ? 7 : 4, burstIdx);
        }

        public static void SpawnMagicCircle(Vector3 pos, Color col, float duration = 1.05f)
        {
            var inst = Instance;
            Sprite sp = (inst != null && inst.arcaneCastFrames != null && inst.arcaneCastFrames.Length > 2 && inst.arcaneCastFrames[2] != null)
                ? inst.arcaneCastFrames[2]
                : GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();

            var go = new GameObject("AstralMagicCircle");
            go.transform.position = pos;
            go.transform.localScale = new Vector3(2.8f, 0.85f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.color = col;
            sr.sortingLayerName = "Foreground";
            sr.sortingOrder = 20;
            var pulse = go.AddComponent<MagicCirclePulse>();
            pulse.duration = duration;
            SpawnBurst(pos + Vector3.up * 0.4f, col, 10, 5);
        }

        public static void SpawnWeaponSwingVfx(Vector3 pos, string archetype, int comboStep, int facingDir)
        {
            var inst = Instance;
            Sprite[] frames = null;
            if (inst != null)
            {
                if (archetype == "Parry") frames = inst.parryCrossFrames;
                else if (archetype == "FastBlade") frames = inst.katanaSlashFrames;
                else if (archetype == "ArcaneRanged") frames = inst.arcaneCastFrames;
                else frames = inst.swordSlashFrames;
            }

            if (frames == null || frames.Length == 0 || frames[0] == null)
            {
                SpawnSlashArc(pos, comboStep, facingDir, archetype == "Parry");
                return;
            }

            var go = new GameObject($"WeaponVfx_{archetype}_S{comboStep}");
            float reachX = comboStep == 3 ? 1.25f : 0.85f;
            go.transform.position = pos + new Vector3(facingDir * reachX, 0.95f, 0f);
            float scaleMul = archetype == "Parry" ? 2.1f : (comboStep == 5 ? 1.95f : (comboStep == 4 ? 1.80f : 1.55f));
            float tilt = comboStep == 2 ? 24f * facingDir : (comboStep == 4 ? -18f * facingDir : 0f);
            go.transform.localScale = new Vector3(facingDir * scaleMul, (comboStep == 2 ? -1f : 1f) * scaleMul, 1f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, tilt);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.sortingLayerName = "Foreground";
            sr.sortingOrder = 22;
            var player = go.AddComponent<AnimatedVfxOnce>();
            player.frames = frames;
            player.fps = archetype == "FastBlade" ? 24f : 20f;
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
                    case 1: col = new Color(1f, 0.35f, 0.32f, 0.88f); scale = new Vector3(1.85f, 0.24f, 1f); angle = -6f * facingDir; break;
                    case 2: col = new Color(0.42f, 0.92f, 1f, 0.90f); scale = new Vector3(1.95f, 0.26f, 1f); angle = 36f * facingDir; break;
                    case 3: col = new Color(1f, 0.82f, 0.25f, 0.92f); scale = new Vector3(2.65f, 0.18f, 1f); angle = 0f; break;
                    case 4: col = new Color(0.82f, 0.42f, 1f, 0.90f); scale = new Vector3(2.45f, 0.52f, 1f); angle = -22f * facingDir; break;
                    default: col = new Color(1f, 0.52f, 0.14f, 0.96f); scale = new Vector3(2.55f, 0.68f, 1f); angle = 28f * facingDir; break;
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

        public static void SpawnBurst(Vector3 pos, Color col, int count, int particleIndex = 0)
        {
            Sprite sp = null;
            if (Instance != null && Instance.particleSprites != null && particleIndex >= 0 && particleIndex < Instance.particleSprites.Length)
                sp = Instance.particleSprites[particleIndex];
            bool hasDrawn = sp != null;
            if (!hasDrawn) sp = GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("SparkVfx");
                go.transform.position = pos;
                go.transform.localScale = Vector3.one * (hasDrawn ? Random.Range(0.42f, 0.72f) : Random.Range(0.10f, 0.22f));
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.color = col;
                sr.sortingLayerName = "Foreground";
                sr.sortingOrder = 22;
                var spark = go.AddComponent<SparkParticle>();
                float ang = Random.Range(0f, Mathf.PI * 2f);
                spark.vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(3.2f, 8.2f);
            }
        }
    }

    public class AnimatedVfxOnce : MonoBehaviour
    {
        public Sprite[] frames;
        public float fps = 20f;
        private SpriteRenderer _sr;
        private float _t;
        private int _idx;

        private void Awake() => _sr = GetComponent<SpriteRenderer>();

        private void Update()
        {
            if (frames == null || frames.Length == 0) { Destroy(gameObject); return; }
            _t += Time.deltaTime;
            int next = Mathf.FloorToInt(_t * fps);
            if (next >= frames.Length) { Destroy(gameObject); return; }
            if (next != _idx)
            {
                _idx = next;
                if (_sr != null && frames[_idx] != null) _sr.sprite = frames[_idx];
            }
        }
    }

    public class SparkParticle : MonoBehaviour
    {
        public Vector2 vel;
        private float _life = 0.26f;
        private SpriteRenderer _sr;

        private void Awake() => _sr = GetComponent<SpriteRenderer>();

        private void Update()
        {
            transform.position += (Vector3)(vel * Time.deltaTime);
            vel *= 0.91f;
            _life -= Time.deltaTime;
            if (_sr != null)
            {
                var c = _sr.color;
                c.a = Mathf.Clamp01(_life / 0.26f);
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

    public class MagicCirclePulse : MonoBehaviour
    {
        public float duration = 1.05f;
        private float _t;
        private SpriteRenderer _sr;

        private void Awake() => _sr = GetComponent<SpriteRenderer>();

        private void Update()
        {
            _t += Time.deltaTime;
            float p = Mathf.Clamp01(_t / Mathf.Max(0.1f, duration));
            float pulse = 1f + Mathf.Sin(_t * 14f) * 0.08f;
            transform.localScale = new Vector3(2.8f * pulse, 0.85f * pulse, 1f);
            if (_sr != null)
            {
                var c = _sr.color;
                c.a = p > 0.7f ? Mathf.Lerp(0.95f, 0f, (p - 0.7f) / 0.3f) : 0.92f;
                _sr.color = c;
            }
            if (_t >= duration) Destroy(gameObject);
        }
    }
}
