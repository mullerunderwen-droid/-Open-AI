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
    }
}
