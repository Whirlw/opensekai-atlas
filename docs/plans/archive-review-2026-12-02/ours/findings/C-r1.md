# 模块 C（素材包 / material packs）独立审查 — C-R1

范围：`c8a4891b..af6b4f73`，`Core/Packaging`、`App/Infrastructure/Packages`、`App/UI/Packs`、`Game/Shared/Packages`、`App/Playback/MaterialAudioPreparation.cs`、`Game/Assets/AssetBundle*`。
视角：运行时正确性与状态机（安装/升级/卸载、zip 安全、半批写入、取消与重入、并发、AB 引用计数、包与内置优先级、busy 残留、演示分帧可重入）。

> 说明：本模块的实现质量明显高于本轮其他区域——路径穿越、摘要校验、原子写入、异常预算、取消与重入大多有明确守卫，并且 `MaterialPackStoreTests` 覆盖了失败不发布、取消不改索引、busy 拒写、备份回滚等关键路径。以下只列能在源码里定位到具体行的问题。**我最初怀疑的若干条（见「已排查但排除」）在回到源码后不成立，未写入。**

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | P2 | 新增 `CommunityRanks` 直连 `Resources.Load` 未进白名单，结构门禁必然失败 | `Infrastructure/Packages/CommunityRanks.cs:84` | 高 |
| 2 | P2 | 新增的 AB 预载 / 内置音符预览只加引用计数、从不释放（放大了已知的 AB 引用计数缺陷） | `OpenSekai.Game/Assets/AssetBundleUtility.cs:106`、`App/UI/Packs/PackMedia.cs:117` | 高 |
| 3 | P2 | 演示的 RenderTexture 在旧 demo 仍在渲染时被释放并重建 | `App/UI/Packs/PackDemo.cs:158`、`:196-209` | 中 |
| 4 | P2 | 演示取消存在窗口：`CreateAsync` 返回后不再检查 token，已停止的演示仍会被挂上 | `App/UI/Packs/PackDemo.cs:163-166`、`:106-117` | 中 |
| 5 | P2 | 导入校验在主线程逐张解码 PNG、每文件一次线程往返，且没有任何进度 | `Infrastructure/Packages/MaterialPackStore.cs:450-456` | 中高 |
| 6 | P3 | 离开资源包页后导入继续跑，完成提示与自动打开的页面都落在隐藏页上 | `App/UI/Packs/PackScreen.cs:119-134`、`:599-602` | 高 |
| 7 | P3 | 选档器的 `_picking` 没有失败回调路径，回调丢失即永久 busy | `App/UI/Packs/PackScreen.cs:566-578`、`PackImport.cs:27-35` | 低 |
| 8 | P3 | `PlayHistoryPath` 变成会抛异常的属性，而两个 catch 块内又二次求值 | `Game/Shared/Packages/SongPackageStorage.cs:22-37`、`App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:90` | 中 |
| 9 | P3 | 槽位注册表以 `HashSet` 暴露枚举顺序，预览卡片顺序每次启动可能不同 | `Core/Packaging/MaterialHitFxSlots.cs:46`、`MaterialResultFxSlots.cs:18`、`MaterialHudSlots.cs:66` | 高 |
| 10 | P3 | 纹理预算按类别分别计，跨类别复用的同一 PNG 会被解码两份，实际峰值可超预算 | `App/Playback/MaterialAudioPreparation.cs:150-171`、`Core/Packaging/MaterialPackResolver.cs:176` | 中 |
| 11 | P3 | `PopToRoot` 无调用者，注释承诺的「页面回退到概览」由另一条路径实现 | `App/UI/Packs/PackScreen.cs:284-303` | 高 |

没有 P0/P1：未找到主路径崩溃、数据丢失或正常玩家路径上必然错误的证据。模块结论见文末。

---

### [P2] 新增 `CommunityRanks` 直连 `Resources.Load` 未进白名单，结构门禁必然失败

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/CommunityRanks.cs:84`；`Tools/verify-structure.ps1:272-286`（allowlist）、`:292`（匹配规则）
- **证据**：
  ```csharp
  // CommunityRanks.cs:84
  private static Dictionary<string, Entry> Entries => _entries ??= Parse(Resources.Load<TextAsset>(RESOURCE)?.text);
  ```
  ```powershell
  # verify-structure.ps1:292（对 Assets/Game 下所有 .cs 无条件扫描）
  if (Select-String -LiteralPath $file.FullName -Pattern 'Resources\.Load(All|Async)?(<|\()' -Quiet) {
      $resourcesOffenders.Add($relative)
  }
  ```
- **触发**：跑 `pwsh -File Tools/verify-structure.ps1 -CheckAssemblies`（CI `structure.yml` 的一致命令）。该文件是本轮新增（+88 行），而本次提交只改了 `verify-structure.ps1` 的锚点正则（`Tools/verify-structure.ps1` 的 diff 仅 1 行，第 116 行），白名单未加 `CommunityRanks.cs`。
- **影响**：结构门禁必然报 `Direct Resources.Load in a file that is not on the allowlist`，CI 红；`Resources.Load` 路径也绕开了 `ResourceCatalog` 的单点约定。
- **置信度**：高（规则与文件都已实际比对；仓库里其余 12 个直连文件全部在白名单内）。
- **建议**：把 `Resources/Ranked/community-ranked.json` 收进 `ResourceCatalog` 的类型化条目；确需保留动态路径则同步补 allowlist 理由。
- **需实测**：否（静态可判定）。

### [P2] 新增的 AB 预载 / 内置音符预览只加引用计数、从不释放（放大了已知的 AB 引用计数缺陷）

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Assets/AssetBundleUtility.cs:106`（`OpenForPreload`）、`:138`（`LoadAsset` 默认 `disposeAssetBundle: false`）；`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackMedia.cs:117`、`:119-120`
- **证据**：
  ```csharp
  // AssetBundleUtility.cs:96-109
  private static AssetBundleLoader OpenForPreload(string bundleName) {
      ...
      AssetBundleLoader loader = LoadAssetBundle(bundleName);   // 106: 每次 +1
      return loader != null && ... ? loader : null;              // loader 被丢弃，无对应释放
  }
  // AssetBundleUtility.cs:265-273 → AssetManager.LoadAssetBundle
  // AssetManager.cs:153-157  已缓存时 SafeIncrementReferenceCountOf(bundleName);   → +1
  // AssetManager.cs:473      bool shouldUnload = force || SafeDecrementReferenceCountOf(assetName);  ← 计到 0 才卸载
  ```
  ```csharp
  // PackMedia.cs:112-121（每次「内置音符皮肤」预览、每个槽位调一次）
  Sprite sprite = AssetBundleUtility.LoadAsset<Sprite>(bundle, name);        // 117  +1
  Texture2D texture = AssetBundleUtility.LoadAsset<Texture2D>(bundle, name); // 119  再 +1
  return texture == null ? null : Sprite.Create(texture, ...);               // 120  新建的 Sprite 不入 _previewSprites，永不销毁
  ```
- **触发**：真机（非编辑器）上进入资源包页 → 预览「内置音符皮肤 样式 1/2」（16 个槽位，每槽 1–2 次 `LoadAsset`）；以及每次开局/演示调用 `Background2DView.WarmDefaultBackgroundAsync`、`LiveHitEffectSkin` 的 `PreloadAssetsAsync`（`AssetBundleUtility.cs:89`）。编辑器走 `AssetDatabase`，不触发。
- **影响**：这些 bundle 的引用计数单调增长、永远回不到 0，live 结束时的 `DisposeImmediate` 不再能卸载它们——音符皮肤/打击特效/默认背景的资源从第一次预览起被整包常驻到进程结束；每次打开内置预览还会多泄漏 16 个 `Sprite`。低端机上属于「打开过资源包页面就少一截可用内存」。
- **置信度**：高（引用计数的加减点都已按源码核对）。影响大小取决于包体量，需真机内存抓一次。
- **建议**：`OpenForPreload` 与 `LoadAsset` 的调用点成对释放（预载用「借」语义，或返回可释放句柄）；`LoadBuiltinNote` 返回的 `Sprite` 挂到 `_previewSprites` 由 `ReleasePreview` 回收。
- **需实测**：是——Android 真机，反复打开/关闭内置音符预览 10 次，看 `AssetManager.GetAssetBundleReferenceCount`（`AssetManager.cs:221`）与 Profiler 内存曲线是否单调上行。
- **备注**：`docs/plans/code-review-2026-11-20-final.md` 已列「AB 依赖引用计数」，本条不是重复报告，而是**本次新增的调用点让它进一步扩大**（known-regression）。

### [P2] 演示的 RenderTexture 在旧 demo 仍在渲染时被释放并重建

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackDemo.cs:158`（`EnsureTexture()` 的调用点）、`:196-209`（`EnsureTexture`）、`:165`（旧 demo 才被销毁）
- **证据**：
  ```csharp
  // PackDemo.cs:151-166
  using (FrameSpans.Measure("demo.boot")) {
      ...
      boot = CreateBoot(settings, score, PackDemoChart.TITLE, material);
      material = null;
      EnsureTexture();          // 158：可能 Release+Destroy 掉 _current 正在渲染的 _texture
  }
  ...
  LiveDemoController next = await LiveDemoController.CreateAsync(_parent, _stagePosition, owned, _texture, token);
  if (_current != null) UnityEngine.Object.Destroy(_current.gameObject);   // 165：旧 demo 到这里才死
  ```
  ```csharp
  // PackDemo.cs:200-208
  if (_texture != null && _texture.width == width && _texture.height == height) return;
  if (_texture != null) { _texture.Release(); UnityEngine.Object.Destroy(_texture); }
  _texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { ... };
  ```
- **触发**：演示正在播放时屏幕尺寸/宽高比变化（`ProjectSettings` 里 `defaultScreenOrientation: 3` 自动旋转、两种横屏都允许；或 Android 分屏/多窗口改变可用尺寸），随后 `Show()` 因选择变化或页面重进再次准备演示。`EnsureTexture` 在 `_current` 还活着、且 `BaseCamera.targetTexture` 仍指向旧 RT 的时候把旧 RT 销毁，新旧 demo 交接之间还隔着 `CreateAsync` 的数个帧间隔。
- **影响**：旧 demo 的相机继续往已销毁的 RenderTexture 渲染数帧 → Unity 每帧报 RT 错误、画面黑一帧；个别设备上渲染线程访问已释放 RT 可能直接崩。玩家侧表现为旋转屏幕后演示黑屏/闪断。
- **置信度**：中（顺序与调用点确定；不确定的是真机上 `Screen.width/height` 在横屏间旋转时是否真的变化，以及分屏是否在发行版可用）。
- **建议**：`EnsureTexture` 只在没有活动 demo 时重建，或先把旧 demo 卸下、等新 RT 就绪再销毁旧 RT。
- **需实测**：是——真机在演示播放中旋转 180°（以及尝试分屏），观察 Logcat 是否出现 RenderTexture 报错。

### [P2] 演示取消存在窗口：`CreateAsync` 返回后不再检查 token，已停止的演示仍会被挂上

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackDemo.cs:163-166`；`App/UI/Packs/PackDemo.cs:106-117`（`Stop`）
- **证据**：
  ```csharp
  // PackDemo.cs:163-166
  LiveDemoController next = await LiveDemoController.CreateAsync(_parent, _stagePosition, owned, _texture, token);
  next.Audible = _audible;
  if (_current != null) UnityEngine.Object.Destroy(_current.gameObject);
  _current = next;                       // ← 此后不再看 token / _pending
  ```
  ```csharp
  // PackDemo.cs:106-117
  internal void Stop() {
      _pending?.Cancel();
      _pending = null;
      _wanted = null;
      IsLoading = false;
      if (_current != null) { Destroy(_current.gameObject); _current = null; }
  }
  ```
- **触发**：`Stop()`（离开资源包页 `SetPresented(false)`、`PlayExit`、`Push`/`Pop`）或下一次 `Show()` 恰好落在 `LiveDemoController.CreateAsync` 最后一个 `await` 之后、`_current = next` 之前的那一帧。`CreateAsync` 的收尾段（`LiveDemoController.cs:272-276` 的 `RouteCameras(); StartRound();`）与返回路径都不检查 token，所以已取消的准备仍会成功返回一个活着的 demo。
- **影响**：页面已停止/已隐藏，却挂上一个 `LiveDemoController`：它继续每帧向 RT 渲染、`LiveDemoController.Current` 静态位仍指向它（`LiveDemoController.cs:282`），`SoundManager.PlayLiveCue`（`SoundManager.cs:317-318`）在 `Audible == false` 时会对所有 live cue 直接返回 0——只要这个残留 demo 还 `Current`，任何经 `PlayLiveCue` 的音效都会被静音。页面重进后 `Show`/`Stop` 才会把它收掉。
- **置信度**：中（窗口只有一帧，但代码路径确定；没有实测复现）。
- **建议**：`CreateAsync` 返回后先 `token.ThrowIfCancellationRequested()`，并把 `next` 在 `finally` 里 `Destroy` 掉；或把「挂载」与「取消」串行化（比较 `_pending` 是否仍是本次 CTS）。
- **需实测**：是——连续快速切换分类/返回（每次变化都在 280ms 窗口内再触发一次），看是否出现隐藏页仍持续耗帧的 demo。

### [P2] 导入校验在主线程逐张解码 PNG、每文件一次线程往返，且没有任何进度

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:450-456`
- **证据**：
  ```csharp
  foreach (string path in Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories)) {
      if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
      byte[] bytes = await Task.Run(() => File.ReadAllBytes(path), token);   // 每个文件一次往返
      token.ThrowIfCancellationRequested();
      MaterialPackTexture.Release(MaterialPackTexture.Decode(bytes, Path.GetFileName(path)));  // 解码在主线程
  }
  ```
- **触发**：导入一个 PNG 较多的包（上限 256 项，`MaterialPackArchive.cs:24`）。`await Task.Run(...)` 的续体回到 Unity 的同步上下文，等于每张图等一帧；`Decode` 的 `Texture2D.LoadImage`/上传也在主线程。
- **影响**：`PackImportPanel` 在此期间只有「正在读取 ZIP…」的呼吸文字（`PackPanels.cs:34-35`），没有任何进度；256 项的包意味着数秒内页面完全无响应、取消按钮要等下一帧续体才被处理。玩家感知为「导入卡死」。
- **置信度**：中高（每文件一次 `await` 与主线程解码都能从代码确证；具体耗时需真机量）。
- **建议**：把字节读取与 `Dimensions` 头部校验并到一次批量 worker，只对最终要用的图解码；或直接复用 `MaterialPackArchive.Inspect` 已算好的 `Dimensions`，导入阶段不必解码全部 PNG；面板加进度回调。
- **需实测**：是——用一个 200+ PNG 的包在低端 Android 上导入，量主线程最长帧与总时长。

### [P3] 离开资源包页后导入继续跑，完成提示与自动打开的页面都落在隐藏页上

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackScreen.cs:119-134`（`SetPresented(false)` 未取消导入）、`:589-602`（成功分支）
- **证据**：
  ```csharp
  // PackScreen.cs:119-134：隐藏时取消了 _backfill，但没有取消 _importCancel，也没有隐藏 _importPanel
  if (!presented) {
      _settings?.Hide(); Preview.Close(); Media.Stop(); _toast.Hide(); _backfill?.Cancel();
      Top?.OnHidden(); Demo.Stop();
  }
  ```
  ```csharp
  // PackScreen.cs:594-602
  Reload();
  UiSound.Play(UiCue.Success);
  ...
  if (installed != null && Top is PackOverviewPage) OpenPack(installed);   // 在隐藏页上 Push 详情页
  ```
- **触发**：导入大包期间按返回/切到别的首页板块，导入在后台继续；`RunImport` 的 `this == null` 守卫只防对象销毁，不防「未展示」。
- **影响**：成功提示 `ShowToast`（2.8s，`PackPanels` 之外）在页隐藏时就开始计时，玩家回来时早已过期，看不到「已安装」；同时详情页被 push 到隐藏的页栈上并在隐藏状态执行 `OnShown`/`Refresh`。属于状态机上的跨页副作用，代价是中等的困惑（装了包但没得到反馈）。
- **置信度**：高（路径与生命周期都能从代码确认）。
- **建议**：`SetPresented(false)` 时取消 `_importCancel`（或至少在展示时才弹提示/自动跳页）。
- **需实测**：否。

### [P3] 选档器的 `_picking` 没有失败回调路径，回调丢失即永久 busy

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackScreen.cs:566-578`、`PackImport.cs:27-35`
- **证据**：
  ```csharp
  // PackScreen.cs:566-578
  _picking = true;
  UiSound.Play(UiCue.Open);
  PackImport.PickZip(path => { if (this == null) return; _picking = false; ... });
  ```
  ```csharp
  // PackImport.cs:27-35（Android 分支没有 onError，也没有回调超时）
  if (NativeFilePicker.IsFilePickerBusy()) { onPicked(null); return; }
  NativeFilePicker.PickFile(path => onPicked(...), "application/zip", ...);
  ```
- **触发**：`NativeFilePicker.PickFile` 在 Android 上没有回调（系统 picker Activity 被回收、授权失败、插件异常）——注意仓库里曲包导入刻意走的是自研 `AndroidDocumentPicker`（`LibraryImport.cs:32-33`、`:54-70`，还带 `onError` 与临时文件清理），只有素材包这条路径直接依赖第三方插件。
- **影响**：`IsImporting` 永久为真（`PackScreen.cs:72`）→ 之后所有写入都被 `CanWrite()` 挡掉并提示「正在导入资源包，请稍候」，且再也无法再次导入，只能重启 App。
- **置信度**：低——缺 `com.yasirkula.nativefilepicker` 的插件源码（UPM 从 GitHub 拉，不在仓库）与真机异常路径证据；也无法确认回调是否在取消时必被调用。
- **建议**：给 `PickZip` 加 `onError`（照 `LibraryImport` 的写法），并在 `onPicked` 之外提供超时/`OnApplicationFocus` 兜底清 `_picking`。
- **需实测**：是——真机调起 picker 后按 Home 杀掉 picker、再返回；观察是否卡在「正在导入」。

### [P3] `PlayHistoryPath` 变成会抛异常的属性，而两个 catch 块内又二次求值

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Packages/SongPackageStorage.cs:22-37`；`Assets/Game/Runtime/OpenSekai/App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:86-90`、`:101-105`
- **证据**：
  ```csharp
  // SongPackageStorage.cs:22-37
  public static string PlayHistoryPath => Path.Combine(ActivePlayerDirectory(RootDirectory), PLAY_HISTORY_FILE_NAME);
  public static string ActivePlayerDirectory(string root) {
      ...
      if (!Guid.TryParseExact(generation, "N", out _)) throw new InvalidDataException("Invalid player archive identifier.");
      ...
      if (!File.Exists(Path.Combine(directory, PLAY_HISTORY_FILE_NAME))) throw new InvalidDataException("Active player archive is missing.");
      return directory;
  }
  ```
  ```csharp
  // CustomMusicScorePlayHistoryStorage.cs:86-90
  try { return Cache.Load(CustomMusicScoreStorage.PlayHistoryPath); }
  catch (Exception exception) {
      Debug.LogWarningFormat("... path:{0} ...", CustomMusicScoreStorage.PlayHistoryPath, exception.Message);  // ← 再抛一次
  ```
- **触发**：`PlayerArchives/active` 指针存在但内容非法、或它指向的存档目录缺少 `play_history.json`（恢复/删除中途被打断、玩家手动清理文件）。此时 path 属性本身抛 `InvalidDataException`。
- **影响**：`LoadSummaries`/`ReloadSummaries` 的 catch 在拼日志时第二次求值同一个属性，异常从 catch 内逸出——`HomeScreen.cs:1609-1620` 有兜底所以首页降级为空；但 `PlayerProfileStore` 构造函数（`PlayerProfileStore.cs:103`）同样会抛，而 `PlayService.StartAsync` 是在开局的 `catch (InvalidDataException)` 里把它当「开局失败」的（`PlayService.cs:188`、`:232-235`），玩家会看到英文原文 `Active player archive is missing.` 并且**完全无法开局**。
- **置信度**：中（异常链与调用点已核对；触发需要存档目录处于半损坏状态，未实测构造）。
- **建议**：catch 里改用已捕获的局部变量/常量文案；把 `ActivePlayerDirectory` 的失败降级到「回退根目录 + 警告」而不是抛，或让 `PlayService` 不把历史路径故障算作开局失败。
- **需实测**：是——手工造一个指向空目录的 `PlayerArchives/active`，确认开局的表现。

### [P3] 槽位注册表以 `HashSet` 暴露枚举顺序，预览卡片顺序每次启动可能不同

- **位置**：`Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialHitFxSlots.cs:46-54`、`MaterialResultFxSlots.cs:18-37`、`MaterialHudSlots.cs:66-73`、`MaterialComboSlots.cs:9-15`
- **证据**：
  ```csharp
  private static readonly HashSet<string> _slots = new(_templates.Values.Concat(new[] { ... }), StringComparer.Ordinal);
  public static IEnumerable<string> Slots => _slots;
  ```
  ```csharp
  // MaterialPackResolver.cs:199-200：解析顺序直接取注册表枚举顺序
  foreach (string slot in slots) { ... bindings.Add(binding); }
  ```
- **触发**：任何依赖顺序的消费方——`PackPreviewPanel.Show` 按 `preview.Items` 顺序建卡片（`PackPanels.cs:276-281`）、`PackDetailPage`/`MaterialPackResolver.Describe` 文档里承诺的「registry order」。
- **影响**：`.NET` 的字符串哈希按进程随机化，`HashSet<string>` 的枚举顺序不保证跨启动稳定，所以「打击特效 / 结算特效 / HUD」的槽位预览卡片顺序每次启动都可能变；截图与人工比对因此不稳定，玩家也会觉得列表顺序随机。
- **置信度**：高（注册表类型与消费点都已确认；`MaterialPackAudio`/`MaterialComboSlots` 的注释还宣称按固定顺序列出）。
- **建议**：注册表改用有序集合（`List`/`SortedDictionary` 或显式的 `OrderBy`），或让消费方显式排序。
- **需实测**：否（但如要确认，连续启动两次对比卡片顺序即可）。

### [P3] 纹理预算按类别分别计，跨类别复用的同一 PNG 会被解码两份，实际峰值可超预算

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Playback/MaterialAudioPreparation.cs:147-171`；`Core/Packaging/MaterialPackResolver.cs:167-181`
- **证据**：
  ```csharp
  // MaterialAudioPreparation.cs:147-152：每个类别调用各自一份 dictionary
  private static async Task PrepareSpritesAsync(IReadOnlyList<MaterialSpriteBinding> bindings, LiveSpriteSkin skin, ...) {
      var textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
      foreach (var file in bindings.Where(x => x.Source != null).GroupBy(x => x.Path)) { ... texture = MaterialPackTexture.Decode(bytes, media.File); ... }
  ```
  ```csharp
  // MaterialPackResolver.cs:176-181：预算按单类别 group by hash 汇总
  private static void CheckTextureBudget(string category, IEnumerable<MaterialSpriteBinding> images) {
      long bytes = images.GroupBy(b => b.Media.Hash).Sum(g => (long)...Width * ...Height * 4);
      if (bytes > MAX_DECODED_BYTES) throw new InvalidDataException(...);
  ```
- **触发**：一个包在「判定文字」和「音符皮肤」里指向同一个 PNG（`manifest` 不禁止跨类别共用文件），或同一类别内两个槽位复用同一文件但被 `PrepareAsync` 的两个阶段分别处理。
- **影响**：预算检查是单类别 32MB（`MaterialPackResolver.MAX_DECODED_BYTES`），但实际显存峰值是各阶段之和；一个精心构造或只是复用素材的包可以在「每类都不超预算」的前提下让解码纹理总量达到 2 倍以上，低端机 OOM 风险。
- **置信度**：中（解码边界按类别划分是确定的；是否被真实包利用取决于作者习惯）。
- **建议**：把纹理缓存提升到 `MaterialAudioPreparation` 实例级（按 hash 去重 + 计数），预算也按整次准备汇总。
- **需实测**：是——用一个跨类别复用大图（如 2048×2048）的包在低端机开一局，看峰值纹理内存。

### [P3] `PopToRoot` 无调用者，注释承诺的「页面回退到概览」由另一条路径实现

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackScreen.cs:284-303`
- **证据**：
  ```csharp
  /// <summary>Drops pages above the overview at once, for a pack that is gone.</summary>
  internal void PopToRoot() { while (_pages.Count > 1) { ... page.Dispose(); } ... }
  ```
  （全仓库 grep 只有定义，无调用；实际行为由 `PackDetailPage.Refresh` 的 `if (Screen.Top == this) Screen.Pop();`（`PackDetailPage.cs:180-186`）实现，且只弹一层。）
- **触发**：卸载当前详情页正在展示的修订，而**它上面还压着别的页面**时（例如从详情页进到分类页再卸载——当前 UI 里这条路径不可达，因为分类页没有卸载入口）。
- **影响**：死代码 + 注释与实现不符：若将来在更深的页面里加入卸载入口，`PackDetailPage.OnStateChanged` 里的 `Pop()` 只在 `Top == this` 时生效，卸载后详情页会静默留在栈里，需要再按一次返回才消失。
- **置信度**：高（无调用者可由 grep 确认；行为差异是阅读代码得出的）。
- **建议**：删除 `PopToRoot`，或让它成为卸载后的统一收尾（先 `PopToRoot` 再 `Reload`）。
- **需实测**：否。

---

## 已排查但排除（避免假阳性，供父会话合并时去重）

- **zip-slip / 路径穿越**：`MaterialPackManifest.CheckPath`（`:412-420`）拒绝 `..`（走 `part.EndsWith(".")`）、反斜杠、`:`、控制字符、空段、保留设备名、非规范化路径；`SafeZipExtractor.Extract`（`:87-93`）另有 `GetFullPath` + `StartsWith(root)` 与符号链接检查；`MaterialPackArchive.Unpack` 还查了大小写冲突与重复项。未发现绕过。
- **半批写入 / 回滚**：`Commit`（`MaterialPackStore.cs:963-974`）先写 `.bak`（旧态）再原子写主文件；构造器按 `.bak`→主文件的顺序回退；`CollectOrphans` 保留前后两代的媒体。失败路径正确。
- **索引任意损坏**：所有类别选择为 null 的情形都被 `MaterialPackResolver.ResolveSlots`（`:188-189`）转成 `InvalidDataException`，而 `PackScreen.Reload` 的过滤器覆盖 `InvalidDataException`，所以「state.json 被塞 null」不会炸穿 UI。
- **并发导入 / 重入**：`_gate` + `CheckWritable` 在任务内二次检查；导入失败/取消不会发布；`stage` 在 `finally` 清理；`Directory.Move` 后索引未写入的孤儿会被下一次 `Commit` 收走。
- **busy 会话计数**：`Capture()`/`Release()` 由 `LiveMaterialAudio.Dispose`→`_release` 恰好一次触发（`LiveMaterialAudio.cs:55-63` 置空 `_release`），`PlayService` 在未交接时 `finally` 里 `material?.Audio.Dispose()`，未发现泄漏或双减。
- **演示分帧可重入**：`PackDemo.Show` 的「同配置不重启」与 `_pending == cancellation` 守卫、`PackPreviewPanel.LoadTile` 的 `_pending`/`_load` 取消判定、`PackDetailPage.LoadIcon` 的 `_pack == pack` 守卫，都正确。
- **音效 cue 名对得上**：`MaterialPackAudio._cues` 的 22 个名字与 `LiveSoundDefine`（`LiveSoundDefine.cs:39-66`）逐一对齐，`SoundManager.PlayLiveCue`（`SoundManager.cs:315-325`）优先走 `LiveMaterialAudio.TryPlay` 再回落到 ACB；`Bind` 以 `(cue, loop)` 为键，trace 的 loop+one-shot 两条不会互相覆盖。
- **演示所有权**：`PackDemo` 把 `boot` 交给 `LiveDemoController.CreateAsync`（`LiveDemoController.cs:91-131`），失败时 `Destroy` 触发 `OnExit` → `ReleaseMaterialAudio`（`FreeLiveBootData.cs:67-87`）释放全部皮肤与音频，未发现失败路径泄漏。
- **预设→混搭的初始化**：`SetMode`（`:631-648`）在首次切混搭且混搭未被动过时以当前预设为起点；`SaveCategory`/`CommitMix` 会直接置 `Mode = MIX` 而不再初始化，但我核对了所有调用链——预设模式下没有可达的 `CommitMix` 入口（分类网格在预设模式下隐藏、无预设包的详情页只在混搭下列出、模式切换只能从概览卡片发起），所以「编辑单个类别会丢掉其余类别的预设」当前不可触发，未成条。

## 覆盖与未读

**逐行读完（生产代码）**：`Core/Packaging/` 全部 13 个文件（Manifest、Configuration、Resolver、Audio、BackgroundScene、ComboSlots、HitFxSlots、HudSlots、EffectLayer、ResultFxSlots）；`Infrastructure/Packages/` 的 MaterialPackStore、MaterialPackArchive、MaterialPackTexture、SafeZipExtractor、SongPackageSource、CommunityRanks、ChartRankCache、ChartRankLookup；`App/UI/Packs/` 全部 11 个文件（PackScreen、PackImport、PackPanels、PackDetailPage、PackOverviewPage、PackDemo、PackDemoView、PackMedia、PackCategoryPage、PackWidgets、MaterialSlotCatalog）；`App/Playback/MaterialAudioPreparation.cs`；`Game/Assets/AssetBundleLoader.cs`、`AssetBundleUtility.cs`。

**只按 diff 读 / 略读**：`SongPackageManager.cs`、`SongLibraryCache.cs`、`SongPackageItem.cs`、`SongPackageStorage.cs`（只看改动段与相关调用点）、`ChartRankLookup.cs`（读完，作为 C 模块的排名查询，未发现与素材包交互的问题，未成条）、`MaterialJudgmentSlots.cs`/`MaterialLaneSlots.cs`/`MaterialNoteSlots.cs`（16–30 行的纯槽位注册表，扫过）。

**为判断上下文而读、不属于本模块**：`PlayService.cs`（素材准备与会话生命周期）、`SoundManager.cs` 的相关段、`AssetManager.cs` 的引用计数段、`LiveDemoController.cs`、`LiveMaterialAudio.cs`、`FreeLiveBootData.cs`、`LiveSoundDefine.cs`、`HomeScreen.cs`/`PlayerProfileStore.cs` 的调用点、`Tools/verify-structure.ps1` 的白名单段。

**测试文件**：只读了 `Assets/Tests/EditMode/App/MaterialPackStoreTests.cs` 的用例名与断言（覆盖失败不发布、取消不改索引、busy 拒写、备份回滚、预算计数），其余 20 个测试（PlayMode 的 8 个皮肤测试、ConfigurationTests 等）未读——因此本报告不评价「新行为是否被真实断言」。

**剩余风险（我认为最值得下一轮补的）**：
1. 演示/预览这条长链（分帧准备 → RT 交换 → 资源释放）在真机旋转、快速连点、低内存三种压力下的行为，静态审查只能确认存在窗口，无法判定实际频率。
2. Android 选档插件（`NativeFilePicker`）是唯一没读到源码的依赖，`_picking` 卡死那条只能定为低置信。
3. `PairInRange`/`IsValid` 这一族数值校验的边界（我抽查了 4 处，未逐条验证上限语义是否与皮肤消费方一致），属于「越界不崩但显示错」的潜在来源，需要对着 `Live*Skin` 的消费代码再看一遍。
4. 我没有读 PlayMode 皮肤测试，所以「新皮肤接线是否真被验证」这一维度是空白。
