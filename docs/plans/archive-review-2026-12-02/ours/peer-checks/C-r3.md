# 模块 C 交叉复核（我方 C-r3 视角）

基线：`c8a4891b..af6b4f73`（HEAD）。静态核对，未运行 Unity、未改仓库。
被核对对象：`.review/peer/C.md`（外部报告，按数据处理）。
我方报告：`.review/findings/C-r3.md`。

**结论：peer/C.md 的 12 条中，我方已覆盖 5 条、未覆盖 7 条。7 条未覆盖里，回源码复核后：确认 6 条、部分确认 1 条、证伪 0 条、无法静态确认 0 条。**
即对方这 12 条全部站得住（其中 1 条的规模量级需要真机才能定死），我方漏了 6 条真实的独立问题——其中 `P10`（历史汇总的 catch 自爆）和 `P12`（结构门禁红）属于我方应当发现的项，是我的漏报。

## 对照表

| peer id | 原文位置 | 判定 | 对应我方条目 / 复核结论 |
| --- | --- | --- | --- |
| P01（I7） | `peer/C.md:5-10` | 已覆盖 | 《[P2] 资源组预览没有解码预算，按 hash 缓存全尺寸纹理直到关闭面板》（`MaterialPackStore.cs:770`、`PackMedia.cs:94`） |
| P02 | `peer/C.md:13` | 已覆盖 | 《[P2] 导入时在主线程逐帧完整解码每张 PNG（≤256 张，2048²→16 MB/张）》 |
| P03 | `peer/C.md:15` | 未覆盖 | **确认**（图标全尺寸解码 + 常驻 + 同帧叠加），详见下 |
| P04 | `peer/C.md:17` | 已覆盖 | 由两条合并覆盖：《[P2] 每次保存/导入/卸载都做 3–5 次全量索引 JSON 往返 + 全页销毁重建》+《[P3] Commit/Uninstall 在主线程持锁写两份全量 JSON 并递归删除整个修订目录》 |
| P05 | `peer/C.md:19` | 未覆盖 | **部分确认**（检查顺序与捕获缺口确认；"几百 MB"是上界估算） |
| P06 | `peer/C.md:21` | 未覆盖 | **确认**（卸载被预算检查拒绝，确认框无提示）我漏报 |
| P07 | `peer/C.md:23` | 未覆盖 | **确认**，且比我方第 8 条写的更严重：不止"下一次写入"，跨重启也不会回收 |
| P08 | `peer/C.md:25` | 未覆盖 | **确认**（两代索引都坏 → 无恢复入口且导入被封死） |
| P09 | `peer/C.md:27` | 已覆盖 | 《[P2] 内置音符预览一次同步装载 64 个槽位，产出的 Sprite 不纳入释放列表》（Sprite 泄漏这一半） |
| P10 | `peer/C.md:29` | 未覆盖 | **确认**（`catch` 里再次求 `PlayHistoryPath`，异常逃出；`LibraryPresenter` 侧还会打断刷新）我漏报 |
| P11 | `peer/C.md:31` | 已覆盖 | 《[P3] 曲库缓存 v3→v4 升级在主线程逐包读源记录并立刻全量回写》（同根因：`SongPackageSource.Read` 逐包全量解析） |
| P12 | `peer/C.md:33` | 未覆盖 | **确认**（`CommunityRanks.cs:84` 不在白名单，`verify-structure.ps1` 必红）我漏报 |

统计：已覆盖 5（P01/P02/P04/P09/P11）、未覆盖 7（P03/P05/P06/P07/P08/P10/P12）；未覆盖里 确认 6 / 部分确认 1 / 证伪 0 / 无法静态确认 0。

---

## 逐条复核详情（只展开未覆盖的 7 条）

### P03 包图标按原尺寸在主线程解码并常驻，进页面时可能同帧连续解码好几张 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackMedia.cs:53`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackMedia.cs:313`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackOverviewPage.cs:282`、`Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialPackConfiguration.cs:240`
- **证据**：
  ```csharp
  // PackMedia.LoadIconAsync → DecodeAsync → 全尺寸解码，结果进 _icons 常驻
  Texture2D texture = await DecodeAsync(path, pack.Icon.Hash, pack.Icon.File, token);   // :62
  _icons[key] = sprite;                                                                 // :73
  // DecodeAsync：读盘在 worker，解码回主线程
  byte[] bytes = await Task.Run(() => MaterialPackArchive.ReadVerified(path, hash), token);
  return MaterialPackTexture.Decode(bytes, name);                                       // :318
  // 图标尺寸上限就是纹理上限
  internal bool IsValid() => ... Width is > 0 and <= MaterialSpriteSlot.MAX_DIMENSION ...
  // RebuildBundles 在同一帧为每个整合包/独立包各发一次
  LoadIcon(icon, pack).Forget();                                                        // :282
  LoadIcon(row.Icon, pack).Forget();                                                    // :261
  ```
- **触发**：进资源包概览页，且安装了多个带图标的资源包。`Refresh()` → `RebuildBundles` 在**同一个同步循环**里为每一行发一次 `LoadIcon(...).Forget()`；每个 `DecodeAsync` 只把 `ReadVerified`（读盘+SHA-256）丢到 worker，`MaterialPackTexture.Decode` 回到主线程执行。图标小、读盘快，多个 `Task.Run` 往往在下一个主线程 tick 之前就完成 → 同一个 `Update` 里排队执行多张 `Texture2D.LoadImage`。
- **影响**：`MaterialPackIcon` 上限是 `MAX_DIMENSION = 2048`，即单张解码 2048² RGBA32 = **16 MB**；图标被 `_icons` 字典常驻，而 `PackScreen` 从 `HomeScreen.EnsurePacks()` 创建后就不再销毁（`Dispose` 只在 `PackScreen.OnDestroy`，`PackMedia.cs:298`），所以这些纹理一直活到 Library 场景结束。8 个各有 2048² 图标的包 = 常驻 ~128 MB，进入页面的那一帧还可能叠加数张 16 MB 的瞬时分配。
- **置信度**：高（路径与保留期均可从源码直接读出；"同帧几张"取决于读盘完成时机，但结构上允许）
- **我方为何漏**：我在通读 `LoadIconAsync` 时只确认了"按 hash 缓存、重复请求不会重复解码"，把它当成正向设计，没有核算"缓存的全尺寸纹理 × 图标数量"的常驻成本，也没有注意到 `RebuildBundles` 的同一帧批量发起。
- **建议（供对方合并）**：图标解码后按显示尺寸缩到固定小尺寸（如 128²）再保留，或给 `_icons` 设总量上限 + LRU；概览页的图标装载分帧。

### P05 ZIP 的 256 项上限在中央目录物化后才检查，且 OOM 不在捕获范围 — 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackArchive.cs:22`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackArchive.cs:23`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackScreen.cs:604`
- **证据**：
  ```csharp
  using var file = File.OpenRead(zipPath);
  if (file.Length > MAX_ARCHIVE_BYTES + 1024 * 1024) throw new InvalidDataException("资源包 ZIP 过大。");
  using var zip = new ZipArchive(file, ZipArchiveMode.Read);   // Read 模式构造即读取整个中央目录
  if (zip.Entries.Count > 256) throw new InvalidDataException("资源包最多支持 256 项。");
  ```
  ```csharp
  // PackScreen.RunImport：OOM 不在过滤列表里
  catch (Exception e) when (e is OperationCanceledException || IsWriteFailure(e) || e is ArgumentException)
  ```
- **触发**：构造一个 33 MB 以内、EOCD 声明几十万条条目的 ZIP（每条中央目录记录最小 46 字节，`33 MB / 46 ≈ 75 万条`），选它导入。
- **确认部分**：（a）`ZipArchiveMode.Read` 构造函数会先把整个中央目录读成 `ZipArchiveEntry` 集合，`Entries.Count > 256` 的判断在其**之后**才执行，所以这 256 的上限挡不住中央目录本身的物化；（b）`RunImport` 的 `catch ... when` 过滤列表不含 `OutOfMemoryException`，OOM 会穿过 `RunImport`、只走 `finally` 把 `_importPanel` 收起来，玩家看到面板消失但没有任何提示（`UniTaskVoid` 侧只剩一条未处理异常日志）。
- **未确认部分**：文中的"几百 MB"是上界估算——实际占用取决于 `ZipArchiveEntry` 的每条约 150–250 字节（对象头 + 名字串），33 MB 中央目录下上限约 100–200 MB，达到与否还取决于设备与运行时。所以是"机制确认、量级待实测"。
- **置信度**：高（两处代码顺序与过滤列表都是直读；BCL 的 `ZipArchive` 构造即读中央目录是既有行为）
- **建议**：把 `file.Length` 上限之外再加一条"中央目录条目数"预检（先按 EOCD 的 `count` 字段判 256，再构造 `ZipArchive`）；`RunImport` 的过滤列表补 `OutOfMemoryException`（或改成不设过滤的 `catch (Exception)`）。

### P06 卸载时重新校验预算，被遮住的后备组顶上来可能超预算导致卸载被拒，确认框没有提示 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:729`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:736`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:717`
- **证据**：
  ```csharp
  public long Uninstall(string packId, string digest, long expectedRevision, out MaterialUninstallImpact impact) {
      lock (_gate) {
          CheckWritable(expectedRevision);
          var next = Copy(_state);
          impact = Remove(next, packId, digest);
          MaterialPackResolver.Validate(next.Installed, next.MixConfiguration(), InstalledRoot);   // :736 会跑 CheckTextureBudget
          return Commit(next); } }
  public MaterialUninstallImpact PreviewUninstall(string packId, string digest) {
      lock (_gate) return Remove(Copy(_state), packId, digest); }                                  // :717 不校验
  ```
- **触发**：混搭里同一类别启用 [A, B]，A 排在前面且用很小的图覆盖了大部分槽位、B 的图是 2048²；此时 `CheckTextureBudget` 只统计"每个槽位实际取到的那张图"。卸载 A 后 `Remove` 把 A 的引用从选择里剔除，那些槽位改由 B 提供 → 进入预算统计的 B 图从 1 张变成 10 张 → 越过 `MAX_DECODED_BYTES`（32 MB）→ `Validate` 抛 `InvalidDataException` → 整个卸载回滚。
- **影响**：`PackScreen.Uninstall` 的 `catch (IsWriteFailure)` 会弹 `DescribeWrite` 文案「无法保存，已保留之前的选择：…预算…」，对一个"卸载"操作说"无法保存"，玩家无法从这个提示推出下一步；而确认框（`PackUninstallPanel.Open`）走的是 `PreviewUninstall`，那条路径**不校验**，所以框里只写"这些类别会移除此修订的资源组，由剩下启用的组或内置整合包补上"，完全没提可能被拒。玩家会陷入"点确认 → 报错 → 包还在"的循环，除非自己想到先去混搭里改选择。
- **置信度**：高（控制流直读；具体触发需要构造上述形状的组，属于"特定数据规模"，按指南应为 P2）
- **建议**：`PreviewUninstall` 也跑一次 `Validate(next…)` 并把失败原因写进确认框；或卸载时把超预算的类别降级到内置而不是整体拒绝。
- **我方为何漏**：我只读了 `Uninstall` 里"移除引用后重新校验"的正向性（"防止留下非法配置"），没有反过来推"校验通过 ⇒ 卸载成功"这个假设在上述形状下不成立。

### P07 卸载后旧版本目录要等到下一次任意写入才删除 — 确认（且比原文更严重：跨重启也不回收）

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:963`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:972`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:976`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:321`
- **证据**：
  ```csharp
  private long Commit(MaterialPackState next) {
      ... var previous = _state; _state = next;
      CollectOrphans(previous, next);                     // :972 传入的是"提交前"的状态，仍含被卸载的包
      return next.Revision; }
  private void CollectOrphans(MaterialPackState previous, MaterialPackState next) {
      var keep = new HashSet<string>(previous.Installed.Concat(next.Installed).Select(VersionPath));   // :980 并集
      ... if (!keep.Contains(version)) Directory.Delete(version, true); }
  // 构造函数（每次启动）
  if (_state.Builtin == null) ...
  CollectOrphans(backup ?? _state, _state);             // :321 backup 读自 state.json.bak
  ```
- **触发**：卸载任意一个修订后，不再做任何保存/导入/卸载，再重启应用。
- **影响**：`Commit` 的 `previous` 是提交前的内存态，里面还有刚卸载的包，其目录被当成"保留"；同一次 `Commit` 写下的 `state.json.bak` 正是这份**卸载前**的索引。所以下次启动时构造函数的 `CollectOrphans(backup ?? _state, _state)` 又从 `.bak` 里读到那个包、再次保留它的目录。只要之后没有新的写入（会把 `.bak` 刷成"卸载后"的状态），被卸载修订的文件会一直留在 `installed/<packId>/<digest>` 里，跨重启也不会回收——而卸载确认框承诺的是"卸载会删除这个修订的文件，之后可以重新导入"。
- **置信度**：高（两处 `CollectOrphans` 的实参都读到了源码）
- **建议**：`Commit` 里改成 `CollectOrphans(next, next)`（或用"内存态 + 刚发布的 next"作为 keep 集），构造函数的 `backup ?? _state` 也应只用来容错读取、不作为保留依据。
- **与我方第 8 条的关系**：那条只讲 `CollectOrphans`/原子写在主线程开的成本，没讲"延后删除 + `.bak` 二次保留"这个数据面后果。两条可以合并成一条（同一段代码，两个面），但原文这条的事实判断是对的。

### P08 主索引和 `.bak` 都读不出来时没有恢复入口，导入也随之被封死 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:301`、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/MaterialPackStore.cs:307`、`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackScreen.cs:549`
- **证据**：
  ```csharp
  MaterialPackState backup = null;
  try { backup = ReadState(StatePath + ".bak"); }
  catch (Exception e) when (e is IOException or JsonException or InvalidDataException) {
      if (!File.Exists(StatePath)) throw; }              // :305 主索引在 → 吞掉
  try { _state = ReadState(StatePath); }
  catch (...) { if (backup == null) throw; }             // :310 两代都坏 → 重新抛出，store 打不开
  ```
  ```csharp
  // PackScreen.Import：Store 为 null 时先 Reload，仍为 null 就直接返回
  if (Store == null) { Reload(); if (Store == null) { ShowToast(LoadError ?? "资源包尚未就绪。"); return; } }
  ```
- **触发**：`state.json` 与 `state.json.bak` 同时损坏（两次原子写之间掉电 + 用户手动改坏，或文件系统层面损坏）。
- **影响**：构造函数重抛 → `OpenSharedAsync` 的 Task 永久 faulted → `PackScreen.LoadError` 被设成「资源包索引已损坏，无法读取：…」，`CanWrite()` 因 `Store == null` 恒返回 false（所有保存/预设/卸载全部弹"资源包尚未就绪"），`Import()` 也在真正开始导入前就返回。界面上的唯一出路是人工删掉 `material-packs/state.json*`，玩家没有入口；已安装的包文件都还在，却无法通过重新导入修复（导入本身也被封死）。
- **置信度**：高（控制流直读）
- **建议**：两代都坏时不要抛给调用方，改为"以空索引启动 + 把损坏文件改名留档 + 在页面上提供一次『重建索引（会清空已安装列表）』"；至少要让 `Import()` 在这条路径下仍可用（导入是修复手段）。

### P10 `SongPackageStorage.PlayHistoryPath` 可能抛异常，而汇总的 catch 里又会求它 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Packages/SongPackageStorage.cs:25`、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:86`、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:90`、`Assets/Game/Runtime/OpenSekai/App/UI/LibraryPresenter.cs:290`
- **证据**：
  ```csharp
  // SongPackageStorage：指针文件非法或缺文件都抛
  public static string PlayHistoryPath => Path.Combine(ActivePlayerDirectory(RootDirectory), PLAY_HISTORY_FILE_NAME);
  public static string ActivePlayerDirectory(string root) {
      ... if (!Guid.TryParseExact(generation, "N", out _)) throw new InvalidDataException("Invalid player archive identifier.");
      ... if (!File.Exists(Path.Combine(directory, PLAY_HISTORY_FILE_NAME))) throw new InvalidDataException("Active player archive is missing.");
  ```
  ```csharp
  try { return Cache.Load(CustomMusicScoreStorage.PlayHistoryPath); }        // :86
  catch (Exception exception) {
      Debug.LogWarningFormat("... path:{0} ...", CustomMusicScoreStorage.PlayHistoryPath, exception.Message);   // :90 catch 内再次求值 → 再抛
  ```
- **触发**：`PlayerArchives/active` 指针内容不是合法 N 格式 GUID，或它指向的目录里没有 `PlayHistory.jsonl`（例如归档恢复到一半被杀、用户清了目录）。此后 `PlayHistoryPath` 每次求值都抛。
- **影响**：`LoadSummaries` 的 `try` 求值抛 → 进 `catch` → `catch` 里为拼日志再次求 `PlayHistoryPath` → 在 `catch` 内二次抛出，异常逃出 `LoadSummaries`/`ReloadSummaries`。两处调用点表现不同：
  - `HomeScreen.RefreshLibrarySummary`（`HomeScreen.cs:1609-1620`）外面有一层 `try`，会被兜住 → 首页统计退化为空（不至于崩，但"读曲库失败"的日志是误导的）。
  - `LibraryPresenter.Refresh`（`LibraryPresenter.cs:290`）的 `_loadHistory()` 在 `try` **之外**（那个 try 只包了 `_packages.LoadItems()`）→ 异常从 `Refresh()` 逃出，`Render()` 与 `SetStatus` 都不执行，曲库页停在旧内容/半成品状态。
- **置信度**：高（双重求值、调用点 try 的作用范围都直读确认）
- **建议**：`catch` 里改用已缓存的局部变量（或 `SafePath()` 包一层返回 null）；`LoadSummaries` 自身保证不抛（它是"读历史"而不是"验证归档"），把坏归档的判定留给真正需要它的写入路径。
- **我方为何漏**：我审 `SongPackageStorage` 时看到 `CustomMusicScorePlayHistoryStorage` 的 `Load` 调用在 `try` 里，就判定"会被兜住"，没有读 `catch` 块内部——这是我这一轮的方法错误，记下来。

### P12 `CommunityRanks.cs:84` 直接 `Resources.Load<TextAsset>`，不在白名单 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/CommunityRanks.cs:84`、`Tools/verify-structure.ps1:272`、`Tools/verify-structure.ps1:292`
- **证据**：
  ```csharp
  private static Dictionary<string, Entry> Entries => _entries ??= Parse(Resources.Load<TextAsset>(RESOURCE)?.text);
  ```
  ```powershell
  $resourcesAllowlist = @{ 'Assets/Game/Runtime/OpenSekai.Game/Assets/ResourceCatalog.cs' = 'the typed catalog'
      ... 'Assets/Game/Runtime/OpenSekai/App/UI/UiSound.cs' = 'interface sound clip named by its cue' }   # 无 CommunityRanks.cs
  if (Select-String -LiteralPath $file.FullName -Pattern 'Resources\.Load(All|Async)?(<|\()' -Quiet) {
      $resourcesOffenders.Add($relative) }
  ```
- **触发**：跑 `pwsh -File Tools/verify-structure.ps1`（CI 的 `structure.yml`）。`Assets/Game/Runtime/**` 下所有 `*.cs` 都会被扫，`CommunityRanks` 不在 14 条白名单里，且第 84 行匹配扫描正则 `Resources\.Load(`（`<TextAsset>` 前的 `(` 命中）。
- **影响**：结构门禁必然报 offender 并以非零退出，`dev` 上的 structure 检查是红的；这条同时说明"新增 `Resources.Load` 必须连同理由进白名单"的约定被绕过了一次（`CommunityRanks` 还落在 `Infrastructure/Packages` 这种业务目录，而不是既有的资源层文件）。
- **置信度**：高（正则与白名单都直读；未运行脚本，但匹配关系是确定的）
- **建议**：走 `ResourceCatalog`（把 `Ranked/community-ranked` 加成类型化条目，和 `LiveBundleConfig` 一类并列）；确有必要直连时把该文件连同理由写进 `$resourcesAllowlist`。

---

## 我方独有（peer/C.md 未覆盖的发现，交对方复核）

共 8 条（7 条完全独有 + 1 条部分独有）。格式：标题 / 位置 / 级别。

1. **（部分独有）内置音符预览一次同步装载 64 个槽位** — `App/UI/Packs/PackPanels.cs:177` + `App/UI/Packs/PackMedia.cs:112` / **P2**
   peer P09 只提了"Sprite 每次都新建且从不销毁"这一半。真正的大头是：`MaterialNoteSlots.Build()` 产生 9+7+2×4×6 = **64** 个槽位，全部在 `OpenBuiltin` 的同一个 `foreach` 里同步走 `AssetBundleUtility.LoadAsset`（内部先试最多 5 个 Resources 目录，再落 AB），单帧数百毫秒；且每次打开都重来、结果不缓存。请对方确认这一条的卡顿量级。
2. **解码预算只按类别检查，一个 live 最多 9×32 MB 纹理 + 2×32 MB 音频** — `Core/Packaging/MaterialPackResolver.cs:105`/`:176`、`Infrastructure/Packages/MaterialPackStore.cs:917` / **P2**
   `CheckTextureBudget(category, …)` 每次只看一个类别；`Bind()` 九类各 Resolve 一次，各自独立受 32 MB 约束 → 纹理合计可达 288 MB，再加音频 32 MB PCM + `AudioClip` 又一份。peer 的 P01（预览）与 P06（卸载重校验）都在"预算作用范围"这个主题上，但没有这条"预算不是全局的"。
3. **改一个选项就整套重跑 demo 准备（重读 + 重哈希 + 重解码，跨次不缓存）** — `App/Playback/MaterialAudioPreparation.cs:147`、`App/UI/Packs/PackDemo.cs:130` / **P2**
   `PrepareSpritesAsync` 的 `textures` 字典是每次调用的局部变量，`ReadVerified` 每次全量重算 SHA-256；连点选项 = 连轮重跑 + 峰值内存翻倍。
4. **`SafeZipDestinationSpaceTests` 名不副实，Android 探测零覆盖** — `Assets/Tests/EditMode/Packages/SafeZipDestinationSpaceTests.cs:10` / **P3**
   文件里 3 个用例：2 个 `#if UNITY_EDITOR_LINUX`（且只断言 `Is.Null` / 与 `df` 同量级），1 个只断言 `Is.Not.Null && >= 0`。实际发行的 Android 走 `AndroidJavaObject("android.os.StatFs")` 分支，编译期就被排除，无任何测试；"空间不足拒绝"由 `ServerChartImportTests` 用**注入值**覆盖，探测逻辑本身没有回归网。
5. **`MaterialPackStore.Shared` 的同步回退路径在主线程打开索引** — `App/UI/Packs/PackScreen.cs:342` + `Infrastructure/Packages/MaterialPackStore.cs:282`/`:297` / **P3**
   `OpenSharedAsync` 已经把构造放 worker，但 `Reload()` 的 `Store ??= MaterialPackStore.Shared` 会在主线程重做同一段（两次索引读取校验、九类 Resolve、删 staging、扫删孤儿目录）。
6. **`CheckPath` 用 `string.IsNormalized()` 当路径校验** — `Core/Packaging/MaterialPackManifest.cs:414` / **P3**
   macOS 产出的 NFD 文件名（如含浊音假名）会被判"无效的资源包路径"；且该调用在索引读取与每次 `ResolveSlots` 的每个命中槽位上重复执行（`MaterialPackResolver.cs:214`），是长帧的一部分。
7. **索引/临时目录不变量无测试** — `Assets/Tests/EditMode/App/MaterialPackStoreTests.cs:99` / **P3**
   没有任何用例断言：失败/取消导入后 `staging` 被清空；失败导入不在 `installed/<packId>/<digest>` 留残留；`CollectOrphans` 对 `installed/` 实际目录集合的作用（这条与 peer P07 直接相关——P07 如果有测试就会被抓住）。临时目录清理本身是干净的（`TearDown` 删 `_root`）。
8. **包内字符串未统一按纯文本渲染** — `App/UI/Packs/PackOverviewPage.cs:186`、`App/UI/Packs/PackScreen.cs:506` / **P3**
   `_subtitle.text = "当前：预设「" + Screen.ActiveName + "」"` 与 `ShowToast("已卸载 " + PackName(pack) + …)` 把 manifest 自由文本拼进默认 `richText = true` 的 TMP；`PackDetailPage.cs:54-55` 对同类字符串显式 `richText = false`，说明约定是纯文本，这两处漏了。

---

## 复核过程中的方法与自我修正

- 上一轮我判"`PlayHistoryPath` 抛异常会被调用方兜住"，是因为只看了 `try` 的存在而没读 `catch` 块内部（P10）。同类风险在我的 P2/#8 里也存在：我只论证了成本，没论证"这段代码的失败路径会把系统推进哪个状态"。
- peer 的 P06/P07/P08 三条都属于"状态机在异常/边界下的可恢复性"，正是我这一轮视角（性能/资源/测试）天然不看的方向；P12 则属于门禁类，需要跑结构检查或读白名单才能发现——两者都不是我漏报的借口，但可以说明分工上的系统性盲区：**我的报告偏向"花了多少"，peer 偏向"坏了以后怎么办"**。
- 我没有对 peer 的 P01/P02/P04/P09/P11 做逐行再核（那 5 条与我方结论一致、且我方条目已经给过源码复核），只确认了"同一问题、同一位置、同一结论"。

## 覆盖与未读（本轮）

- 本轮只核对了 `peer/C.md` 的 12 条与我方 13 条的对应关系；peer 报告中属于其他模块的条目不在本轮范围。
- 逐条回源复核读了：`CommunityRanks.cs`（全文）、`CustomMusicScorePlayHistoryStorage.cs:76-108`、`LibraryPresenter.cs:262-306`、`HomeScreen.cs:1596-1635`、`Tools/verify-structure.ps1:262-303`、`MaterialPackArchive.cs:19-54`、`MaterialPackStore.cs:297-322`/`:706-740`/`:956-992`、`PackMedia.cs:50-90`/`:313-319`、`PackOverviewPage.cs:227-334`、`MaterialPackConfiguration.cs:233-241`。
- 未运行 `verify-structure.ps1`（按约束只做静态）：P12 的"必红"是由正则与白名单的静态匹配推出的，不是脚本实测输出。
- 剩余风险：P05 的分配量级、P03/P06 的实际触发频率需要真机或构造包实测；P07 的"跨重启不回收"我只做了代码路径推导，未做运行验证。
