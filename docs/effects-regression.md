# Effects 回归验收

## 共享 Unity Regression

[回归契约](../ci/unity-regression.json)使用 [独立 Unity 宿主](../ci/EffectsHost/Packages/manifest.json)加载当前检出的 Effects 源码。宿主固定 Core `v0.4.0-preview.3`，并通过 `testables` 启用 Effects 包的测试。工作流固定复用 Demo 的 [共享 CI 工具 `654ddfa`](https://github.com/gonglei007/GGFramework-Demo/tree/654ddfaef078c62dec98c21e9ee4e497e08e1ef9/tools/ci)。

| 阶段 | 验收范围 |
| --- | --- |
| `effects-editmode` | 并发加载去重、回收复用、加载取消和迟到租约清理，失败后重试、多租约释放失败、重复清理与组件销毁日志。 |
| `effects-windows-d3d11` | 构建并运行 Windows x64 Mono Player，核对 Direct3D 11 设备、2D Sprite 的绘制和归池、闪光／暗角／淡出、覆盖层清除，以及透视相机在 `timeScale = 0` 时的震动、推近和复位。注入失败租约后检查其余租约的释放次数及下一帧的实例销毁结果。 |

Player 使用可渲染窗口。验收脚本等场景背景与 UGUI 标记达到预期颜色后再保存基准帧，以排除启动遮罩。随后读取最终帧像素，检查特效对场景和屏幕空间 UGUI 的绘制。GitHub Actions 的 `results.json` 记录逐项断言和六张截帧及 Player 可执行文件的 SHA-256。完整 Unity 日志与截帧保存在本地验证输出中。

## 本地复现

需要 Unity `6000.7.0f1`、Windows x64 Mono 构建支持、可用 D3D11 图形桌面、PowerShell 7.2+ 和 Python 3.10+。在 GGRendering 仓库根目录运行以下命令，将示例路径换成本机路径。输出目录使用本轮新目录。

```powershell
& '../GGFramework-Demo/tools/ci/Invoke-UnityRegression.ps1' `
  -RepositoryRoot $PWD -OutputRoot 'D:/ggfx-regression/new-run' `
  -UnityEditor 'E:/UnityEditors/6000.7.0f1/Editor/Unity.exe'
```

远端作业使用与运行编号和尝试次数对应的[一次性 Windows runner](https://github.com/gonglei007/GGFramework-Demo/blob/main/tools/ci/README.md#ci-触发与-runner-启动)。从已审查的 Demo 仓库根目录启动，指定 `-Repository gonglei007/GGFramework-GGRendering` 和本仓目标提交的完整 SHA。

## 验收记录

### 2026-12-13 · 单项释放失败

Unity `6000.7.0f1` 独立克隆本地回归通过两个阶段。包级 Edit Mode **6/6**，Windows x64 Mono Player（D3D11）**18/18**。

- Edit Mode 同时注入两个释放异常，确认 `Clear()` 保留两个原始异常，正常租约仍释放一次，旧句柄失效，播放器能重新加载。另一个用例直接调用销毁回调，检查异常日志与后续释放。
- Player 让活动实例的租约释放失败，检查另一个池的闲置实例仍被清理。重复调用 `Clear()` 后两份租约各释放一次，下一帧两类实例均已销毁。原有 2D、全屏及相机断言一并通过。

### 2026-12-12 · 首次接入共享回归

提交 [`8b14a2d`](https://github.com/gonglei007/GGFramework-GGRendering/commit/8b14a2d39c5d9b3208ab7642be3d06a73269f06d) 使用 Unity `6000.7.0f1` 在一次性 Windows runner 上完成两阶段验证。[GitHub Actions 运行与产物](https://github.com/gonglei007/GGFramework-GGRendering/actions/runs/48960546455)

- 包级 Edit Mode `4 / 4` 通过。
- Windows x64 Mono Player 构建成功，D3D11 `16 / 16` 条断言通过。截帧验证了 2D Sprite、闪光、暗角、淡出和停止后的画面恢复。透视相机的视野角在自然结束、主动停止和禁用组件时均恢复。

Effects `0.1.0-preview.2` 在 Unity `6000.3.13f1` 和 `6000.7.0f1` 的独立安装记录见 [历史发布说明](../CHANGELOG.md#010-preview2)。

## 全屏效果实拍

下图是 Unity `6000.7.0f1` 的独立 D3D11 Windows Player 在 `faebc30` 上生成的帧。左上是基线，右上是闪光，左下是暗角，右下是淡黑。基线右下的绿色方块是屏幕空间 UGUI 的对照元素。该次本地回归通过 4 项 Edit Mode 测试和 16 项 D3D11 Player 断言。

![独立验收场景中的基线、红色闪光、红色暗角与淡黑对比](images/effects-d3d11-fullscreen-comparison.png)
