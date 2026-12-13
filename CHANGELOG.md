# Effects 发布说明

## 未发布

- 修复某个 Prefab 租约释放失败时，后续实例和租约被跳过的问题。显式调用 `EffectPlayer.Clear()` 时，调用方可捕获 `AggregateException` 查看每个失败。组件销毁时由 Unity 日志记录异常。

## 0.1.0-preview.2

- 新增 `SpritePulse`，在播放时放大并淡出 2D Sprite，归池时还原缩放与颜色。Sprite 与粒子 Prefab 可通过同一个 `EffectPlayer` 播放。
- 新增 `CameraEffects`，支持正交与透视相机的局部抖动和镜头推近，停止后恢复位置和镜头参数。
- 新增 `ScreenEffects`，提供主显示器的闪光、暗角和淡色转场，较新的调用替换当前覆盖层。

### 验证

Unity 6000.3.13f1 与 6000.7.0f1 分别在空项目通过 Git 安装 Core 和 Effects，各通过 4 项 Effects Edit Mode 测试。Demo 的 Editor 和 Windows Player 回归各通过 15 条 Effects 冒烟断言。[Demo 回归记录](https://github.com/gonglei007/GGFramework-Demo/actions/runs/48784628187)

Unity 6000.7.0f1 的 Windows x64 Player 使用 D3D11 实际渲染。像素检查覆盖 Sprite、闪光、暗角、淡出及覆盖层停止，闪光和淡出能覆盖屏幕空间 UGUI。透视相机在暂停时仍能改变 FOV，并在自然结束、主动停止或禁用组件时恢复。独立 IMGUI 的覆盖顺序取决于各 `OnGUI` 回调。

[安装与 API](Effects/README.md) · [Demo 特效体验](https://github.com/gonglei007/GGFramework-Demo/blob/main/documents/visual-effects-showcase.md) · [0.1.0-preview.1 发布页](https://github.com/gonglei007/GGFramework-GGRendering/releases/tag/v0.1.0-preview.1)
