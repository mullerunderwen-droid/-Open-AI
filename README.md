# Open AI 游戏与程序

## 诺门坎 1939（T-010）Windows Demo

**[下载 Windows 64 位游戏压缩包（约 70 MB）](https://github.com/mullerunderwen-droid/-Open-AI/releases/download/v0.1.0-demo/Nomonhan1939-Windows-x64.zip)**

[查看 GitHub Release、版本说明及校验文件](https://github.com/mullerunderwen-droid/-Open-AI/releases/tag/v0.1.0-demo)。

1. 下载上面的 ZIP 文件。
2. 右键选择“全部解压”，不要直接在压缩包里运行。
3. 打开解压后的 `Windows64` 文件夹，双击 `Nomonhan1939.exe`。

无需安装 Unity。请保留 EXE 同目录的 DLL、`Nomonhan1939_Data` 和其他子文件夹。

操作：`WASD` 移动，鼠标左键射击、右键瞄准，`R` 装填，`M` 战术地图。更多玩法见[项目说明](T-010-nomonhan-demo/README.md)。

## 源码与开发

完整 Unity 项目位于 `T-010-nomonhan-demo/Nomonhan1939`，使用 Unity `6000.0.85f2`。通过 Unity Hub 添加该目录即可打开。

从仓库根目录运行独立测试：

```powershell
powershell -ExecutionPolicy Bypass -File ./T-010-nomonhan-demo/StandaloneTests/run_tests.ps1
```

测试脚本使用 Windows 上的 Visual Studio C# 编译器；具体路径见脚本。源码包含 Assets、Packages、ProjectSettings 和独立测试，排除了 Unity 缓存、测试编译产物和历史构建。

## 本次发布验证

- 发布日期：2026-11-30（Asia/Shanghai）。来源为原反重力沙箱的 T-010 目录。
- 压缩包已完整解压，并与原 Windows 构建逐文件核对 SHA-256。
- 修复发布副本测试脚本的 StreamingAssets 数据路径后，独立测试 49/49 通过。
- Windows EXE 已完成无图形批处理启动检查；本次未进行人工对局或画面、音效验收。
- 下载包与源码为本次发布快照；该仓库尚未配置与原沙箱的自动同步。

压缩包 SHA-256：

```text
ce871c2bff80b332f0d09a8f4e7f557a00bade3774ae194440c7fafb9ec62902
```
