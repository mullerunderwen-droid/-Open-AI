using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GothicRunner.Core;
using GothicRunner.Progression;

namespace GothicRunner.EditorTools
{
    public static class ItemDatabaseCreator
    {
        public const string ItemsDir = "Assets/ScriptableObjects/Items";

        public static Dictionary<string, EquipmentItemSO> CreateAllItems()
        {
            var icons = OpusAssetImporter.LoadSpritesByName("Icons_Sheet.png");
            var result = new Dictionary<string, EquipmentItemSO>();

            // 6 Weapons
            result["StarterLongsword"] = Upsert("Item_Longsword.asset", "铁锈长剑", EquipSlot.Weapon, ItemRarity.Common,
                icons.GetValueOrDefault("Icon_Longsword"), atk: 8, hp: 0, def: 0, crit: 0.02f, spd: 0f, heavy: 0f, steal: 0,
                "基础制式长剑，均衡可靠。");
            result["MoonlitKatana"] = Upsert("Item_Katana.asset", "月影太刀", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_Katana"), atk: 14, hp: 0, def: 0, crit: 0.14f, spd: 0.8f, heavy: 0f, steal: 0,
                "钟楼学者赠予的利刃，大幅提升暴击与身法。");
            result["CurseStaff"] = Upsert("Item_MagicStaff.asset", "缚灵法杖", EquipSlot.Weapon, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_MagicStaff"), atk: 16, hp: 15, def: 0, crit: 0.08f, spd: 0.3f, heavy: 0.25f, steal: 3,
                "附带吸血与重击增幅的哥特秘法杖。");
            result["ExecutionerAxe"] = Upsert("Item_BattleAxe.asset", "断罪巨斧", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_BattleAxe"), atk: 24, hp: 25, def: 2, crit: 0.10f, spd: 0f, heavy: 0.45f, steal: 0,
                "处决者佩斧，重击与下劈毁天灭地。");
            result["ShadowDagger"] = Upsert("Item_Dagger.asset", "暗影短匕", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_Dagger"), atk: 11, hp: 0, def: 0, crit: 0.20f, spd: 1.1f, heavy: 0f, steal: 0,
                "轻巧致命，暴击率极高。");
            result["HunterCrossbow"] = Upsert("Item_Crossbow.asset", "猎魔手弩", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_Crossbow"), atk: 13, hp: 0, def: 1, crit: 0.12f, spd: 0.5f, heavy: 0.15f, steal: 0,
                "破甲重弩改制的近战锋刃。");

            // 2 Armors
            result["IronHelmet"] = Upsert("Item_IronHelmet.asset", "守夜铁盔", EquipSlot.Armor, ItemRarity.Common,
                icons.GetValueOrDefault("Icon_IronHelmet"), atk: 0, hp: 25, def: 3, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "厚重铁盔，提供基础防护。");
            result["InquisitorArmor"] = Upsert("Item_ChestArmor.asset", "审判官胸甲", EquipSlot.Armor, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_ChestArmor"), atk: 3, hp: 55, def: 6, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "地下墓穴秘藏重甲，大幅提高生存能力。");

            // 2 Accessories
            result["RubyRing"] = Upsert("Item_RubyRing.asset", "猩红指环", EquipSlot.Accessory, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_RubyRing"), atk: 5, hp: 10, def: 0, crit: 0.06f, spd: 0f, heavy: 0f, steal: 4,
                "每次命中吸取 4 点生命。");
            result["EmeraldAmulet"] = Upsert("Item_EmeraldAmulet.asset", "翡翠护符", EquipSlot.Accessory, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_EmeraldAmulet"), atk: 7, hp: 35, def: 3, crit: 0.10f, spd: 0.9f, heavy: 0.15f, steal: 3,
                "钟楼传说宝藏，全面强化跑酷与战斗。");

            // 2 Consumables
            result["HealthPotion"] = Upsert("Item_HealthPotion.asset", "猩红秘药", EquipSlot.Consumable, ItemRarity.Common,
                icons.GetValueOrDefault("Icon_HealthPotion"), atk: 0, hp: 0, def: 0, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "立即恢复 55 点生命值。", heal: 55);
            result["ManaPotion"] = Upsert("Item_ManaPotion.asset", "月华灵药", EquipSlot.Consumable, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_ManaPotion"), atk: 0, hp: 0, def: 0, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "恢复 80 点生命值。", heal: 80);

            AssetDatabase.SaveAssets();
            return result;
        }

        private static EquipmentItemSO Upsert(string fileName, string displayName, EquipSlot slot, ItemRarity rarity, Sprite icon,
            int atk, int hp, int def, float crit, float spd, float heavy, int steal, string desc, int heal = 0)
        {
            string path = $"{ItemsDir}/{fileName}";
            var so = AssetDatabase.LoadAssetAtPath<EquipmentItemSO>(path);
            if (so == null)
            {
                so = ScriptableObject.CreateInstance<EquipmentItemSO>();
                AssetDatabase.CreateAsset(so, path);
            }
            so.itemId = fileName.Replace(".asset", "");
            so.itemName = displayName;
            so.slot = slot;
            so.rarity = rarity;
            so.icon = icon;
            so.bonusAttack = atk;
            so.bonusMaxHp = hp;
            so.bonusDefense = def;
            so.bonusCritChance = crit;
            so.bonusMoveSpeed = spd;
            so.heavyDamageBonus = heavy;
            so.lifestealOnHit = steal;
            so.healAmount = heal;
            so.description = desc;
            EditorUtility.SetDirty(so);
            return so;
        }
    }
}
