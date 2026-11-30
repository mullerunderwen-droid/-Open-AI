# 当前交接：最新Windows修复版已整合

- 更新时间：2026-11-29 14:08（Asia/Shanghai）。
- 用户明确要求将最新Win版替换到sandbox-antigravity的T-010，以便继续制作。
- ai/antigravity/t-010-nomonhan-demo从379a922快进到d0d6600，包含三轮射击、空地协同、坡地/分散/音效和死亡回放修复。
- Builds/Windows64已替换第三轮Win分发包，152个文件SHA256匹配；原包位于Builds/Backups/Windows64-20261129-140825。
- 当前目录独立测试45/45，原路径GPU进程启动8秒正常；此前该版本EditMode9/9和GPU PlayMode26/26，证据见TestResults/CodexIntegratedWin。
- 不再有“需要先整合Codex Windows修复”的前置步骤。直接在本工程继续开发即可。Mac构建提交和T-011不在本次替换范围，main未改动。
- 原有美术/完整对局与帧率限制仍适用。

以下保留先前里程碑作为历史记录，当前版本与验证以以上交接为准。

---

# T-010 诺门坎战役（Khalkhin Gol 1939）Unity 3D 战术射击 Demo 进度记录

- **分支**：`ai/antigravity/t-010-nomonhan-demo`（基线 `main` `b8101e2`）
- **最后更新**：2026-11-29 09:28（Asia/Shanghai）
- **Unity 实机版本**：Unity 6 LTS (`6000.0.85f2-x86_64`，`D:\UnityEditors\6000.0.85f2\Editor\Unity.exe`，`Unity Personal` 许可证已激活，GPU：`NVIDIA GeForce RTX 4080 Laptop GPU`）

## 里程碑与多方验收总览（M1–M5 + 五维实机验收全部通过）

| 阶段 | 目标范围 | 状态 | 实测门禁与证据 |
| :--- | :--- | :--- | :--- |
| **M1** | Unity 6 工程骨架 + 纯 C# 核心仿真 + 1939 日苏历史数据表 + Roslyn & Unity EditMode 单测 | ✅ 已通过 | `StandaloneTests/run_tests.ps1` **44/44 PASS**（0 Warning）；Unity `EditMode` **9/9 PASS** |
| **M2** | 高精诺门罕地形（沙丘/巴音察冈高地/哈拉哈河浅滩/战壕弹坑/4层混合/掩体）+ 11 张 2D 历史贴图与图标 + 光照与柔和风沙粒子 + 多部件 3D Mesh 工厂 | ✅ 已通过 | 8x 各向异性过滤、单太阳光源 `0.78` 防过曝、`Legacy Shaders/Particles/Alpha Blended` 柔和风沙、RTX 4080 实机渲染核验 |
| **M3** | 完整人形步兵班组（九〇式铁帽 / SSh-36 钢盔 + 髋关节步态摆动）+ 小队 AI 指令 + 真实弹道压制 + 阵亡 `0` 票切换接管存活友军 | ✅ 已通过 | `Acceptance_02_HumanoidSoldiers_Helmets_StrideAnimation_And_FrontlineCombat` 与 `03_ussr_infantry_squad_combat.png` 实拍通过 |
| **M4** | 坦克/装甲车/火炮/飞机 + 车长第三人称/炮手光学分划双视角直接开火 + 装甲入射角穿透/跳弹与局部模块毁伤 | ✅ 已通过 | `Acceptance_03_CombinedArms_Tank_Sight_Aircraft_And_DeathTakeoverClick` 与 `04`/`05`/`06` 实拍通过 |
| **M5 + 多方验收** | 阵营选择后自动展开 `M` 战术部署地图 + 高帧率持久化动态按钮 + 右上角实时小地图 + `StandaloneWindows64` 打包与独立进程冒烟 | ✅ 已通过 | Unity GPU `PlayMode` **8/8 PASS**（产出 7 张 `1280×720` 实机合成截图）；`Nomonhan1939.exe` 独立运行 6 秒 `Player.log` 零报错 |

## 最新实测命令与输出摘要
1. **Roslyn C# 9.0 独立全程序集编译与单测**：`powershell -ExecutionPolicy Bypass -File experiments/T-010-nomonhan-demo/StandaloneTests/run_tests.ps1` → **8 程序集 0 Error / 0 Warning，44/44 PASS（809 ms）**。
2. **Unity 6 `EditMode` 自动化测试**：`D:\UnityEditors\6000.0.85f2\Editor\Unity.exe -batchmode -projectPath ... -runTests -testPlatform EditMode` → **9/9 PASS（退出码 0）**。
3. **Unity 6 `PlayMode` 独显实机验收与 7 帧截图测试**：`D:\UnityEditors\6000.0.85f2\Editor\Unity.exe -batchmode -projectPath ... -runTests -testPlatform PlayMode`（不带 `-nographics`，启用 RTX 4080 D3D11） → **8/8 PASS（退出码 0）**，产出 `TestResults/AcceptanceScreenshots/01..07_*.png` 并逐张目视核验通过。
4. **Unity 6 `StandaloneWindows64` 重编与进程冒烟**：`BuildWindows64` 退出码 `0`，更新 `Builds/Windows64/Nomonhan1939.exe`，实测拉起进程运行 6 秒稳定存活，`Player.log` 零异常、零着色器丢失。
