using UnityEngine;
using GothicRunner.Core;

namespace GothicRunner.Progression
{
    public class PlayerProgression : MonoBehaviour
    {
        [SerializeField] private int level = 1;
        [SerializeField] private int currentExp = 0;
        [SerializeField] private int skillPoints = 0;
        [SerializeField] private int mightPoints = 0;
        [SerializeField] private int vitalityPoints = 0;
        [SerializeField] private int agilityPoints = 0;

        private InventoryEquipmentManager _inventory;
        private bool _scholarBlessing;

        public int Level => level;
        public int CurrentExp => currentExp;
        public int ExpToNextLevel => 90 + (level - 1) * 55;
        public int SkillPoints => skillPoints;
        public int MightPoints => mightPoints;
        public int VitalityPoints => vitalityPoints;
        public int AgilityPoints => agilityPoints;
        public bool HasScholarBlessing => _scholarBlessing;

        public void ApplySavedState(int lv, int exp, int sp, int might, int vit, int agi, bool blessing)
        {
            level = Mathf.Max(1, lv);
            currentExp = Mathf.Max(0, exp);
            skillPoints = Mathf.Max(0, sp);
            mightPoints = Mathf.Max(0, might);
            vitalityPoints = Mathf.Max(0, vit);
            agilityPoints = Mathf.Max(0, agi);
            _scholarBlessing = blessing;
            RecalculateStats();
            GameEvents.RaiseExpGained(currentExp, ExpToNextLevel, level);
        }

        public RuntimeStats Stats { get; private set; }

        private void Awake()
        {
            _inventory = GetComponent<InventoryEquipmentManager>();
            RecalculateStats();
        }

        private void OnEnable()
        {
            GameEvents.OnEntityKilled += HandleEntityKilled;
            GameEvents.OnEquipmentChanged += RecalculateStats;
        }

        private void OnDisable()
        {
            GameEvents.OnEntityKilled -= HandleEntityKilled;
            GameEvents.OnEquipmentChanged -= RecalculateStats;
        }

        private void Start()
        {
            RecalculateStats();
            GameEvents.RaiseExpGained(currentExp, ExpToNextLevel, level);
        }

        public void GrantScholarBlessing()
        {
            _scholarBlessing = true;
            RecalculateStats();
        }

        public void AddExp(int amount)
        {
            if (amount <= 0) return;
            currentExp += amount;
            bool leveled = false;
            while (currentExp >= ExpToNextLevel)
            {
                currentExp -= ExpToNextLevel;
                level++;
                skillPoints++;
                leveled = true;
            }
            GameEvents.RaiseExpGained(currentExp, ExpToNextLevel, level);
            if (leveled)
            {
                RecalculateStats();
                GameEvents.RaiseLevelUp(level, skillPoints);
                GameEvents.RaiseSfxRequested(SfxId.LevelUp);
                GameEvents.RaiseBannerMessage($"等级提升至 Lv.{level}！获得技能点");
            }
        }

        public bool AllocateSkillPoint(int statIndex)
        {
            if (skillPoints <= 0) return false;
            switch (statIndex)
            {
                case 0: mightPoints++; break;
                case 1: vitalityPoints++; break;
                case 2: agilityPoints++; break;
                default: return false;
            }
            skillPoints--;
            RecalculateStats();
            return true;
        }

        public void RecalculateStats()
        {
            if (_inventory == null)
                _inventory = GetComponent<InventoryEquipmentManager>();
            var s = new RuntimeStats
            {
                maxHp = 120 + (level - 1) * 14 + vitalityPoints * 22,
                attack = 16 + (level - 1) * 3 + mightPoints * 5,
                defense = 2 + (level - 1) + vitalityPoints * 2,
                critChance = 0.08f + agilityPoints * 0.04f,
                moveSpeed = 7.5f + agilityPoints * 0.45f,
                heavyMultiplier = 1.85f,
                lifestealOnHit = 0,
                bossDamageMultiplier = _scholarBlessing ? 1.15f : 1.0f
            };

            if (_inventory != null)
            {
                foreach (var eq in _inventory.GetEquippedItems())
                {
                    if (eq == null) continue;
                    s.attack += eq.bonusAttack;
                    s.maxHp += eq.bonusMaxHp;
                    s.defense += eq.bonusDefense;
                    s.critChance += eq.bonusCritChance;
                    s.moveSpeed += eq.bonusMoveSpeed;
                    s.heavyMultiplier += eq.heavyDamageBonus;
                    s.lifestealOnHit += eq.lifestealOnHit;
                }
            }

            s.critChance = Mathf.Clamp(s.critChance, 0f, 0.85f);
            Stats = s;
            GameEvents.RaiseStatsChanged(s);
        }

        private void HandleEntityKilled(GameObject entity, int expReward)
        {
            AddExp(expReward);
        }
    }
}
