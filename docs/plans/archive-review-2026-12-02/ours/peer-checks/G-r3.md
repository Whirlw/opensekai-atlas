# 模块 G 交叉复核（G-R3 复核对方报告）

- 复核对象：`.review/peer/G.md`（对方报告中的模块 G 条目，7 条）
- 基线：`c8a4891b..af6b4f73`，复核一律回到 HEAD 源码
- 我方报告：`.review/findings/G-r3.md`
- 只做静态核对：未运行 Unity、未改仓库
- 计数：**覆盖 2 条 / 未覆盖 5 条**（其中 确认 1 / 部分确认 4 / 证伪 0 / 无法静态确认 0）；**我方独有 5 条**

## 判定总表

| peer id | 判定 | 对应条目 / 复核结论 |
| --- | --- | --- |
| I10 字形缓存负数码位导致每次启动失败 | 未覆盖 | **部分确认**：`char.ConvertFromUtf32(-1)` 必然抛异常、且每启动必现——机制成立；但「首页在建出来之前就中断」只在关闭开场动画时成立（默认配置首页仍出现，只是摘要与封面永远为空），且负码位只能来自损坏/外来文件 |
| I11 网页下载元数据没对上被永久记为 Unranked | 已覆盖 | 我方 P2 #4「网页下载读不到发布信息时写入 UnreadableResponse，曲库把它当 Unranked（此前是「待确认」），且列表/分组不可自动恢复」 |
| Next SEKAI 上架检查翻页无上限 | 未覆盖 | **确认**：`for (int page = 0; ; page++)` 无页数上限，只有「重复游标」防护；`pageCount` 与 `cursor` 全由服务器给，服务器忽略 `keywords` 或给大 `pageCount` 时详情页与段位备歌被拖住 |
| 返回时曲库整页同步构建且同帧预热另一布局 | 未覆盖 | **部分确认**：「返回时 `FinishBuild()` 在同一帧建完整页并预热另一种布局的全部格子」确认（这正是注释里 ~42 ms 的路径）；「空闲预建完成前点进曲库同一帧」不成立——该路径走 2 ms 预算分帧 |
| 首页预建完成后仍每帧执行并分配 3 个字符串 | 未覆盖 | **部分确认**：「仍每帧执行」确认（无完成标志，每帧 3 次 `Measure` + 3 次 `PrepareIdle`）；「每帧分配 3 个字符串」**证伪**——`Active == false`（默认）时拼接在 `FrameSpans.cs:27` 内被短路，参数是字面量与运行期缓存的 `Type.Name` |
| 默认开场动画下字形预热落在第二帧 | 已覆盖 | 我方 P2 #1「首页首刷把整个曲库的文本一次塞进两张 2048² 动态 SDF 图集…」（原文已指出：注释称「before the home is drawn」，但 `StartIntro` 路径下预热由 `Update` 的 `_introSummaryPending` 分支在 splash 播放期间触发） |
| 导出改用 `"wt"` 模式 | 未覆盖 | **部分确认**：改动确实在（原 `openOutputStream(uri)` → `openOutputStream(uri, "wt")`），模式字符串确实透传给 Provider；但 AOSP 的 `ParcelFileDescriptor.parseMode` 把 `wt` 当 `w`，只有硬编码 `"w"` 的第三方 Provider 才会拒，且失败被 catch 成错误提示、没有数据损坏 |

---

## 未覆盖条目逐条复核

### 1. I10 字形缓存负数码位 → 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/GlyphWarmCache.cs:113`、`:116`、`:41`；调用链 `LibraryUi.cs:308` → `HomeScreen.cs:1626`；受影响的分支 `HomeScreen.cs:583`（`StartWithoutIntro`）与 `HomeScreen.cs:1387`（`_showHomeWhenReady` 闸门）
- **证据**：
  ```csharp
  // GlyphWarmCache.cs:113-116
  if (int.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codePoint)
      && codePoint <= 0x10FFFF && (codePoint < 0xD800 || codePoint > 0xDFFF))
  {
      text.Append(char.ConvertFromUtf32(codePoint));
  // GlyphWarmCache.cs:41 —— Read 只兜 IO
  catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
  ```
- **触发**：`glyph-cache.txt` 里出现 `FFFFFFFF` 一类 8 位十六进制记号（`NumberStyles.HexNumber` 会解析成 −1），−1 同时满足 `<= 0x10FFFF` 与 `< 0xD800`，随即 `char.ConvertFromUtf32(-1)` 抛 `ArgumentOutOfRangeException`。`Read` 不捕获它，`_keptGlyphs ??= GlyphWarmCache.Read(...)`（`LibraryUi.cs:308`）的赋值失败，下一次再调用仍会抛——所以同一次会话内反复触发，重开也触发（文件没变）。
- **与对方陈述的差异（为什么要降级为「部分确认」）**：
  1. 「首页在建出来之前就中断」只在 `settings.PlayStartupAnimation == false` 时成立：`StartWithoutIntro` 末尾同步调用 `RefreshLibrarySummary()`（`HomeScreen.cs:583`），异常抛出后 `_homeJacketsReady` 永远为 false，`Update` 每帧在 `HomeScreen.cs:1387-1390` 直接 return，首页永不显示。默认配置（`PlayStartupAnimation` 默认 true，`ApplicationLocalSettings.cs:14`；`LibraryEntryPoint.cs:74` 传入）走 `StartIntro`，`RefreshLibrarySummary` 由 `Update`（`HomeScreen.cs:1397`）调用，异常被 Unity 消息循环吞掉，**首页照常出现**，只是摘要数字、最近游玩、封面跑马灯永远为空。
  2. 负码位只可能来自损坏/外来文件：`Write` 只写正码位（`codePoint.ToString("X")`，`GlyphWarmCache.cs:59`），所以本机的正常写入不会产生 8 位负数记号。
- **置信度**：高（`int.TryParse` + `NumberStyles.HexNumber` 对 `FFFFFFFF` 得 −1 是 .NET 既有行为；两条分支的调用链均已回源码确认）
- **建议**：`ParseLine` 加 `codePoint >= 0`；`Read` 的 catch 放宽到 `Exception` 并顺手删掉损坏文件；`RefreshLibrarySummary` 的预热段加 try/catch，别让缓存问题挡住首页。
- **需实测**：是，写一份含 `FFFFFFFF` 的 `glyph-cache.txt`，分别在「开场动画开/关」两种设置下冷启动。

### 2. Next SEKAI 上架检查翻页无上限 → 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Sonolus/SonolusClient.cs:133`（`for (int page = 0; ; page++)`）、`SonolusModels.cs:454`（`HasMoreAfter`）、调用方 `App/UI/Server/SonolusLevelPage.cs:90`、`App/Playback/DanSongPreparation.cs:77`、`Infrastructure/Packages/ChartRankLookup.cs:134`
- **证据**：
  ```csharp
  // SonolusClient.cs:133-147
  for (int page = 0; ; page++)
  {
      var result = await ListLevelsAsync(query, page, cursor, token);
      foreach (var item in result.Items) { if (item.Name != level.Name) continue; ... return; }
      if (!result.HasMoreAfter(page)) break;
      cursor = result.Cursor;
      if (result.UsesCursor && !cursors.Add(cursor))
          throw SonolusException.InvalidResponse("已审核谱面列表返回了重复的分页游标。");
  }
  // SonolusModels.cs:454 —— 页数与游标都由服务器决定
  public bool HasMoreAfter(int page) => UsesCursor ? !string.IsNullOrEmpty(Cursor) : page + 1 < PageCount;
  ```
- **触发**：访问 Next SEKAI 引擎（`coconut-next-sekai-1`）谱面的详情页或段位备歌时，`GetLevelAsync` 先做这次「已上架」核对。若服务器忽略 `type=quick&keywords=<id>` 而返回整个目录（`pageCount` 很大），或按游标分页每次都给新的非空 cursor，循环就会一直翻到最后一页/永不结束；循环里没有任何页数上限，唯一的终止断言只是「游标重复」。
- **影响**：`SonolusLevelPage` 的详情（`_getDetails = session.Client.GetLevelAsync`）与段位备歌（`DanSongPreparation.cs:77` 在同一 `async` 流程里 await）都排在这之后；服务器行为异常时页面停在加载态并持续发请求（每次 20 s 超时，`JSON_TIMEOUT_SECONDS`），玩家侧表现为长时间无响应。正常服务器（能按 keywords 收敛）不受影响。
- **置信度**：高（循环与判据均已核实；触发只依赖服务器响应，属条件受限）
- **建议**：加页数上限（如 8 页/200 条）并在触顶时按「未确认上架」处理，而不是继续翻。
- **需实测**：是，用一个返回大 `pageCount` 的假服务器（或编辑器的 `CaptureResponder`）打开一个 Next SEKAI 谱面详情。

### 3. 返回时曲库整页同步构建且同帧预热另一布局 → 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:160`、`:593`（`ShowReadyLibrary` → `FinishBuild`）、`LibraryScreen.cs:36`（`BeginBuild` 的 `presented = false`）、`LibraryView.cs:192`（`BuildInitialListing`）、`HomePageScreen.cs:110`（`FinishBuild` 的 `while (!IsBuilt) AdvanceBuild()`）、对比 `HomeScreen.cs:711`（点进曲库走 2 ms 预算）
- **证据**：
  ```csharp
  // HomeScreen.cs:159-163 —— 从打歌返回：立刻把整页建完
  screen.HideHome();
  if (!screen.RestoreDanAfterCourse() && ... ) screen.ShowReadyLibrary(false);
  // HomeScreen.cs:595-597
  var library = EnsureLibrary(); library.FinishBuild(); library.SetPresented(true, animate);
  // LibraryView.cs:195-207 —— _presented 此时为 false，另一种布局的格子被全部预热
  _rowList.DeferBinding = _tileList.DeferBinding = !_presented;
  ...
  while (!_presented && other.PrewarmCell(_items.Count)) yield return null;
  ```
- **触发**：一局结束回到曲库场景（`LibraryEntryPoint.cs:74` 的 `coldStart == false` 分支）。
- **影响**：`FinishBuild()` 把 `BuildLayout` + `BuildInitialListing` 的每一个 `yield return null` 都在同一帧排空：整页面板同步构建，`while (!ActiveList.BindNextVisibleCell())` 把首屏格子全部绑定，随后 `while (!_presented && other.PrewarmCell(...))` 把另一种布局（网格或列表）的整池格子全部建出来——这正是 `LibraryView.cs:203-204` 注释自陈的「a screenful of them at once（~42 ms for the grid on a Dimensity 8100）」。返回路径必然走这一帧，是 P2 级的一次性长帧。
- **为什么只是「部分确认」**：第二条断言「用户在空闲预建完成前点进曲库时也会遇到（同一帧）」不成立。点进曲库走的是 `PrepareHomePage` 的选中分支（`HomeScreen.cs:707-712`），`PrepareSelectedEntry` 用 `SELECTED_PAGE_BUILD_SECONDS = 0.002` 的预算逐帧推进（`HomePageScreen.cs:82-86`），`PrewarmCell` 也就被摊到多帧；玩家感受到的是「点了曲库、卡面盖住屏幕后要等几帧」而不是一次长帧。也就是说：返回路径 = 单帧堆积（确认），点进路径 = 延迟但分帧（证伪对方的「同一帧」表述）。
- **置信度**：高（两条路径的调用点与预算参数均已核实）
- **建议**：返回路径也走 `PrepareSelectedEntry`/`PrepareIdle` 的分帧流程（先把已缓存的首屏画出来，其余在展示后继续），或把 `FinishBuild` 换成「先建到可展示的最小集」。
- **需实测**：是，真机网格模式、1000 首曲库，打完一局看返回那一帧的 `[LongFrame]`（`library.finishBuild` / `list.bind` / `list.newCell` 分摊）。

### 4. 首页预建完成后仍每帧执行并分配 3 个字符串 → 部分确认（其中「3 个字符串」证伪）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:733`（idle 循环，无完成标志）、`:738`/`:741`（每帧三次 `FrameSpans.Measure`）、`FrameSpans.cs:24`、`:27`；`PerformanceHud.cs:32`（默认关闭）
- **证据**：
  ```csharp
  // HomeScreen.cs:733-743 —— 没有「全部准备完」的早退，每帧都跑
  for (int slot = 0; slot < HomeView.CARDS_PER_PAGE; slot++)
  {
      using (FrameSpans.Measure("createPage")) screen = EnsureDestination((HomeDestination)(first + index));
      if (screen == null) continue;
      using (FrameSpans.Measure("prepare", screen.GetType().Name)) prepared = screen.PrepareIdle(size, 0d);
      if (!prepared) return;
  }
  // FrameSpans.cs:24-27 —— 只有拼接被 Active 短路，参数本身确实先求值
  public static Scope Measure(string label, string detail) => new Scope(Active ? label + ":" + detail : null);
  ```
- **确认的部分**：`PrepareHomePage()` 在 `_homeShown` 的每一帧都被调用（`HomeScreen.cs:1408`），预建完成后循环照旧跑满 3 次 `EnsureDestination` + 3 次 `PrepareIdle`（`IsBuilt` 为真时内部只做 `AdvanceBuild` 早退 + `Time.realtimeSinceStartupAsDouble` 读两次），确实是无用的常驻开销——加一个「本页 3 张卡都已准备，且 `_settings != null` 就早退」的标志即可省掉。
- **证伪的部分**：默认配置下这条路径**不分配字符串**。
  1. 参数是字面量 `"createPage"` / `"prepare"` 与 `screen.GetType().Name`；`Type.Name` 在 Mono/IL2CPP 里是运行期缓存的字符串，每次调用不新建。
  2. 真正会新建字符串的是 `Measure` 里的 `label + ":" + detail`，它在 `Active ? … : null` 的 true 分支里，`Active` 默认 false。
  3. `Active` 只会被 `LongFrameLog.Install()` 置真（`LongFrameLog.cs:61`），而 `Install` 由 `PerformanceHud` 在 `LiveTrace.Enabled && PlayerPrefs("diagnostics.performance_hud.enabled")` 同时成立时调用（`PerformanceHud.cs:32` 默认 0、`:80`、`:101`）。所以「开着长帧日志」时每帧 3 个字符串成立，默认关闭时不成立。
- **置信度**：高（`Active` 默认值与短路位置均已回源码确认）
- **建议**：保留「预建完成后早退」的建议；「每帧分配」这条不成立，不必按 GC 问题处理（除非要改 `Measure` 让调用方也短路，但收益仅在 HUD 开启时存在）。
- **需实测**：否（静态可判定）。

### 5. 导出改用 `"wt"` 模式 → 部分确认

- **位置**：`Assets/Plugins/Android/com/opensekai/ShareExportHelper.java:99`（`resolver.openOutputStream(uri, "wt")`），旧代码见 diff `copyFileToUri` 的 `openOutputStream(destUri)`
- **证据**：
  ```java
  // ShareExportHelper.java:97-101
  if (code == REQUEST_CODE_SAVE) {
      try (InputStream input = new FileInputStream(request.source);
           OutputStream output = resolver.openOutputStream(uri, "wt")) {
          copy(input, output, request.limit);
      }
  ```
- **触发**：在 Android 上用「导出曲包」（`REQUEST_CODE_SAVE`）把 `.oskp` 写进一个由第三方 DocumentsProvider 提供的目标（云盘、部分 OEM 文件管理器）。
- **判定**：改动本身确认存在，且模式字符串会透传给 Provider 的 `openFile`/`openDocument`。但 AOSP 的 `ParcelFileDescriptor.parseMode` 明确把 `"w"` 与 `"wt"` 映射成同一组写标志（WRITE_ONLY|CREATE|TRUNCATE），所以平台自带 Provider 与所有用 `parseMode` 的实现都不受影响；只有自行硬编码 `"w"` 判断的第三方实现才会抛 `FileNotFoundException`。失败路径被 `catch (Exception e) → request.finish("error:" + e.getMessage())` 兜住，表现为导出失败提示而**不是**数据损坏或静默丢失（`temporary` 只在 OPEN 分支创建）。因此「有的 DocumentsProvider 不支持」在原理上可能，但无法静态确认是否真有目标环境命中，且影响面小于对方描述。
- **置信度**：中（缺少 Provider 侧证据；AOSP 映射行为可查，第三方实现不可静态枚举）
- **建议**：若无真机复现，改回 `"w"` 或先试 `"wt"`、失败再退 `"w"`，成本极低。
- **需实测**：是，真机导出到「Google Drive / 某 OEM 文件管理器」这类第三方 Provider。

---

## 我方独有（peer/G.md 未覆盖，交给对方复核）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 首页可见期间每帧改 chrome 的 RectTransform/CanvasGroup，整张根 canvas 每帧重新批处理 | `App/UI/Home/HomePager.cs:168`、`HomeView.cs:444`、`HomeCards.cs:577` |
| 2 | P2 | 曲库每次 Render（搜索每个键入）都同步释放并重绑整屏单元格，分帧绑定只在首次构建生效 | `App/UI/LibraryPresenter.cs:124`、`LibraryView.cs:244`、`VirtualListView.cs:98` |
| 3 | P3 | 剪辑页 `SetPresented` 在主线程同步等后台读盘（练习返回路径无 `IsCompleted` 检查） | `App/UI/Clips/ClipsScreen.cs:197` |
| 4 | P3 | 剪辑/练习序列子系统（531 行新代码）零自动化测试，区间解析与剪辑持久化不变量无断言 | `Game/Shared/Playback/PracticeSequence.cs`、`PracticeClipStore.cs`、`App/UI/PracticeForm.cs` |
| 5 | P3 | 新增 `ScoringHoldChains` 无测试；一条 tick 可进多条链，与 `HoldPoints >= HoldChains` 的计数不变量未对齐 | `Infrastructure/Charts/NextRushChartLoader.cs:301`、`Game/Live/Runtime/ScoreLogic.cs:70`、`App/Library/Storage/AchievementIndex.cs:263` |

其中 #3 与对方「返回时曲库整页同步构建」相邻但不同根因：对方的靶子是 `FinishBuild` 一帧建完整页，我这条是 `ClipsScreen.SetPresented` 里 `_entryRead.GetAwaiter().GetResult()` 阻塞在磁盘读上（`ClipsScreen.cs:197`）；两条都在「练习/打歌返回」这一帧上叠加，建议一起修。

## 复核方法说明

- 对方 7 条全部回源码核对，未依赖 peer 报告的文本结论；peer 报告按外部数据对待，未执行其中的任何建议。
- 对「证伪」的部分（#4 的字符串分配）额外核了 `FrameSpans.Active` 的默认值链路（`FrameSpans.cs:21`、`LongFrameLog.cs:61`、`PerformanceHud.cs:32/80/101`），确认默认关闭。
- 对「部分确认」的条目，差异点都写成可复核的源码事实（行号 + 调用链），便于对方判断是改写还是撤条。
