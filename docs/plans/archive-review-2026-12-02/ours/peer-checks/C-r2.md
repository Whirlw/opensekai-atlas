# 交叉复核：peer/C.md（12 条）× C-r2.md

- **基线**：`af6b4f73`（HEAD），只做静态核对，未运行 Unity、未构建、未改仓库其他文件。
- **判定口径**：
  - `已覆盖` = 我的报告 `.review/findings/C-r2.md` 里有独立条目（给出标题）；
  - `未覆盖` = 我的报告没有对应条目（只在「已知未修」清单里登记过、没有独立条目的，也算未覆盖，另外注明）；
  - 复核结论取 `确认 / 部分确认 / 证伪 / 无法静态确认`，均给出 HEAD 源码的 `文件:行` 与证据。
- **id 说明**：peer 文件里只有 I7 带编号，其余 11 条是无编号列表。下表按 peer 文件行号顺序编号为 `P01`（即 I7）…`P12`，并标出 peer 文件行号便于回溯。

## 汇总表

| peer id | peer 行 | 判定 | 对应条目 / 复核结论 |
| --- | ---: | --- | --- |
| P01（原文 I7）预览卡可耗尽内存 | 5-10 | 未覆盖 | 复核：**确认**（另在 C-r2「已知未修」登记） |
| P02 导入时主线程逐张全尺寸解码 PNG | 13 | 未覆盖 | 复核：**确认**（「已知未修」登记） |
| P03 包图标主线程全尺寸解码且常驻、同帧多张 | 15 | 未覆盖 | 复核：**部分确认**（主线程+常驻确认；「同一帧连续解码」为时序依赖） |
| P04 保存/切模式/卸载全在主线程同步 | 17 | 未覆盖 | 复核：**确认**（「已知未修」登记） |
| P05 ZIP 项数上限晚于中央目录物化、OOM 未捕获 | 19 | 未覆盖 | 复核：**部分确认**（机制确认，量级被 33 MiB 归档上限压到「百 MB 以内」） |
| P06 卸载时复核预算可能拒绝卸载、确认框未预告 | 21 | 未覆盖 | 复核：**确认**（「已知未修」登记） |
| P07 卸载后旧版本目录延迟到下次写入才删 | 23 | 未覆盖 | 复核：**确认**（「已知未修」登记；设计上有意保留一代） |
| P08 主索引与 `.bak` 都坏时无恢复入口、导入被封死 | 25 | 未覆盖 | 复核：**确认**（「已知未修」登记） |
| P09 内置音符预览遇到 Texture2D 时 Sprite 泄漏 | 27 | 未覆盖 | 复核：**确认**（「已知未修」登记） |
| P10 `PlayHistoryPath` 抛异常逃出 `LoadSummaries` | 29 | 未覆盖 | 复核：**确认**（「已知未修」登记） |
| P11 曲库扫描与 v3→v4 升级在主线程解析整份 sonolus 来源 | 31 | 未覆盖 | 复核：**确认**（「已知未修」登记） |
| P12 `CommunityRanks.cs:84` 直连 `Resources.Load` 不在白名单 | 33 | 未覆盖 | 复核：**确认** |

**统计**：覆盖 0 条 / 未覆盖 12 条（确认 10、部分确认 2、证伪 0、无法静态确认 0）。**我方独有 8 条**（peer 无对应条目，见文末）。

> 说明：我上一轮在 `.review/findings/C-r2.md` 里把这 12 条中的 10 条按去重规则写在「已知未修」一节，因此它们在本轮**不是**新发现，但报告正文确实没有独立条目——按本次口径一律计为「未覆盖」，并在上表注明。P03、P05 是 peer 独有（我上一轮没登记），也是我这次新复核的两条。

---

## 逐条详情

### P01 预览卡可以把内存耗尽 — **确认**

- **peer 位置**：`PackPanels.cs:256-281`、`PackMedia.cs:94-109`、`MaterialPackStore.cs:770-797`
- **证据**：
  ```csharp
  // PackPanels.cs:277-281 —— 组内每一项立即开始解码
  foreach (MaterialPreviewItem item in items)
  {
      Tile tile = AddTile(item.Slot, item);
      if (item.Kind is MaterialPreviewKind.Image or MaterialPreviewKind.Sequence) LoadTile(tile, item).Forget();
  }
  ```
  ```csharp
  // PackMedia.cs:98-107 —— 解码结果按 hash 缓存并登记，Close() 才 ReleasePreview()
  if (!_previewTextures.TryGetValue(key, out UniTask<Texture2D> load))
      _previewTextures[key] = load = DecodeAsync(item.Path, item.Media.Hash, item.File, CancellationToken.None).Preserve();
  Texture2D texture = await load;
  if (!_loadedPreview.Contains(texture)) _loadedPreview.Add(texture);
  ```
- **复核**：`MaterialPackStore.DescribeGroup`（`MaterialPackStore.cs:770-797`）把组内**全部**项列成 `MaterialPreviewItem`；背景组是 `FromBackground` 每层一项（最多 256 层）。预览路径完全不走预算：`MAX_DECODED_BYTES` 只在 `MaterialPackResolver.CheckTextureBudget`（`MaterialPackResolver.cs:176-181`）里，仅被 `Resolve*`/`Validate` 调用。单张上限 `MAX_DIMENSION = 2048`（`MaterialComboSlots.cs:35`），解码后 RGBA32 = 2048²×4 ≈ 16.7 MB；ZIP 上限 256 项 × 32 MiB，PNG 高压缩率下单张可只有几 KB，因此理论上限约 256×16.7 MB ≈ 4 GB。去重按内容 hash，同图只解一次。
- **触发**：导入一个含多张大尺寸 PNG 的组（如 30 张 2048² 的背景图层组）→ 详情页/类别页点该组「预览」。
- **结论**：确认。低内存 Android 设备会因 native 纹理分配失败被系统杀掉。

### P02 导入校验在主线程逐张全尺寸解码所有 PNG — **确认**

- **peer 位置**：`MaterialPackStore.cs` 导入流程
- **证据**：
  ```csharp
  // MaterialPackStore.cs:449-456
  var pack = await Task.Run(() => MaterialPackArchive.Unpack(zipPath, stage, available, token), token);
  foreach (string path in Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories))
  {
      if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
      byte[] bytes = await Task.Run(() => File.ReadAllBytes(path), token);
      MaterialPackTexture.Release(MaterialPackTexture.Decode(bytes, Path.GetFileName(path)));  // 主线程
  }
  ```
- **复核**：`InspectAsync` 是普通 `async Task` 方法，内部 `await Task.Run(...)` 没有 `ConfigureAwait(false)`，首次调用在 Unity 主线程（`PackScreen.RunImport` 由按钮回调直接调起），后续续体回到 `UnitySynchronizationContext`；`MaterialPackTexture.Decode` 走 `Texture2D.LoadImage`，必须在主线程，因此逐张解码确实压在主线程。每张之间只有一次线程池读盘，主线程上没有任何分帧。
- **触发**：导入含 30–256 张 1024²/2048² PNG 的包（音符皮肤、背景组）；导入浮层只能显示静止的「正在读取 ZIP…」。
- **结论**：确认。

### P03 包图标按原尺寸在主线程解码并一直保留，可能同一帧连续解好几张 — **部分确认**

- **peer 位置**：图标解码与常驻
- **证据**：
  ```csharp
  // PackMedia.cs:61-73 —— 主线程全尺寸解码，按 hash 常驻 _icons，Dispose 才释放
  string path = store.IconPath(pack);
  Texture2D texture = await DecodeAsync(path, pack.Icon.Hash, pack.Icon.File, token);
  Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
  _icons[key] = sprite;
  ```
  ```csharp
  // MaterialPackIcon.IsValid（MaterialPackConfiguration.cs:239-240）：图标可达 2048²
  Width is > 0 and <= MaterialSpriteSlot.MAX_DIMENSION && Height is > 0 and <= MaterialSpriteSlot.MAX_DIMENSION;
  ```
- **复核**：主线程全尺寸解码 + 常驻到 `PackMedia.Dispose()` 两点**确认**（`PackMedia.cs:298-311` 同时销毁 sprite 与纹理；`_iconFailures` 会记住失败）。「进资源包页时同一帧里连续解码好几张」**未能静态确证**：`DecodeAsync` 先 `await Task.Run(ReadVerified)`，每张图标的解码都在各自的续体里执行；只有当多张图标的线程池读盘在同一帧内全部完成时，Unity 才会在同一帧的 SynchronizationContext 排空里连续执行多个 `LoadImage`。文件很小、通常成立，但依赖时序，不能从代码断言必然同帧。
- **触发**：概览页 `RebuildBundles` 对每个已安装修订建一行并 `LoadIcon(...).Forget()`（`PackOverviewPage.cs:261,282`），详情页 `Refresh` 同样（`PackDetailPage.cs:197`）。
- **结论**：部分确认——降级点仅在「同一帧」这个时序断言；若多个包图标都很大，逐帧摊开也仍然是若干帧的主线程长帧。

### P04 保存混搭、切换模式、卸载都在主线程同步完成 — **确认**

- **peer 位置**：写路径
- **证据**：
  ```csharp
  // PackScreen.cs:384-390 —— 点击回调里同步完成整条写路径
  Store.SaveConfiguration(next, State.Revision);
  Reload();
  ShowToast(success ?? "已保存，下一次开局生效");
  ```
  ```csharp
  // MaterialPackStore.cs:706-714 / 963-989
  private long CommitMix(MaterialPackConfiguration configuration)
  {
      var next = Copy(_state);                    // 整个索引 JSON 往返一次
      next.Apply(configuration);                  // 内部再 Copy() → 又一次往返
      next.Mode = MaterialPackModes.MIX;
      MaterialPackResolver.Validate(next.Installed, next.MixConfiguration(), InstalledRoot);  // 九类逐槽解析 + 预算
      return Commit(next);                        // 两次 AtomicFile 写 + CollectOrphans 递归删目录
  }
  ```
- **复核**：`Commit`（`:963-974`）先序列化旧状态写 `.bak`、再序列化新状态写主索引，随后 `CollectOrphans`（`:976-989`）对 `installed/` 做两层 `Directory.GetDirectories` 并对不在保留集合里的目录 `Directory.Delete(version, true)`。`ChoosePreset`/`SetMode`（`:602-648`）与 `Uninstall`（`:729-739`）结构相同。全部发生在 UI 事件回调或 `Reload()` 里，没有 await、没有分帧。
- **触发**：任一类别里点一次「启用/停用/上移/下移」，或切换模式、卸载一个修订。
- **结论**：确认（每次操作至少 3 次 JSON 往返 + 2 次原子写 + 1 次递归目录扫描；包越多、修订越多越慢）。

### P05 ZIP 的 256 项上限要等中央目录物化后才检查，OOM 不在捕获范围 — **部分确认**

- **peer 位置**：`MaterialPackArchive` 入口
- **证据**：
  ```csharp
  // MaterialPackArchive.cs:21-24
  using var file = File.OpenRead(zipPath);
  if (file.Length > MAX_ARCHIVE_BYTES + 1024 * 1024) throw new InvalidDataException("资源包 ZIP 过大。");  // 33 MiB
  using var zip = new ZipArchive(file, ZipArchiveMode.Read);   // 此处已把中央目录全部读进内存
  if (zip.Entries.Count > 256) throw new InvalidDataException("资源包最多支持 256 项。");
  ```
- **复核**：顺序**确认**——条目数检查确实在 `ZipArchive` 构造之后；该构造在 `Task.Run` 的工作线程上（`MaterialPackStore.cs:449`），`zip.Entries` 会为中央目录里每条记录分配一个 `ZipArchiveEntry`（含名字字节数组与字符串）。OOM 未捕获**确认**：`RunImport` 的 catch 过滤是 `OperationCanceledException || IsWriteFailure(e) || e is ArgumentException`（`PackScreen.cs:604`），`OutOfMemoryException` 不在其中，且 `RunImport(path).Forget()` 会吞掉该异常，`finally` 仍然把浮层隐藏——玩家只看到浮层消失、没有任何提示。
- **量级修正**：`file.Length` 上限 33 MiB 把条目数压到约 70 万条以内（每条中央目录记录 46 字节 + 名字），对应托管对象大致「几十到百余 MB」，**不是** peer 写的「几百 MB」。这部分判为部分确认。
- **触发**：一个 33 MiB 以内、中央目录塞满几十万条最小记录的构造 ZIP。
- **结论**：部分确认（机制全部成立，只有峰值量级被归档体积上限压低一档）。

### P06 卸载时复核预算，被遮住的后备组顶上来可能超预算导致卸载被拒 — **确认**

- **peer 位置**：`Uninstall` / 确认框
- **证据**：
  ```csharp
  // MaterialPackStore.cs:729-739 —— 移除后对「混搭」整体重新校验
  impact = Remove(next, packId, digest);
  MaterialPackResolver.Validate(next.Installed, next.MixConfiguration(), InstalledRoot);   // 可能抛 InvalidDataException
  return Commit(next);
  ```
  ```csharp
  // PackPanels.cs:530 —— 确认框只算 impact，不做预算校验
  impact = _screen.Store.PreviewUninstall(pack.PackId, pack.Digest);
  ```
- **复核**：`Validate` 会逐类 `Describe` → `Resolve`/`ResolveSprites`，命中 `CheckTextureBudget`/音频预算（`MaterialPackResolver.cs:113-120,176-181`）即抛。可行的触发链：混搭某类启用 `[A(小,提供全部槽), B(大,部分槽)]`，解析只绑 A，预算只算 A，保存通过；卸载 A 所在修订后只剩 B 成为来源，B 的纹理超 32 MiB → `Validate` 抛「纹理需要 N 字节，预算 33554432 字节」→ 卸载失败，`PackScreen.Uninstall` 走 `IsWriteFailure` 分支提示「无法保存，已保留之前的选择：…」。确认框文案（`PackPanels.cs:542-571`）只列类别/逐槽/预设影响，不提预算。
- **触发**：上述「小包遮住大包」的混搭 + 大包自身超预算。
- **结论**：确认（触发条件较窄，但拒绝原因和确认框缺失都成立）。

### P07 卸载后旧版本目录要等到下一次写入才删除 — **确认**

- **peer 位置**：孤儿回收时机
- **证据**：
  ```csharp
  // MaterialPackStore.cs:963-972
  AtomicFile.WriteAllText(StatePath + ".bak", JsonConvert.SerializeObject(_state));
  AtomicFile.WriteAllText(StatePath, JsonConvert.SerializeObject(next));
  var previous = _state;
  _state = next;
  CollectOrphans(previous, next);
  ```
  ```csharp
  // MaterialPackStore.cs:980 —— 保留「上一代 ∪ 当前」
  var keep = new HashSet<string>(previous.Installed.Concat(next.Installed).Select(VersionPath));
  ```
- **复核**：卸载时被移除的修订仍在 `previous` 里 → 本次 `CollectOrphans` 不删；下一次任意 `Commit` 时 `previous` 已不含它 → 才递归删除。卸载前后的磁盘占用不立即回收。
- **触发**：卸载任一个已安装修订，然后在资源包页不再做任何会写索引的操作。
- **结论**：确认（代码注释与文档 `docs/operations/material-pack-audio.md:67` 都写明「上一状态引用的媒体会保留到下一次提交」，属有意设计，实际影响仅是延迟回收空间）。

### P08 主索引与 `.bak` 都读不出来时没有恢复入口，导入也被封死 — **确认**

- **peer 位置**：store 构造与导入入口
- **证据**：
  ```csharp
  // MaterialPackStore.cs:300-312
  try { backup = ReadState(StatePath + ".bak"); }
  catch (Exception e) when (e is IOException or JsonException or InvalidDataException)
  { if (!File.Exists(StatePath)) throw; }
  try { _state = ReadState(StatePath); }
  catch (Exception e) when (e is IOException or JsonException or InvalidDataException)
  { if (backup == null) throw; }
  ```
  ```csharp
  // PackScreen.cs:548-556 —— 打不开就既不显示也不让导入
  if (Store == null)
  {
      Reload();
      if (Store == null) { ShowToast(LoadError ?? "资源包尚未就绪。"); return; }
  }
  ```
- **复核**：主索引损坏且 `.bak` 也损坏（或主索引缺失而 `.bak` 损坏）→ 构造抛异常 → `OpenShared` 的 `_shared ??= new(...)` 不赋值，之后每次访问都重试并失败；`PackScreen.Store/State` 恒为 null，`Import()` 在 `Store == null` 分支直接返回，页面只有「重试」。没有任何「重置索引」入口，玩家只能清应用数据。
- **触发**：`state.json` 与 `state.json.bak` 同时被截断/损坏（异常断电、外部工具、迁移失败）。
- **结论**：确认。

### P09 内置音符预览遇到 `Texture2D` 资源时每次新建 Sprite 且从不销毁 — **确认**

- **peer 位置**：`PackMedia.LoadBuiltinNote`
- **证据**：
  ```csharp
  // PackMedia.cs:117-120
  Sprite sprite = AssetBundleUtility.LoadAsset<Sprite>(bundle, name);
  if (sprite != null) return sprite;
  Texture2D texture = AssetBundleUtility.LoadAsset<Texture2D>(bundle, name);
  return texture == null ? null : Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
  ```
  ```csharp
  // PackMedia.cs:298-311 —— Dispose 只销毁 _icons / _previewSprites，没有登记这条路径的 Sprite
  foreach (Sprite sprite in _icons.Values) { ... }
  ```
- **复核**：走 Texture2D 分支时新建的 Sprite 既不进 `_previewSprites` 也不进 `_icons`，`ReleasePreview`/`Dispose` 都不会销毁，`Sprite.Create` 的原生对象随之泄漏；纹理本身由 `AssetBundleUtility` 的 loader 缓存，不重复分配。
- **触发**：`PackPreviewPanel.OpenBuiltin`（`PackPanels.cs:177-191`）为 NOTES 类别遍历全部注册槽位（16 个非箭头槽 + 48 个方向箭头槽）并逐个调用；在设备上这些 `live/note/custom` 资源以 `Texture2D` 形式命中时（`longNoteLine`/`traceLine_eff`/`simultaneousLine` 这类裸贴图最可能），每打开一次内置音符预览就多出若干 Sprite，退出/重进后继续累积。
- **结论**：确认。

### P10 `SongPackageStorage.PlayHistoryPath` 抛异常，且 `catch` 里又求它的值，异常逃出 `LoadSummaries` — **确认**

- **peer 位置**：`SongPackageStorage` + 历史汇总
- **证据**：
  ```csharp
  // SongPackageStorage.cs:22-33 —— 新增：指针存在但目标不完整时直接抛
  public static string PlayHistoryPath => Path.Combine(ActivePlayerDirectory(RootDirectory), PLAY_HISTORY_FILE_NAME);
  ...
  if (!File.Exists(Path.Combine(directory, PLAY_HISTORY_FILE_NAME)))
      throw new InvalidDataException("Active player archive is missing.");
  ```
  ```csharp
  // CustomMusicScorePlayHistoryStorage.cs:84-93 —— catch 里再用一次同一属性
  try { return Cache.Load(CustomMusicScoreStorage.PlayHistoryPath); }
  catch (Exception exception)
  {
      Debug.LogWarningFormat("Failed to summarize ... path:{0} error:{1}",
          CustomMusicScoreStorage.PlayHistoryPath, exception.Message);   // 这里再次抛，且已不在 try 内
      return empty;
  }
  ```
- **复核**：`try` 体内第一次取 `PlayHistoryPath` 就抛出（发生在 `Cache.Load` 之前），被 `catch (Exception)` 捕获；随后 `catch` 处理器求 `Debug.LogWarningFormat` 的实参时第二次取同一属性再次抛出，异常从 `catch` 块向外传播，`LoadSummaries` 不再兜住。调用方 `HomeScreen.cs:1612`、`LibraryPresenter.cs:61` 拿到的是未捕获异常。
- **触发**：`PlayerArchives/active` 指针存在但指向的目录里没有 `PlayHistory.jsonl`（外部删除、恢复流程中途失败）。正常写入路径不会产生该状态（`PlayerProfileStore.Deletion.cs` 先建 `PlayHistory.jsonl` 再 `ActivateHistory` 写指针）。
- **结论**：确认（`catch` 处理器自身抛出是这条的关键，代码位置精确）。

### P11 曲库扫描与 v3→v4 升级在主线程为每个曲包解析整份 `sonolus-source.json` — **确认**

- **peer 位置**：`SongLibraryCache` + `SongPackageSource`
- **证据**：
  ```csharp
  // SongLibraryCache.cs:229 —— 每次 Scan 都读来源文件
  scoreKey,
  SongPackageSource.Read(entry));
  ```
  ```csharp
  // SongLibraryCache.cs:316 —— v3 快照升级时逐包走磁盘
  upgraded ? SongPackageSource.Read(entry) : record.Source()
  ```
  ```csharp
  // SongPackageSource.cs:62,83 —— 整份 JSON 解析，只为取顶层 server/name
  JObject sonolus = ReadRecord(package, SonolusLevelInstaller.SOURCE_FILE_NAME);
  return JObject.Parse(File.ReadAllText(path));
  ```
- **复核**：`Scan` 由 `Rescan`/`Track`/`EnsureLoaded`（首次 `Items()`）在同一线程（Unity 主线程）同步调用；`EnsureLoaded` 在 v3 快照上会 `ReadSnapshot` 后立刻 `Save()`（`:189`）。`ReadRecord` 先读 `web-source.json`，只有它不是有效来源时才读 `sonolus-source.json`；该文件带整份 `details`（Sonolus 关卡数据），`JObject.Parse` 会把整棵文档物化，而调用方只需要顶层的 `server`/`name`。单个文件上限 16 MiB。
- **触发**：曲库里有多条从 Sonolus 服务器导入、没有 web 来源的曲目时，首次进入曲库或点刷新/升级快照。
- **结论**：确认（绝对耗时取决于 `details` 大小；`SongPackageSource.ReadSavedLevel` 另有一处同类整份解析）。

### P12 `CommunityRanks.cs:84` 直连 `Resources.Load`，不在白名单，CI structure 红 — **确认**

- **peer 位置**：`CommunityRanks` + `Tools/verify-structure.ps1`
- **证据**：
  ```csharp
  // CommunityRanks.cs:84
  private static Dictionary<string, Entry> Entries => _entries ??= Parse(Resources.Load<TextAsset>(RESOURCE)?.text);
  ```
  ```powershell
  # Tools/verify-structure.ps1:272-293 —— 白名单里没有 CommunityRanks.cs
  $resourcesAllowlist = @{
      'Assets/Game/Runtime/OpenSekai.Game/Assets/ResourceCatalog.cs' = 'the typed catalog'
      ...
      'Assets/Game/Runtime/OpenSekai/App/UI/UiSound.cs' = 'interface sound clip named by its cue'
  }
  foreach ($file in Get-ChildItem -LiteralPath $runtimeRoot -Recurse -File -Filter '*.cs') {
      if ($resourcesAllowlist.ContainsKey($relative)) { continue }
      if (Select-String -LiteralPath $file.FullName -Pattern 'Resources\.Load(All|Async)?(<|\()' -Quiet) { $resourcesOffenders.Add($relative) }
  }
  ```
- **复核**：该文件的相对路径 `Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/CommunityRanks.cs` 不在 13 条白名单里，正则 `Resources\.Load(All|Async)?(<|\()` 能命中 `Resources.Load<TextAsset>(`，因此进入 `$resourcesOffenders` 并写入 `$issues`，脚本以失败退出。仓库里没有其他 `CommunityRanks` 相关的白名单/豁免机制。
- **触发**：跑 `pwsh -File Tools/verify-structure.ps1 -CheckAssemblies -RequireNoEmptyDirectories`。
- **结论**：确认（修法：走 `ResourceCatalog`，或把该文件连同理由加入 `$resourcesAllowlist`）。

---

## 我方独有（peer/C.md 无对应条目，请对方复核）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 混搭里编辑任一类别会静默清空该类的逐槽指定，界面无处查看/重建（文档 `material-pack-audio.md:53` 说法相反） | `App/UI/Packs/PackCategoryPage.cs:308-315`；旁证 `PackPanels.cs:169`、`PackPanels.cs:555-559` |
| 2 | P2 | 循环类音频槽只播 `loopFrames` 区间、WAV 前段永不播放；资源包页试听却播整段 | `App/Playback/MaterialAudioPreparation.cs:113-116`、`App/UI/Packs/PackMedia.cs:203-207` |
| 3 | P3 | `CheckPath` 用 `string.IsNormalized()`（Unicode NFC）当路径合法性检查，NFD 文件名的包整包被拒 | `Core/Packaging/MaterialPackManifest.cs:412-420` |
| 4 | P3 | 只写 `layout` 的 combo 组被拒，与「需要槽位或连击布局」文案矛盾（补 `"slots": {}` 才过） | `Core/Packaging/MaterialPackManifest.cs:143` |
| 5 | P3 | 清单字符串字段（displayName/version/预设名/组 id）无长度上限，媒体与清单文件却有上限 | `Core/Packaging/MaterialPackManifest.cs:429-437`，使用点 `:112`、`:191`、`:204` |
| 6 | P3 | 谱面 Ranked 查询的 10 分钟冷却也作用于「本地文件读不出」，第二次点击提示「刚收到服务器响应」 | `Infrastructure/Packages/ChartRankLookup.cs:79-106` |
| 7 | P3 | `SongPackageSource.Read` 吞掉全部解析异常，来源文件损坏时 Ranked 静默变 Unranked 并固化进快照 | `Infrastructure/Packages/SongPackageSource.cs:75-89` |
| 8 | P3 | 演示启动用 `catch (NullReferenceException)` 兜底，真 bug（含 `LiveSpriteSkin.Bind` 重复键）被降级成「演示暂时无法播放」 | `App/UI/Packs/PackDemo.cs:174-180` |

## 复核范围与局限

- 12 条全部回 HEAD 源码核对；引用的每个行号都在本轮重新读过。
- **P03 的「同一帧」**与 **P05 的「几百 MB」**是仅有的两处降级判定，理由分别是时序依赖与归档体积上限；两者都给出了相反方向的证据，不是凭印象降级。
- 未复核 peer 报告里可能与本模块相邻但不在 `peer/C.md` 内的条目（例如上一轮 D 模块的 `PlayerProfileStore` 条目）；`MaterialPackTexture`/`SafeZipExtractor` 的 Linux 分支只做了静态确认（不影响 Android 发行路径）。
