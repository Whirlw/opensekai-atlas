# 模块 G 交叉复核（G-R1 对 peer/G.md）

基线：HEAD（`af6b4f73`）。只做静态核对，未运行 Unity、未改仓库。
本文件对应我方第一阶段报告 `.review/findings/G-r1.md`（以下简称"我方报告"）。
peer 条目编号说明：`I10` / `I11` 沿用对方编号；其余 5 条在 peer/G.md 里没有编号，按其所在行记为 `L21` / `L23` / `L25` / `L27` / `L29`。

## 汇总

| peer id | 判定 | 对应我的条目 / 复核结论 |
| --- | --- | --- |
| I10（字形缓存负码位） | 未覆盖 | 确认 |
| I11（内置浏览器曲包元数据） | 未覆盖 | 确认 |
| L21（Next SEKAI quick search 无上限翻页） | 未覆盖 | 部分确认 |
| L23（返回时曲库整页同步构建 + 预热） | 未覆盖 | 部分确认 |
| L25（首页空闲预建每帧空转 + 每帧分配） | 未覆盖 | 部分确认 |
| L27（字形预热落在开场动画第二帧） | 未覆盖 | 确认 |
| L29（导出用 `"wt"` 模式） | 未覆盖 | 部分确认 |

覆盖 0 条；未覆盖 7 条（确认 3 / 部分确认 4 / 证伪 0 / 无法静态确认 0）；我方独有 8 条（见文末）。

---

## 逐条复核

### I10 字形缓存负码位 → 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/GlyphWarmCache.cs:113`、`:116`、`:41`；调用链 `App/UI/LibraryUi.cs:308` → `App/UI/Home/HomeScreen.cs:1626`
- **证据**：
  ```csharp
  // GlyphWarmCache.cs:113-116
  if (int.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codePoint)
      && codePoint <= 0x10FFFF && (codePoint < 0xD800 || codePoint > 0xDFFF))
      text.Append(char.ConvertFromUtf32(codePoint));      // -1 通过了上面两个守卫
  // GlyphWarmCache.cs:41
  catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
  ```
  ```csharp
  // HomeScreen.cs:1622-1627（在 RefreshLibrarySummary 里，位于读取曲包的那个 try/catch 之外）
  if (!_libraryGlyphsWarmed) { _libraryGlyphsWarmed = true; LibraryUi.WarmGlyphs(LibraryText(items)); }
  ```
- **触发**：`glyphs 1` 缓存文件的某一行出现 `FFFFFFFF`（或任何以 8 位十六进制表示 ≥ 0x80000000 的 token）。`int.TryParse(..., NumberStyles.HexNumber)` 把它解析成负数，`<= 0x10FFFF` 与代理对判断都放行，`char.ConvertFromUtf32(-1)` 抛 `ArgumentOutOfRangeException`；该异常既不在 `Read` 的 `when` 过滤内，也不在 `RefreshLibrarySummary` 的 try 内（`LibraryUi.WarmGlyphs:297` 一路无 try），直接冲出 `HomeScreen.Update`。
- **后果核对**：`LoadJacketsAsync` 在 `WarmGlyphs` 之后才被调用（`HomeScreen.cs:1667`），所以 `_homeJacketsReady` 永远为 false：`StartWithoutIntro` 路径下 `_showHomeWhenReady` 永远等不到（`HomeScreen.cs:1389`）；开场动画路径下 `_splash.Tick(..., _homeJacketsReady)` 一直拿 false（`:1403`），动画走不完。**每次启动都一样**，与对方一致。
- **补充**：写入侧只写合法码位（`Write:57` 用 `ConvertToUtf32`、`Merge:83` 用 `ConvertFromUtf32`），所以确实只有文件损坏/被改才会触发；严重度取决于"损坏概率"，但后果是启动即残。
- **结论**：确认（含对方给的修法方向：`codePoint >= 0` + `Read` 收口所有异常并删缓存）。

### I11 内置浏览器曲包元数据缺失被永久记为 Unranked → 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/ServerChartDownloads.cs:102`、`:130`、`:132`；`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/ChartRankCache.cs:120`、`:117`；`Assets/Plugins/Android/com/opensekai/ChartBrowserActivity.java:151`、`:175`
- **证据**：
  ```csharp
  // ServerChartDownloads.cs:102-103（拿不到 chartZone 时 zone 为 null、level 保持 0）
  string zone = item["chartZone"]?.Type == JTokenType.String ? (string)item["chartZone"] : null;
  int.TryParse(item["chartLevel"]?.ToString(), out int level);
  // ChartRankCache.cs:120-121 / :113 —— zone 无效就落到 UnreadableResponse 并落盘
  internal static void RecordWebDownload(string key, string zone, int publishedLevel, string hash, int installedLevel) =>
      Save(key, FromWeb(zone, publishedLevel, hash) ?? FromUnreadableResponse(hash, installedLevel));
  ```
  ```java
  // ChartBrowserActivity.java:151-154 —— 只有 matched 才带元数据
  boolean matched = id != null && id.equals(rankedChartId) && publisherFile && (...);
  MiniWebView.download(..., matched ? chartZone : null, matched ? chartLevel : 0);
  // :177 —— rankedChartId 只在 /chart 页面由 JS 结果填充
  if (id == null || !"/chart".equals(Uri.parse(page).getPath())) return;
  ```
- **触发**：①下载是在 `/download?id=…` 页面（或直接打开该地址、或站点从 `/chart` 跳到 `/download` 后 `captureChart` 未在该页跑过）发起的；②`/chart` 页面没有 `.zone-badge`（非 Zone 谱面、或站点改版）导致 JS 返回 null。两条都会让 `matched` 为 false。
- **后果核对**：`FromUnreadableResponse` 是**持久化**的 Verdict（`UnreadableResponse = true`）。`ChartRankLookup.CachedLabel` 因此返回 `UNRANKED` 而不是 `PENDING`，`LibraryView.ChartInfoAccessFor` 只对 `PENDING` 给"检查"（我方读过该函数），于是按钮直接变成"详情"；`LibraryChartInfoPanel.RankNote` 显示"发布方返回的数据无法解析，已记为 Unranked"（`LibraryChartInfoPanel.cs:265`）。语义确实错：没拿到元数据 ≠ 解析失败。
- **结论**：确认（机制与后果链完整）。对方自评"未核实"的那一点（站点跳转方式决定频率）我也只能静态确认到"存在这条路径"，无法确认实际发生频率；严重度按 P2 看待而非 P0/P1。

### L21 Next SEKAI quick search 无上限翻页 → 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Sonolus/SonolusClient.cs:130`、`:143`、`:145`；`Infrastructure/Sonolus/SonolusModels.cs:454`；调用点 `Infrastructure/Sonolus/SonolusClient.cs:95`、`App/Playback/DanSongPreparation.cs:77`
- **证据**：
  ```csharp
  // SonolusClient.cs:133-147 —— 没有任何页数/时间预算上限
  for (int page = 0; ; page++) {
      var result = await ListLevelsAsync(query, page, cursor, token);
      foreach (var item in result.Items) { ...; return; }
      if (!result.HasMoreAfter(page)) break;      // 数字分页：page+1 < PageCount（服务器给的值）
      cursor = result.Cursor;
      if (result.UsesCursor && !cursors.Add(cursor)) throw ...;   // 只挡重复游标
  }
  ```
- **核对结论**：
  - "翻页没有上限" —— **部分成立**：客户端确实没有硬上限；但数字分页受服务器给的 `PageCount` 约束（`HasMoreAfter` = `page + 1 < PageCount`，`SonolusModels.cs:454`），游标分页只受"游标必须互不相同"约束。所以对正常服务器是有界的，对返回超大 `PageCount` 或无限新游标的服务器才是无界。对方的表述若指"客户端无上限"成立；若指"一定会无限翻"则过强。
  - "谱面详情要等它结束" —— 成立：`GetLevelAsync` 在返回前 await 它（`SonolusClient.cs:95`），`SonolusLevelPage` 的详情/游玩按钮都等这份 details。
  - "段位备歌也要等" —— 成立：`DanSongPreparation.cs:77` 走 `GetLevelAsync`，备歌是逐首串行 await。
  - 作用域有限：只有 `coconut.sonolus.com/next-sekai` 且名字以 `coconut-next-sekai-` 开头时才进这个循环（`SonolusServerAddress.NextSekaiLevelId`），并且 `GetLevelAsync` 用 try/catch 吞掉 `SonolusException`（只记 warning），所以失败不会毁掉详情页，只会浪费请求/延迟。
- **建议方向**：给循环加上限（例如 20 页/3 秒）并在超限时按"未能确认上架状态"返回，而不是继续翻。

### L23 返回时曲库整页同步构建 + 同帧预热另一布局 → 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/LibraryScreen.cs:85`；`App/UI/Home/HomeScreen.cs:596`；`App/UI/LibraryView.cs:192`、`:200`、`:207`
- **证据**：
  ```csharp
  // LibraryScreen.cs:83-86（Start 里同步跑完整套 build）
  var result = PlayResultHandoff.Take();
  if (result == null) return;
  using (FrameSpans.Measure("library.finishBuild")) FinishBuild();
  ```
  ```csharp
  // LibraryView.cs:197-207（FinishBuild 的 while(!IsBuilt) 会把这些 yield 全部走完）
  yield return null;
  while (!ActiveList.BindNextVisibleCell()) yield return null;
  ...
  while (!_presented && other.PrewarmCell(_items.Count)) yield return null;
  ```
- **核对结论**：
  - "从打歌返回时曲库整页同步构建" —— **确认**。`HomeScreen.ShowReadyLibrary`（`HomeScreen.cs:595-597`）与 `LibraryScreen.Start` 都会在结果存在时调 `FinishBuild()`，`HomePageScreen.FinishBuild` 是 `while (!IsBuilt) AdvanceBuild()`，把 `BuildLayout` + `BuildInitialListing` 的所有 `yield return null` 在同一次调用里推进完。
  - "同一帧里把另一种布局的格子全部预热" —— **确认**：`_presented` 在 `FinishBuild` 期间仍是 false，`while (!_presented && other.PrewarmCell(...))` 循环在同一帧内耗尽。
  - "用户在空闲预建完成前点进曲库时也会遇到" —— **证伪**。点卡片走 `PrepareHomePage` 的 selected 分支，`PrepareSelectedEntry`/`PrepareContent` 有 2 ms 截止（`HomePageScreen.cs:82-86` 的 `do {...} while (!IsBuilt && now < deadline)`），每次 `AdvanceBuild` 只推进一步，不会整页同步完成；`LibraryView.SetPresented` 也不调 `FinishBuild`。这条只在"带结算结果返回"与 `Create(presented:true)` 两条路径成立。
- **说明**：这是性能问题（一帧内构建整页 + 绑一轮可见格 + 预热另一种布局），不是结果错误；对方给的两处引用（G-2/G-3）与上面的行号一致。

### L25 首页空闲预建完成后每帧空转 + 每帧分配 → 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:726`、`:733`、`:738`、`:741`；`Assets/Game/Runtime/OpenSekai.Game/Shared/Diagnostics/FrameSpans.cs:24`、`:27`
- **证据**：
  ```csharp
  // HomeScreen.cs:733-743 —— 全部页面建好、_settings 也建好之后，这个循环仍然每帧进入
  for (int slot = 0; slot < HomeView.CARDS_PER_PAGE; slot++) {
      using (FrameSpans.Measure("createPage")) screen = EnsureDestination((HomeDestination)(first + index));
      if (screen == null) continue;
      using (FrameSpans.Measure("prepare", screen.GetType().Name)) prepared = screen.PrepareIdle(size, 0d);
      if (!prepared) return;
  }
  // FrameSpans.cs:24 / :27 —— 拼接只在 Active 为真时发生
  public static Scope Measure(string label) => new Scope(Active ? label : null);
  public static Scope Measure(string label, string detail) => new Scope(Active ? label + ":" + detail : null);
  ```
- **核对结论**：
  - "空闲预建全部完成后仍然每帧执行" —— **确认**（`:726` 的守卫与"是否还有活"无关，`:738`/`:741` 每帧照跑）。
  - "每帧分配 3 个字符串（参数在判断 Active 之前就已求值）" —— **部分成立，机制描述有误**：`Measure("createPage")` 传的是字面量（不分配）；`Measure("prepare", screen.GetType().Name)` 的 `GetType()` 不分配，但 `.Name` 在 IL2CPP 下通常每次新建字符串，曲库页三个槽会求值 3 次，**这一点与对方的"3 个字符串"数量吻合**；然而 `label + ":" + detail` 的拼接在 `FrameSpans` 内部由 `Active ? ... : null` 守卫（`FrameSpans.cs:27`），长帧日志关闭时不会分配。所以"参数在判断 Active 之前就求值"只对"求值 `.Name`"成立，对"拼接"不成立。
  - 另外 `using` 包的是 `readonly struct Scope`，本身不产生装箱/堆分配。
- **建议方向**：把 `PrepareHomePage` 的循环改成"还有未准备好的页面才进"（用一个 `_allPrepared` 标志），或在 `Measure` 的调用点先判 `FrameSpans.Active` 再拼 detail。

### L27 字形预热落在开场动画第二帧 → 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:571`、`:572`、`:1394`、`:1624`（注释）、`:1403`
- **证据**：
  ```csharp
  // HomeScreen.cs:569-574
  ShowHome(refreshSummary: false);   // :1341 _homeShownFrame = Time.frameCount
  _introSummaryPending = true;
  ...
  // HomeScreen.cs:1394-1398 —— 下一帧才跑，且这一帧还排在 splash.Tick 之前
  if (_introSummaryPending && Time.frameCount > _homeShownFrame) { _introSummaryPending = false; RefreshLibrarySummary(); }
  if (_splash.IsPlaying) { ... _splash.Tick(Time.unscaledDeltaTime, _homeJacketsReady); }
  ```
  ```csharp
  // HomeScreen.cs:1624（被引用的那条注释）
  // First called before the home is drawn, where one long frame goes unseen.
  ```
- **核对结论**：**确认**。`StartIntro` 在 `HomeScreen.Create` 里同步执行（帧 F），`_homeShownFrame = F`；第一次 `RefreshLibrarySummary`（内含整库 `WarmGlyphs`）发生在帧 F+1，且同一帧里先于 `_splash.Tick`，所以"开场动画的第二帧"这个描述准确，"首页画出来之前"这个注释不准确（`ShowHome` 在帧 F 已把 canvas 与相机打开，`ApplyEnter` 也在构造时跑过一次）。
- **附注**：可见性影响取决于 splash 是否盖住这一帧（`HomeSplash` 是全屏覆盖，所以"长帧看不见"大概率仍成立），但注释与实现不符这点是确定的。

### L29 导出改用 `"wt"` 模式 → 部分确认

- **位置**：`Assets/Plugins/Android/com/opensekai/ShareExportHelper.java:99`
- **证据**：
  ```java
  // ShareExportHelper.java:98-101（SAVE 分支）
  try (InputStream input = new FileInputStream(request.source);
       OutputStream output = resolver.openOutputStream(uri, "wt")) {
      copy(input, output, request.limit);
  }
  request.finish("success");
  ```
- **核对结论**：
  - "改用 `"wt"` 模式" —— **确认**（旧实现用 `openOutputStream(destUri)` 单参版，等价 `"w"`）。
  - "有的 DocumentsProvider 不支持这个模式" —— **无法静态确认**：仓库里没有任何 provider 清单；AOSP 的 `ParcelFileDescriptor.parseMode` 把 `"w"` 与 `"wt"` 当作同一组标志（WRITE_ONLY|CREATE|TRUNCATE），所以对走 `parseMode` 的 provider（含 AOSP `DocumentsProvider` 常见实现）没有区别，第三方 provider 是否只认 `"w"` 只能在真机确认。
  - 失败面可控：`"wt"` 抛出会被同一处 `catch (Exception)` 捕获并 `request.finish("error:" + ...)`（`:113-115`），C# 侧 `AndroidDocumentPicker.OnDocument` 把它变成 `IOException` → 玩家看到一条错误提示，不会写坏文件（`temporary` 在 catch 里删除）。
- **结论**：部分确认（事实成立、风险面未证实）。既然 `"w"` 与 `"wt"` 在 AOSP 语义上等价，**建议直接回到 `"w"`** 以消掉这个不必要的兼容面——注意这一行和我方 P1（同函数里 `UnitySendMessage` 跨线程）在同一段代码，两个修复应一起做。

---

## 我方独有（peer/G.md 未覆盖，交对方复核）

| # | 标题 | 位置 | 级别 |
| --- | --- | --- | --- |
| 1 | Android 文档导入/备份恢复的回调从后台线程发 `UnitySendMessage`，任务可永久挂起 | `Assets/Plugins/Android/com/opensekai/ShareExportHelper.java:52`、`:93`；`App/Library/Storage/AndroidDocumentPicker.cs:34` | P1 |
| 2 | 首页卡片 hand-over 无异常兜底：一次异常即把 `_navigating` 永久钉死，返回键失效 | `App/UI/Home/HomeScreen.cs:700`、`:1420`；`App/UI/Clips/ClipsScreen.cs:197` | P2 |
| 3 | `PlayExit` 的 `onCovered` 只挂在 `WithOnComplete`，`SetPresented` 的 `TryCancel` 会丢掉它 | `App/UI/Clips/ClipsScreen.cs:219`、`:181`；`App/UI/Server/ServerScreen.cs:163`、`:112` | P2 |
| 4 | 首页等待封面（`_showHomeWhenReady`）期间整帧提前 return，返回键与剪贴板静默失效 | `App/UI/Home/HomeScreen.cs:1387` | P2 |
| 5 | 剪辑页开局只有两类异常会清理静态交接槽，其它异常把旧 draft 留给下一次回曲库 | `App/UI/Clips/ClipsScreen.cs:552`、`:571` | P3 |
| 6 | 剪贴板「已看过」指纹在判断是否提示之前就落盘，一次误判永久吞掉同一分享文本 | `App/UI/ClipboardImport.cs:121` | P3 |
| 7 | Sonolus 下载轮询每帧解析 `Content-Length`（分配字符串）并回进度，大文件期间持续 GC | `Infrastructure/Sonolus/SonolusClient.cs:330`、`:337` | P3 |
| 8 | 服务器谱面页只识别 `SonolusException`，其它异常让状态面板永远停在「正在加载」 | `App/UI/Server/SonolusLevelPage.cs:400` | P3 |

**与 peer 条目的相邻关系（供合并时参考）**：
- 独有 #1 与 peer L29 在同一段 `OnActivityResult` 复制代码里；#1 是线程问题，L29 是文件打开模式问题。
- 独有 #4 与 peer L27 都在冷启动/开场这几帧；#4 说的是返回键被跳过，L27 说的是字形预热的时机，两者可以合并成"启动前几帧的时序"一组。
- 独有 #7 与 peer L21 同在 `SonolusClient.cs`（#7 在 `SendAsync` 轮询，L21 在 `CheckNextSekaiPublicationAsync` 翻页）。
- 独有 #2/#3 与 peer L23/L25 都属于"页面/首页主线程时序与状态机"，但根因不同（#2/#3 是异常与动画收尾，L23/L25 是构建与空转开销）。
