# Pixel Gothic Runner (`T-015`)

2D 横板跑酷动作 RPG Demo（Unity 6 `6000.0.85f2` · 2D URP），融合精细像素角色/瓦片与写实厚涂三层视差背景。

## v1.0.3 更新要点
1. **BGM 与音效修复**：为 `Main Camera` 补全 `AudioListener`，`AudioManager` 运行时兜底 `AudioListener` 并启用纯 2D PCM `DecompressOnLoad` 音频；新增 HUD 顶部 `音乐: 开/关` 一键切换按钮。
2. **跳跃高度与第一关平台优化**：提升单跳/二段跳力度（`jumpVelocity = 16.2`、`doubleJumpVelocity = 14.6`、`gravityScale = 3.35`），移除移动端触屏轻点截断速度，并在第一关 `Chest_Courtyard` 前增设低阶踏板，单次轻点跳跃即可稳定登台开启宝箱。
3. **彻底修复受击/切状态后无法攻击的死锁**：`PlayerMotor2D.TriggerHitStagger`、`StartDash` 与 `PlayerHealth.TakeDamage` / `HandleAbyssFall` / `RespawnAtCheckpoint` 会安全清理攻击状态，且 `PlayerCombat` 内置看门狗防止任何动画打断导致 `_isAttacking` 卡死；背包与存档菜单改用独立 `SetModalLock` 防止互斥覆盖。
4. **短按轻击 · 长按重击 + 哥特圆形徽章触屏布局**：保留左手虚拟摇杆不变，右手精简为 4 枚哥特圆形徽章（主攻击徽章支持**短按三连击 / 长按 `>=0.26s` 金环蓄力重劈**，另有跳跃、冲刺、弹反及冷却扇形遮罩），药水/背包/存档/音乐移至顶部统一工具栏。
5. **高对比血条与武器/防具/饰品数值可视化**：修复旧版边框遮挡血条问题，实装亮红主血条 + 延迟金白掉血残影 + 怪物世界血条金边；HUD 左上角常驻实时属性条（攻/防/暴/速）与武器/防具/饰品 3 格数值卡片，背包界面展示装备对比加成与单格属性标签。

## 操作说明
- **PC 键盘 / 鼠标**：
  - `A / D` 或方向键：左右移动；`Space / W / ↑`：跳跃 / 二段跳 / 蹬墙跳
  - `S / ↓`：下穿单向平台；`Shift / K`：无敌帧冲刺
  - `J` 或 `鼠标左键`：**短按轻击三连段 · 长按重劈**（空中 + `S` 直接下劈）
  - `U` 或 `鼠标右键`：直接重劈 / 下劈；`L / Q`：弹反
  - `H`：快速喝药；`Tab / I`：背包/装备/加点；`P / Esc`：菜单与 3 槽位存档；`F2`：开关触屏按钮预览
- **Android 触屏**：
  - 左下角：虚拟摇杆（移动/下穿）+ `▼ 下落`
  - 右下角：`攻击`（短按连击 / 长按蓄力重劈）、`跳跃`、`冲刺`、`弹反`
  - 顶部工具栏：`药水`、`背包/加点`、`菜单/存档`、`音乐`

## 直接运行
- Windows：双击项目根目录 [`启动游戏.bat`](启动游戏.bat) 或运行 `Builds/Windows/PixelGothicRunner.exe`。
- Android：安装 `Releases/PixelGothicRunner-Android-arm64.apk`（`com.opussandbox.pixelgothicrunner`，`v1.0.3` / `versionCode 103`）。
