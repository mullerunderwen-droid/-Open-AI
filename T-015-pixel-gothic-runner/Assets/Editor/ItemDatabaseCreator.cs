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

            // 6 Base Weapons — each class has a distinct combat passive & role!
            result["StarterLongsword"] = Upsert("Item_Longsword.asset", "铁锈长剑", EquipSlot.Weapon, ItemRarity.Common,
                icons.GetValueOrDefault("Icon_Longsword"), atk: 3, hp: 0, def: 0, crit: 0.02f, spd: 0f, heavy: 0f, steal: 0,
                "【招架流】弹反窗口+45%，弹反反击波+40%伤，随时可弹反/闪避取消后摇。");
            result["MoonlitKatana"] = Upsert("Item_Katana.asset", "月影太刀", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_Katana"), atk: 7, hp: 0, def: 0, crit: 0.14f, spd: 0.7f, heavy: 0f, steal: 0,
                "【居合印记流】长距快刀叠加居合印记，第5段无敌穿身引爆全部印记，重击蓄力更快(0.46s)。");
            result["CurseStaff"] = Upsert("Item_MagicStaff.asset", "缚灵法杖", EquipSlot.Weapon, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_MagicStaff"), atk: 6, hp: 0, def: 0, crit: 0.06f, spd: 0.1f, heavy: 0.05f, steal: 0,
                "【奥术控场】远程法球不可反弹子弹，施法较慢，4连施法需0.9s灵能回气(极限闪避瞬清)。");
            result["ExecutionerAxe"] = Upsert("Item_BattleAxe.asset", "断罪巨斧", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_BattleAxe"), atk: 12, hp: 10, def: 1, crit: 0.08f, spd: -0.25f, heavy: 0.22f, steal: 0,
                "【狂战霸体流】挥砍期间霸体+35%减伤，3/5段直接破盾断招，命中施加4.5s碎甲(+22%易伤)。");
            result["ShadowDagger"] = Upsert("Item_Dagger.asset", "暗影短匕", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_Dagger"), atk: 5, hp: 0, def: 0, crit: 0.16f, spd: 0.95f, heavy: 0f, steal: 0,
                "【背刺叠毒流】超短距贴身，绕背攻击100%必暴(1.7x)，叠加剧毒流血并缩短冲刺CD。");
            result["HunterCrossbow"] = Upsert("Item_Crossbow.asset", "猎魔手弩", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_Crossbow"), atk: 6, hp: 0, def: 0, crit: 0.10f, spd: 0.35f, heavy: 0.08f, steal: 0,
                "【4发弹匣狙击】高速弩箭不可反弹子弹，4发后0.85s快装(闪避/弹反瞬满)，重击穿甲破盾。");

            // 2 Armors
            result["IronHelmet"] = Upsert("Item_IronHelmet.asset", "守夜铁盔", EquipSlot.Armor, ItemRarity.Common,
                icons.GetValueOrDefault("Icon_IronHelmet"), atk: 0, hp: 10, def: 2, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "厚重铁盔，提供基础防护。");
            result["InquisitorArmor"] = Upsert("Item_ChestArmor.asset", "审判官胸甲", EquipSlot.Armor, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_ChestArmor"), atk: 2, hp: 20, def: 3, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "地下墓穴秘藏重甲，适度提高生存能力。");

            // 2 Accessories
            result["RubyRing"] = Upsert("Item_RubyRing.asset", "猩红指环", EquipSlot.Accessory, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_RubyRing"), atk: 2, hp: 4, def: 0, crit: 0.05f, spd: 0f, heavy: 0f, steal: 1,
                "近战命中吸取 1 点生命。");
            result["EmeraldAmulet"] = Upsert("Item_EmeraldAmulet.asset", "翡翠护符", EquipSlot.Accessory, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_EmeraldAmulet"), atk: 3, hp: 12, def: 1, crit: 0.08f, spd: 0.75f, heavy: 0.08f, steal: 0,
                "钟楼传说宝藏，大幅强化跑酷机动与暴击。");

            // 2 Consumables (Scarce Estus-style healing, max 3 carried, 2s cooldown)
            result["HealthPotion"] = Upsert("Item_HealthPotion.asset", "猩红秘药", EquipSlot.Consumable, ItemRarity.Common,
                icons.GetValueOrDefault("Icon_HealthPotion"), atk: 0, hp: 0, def: 0, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "立即恢复 28 点生命值（最多携带3瓶，冷却2秒）。", heal: 28);
            result["ManaPotion"] = Upsert("Item_ManaPotion.asset", "月华灵药", EquipSlot.Consumable, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_ManaPotion"), atk: 0, hp: 0, def: 0, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "恢复 40 点生命值（最多携带3瓶，冷却2秒）。", heal: 40);

            // 8 Tier-2 & Tier-3 Items (Chapters 2 & 3)
            result["PlagueCleaver"] = Upsert("Item_PlagueCleaver.asset", "疫医锯刃", EquipSlot.Weapon, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_BattleAxe"), atk: 14, hp: 10, def: 1, crit: 0.09f, spd: -0.15f, heavy: 0.18f, steal: 0,
                "【狂战霸体流】钟渊秘宝锯刃，挥砍霸体减伤35%+碎甲破盾，重击释放双向烈焰波。");
            result["CrimsonKatana"] = Upsert("Item_CrimsonKatana.asset", "绯红双刃·太刀", EquipSlot.Weapon, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_Katana"), atk: 12, hp: 6, def: 0, crit: 0.18f, spd: 1.0f, heavy: 0.08f, steal: 0,
                "【居合印记流】熔炉学者妖刀，高暴击叠印记，5段瞬步穿身引爆斩杀。");
            result["AbyssalStaff"] = Upsert("Item_AbyssalStaff.asset", "深渊蚀月杖", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_MagicStaff"), atk: 11, hp: 0, def: 0, crit: 0.10f, spd: 0.20f, heavy: 0.10f, steal: 0,
                "【奥术控场】大主教秘藏法杖，高伤玻璃大炮，不可反弹子弹，需走位控温。");
            result["EclipseGreatsword"] = Upsert("Item_EclipseGreatsword.asset", "蚀日裁决巨剑", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_Longsword"), atk: 18, hp: 16, def: 2, crit: 0.14f, spd: 0.30f, heavy: 0.22f, steal: 1,
                "【招架流】堕天圣主佩剑，超长弹反窗口+高额弹反剑波，三部曲至高神兵。");
            result["WardenPlate"] = Upsert("Item_WardenPlate.asset", "血狱典狱铠", EquipSlot.Armor, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_ChestArmor"), atk: 2, hp: 30, def: 4, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "血狱重装板甲，稳健提升生命与护甲。");
            result["EclipseAegis"] = Upsert("Item_EclipseAegis.asset", "蚀月神圣战铠", EquipSlot.Armor, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_IronHelmet"), atk: 4, hp: 45, def: 6, crit: 0.04f, spd: 0.35f, heavy: 0.06f, steal: 0,
                "虚空双塔秘宝神铠，攻防一体。");
            result["BloodchaliceRing"] = Upsert("Item_BloodchaliceRing.asset", "鲜血圣杯戒", EquipSlot.Accessory, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_RubyRing"), atk: 4, hp: 16, def: 1, crit: 0.10f, spd: 0.45f, heavy: 0.08f, steal: 1,
                "先知赐福圣戒，近战命中吸取生命并提升暴击。");
            result["EclipseElixir"] = Upsert("Item_EclipseElixir.asset", "蚀月圣血酿", EquipSlot.Consumable, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_HealthPotion"), atk: 0, hp: 0, def: 0, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "立即恢复 58 点生命值（最多携带3瓶，冷却2秒）。", heal: 58);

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
