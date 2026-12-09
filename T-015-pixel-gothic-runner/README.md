# T-015 Pixel Gothic Runner — Unity 2D (URP) 横板跑酷动作 RPG Demo

基于 **Unity 6 (`6000.0.85f2`) + Universal Render Pipeline (URP 2D)** 与 `OpusAssets` 美术资源构建的 2D 横板跑酷动作 RPG Demo。采用 **高精度像素角色/瓦片（PPU=32, Point 过滤）+ 写实厚涂三层视差背景 + URP 2D 光照/边缘光/Bloom/Vignette** 混合视觉方案。

---

## 快速启动与运行

### 方式一：直接从目录启动（无需安装 Unity）
1. 打开项目目录，直接双击 **`启动游戏.bat`**，或进入 `Builds\Windows\` 双击 **`PixelGothicRunner.exe`**。
2. 如果下载的是发布压缩包 `PixelGothicRunner-Windows-x64.zip`，请先**全部解压**后再双击 `PixelGothicRunner.exe`。

### 方式二：Android 手机安装
- 直接安装 `Releases\PixelGothicRunner-Android-arm64.apk`（ARM64，Android 8.0 / API 26+，横屏自动启用虚拟触屏按键）。

### 方式三：从 Unity 编辑器打开源码
1. 双击 **`在Unity编辑器中打开.bat`**，或使用 **Unity Hub** 添加本目录（Unity `6000.0.85f2`）。
2. 打开场景：[Assets/Scenes/DemoScene.unity](Assets/Scenes/DemoScene.unity) 点击 **Play**。
3. （可选）命令行全自动重建场景与切片：
   ```powershell
   & "C:\Users\rog\.gemini\antigravity\scratch\.unity\6000.0.85f2\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "<本目录>" -executeMethod GothicRunner.EditorTools.ProjectBootstrap.BuildAll
   ```

---

## 操作键位

| 按键 | 功能 |
| --- | --- |
| `A` / `D` 或 `←` / `→` | 左右移动 |
| `Space` / `W` | 跳跃 / 二段跳 / 贴墙蹬墙跳（支持土狼时间与跳跃缓冲） |
| `S` 或 `S + Space` | 穿透单向平台向下落 |
| `LeftShift` / `K` | 无敌帧冲刺（带像素残影） |
| `J` / `鼠标左键` | 轻击三连段（空中按 `S + J` 可触发下劈） |
| `U` / `鼠标右键` | 地面重击 / 空中下劈斩 |
| `L` / `Q` | 精准弹反（格挡近战并反弹远程诅咒飞弹，成功返还冷却） |
| `H` | 快捷使用背包恢复药水 |
| `Tab` / `I` | 打开/关闭装备背包与属性技能点分配面板（`Esc` 关闭） |

---

## 已实现核心系统

1. **高机动跑酷系统（[PlayerMotor2D.cs](Assets/Scripts/Player/PlayerMotor2D.cs)）**
   - 土狼时间（`0.12s`）、跳跃缓冲（`0.14s`）、可变跳跃高度、二段跳、滑墙与蹬墙跳、无敌帧冲刺残影、单向平台穿透。
2. **即时动作战斗与打击感（[PlayerCombat.cs](Assets/Scripts/Combat/PlayerCombat.cs) / [HitstopAndShakeManager.cs](Assets/Scripts/Core/HitstopAndShakeManager.cs)）**
   - 轻击三连段、重击与空中下劈、Timed Parry 弹反与飞弹反弹；命中附带 Hitstop 顿帧、白闪、击退、屏幕震动与浮动伤害数字。
3. **升级与 ScriptableObject 装备体系（[PlayerProgression.cs](Assets/Scripts/Progression/PlayerProgression.cs) / [InventoryEquipmentManager.cs](Assets/Scripts/Progression/InventoryEquipmentManager.cs)）**
   - 击杀获得经验升级并获技能点（力量/体质/敏捷加点）；12 件 `EquipmentItemSO` 资产覆盖 6 种武器、2 种防具、2 种饰品与 2 种药水，接入 `Icons_Sheet.png` 图标与稀有度词条。
4. **多区域关卡与分支任务（[QuestManager.cs](Assets/Scripts/World/QuestManager.cs) / [DemoScene.unity](Assets/Scenes/DemoScene.unity)）**
   - 包含营地圣坛、荒废外庭、**钟楼蹬墙跳支线秘径（解救被困学者 + 隐藏传说宝箱）**、地下墓穴长桥（含存档圣坛）与断罪大教堂 Boss 战区。
5. **分层怪物 AI 与公平难度（[MeleeGhoulAI.cs](Assets/Scripts/AI/MeleeGhoulAI.cs) / [RangedCultistAI.cs](Assets/Scripts/AI/RangedCultistAI.cs) / [ExecutionerBossAI.cs](Assets/Scripts/AI/ExecutionerBossAI.cs)）**
   - 1 级基础连击 2~3 刀击杀普通怪，非刮痧数值；攻击前均有明显动作与 `!` 红色/金色预警前摇。Boss 半血进入二阶段，击败掉落传说武器「断罪巨斧」。
6. **URP 2D 混合视觉与跨状态音频（[SpriteRimAndFlash.cs](Assets/Scripts/Core/SpriteRimAndFlash.cs) / [AudioManager.cs](Assets/Scripts/Audio/AudioManager.cs)）**
   - `Global Light 2D` + 火把 `Point Light 2D` + 角色月光边缘光 + `Bloom`/`Vignette` 后处理 + 三层左右无缝视差背景；独立 `AudioManager` 支持 Camp / Exploration / Combat / Boss 四套 BGM 平滑 Crossfade 与 10 种动作音效。

---

## 扩展接口说明

- **`GameEvents`（[GameEvents.cs](Assets/Scripts/Core/GameEvents.cs)）**：静态事件总线，新增 UI、成就或特效只需订阅对应事件（如 `OnDamageDealt`、`OnLevelUp`、`OnQuestUpdated`、`OnBossHealthChanged`）。
- **`IDamageable`（[IDamageable.cs](Assets/Scripts/Combat/IDamageable.cs)）**：任何可破坏物或新怪物实现 `TakeDamage(DamageInfo)` 即可接入主角连击与反弹飞弹判定。
- **`EquipmentItemSO`（[EquipmentItemSO.cs](Assets/Scripts/Progression/EquipmentItemSO.cs)）**：右键 `Create -> GothicRunner -> Equipment Item` 即可新增武器、防具或饰品。
- **`EnemyBase`（[EnemyBase.cs](Assets/Scripts/AI/EnemyBase.cs)）**：继承即可复用血条、预警标识、弹反硬直、掉落与战斗 BGM 触发。
