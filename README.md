# GGRendering

GGFramework 的渲染与场景特效模块。UPM 预览包 **GGRendering Effects** 提供粒子与 2D Sprite 播放、摄像机动效、全屏覆盖层，以及 Core 实例复用和场景卸载清理。

- [Effects 安装和 API](Effects/README.md)
- [Effects 回归验收](docs/effects-regression.md)
- [Effects 0.1.0-preview.2 发布说明](CHANGELOG.md#010-preview2)
- [GGFramework Core](https://github.com/gonglei007/GGFramework-Core)
- [GGResource](https://github.com/gonglei007/GGFramework-GGResource)
- [GGFramework Demo](https://github.com/gonglei007/GGFramework-Demo)

包负责特效实例的生命周期。项目可通过 GGResource 组织和加载 Prefab，通过资源租约把缓存引用交给 Effects，具体材质、Shader 和渲染管线由项目选择。
