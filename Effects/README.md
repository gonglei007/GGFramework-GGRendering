# GGRendering Effects

包名为 `com.gonglei.ggframework.ggrendering.effects`。当前开发和回归使用 Unity **6000.7.0f1**，并通过 Demo 的 Windows x64 Player 验证集成。包声明的最低 Unity 版本为 **6000.3**。

## 安装

在项目的 `Packages/manifest.json` 中固定包版本。Core 也应在项目中显式声明 Git 依赖，以便 Unity 能解析 Effects 声明的版本。

```json
{
  "dependencies": {
    "com.gonglei.ggframework.core": "https://github.com/gonglei007/GGFramework-Core.git#v0.4.0-preview.3",
    "com.gonglei.ggframework.ggrendering.effects": "https://github.com/gonglei007/GGFramework-GGRendering.git?path=/Effects#v0.1.0-preview.1"
  }
}
```

## 使用

在要随场景销毁的对象上添加 `EffectPlayer`。传入异步加载器，加载器返回 Prefab 和可释放的资源引用。

```csharp
var player = gameObject.AddComponent<EffectPlayer>();
player.Initialize(LoadPrefabLeaseAsync, maxIdlePerPrefab: 4);
var playback = await player.PlayAsync("hit", impactPoint, Quaternion.identity, duration: 1.5f);
playback.Stop();
```

- 在 Unity 主线程初始化、调用和完成资源加载。Prefab 可以包含多层 ParticleSystem，建议关闭 Prefab 的 Play On Awake。播放时实例会移到指定位置，停止时清除粒子并归还实例。
- 同一播放器中，同一个键只触发一次并发加载。池保留 Prefab 租约，播放结束或调用 `Stop()` 会归还实例。调用旧句柄的 `Stop()` 不会停止后续复用。时长从实例启动时起按不受 Time.timeScale 影响的时间计算。
- `Clear()` 可以清空当前场景中的实例及租约，场景销毁也会触发清理。已发起的异步读取可能继续完成，迟到的租约会直接释放。调用者的 CancellationToken 在加载完成、实例创建前再次检查，多个请求可以共用该次读取。
- 资源提供方应对加载失败完成任务并释放任何已获取的引用。GGResource Groups 可通过 `Listen(..., retain: true)` 持有引用，等异步读取成功后将监听句柄传入 `EffectPrefabLease`。可看 Demo 的命中特效页，示例使用本地 Resources 作为 Groups 的读取后端。
- 在 Unity Test Runner 执行 Edit Mode 用例时，在宿主的 `testables` 添加包名。测试覆盖并发加载、实例复用、溢出销毁、旧句柄、加载失败重试、取消及迟到租约。

## 开发版视觉效果（0.1.0-preview.2）

| 类型 | 组件 | 用法 |
| --- | --- | --- |
| 2D Sprite 特效 | `SpritePulse` | 放在 Prefab 的 SpriteRenderer 上，激活时放大和淡出，归池时还原缩放与颜色。可和粒子 Prefab 共用 `EffectPlayer`。 |
| 摄像机 | `CameraEffects` | 挂在专用的摄像机子节点上。用 `Shake(强度, 时长)` 和 `PunchZoom(比例, 时长)`，可同时播放。适用于正交和透视摄像机；结束或停止时恢复局部位置和镜头参数。 |
| 全屏覆盖层 | `ScreenEffects` | 用 `Flash`、`VignettePulse` 和 `FadePulse` 实现闪光、暗角和淡色转场。同一组件以最新调用为准，`Stop()` 清除覆盖层。 |

这些组件使用不受 `Time.timeScale` 影响的时间，适合停顿帧和暂停菜单。摄像机组件在动效期间管理其子节点的局部位置和镜头数值，跟随逻辑可管理父节点。全屏效果以默认显示器为目标，覆盖场景和界面。开发版可通过 Unity Package Manager 从检出的 `Effects/package.json` 本地加载。
