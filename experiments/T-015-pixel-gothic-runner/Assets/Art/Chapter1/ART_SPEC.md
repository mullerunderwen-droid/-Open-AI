# Pixel Gothic Runner — 第一章正式版美术规范（ART_SPEC）

> 状态：已正式交付并接入 `Chapter1Scene.unity`（`PPU = 48`），同时完整保留 `Assets/Art/OpusAssets/` 与 `DemoScene.unity`。

## 1. 风格定位
- **角色 / 怪物 / NPC / 前景交互物**：高精度像素画（Hi-bit Pixel Art），参考《泰拉瑞亚》的细节密度 + 《Blasphemous》《暗黑地牢》的哥特厚重感。轮廓清晰，1px 深色描边（`#0E0A12`），有限色阶（每个角色 ≤ 24 色），光源统一来自**左上方**，暖色主光 + 冷色轮廓光。
- **背景**：写实厚涂 / 暗黑奇幻油画感，空气透视明显，明度与饱和度都**低于**角色层，不能抢戏。
- **章节情绪曲线**：营地（温暖、安全）→ 外庭（荒凉、灰绿）→ 钟楼（高空、铜锈、风）→ 墓穴（幽闭、骨白与幽绿）→ 大教堂（压迫、深红与彩窗光）。

## 2. 全局技术规范
| 项目 | 规格 |
| --- | --- |
| Pixels Per Unit | **48**（统一） |
| 瓦片网格 | **48×48** |
| 主角 / 普通怪 / NPC 单帧 | **96×96**（角色身高约 2 个单位，与 Demo 碰撞体一致） |
| 精英单帧 | **128×128** |
| Boss 单帧 | **192×192** |
| 特效单帧 | 64×64；投射物 32×32 |
| 图标 | 48×48 |
| 背景 | 1920×1080，左右无缝；中景 / 近景透明底 |
| 朝向 | 所有角色侧视、**面朝右**（引擎内翻转） |
| 基线 | 脚底位于格子底部向上 **3px**，水平居中；Pivot = (0.5, 3/格高) |
| 背景色 | 图集透明底；原始生成图使用纯品红 `#FF00FF` 便于抠图 |
| Unity 导入 | Sprite Mode Multiple、Filter Point、Compression None、Mipmap 关、PPU 48 |

目录约定：原始生成图 → `ArtSource/Chapter1/_raw/`（不进 Unity）；处理后成品 → `Assets/Art/Chapter1/<类别>/`。

## 3. 主调色板（16 色核心 + 区域强调色）
| 用途 | Hex |
| --- | --- |
| 描边黑紫 | `#0E0A12` |
| 深影 | `#1C1626` |
| 冷阴影 | `#2E2A40` |
| 石灰中调 | `#5A5668` |
| 石灰亮调 | `#8C8798` |
| 骨白 | `#D8CFB8` |
| 皮肤亮 | `#E2B48C` |
| 皮肤暗 | `#9A5E44` |
| 猩红（主角斗篷 / 血） | `#A3182A` |
| 猩红亮 | `#E0384A` |
| 古金 | `#C9A04A` |
| 古金暗 | `#7A5A28` |
| 钢蓝 | `#6F8BA8` |
| 火光橙 | `#F08A2C` |
| 幽绿（诅咒） | `#5FD08A` |
| 魂紫 | `#8A5CD8` |

区域强调色：营地 `#F2B95A` 暖金｜外庭 `#6E7A5A` 灰绿｜钟楼 `#5E9A8A` 铜锈｜墓穴 `#4FB07A` 幽绿 + `#CFC6AE` 骨白｜大教堂 `#8C1A24` 深红 + `#3A6AD0` 彩窗蓝。

## 4. 章节流程与时长（目标 20–30 分钟）
| 区域 | 时长 | 专属怪物 | 关键美术 |
| --- | --- | --- | --- |
| 1 营地圣坛 Camp | ~2 分钟 | 无（安全区） | 篝火、圣坛存档点、向导 NPC、铁匠 NPC |
| 2 荒废外庭 Courtyard | ~6 分钟 | 食尸屠夫（近战）、邪教弩手（远程） | 枯树、残墙、宝箱 |
| 3 钟楼秘径 Belltower（含支线） | ~6 分钟 | 石像鬼蝠（飞行） | 巨钟、绳索、木梁、被困学者 |
| 4 地下墓穴 Catacomb | ~7 分钟 | 骷髅盾卫（格挡）、瘟疫猎犬（冲锋）；精英「守墓人」 | 骨堆、棺椁、幽绿磷火 |
| 5 断罪大教堂 Cathedral | ~5 分钟 | 审判狂信徒（施法）；Boss「断罪处刑骑士」 | 彩窗、烛台、王座 |

## 5. 资源清单与行帧表

### 5.1 主角 `Characters/Player_Sheet.png`（96×96，8 列 × 18 行 = 768×1728）
| 行 | 动作 | 帧 | 行 | 动作 | 帧 |
| --- | --- | --- | --- | --- | --- |
| 0 | Idle | 6 | 9 | Attack3 | 6 |
| 1 | Run | 8 | 10 | HeavyCharge | 2 |
| 2 | Jump | 3 | 11 | HeavyAttack | 6 |
| 3 | Fall | 3 | 12 | AirAttack | 4 |
| 4 | Land | 2 | 13 | Plunge | 4 |
| 5 | WallSlide | 2 | 14 | Parry | 3 |
| 6 | Dash | 4 | 15 | Heal | 4 |
| 7 | Attack1 | 5 | 16 | Hit | 2 |
| 8 | Attack2 | 5 | 17 | Death | 6 |

主角设定：猩红兜帽斗篷的流浪剑士，铁灰护甲，单手长剑，兜帽下发出微弱金色眼光，斗篷下摆要有明显的动态。

### 5.2 普通怪 `Enemies/*.png`（96×96，6 列）
通用行：Idle 4｜Move 6｜Attack 6（第 1–3 帧为明确前摇）｜Hit 2｜Death 6，外加专属行：
| 文件 | 怪物 | 区域 | 专属 / 替换行 |
| --- | --- | --- | --- |
| `Enemy_GhoulButcher.png` | 食尸屠夫（剁刀近战） | 外庭 | — |
| `Enemy_CultistCrossbow.png` | 邪教弩手（远程） | 外庭 | Attack → Shoot 6 |
| `Enemy_GargoyleBat.png` | 石像鬼蝠（飞行） | 钟楼 | Move → Fly 6，+Dive 4 |
| `Enemy_SkeletonShield.png` | 骷髅盾卫 | 墓穴 | +Block 3 |
| `Enemy_PlagueHound.png` | 瘟疫猎犬 | 墓穴 | +Charge 4 |
| `Enemy_InquisitorZealot.png` | 审判狂信徒（施法） | 大教堂 | Attack → Cast 6 |

### 5.3 精英 `Bosses/Elite_Gravekeeper.png`（128×128，6 列）
Idle 4｜Move 6｜AttackA 6（铁锹横扫）｜AttackB 6（召唤骨刺）｜Hit 2｜Death 6

### 5.4 Boss `Bosses/Boss_ExecutionerKnight.png`（192×192，8 列）
Idle 4｜Move 6｜AttackA 6（巨斧下劈）｜AttackB 6（突进横斩）｜AttackC_Phase2 8（燃烧锁链旋斩）｜PhaseTransition 6｜Hit 2｜Death 8

### 5.5 NPC `NPCs/NPC_Sheet.png`（96×96，4 列）
向导 Idle 4｜铁匠 Idle 4｜学者（被困）Idle 4｜学者（获救）Idle 4

### 5.6 瓦片 `Tiles/Tileset_<Zone>.png`（48×48，4×4 = 16 格，192×192）
| 行 | 列 0 | 列 1 | 列 2 | 列 3 |
| --- | --- | --- | --- | --- |
| 0 | 地表左 | 地表中 | 地表右 | 地下填充 A |
| 1 | 地下填充 B | 墙面 | 墙顶 | 尖刺陷阱 |
| 2 | 单向平台左 | 单向平台中 | 单向平台右 | 背景墙 A |
| 3 | 背景墙 B | 柱顶 | 柱身 | 柱基 |

四套：`Courtyard`（营地与外庭共用）、`Belltower`、`Catacomb`、`Cathedral`。

### 5.7 道具
- `Props/Props_Sheet.png`（96×96，4 列，每行一个物件的 4 帧动画）：火把、圣坛存档点（灭→燃）、宝箱（关→开）、Boss 闸门（落下）、篝火、陶罐（碎裂）、烛台、钟摆
- `Props/Props_Static.png`（96×96，4 列 × 3 行）：锁链、旗帜、骨堆、棺椁、彩窗碎片、天使雕像、枯树、木箱、书堆、断剑冢、墓碑、铁笼

### 5.8 特效
- `FX/FX_Sheet.png`（64×64，6 列）：轻斩弧光 3｜重劈弧光 4｜命中火花 4｜弹反闪光 4｜冲刺尘 4｜落地尘 4｜升级光环 6｜灵魂拾取 4
- `FX/Projectiles.png`（32×32，4 列）：弩箭 1｜邪咒球 4｜圣光弹 4｜Boss 冲击波 4

### 5.9 背景 `Backgrounds/`
- 每区域：`<Zone>/BG_Far.png`（不透明远景）+ `<Zone>/BG_Mid.png`（透明中景）
- 共用近景：`Shared/BG_Near_Fog.png`、`Shared/BG_Near_Chains.png`、`Shared/BG_Near_Embers.png`
- 视差系数建议：Far 0.15｜Mid 0.45｜Near 1.15

### 5.10 UI `UI/`
- `UI_HUD.png`：头像框、HP 条框、EXP 条框、Boss 条框（9 宫格边距在最终清单中标注）
- `UI_Buttons.png`：攻击 / 跳跃 / 冲刺 / 弹反 圆形徽章 192×192，普通 + 按下两态
- `UI_Panels.png`：9 宫格面板、稀有度格子框 ×4、区域名横幅
- `Icons_Sheet.png`：48×48，8 列 × 4 行（8 武器、4 防具、4 饰品、4 消耗品、8 状态/技能）
- `Title_KeyArt.png`（1920×1080）、`Logo.png`（透明底）

## 6. 命名规则
`<类别>_<名称>[_<变体>].png`，PascalCase；动画切片名 `<动作>_<帧序号>`（例如 `Run_3`），与 Demo 的切片命名方式一致。
