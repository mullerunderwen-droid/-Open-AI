using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GothicRunner.UI;
using GothicRunner.World;

namespace GothicRunner.EditorTools
{
    /// <summary>
    /// Wires 100% Claude Opus Assets (UI_Frames.png, Player_Sheet.png, Level_Tileset.png Prop_NPC,
    /// Boss_Elite.png, Enemy_Melee.png, Enemy_Ranged.png) into StoryDialogueUI and supplies
    /// Opening, Branch-Crossroads, Pre-Boss, and Epilogue dialogues across all 5 Chapters + Demo.
    /// </summary>
    public static class StoryDialogueWiring
    {
        private static readonly Color HeroColor = new Color(0.95f, 0.86f, 0.56f, 1f);
        private static readonly Color OracleColor = new Color(0.70f, 0.84f, 1.00f, 1f);
        private static readonly Color BossCrimson = new Color(1.00f, 0.42f, 0.40f, 1f);
        private static readonly Color BossPlague = new Color(0.55f, 0.96f, 0.56f, 1f);
        private static readonly Color BossEclipse = new Color(0.86f, 0.62f, 1.00f, 1f);
        private static readonly Color BossFrost = new Color(0.56f, 0.90f, 1.00f, 1f);
        private static readonly Color BossSovereign = new Color(1.00f, 0.72f, 0.28f, 1f);

        public static StoryDialogueUI AttachDialogueUi(Transform canvasTransform, string chapterKey)
        {
            var dlg = canvasTransform.gameObject.AddComponent<StoryDialogueUI>();
            var uiFrames = OpusAssetImporter.LoadSpritesByName("UI_Frames.png");
            var tiles = OpusAssetImporter.LoadSpritesByName("Level_Tileset.png");
            var heroIdle = OpusAssetImporter.LoadRow("Player_Sheet.png", "Idle", 4);
            var bossIdle = OpusAssetImporter.LoadRow("Boss_Elite.png", "Idle", 4);
            var meleeIdle = OpusAssetImporter.LoadRow("Enemy_Melee.png", "Idle", 4);
            var rangedIdle = OpusAssetImporter.LoadRow("Enemy_Ranged.png", "Idle", 4);

            dlg.ConfigureOpusSprites(
                uiFrames.GetValueOrDefault("UI_BarFull"),
                uiFrames.GetValueOrDefault("UI_CapLeft"),
                uiFrames.GetValueOrDefault("UI_CapRight"),
                heroIdle.Length > 0 ? heroIdle[0] : null,
                tiles.GetValueOrDefault("Prop_NPC"),
                bossIdle.Length > 0 ? bossIdle[0] : null,
                meleeIdle.Length > 0 ? meleeIdle[0] : null,
                rangedIdle.Length > 0 ? rangedIdle[0] : null
            );

            dlg.openingDialogueId = $"Opening_{chapterKey}";
            dlg.openingLines = BuildOpeningDialogue(chapterKey);
            return dlg;
        }

        public static void WirePreBossDialogue(BossArenaGate gate, string chapterKey, Sprite bossCustomPortrait = null, Color? bossTint = null)
        {
            if (gate == null) return;
            Color tint = bossTint ?? Color.white;
            gate.preBossDialogueId = $"PreBoss_{chapterKey}";
            gate.preBossDialogue = BuildPreBossDialogue(chapterKey, bossCustomPortrait, tint);

            if (chapterKey == "Ch5")
            {
                gate.postBossDialogueId = "Epilogue_Ch5";
                gate.postBossDialogue = BuildCh5Epilogue();
            }
        }

        public static void CreateLoreTrigger(Transform parent, string name, Vector2 pos, Vector2 size, string dialogueId, List<StoryDialogueLine> lines)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = size;
            var trig = go.AddComponent<StoryDialogueTrigger>();
            trig.dialogueId = dialogueId;
            trig.lines = lines;
        }

        private static StoryDialogueLine Line(string speaker, string title, DialoguePortraitKind kind, Color color, string text, Sprite custom = null, Color? tint = null)
        {
            return new StoryDialogueLine
            {
                speakerName = speaker,
                speakerTitle = title,
                portraitKind = custom != null ? DialoguePortraitKind.Custom : kind,
                customPortrait = custom,
                portraitTint = tint ?? Color.white,
                speakerColor = color,
                text = text
            };
        }

        private static List<StoryDialogueLine> BuildOpeningDialogue(string key)
        {
            return key switch
            {
                "Ch1" => new List<StoryDialogueLine>
                {
                    Line("兜帽守墓先知", "第一章 · 灰烬大教堂序幕", DialoguePortraitKind.Oracle, OracleColor,
                        "灰烬大教堂的钟声已经停摆三百年了。初火余烬被堕落教团瓜分，整座圣城沦为食尸鬼与异端审判官的猎场。"),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "我从无名墓穴归来，只为讨回被窃走的初火余烬。告诉我，第一块碎片在谁手中？"),
                    Line("兜帽守墓先知", "守墓人的警告", DialoguePortraitKind.Oracle, OracleColor,
                        "大教堂尽头的「断罪处刑官 · 莫德雷德」紧握着第一枚余烬。记住——高处的拱廊与柱廊皆可攀越，而被封印的秘宝必须斩尽守卫方能开启。")
                },
                "Ch2" => new List<StoryDialogueLine>
                {
                    Line("兜帽守墓先知", "第二章 · 猩红钟渊与疫病水道", DialoguePortraitKind.Oracle, OracleColor,
                        "你斩断了地面圣堂的枷锁，但真正的瘟疫源头藏在地底深处的「猩红钟渊」。高架水道之下，炼金毒雾与发条守卫正吞噬一切生机。"),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "铁血与毒瘴挡不住我。血狱典狱官与猩红大主教，一个都别想逃。"),
                    Line("兜帽守墓先知", "地底密语", DialoguePortraitKind.Oracle, OracleColor,
                        "务必留意熔炉与血狱高台：唯有击败精英守卫，方能夺得教团封印的咒法与妖刀秘宝。")
                },
                "Ch3" => new List<StoryDialogueLine>
                {
                    Line("兜帽守墓先知", "第三章 · 蚀月深渊与虚空双塔", DialoguePortraitKind.Oracle, OracleColor,
                        "血月撕裂了苍穹，脚下已无坚固大地——唯有悬浮在深渊之上的星穹碎岛与双子虚空塔。"),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "蚀月圣主阿斯托利亚就在最高处的圣座之上吧。踩着碎岛与虚空铁桥，我也会斩开天幕。"),
                    Line("兜帽守墓先知", "星界启示", DialoguePortraitKind.Oracle, OracleColor,
                        "警惕空中巡弋的虚空炽天使与断头重锤。越过此关，通往更深处永冻古墓的裂隙将会现世。")
                },
                "Ch4" => new List<StoryDialogueLine>
                {
                    Line("兜帽守墓先知", "第四章 · 寒渊古墓与双岔冰窟", DialoguePortraitKind.Oracle, OracleColor,
                        "穿过蚀月裂隙，你踏入了被时间冰封的「寒渊古墓」。昔日侍奉初火的古代祭司们化作了不死霜骸，在此看守通往王庭的密道。"),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "这里的空气连剑刃都会结霜……前方似乎分成了上下两条截然不同的路？"),
                    Line("兜帽守墓先知", "双岔抉择", DialoguePortraitKind.Oracle, OracleColor,
                        "不错！上方是「天穹冰桥」——高空崩塌断桥与飞翼强敌盘踞，尽头藏着传奇秘匕；下方是「沉渊寒窟」——毒瘴重锤密布，却通向隐秘冰窖。两条路最终都会在霜骸教皇的圣殿前汇合！")
                },
                "Ch5" => new List<StoryDialogueLine>
                {
                    Line("兜帽守墓先知", "第五章 · 灰烬王庭与终焉高塔", DialoguePortraitKind.Oracle, OracleColor,
                        "终于抵达了世界的终点——燃烧不息的「灰烬王庭」。最后一枚初火核心，就封印在王庭高塔之巅的初火君王胸膛之中。"),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "走过教堂、血渊、星穹与寒墓，一切恩怨该在今日终结。"),
                    Line("兜帽守墓先知", "终局攻城路线", DialoguePortraitKind.Oracle, OracleColor,
                        "城门之后仍有两条攻城之路：攀上「外城熔岩壁垒」正面强攻，或潜入「内殿暗影回廊」夺取封印的断世重斧。拔剑吧，猎手——终焉之战正在等待！")
                },
                _ => new List<StoryDialogueLine>
                {
                    Line("兜帽守墓先知", "经典试炼 · 灰烬前夜", DialoguePortraitKind.Oracle, OracleColor,
                        "欢迎来到灰烬废墟试炼场。握紧长剑，活用二段跳、极限闪避与精准弹反，击破血月守墓统领的防线吧。"),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "无需多言——让我先用这群亡灵热热身。")
                }
            };
        }

        private static List<StoryDialogueLine> BuildPreBossDialogue(string key, Sprite customBoss, Color bossTint)
        {
            return key switch
            {
                "Ch1" => new List<StoryDialogueLine>
                {
                    Line("断罪处刑官 · 莫德雷德", "第一章首领 · 圣堂刽子手", DialoguePortraitKind.OpusBoss, BossCrimson,
                        "又一个从乱葬岗爬出来的无名余烬……竟敢踩着我麾下骑士的骸骨，闯入灰烬大教堂内殿！", customBoss, bossTint),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "把你盔甲下藏着的第一枚初火碎片交出来，我可以给你一个痛快。"),
                    Line("断罪处刑官 · 莫德雷德", "处刑宣告", DialoguePortraitKind.OpusBoss, BossCrimson,
                        "狂妄！用你的骨头来试一试我这柄「断罪巨斧」的重量吧——处刑开始！", customBoss, bossTint)
                },
                "Ch2" => new List<StoryDialogueLine>
                {
                    Line("猩红疫病大主教 · 玛尔基特", "第二章首领 · 钟渊毒源", DialoguePortraitKind.OpusBoss, BossPlague,
                        "咳咳……多么鲜活而顽强的血肉！你能穿过我的疫病水道与血狱典狱官，值得成为新瘟疫的完美宿主。", customBoss, bossTint),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "你把整座地下城变成了腐烂的培养皿。今天我会连同你的圣堂一起净化。"),
                    Line("猩红疫病大主教 · 玛尔基特", "猩红礼赞", DialoguePortraitKind.OpusBoss, BossPlague,
                        "愚蠢的凡人！在腐毒与猩红圣血的狂潮中跪下忏悔吧！", customBoss, bossTint)
                },
                "Ch3" => new List<StoryDialogueLine>
                {
                    Line("蚀月堕天圣主 · 阿斯托利亚", "第三章首领 · 虚空审判者", DialoguePortraitKind.OpusBoss, BossEclipse,
                        "攀越双子虚空塔的凡人，你竟敢直视蚀月王座。这片苍穹早已脱离初火的秩序，唯余永恒月蚀。", customBoss, bossTint),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "无论是堕落的天使还是虚幻的星穹，只要挡在王庭之前，一剑斩碎便是。"),
                    Line("蚀月堕天圣主 · 阿斯托利亚", "三阶段神罚", DialoguePortraitKind.OpusBoss, BossEclipse,
                        "那就让漫天蚀月光矢，见证你彻底化为虚空尘埃的瞬间吧！", customBoss, bossTint)
                },
                "Ch4" => new List<StoryDialogueLine>
                {
                    Line("霜骸教皇 · 维尔加", "第四章首领 · 寒渊永冻守陵人", DialoguePortraitKind.OpusBoss, BossFrost,
                        "冰桥也好，地窖也罢……竟真有生者活着走到了永冻圣殿门前。三百年来，你的心跳声是这里最刺耳的杂音。", customBoss, bossTint),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "你用寒冰封死通往王庭的道路，是在效忠君王，还是在畏惧初火重燃？"),
                    Line("霜骸教皇 · 维尔加", "极寒宣判", DialoguePortraitKind.OpusBoss, BossFrost,
                        "无知者！初火早已被诅咒，谁也不能踏入灰烬王庭半步——化作我冰窟中新的霜骸雕像吧！", customBoss, bossTint)
                },
                "Ch5" => new List<StoryDialogueLine>
                {
                    Line("初火余烬君王 · 索拉里斯", "最终首领 · 灰烬王庭之主", DialoguePortraitKind.OpusBoss, BossSovereign,
                        "……终于来了，最后的放逐骑士。你一路斩落处刑官、大主教、蚀月圣主与霜骸教皇，将四枚余烬重新带回了王座。", customBoss, bossTint),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "索拉里斯！当年是你亲手敲碎圣钟、令圣城堕入永夜。今天我要夺回初火，终结这场无尽的轮回！"),
                    Line("初火余烬君王 · 索拉里斯", "初火燃烧", DialoguePortraitKind.OpusBoss, BossSovereign,
                        "若你真有资格背负新纪元的火焰——那就接下我燃尽灵魂的最后三段剑舞！来吧，让我看看你的剑道究竟走到了何处！", customBoss, bossTint)
                },
                _ => new List<StoryDialogueLine>
                {
                    Line("血月守墓统领", "试炼首领", DialoguePortraitKind.OpusBoss, BossCrimson,
                        "止步，闯入者！想要越过墓园大门，先接下我的重斩！", customBoss, bossTint),
                    Line("放逐骑士", "灰烬猎手", DialoguePortraitKind.Hero, HeroColor,
                        "正合我意，看招！")
                }
            };
        }

        public static List<StoryDialogueLine> BuildCh4CrossroadsDialogue()
        {
            return new List<StoryDialogueLine>
            {
                Line("兜帽守墓先知", "寒渊双岔路口", DialoguePortraitKind.Oracle, OracleColor,
                    "前方就是寒渊双岔口！【上路 · 天穹冰桥】需连续登高，崩塌冰台与空中强敌险象环生，但高台封印宝箱藏着传奇「霜牙影匕」；"),
                Line("兜帽守墓先知", "路线指引", DialoguePortraitKind.Oracle, OracleColor,
                    "【下路 · 沉渊寒窟】机关重锤与毒瘴密集，却在隐秘封印冰窖藏着传奇「永冻冰霜杖 [T4]」。中段也有竖井可互相穿梭，自行抉择吧！")
            };
        }

        public static List<StoryDialogueLine> BuildCh5CrossroadsDialogue()
        {
            return new List<StoryDialogueLine>
            {
                Line("兜帽守墓先知", "王庭攻城分岔口", DialoguePortraitKind.Oracle, OracleColor,
                    "前方城墙分为两路：【上路 · 外城熔岩壁垒】正面强攻高空箭楼与烈焰喷泉，夺取高台封印的神话「蚀日裁决巨剑 [T5]」；"),
                Line("兜帽守墓先知", "密道情报", DialoguePortraitKind.Oracle, OracleColor,
                    "【下路 · 内殿暗影回廊】暗杀者与重锤埋伏极深，但深处封印着传奇神兵「灰烬断世重斧」！击败全部守卫即可解封。")
            };
        }

        private static List<StoryDialogueLine> BuildCh5Epilogue()
        {
            return new List<StoryDialogueLine>
            {
                Line("初火余烬君王 · 索拉里斯", "余烬熄灭", DialoguePortraitKind.OpusBoss, BossSovereign,
                    "好一记绝尘的斩击……看来，初火的新时代真的属于你了。拿着我的「初火君王圣剑」，点燃熄灭三百年的黎明吧……", null, new Color(1f, 0.78f, 0.42f, 1f)),
                Line("兜帽守墓先知", "终章尾声", DialoguePortraitKind.Oracle, OracleColor,
                    "灰烬圣钟再次回响在圣城苍穹之上。放逐骑士，你的名字将镌刻在五章史诗丰碑之中——踏上前方纪念碑，领取终极荣耀吧！")
            };
        }
    }
}
