# GGRendering

GGFramework 的渲染与场景特效模块。UPM 预览包 **GGRendering Effects** 提供粒子与 2D Sprite 播放、摄像机动效、全屏覆盖层，以及 Core 实例复用和场景卸载清理。

[![Effects v0.1.0-preview.2](https://img.shields.io/badge/Effects-v0.1.0--preview.2-2563eb)](https://github.com/gonglei007/GGFramework-GGRendering/releases/tag/v0.1.0-preview.2)

**[发布状态](https://github.com/gonglei007/GGFramework-Docs/blob/main/roadmap/package-status.md#ggrendering)**　Effects 已提供公开预览。Demo 固定到更新的 `1d0365a`，包含预览标签之后的资源释放修复。

- [Effects 安装和 API](Effects/README.md)
- [Effects 回归验收](docs/effects-regression.md)
- [Effects 0.1.0-preview.2 发布说明](CHANGELOG.md#010-preview2)
- [GGFramework Core](https://github.com/gonglei007/GGFramework-Core)
- [GGResource](https://github.com/gonglei007/GGFramework-GGResource)
- [GGFramework Demo](https://github.com/gonglei007/GGFramework-Demo)
- [框架迭代计划与当前任务](https://github.com/gonglei007/GGFramework-Docs/blob/main/roadmap/project-milestone-backlog.md)

## 播放与资源生命周期

```mermaid
flowchart LR
    Host["宿主选择特效与参数"] --> Player["EffectPlayer 请求 Prefab"]
    Player --> Loader["宿主异步加载器<br/>可接 GGResource Groups"]
    Loader -->|"交付租约"| Player
    Player --> Pool["Core 对象池<br/>取出实例并播放"]
    Pool -->|"停止或自然结束"| Idle["复位并归池"]
    Pool -->|"场景卸载"| Clear["清理活动与闲置实例<br/>释放 Prefab 租约"]
    Idle -->|"场景卸载"| Clear
```

Demo 从 `EffectRecipes.json` 取得按钮、资源路径、时长、摄像机幅度和全屏颜色，再调用 Effects API。 [Demo 配方示例](https://github.com/gonglei007/GGFramework-Demo/blob/main/documents/visual-effects-showcase.md#特效配方) · [Effects 包接入](Effects/README.md)

包负责特效实例的生命周期。项目可通过 GGResource 组织和加载 Prefab，通过资源租约把缓存引用交给 Effects，具体材质、Shader 和渲染管线由项目选择。

## 自动化 Unity 回归与 CI

[Effects 回归验收](docs/effects-regression.md)覆盖包级 Edit Mode 和 Windows D3D11 Player。运行前需准备可用的图形桌面。

- 从已审查的 Demo 仓库根目录，按[一次性 Windows runner 使用说明](https://github.com/gonglei007/GGFramework-Demo/blob/main/tools/ci/README.md#ci-触发与-runner-启动)运行 [Start-OneShotRunner.ps1](https://github.com/gonglei007/GGFramework-Demo/blob/main/tools/ci/Start-OneShotRunner.ps1)。先用 `-ShowPaths` 预览 SSD 工作目录和 UPM 缓存，再指定 `-Repository gonglei007/GGFramework-GGRendering` 和 `-Commit`（本次运行在目标仓库的完整提交 SHA）。每轮结束后自动注销 runner，不安装服务或上传 Unity 许可证。
- **CI 执行器**固定使用 [Demo `654ddfa`](https://github.com/gonglei007/GGFramework-Demo/tree/654ddfaef078c62dec98c21e9ee4e497e08e1ef9/tools/ci)。[本地复现与报告说明](https://github.com/gonglei007/GGFramework-Demo/blob/654ddfaef078c62dec98c21e9ee4e497e08e1ef9/tools/ci/README.md)与该版本对应。契约检查通过后，仍需核对目标提交的 Unity 作业及报告。
