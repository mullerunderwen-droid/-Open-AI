# -Open-AI

开源实验项目汇总仓库。

## 最新项目：T-015 Pixel Gothic Runner (1.0.3 / 0.2.3-t015-demo)

- **类型**：2D 横板哥特跑酷动作 RPG Demo（Unity 6 6000.0.85f2 · 2D URP）
- **下载双端成品**：前往 [Releases v0.2.3-t015-demo](https://github.com/mullerunderwen-droid/-Open-AI/releases/tag/v0.2.3-t015-demo)
  - Windows x64 便携版：PixelGothicRunner-Windows-x64.zip（含 `启动游戏.bat`）
  - Android ARM64 安装包：PixelGothicRunner-Android-arm64.apk（`versionCode 103`）
- **SHA-256**：
```
c5bcf673c390383a5aaf03e855d2328a3643ea38fb96aac7534df73d481541ee  PixelGothicRunner-Windows-x64.zip
fbd1b6dc5a1f7a1e56c2782de5aadc59b6596fc3bfc58fcec73687333ed48db8  PixelGothicRunner-Android-arm64.apk
```
- **v1.0.3 修复与改进**：
  1. 修复 BGM 无声问题（补全 AudioListener + 纯 2D PCM DecompressOnLoad + 顶部音乐开关）。
  2. 提升跳跃高度并取消手机轻点截断速度，单次跳跃即可轻松登上第一关宝箱平台。
  3. 彻底修复受击/切状态后无法攻击的死锁（看门狗 + 状态清理 + 独立模态锁）。
  4. 右手改版为 4 枚哥特圆形徽章，主攻击支持**短按三连击 / 长按蓄力重劈**（保留左手虚拟摇杆不变）。
  5. 高对比度血条（亮红主条 + 金白延迟掉血残影 + 怪物金边血条）与 HUD/背包武器防具饰品数值展示。
