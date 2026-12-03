# 模块 C 交叉复核（C-R1 → peer）

基线 `c8a4891b..af6b4f73`（HEAD `af6b4f73`）。对象：`.review/peer/C.md` 抽出的 12 条模块 C 条目。
我方报告：`.review/findings/C-r1.md`（P0 0 / P1 0 / P2 5 / P3 6，共 11 条）。
peer 原文只有第一条带编号（`I7`），其余为无序列表，本文按出现顺序编号 `peer#1..peer#12`。

判定口径：「已覆盖」= 我方报告里有同一根因、同一位置的条目（给出标题）；「未覆盖」= 我方报告没有，需回源码复核。

## 汇总表

| peer id | 判定 | 对应我方条目 / 复核结论 |
| --- | --- | --- |
| peer#1（I7）预览卡把内存耗尽 | 未覆盖 | **确认**（`PackPanels.cs:277-281`、`PackMedia.cs:94-109`、`MaterialPackStore.cs:770-797`，预算只在 `Resolve` 侧生效） |
| peer#2 导入逐张全尺寸解码、持续长帧 | 已覆盖 | [P2] 导入校验在主线程逐张解码 PNG、每文件一次线程往返，且没有任何进度 |
| peer#3 包图标原尺寸主线程解码、同帧连解多张 | 未覆盖 | **确认**（`PackMedia.cs:53-74`、`:313-319`、`MaterialPackStore.cs:823-827`；「同一帧」为可能而非必然） |
| peer#4 保存/切模式/卸载主线程同步（JSON 往返 + 两次原子写 + 递归删目录） | 未覆盖 | **确认**（`MaterialPackStore.cs:963-989`、`:991`、`:706-714`） |
| peer#5 ZIP 256 项上限在中央目录物化后才查、OOM 不在捕获内 | 未覆盖 | **确认**（`MaterialPackArchive.cs:21-24`、`PackScreen.cs:604`；「几百 MB」为上界估算，实测约 1–2×10⁸ B 量级） |
| peer#6 卸载重新校验预算 → 后备组顶上超预算导致卸载被拒，确认框无提示 | 未覆盖 | **确认**（`MaterialPackStore.cs:729-739`、`PackPanels.cs:525-574`；额外发现：预设模式下也校验未被使用的混搭） |
| peer#7 卸载后旧版本目录要等下一次写入才删 | 未覆盖 | **确认**（`MaterialPackStore.cs:756`、`:972`、`:976-989`） |
| peer#8 主索引与 `.bak` 双损坏时无恢复入口、导入被封死 | 未覆盖 | **确认**（`MaterialPackStore.cs:300-312`、`:284`、`PackScreen.cs:549-557`；全仓库无重置入口） |
| peer#9 内置音符预览遇到 Texture2D 时每次新建 Sprite 且不销毁 | 已覆盖（部分） | [P2] 新增的 AB 预载 / 内置音符预览只加引用计数、从不释放；peer 只覆盖 Sprite 一半，引用计数一半未覆盖 → 见「我方独有」附注 |
| peer#10 `PlayHistoryPath` 可能抛异常且 catch 内二次求值 | 已覆盖 | [P3] `PlayHistoryPath` 变成会抛异常的属性，而两个 catch 块内又二次求值 |
| peer#11 曲库扫描与 v3→v4 升级在主线程为每个曲包解析整份源文件 | 未覆盖 | **确认**（`SongLibraryCache.cs:184-193`、`:316`、`:229`、`SongPackageSource.cs:55-89`、`SongPackageManager.cs:68-73`） |
| peer#12 `CommunityRanks.cs:84` 直连 `Resources.Load` 白名单 | 已覆盖 | [P2] 新增 `CommunityRanks` 直连 `Resources.Load` 未进白名单，结构门禁必然失败 |

统计：覆盖 4 条；未覆盖 8 条；未覆盖中 确认 8 / 部分确认 0 / 证伪 0 / 无法静态确认 0。

---

## 未覆盖条目的逐条复核

### peer#1（I7）预览卡把内存耗尽 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackPanels.cs:277-281`；`App/UI/Packs/PackMedia.cs:94-109`、`:154-169`；`Infrastructure/Packages/MaterialPackStore.cs:770-797`
- **证据**：
  ```csharp
  // PackPanels.cs:276-281 —— 一次性为组内每个槽位发起解码，不做可见性裁剪、不做预算
  ShowGrid();
  foreach (MaterialPreviewItem item in items) {
      Tile tile = AddTile(item.Slot, item);
      if (item.Kind is MaterialPreviewKind.Image or MaterialPreviewKind.Sequence) LoadTile(tile, item).Forget();
  }
  ```
  ```csharp
  // PackMedia.cs:98-101 —— 按 hash 缓存整个 PNG 的全尺寸解码结果，直到 ReleasePreview
  if (!_previewTextures.TryGetValue(key, out UniTask<Texture2D> load)) {
      load = DecodeAsync(item.Path, item.Media.Hash, item.File, CancellationToken.None).Preserve();
      _previewTextures[key] = load; }
  ```
  ```csharp
  // MaterialPackStore.cs:778-794 —— DescribeGroup 列出组内全部槽位，不检查 MaterialPackResolver.MAX_DECODED_BYTES
  var slots = MaterialCategories.Slots(group.Category).ToArray();
  ... foreach (string slot in slots.Where(group.Sprites.ContainsKey)) preview.Items.Add(...);
  ```
- **触发**：导入一个 32 MB 以内、256 项以内、每个 PNG 都是高压缩率 2048×2048 的包（`MaterialPackArchive.cs:15-16` 单文件 8 MB / 合计 32 MB，`MaterialSpriteSlot.MAX_DIMENSION = 2048`，单张解码 2048²×4 ≈ 16.8 MB）；打开该包的详情页，点任一组的「预览」/「试听」以外的预览入口（`PackDetailPage.AddGroupRow` 的 Preview 按钮 → `Preview.OpenGroup`）。256 张 → 理论上限 ≈ 4.3 GB，单组槽位上限约 100（HUD 注册表）→ 单次预览已到 GB 级。32 MB 预算只在 `MaterialPackResolver` 的 `Resolve*`/`Validate` 路径生效，`DescribeGroup` 与 `LoadPreviewAsync` 都不经过它。
- **影响**：低内存设备 OOM 闪退（不是「慢」，是进程被杀）。导入 32 MB 的包对玩家没有可见成本，因此这是低成本高收益的攻击面。
- **补充**：`LoadTile` 的 `_pending` 只在全部完成后才把失败数写进 `_coverage`，OOM 之前页面已无响应；`ReleasePreview` 是唯一回收点，卡片不关就一直占着。
- **建议**：预览侧也套用一档解码预算（并把预算提到整次预览而非单类别），只为滚动可见的 tile 解码；导入时按组统计解码后大小。

### peer#3 包图标原尺寸主线程解码、进页时同帧连解多张 — 确认（「同一帧」为可能）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackMedia.cs:53-74`、`:313-319`；`Infrastructure/Packages/MaterialPackStore.cs:823-827`；消费点 `App/UI/Packs/PackOverviewPage.cs:241-262`
- **证据**：
  ```csharp
  // PackMedia.cs:313-319 —— 全尺寸解码在主线程的续体里执行
  byte[] bytes = await Task.Run(() => MaterialPackArchive.ReadVerified(path, hash), token);
  token.ThrowIfCancellationRequested();
  return MaterialPackTexture.Decode(bytes, name);
  ```
  ```csharp
  // PackMedia.cs:65-74 —— 解码结果进 _icons，只有 Dispose 才释放（页面整个生命周期）
  if (_icons.TryGetValue(key, out cached) && cached != null) { MaterialPackTexture.Release(texture); return cached; }
  Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), ...);
  _icons[key] = sprite;
  ```
  ```csharp
  // PackOverviewPage.cs:241-262 —— 重建列表时对每个包同步发起 LoadIcon，续体可能在同一帧批量执行
  foreach (InstalledMaterialPack pack in state.Installed.Where(p => p.Preset != null)) { ... LoadIcon(row.Icon, pack).Forget(); }
  ```
- **触发**：安装 N 个各带 2048×2048 图标的包（图标尺寸上限同样是 `MAX_DIMENSION`，`MaterialPackConfiguration.cs:239-240` 只校验哈希与尺寸范围），进入资源包页并停留在预设模式；`RebuildBundles` 一次为全部整合包发起图标加载。
- **影响**：每个不同图标 hash 常驻 16.8 MB 直到离开页面（`PackScreen.OnDestroy` → `Media.Dispose`）；若若干 `Decode` 落在同一帧，单帧可达数十 MB 的上传与数十毫秒卡顿。
- **置信度**：解码尺寸、主线程、生命周期三点可从源码确证（高）；「同一帧连解多张」取决于 Unity 同步上下文如何批量执行 `Task.Run` 续体，属「可能」，不能说必然。
- **建议**：图标按显示尺寸 `Texture2D.Recycle`/`LoadImage` 后缩放，或直接存 128 px 缩略图；加载改为逐帧排队。

### peer#4 保存/切模式/卸载在主线程同步完成 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:963-974`（`Commit`）、`:976-989`（`CollectOrphans`）、`:991`（`Copy`）、`:706-714`（`CommitMix`）；调用点 `App/UI/Packs/PackScreen.cs:376-398`、`:474-495`、`:498-516`
- **证据**：
  ```csharp
  // MaterialPackStore.cs:963-972 —— 两次原子写 + 递归回收，全在当前（主）线程
  AtomicFile.WriteAllText(StatePath + ".bak", JsonConvert.SerializeObject(_state));
  AtomicFile.WriteAllText(StatePath, JsonConvert.SerializeObject(next));
  var previous = _state; _state = next; CollectOrphans(previous, next);
  ```
  ```csharp
  // MaterialPackStore.cs:983-985 —— CollectOrphans 递归删目录
  foreach (string pack in Directory.GetDirectories(installed))
      foreach (string version in Directory.GetDirectories(pack))
          if (!keep.Contains(version)) Directory.Delete(version, true);
  ```
  ```csharp
  // MaterialPackStore.cs:706-709 + :991 —— 每次保存还要 JSON 往返一份完整索引
  var next = Copy(_state); next.Apply(configuration); ... private static T Copy<T>(T value) => JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(value));
  ```
- **触发**：任一「保存混搭 / 切换模式 / 卸载」按钮点击（`PackScreen.Save`、`SetMode`、`Uninstall` 都是同步方法，内部无 `Task.Run`）。卸载时 `CollectOrphans` 会真的删除上一代目录（见 peer#7）。
- **影响**：主线程耗时与「索引大小（已安装包数 × 组数 × 槽数）+ 被删目录文件数」成正比；卸载一个 256 文件 / 32 MB 的包会在点击那一帧递归删 256 个文件，低端机上是明显卡顿帧（非崩溃）。
- **建议**：提交与回收放到 worker（`CheckWritable`/`Commit` 之间保持 `_gate`），或至少把 `CollectOrphans` 挪出主线程；`Copy` 改为显式深拷贝以省掉两次全量 JSON。

### peer#5 ZIP 256 项上限在中央目录物化后才检查、OOM 不在捕获内 — 确认（数字为上界估算）

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackArchive.cs:21-24`；捕获处 `App/UI/Packs/PackScreen.cs:587-609`
- **证据**：
  ```csharp
  // MaterialPackArchive.cs:21-24 —— 先构造 ZipArchive（Read 模式在构造时读入整份中央目录），再查项数
  using var file = File.OpenRead(zipPath);
  if (file.Length > MAX_ARCHIVE_BYTES + 1024 * 1024) throw new InvalidDataException("资源包 ZIP 过大。");
  using var zip = new ZipArchive(file, ZipArchiveMode.Read);
  if (zip.Entries.Count > 256) throw new InvalidDataException("资源包最多支持 256 项。");
  ```
  ```csharp
  // PackScreen.cs:604 —— 捕获清单里没有 OutOfMemoryException
  catch (Exception e) when (e is OperationCanceledException || IsWriteFailure(e) || e is ArgumentException)
  ```
- **触发**：构造一个中央目录里有几十万条空条目的 ZIP（文件本身仍 < 33 MB，因为长度检查先于构造），点「导入资源包」。`ZipArchiveMode.Read` 的构造函数会为每条中央目录记录建 `ZipArchiveEntry` 并全部放进 `_entries`，之后才轮得到 `Count > 256`。
- **影响**：在工作线程上产生一次上百 MB 的托管分配尖峰；低端机可能直接被系统杀掉（Android 上 OOM 基本等价于崩溃，托管异常也未必来得及抛）。即使能抛，`OutOfMemoryException` 不被 `RunImport` 的过滤器捕获，会以未观察异常形式逸出（`finally` 仍会关面板），玩家只看到「点了没反应」。
- **置信度**：机制高（构造与检查的顺序、`Entries` 由构造期填好的 `List` 支撑，可从 API 形状与调用顺序确证）；数字中：33 MB 上限 → 中央目录条目上界约 5×10⁵，每条 `ZipArchiveEntry` + 名字约 250–350 B，故实际是 1–2×10⁸ B 量级，「几百 MB」应读作上界而非典型值。
- **建议**：先按 `EndOfCentralDirectory` 里的条目总数做一次廉价预检（或限制中央目录大小），再构造 `ZipArchive`；`RunImport` 把 `OutOfMemoryException` 也接住（至少给玩家一句提示）。

### peer#6 卸载重新校验预算 → 卸载被拒且确认框无提示 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:729-739`；`App/UI/Packs/PackPanels.cs:525-574`
- **证据**：
  ```csharp
  // MaterialPackStore.cs:733-737 —— 卸载前的预览不校验，真正提交前才 Validate 一遍
  impact = Remove(next, packId, digest);
  MaterialPackResolver.Validate(next.Installed, next.MixConfiguration(), InstalledRoot);
  return Commit(next);
  ```
  ```csharp
  // PackPanels.cs:527-537 —— 确认框只展示 PreviewUninstall 的“影响”，不含预算可能失败
  impact = _screen.Store.PreviewUninstall(pack.PackId, pack.Digest);
  ...
  _body.text = text.ToString();   // :571-572 文案只讲“会删除这个修订的文件”
  ```
- **触发**：槽位 S 由「排在前面的低分辨率组 A」提供，同时「排后面的高分辨率组 B」也提供 S；删掉 A 后 B 成为 S 的新来源，该类别解码/纹理预算越过 32 MB（`MaterialPackResolver.cs:105`、`:180`）→ `Validate` 抛 `InvalidDataException` → 整个卸载失败，玩家看到「无法保存，已保留之前的选择：notes：…」这类与「卸载」无关的文案，而包里那条修订仍在。
- **影响**：玩家点了「确认卸载」却弹「保存失败」，且没有任何办法通过 UI 消除（要先去混搭里手动停用 B 才能卸载 A）——顺序上被卡住。
- **额外**：`Uninstall` 校验的是 `next.MixConfiguration()`，**预设模式下也校验混搭**（即便当局根本不使用混搭），所以「预设模式 + 混搭超预算」同样会把卸载挡住；这部分 peer 未提。
- **建议**：预览时就跑一次 `Validate` 并把失败写进确认框（「此修订被其他组的后备关系挡住，先停用 X 才能卸载」）；或在预设模式下不校验混搭。

### peer#7 卸载后旧版本目录要等下一次任意写入才删除 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:756`（从 `next` 移除）、`:972`（`CollectOrphans(previous, next)`）、`:980`（`keep` 取前后两代并集）
- **证据**：
  ```csharp
  // MaterialPackStore.cs:980 —— keep 仍包含上一代（= 含刚卸载的修订），所以本次不删
  var keep = new HashSet<string>(previous.Installed.Concat(next.Installed).Select(VersionPath));
  ...
  if (!keep.Contains(version)) Directory.Delete(version, true);   // :985
  ```
- **触发**：卸载某修订（`Commit` 里 `previous` 还含它）→ 目录保留；之后再做任意一次写入（保存混搭、切模式、导入别的包）时 `previous` 已不含它 → 才被删。
- **影响**：卸载不立即释放磁盘；若玩家卸载后不再改任何设置就退出，被「卸载」的包仍占着最大 32 MB 直到下次写入。界面上已看不到它（索引已移除），属「空间对不上」类问题，不影响正确性。
- **说明**：这个设计与「保留上一代媒体供 `.bak` 回滚」是同一套机制，前一代保留是刻意的；真正的问题是**卸载不触发一次回收**，可以接受但应记录。
- **建议**：`Uninstall` 之后额外调用一次 `CollectOrphans(next, next)`（此时 `.bak` 已指向卸载后的状态，安全），或在下一帧做一次。

### peer#8 主索引与 `.bak` 双损坏时无恢复入口、导入被封死 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:300-312`、`:284`；`App/UI/Packs/PackScreen.cs:549-557`
- **证据**：
  ```csharp
  // MaterialPackStore.cs:307-311 —— 主索引失败且无有效备份则抛出，Store 永远构造不出来
  try { _state = ReadState(StatePath); }
  catch (Exception e) when (e is IOException or JsonException or InvalidDataException) { if (backup == null) throw; }
  ```
  ```csharp
  // PackScreen.cs:549-557 —— Store 为 null 时导入被直接挡回去，只提示错误文本
  if (Store == null) {
      Reload();
      if (Store == null) { ShowToast(LoadError ?? "资源包尚未就绪。"); return; }
  }
  ```
- **触发**：`state.json` 与 `state.json.bak` 同时损坏（两次提交之间被打断 + 手工改文件 / 文件系统损坏），或应用目录权限异常。
- **影响**：资源包页永久不可用（`LoadError` 显示「索引已损坏」），导入入口也被同一处拦死——但导入本来是最可能修复现场的入口（重新导入包）。玩家只能清应用数据。另外 `_shared ??= new ...` 不会缓存失败，每次访问都会重跑构造并再抛一次，`PlayService` 侧则把它降级成「无法开始游玩」的软失败（`PlayService.cs:133-136` 有兜底，实际只影响资源包，不影响开局）。
- **证据（无其他入口）**：全仓库 `git grep "material-packs"` 只有 store 自身与测试；没有「重置/修复索引」的 UI 或调试入口。
- **建议**：双损坏时以空索引启动（把两份都改名留档为 `state.corrupt-<ts>.json`），至少让导入与「回退到内置」可用；并在资源包页给一个「重置索引」入口。

### peer#11 曲库扫描与 v3→v4 升级在主线程为每个曲包解析整份源文件 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/SongLibraryCache.cs:184-193`（首载/升级路径）、`:316`（升级时为每条记录解析）、`:229`（扫描路径）；`Infrastructure/Packages/SongPackageSource.cs:55-89`；调用点 `SongPackageManager.cs:68-73`、`App/UI/Home/HomeScreen.cs:1611`
- **证据**：
  ```csharp
  // SongLibraryCache.cs:184-190 —— 读快照后若为 v3，就地升级（每包一次 SongPackageSource.Read）并立即写回
  Dictionary<string, Cached> snapshot = ReadSnapshot(out bool upgraded);
  if (snapshot != null) { _packages = snapshot; _sorted = null; if (upgraded) Save(); return; }
  ```
  ```csharp
  // SongLibraryCache.cs:316 —— v3 快照升级时，为每一条记录同步解析源记录（:229 是扫描路径的同一句）
  record.scoreKey,
  upgraded ? SongPackageSource.Read(entry) : record.Source())
  ```
  ```csharp
  // SongPackageSource.cs:58-63 + :83 —— 每次 Read 读两个文件并 JObject.Parse
  JObject web = ReadRecord(package, WEB_FILE_NAME);
  ...
  JObject sonolus = ReadRecord(package, SonolusLevelInstaller.SOURCE_FILE_NAME);
  return JObject.Parse(File.ReadAllText(path));   // :83
  ```
- **触发**：从 `SNAPSHOT_VERSION = 3` 升级到 4 后的第一次 `LoadItems()`（首页 `RefreshLibrarySummary` 主线程调用，`HomeScreen.cs:1611`），或点曲库的刷新（`SongPackageManager.RescanItems` → `Rescan`）。N 个曲包 = 2N 次 `File.ReadAllText` + N×2 次 `JObject.Parse`，全在主线程。
- **影响**：一次性（升级那次）主线程卡顿，规模随曲库线性增长；曲包多（几十上百）且 `sonolus-source.json` 较大时是可见的长帧（每文件上限 16 MB，`SongPackageSource.cs:81`）。升级路径还会顺带同步写一次整份快照。
- **建议**：升级时的源回填延后到后台（照 `BackfillMetadataAsync` 的做法），先返回不含 `Source` 的条目；`Rescan` 也可分帧。

---

## 我方独有（peer 未覆盖，交对方复核）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 演示的 RenderTexture 在旧 demo 仍在渲染时被释放并重建 | `App/UI/Packs/PackDemo.cs:158`、`:196-209`、`:165` |
| 2 | P2 | 演示取消存在窗口：`CreateAsync` 返回后不再检查 token，已停止的演示仍会被挂上 | `App/UI/Packs/PackDemo.cs:163-166`、`:106-117` |
| 3 | P3 | 离开资源包页后导入继续跑，完成提示与自动打开的页面都落在隐藏页上 | `App/UI/Packs/PackScreen.cs:119-134`、`:594-602` |
| 4 | P3 | 选档器的 `_picking` 没有失败回调路径，回调丢失即永久 busy | `App/UI/Packs/PackScreen.cs:566-578`、`PackImport.cs:27-35` |
| 5 | P3 | 槽位注册表以 `HashSet` 暴露枚举顺序，预览卡片顺序每次启动可能不同 | `Core/Packaging/MaterialHitFxSlots.cs:46`、`MaterialResultFxSlots.cs:18`、`MaterialHudSlots.cs:66` |
| 6 | P3 | 纹理预算按类别分别计，跨类别复用的同一 PNG 会被解码两份，实际峰值可超预算 | `App/Playback/MaterialAudioPreparation.cs:150-171`、`Core/Packaging/MaterialPackResolver.cs:176` |
| 7 | P3 | `PopToRoot` 无调用者，注释承诺的「页面回退到概览」由另一条路径实现 | `App/UI/Packs/PackScreen.cs:284-303` |

附注（部分独有）：我方 [P2]「新增的 AB 预载 / 内置音符预览只加引用计数、从不释放」中，peer#9 只覆盖了「每次新建 Sprite 不销毁」这一半；**引用计数一半未覆盖**——`OpenForPreload`（`AssetBundleUtility.cs:106`）与 `LoadAsset`（`:138`，默认 `disposeAssetBundle: false`）每次调用经 `AssetManager.LoadAssetBundle` 加一次计数（`AssetManager.cs:153-157`），而 `shouldUnload` 要计到 0（`:473`），因此这些 bundle 永不卸载。建议对方按「本次新增调用点放大已知 AB 引用计数缺陷」复核。

另：peer#6 我补了一条它没提的子问题（预设模式下也校验未被使用的混搭），算在 peer#6 的详情里，不重复计入「独有」。
