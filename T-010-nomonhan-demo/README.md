# T-010 诺门坎战役（Khalkhin Gol 1939）Unity 3D 硬核战术射击 Demo

- **任务编号**：`T-010`
- **工作分支**：`ai/antigravity/t-010-nomonhan-demo`（基于 `main` `b8101e2`）
- **Unity 目标版本**：Unity 6 LTS (`6000.0.85f2`)

## 1. 战役与历史编制（1939 年诺门坎 / 哈拉哈河战役）
- **大日本帝国陆军（关东军第 23 师团 / 安冈支队）**：
  - 步兵：`三八式步枪`、`九六式轻机枪`、`九二式重机枪`、`八九式掷弹筒`（支持 50m–650m 曲射标尺）
  - 装甲：`九五式轻战车 Ha-Go`、`九七式中战车 Chi-Ha`
  - 火炮：`九四式 37mm 速射炮`、`九〇式 75mm 野炮`（支持直射/曲射切换）
  - 航空：`九七式战斗机 Ki-27`（双 7.7mm 机枪 + 4×25kg 航弹）
- **苏联工农红军（第 1 集团军群）**：
  - 步兵：`莫辛-纳甘 M1891/30`、`DP-27 轻机枪`、`马克沁 M1910 重机枪`
  - 装甲：`BT-7 快速坦克`、`T-26 轻型坦克`、`BA-10 6×4 装甲车`
  - 火炮：`M1937 45mm 反坦克炮`、`M1936 76mm 师属野炮`（支持直射/曲射切换）
  - 航空：`I-16 战斗机`（4×ShKAS 7.62mm 机枪 + 2×FAB-50kg 航弹）
- **三大连续战略据点**：
  1. `sector_khalkhin_ford` — 哈拉哈河渡口（Khalkhin Gol Crossing）
  2. `sector_bain_tsagan` — 巴音察冈山高地（Bain Tsagan Heights）
  3. `sector_nomonhan_dunes` — 诺门罕沙丘阵地（Nomonhan Dunes）

## 2. 操作按键指南（Easy Red 2 核心玩法闭环）
- **通用**：`M` 打开/关闭战术部署大地图（选点部署新单位，或点击存活友军图标零票数接管）；`Space` 阵亡回放结束后接管最近存活友军（0 票数）。
- **步兵**：`WASD` 移动，`Shift` 冲刺，`C`/`Z` 切换站/蹲/卧姿态，`Mouse0` 射击，`Mouse1` 瞄准，`R` 装填，`1` 跟随 / `2` 进攻 / `3` 驻守（班组指令）。
- **坦克 / 装甲车 / 火炮**：`F1` 驾驶员 / `F2` 炮手（光学刻度瞄具）/ `F3` 车长，`Tab` 切换 `AP`/`HE` 弹种，`V` 切换野炮直射/曲射模式。
- **战斗机（Ki-27 / I-16）**：鼠标俯仰滚转、`A/D` 方向舵、`Shift/Ctrl` 油门、`Mouse0` 机枪扫射、`Mouse1`/`B` 投掷航弹。

## 3. 工程结构
- `Nomonhan1939/Assets/_Nomonhan/Core/` (`Nomonhan.Core`)：纯 C# 弹道积分（运行时压制惩罚已移除）、入射角等效装甲/跳弹/殉爆、班组 AI 状态机、阵亡热接管、据点与兵力票数结算。
- `Nomonhan1939/Assets/_Nomonhan/Data/` + `StreamingAssets/NomonhanData/` (`Nomonhan.Data`)：零依赖 JSON 解析与 1939 历史装备数据库。
- `Nomonhan1939/Assets/_Nomonhan/TerrainArt/` (`Nomonhan.TerrainArt`)：513×513 诺门罕沙丘/高地/河滩/战壕/弹坑地形生成器、4 层地表混合、风沙大气与 11 张历史 2D 贴图、全系多部件 3D Mesh 工厂。
- `Nomonhan1939/Assets/_Nomonhan/Gameplay/` (`Nomonhan.Gameplay`)：步兵、班组、多乘员坦克/装甲车、火炮、战斗机、弹道物理与战斗总控。
- `Nomonhan1939/Assets/_Nomonhan/UI/` (`Nomonhan.UI`)：阵营选择、`M` 键战术部署地图、战斗 HUD、阵亡接管弹窗与胜负战绩结算。
- `Nomonhan1939/Assets/_Nomonhan/Bootstrap/` (`Nomonhan.Bootstrap`) & `Editor/` (`Nomonhan.Editor`)：自动装配引导器与 Unity CLI 批处理场景/打包管线。
- `StandaloneTests/`：脱离 Unity Editor 运行的 Roslyn C# 9.0 全程序集编译与 41 项自动化测试套件。

## 4. 自动化测试与 Unity CLI 构建命令
### 运行全程序集编译与 41 项自动化测试（无需 Unity Editor）
```powershell
powershell -ExecutionPolicy Bypass -File experiments/T-010-nomonhan-demo/StandaloneTests/run_tests.ps1
```
### 在已安装并激活许可证的 Unity 6 (`6000.0.85f2`) 环境中运行测试与打包
```powershell
$u = "C:\Users\rog\AppData\Local\Unity\bin\unity.exe"
& $u test experiments/T-010-nomonhan-demo/Nomonhan1939 --mode EditMode
& $u test experiments/T-010-nomonhan-demo/Nomonhan1939 --mode PlayMode
& $u build experiments/T-010-nomonhan-demo/Nomonhan1939 --target StandaloneWindows64 --execute-method Nomonhan.Editor.NomonhanBuildPipeline.BuildWindows64 -o experiments/T-010-nomonhan-demo/Builds/Windows64/Nomonhan1939.exe
```

## 2026-11-29 Codex 修复版（T-010-F）
三轮Windows修复已于2026-11-29按用户指令整合至当前 ai/antigravity/t-010-nomonhan-demo 分支，运行时代码基线 d0d6600。无需重复整合Codex的这三轮提交；Mac专用打包提交不在本次替换范围。
- 步枪/坦克/直射火炮统一使用视线到物理枪口的交会瞄准，弹丸保留重力和碰撞。射线过滤自身全部碰撞体与非实体触发器。
- 示踪用可见弹道段及命中后85ms短暂保留；装甲结果携带sourceUnitId，仅当前操控单位获得个人播报。
- 马克沁及九二式重机枪按B架设，准备1.5秒后开火，架设时固定位置，B收起后移动。T循环班员、F6切机枪手。
- 初始部队分开部署，据点部署距离150–240m；AI增加视线检查、反应时间、移动精度惩罚和约150m步兵接战驻留距离。
- HUD显示进攻目标、距离、世界方向；M地图黄色连线从玩家指向选定据点，不代表已清理的安全路线。
- 草原使用独立绿色/枯草纹理，沙地限制在沙丘核心；保留原有战壕沙袋，新增三处有实体掩体的简易指挥所。
- Resources/UnitVoices中的16条中文语音由本机Windows Speech API生成（Microsoft Kangkang），属于演示合成配音。步兵/坦克/炮兵分组，有冷却与受击优先级。可替换同名wav；内容表见scripts.json。
- 验证：独立45/45；Unity EditMode9/9；GPU PlayMode18/18。新增实际弹丸测试覆盖步枪30/150/300/500m、30/60/120/240FPS、坦克车长/炮手视角、实体遮挡、自身/触发器过滤、反馈归属与马克沁架设射击。
- 本次未执行完整15分钟人工对局，AI难度和战局节奏仍需试玩调参；动作/美术仍为程序化演示品质。

## 第二轮空地协同（2026-11-29）
- 双方AI飞机主动对地攻击：进场、提前投弹、扫射、拉起、再次进场；实际弹丸/炸弹与合成音效。
- AI库存手雷和友军落点检查；取消运行时压制惩罚与HUD警报。
- 死亡镜头从死亡位置追踪实际击杀来源；接管列表展示步兵职业。
- 每方5门火炮，间接炮使用友军观察到的地面目标；增加6个初始步兵班和混合增援，步兵增援底线72人/阵营，装甲4辆。
- 基础小队侧翼路线、装甲/炮位优先、伴随坦克、局部分离/障碍绕行/爆炸物避让；不等同完整路径规划。
- 移动装甲扫掠足迹对敌军步兵造成非血腥碾压伤害，记录击杀归属。
- 独立45/45、EditMode9/9、GPU PlayMode23/23。未执行完整15分钟人工对局或帧率验收。

## 第三轮：坡地分散、音效与回放顺序（2026-11-29）
- 坡面不再被视为墙；新增每单位稳定4–9秒的随机偏移、7米局部分离和卡住后重选方向。
- 40个音源按小武器/爆炸/飞机划分独立通道，飞机机枪避开地面枪声限频；45–1400米线性衰减、关键音效优先级与64个真实声音；炮弹撞击音由弹丸管理器直接触发。
- 3.4秒死亡镜头完整播放后才显示接管面板，回放期间隐藏HUD/地图并禁用切换快捷键。
- 独立45/45、EditMode9/9、GPU PlayMode26/26、Windows打包与8秒独立启动通过。音频检查覆盖波形与通道，没有真人实听验收。局部绕行仍非完整导航系统。

## 当前接续开发入口（2026-11-29 Win版本整合）
- 原工程路径保持不变：experiments/T-010-nomonhan-demo/Nomonhan1939。
- 当前开发分支：ai/antigravity/t-010-nomonhan-demo，包含Codex三轮Windows修复，运行时代码基线d0d6600。
- 原Windows启动入口：Builds/Windows64/Nomonhan1939.exe，已替换为通过26项GPU场景测试的第三轮包，152个分发文件逐一SHA256匹配。
- 旧运行包备份：Builds/Backups/Windows64-20261129-140825。
- Build provenance：Builds/Windows64/Nomonhan1939.provenance.json；验证证据：TestResults/CodexIntegratedWin。
- 本目录重新执行独立测试45/45通过，替换后从原入口独立GPU启动8秒正常。未重复全部Unity场景测试，没有新增游戏逻辑变化。
- Antigravity可直接在当前分支继续改动；源码已合并，本地运行包因.gitignore不会随Git推送，需要时按上文构建命令重新生成。
- 原有T-011及其他worktree未参与本次替换；main未改动。
