# 模块 G 审查报告（独立审查员 G-R1）

审查范围：`c8a4891b..af6b4f73` 的模块 G（首页 / 曲库 / 服务器 / 剪辑 / Android 插件），131 文件。
主视角：运行时正确性与状态机（分页与相机/canvas 配对、曲库初始化与虚拟列表、Sonolus 请求的取消/超时/并发、剪辑的播放/区间/传递/退出、JNI 线程与生命周期、剪贴板识别、返回键与场景切换）。
方法：只读静态审查；diff 分块读 + 回到源码核对行号。未运行 Unity、未构建。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | P1 | Android 文档导入/备份恢复的回调从后台线程发 `UnitySendMessage`，任务可永久挂起 | `Assets/Plugins/Android/com/opensekai/ShareExportHelper.java:52`、`:93` | 中 |
| 2 | P2 | 首页卡片 hand-over 无异常兜底：一次异常即把 `_navigating` 永久钉死，返回键失效 | `App/UI/Home/HomeScreen.cs:700`、`:1420` | 中 |
| 3 | P2 | `PlayExit` 的 `onCovered` 只挂在 `WithOnComplete`，`SetPresented` 里的 `TryCancel` 会把它丢掉 | `App/UI/Clips/ClipsScreen.cs:219`、`:181`；`App/UI/Server/ServerScreen.cs:163`、`:112` | 中 |
| 4 | P2 | 首页在等待封面（`_showHomeWhenReady`）期间整帧提前 return，返回键与剪贴板在这段时间内不工作 | `App/UI/Home/HomeScreen.cs:1387` | 高 |
| 5 | P3 | 剪辑页开局只有两种异常会清理静态交接槽，其它异常会把旧 draft 留给下一次回曲库 | `App/UI/Clips/ClipsScreen.cs:552`、`:571` | 中 |
| 6 | P3 | 剪贴板「已看过」指纹在判断是否提示之前就落盘，导致一次误判永久吞掉同一分享文本 | `App/UI/ClipboardImport.cs:121` | 高 |
| 7 | P3 | Sonolus 请求轮询每帧解析 `Content-Length`（分配字符串）并回调进度，大文件下载期间持续 GC | `Infrastructure/Sonolus/SonolusClient.cs:330` | 高 |
| 8 | P3 | 服务器谱面页的详情加载只识别 `SonolusException`，其它异常让状态面板永远停在「正在加载」 | `App/UI/Server/SonolusLevelPage.cs:400` | 中 |

模块结论：**修完 #1/#2 可发布**。首页/曲库/剪辑的状态机整体是有意设计、注释与实现基本一致的（相机与 canvas 的 12.1 约定、虚拟列表回收、Sonolus 的取消与超时都做了）；风险集中在「异常路径把状态机钉死」和「JNI 回调线程」两类，而不是主流程算错。

---

### [P1] Android 文档导入/备份恢复的回调从后台线程发 `UnitySendMessage`，任务可永久挂起

- **位置**：`Assets/Plugins/Android/com/opensekai/ShareExportHelper.java:52`（`UnitySendMessage`）、`:93`（`new Thread`）、`:79`（`OnActivityResult`）；接收端 `Assets/Game/Runtime/OpenSekai/App/Library/Storage/AndroidDocumentPicker.cs:34`、`:44`
- **证据**：
  ```java
  // ShareExportHelper.java:91-96（OnActivityResult 内，主线程分支之后）
  new Thread(() -> {
      ...
      request.finish("success:" + temporary.getAbsolutePath());   // -> UnitySendMessage
  }, "OpenSekaiDocumentCopy").start();
  // ShareExportHelper.java:51-53
  void finish(String result) { UnityPlayer.UnitySendMessage(object, method, result); }
  ```
  ```csharp
  // AndroidDocumentPicker.cs:33-34
  java.CallStatic(method, arguments(receiver.name));
  return await _active._result.Task;        // 只有 OnDocument 回调才能完成
  ```
- **触发**：Android 上点曲库「导入」选一个 `.oskp/.zip`，或「恢复存档」选一个备份文件（`OpenSongPackage` / `OpenPlayerBackup` / `SaveAndShare` 三条路径都会走 `OnActivityResult` 的文件复制分支）。此前这一整段复制是在 `OnActivityResult`（主线程）里同步做完再回调；本次把复制挪到 `new Thread` 后，`UnitySendMessage` 也随之在非主线程调用。
- **影响**：Unity 明确要求 `UnitySendMessage` 只在主线程调用。回调被丢/延迟时，`PickAsync` 的 await 永不返回：导入界面没有进度也没有报错，`_active` 也不清空（`finally` 不执行），随后任何导入都抛「已有文件选择操作正在进行。」，只有重启游戏才能恢复；部分机型/Unity 版本上还可能直接崩在 JNI 边界。备份恢复同理。
- **置信度**：中。代码路径确凿；缺的是真机验证「非主线程 `UnitySendMessage` 在这版 Unity/Android 上是否被静默丢弃」。取消路径（`RESULT_CANCELED`）仍在主线程回调，所以只有「选中了文件」才会踩到。
- **建议**：复制线程只做 IO，完成后把结果投递回主线程再 `UnitySendMessage`（`activity.runOnUiThread(...)` 或 `AndroidJavaProxy` + 主线程队列）。
- **需实测**：是。Android 真机，导入一个 100 MB 级曲包与一个存档备份，看回调是否到达。

### [P2] 首页卡片 hand-over 无异常兜底：一次异常即把 `_navigating` 永久钉死，返回键失效

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:700`（`PrepareHomePage` 的 `_openingDestination` 分支）、`:1420`（`if (_navigating) return;`）；`App/UI/Home/HomeView.cs:352`（`PlayExpand` 里 `Interactable = false`）；`App/UI/Clips/ClipsScreen.cs:163`、`:197`
- **证据**：
  ```csharp
  // HomeScreen.cs:714-722
  if (_cardCovered && ready) {
      HideHome();
      using (FrameSpans.Measure("present", screen.GetType().Name)) screen.SetPresented(true, true);
      _navigating = false;          // 只有走到这里才复位
      ...
  }
  // HomeScreen.cs:1420
  if (_navigating) return;          // 复位之前，返回键在这里被吞掉
  ```
  ```csharp
  // ClipsScreen.cs:163 / :197 —— SetPresented 里同步取 Task 结果
  var saved = _layoutRead.GetAwaiter().GetResult();
  var saved = _entryRead?.GetAwaiter().GetResult();
  ```
- **触发**：点「剪辑」或「服务器」卡片（`PlayExpand` 已把 home 设为不可交互、卡片已铺满整屏）之后，目标页在 `PrepareSelectedEntry`/`SetPresented` 里抛异常：例如剪辑页的 `_layoutRead`（`Task.Run(ReadSavedClips)`）以非 `StorageError` 异常结束，`GetResult()` 在**主线程**把它重新抛出，异常从 `Update → PrepareHomePage → SetPresented` 逃出。
- **影响**：`_navigating` 停在 `true`，`_view.Interactable` 停在 `false`：页面停在「卡片盖满屏、什么都点不动」的状态，且每帧 `Update` 都在返回键处提前 return，**连返回键也救不回来**（只有杀进程）。这是把「一个读文件失败」放大成整页死锁。
- **置信度**：中。异常逃出→死锁这条链是确定的；缺的是「哪种真实数据能让 `ReadSavedClips` 抛非 `StorageError` 异常」的具体样本（`ReadSavedClips` 已捕获 `IOException/UnauthorizedAccess/InvalidData/Json/Format/Argument`）。
- **建议**：`PrepareHomePage` 的 selected 分支整体包 try/catch，失败时回到 `ShowSettledHome` 并重置 `_navigating`/`_view.Interactable`；页面的 `GetAwaiter().GetResult()` 改成判 `Task.IsFaulted` 走错误分支。
- **需实测**：否（静态可判），但要构造一次损坏的 `PracticeClip` 存档验证恢复路径。

### [P2] `PlayExit` 的 `onCovered` 只挂在 `WithOnComplete`，`SetPresented` 里的 `TryCancel` 会把它丢掉

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Clips/ClipsScreen.cs:219`（`PlayExit` 建 motion）、`:181`（`SetPresented` 里的 `_curtainMotion.TryCancel()`）；`App/UI/Server/ServerScreen.cs:163`、`:112`
- **证据**：
  ```csharp
  // ClipsScreen.cs:223-231
  _curtainMotion = LMotion.Create(0f, 1f, ...)
      .WithOnComplete(() => { _curtainMotion = default; onCovered?.Invoke(); })   // 只有 onComplete
      .Bind(...);
  // ClipsScreen.cs:181-183（SetPresented 任意时刻都会执行）
  _curtainMotion.TryCancel();
  _curtainMotion = default;
  ```
- **触发**：退场动画（`ReturnFromClips`/`ReturnFromServer`，`_navigating = true` 且 `onCovered` 里才把 `_navigating` 复位）进行中，任何一次 `SetPresented(false/true)`：例如顶层工具方法 `ShowSettledHome`/`ShowHomeImmediately`/`ShowServerImmediately`（`HomeScreen.cs:198`、`:253`、`:261` 等）被调用，或后续新代码在退场里插入 `SetPresented`。
- **影响**：`onCovered` 不执行 → `_navigating` 永远为 true、`_view.PlayCollapse` 不启动 → 与上一条同样的死锁（页面停在盖上状态，返回键被 `if (_navigating) return` 吞掉）。
- **置信度**：中。机制确定；我**没找到**玩家自然操作触发的入口（现有玩家路径里 `SetPresented` 都在 `onCovered` 之内），所以标 P2 而非 P1。
- **建议**：给 `PlayExit` 的 motion 加 `.WithOnCancel(() => onCovered?.Invoke())`，或把 `_navigating` 的复位放到 `PlayExit` 的 finally/超时里。
- **需实测**：否。

### [P2] 首页在等待封面（`_showHomeWhenReady`）期间整帧提前 return，返回键与剪贴板在这段时间内不工作

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1387`（`Update` 开头）、`:577`（`StartWithoutIntro`）、`:1750`（`LoadJacketsAsync` 末尾置 `_homeJacketsReady`）
- **证据**：
  ```csharp
  // HomeScreen.cs:1385-1391
  private void Update() {
      if (_showHomeWhenReady) {
          if (_homeJacketsReady) ShowSettledHome(refreshSummary: false);
          return;                       // 返回键/剪贴板处理在这行之后
      }
      ...
      if (!NativeInput.BackPressedThisFrame || ...) return;
  ```
- **触发**：`PlayStartupAnimation = false` 的冷启动（`settings.PlayStartupAnimation` 为 false 时走 `StartWithoutIntro`）。这段时间里要从磁盘读最多 8 张封面并做缩略图/取色（工作线程），`_homeJacketsReady` 才会置位。
- **影响**：首页出现前的这段时间（低端机/首次启动可达数百毫秒，读封面失败或缩略图目录不可用时更久）返回键完全无效、剪贴板识别不跑。玩家感知为「启动后一小段时间按返回没反应」。若 `LoadJacketsAsync` 因任何非 `OperationCanceledException` 提前中断（`_thumbnails.LoadAsync` 内部已吞异常，所以概率低），首页将**永不出现**且返回键永远无效——这是本条的放大器。
- **置信度**：高（代码顺序确定）；「首页永不出现」的分支置信度低。
- **建议**：`_showHomeWhenReady` 分支里仍执行返回键与剪贴板处理，或给等待加超时兜底（超时直接 `ShowSettledHome`）。
- **需实测**：是。关闭启动动画的冷启动，连按返回键。

### [P3] 剪辑页开局只有两种异常会清理静态交接槽，其它异常会把旧 draft 留给下一次回曲库

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Clips/ClipsScreen.cs:552`（`ClipsReturnHandoff.Await(draft)`）、`:571`（catch 过滤）、`:658`（`RestoreClipsAfterPractice` 消费点，在 `HomeScreen.cs`）
- **证据**：
  ```csharp
  // ClipsScreen.cs:552-579
  ClipsReturnHandoff.Await(draft);
  try { ... await _playback.StartAsync(request, cancel.Token, ShowToast); if (!result.Started) { ClipsReturnHandoff.Forget(); ... } }
  catch (Exception exception) when (exception is FormatException or ArgumentException) { ClipsReturnHandoff.Forget(); ... }
  catch (OperationCanceledException) { ClipsReturnHandoff.Forget(); }
  // 其它异常（IOException/InvalidDataException/InvalidOperationException…）不清理静态槽
  ```
- **触发**：`PlayService.StartAsync` 抛出 `FormatException/ArgumentException/OCE` 之外的异常（开局的谱面/音频读取失败、包被删等）。
- **影响**：静态 `_draft` 残留；下一次回到 Library 场景时 `HomeScreen.RestoreClipsAfterPractice()` 会把剪辑页直接打开在那份旧 draft 上，并且 `draft.SaveOnReturn` 为 true 时会**自动保存**一个玩家这次并没有确认的区间（`Restore` → `if (draft.SaveOnReturn) SaveClip();`）。异常本身已被 `UniTaskVoid` 记日志，玩家看到的却是「练习没开始，回来时被带到剪辑页并多了一条剪辑」。
- **置信度**：中。异常种类取决于 `PlayService`，我只确认了过滤范围。
- **建议**：用 `try/finally` 无条件 `ClipsReturnHandoff.Forget()`，只在成功开局时保留。
- **需实测**：否。

### [P3] 剪贴板「已看过」指纹在判断是否提示之前就落盘，导致一次误判永久吞掉同一分享文本

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/ClipboardImport.cs:121`（写 `PlayerPrefs`）、`:136`、`:146`（两处「本来也不会提示」的早退）
- **证据**：
  ```csharp
  // ClipboardImport.cs:120-122
  string fingerprint = Fingerprint(text);
  if (PlayerPrefs.GetString(SEEN_KEY, string.Empty) == fingerprint) return;
  PlayerPrefs.SetString(SEEN_KEY, fingerprint);      // 先记账
  ...
  if (IsSaved != null && IsSaved(definition)) return;                                   // 已保存段位
  if (SonolusLevelInstaller.Shared.FindPlayableInstalled(address, name) != null) return; // 已安装谱面
  ```
- **触发**：复制一份谱面链接 → 当时曲包里已有该谱面（所以不提示，但指纹已记账）→ 之后删掉该曲包 → 再次从同一链接复制/回到游戏，**不再提示**。段位同理（先保存再删、或别人替你保存过）。
- **影响**：分享链接的「一次性」判定比设计意图更严：账记在「看过的文本」上，而设计意图是「提示过的文本」。玩家会觉得链接识别时灵时不灵。
- **置信度**：高。
- **建议**：只在真正弹出提示（`Ask`）之后再写指纹；或把指纹与「是否提示过」分开存。
- **需实测**：否。

### [P3] Sonolus 请求轮询每帧解析 `Content-Length`（分配字符串）并回调进度，大文件下载期间持续 GC

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Sonolus/SonolusClient.cs:330`（`while (!operation.isDone)` 循环里）、`:337`（`GetResponseHeader`）、`:346`
- **证据**：
  ```csharp
  while (!operation.isDone) {
      ...
      string declared = request.GetResponseHeader("Content-Length");   // 每帧一次托管字符串
      if (declared != null && long.TryParse(declared, ...)) { ...; progress?.Invoke(...); }
      await UniTask.Yield(PlayerLoopTiming.Update);
  }
  ```
- **触发**：任何 Sonolus 下载；`DOWNLOAD_TIMEOUT_SECONDS = 180`、音频上限 256 MB，慢网下一首歌能持续数分钟。
- **影响**：每帧 1 次 `GetResponseHeader` 字符串分配 + 闭包进度回调（`InstallAsync` 里的 lambda 还会拼进度文案进 UI），在 60 fps 下是稳定的小额 GC 抖动；与项目自己在 `FrameSpans/PerformanceHud` 里盯的目标相悖。不是结果错误。
- **置信度**：高（代码位置与分配点确定），量级未测。
- **建议**：拆两个循环，先等响应头（只解析一次并缓存 `long?`），再进纯进度轮询；进度文案节流到 ~5 Hz。
- **需实测**：是。真机下载一首 3 分钟曲目，看 GC Alloc / 卡顿。

### [P3] 服务器谱面页的详情加载只识别 `SonolusException`，其它异常让状态面板永远停在「正在加载」

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Server/SonolusLevelPage.cs:400`（`LoadDetailsAsync` 的两个 catch）、`:366`（入口 `.Forget()`）
- **证据**：
  ```csharp
  try { details = await _getDetails(...); await Screen.Installer.ObserveRankAsync(...); ... }
  catch (OperationCanceledException) { }
  catch (SonolusException exception) { ... 只有这里会设置 _detailError 并给出「重试」 }
  ```
- **触发**：`ObserveRankAsync`（`Project`/`ChartRankCache`/`ChartRankLookup.VerifyLocalAsync`）或 `ShowLevel/ShowDescription/SetupBoards` 抛出 `IOException` 之外的其它异常（如 `InvalidDataException`、`NullReferenceException`、`ObjectDisposedException`）。`VerifyLocalAsync` 的 `File.OpenRead` 只被 `IOException/UnauthorizedAccessException` 兜住。
- **影响**：异常经 `.Forget()` 只写日志；`_detailError` 仍为 null、`_detailStatus` 停在 `ShowLoading()`，页面没有「重试」入口（重试按钮只在 `_detailError != null` 时由 `ShowDetailStatus` 给出）。玩家看到的是一个永远转圈、按钮禁用的谱面页，只能退出重进。
- **置信度**：中。需要具体异常源，我未找到确定性触发点。
- **建议**：加 `catch (Exception)` 收口，统一走 `_detailError` + 重试。
- **需实测**：否。

---

## 覆盖与未读

**逐行读过（源码，非 diff）**：
`Infrastructure/Sonolus/SonolusClient.cs`、`SonolusLevelInstaller.cs`、`SonolusModels.cs`、`SonolusServerAddress.cs`；`App/UI/Server/SonolusLevelPage.cs`、`ServerScreen.cs`；`App/UI/Home/HomeScreen.cs`、`HomeView.cs`、`HomePageScreen.cs`、`HomePager.cs`；`App/UI/Clips/ClipsScreen.cs`、`ClipsView.cs`；`App/UI/ClipboardImport.cs`；`App/UI/LibraryModes.cs`、`LibraryChartInfoPanel.cs`、`VirtualListView.cs`、`LibraryDropdown.cs`（部分）；`App/Bootstrap/LibraryEntryPoint.cs`；`App/UI/JacketThumbnails.cs`、`App/Library/Storage/AndroidDocumentPicker.cs`、`Game/Data/ApplicationLocalSettings.cs`；`Plugins/Android/.../ShareExportHelper.java`（改动段）、`MiniWebView.java`、`ChartBrowserActivity.java`（diff 全文）。

**diff 读过但未逐行回源**：`LibraryScreen.cs`、`LibraryPresenter.cs`、`LibraryView.cs`、`LibraryImport.cs`、`ServerChartDownloads.cs`、`NextRushChartLoader.cs`、`NextRushScrollCompiler.cs` 的改动段（合计约 1.6k 行）。其中 `NextRushChartLoader.ScoringHoldChains` / `FollowsNoteChain` / `guideLeadIn` 属于谱面转换与判定几何，交给判定/转换方向的审查员更合适，我没有下结论。

**只略读或未读（风险自评）**：
- 纯绘制类新文件基本未读：`VectorMesh.cs`(+753)、`HomeRankingSky.cs`(+404)、`HomeShopArt.cs`(+337)、`HomeClipArt.cs`(+291)、`HomePlayerCards.cs`(+725)、`HomeMultiplayerCard.cs`(+477)、`LibraryShapes.cs`(+454)、`HomeCards.cs`、`BrandSprites.cs`、`GlyphWarmCache.cs`、`RateBadge.cs`、`LibraryBadges.cs`、`UiPalette*.cs`。抽查 `VectorMesh.cs` 未发现 Unity `Mesh` 实例（纯几何数据 + `VectorGraphic` 承载），所以「网格泄漏」这条我排除；但这些文件里的 `Sprite`/`Texture2D` 生命周期（尤其 `LibraryShapes` 的静态缓存 + `ClipsScreen` 主题重建时销毁重建）我**没有**核实。
- `LibrarySettingsPanel.cs`(+401)、`LibraryDetailPanel.cs`(+235/-90)、`LibraryCells.cs`、`LibraryTheme.cs`、`LibraryUi.cs`、`LibraryWidgets.cs`、`HomeScreen` 的设置/主题重建分支只扫读。其中 `HomeScreen.Rebuild()`（销毁自身后新建 `HomeScreen`）我核对了 `Current` 与 `OnDestroy` 的先后（旧对象 `OnDestroy` 有 `if (Current == this)` 守卫，安全），但**没有**验证「重建时 Live 页面/服务器页仍持有旧对象引用」的所有组合。
- `ServerListPage.cs`、`SonolusBrowsePage.cs`、`SonolusSearchPanel.cs`、`SonolusLevelTile.cs`、`SonolusPreviewPlayer.cs`、`SonolusText.cs` 只看了 diff hunks：搜索/分页/预览的取消我**没有**逐条核实，`SonolusPreviewPlayer.StateChanged` 与 `SonolusLevelPage` 的订阅/退订成对（`OnDispose` 里退订）是唯一核对过的点。
- `Infrastructure/Sonolus/SonolusText.cs`(+102) 全文未读。
- `SonolusClient.ProbeAudioTypeAsync` 用 `DownloadHandlerScript` 提前中止请求再靠 `responseCode` 落在 2xx 来吞掉异常；中止时 `responseCode` 是否稳定为 200 取决于 Unity 版本，我标为**未验证**（如果为 0，临时游玩的音频探测会失败）。这条没有写成发现，因为缺一个确定的行为依据。
- `AudioClip`/`TemporarySongPackage` 的静态缓存（`SonolusLevelInstaller._temporaryPackages`）在 `SubsystemRegistration` 清空、按 3 份/128 MB 上限淘汰，逻辑读过；跨场景（返回曲库后再开局）是否仍有活引用我未验证。
- Android 侧只覆盖了本次改动的三个文件；`opensekai` 其它 Java 文件、`AndroidManifest`、Gradle 未看（不在本模块 diff 内）。

**残留风险判断**：本模块最大的未覆盖面是「纯绘制/主题」这一大类（约 4k 新增行）和 `LibrarySettingsPanel` 的写盘路径（指南已把「设置原地写盘」列为基线已知问题，本轮未重复报）。运行时主线（首页分页 → 曲库 → 服务器 → 剪辑 → 开局/返回）我读到的部分逻辑自洽；最可能藏着「玩家可见错误」的地方，我预计是：①页面被 `SetPresented` 打断时的动画/`_navigating` 收尾（第 2、3 条的同一根因家族，可能还有别的入口）；②服务器页主动取消下载后「已经发布到曲库」的窗口（`StageAndPublishAsync` 只在发布前后各查一次取消，重复下载的 pending 记录互写我没能证明可复现，故未报告）。
