using UnityEngine;
using UnityEngine.UI;
using GothicRunner.Core;
using GothicRunner.Combat;
using GothicRunner.Progression;

namespace GothicRunner.AI
{
    [RequireComponent(typeof(Rigidbody2D), typeof(SpriteSheetAnimator))]
    public abstract class EnemyBase : MonoBehaviour, IDamageable
    {
        [Header("Base Stats")]
        public string enemyTitle = "Undead";
        public int maxHp = 65;
        public int expReward = 35;
        public EquipmentItemSO guaranteedDrop;
        public float aggroRange = 11f;

        [Header("Difficulty Scaling")]
        public float hpMultiplier = 1f;
        public float damageMultiplier = 1f;
        public bool isChapterFinalBoss;

        protected int CurrentHp;
        protected Rigidbody2D Rb;
        protected SpriteSheetAnimator Anim;
        protected SpriteRimAndFlash Rim;
        protected Transform PlayerTarget;
        protected bool IsDead;
        protected bool IsStaggered;
        protected float StaggerTimer;
        protected bool IsAggroed;

        private Image _hpFill;
        private Image _hpTrail;
        private float _trailRatio = 1f;
        private GameObject _hpBarRoot;
        private GameObject _telegraphGo;
        private bool _combatTracked;
        private float _parryVulnerableTimer;
        private float _armorSunderTimer;
        private int _iaidoMarks;
        private int _bleedStacks;
        private float _bleedTimer;
        private float _bleedTickAccum;

        public int CurrentHealth => CurrentHp;
        public bool IsDeadState => IsDead;
        public int IaidoMarks => _iaidoMarks;
        public int BleedStacks => _bleedStacks;
        public bool IsArmorSundered => _armorSunderTimer > 0f;
        public float GetHpBarFillAmount() => _hpFill != null ? _hpFill.fillAmount : -1f;
        private Vector3 _initialSpawnPos;

        protected virtual void Awake()
        {
            Rb = GetComponent<Rigidbody2D>();
            Anim = GetComponent<SpriteSheetAnimator>();
            Rim = GetComponent<SpriteRimAndFlash>();
            maxHp = Mathf.Max(1, Mathf.RoundToInt(maxHp * hpMultiplier));
            CurrentHp = maxHp;
            _initialSpawnPos = transform.position;
            CreateWorldHealthBar();
            CreateTelegraphBadge();
        }

        public void ApplyDifficultyScaling(float hpMul, float dmgMul)
        {
            hpMultiplier = Mathf.Max(0.5f, hpMul);
            damageMultiplier = Mathf.Max(0.5f, dmgMul);
            maxHp = Mathf.Max(1, Mathf.RoundToInt(maxHp * hpMultiplier));
            CurrentHp = maxHp;
            UpdateHealthBar();
        }

        public virtual void BeginEncounter() { }
        public virtual void ResetEncounter() { }
        public virtual void MarkDefeatedFromSave() { }

        protected virtual void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) PlayerTarget = p.transform;
        }

        protected virtual void OnEnable()
        {
            GameEvents.OnParrySucceeded += HandleParrySucceeded;
        }

        protected virtual void OnDisable()
        {
            GameEvents.OnParrySucceeded -= HandleParrySucceeded;
            SetCombatAggro(false);
        }

        protected virtual void Update()
        {
            if (IsDead) return;
            if (transform.position.y < -6f)
            {
                transform.position = _initialSpawnPos;
                if (Rb != null) Rb.linearVelocity = Vector2.zero;
            }
            if (PlayerTarget == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) PlayerTarget = p.transform;
            }

            if (_hpTrail != null && _hpFill != null)
            {
                if (_trailRatio > _hpFill.fillAmount)
                {
                    _trailRatio = Mathf.MoveTowards(_trailRatio, _hpFill.fillAmount, Time.deltaTime * 1.15f);
                    _hpTrail.fillAmount = _trailRatio;
                }
                else
                {
                    _trailRatio = _hpFill.fillAmount;
                    _hpTrail.fillAmount = _trailRatio;
                }
            }

            if (_parryVulnerableTimer > 0f)
                _parryVulnerableTimer -= Time.deltaTime;
            if (_armorSunderTimer > 0f)
                _armorSunderTimer -= Time.deltaTime;

            if (_bleedTimer > 0f && _bleedStacks > 0)
            {
                _bleedTimer -= Time.deltaTime;
                _bleedTickAccum += Time.deltaTime;
                if (_bleedTickAccum >= 0.55f)
                {
                    _bleedTickAccum = 0f;
                    int bleedDmg = Mathf.Max(2, _bleedStacks * 3);
                    CurrentHp = Mathf.Max(0, CurrentHp - bleedDmg);
                    UpdateHealthBar();
                    Rim?.TriggerHitFlash(0.05f);
                    GameEvents.RaiseDamageDealt(new DamageInfo
                    {
                        amount = bleedDmg,
                        hitPoint = transform.position + Vector3.up * 1.1f,
                        isCrit = false,
                        isHeavy = false
                    }, gameObject);
                    if (CurrentHp <= 0) { Die(); return; }
                }
                if (_bleedTimer <= 0f) _bleedStacks = 0;
            }

            if (IsStaggered)
            {
                StaggerTimer -= Time.deltaTime;
                if (StaggerTimer <= 0f)
                {
                    IsStaggered = false;
                    OnStaggerEnded();
                }
            }
        }

        public virtual bool TakeDamage(DamageInfo info)
        {
            if (IsDead) return false;

            float vulnMul = (_parryVulnerableTimer > 0f ? 1.35f : 1f) * (_armorSunderTimer > 0f ? 1.22f : 1f);
            float scaledAmount = info.amount * vulnMul;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(scaledAmount));
            info.amount = dmg;
            CurrentHp = Mathf.Max(0, CurrentHp - dmg);
            Rim?.TriggerHitFlash(0.09f);
            UpdateHealthBar();

            if (Rb != null && info.knockback.sqrMagnitude > 0.01f)
                Rb.linearVelocity = new Vector2(info.knockback.x * GetKnockbackScale(), Mathf.Max(Rb.linearVelocity.y, info.knockback.y * 0.5f));

            GameEvents.RaiseDamageDealt(info, gameObject);

            if (CurrentHp <= 0)
            {
                Die();
                return true;
            }

            OnDamaged(info);
            return true;
        }

        protected virtual float GetKnockbackScale() => 1f;
        protected virtual void OnDamaged(DamageInfo info) { }
        protected virtual void OnStaggerEnded() { }

        public bool IsAttackingFromBehind(Vector3 attackerPos)
        {
            float facing = transform.localScale.x >= 0f ? 1f : -1f;
            float toAttacker = attackerPos.x - transform.position.x;
            return toAttacker * facing < -0.15f;
        }

        public void AddIaidoMark(int count = 1)
        {
            if (IsDead) return;
            _iaidoMarks = Mathf.Min(5, _iaidoMarks + count);
            Rim?.TriggerTemporaryRim(new Color(0.55f, 0.92f, 1f, 0.85f), 0.25f);
        }

        public int ConsumeIaidoMarks()
        {
            int c = _iaidoMarks;
            _iaidoMarks = 0;
            return c;
        }

        public void ApplyBleed(int addStacks = 1, float duration = 3.5f)
        {
            if (IsDead) return;
            _bleedStacks = Mathf.Min(5, _bleedStacks + addStacks);
            _bleedTimer = Mathf.Max(_bleedTimer, duration);
            Rim?.TriggerTemporaryRim(new Color(0.32f, 0.96f, 0.52f, 0.8f), 0.22f);
        }

        public void ApplyArmorSunder(float duration = 4.5f)
        {
            if (IsDead) return;
            _armorSunderTimer = Mathf.Max(_armorSunderTimer, duration);
            Rim?.TriggerTemporaryRim(new Color(1f, 0.48f, 0.18f, 0.85f), 0.35f);
        }

        public virtual void ApplyParryStagger(float duration = 2.0f)
        {
            if (IsDead) return;
            if (transform.position.y < -6f)
            {
                transform.position = _initialSpawnPos;
                if (Rb != null) Rb.linearVelocity = Vector2.zero;
            }
            IsStaggered = true;
            StaggerTimer = duration;
            _parryVulnerableTimer = Mathf.Max(_parryVulnerableTimer, 4.0f);
            ShowTelegraph(false);
            Rim?.TriggerTemporaryRim(new Color(1f, 0.85f, 0.2f, 0.95f), duration);
        }

        private void HandleParrySucceeded(GameObject attacker)
        {
            if (attacker == gameObject)
                ApplyParryStagger(2.1f);
        }

        protected void SetCombatAggro(bool active)
        {
            if (_combatTracked == active) return;
            _combatTracked = active;
            IsAggroed = active;
            CombatEncounterTracker.SetEnemyAggro(this, active);
        }

        protected void ShowTelegraph(bool show, string symbol = "!")
        {
            if (_telegraphGo == null) return;
            _telegraphGo.SetActive(show);
            if (show)
            {
                var txt = _telegraphGo.GetComponentInChildren<Text>();
                if (txt != null) txt.text = symbol;
            }
        }

        protected virtual void Die()
        {
            IsDead = true;
            ShowTelegraph(false);
            SetCombatAggro(false);
            if (_hpBarRoot != null) _hpBarRoot.SetActive(false);

            foreach (var col in GetComponentsInChildren<Collider2D>())
                col.enabled = false;
            if (Rb != null)
            {
                Rb.linearVelocity = Vector2.zero;
                Rb.bodyType = RigidbodyType2D.Kinematic;
            }

            if (guaranteedDrop != null && PlayerTarget != null)
            {
                var inv = PlayerTarget.GetComponent<InventoryEquipmentManager>();
                if (inv != null)
                {
                    bool isConsumable = guaranteedDrop.slot == EquipSlot.Consumable;
                    // Stop regular mobs from flooding healing potions: 18% drop chance + hard cap of 3 potions!
                    if (isConsumable && !isChapterFinalBoss)
                    {
                        if (Random.value <= 0.18f && inv.CanCarryMorePotions())
                        {
                            inv.AddItem(guaranteedDrop, 1);
                            GameEvents.RaiseBannerMessage($"获得稀缺补给：{guaranteedDrop.itemName}");
                        }
                    }
                    else
                    {
                        inv.AddItem(guaranteedDrop, 1);
                        GameEvents.RaiseBannerMessage($"获得掉落：{guaranteedDrop.itemName} ({guaranteedDrop.GetCompactStatsText()})");
                    }
                }
            }

            GameEvents.RaiseEntityKilled(gameObject, expReward);
        }

        protected void FaceTarget()
        {
            if (PlayerTarget == null) return;
            float dx = PlayerTarget.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.05f)
                transform.localScale = new Vector3(dx >= 0f ? 1f : -1f, 1f, 1f);
        }

        private void CreateWorldHealthBar()
        {
            _hpBarRoot = new GameObject("EnemyHpBar");
            _hpBarRoot.transform.SetParent(transform, false);
            _hpBarRoot.transform.localPosition = new Vector3(0f, 2.08f, 0f);
            var canvas = _hpBarRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingLayerName = "Foreground";
            canvas.sortingOrder = 20;
            var rt = _hpBarRoot.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1.75f, 0.24f);

            var borderGo = new GameObject("Border");
            borderGo.transform.SetParent(_hpBarRoot.transform, false);
            var border = borderGo.AddComponent<Image>();
            border.color = new Color(0.75f, 0.60f, 0.28f, 0.92f);
            var brt = borderGo.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;

            var bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(_hpBarRoot.transform, false);
            var bg = bgGo.AddComponent<Image>();
            bg.color = new Color(0.09f, 0.04f, 0.06f, 0.95f);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = new Vector2(0.03f, 0.03f); bgRt.offsetMax = new Vector2(-0.03f, -0.03f);

            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(_hpBarRoot.transform, false);
            _hpTrail = trailGo.AddComponent<Image>();
            _hpTrail.sprite = GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();
            _hpTrail.color = new Color(1f, 0.86f, 0.55f, 0.95f);
            _hpTrail.type = Image.Type.Filled;
            _hpTrail.fillMethod = Image.FillMethod.Horizontal;
            var tRt = trailGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(0.04f, 0.04f); tRt.offsetMax = new Vector2(-0.04f, -0.04f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(_hpBarRoot.transform, false);
            _hpFill = fillGo.AddComponent<Image>();
            _hpFill.sprite = GothicRunner.UI.GothicUiTheme.GetSolidWhiteSprite();
            _hpFill.color = new Color(0.95f, 0.16f, 0.22f, 1f);
            _hpFill.type = Image.Type.Filled;
            _hpFill.fillMethod = Image.FillMethod.Horizontal;
            var fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero; fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(0.04f, 0.04f); fRt.offsetMax = new Vector2(-0.04f, -0.04f);
        }

        protected void HideWorldHealthBar()
        {
            if (_hpBarRoot != null) _hpBarRoot.SetActive(false);
        }

        private void UpdateHealthBar()
        {
            if (_hpFill != null)
                _hpFill.fillAmount = Mathf.Clamp01((float)CurrentHp / Mathf.Max(1, maxHp));
            if (_hpBarRoot != null)
                _hpBarRoot.transform.localScale = new Vector3(Mathf.Sign(transform.localScale.x), 1f, 1f);
        }

        private void CreateTelegraphBadge()
        {
            _telegraphGo = new GameObject("TelegraphBadge");
            _telegraphGo.transform.SetParent(transform, false);
            _telegraphGo.transform.localPosition = new Vector3(0f, 2.45f, 0f);
            var canvas = _telegraphGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingLayerName = "Foreground";
            canvas.sortingOrder = 25;
            var rt = _telegraphGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(80f, 40f);
            rt.localScale = Vector3.one * 0.025f;

            var tGo = new GameObject("Symbol");
            tGo.transform.SetParent(_telegraphGo.transform, false);
            var txt = tGo.AddComponent<Text>();
            var f = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
            if (f == null && !Application.isMobilePlatform)
                f = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Arial" }, 28);
            if (f == null)
                f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.font = f;
            txt.fontSize = 28;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(1f, 0.35f, 0.15f, 1f);
            txt.text = "!";
            _telegraphGo.SetActive(false);
        }
    }

    public static class CombatEncounterTracker
    {
        private static readonly System.Collections.Generic.HashSet<EnemyBase> ActiveEnemies = new System.Collections.Generic.HashSet<EnemyBase>();
        private static bool _bossActive;
        private static float _calmTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            ActiveEnemies.Clear();
            _bossActive = false;
            _calmTimer = 0f;
        }

        public static void SetBossActive(bool active)
        {
            _bossActive = active;
            if (active)
                GameEvents.RaiseBgmRequested(BgmTrack.Boss);
            else
                GameEvents.RaiseBgmRequested(ActiveEnemies.Count > 0 ? BgmTrack.Combat : BgmTrack.Exploration);
        }

        public static void SetEnemyAggro(EnemyBase enemy, bool aggro)
        {
            if (aggro) ActiveEnemies.Add(enemy);
            else ActiveEnemies.Remove(enemy);

            if (_bossActive) return;

            if (ActiveEnemies.Count > 0)
            {
                _calmTimer = 0f;
                GameEvents.RaiseBgmRequested(BgmTrack.Combat);
            }
            else
            {
                _calmTimer = 3.2f;
            }
        }

        public static void Tick(float dt)
        {
            if (_bossActive || ActiveEnemies.Count > 0 || _calmTimer <= 0f) return;
            _calmTimer -= dt;
            if (_calmTimer <= 0f)
                GameEvents.RaiseBgmRequested(BgmTrack.Exploration);
        }
    }
}
