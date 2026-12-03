# AssetBundle 与清单

> 目的：说明运行时资源（音符、打击特效、音效、shader、菜单音）怎么打、怎么列清单、怎么被加载。
> 适用读者：开发者（改资源、改打包、排查「资源加载不到」）。
> 前置条件：读过 [模块划分](modules.md)。
> 最后更新：2026-12-03

## 概述

打包使用白名单与显式 `AssetBundleBuild[]`。0.3.0 发布包包含 10 个 bundle，产物落在
`Assets/StreamingAssets/data`，清单是 JSON（`AssetBundleInfo.bytes`），运行时由 `AssetBundleManager` 读清单并按需加载。

## 核心内容

### 白名单与实际产物

`Assets/Game/Editor/OpenSekaiAssetBundleBuildPipeline.cs` 的 `_lightweightBundleWhitelist`（音符皮肤 `live/note/custom01`、`custom02` 已改放 `Assets/Game/Resources/note`，不再是 bundle）：

| bundle | 内容 |
| --- | --- |
| `effect_asset/live/tap_effect/0`、`/1` | 两套打击特效 |
| `effect_asset/live/result/default` | 结算特效 |
| `live/2dmode/background/default` | 2D 背景 |
| `shader/live`、`shader/particles`、`shader/sandbox` | shader 变体 |
| `sound/menu/menu_common` | 仍在白名单中，0.3.0 清单无对应条目 |

两套音符皮肤 prefab 位于 `Assets/Game/Resources/live/note/`。内置判定和演出音 WAV 由 `Assets/StreamingAssets/sound/manifest.csv` 注册，其中打击音使用 `live/tap_se/live_se_key`。

重构前是 `AssetDatabase.GetAllAssetBundleNames()` 全量打包（473 个带标签资源 / 15 个 bundle 名）。
现在按白名单组 `AssetBundleBuild[]` 传给 `BuildPipeline.BuildAssetBundles` ——
**只过滤名字数组不会限制实际打包内容，必须传 `AssetBundleBuild[]`**。

### 清单：`AssetBundleInfo.bytes`

- 位置：`Assets/StreamingAssets/data/AssetBundleInfo.bytes`
- 类型：`Assets/Game/Runtime/OpenSekai.Game/Assets/AssetBundleInfo.cs`（`version` + `Dictionary<string, AssetBundleElement> bundles`），
  元素类型 `AssetBundleElement`（`bundleName` / `cacheFileName` / `hash` / `crc` / `fileSize` / `dependencies` / `paths` / …）
- 序列化：`OpenSekai.Game/Platform/CP/BinarySerializer.cs`，2026-11-02 起是 **Newtonsoft JSON**（此前是 MessagePack），大小 53,874 → 55,150 B
- 字段名与旧 MessagePack 的 key 完全一致，因此 JSON 直接沿用字段名，不需要 `[JsonProperty]`

### 产物与打包位置

```text
Assets/StreamingAssets/data/
  AssetBundleInfo.bytes
  <bundle 文件的 hash 目录>/*
```

0.3.0 发布 APK 的 `assets/data/` 有 10 个 bundle 和一份清单。核对其他构建时，比较清单与实际 bundle 文件。

### 运行时加载

代码在 `Assets/Game/Runtime/OpenSekai.Game/Assets/`，真机上的调用链：

1. `AssetBundleUtility.LoadAsset` / `PreloadAssetsAsync` 是唯一入口。音符资源（`live/note/custom*`）在所有平台都从 `Resources` 读；其余 bundle 在编辑器里经 AssetDatabase 从源文件读，只有在真机上才打开 bundle。
2. `AssetManager`（单例 MonoBehaviour）先打开清单 `dependencies` 里的依赖包，再打开本包，并给每个包计引用数。真机上每次 `LoadAsset` 加一次引用，`UnloadAssetBundle` 减一次；最后一个引用释放时，包和它持有的依赖一起关闭。
3. `AssetBundleLoader` 代表一个已打开的包：缓存读过的资源，并把调用方传的短名（`FlickNote`、`longNoteLine.png`）解析成包内的完整路径。
4. `AssetBundleManager` 读清单，按 `bundleName` 找 `AssetBundleElement`，用 `AssetBundle.LoadFromFile` 打开文件。安卓的 StreamingAssets 在 APK 里（`jar:` 路径），所以启动时 `PackagedBundleStartup` 先调 `PrepareStreamingAssetsAsync`，把 bundle 拷到 `temporaryCachePath`。

编辑器和测试都不会创建 `AssetManager`（`AssetBundleLifetimeTests` 自己建一个），所以第 2–4 步在编辑器里看着像没人用，其实是真机加载打击特效、结算动画、2D 背景和 shader 的唯一路径。改这几个类要出安卓包，在真机上验这几样。

## 示例

重新打包（编辑器菜单）：

```text
OpenSekai / AssetBundles / Build Asset Bundles And Info
```

注意菜单名是 `AssetBundles`（连写），写成 `Asset Bundles` 会提示菜单项不存在。

核对产物：

```powershell
(Get-ChildItem Assets/StreamingAssets/data -Recurse -File | Measure-Object).Count   # 0.3.0 发布包为 42，之后以当次发布包为准
Get-Content Assets/StreamingAssets/data/AssetBundleInfo.bytes -TotalCount 1          # 以 {"version":"<当前 bundleVersion>" 开头
```

## 常见问题与故障排查

- **APK 里没有 `assets/data`**：出包前没跑打包菜单，`StreamingAssets/data` 是空的。
- **清单是旧的**：跑一次上面的菜单；清单不会随代码编译自动更新。
- **加载到旧资源**：清掉 `Library/Bee/Android/Prj/IL2CPP/Gradle` 后重出包，Unity 会复用旧 APK（见
  [Android 构建](../operations/android-build.md) 的坑 3）。
- **改了字段名后读不出来**：清单字段名属于对外契约，见 [ADR-0005](../decisions/0005-no-legacy-compat.md)。

## 相关文档

- [ADR-0002 清单改 JSON](../decisions/0002-json-ab-catalog.md)
- [Android 构建](../operations/android-build.md)
- [曲包与谱面数据](chart-package.md)
