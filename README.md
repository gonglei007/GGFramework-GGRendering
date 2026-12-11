# GGRendering

GGFramework 的渲染与场景特效模块。首个 UPM 预览包 **GGRendering Effects** 提供异步获取 ParticleSystem Prefab、播放与停止、Core 对象池复用和场景卸载清理。

- [Effects 安装和 API](Effects/README.md)
- [开发版的 2D、摄像机和全屏特效](Effects/README.md#开发版视觉效果010-preview2)
- [GGFramework Core](https://github.com/gonglei007/GGFramework-Core)
- [GGResource](https://github.com/gonglei007/GGFramework-GGResource)
- [GGFramework Demo](https://github.com/gonglei007/GGFramework-Demo)

包负责特效实例的生命周期。项目可通过 GGResource 组织和加载 Prefab，通过资源租约把缓存引用交给 Effects，具体材质、Shader 和渲染管线由项目选择。
