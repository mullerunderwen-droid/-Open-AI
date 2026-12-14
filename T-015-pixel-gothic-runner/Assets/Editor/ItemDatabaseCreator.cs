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

            // =========================================================================
            // TIER 1 — 第一章学徒/破旧档 (ATK +2 ~ +4) — 100% Opus Icons_Sheet.png
            // =========================================================================
            result["StarterLongsword"] = Upsert("Item_Longsword.asset", "铁锈长剑 [T1]", EquipSlot.Weapon, ItemRarity.Common,
                icons.GetValueOrDefault("Icon_Longsword"), atk: 2, hp: 0, def: 0, crit: 0.02f, spd: 0f, heavy: 0f, steal: 0,
                "【T1 剑 · 攻速中/伤害中】弹反窗口+45%，反击剑波+40%，挥砍可随时弹反取消。");
            result["ShadowDagger"] = Upsert("Item_Dagger.asset", "锈影短匕 [T1]", EquipSlot.Weapon, ItemRarity.Common,
                icons.GetValueOrDefault("Icon_Dagger"), atk: 2, hp: 0, def: 0, crit: 0.12f, spd: 0.70f, heavy: 0f, steal: 0,
                "【T1 匕首 · 极速短距】绕背攻击100%必暴(1.7x)，叠加流血并缩短冲刺CD。");
            result["MoonlitKatana"] = Upsert("Item_Katana.asset", "残月打刀 [T1]", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_Katana"), atk: 3, hp: 0, def: 0, crit: 0.10f, spd: 0.55f, heavy: 0f, steal: 0,
                "【T1 太刀 · 攻速高/伤害低/范围大】超广横扫叠居合印记，5段穿身引爆，重击快蓄(0.46s)。");
            result["HunterCrossbow"] = Upsert("Item_Crossbow.asset", "轻型木弩 [T1]", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_Crossbow"), atk: 3, hp: 0, def: 0, crit: 0.08f, spd: 0.30f, heavy: 0.04f, steal: 0,
                "【T1 弩 · 攻速高/伤害中低】6发快装速射，不可反弹子弹，闪避/弹反瞬间满弹。");
            result["IronWoodAxe"] = Upsert("Item_IronWoodAxe.asset", "伐木铁斧 [T1]", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_BattleAxe"), atk: 4, hp: 4, def: 0, crit: 0.04f, spd: -0.25f, heavy: 0.10f, steal: 0,
                "【T1 斧 · 攻速低/伤害高/可对群】挥斧霸体35%减伤，宽域前后横扫+3/5段360°群体震荡破盾。");
            result["ApprenticeStaff"] = Upsert("Item_ApprenticeStaff.asset", "朽木学徒杖 [T1]", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_MagicStaff"), atk: 4, hp: 0, def: 0, crit: 0.05f, spd: 0f, heavy: 0.05f, steal: 0,
                "【T1 法杖 · 攻速低/高爆发】慢速高伤奥术法球，不可反弹子弹，4发过载1.05s(闪避瞬清)。");

            // =========================================================================
            // TIER 2 — 第二章精炼/制式档 (ATK +6 ~ +8)
            // =========================================================================
            result["TemplarSword"] = Upsert("Item_TemplarSword.asset", "精钢圣堂剑 [T2]", EquipSlot.Weapon, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_Longsword"), atk: 6, hp: 6, def: 1, crit: 0.06f, spd: 0.10f, heavy: 0.06f, steal: 0,
                "【T2 剑 · 攻速中/伤害中】圣堂精钢长剑，攻守均衡，超宽弹反窗与强化反击剑波。");
            result["CrimsonKatana"] = Upsert("Item_CrimsonKatana.asset", "绯红打刀 [T2]", EquipSlot.Weapon, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_Katana"), atk: 6, hp: 4, def: 0, crit: 0.14f, spd: 0.75f, heavy: 0.06f, steal: 0,
                "【T2 太刀 · 攻速高/伤害低/范围大】血狱妖刀，广域快斩极速叠印，5段瞬步引爆斩杀。");
            result["SteelCrossbow"] = Upsert("Item_SteelCrossbow.asset", "猎魔精钢弩 [T2]", EquipSlot.Weapon, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_Crossbow"), atk: 6, hp: 0, def: 0, crit: 0.11f, spd: 0.40f, heavy: 0.10f, steal: 0,
                "【T2 弩 · 攻速高/伤害中低】6发高频连射机械弩，不可反弹敌弹，重击远程破盾。");
            result["CurseStaff"] = Upsert("Item_MagicStaff.asset", "缚灵紫杖 [T2]", EquipSlot.Weapon, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_MagicStaff"), atk: 7, hp: 0, def: 0, crit: 0.08f, spd: 0.05f, heavy: 0.10f, steal: 0,
                "【T2 法杖 · 攻速低/高爆发】血狱典狱官秘藏，慢速高伤法球与陨石，不可反弹子弹。");
            result["PlagueCleaver"] = Upsert("Item_PlagueCleaver.asset", "疫医锯斧 [T2]", EquipSlot.Weapon, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_BattleAxe"), atk: 8, hp: 8, def: 1, crit: 0.06f, spd: -0.22f, heavy: 0.14f, steal: 0,
                "【T2 斧 · 攻速低/伤害高/可对群】挥砍霸体减伤35%+360°群体震荡+碎甲破盾。");

            // =========================================================================
            // TIER 3 — 第三章秘银/史诗档 (ATK +9 ~ +12)
            // =========================================================================
            result["VoidDagger"] = Upsert("Item_VoidDagger.asset", "虚空影刃 [T3]", EquipSlot.Weapon, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_Dagger"), atk: 9, hp: 0, def: 0, crit: 0.18f, spd: 0.95f, heavy: 0.08f, steal: 0,
                "【T3 匕首 · 极速短距】星穹暗杀短匕，绕背100%必暴+5层剧毒流血+高频减冲刺CD。");
            result["AstralKatana"] = Upsert("Item_AstralKatana.asset", "星穹长太刀 [T3]", EquipSlot.Weapon, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_Katana"), atk: 10, hp: 6, def: 0, crit: 0.18f, spd: 0.95f, heavy: 0.10f, steal: 0,
                "【T3 太刀 · 攻速高/伤害低/范围大】虚空双塔神刀，超大范围高速连斩引爆居合印记。");
            result["AbyssalStaff"] = Upsert("Item_AbyssalStaff.asset", "深渊蚀月杖 [T3]", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_MagicStaff"), atk: 11, hp: 0, def: 0, crit: 0.11f, spd: 0.10f, heavy: 0.16f, steal: 0,
                "【T3 法杖 · 攻速低/高爆发】蚀月审判长秘藏，极高单发奥术爆发，不可反弹子弹需走位控温。");
            result["ExecutionerAxe"] = Upsert("Item_BattleAxe.asset", "断罪重斧 [T3]", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_BattleAxe"), atk: 12, hp: 12, def: 1, crit: 0.08f, spd: -0.20f, heavy: 0.20f, steal: 0,
                "【T3 斧 · 攻速低/伤害高/可对群】重型群杀战斧，挥斧霸体35%减伤+360°震荡碎甲破盾。");

            // =========================================================================
            // TIER 4 — 第四章永冻/传奇档 (ATK +14 ~ +16)
            // =========================================================================
            result["FrostfangDagger"] = Upsert("Item_FrostfangDagger.asset", "霜牙影匕 [T4]", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_Dagger"), atk: 14, hp: 4, def: 0, crit: 0.22f, spd: 1.15f, heavy: 0.12f, steal: 0,
                "【T4 匕首 · 寒渊上路封印秘宝】极速冰霜影匕，绕背100%必暴(1.7x)+流血+减冲刺CD。");
            result["OssuaryRepeater"] = Upsert("Item_OssuaryRepeater.asset", "寒骸连发重弩 [T4]", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_Crossbow"), atk: 15, hp: 0, def: 1, crit: 0.15f, spd: 0.50f, heavy: 0.16f, steal: 0,
                "【T4 弩 · 霜骸教皇掉落】6发极速冰银机械弩，攻速高风筝压制，不可反弹敌弹。");
            result["FrostArchStaff"] = Upsert("Item_FrostArchStaff.asset", "永冻冰霜杖 [T4]", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_MagicStaff"), atk: 16, hp: 0, def: 0, crit: 0.14f, spd: 0.12f, heavy: 0.22f, steal: 0,
                "【T4 法杖 · 寒渊下路冰窖秘宝】极寒高爆法杖，低攻速换取毁灭级单发法伤，不可反弹子弹。");

            // =========================================================================
            // TIER 5 — 第五章初火/神话终局档 (ATK +18 ~ +22)
            // =========================================================================
            result["EclipseGreatsword"] = Upsert("Item_EclipseGreatsword.asset", "蚀日裁决巨剑 [T5]", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_Longsword"), atk: 18, hp: 16, def: 2, crit: 0.14f, spd: 0.30f, heavy: 0.22f, steal: 1,
                "【T5 剑 · 王庭上路熔岩壁垒秘宝】攻守巅峰圣剑，超长弹反窗+高伤反击剑波。");
            result["AshenHalberdAxe"] = Upsert("Item_AshenHalberdAxe.asset", "灰烬断世重斧 [T5]", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_BattleAxe"), atk: 20, hp: 18, def: 2, crit: 0.12f, spd: -0.15f, heavy: 0.26f, steal: 0,
                "【T5 斧 · 王庭下路暗影回廊秘宝】攻速低伤害极高，挥斧霸体35%减伤+360°群体裂地破甲。");
            result["SovereignFlameBlade"] = Upsert("Item_SovereignFlameBlade.asset", "初火君王圣剑 [T5]", EquipSlot.Weapon, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_Longsword"), atk: 22, hp: 22, def: 3, crit: 0.16f, spd: 0.40f, heavy: 0.28f, steal: 1,
                "【T5 终局神兵 · 初火君王掉落】五章至高圣剑，攻速中伤害极高，超长弹反窗+炽焰剑波。");

            // =========================================================================
            // Armors, Accessories & Consumables
            // =========================================================================
            result["IronHelmet"] = Upsert("Item_IronHelmet.asset", "守夜铁盔", EquipSlot.Armor, ItemRarity.Common,
                icons.GetValueOrDefault("Icon_IronHelmet"), atk: 0, hp: 10, def: 2, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "厚重铁盔，提供基础防护。");
            result["InquisitorArmor"] = Upsert("Item_ChestArmor.asset", "审判官胸甲", EquipSlot.Armor, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_ChestArmor"), atk: 2, hp: 20, def: 3, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "地下墓穴秘藏重甲，适度提高生存能力。");
            result["WardenPlate"] = Upsert("Item_WardenPlate.asset", "血狱典狱铠", EquipSlot.Armor, ItemRarity.Epic,
                icons.GetValueOrDefault("Icon_ChestArmor"), atk: 2, hp: 30, def: 4, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "血狱重装板甲，稳健提升生命与护甲。");
            result["EclipseAegis"] = Upsert("Item_EclipseAegis.asset", "蚀月神圣战铠", EquipSlot.Armor, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_IronHelmet"), atk: 4, hp: 45, def: 6, crit: 0.04f, spd: 0.35f, heavy: 0.06f, steal: 0,
                "虚空双塔秘宝神铠，攻防一体。");

            result["RubyRing"] = Upsert("Item_RubyRing.asset", "猩红指环", EquipSlot.Accessory, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_RubyRing"), atk: 2, hp: 4, def: 0, crit: 0.05f, spd: 0f, heavy: 0f, steal: 1,
                "近战命中吸取 1 点生命。");
            result["EmeraldAmulet"] = Upsert("Item_EmeraldAmulet.asset", "翡翠护符", EquipSlot.Accessory, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_EmeraldAmulet"), atk: 3, hp: 12, def: 1, crit: 0.08f, spd: 0.75f, heavy: 0.08f, steal: 0,
                "钟楼传说宝藏，大幅强化跑酷机动与暴击。");
            result["BloodchaliceRing"] = Upsert("Item_BloodchaliceRing.asset", "鲜血圣杯戒", EquipSlot.Accessory, ItemRarity.Legendary,
                icons.GetValueOrDefault("Icon_RubyRing"), atk: 4, hp: 16, def: 1, crit: 0.10f, spd: 0.45f, heavy: 0.08f, steal: 1,
                "先知赐福圣戒，近战命中吸取生命并提升暴击。");

            result["HealthPotion"] = Upsert("Item_HealthPotion.asset", "猩红秘药", EquipSlot.Consumable, ItemRarity.Common,
                icons.GetValueOrDefault("Icon_HealthPotion"), atk: 0, hp: 0, def: 0, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "立即恢复 28 点生命值（最多携带3瓶，冷却2秒）。", heal: 28);
            result["ManaPotion"] = Upsert("Item_ManaPotion.asset", "月华灵药", EquipSlot.Consumable, ItemRarity.Rare,
                icons.GetValueOrDefault("Icon_ManaPotion"), atk: 0, hp: 0, def: 0, crit: 0f, spd: 0f, heavy: 0f, steal: 0,
                "恢复 40 点生命值（最多携带3瓶，冷却2秒）。", heal: 40);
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
