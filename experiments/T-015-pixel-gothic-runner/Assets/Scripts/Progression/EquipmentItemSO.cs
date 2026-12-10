using UnityEngine;
using GothicRunner.Core;

namespace GothicRunner.Progression
{
    [CreateAssetMenu(fileName = "NewEquipmentItem", menuName = "GothicRunner/Equipment Item")]
    public class EquipmentItemSO : ScriptableObject
    {
        public string itemId;
        public string itemName;
        public EquipSlot slot;
        public ItemRarity rarity;
        public Sprite icon;

        [Header("Stat Bonuses")]
        public int bonusAttack;
        public int bonusMaxHp;
        public int bonusDefense;
        public float bonusCritChance;
        public float bonusMoveSpeed;
        public float heavyDamageBonus;
        public int lifestealOnHit;

        [Header("Consumable")]
        public int healAmount;

        [TextArea(2, 4)]
        public string description;

        public Color GetRarityColor()
        {
            switch (rarity)
            {
                case ItemRarity.Rare: return new Color(0.32f, 0.70f, 1.0f);
                case ItemRarity.Epic: return new Color(0.76f, 0.40f, 1.0f);
                case ItemRarity.Legendary: return new Color(1.0f, 0.68f, 0.22f);
                default: return new Color(0.75f, 0.78f, 0.82f);
            }
        }

        public string GetSlotLabel()
        {
            switch (slot)
            {
                case EquipSlot.Weapon: return "武器";
                case EquipSlot.Armor: return "防具";
                case EquipSlot.Accessory: return "饰品";
                default: return "消耗品";
            }
        }

        public string GetRarityLabel()
        {
            switch (rarity)
            {
                case ItemRarity.Rare: return "稀有";
                case ItemRarity.Epic: return "史诗";
                case ItemRarity.Legendary: return "传说";
                default: return "普通";
            }
        }

        public string GetCompactStatsText()
        {
            if (slot == EquipSlot.Consumable)
                return healAmount > 0 ? $"回血+{healAmount}" : "消耗品";

            var parts = new System.Collections.Generic.List<string>(4);
            if (bonusAttack != 0) parts.Add($"攻+{bonusAttack}");
            if (bonusMaxHp != 0) parts.Add($"生+{bonusMaxHp}");
            if (bonusDefense != 0) parts.Add($"防+{bonusDefense}");
            if (bonusCritChance > 0.001f) parts.Add($"暴+{Mathf.RoundToInt(bonusCritChance * 100)}%");
            if (bonusMoveSpeed > 0.01f) parts.Add($"速+{bonusMoveSpeed:0.0}");
            if (heavyDamageBonus > 0.01f) parts.Add($"重击+{Mathf.RoundToInt(heavyDamageBonus * 100)}%");
            if (lifestealOnHit > 0) parts.Add($"吸血+{lifestealOnHit}");
            return parts.Count > 0 ? string.Join(" ", parts) : "无属性加成";
        }

        public string GetDetailedStatsText()
        {
            if (slot == EquipSlot.Consumable)
                return $"【{GetSlotLabel()} · {GetRarityLabel()}】恢复 {healAmount} 点生命值\n{description}";

            var parts = new System.Collections.Generic.List<string>();
            if (bonusAttack != 0) parts.Add($"攻击 +{bonusAttack}");
            if (bonusMaxHp != 0) parts.Add($"最大生命 +{bonusMaxHp}");
            if (bonusDefense != 0) parts.Add($"防御 +{bonusDefense}");
            if (bonusCritChance > 0.001f) parts.Add($"暴击 +{Mathf.RoundToInt(bonusCritChance * 100)}%");
            if (bonusMoveSpeed > 0.01f) parts.Add($"移速 +{bonusMoveSpeed:0.1}");
            if (heavyDamageBonus > 0.01f) parts.Add($"重击倍率 +{Mathf.RoundToInt(heavyDamageBonus * 100)}%");
            if (lifestealOnHit > 0) parts.Add($"命中吸血 +{lifestealOnHit}");
            string statLine = parts.Count > 0 ? string.Join("  |  ", parts) : "无附加属性";
            return $"【{GetSlotLabel()} · {GetRarityLabel()}】{statLine}\n{description}";
        }
    }
}
