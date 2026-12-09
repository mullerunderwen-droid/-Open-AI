# Pixel Gothic Runner (`T-015`) — 正式版第一章 + 经典 Demo 双模式

2D 横板哥特跑酷动作 RPG（Unity 6 `6000.0.85f2` · 2D URP），正式版第一章包含 5 大互联区域（约 20–30 分钟流程）、6 种专属怪物、1 个中章精英 Boss 与 1 个二阶段终局 Boss，同时完整保留经典 `DemoScene` 关卡，可在游戏菜单中随时切换。

## v1.1.0（正式版第一章）更新要点
1. **高精度像素正式版美术（`Assets/Art/Chapter1/`，PPU = 48）**：
   - 96×96 主角与 6 种区域怪物图集（食尸屠夫、邪教弩手、石像鬼蝠、骸骨盾卫、瘟疫猎犬、审判狂信徒）
   - 128×128 精英「墓穴守墓人」与 192×192 终局 Boss「断罪处刑骑士」
   - 4 套区域瓦片集（外庭 / 钟楼 / 墓穴 / 大教堂）与三层无缝视差背景 + 区域动态光照氛围切换
2. **完整 5 区关卡设计（`Chapter1Scene.unity`）**：
   - 灰烬营地圣坛 → 荒废外庭与断桥（地刺坑与摆渡平台）→ 钟楼竖井与风廊（垂直蹬墙跳与空中石像鬼俯冲）→ 地下骸骨墓穴（正面举盾格挡需重击破防 + 中章精英战）→ 断罪大教堂（双弹幕狂信徒与二阶段终局 Boss）
   - 全程 6 座圣坛存档点、8 个宝箱、3 名 NPC，支持随时在菜单中切换游玩经典 `DemoScene`
3. **敌人血条与跳高手感修复**：
   - 修复 `Image.Type.Filled` 缺省白色贴图导致敌人血条砍一刀不动的问题，新增世界飘字伤害数字（暴击金字提示）
   - 校准跳跃手感（`jumpVelocity = 12.6`、`doubleJumpVelocity = 11.8`、`gravityScale = 3.55`），单跳稳定越过低矮障碍，**二段跳正好登上上方平台（`Y=5.0`）**

## 直接运行
- **Windows**：解压 `Releases/PixelGothicRunner-Chapter1-Windows-x64.zip` 后双击 [`启动游戏.bat`](启动游戏.bat)。
- **Android**：安装 `Releases/PixelGothicRunner-Chapter1-Android-arm64.apk`（`com.opussandbox.pixelgothicrunner`，`v1.1.0` / `versionCode 110`）。
