# 模块 G — 独立审查 G-R2（数据与契约视角）

审查范围：`c8a4891b..af6b4f73` 的模块 G（首页、曲库、服务器、剪辑、Android 插件），131 文件 / +15.6k。
方法：静态阅读 `.review/diffs/module-G.diff` 并按路径回到源码复核，报告行号一律为**当前源码行号**。
只读审查：未运行 Unity、未构建、未修改仓库。

## 汇总

| 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- |
| P1 | Android 文件选择在 worker 线程回调 Unity，导入/导出可能永不完成 | `Assets/Plugins/Android/com/opensekai/ShareExportHelper.java:93-115` | 中 |
| P2 | 索引残留但文件缺失的曲包：服务器页既不能下载也不能修好 | `App/UI/Server/SonolusLevelPage.cs:576`、`Infrastructure/Sonolus/SonolusLevelInstaller.cs:133` | 高 |
| P2 | 剪辑的起止时间不做范围校验，保存的区间与回放时实际区间不一致 | `App/UI/Clips/ClipsScreen.cs:450`、`Game/Live/Runtime/PracticePlayback.cs:94` | 高 |
| P3 | 服务器详情页每次打开都重写 rank 缓存并触发曲库重绘 | `Infrastructure/Sonolus/SonolusLevelInstaller.cs:248` | 高 |
| P3 | Next SEKAI 上架核验的翻页循环没有页数上限 | `Infrastructure/Sonolus/SonolusClient.cs:133` | 中 |
| P3 | 首页「次游玩」与个人信息卡「次游玩」口径不同 | `App/UI/Home/HomeScreen.cs:1640`、`HomePlayerCards.cs:195` | 高 |
| P3 | 剪辑页每次展示都在主线程重读三个文件 | `App/UI/Clips/ClipsScreen.cs:290` | 高 |
| P3 | 一条坏剪辑记录会让整份剪辑不可读且无法在界面内修复 | `Game/Shared/Playback/PracticeClipStore.cs:29` | 高 |
| P3 | 非「首页/段位/服务器」页面回到前台时把剪贴板检查丢掉 | `App/UI/ClipboardImport.cs:96` | 高 |
| P3 | 系统日志行数上限调大后每 500ms 全量重写整个文件 | `Game/Shared/Diagnostics/LocalLogs.cs:78` | 中 |
| P3 | 详情页刷新 Ranked 失败时异常逃出 `UniTaskVoid` | `App/UI/LibraryChartInfoPanel.cs:295` | 高 |
| P3 | 个人资料读取失败时成就/段位卡保留过期数字 | `App/UI/Home/HomeScreen.cs:1702` | 中 |

无 P0；本模块可发布，但建议修 P1 与两条 P2。

---

### [P1] Android 文件选择在 worker 线程回调 Unity，导入/导出可能永不完成

- **位置**：`Assets/Plugins/Android/com/opensekai/ShareExportHelper.java:93-115`（复制线程）、`:51-53`（`finish` → `UnityPlayer.UnitySendMessage`）；调用侧 `Assets/Game/Runtime/OpenSekai/App/Library/Storage/AndroidDocumentPicker.cs:24-41`、`Assets/Game/Runtime/OpenSekai/App/UI/LibraryImport.cs:54-70`
- **证据**：
  ```java
  new Thread(() -> {
      ...
      request.finish("success:" + temporary.getAbsolutePath());   // → UnityPlayer.UnitySendMessage
      ...
  }, "OpenSekaiDocumentCopy").start();
  ```
  ```csharp
  java.CallStatic(method, arguments(receiver.name));
  return await _active._result.Task;      // 只有 OnDocument 会完成它
  ```
- **触发**：Android 真机上点「导入 → 选择曲包」、导出备份、导出日志，选完文档（成功或失败）都会走这条 `UnitySendMessage`。
- **影响**：若 Unity 6 拒绝/丢弃非主线程的 `UnitySendMessage`（官方文档与多数版本实现都要求主线程），则 `_result.Task` 永不完成：导入对话框一直停在「正在导入」，且 `AndroidDocumentPicker._active` 不会被清空，之后每次选择文件都抛「已有文件选择操作正在进行。」，直到杀进程。曲包导入、备份导入导出、日志导出三条路径同时受影响。
- **置信度**：中 — 缺少一块信息：需要真机（ARM64/IL2CPP，Unity 6000.6.7f1）确认该版本 `UnitySendMessage` 是否接受后台线程调用；旧实现是在 `OnActivityResult`（主线程）里同步复制后回调的。
- **建议**：复制仍在后台线程做完，结果用 `activity.runOnUiThread(() -> request.finish(...))` 回主线程再 `UnitySendMessage`；并在 C# 侧给 `_result.Task` 加超时/页面销毁时的兜底，避免 picker 永久 busy。
- **需实测**：是。Android 真机，导入一次 .oskp、导出一次备份、导出一次日志。

### [P2] 索引残留但文件缺失的曲包：服务器页既不能下载也不能修好

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Server/SonolusLevelPage.cs:576`（游玩用 `FindInstalled`）、`:613-619`（已下载则拒绝下载）；`Assets/Game/Runtime/OpenSekai/Infrastructure/Sonolus/SonolusLevelInstaller.cs:125-131`（新加的 `FindPlayableInstalled` 注释说明这种状态）、`:133-145`（`StateOf` 只看索引与哈希）
- **证据**：
  ```csharp
  // SonolusLevelInstaller.cs:125
  // A manifest can outlive a deleted score or audio file. Keep the index entry so publication
  // can replace the broken package, but treat it as a miss for actual playback and download.
  internal SongPackage FindPlayableInstalled(...)   // 只用于 InstallAsync/FindCurrentPackage
  ```
  ```csharp
  // SonolusLevelPage.cs:576
  string installed = Screen.Installer.FindInstalled(_session.Address, _level.Name);
  if (installed != null) { ... Screen.RequestPlay(installed, _level.Title); return; }
  ```
  ```csharp
  // SonolusLevelPage.cs:613
  if (state == SonolusInstallState.Installed) { ... ShowToast("曲包已在曲库中"); return; }
  ```
- **触发**：曲包目录里 `level-data.json.gz` / 音频被系统清理、外部删除或写入中断（`TryGetEntry` 只校验 `manifest.json` 存在），随后从服务器页打开该谱面。
- **影响**：`StateOf` 仍返回 `Installed` → 「下载/更新」被拦成「已下载」并弹「曲包已在曲库中」；而「游玩」走 `FindInstalled`，直接把坏目录交给 `PlayService` → 加载失败结果页。玩家在服务器页无法自愈（只能先回曲库删除这个已不可玩的曲包，且曲库是否列出它取决于 `HasScore/HasAudio`），与该改动自己写下的「treat it as a miss for actual playback and download」相反。
- **置信度**：高（源码路径完整；未实测的是曲库是否会列出这种半坏曲包）。
- **建议**：`SonolusLevelPage.Play()` 与 `UpdateActions`/`Download()` 统一改用 `FindPlayableInstalled`/`StateOf` 的可玩判断，把「索引在、文件缺失」当作 Missing 处理（同时保留索引给发布流程替换）。
- **需实测**：是。装一个 Sonolus 曲包后删掉其谱面文件，再打开该谱面详情页。

### [P2] 剪辑的起止时间不做范围校验，保存的区间与回放时实际区间不一致

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Clips/ClipsScreen.cs:450-486`（`SaveClip`）、`:621-650`（`TryRead`）、`Assets/Game/Runtime/OpenSekai/App/UI/PracticeForm.cs:61-67`（`ReadRange` 只比较 from/to 大小）、`Assets/Game/Runtime/OpenSekai/Game/Live/Runtime/PracticePlayback.cs:94-101`（回放时夹取）
- **证据**：
  ```csharp
  // PracticeForm.ReadRange：只做 from < to，不校验正负或谱面长度
  double start = string.IsNullOrWhiteSpace(from) ? 0d : Seconds(from);
  double? end = string.IsNullOrWhiteSpace(to) ? null : Seconds(to);
  if (end.HasValue && end.Value <= start) throw new FormatException("结束时间必须晚于开始时间。");
  ```
  ```csharp
  // PracticePlayback.Restart：静默夹到练习窗口
  double start = Math.Max(_plan.StartSeconds, MinimumSeconds);
  double end = Math.Min(_plan.EndSeconds ?? MaximumSeconds, MaximumSeconds);
  Completed = end <= start;
  ```
- **触发**：在剪辑编辑器的起止框里输入超出谱面的时间（例如 120 秒的谱面填 `500` 或 `-30`），或把开始填到谱尾之后，「保存剪辑」→ 「开始练习」。
- **影响**：保存成功并显示「已保存剪辑」，列表里显示一个巨大/负的区间；点开始时该剪辑要么立刻 `Completed`（`_hold()`，看起来像卡住/秒退），要么只播一个被截断的片段。保存的数据与回放语义不一致，且没有任何提示，玩家会以为剪辑坏了。
- **置信度**：高（纯算术路径，无需特殊设备）。
- **建议**：`SaveClip` 在保存前用当前谱面的可练习区间（与 `PracticePlayback` 相同的 min/max）夹取或拒绝，并在编辑器里提示「超出席面范围」；`PracticeClipStore` 落盘时再做一次防御性校验。
- **需实测**：是（编辑器内即可复现：曲库 → 剪辑 → 超范围时间 → 保存 → 开始练习）。

### [P3] 服务器详情页每次打开都重写 rank 缓存并触发曲库重绘

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Sonolus/SonolusLevelInstaller.cs:233-250`（`ObserveRankAsync`）、`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/ChartRankCache.cs:137-160`（`Read`/`Save`）、`Assets/Game/Runtime/OpenSekai/App/UI/LibraryPresenter.cs:75-85`（`OnRankChanged`）
- **证据**：
  ```csharp
  var prior = ChartRankCache.Read(key);            // 命中 _loaded 字典，返回同一实例
  ...
  if (ReferenceEquals(ChartRankCache.Read(key), prior))   // 没有并发写时恒真
      ChartRankCache.Save(key, ChartRankCache.FromLevel(server, level, ranked ? hash : null));
  ```
  ```csharp
  internal static void Save(string key, Verdict verdict) {
      _loaded[key] = verdict;                             // 换新实例
      try { AtomicFile.WriteAllText(PathOf(key), ...); }  // 每次落盘
      Changed?.Invoke(key);
  }
  ```
- **触发**：每次从服务器列表打开一个「已安装且已核验」谱面的详情页（`SonolusLevelPage.LoadDetailsAsync` → `ObserveRankAsync`）。
- **影响**：无变化也重写 `ChartRanks/<key>.json` 并广播 `Changed`；曲库若正按「Ranked 状态」分组，`OnRankChanged` 会执行整表 `Render()`。属于可避免的磁盘写入与整页重绘（在只做了「看详情」的操作时）。
- **置信度**：高。
- **建议**：先比较新旧 verdict 的关键字段（Ranked/Level/ScoreKey/DataHash），相同就不 Save、不广播。
- **需实测**：否（代码路径确定）。

### [P3] Next SEKAI 上架核验的翻页循环没有页数上限

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Sonolus/SonolusClient.cs:128-149`
- **证据**：
  ```csharp
  for (int page = 0; ; page++)
  {
      var result = await ListLevelsAsync(query, page, cursor, token);
      ...
      if (!result.HasMoreAfter(page)) break;
      cursor = result.Cursor;
      if (result.UsesCursor && !cursors.Add(cursor)) throw ...;
  }
  ```
- **触发**：`coconut.sonolus.com/next-sekai` 返回异常的分页信息（`pageCount` 很大而每页都没有目标谱面，或服务端行为变化），打开任一 Next SEKAI 谱面详情。
- **影响**：会按页持续发请求（每页 20s 超时），详情页长时间停在加载；虽然主机名被 `NextSekaiLevelId` 限定为固定发布方，仍是一个没有上界的网络循环。
- **置信度**：中（取决于服务端返回，无法在本地复现）。
- **建议**：加页数上限（例如 50 页）或总耗时上限，超限按「未上架/暂时无法确认」结束。
- **需实测**：否。

### [P3] 首页「次游玩」与个人信息卡「次游玩」口径不同

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1629-1651`（曲库卡：只累加**仍在曲库中**的曲包的 `summary.PlayCount`）、`:1680`（个人信息卡：`store.ReadHistory(0, 1).TotalCount` 全量）；文案分别在 `App/UI/Home/HomeCards.cs:287` 与 `App/UI/Home/HomePlayerCards.cs:195`
- **证据**：
  ```csharp
  for (int i = 0; i < items.Count; i++)
      if (history.TryGetValue(item.ScoreKey, out var summary)) plays += summary.PlayCount;
  ...
  using (FrameSpans.Measure("profile.history")) plays = store.ReadHistory(0, 1).TotalCount;
  ```
- **触发**：删掉或换掉任何一个曾经游玩过的曲包，再回首页对比「游玩」页的曲库卡与「个人」页的个人信息卡。
- **影响**：两张卡都写「次游玩」，但数字不同（历史里还有已删除曲包的记录）。玩家会认为统计坏了；跨两页对不上，也没有任何说明。
- **置信度**：高。
- **建议**：曲库卡的计数改成「曲库内曲包的游玩次数」并在文案里写清，或两处统一用全量历史数。
- **需实测**：否。

### [P3] 剪辑页每次展示都在主线程重读三个文件

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Clips/ClipsScreen.cs:157-175`（`PrepareContent`）、`:290-346`（`ReadSavedClips`/`Reload`）
- **证据**：
  ```csharp
  private static SavedClips ReadSavedClips(PracticeClipStore clips, PracticeTemplateStore templates)
  { saved.Records = clips.Load().OrderBy(...).ToArray(); saved.Templates = templates.Load(); ... }
  ...
  try { _items = _loadItems?.Invoke() ?? Array.Empty<SongPackageItem>(); }  // Reload() 里同步读曲库
  ```
- **触发**：每次进入/返回剪辑页（`SetPresented(true)` → `Reload(...)`），以及每次保存/删除剪辑后的 `Reload()`。
- **影响**：`practice-clips.json`、`practice-templates.json` 和整份曲库列表都在主线程重新解析；剪辑/曲包多时是一次可感知的长帧。首次 `ReadEntryAsync` 用了 `Task.Run`，但 `Reload()` 又同步做了一遍，等于白做了后台读。
- **置信度**：高。
- **建议**：把 `Reload()` 常态路径改成复用 `_entryRead`/缓存，只在保存后做增量更新。
- **需实测**：否（用大量剪辑可放大）。

### [P3] 一条坏剪辑记录会让整份剪辑不可读且无法在界面内修复

- **位置**：`Assets/Game/Runtime/OpenSekai/Game/Shared/Playback/PracticeClipStore.cs:29-36`（`ReadClips` 一条不合格即抛）、`:38-48`（`Save` 先读后写）、`App/UI/Clips/ClipsScreen.cs:301-318`（只在界面报「剪辑数据无法识别」）
- **证据**：
  ```csharp
  if (clips == null || clips.Exists(c => c?.Template == null || string.IsNullOrEmpty(c.Id) || string.IsNullOrEmpty(c.ChartKey)))
      throw new InvalidDataException("无法读取已保存的剪辑。");
  ```
  ```csharp
  public void Save(PracticeClip clip) { lock (...) { var clips = ReadClips(); ... } }   // 同样会抛
  ```
- **触发**：文件里出现一条 `template` 为 null 或 `id/chartKey` 为空的记录（旧版本字段、手工编辑、外部同步工具截断）。
- **影响**：剪辑列表显示为空 + 一条错误提示；此时「保存剪辑」也必然失败（`ReadClips` 抛 `InvalidDataException`，被 `StorageError` 静默成「剪辑保存失败」），玩家无法新增也无法删除那条坏记录，只能清数据。
- **置信度**：高（代码路径确定；触发需要坏数据）。
- **建议**：读取时跳过坏记录并记录警告（保留可读部分），或提供「清理损坏剪辑」的修复动作；`Save` 写盘前只对本次要写的对象校验。
- **需实测**：否。

### [P3] 非「首页/段位/服务器」页面回到前台时把剪贴板检查丢掉

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/ClipboardImport.cs:96-104`
- **证据**：
  ```csharp
  Place place = Where();
  if (place == Place.Waiting) return;
  _pending = false;                          // 先消费
  if (place != Place.Elsewhere && ...DetectClipboard) Look();   // Elsewhere 直接丢弃，不读
  ```
- **触发**：在曲库/剪辑/商店/个人信息页时切换出去复制一个段位或谱面链接，切回游戏（`OnApplicationFocus` 置 `_pending`），此时 `Where()` 返回 `Elsewhere`；随后回到首页。
- **影响**：这次粘贴永远不会被提示（`_pending` 已清、`SEEN_KEY` 未写），要再切一次前后台才会检查。与类注释「Looks at the clipboard as the game opens and each time it comes back to the front」不符。
- **置信度**：高。
- **建议**：`Elsewhere` 时不要清 `_pending`（保持到能提示的页面），或回到首页时重新置位。
- **需实测**：是（Android 真机切前后台）。

### [P3] 系统日志行数上限调大后每 500ms 全量重写整个文件

- **位置**：`Assets/Game/Runtime/OpenSekai/Game/Shared/Diagnostics/LocalLogs.cs:78-96`（`Flush` 全量 `File.WriteAllLines`）、`:189-205`（`Timer` 500ms）、`:162-165`（上限可设到 100000 行）
- **证据**：
  ```csharp
  snapshot = _lines.ToArray();
  _dirty = false;
  try { AtomicFile.Write(_path, temp => File.WriteAllLines(temp, snapshot)); }   // 整个文件
  ...
  _timer = new Timer(_ => TryFlush(file), null, 500, 500);
  ```
- **触发**：把「系统日志行数」调到上限，并在有大量日志（例如其他模块每帧 `Debug.Log`）时。
- **影响**：每 500ms 重写一份数 MB 的日志文件（写临时文件 + 替换），持续的后台 IO 与闪存写入，低端机上会与主线程抢 IO。默认 2000 行时无感。
- **置信度**：中（是否真的到 100k 取决于玩家设置与日志量）。
- **建议**：改为追加写 + 只在上限溢出时截断重写，或按大小滚动。
- **需实测**：是（真机 + 上限设置）。

### [P3] 详情页刷新 Ranked 失败时异常逃出 `UniTaskVoid`

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/LibraryChartInfoPanel.cs:295-318`
- **证据**：
  ```csharp
  _refresh = LibraryWidgets.PillButton("RefreshRank", body, REFRESH_LABEL, () => RefreshRankAsync().Forget(), ...);
  ...
  try { RankCheck result = await _checkRank(item); problem = result.Reason; }
  finally { _refreshing.Remove(key); if (...) { UpdateRefreshButton(); ShowRank(problem); } }
  ```
- **触发**：`ChartRankLookup.CheckAsync` 抛出 `SonolusException` 之外的异常（例如本地谱面读取时的 `CryptographicException`、意外的 `ArgumentNullException`）。
- **影响**：卡片只显示「暂时无法更新」，同时 `UniTaskVoid` 的未观察异常会在日志里刷一条错误；没有「重试」提示，玩家只能反复点。
- **置信度**：高（`finally` 不吞异常是确定的）。
- **建议**：加 `catch (Exception)`，把失败原因写进 `problem` 并允许重试。
- **需实测**：否。

### [P3] 个人资料读取失败时成就/段位卡保留过期数字

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1702-1707`
- **证据**：
  ```csharp
  catch (Exception exception)
  {
      _view.SetShopStatus("余额读取失败");
      _view.SetProfile(new HomeProfileSummary(...));
  }   // SetDanStatus / SetAchievementStatus 没有重置
  ```
- **触发**：`store.ReadAchievements()` 或 `ReadDanDefinitions()` 抛异常（文件损坏、被占用），而 `Read()` 在此之前已成功。
- **影响**：金币与 Profile 卡显示失败提示，但「成就」卡仍显示上一次会话/上一次刷新的「可领取 N」数字，点击进去却是空的。
- **置信度**：中（取决于失败发生的位置）。
- **建议**：异常分支同时重置成就与段位状态文案。
- **需实测**：否。

---

## 覆盖与未读

**逐行走查（含回源码复核）**：
`Infrastructure/Sonolus/{SonolusClient,SonolusLevelInstaller,SonolusModels,SonolusServerAddress,SonolusText}.cs`；
`Infrastructure/Packages/{ChartRankCache,ChartRankLookup}.cs`；`Infrastructure/Charts/NextRushChartLoader.cs`（改动的两段：舞台/高度预检、`ScoringHoldChains`、`guideLeadIn`、`FollowsNoteChain`）；
`App/UI/Clips/{ClipsScreen,ClipsView,ClipRangePicker}.cs`；`App/UI/PracticeForm.cs`；
`Game/Shared/Playback/{PracticePlan,PracticeSequence,PracticeTemplate,PracticeTemplateStore,PracticeClipStore,RankingSettlement,PlayResult}.cs`；
`Game/Live/Runtime/{PracticePlayback,SoloLiveController.Practice}.cs`；
`App/UI/Server/{ServerScreen,ServerListPage,SonolusLevelPage,SonolusBrowsePage,SonolusSearchPanel,SonolusLevelTile}.cs`；
`App/UI/{ServerChartDownloads,LibraryImport,ClipboardImport,LibraryChartInfoPanel,VirtualListView,GlyphWarmCache,LocalLogExport,LocalLogPanel}.cs`；
`Game/Shared/Diagnostics/LocalLogs.cs`；`App/Diagnostics/LongFrameLog.cs`（安装/卸载与计时分支）；
`App/UI/Home/{HomeScreen,HomeView,HomePageScreen,HomeCards}/` 的数据与导航部分；`App/UI/Library{Presenter,View,Model,Modes,Screen}.cs`；
`Plugins/Android/com/opensekai/{ShareExportHelper,MiniWebView,ChartBrowserActivity}.java`；
`App/Bootstrap/LibraryEntryPoint.cs`、`Game/Shared/UI/{UiPalette,UiThemeCatalog}.cs`、`App/Library/Storage/{AndroidDocumentPicker,ProfileBackupPicker}.cs`。

**略读（只看 diff 结构，未逐行审）**：`Home/{HomeClipArt,HomeMultiplayerCard,HomeRankingSky,HomeShopArt,HomeSplash,HomeTheme,BrandSprites,BrandEmblem}.cs`、`LibraryShapes.cs`、`VectorGraphic.cs`、`VectorMesh.cs`、`RateBadge.cs`、`LibraryBadges.cs`、`LibraryActionRow.cs`、`LibraryRankRulesPanel.cs`、`LibraryModal.cs`、`UiPaletteTint.cs`、`Shared/Diagnostics/{LiveTrace,FrameSpans,LatencyCapture,AudioMixProbe}.cs`、`App/Diagnostics/PerformanceHud.cs`、`App/UI/LibrarySettingsPanel.cs`（仅音量/持久化相关行）、`App/UI/LocalLogPanel.cs`、`Game/Shared/Playback/{DanLiveSong,PracticeMarkerStore}.cs`、`Screens/{EntryPoint,SceneManager,ScreenStackService}.cs`、`Platform/{NativeInput,FramerateUtility}.cs`。

**未读**：`Assets/Tests/**` 的 11 个测试文件只看了文件名与 `NextRushChartLoaderTests`/`SonolusInstallIndexTests` 的断言意图，未逐条核对覆盖；`HomeClipArt/HomeShopArt/VectorMesh` 这类纯绘制代码完全跳过（判定为视觉，不属本视角）。

**剩余风险**：
1. 我按「数据与契约」视角审，**判定/计分/渲染**的正确性由其他审查员覆盖；`NextRushChartLoader.ScoringHoldChains` 的链归属规则我只核对了引用完整性（`byHead`/`_graphBars`/`_incomingBars` 查表不会 NRE），没有验证它对判定的实际影响。
2. 服务器字段映射只核对了「引擎识别 → 预检 → 安装 → rank 写入」这条链；Sonolus 协议的其他字段（leaderboard/record、`Searches` 的 `multi`/`select` 值回传）只看了 `SonolusSearchPanel` 的查询构造，未对照真实服务器响应验证。
3. Android 侧只做静态判断，`UnitySendMessage` 的线程约束与 `getExternalFilesDir`/`persistentDataPath` 的实际规范化路径必须在真机确认。
4. 本地化：`SonolusText` 新增的两张发布方翻译表是按「显示文本」匹配的，我只确认了查询用的是原始 `Query`/`Name`（不会把中文回传给服务器），没有核对是否会把用户标签文本误翻（如标签恰好叫 "Rating"）。
