# Module C（素材包 / material packs）独立审查 — C-R3

审查视角：性能、资源、测试。范围：`c8a4891b..af6b4f73` 的 `Core/Packaging`、`App/Infrastructure/Packages`、`App/UI/Packs`、`Game/Shared/Packages`、`MaterialAudioPreparation.cs`、`AssetBundle*`（生产 39 文件 / 测试 21 文件）。
只做静态审查，未运行 Unity / 未构建 / 未改仓库。

**结论：无 P0、无 P1。** 模块的正确性防线（路径校验、空间预留、大小预算、索引双代回滚、取消、并发修订）都是真的，测试也大多在断言不变量而不是"不抛异常"。问题集中在 **主线程上的整块重活**：导入时逐张完整解码 PNG、内置音符预览一次同步装载 64 个槽位、预览面板没有解码预算、每次点选都全量 JSON 往返 + 全页重建 + demo 重跑。这些都是"每次点击卡一下"到"低端机 OOM 闪退"的量级。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | P2 | 内置音符预览一次同步装载 64 个槽位，产出的 Sprite 不纳入释放列表 | `PackMedia.cs:112`、`PackPanels.cs:177` | 中 |
| 2 | P2 | 导入时在主线程逐帧完整解码每张 PNG（≤256 张，2048²→16 MB/张） | `MaterialPackStore.cs:450`、`MaterialPackTexture.cs:31` | 高 |
| 3 | P2 | 资源组预览没有解码预算，按 hash 缓存全尺寸纹理直到关闭面板 | `MaterialPackStore.cs:770`、`PackMedia.cs:94` | 高 |
| 4 | P2 | 解码预算只按类别检查，一个 live 最多 9×32 MB 纹理 + 2×32 MB 音频 | `MaterialPackResolver.cs:105`、`MaterialPackResolver.cs:176` | 中 |
| 5 | P2 | 每次保存/导入/卸载都做 3–5 次全量索引 JSON 往返 + 全页销毁重建 | `MaterialPackStore.cs:991`、`PackScreen.cs:332` | 中 |
| 6 | P2 | 改一个选项就整套重跑 demo 准备：重读、重哈希、重解码全部文件，跨次不缓存 | `MaterialAudioPreparation.cs:147`、`PackDemo.cs:130` | 中 |
| 7 | P3 | `SafeZipDestinationSpaceTests` 名不副实：只断言"非空/与 df 同量级"，Android 分支零覆盖 | `SafeZipDestinationSpaceTests.cs:10` | 高 |
| 8 | P3 | `Commit`/`Uninstall` 在主线程持锁写两份全量 JSON 并递归删除整个修订目录 | `MaterialPackStore.cs:963` | 高 |
| 9 | P3 | `MaterialPackStore.Shared` 的同步回退路径在主线程打开索引 | `PackScreen.cs:342`、`MaterialPackStore.cs:282` | 高 |
| 10 | P3 | 曲库缓存 v3→v4 升级在主线程逐包读源记录并立刻全量回写 | `SongLibraryCache.cs:316` | 高 |
| 11 | P3 | `CheckPath` 用 `string.IsNormalized()` 当路径校验：NFD 文件名被拒，且每个槽位每次 Resolve 都跑一遍 | `MaterialPackManifest.cs:412` | 中 |
| 12 | P3 | 索引/临时目录不变量无测试：staging 清理、孤儿回收、失败导入的 installed 残留 | `MaterialPackStoreTests.cs:99` | 高 |
| 13 | P3 | 包内字符串未统一按纯文本渲染：概览页副标题/Toast 会把 manifest 里的 `<>` 当富文本 | `PackOverviewPage.cs:186`、`PackScreen.cs:506` | 高 |

---

### [P2] 内置音符预览一次同步装载 64 个槽位，产出的 Sprite 不纳入释放列表

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackMedia.cs:112`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackPanels.cs:177`、`Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialNoteSlots.cs:13`
- **证据**：
  ```csharp
  // PackPanels.cs:180-188（OpenBuiltin，notes 分支，同帧 for 循环）
  foreach (string slot in slots) {
      Sprite sprite = null;
      try { sprite = PackMedia.LoadBuiltinNote(set, slot); } catch ... { }
      if (sprite == null) continue;
      Tile tile = AddTile(slot, null); tile.SetSprite(sprite);
  }
  // PackMedia.cs:112-121
  Sprite sprite = AssetBundleUtility.LoadAsset<Sprite>(bundle, name);
  ...
  Texture2D texture = AssetBundleUtility.LoadAsset<Texture2D>(bundle, name);
  return texture == null ? null : Sprite.Create(texture, new Rect(...), new Vector2(.5f,.5f), 100f);
  ```
- **触发**：资源包页 → 详情页（内置整合包）→ 选「音符皮肤」任一风格 → 点任意组的「预览」；或 `MaterialCategories.Slots("notes")` 全量预览。`MaterialNoteSlots.Build()` 生成 9 + 7 + 2×4×6 = **64** 个槽位，全部在 `OpenBuiltin` 的同一个 `foreach` 里同步执行。
- **影响**：单帧内 64 次 `AssetBundleUtility.LoadAsset`（`LoadFromResources` 本身对每个名字最多试 5 个 Resources 目录，再落到 AB 路径）→ 中端机上打开预览会卡住数百毫秒，且与「预览」按钮的点击反馈同帧。`Sprite.Create` 出来的 Sprite **没有**进入 `_previewSprites`（只有 `CreateSprite` 会登记，`PackMedia.cs:135-151`），所以 `Close()`→`ReleasePreview()`→`ClearItems()` 只销毁了 GameObject，Sprite 一直留到下一次 `Resources.UnloadUnusedAssets`；重复开关预览会反复重建并重复泄漏。
- **置信度**：中（取决于 `live/note/custom*` 这几个 bundle 在真机上是走 Resources 还是 AB；两条路径都是同步加载，结论不变）
- **建议**：把内置预览的结果按 (set, slot) 缓存成 Sprite（和 `_icons` 同寿命），并把这些 Sprite 登记到统一释放列表；装载本身分帧，或复用 `PreloadFromResourcesAsync` 的预热结果。
- **需实测**：是——低端机打开内置音符预览，测单帧耗时与重复开关后的 Sprite 数。

### [P2] 导入时在主线程逐帧完整解码每张 PNG（≤256 张，2048²→16 MB/张）

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:450`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackTexture.cs:31`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackArchive.cs:88`
- **证据**：
  ```csharp
  // MaterialPackStore.InspectAsync（await 之后仍在 Unity 主线程续体上）
  foreach (string path in Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories)) {
      if (!path.EndsWith(".png", ...)) continue;
      byte[] bytes = await Task.Run(() => File.ReadAllBytes(path), token);
      token.ThrowIfCancellationRequested();
      MaterialPackTexture.Release(MaterialPackTexture.Decode(bytes, Path.GetFileName(path)));
  }
  // MaterialPackTexture.Decode
  var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { ... };
  if (!texture.LoadImage(bytes, true) ...) throw ...
  ```
- **触发**：导入任何含多张 PNG 的资源包（上限 `MaterialPackArchive` 256 项 / 32 MB）。每个文件一次 `await Task.Run(ReadAllBytes)`，续体回到主线程后**完整解码**该 PNG 再立刻销毁。
- **影响**：`MAX_DIMENSION = 2048`（`MaterialComboSlots.cs:35`），所以每张最多 `new Texture2D` + `LoadImage` 到 2048² RGBA32 = **16 MB**；主线程每帧一张 → 200 张的包 ≈ 200 帧都在解码，`PackImportPanel` 的呼吸动画同时冻结。另外 `MaterialPackArchive.Inspect` 已经在 worker 上把每个文件 `ReadAllBytes` 并算过一次 SHA-256（`MaterialPackArchive.cs:97-98`），这里又读一遍，32 MB 包等于 64 MB IO + 两次哈希。
- **置信度**：高（`InspectAsync` 是 `async Task`，`await Task.Run` 的续体由 Unity 的 `SynchronizationContext` 派回主线程；`Texture2D.LoadImage` 本来也只能在主线程调用）
- **建议**：把解码验证放到每帧预算内（或仅校验 PNG 分块 CRC 而不建纹理）；同时把 `Inspect` 已读到的字节/哈希复用给解码，避免二次读盘。
- **需实测**：是——低端机导入一个约 100 张 PNG 的包，看导入期间的单帧耗时与 ANR 风险。

### [P2] 资源组预览没有解码预算，按 hash 缓存全尺寸纹理直到关闭面板

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:770`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackMedia.cs:94`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackMedia.cs:313`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackResolver.cs:176`
- **证据**：
  ```csharp
  // MaterialPackStore.DescribeGroup：只拼预览项，不调用 CheckTextureBudget
  preview.ProvidedSlots = slots.Count(group.Provides);
  ... preview.Items.Add(MaterialPreviewItem.FromSprite(slot, group.Sprites[slot], root));
  // PackMedia.LoadPreviewAsync：按 hash 缓存整张纹理，缓存活到 ReleasePreview
  load = DecodeAsync(item.Path, item.Media.Hash, item.File, CancellationToken.None).Preserve();
  _previewTextures[key] = load;
  ... if (!_loadedPreview.Contains(texture)) _loadedPreview.Add(texture);
  // PackMedia.DecodeAsync → MaterialPackTexture.Decode：全尺寸解码，不裁不缩
  ```
- **触发**：安装一个「一个组里每个槽位各用一张独立 2048² PNG」的资源包，打开该组的「预览」。live 路径会用 `CheckTextureBudget`（每类 32 MB）拒绝这样的选择，但预览路径完全不经过预算检查。
- **影响**：每张 2048² 解码为 16 MB，`_previewTextures` 以 hash 为键把它们**全部**留住直到 `Close()`；32 MB 的 ZIP 完全可以用高压缩比的 2048² 图凑出上百张 → 预览面板一开就是几百 MB 纹理，Android 上直接被系统 OOM kill（不是异常，是闪退）。同时 `Show()` 会为所有 item 同时发起 `LoadTile`，解码在随后的若干帧里排队打在主线程。
- **置信度**：高（预算函数只在 `ResolveSprites`/`ResolveBackground` 里调用，`DescribeGroup` 确实没调）
- **建议**：`DescribeGroup` 也跑一次 `CheckTextureBudget`（超预算就不给预览、提示重新导入）；预览侧再补一个自己的上限（比如合计 64 MB 就停止解码并显示"内容过多"），或按 tile 可见性懒解码。
- **需实测**：是——构造多图组，在真机上打开预览观察 `Texture2D` 内存曲线。

### [P2] 解码预算只按类别检查，一个 live 最多 9×32 MB 纹理 + 2×32 MB 音频

- **位置**：`Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialPackResolver.cs:105`、`Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialPackResolver.cs:176`、`Assets/Game/Runtime/OpenSekai/App/Playback/MaterialAudioPreparation.cs:72`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:917`
- **证据**：
  ```csharp
  public const int MAX_DECODED_BYTES = 32 * 1024 * 1024;
  private static void CheckTextureBudget(string category, IEnumerable<MaterialSpriteBinding> images) {
      long bytes = images.GroupBy(b => b.Media.Hash).Sum(g => (long)g.First().Media.Width * g.First().Media.Height * 4);
      if (bytes > MAX_DECODED_BYTES) throw new InvalidDataException($"{category} 纹理需要 ...");
  }
  // MaterialPackStore.Bind：9 个类别各自 Resolve 一次，各自独立受 32 MB 约束
  if (!Empty(configuration.Notes)) bindings.Notes = MaterialPackResolver.ResolveNotes(...);
  ... Combo / Judgment / HitFx / Lane / Hud / ResultFx / Background ...
  ```
- **触发**：任意一个九类全用资源包、且每类都接近 32 MB 解码纹理的配置（`MaterialPackConfigurationTests` 的 fixture 就能做到小规模版本），开局时 `Store.Capture()`。
- **影响**：纹理最高 9×32 MB = 288 MB（`Texture2D` 显存 + 可能的上传副本），音频 `Resolve` 再最多 32 MB PCM `float[]`，`LiveMaterialAudio` 为每段再建 `AudioClip` 又一份 32 MB。合计可到 ~350 MB，叠加 live 自身的图集/背景纹理，低内存 Android 机型开局 OOM。注释里写的是"each selected category also has a decoded budget"，实际没有全局预算。
- **置信度**：中（上限可达 vs. 实际能同时逼近 9 类上限的包会出现——需要作者意图确认是否接受整机预算）
- **建议**：在 `MaterialPackResolver.Validate` / `Bind` 里再加一条"九类合计"上限（例如 96 MB），并把 `MAX_DECODED_BYTES` 的语义写清楚是"每类"还是"整机"。
- **需实测**：是——用一个刻意压满预算的测试包，在 2–3 GB 机型上开局。

### [P2] 每次保存/导入/卸载都做 3–5 次全量索引 JSON 往返 + 全页销毁重建

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:991`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:706`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:963`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackScreen.cs:332`
- **证据**：
  ```csharp
  private static T Copy<T>(T value) => JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(value));
  public MaterialPackState List() { lock (_gate) return Copy(_state); }                  // 整包 JSON 往返
  public long SaveConfiguration(...) { var next = Copy(_state); ... CommitMix(configuration) }
  private long CommitMix(...) { var next = Copy(_state); ... }
  private long Commit(MaterialPackState next) {
      AtomicFile.WriteAllText(StatePath + ".bak", JsonConvert.SerializeObject(_state));
      AtomicFile.WriteAllText(StatePath, JsonConvert.SerializeObject(next)); ... }
  ```
  ```csharp
  // PackScreen.Save → Reload → 每个页面整体重建
  Store.SaveConfiguration(next, State.Revision); Reload(); ...
  public void Reload(...) { ... State = Store.List(); ... foreach (PackPage page in _pages.ToArray()) page.OnStateChanged(); }
  ```
- **触发**：在混搭里启/停一个资源组、拖动顺序、切换模式、卸载——每一次点击。
- **影响**：一次点击 = `SaveConfiguration` 的 `Copy` + `CommitMix` 的 `Copy` + `Commit` 的两次 `SerializeObject` + `Reload` 的 `List()`（又一次序列化+解析）+ 每页 `ClearRows`/`RebuildGroups` 销毁并重建几十个带 TMP 文本的 GameObject，全程在主线程且都在 `lock(_gate)` 内。索引大小与已装组的槽位数成正比（含每槽的 hash/file/rect），大包下每次点击的卡顿可达上百毫秒。`MaterialPackStoreTests` 里所有用例都在反复走这条路，但没有人测过它的耗时。
- **置信度**：中（结构性成本确定；具体毫秒数需实测）
- **建议**：`List()` 返回不可变快照而不是 JSON 深拷贝（或按 Revision 缓存一份）；`Commit` 复用 `CommitMix` 已经拷好的 `next`，只序列化一次；页面重建改成按 Revision 差分。
- **需实测**：是——装 2–3 个大包后连点混搭开关，测单次点击帧耗时。

### [P2] 改一个选项就整套重跑 demo 准备：重读、重哈希、重解码全部文件，跨次不缓存

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Playback/MaterialAudioPreparation.cs:147`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackDemo.cs:130`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackDemo.cs:85`
- **证据**：
  ```csharp
  // PrepareSpritesAsync：textures 字典是每次调用的局部变量，上一轮解码好的纹理不复用
  var textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
  foreach (var file in bindings.Where(x => x.Source != null).GroupBy(x => x.Path)) {
      byte[] bytes = await Task.Run(() => Read(file.Key, media), token);   // 重新读盘 + SHA-256
      texture = MaterialPackTexture.Decode(bytes, media.File);             // 重新解码
  ```
  ```csharp
  // PackDemo.Show：SameChoicesAs 挡住了"没变"，但只要有变化就整条 StartAsync 重跑
  _wanted = configuration.Copy(); _pending?.Cancel(); ... StartAsync(_wanted, cancellation).Forget();
  ```
- **触发**：在混搭页连点同一个类别的两个组、或用箭头反复调顺序（每次 `Screen.Save` → `Reload` → `RefreshDemo` → `Demo.Show`）。
- **影响**：每次变化都把该配置涉及的**所有**文件重读一遍、重算 SHA-256、重新解码（`ReadVerified` 每次全量 `ComputeHash`）。九类都来自资源包时，一次调整要重解接近整包 32 MB 纹理；连点 5 次就是 5 轮，且每轮都新建一套 `Texture2D`（旧的由 `LiveDemoController` 销毁，内存峰值翻倍）。`SETTLE_MILLISECONDS = 280` 只压住了 280 ms 内的抖动，之后仍然整轮重来。
- **置信度**：中（成本确定；`280 ms` 的合并窗口能吃掉多少连点取决于手速）
- **建议**：在 `MaterialAudioPreparation` 之外按 `(hash)` 缓存已校验的字节 / 已解码纹理（demo 复用、live 退出时按引用计数释放），或按类别做增量准备。
- **需实测**：是——用九类全资源的包，在详情/混搭页连点选项，看卡顿与内存锯齿。

### [P3] `SafeZipDestinationSpaceTests` 名不副实：只断言"非空/与 df 同量级"，Android 分支零覆盖

- **位置**：`Assets/Tests/EditMode/Packages/SafeZipDestinationSpaceTests.cs:10`、`Assets/Tests/EditMode/Packages/SafeZipDestinationSpaceTests.cs:48`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/SafeZipExtractor.cs:21`
- **证据**：
  ```csharp
  #if UNITY_EDITOR_LINUX
      [Test] public void MissingDestinationReportsUnknownFreeSpace() { ... Is.Null }              // 只测 statvfs 失败返回 null
      [Test] public void SeparateMountUsesItsOwnAvailableSpace() { ... Is.InRange(df ± 1024) }     // 只和 df 对齐量级
  #endif
  [Test] public void StagingDirectoryOnTheCurrentFilesystemReportsAvailableBytes() {
      Assert.That(available, Is.Not.Null); Assert.That(available.Value, Is.GreaterThanOrEqualTo(0L)); }
  ```
- **触发**：在 Windows/macOS 上跑这套用例（本项目日常开发环境），或任何 CI 不是 Linux 的时候。
- **影响**：文件名承诺的"目标盘 vs 根挂载"不变量只在 Linux 上被测；**唯一的发行平台 Android 走的是 `UnityEngine.AndroidJavaObject("android.os.StatFs", ...)` 分支，没有任何测试**（编译期就被排除了）。文件里也完全没有断言"空间不足时拒绝解压"——那条不变量实际由 `ServerChartImportTests.InsufficientSpaceRejectsBeforeWritingArchiveContents`（`ServerChartImportTests.cs:312-321`，通过注入 `availableBytes` 绕过真实查询）覆盖。所以真正的探测逻辑（StatFs/statvfs 取值是否正确）在真机上仍无回归网。
- **置信度**：高（读文件即可确认）
- **建议**：把 Android 的 StatFs 探测抽成可注入的接口，在 EditMode 用假实现断言"取的是目标目录所在文件系统的可用字节"；把文件重命名为 `SafeZipFreeSpaceProbeTests`，避免"空间"被误解为"空间不足拒绝"。
- **需实测**：否（静态可判定）；但 Android 真机上的 StatFs 值正确性建议手测一次。

### [P3] `Commit`/`Uninstall` 在主线程持锁写两份全量 JSON 并递归删除整个修订目录

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:963`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:976`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:737`
- **证据**：
  ```csharp
  private long Commit(MaterialPackState next) {
      next.Revision++;
      Directory.CreateDirectory(_root);
      AtomicFile.WriteAllText(StatePath + ".bak", JsonConvert.SerializeObject(_state));
      AtomicFile.WriteAllText(StatePath, JsonConvert.SerializeObject(next));
      var previous = _state; _state = next; CollectOrphans(previous, next); return next.Revision; }
  private void CollectOrphans(MaterialPackState previous, MaterialPackState next) {
      ... foreach (string pack in Directory.GetDirectories(installed))
              foreach (string version in Directory.GetDirectories(pack))
                  if (!keep.Contains(version)) Directory.Delete(version, true); }
  ```
- **触发**：卸载一个修订（`Uninstall` → `Remove` → `Commit`），或任何一次保存后确实存在孤儿目录时。
- **影响**：`Directory.Delete(version, true)` 是同步递归删除，最多 256 个文件 / 32 MB，在 `lock(_gate)` 里、在 UI 点击的那一帧执行；同一次调用还要做两次全量索引序列化 + 原子写。卸载"确认"按钮因此可能停顿数百毫秒（慢速 eMMC 上更明显），期间资源包页无法响应任何其他写入。
- **置信度**：高（代码路径确定；耗时需实测）
- **建议**：把 `CollectOrphans` 与索引原子写移到 `Task.Run`（或至少把目录删除排队到下一次进入页面时），UI 只等内存态更新。
- **需实测**：是——真机卸载一个满额（~30 MB / 200+ 文件）的包，测点击到 Toast 的延迟。

### [P3] `MaterialPackStore.Shared` 的同步回退路径在主线程打开索引

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackScreen.cs:342`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:266`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:297`
- **证据**：
  ```csharp
  // PackScreen.Reload：read 为 null 时同步开 store
  Store ??= MaterialPackStore.Shared;
  State = Store.List();
  // MaterialPackStore.Shared → OpenShared(...) → new MaterialPackStore(root, ...)
  // 构造函数里：读两次 state.json / .bak + 9 次 Resolver.Resolve + 删 staging + CollectOrphans
  ```
- **触发**：`PrepareSelectedEntry` 的预读没有在进入页面之前完成（`_entryRead` 为 null 或未完成时走 `SetPresented` 的 `read == null` 分支），或首次读取失败后用户点「重试」/再次进入。
- **影响**：正常情况下 `OpenSharedAsync` 已经把这段工作放到 worker 线程（注释也写明了），但回退路径会在主线程重做同样的活：两次全量索引读取与校验、九个类别各 `Resolve` 一遍（每个槽位还会跑 `MaterialPackManifest.CheckPath`），再扫描并删除 `installed/**` 下的孤儿目录。首次命中时是一次可见的进场卡顿。
- **置信度**：高（`Shared` 是同步属性，`Reload` 在主线程调用）
- **建议**：回退路径也改成 `await` 一次 `OpenSharedAsync`（或在进入页面前无条件预热），避免主线程上有第二条同步分支。
- **需实测**：否。

### [P3] 曲库缓存 v3→v4 升级在主线程逐包读源记录并立刻全量回写

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/SongLibraryCache.cs:316`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/SongLibraryCache.cs:184`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/SongPackageSource.cs:75`
- **证据**：
  ```csharp
  // ReadSnapshot（v3 → v4 升级路径）
  upgraded = snapshot.version == 3;
  foreach (Record record in snapshot.packages) {
      ... upgraded ? SongPackageSource.Read(entry) : record.Source()   // 逐包 FileInfo + JObject.Parse 最多 2 个文件
  }
  // EnsureLoaded
  if (snapshot != null) { _packages = snapshot; _sorted = null; if (upgraded) Save(); return; }  // 立刻全量回写
  ```
- **触发**：从 `c8a4891b` 之前的版本升级上来（快照版本 3）后第一次打开曲库。
- **影响**：`SongPackageSource.Read` 对每个包都要 `FileInfo` + `File.ReadAllText` + `JObject.Parse`（最多 `web-source.json` 与 Sonolus 记录两个），全部在主线程；随后 `Save()` 再把整份快照（含每个包的完整 manifest）序列化写盘。包多时（上百个）表现为升级后首次进曲库的一次长停顿。
- **置信度**：高（`ReadSnapshot` 由 `EnsureLoaded` 同步调用，`EnsureLoaded` 由 `Items()` 同步触发）
- **建议**：把 v3 的源记录补写改成后台任务（`Save()` 也可以延后/合并），或让 `SongPackageSource.Read` 只在 item 真正被打开时才解析。
- **需实测**：是——用一个 v3 快照 + 100 个包的量级测首次进入曲库的耗时。

### [P3] `CheckPath` 用 `string.IsNormalized()` 当路径校验：NFD 文件名被拒，且每个槽位每次 Resolve 都跑一遍

- **位置**：`Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialPackManifest.cs:412`、`Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialPackResolver.cs:214`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:374`
- **证据**：
  ```csharp
  internal static void CheckPath(string path) {
      if (string.IsNullOrEmpty(path) || path.Length > 512 || !path.IsNormalized() ||
          path.Any(c => c < 32 || "\\:\"*?<>|".Contains(c)))
          throw new InvalidDataException("无效的资源包路径 " + path);
  ```
- **触发**：ZIP 里的文件名是 Unicode NFD（macOS 的 `zip`/归档工具默认按 NFD 写盘，含浊音假名如「が」、带重音字母——"が" 会被存成 "か" + U+3099）。导入直接失败，报"无效的资源包路径"，玩家看不出是编码规范化的问题。
- **影响**：功能性的合法输入被拒；同时 `CheckPath` 在索引读取和**每一次** `ResolveSlots` 的每个命中槽位上都会被调用（`MaterialPackResolver.cs:214`），而 `Resolve` 每次保存会被 `Validate` + `List` + 页面刷新触发多次 → 数百次 `IsNormalized()` 的全串扫描（Unicode 规范化检查本身是 O(n) 且会分配）。这属于第 5 条每次点击卡顿的一部分。
- **置信度**：中（`IsNormalized()` 是否是有意要求"路径必须是 NFC"无法从代码判断；如果是有意的，缺的是一条面向作者的可读错误信息）
- **建议**：改成 `path.Normalize(NormalizationForm.FormC) == path` 并给出可读原因，或在导入时把 NFD 名字统一转成 NFC 再校验；把路径合法性判定结果随索引缓存，不要在每次 Resolve 重算。
- **需实测**：否（可构造 NFD 名字的 ZIP 直接验证）。

### [P3] 索引/临时目录不变量无测试：staging 清理、孤儿回收、失败导入的 installed 残留

- **位置**：`Assets/Tests/EditMode/App/MaterialPackStoreTests.cs:99`、`Assets/Tests/EditMode/App/MaterialPackStoreTests.cs:155`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:446`
- **证据**：
  ```csharp
  // 唯一的失败路径断言只到索引与摘要：
  catch (InvalidDataException) { }
  Assert.That(_store.List().Revision, Is.EqualTo(1));
  Assert.That(_store.List().Installed.Single().Digest, Is.EqualTo(a.Digest));
  ```
- **触发**：读测试即可。
- **影响**：以下三个不变量**没有**任何用例断言，而它们都是"卡住就不能自愈"的那类：
  1. 导入失败 / 取消 / 重复导入后 `_root/staging/**` 被清空（`InspectAsync` 的 `finally`，`MaterialPackStore.cs:478`）——只有构造函数里的 `Directory.Delete(staging)` 兜底，且没有测试触发它；
  2. 失败导入没有在 `_root/installed/<packId>/<digest>` 留下没人索引的目录（`Directory.Move` 在 `Commit` 之前发生，`MaterialPackStore.cs:470`）；
  3. `Commit`/构造函数里的 `CollectOrphans` 会删掉不在 `previous ∪ next` 里的修订目录，并**保留**两者的并集（`MaterialPackStore.cs:976-989`）——这既是内存泄漏的口子也是数据丢失的口子，测试里没有一条用例检查过 `installed/` 的实际目录集合。
  `MaterialPackStoreTests` 的临时目录清理（`TearDown` 里 `Directory.Delete(_root, true)`）是干净的，这点没问题。
- **置信度**：高（通读两个测试文件确认无相关断言）
- **建议**：补三个用例：失败/取消导入后 `staging` 空且 `installed` 目录集合不变；重复导入不产生第二份文件；卸载后 `installed/<packId>` 下只剩未卸载的修订。
- **需实测**：否。

### [P3] 包内字符串未统一按纯文本渲染：概览页副标题/Toast 会把 manifest 里的 `<>` 当富文本

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackOverviewPage.cs:186`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackScreen.cs:506`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackDetailPage.cs:54`
- **证据**：
  ```csharp
  // PackOverviewPage.Refresh：ActiveName → PresetName → pack.Preset?.Name（manifest 自由文本），拼进默认 richText=true 的 TMP
  _subtitle.text = (preset ? "当前：预设「" + Screen.ActiveName + "」" : "当前：混搭") + ...;
  // PackDetailPage 对同类字符串做了防护，说明作者知道这件事：
  _title.richText = false; _subtitle.richText = false;
  ```
- **触发**：`pack.json` 的 `extensions["opensekai.preset"].name` 或 `opensekai.metadata.displayName` 里含 `<`（例如 `<size=200>`、`<color=...>`）。`MaterialPackManifest.Required` 只要求非空白字符串，不限制字符。
- **影响**：概览页副标题被富文本标记改写（字被放大/变色，极端情况下 TMP 解析失败后整段不显示）；`ShowToast("已安装资源包「" + name + "」")`（`PackScreen.cs:506`、`599-601`）同理。`PackWidgets.UserLabel` 已经统一关掉了 `richText`，说明约定是"包内容一律纯文本"，但这两条拼接路径漏了。
- **置信度**：高（`_subtitle` 由 `ServerWidgets.TopBar` 生成，未关 richText；`PackDetailPage.cs:54-55` 是同一现象的对照）
- **建议**：概览页副标题也 `richText = false`，或所有包内容拼进 UI 前统一做一次 `<` → `＜` 的转义。
- **需实测**：否。

---

## 覆盖与未读

**通读（全文精读）**：
- `Infrastructure/Packages`：`MaterialPackStore.cs`(993)、`MaterialPackArchive.cs`、`MaterialPackTexture.cs`、`SafeZipExtractor.cs`、`ChartRankCache.cs`、`ChartRankLookup.cs`、`SongLibraryCache.cs`、`SongPackageSource.cs`
- `Core/Packaging`：`MaterialPackConfiguration.cs`、`MaterialPackManifest.cs`、`MaterialPackResolver.cs`、`MaterialPackAudio.cs`、`MaterialComboSlots.cs`、`MaterialBackgroundScene.cs`、`MaterialEffectLayer.cs`、`MaterialNoteSlots.cs`
- `App/UI/Packs`：`PackScreen.cs`、`PackOverviewPage.cs`、`PackDetailPage.cs`、`PackPanels.cs`、`PackCategoryPage.cs`、`PackDemo.cs`、`PackDemoView.cs`、`PackMedia.cs`、`PackWidgets.cs`、`MaterialSlotCatalog.cs`、`PackImport.cs`
- `App/Playback/MaterialAudioPreparation.cs`
- `Game/Assets`：`AssetBundleUtility.cs`（全文）、`AssetBundleLoader.cs`（仅 diff 段）
- `Game/Shared/Packages/SongPackageStorage.cs`（diff 段）
- 测试：`SafeZipDestinationSpaceTests.cs`、`MaterialPackStoreTests.cs`（全文）、`MaterialPackConfigurationTests.cs`（前 130 行）、`ServerChartImportTests.cs:290-370`、`MaterialPackBackgroundTests.cs:1-100`

**只按需查证 / 未逐行读**：
- `MaterialHudSlots.cs`、`MaterialHitFxSlots.cs`、`MaterialJudgmentSlots.cs`、`MaterialLaneSlots.cs`、`MaterialResultFxSlots.cs` —— 只读了槽位常量与被 `MaterialSpriteSlot.IsValid` 引用的判定，没有逐条核对槽位集合的完整性（那是槽位注册表正确性问题，不是本视角的重点）。
- `ChartRankLookup` 的网络分支（`PreviewHashAsync` 的 32 MB 下载 + 哈希）只核对了线程边界，没有审 URL 白名单逻辑。
- 19 个 PlayMode/EditMode 素材包测试里，除了上面列的 5 个，其余（`MaterialPackCombo/HitFx/Hud/Judgment/Lane/Playback/ResultFxTests`、`Achievement/DanChallenge/Medal/PlayerProfileStore/RankingHistory/CommunityRanks` 等）**未读**——它们属于其他模块的既有覆盖，本报告对"测试质量"的判断只基于前 5 个文件。
- `CommunityRanks.cs`、`SongPackageItem.cs`、`SongPackageManager.cs` 只看了 diff 摘要，没有全文精读。
- 未审 Unity 场景/asset/prefab（本模块几乎全代码构建 UI）；未审 `.asmdef` 边界（新代码都在既有程序集内，`MaterialAudioPreparation` 在 App 层、`Core/Packaging` 在 Core 层，未发现反向引用）。

**明确查过但没发现问题的点**（列出来避免重复劳动）：
- 没有"每帧重建"：`PackScreen.Update()` 只调 `Media.Tick()`（便宜），列表/详情/预览的重建都由 `OnShown`/`OnStateChanged` 触发，不是每帧。
- 没有"每项材质实例化"：`App/UI/Packs` 下没有任何 `new Material(...)` 或 `Instantiate`；`CategoryGlyph`/`PackIconView` 用的形状 Sprite 全部走 `LibraryShapes` 的静态缓存。
- 纹理释放闭环是完整的：`LiveSpriteSkin.Dispose` 销毁 `_textures` 里的每个纹理（`LiveSpriteSkin.cs:46-53`），`LiveDemoController.OnExit` → `FreeLiveBootData.ReleaseMaterialAudio()` 会把 8 个 skin + `LiveMaterialAudio`（含 `store.Release`）都释放；`PlayService` 在 `transitionAccepted == false` 的失败路径上也逐个 Dispose（`PlayService.cs:249-266`），所以 `_sessions` 不会因开局失败卡住。
- `PackDemo` 的分帧是真实的：`UniTask.Delay(280)` 合并抖动 + `LiveDemoController.CreateAsync` 里 `Awaitable.NextFrameAsync` 逐帧走 view setup / OnLoad / new LiveLogic / SetupSteps，并把 `AsyncInstantiateOperation.SetIntegrationTimeMS(2f)` 收窄，这一块设计是好的（问题只在第 6 条的"重跑不缓存"）。
- zip 侧的安全不变量确实有测试：路径穿越（5 个 TestCase）、符号链接、文件数上限、声明大小上限、空间不足拒绝、进度回调，都在 `ServerChartImportTests` 里，并且断言了"写盘前拒绝"（`Directory.GetFiles(stage)` 为空）。
- 索引回滚有测试：`MaterialPackStoreTests.CaptureBlocksWritesUntilReleaseAndBackupRestoresCompleteState` 真的把 `state.json` 写坏再从 `.bak` 恢复，并断言了内容。

**剩余风险**：
1. 我无法量化主线程成本（第 2/5/6/8 条），需要真机 profiler；这几条如果实测下来是 200 ms+ 级，其中至少两条应升级为 P1（导入与保存是高频玩家路径）。
2. 第 3 条（预览无预算）是唯一可能造成"闪退"的项；因为它依赖构造特定资源包，按指南归 P2，但发布前建议按 P1 的严格度修。
3. Android 侧 `StatFs` 探测、以及 `Audible` 打开时 `SoundManager.Instance` 为 null 的路径（`PackMedia.cs:213`，NRE 不在 `IsMediaFailure` 的过滤里）我只做了静态判断，没有验证运行时是否可达，故未列为发现。
