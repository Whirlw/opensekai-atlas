# 模块 G — 交叉复核（G-R2 对 peer/G.md）

基线：`c8a4891b..af6b4f73`，HEAD 源码静态核对。
被复核对象：`E:\Projects\OpenSekai\.review\peer\G.md`（对方 `docs/plans/code-review-2026-12-02.md` 摘录）。
我方报告：`.review/findings/G-r2.md`。
只读：未改源码、未运行 Unity/构建。

## 汇总表

| peer id | 判定 | 对应我方条目 / 复核结论 |
| --- | --- | --- |
| I10 字形缓存负数码位 | 未覆盖 | **确认**（且比原文更严重：开场动画会永久卡在 HANDOFF，不只是首页中断） |
| I11 内置浏览器下载缺元数据被记 Unreadable | 未覆盖 | **部分确认**（机制确认；"永久"证伪：详情卡有「刷新 Ranked 状态」；触发可达性部分无法静态确认） |
| P-N21 Next SEKAI 上架检查翻页无上限 | 已覆盖 | 我方 `[P3] Next SEKAI 上架核验的翻页循环没有页数上限`（位置 `SonolusClient.cs:133`）。补充核实：段位备歌确实也走这条链（`App/Playback/DanSongPreparation.cs:77` → `GetLevelAsync`）。 |
| P-N23 返回打歌时曲库整页同步构建 + 同帧预热另一布局 | 未覆盖 | **部分确认**（`FinishBuild` 把分步构建压成一帧、含 PrewarmCell 循环：确认；"用户点进曲库时也会遇到"只部分成立） |
| P-N25 首页空闲预建完成后仍每帧执行、每帧 3 个字符串 | 未覆盖 | **部分确认**（"每帧执行"确认；"每帧分配 3 个字符串"不成立：拼接在 `Active` 之后，未开启时不分配；每帧确有 3 次 `GetType().Name` 求值） |
| P-N27 字形预热落在开场动画第二帧 | 未覆盖 | **部分确认**（时机准确；"首页画出来之前"字面成立，但那一帧开场动画在动，"长帧看不见"不成立） |
| P-N29 导出改用 `"wt"` 模式 | 未覆盖 | **部分确认**（改动确认；provider 支持面无法静态确认；失败会正常报错，不静默） |

统计：覆盖 1 条；未覆盖 6 条 = 确认 1 / 部分确认 5 / 证伪 0 / 无法静态确认 0。

---

## 逐条详情

### I10 字形缓存文件里的负数码位 → **确认**（严重度按 P0 记）

- **触发**：`<persistentDataPath>/glyph-cache.txt` 里出现负数码位（文件损坏/截断后由外部工具补齐、手工编辑、或将来某版写入口径变化）。游戏自己只会写合法码位，所以要靠坏文件。
- **证据 1（解析）**：`Assets/Game/Runtime/OpenSekai/App/UI/GlyphWarmCache.cs:113-116`
  ```csharp
  if (int.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codePoint)
      && codePoint <= 0x10FFFF && (codePoint < 0xD800 || codePoint > 0xDFFF))
  { text.Append(char.ConvertFromUtf32(codePoint)); }   // "FFFFFFFF" → -1，通过前两个条件后在这里抛
  ```
- **证据 2（不兜底）**：`GlyphWarmCache.cs:41-44` 的 `catch` 只接 `IOException`/`UnauthorizedAccessException`；`ArgumentOutOfRangeException` 直接逃出 `Read`。调用点 `HomeScreen.cs:1622-1627` 的 `LibraryUi.WarmGlyphs(...)` 也不在任何 `try` 里（`RefreshLibrarySummary` 的 `try` 只包 `LoadItems`/`LoadSummaries`）。
- **证据 3（后果比原文更重）**：`HomeScreen.cs:1394-1403` 先把 `_introSummaryPending = false` 再调用刷新，异常逃出 `Update`；`_homeJacketsReady` 永远为 false，而 `HomeSplash.cs:194` 是
  ```csharp
  if (_time == HANDOFF && !jacketsReady) return;   // 手递手动不了
  ```
  `Skip` 只跳到 `HANDOFF`（`HomeSplash.cs:203-211`），跳过按钮此时已隐藏（`HomeSplash.cs:263`），`Interactable` 要求 `time >= HANDOFF + HANDOFF_DURATION`（`HomeSplash.cs:398`）。→ **每次启动都卡在开场动画的手递手处，游戏进不去**；`PlayStartupAnimation=false` 时更直接：`StartWithoutIntro`（`HomeScreen.cs:577-584`）同步调用刷新，异常经 `LibraryEntryPoint.Start`（async void）抛出，`_showHomeWhenReady` 等不到 `_homeJacketsReady`，首页永不出现。
- **对原文的修正**：原文说"首页在建出来之前就中断了"——实际上首页会被 `ShowHome` 显示（`StartIntro`），真正的后果是**开场动画永久停住、全局不可交互**；级别应从 P2 提到 P0/P1（触发仍需坏文件）。
- **置信度**：高（代码路径确定；无需实测即可复现，只要往缓存文件写一个 `FFFFFFFF`）。

### I11 内置浏览器下载的曲包元数据没对上 → **部分确认**

- **触发**：`ChartBrowserActivity` 没能在下载开始前拿到 `chartZone`，C# 侧就以"数据无法解析"落盘。
- **证据 1（C# 侧的落盘口径）**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/ChartRankCache.cs:120-121`
  ```csharp
  internal static void RecordWebDownload(string key, string zone, int publishedLevel, string hash, int installedLevel) =>
      Save(key, FromWeb(zone, publishedLevel, hash) ?? FromUnreadableResponse(hash, installedLevel));
  ```
  `FromWeb` 在 `zone` 不是 quality/abstract/beginner 或 `level <= 0` 时返回 null（`:111-115`），于是落到 `UnreadableResponse = true` 的 verdict。
- **证据 2（元数据确实可能拿不到，且代码自相矛盾）**：`Assets/Plugins/Android/com/opensekai/ChartBrowserActivity.java:151-152` 要求 `id.equals(rankedChartId)`，而 `rankedChartId` 只在 `/chart` 页由 `captureChart` 设置（`:175-177` 一进门就 `if (!"/chart".equals(path)) return;`）；但同一个文件的 `chartId()` 明确把 `/download` 认作合法页面（`:169`）。也就是说：**从 `/download?id=` 页发起的下载，永远不可能 matched**，`chartZone` 恒为 null。另外 `captureChart` 的 JS 依赖 `section.detail .detail-labels` 这个 DOM（`:182`），页面结构一变（或 `onPageFinished` 早于渲染出标签）就整段 `catch (JSONException)` 吞掉、`rankedChartId` 保持 null。
- **证伪部分**：原文的"被**永久**记为 Unranked""也不会再出现「检查」按钮"——前者不成立：`LibraryChartInfoPanel` 的详情卡有「刷新 Ranked 状态」按钮（`LibraryChartInfoPanel.cs:116-121`、`:174` 仅要求 `RankKey != null`，网页来源的 `os-` key 满足），点击走 `ChartRankLookup.CheckAsync` → `FetchVerdictAsync` 会重取 `/chart` 页并覆盖 verdict（`ChartRankLookup.cs:115-127`）。后者成立：`LibraryView.ChartInfoAccessFor`（`LibraryView.cs:704-710`）只在 `CachedLabel == PENDING` 时给「检查」，已经有 verdict（哪怕是 Unreadable）就变成「详情」。
- **无法静态确认的部分**：站点是否真的会用 `/download` 页发起 zip 下载、以及 DOM 选择器是否稳定——取决于 opensekai.com 的实现，静态看不到。
- **结论**：机制与"文案误导（把'没拿到元数据'写成'发布方返回的数据无法解析'）"确认；"永久"应改为"在手动刷新之前"，级别 P2 保留。
- **置信度**：机制高、触发路径中。

### P-N21 Next SEKAI 上架检查翻页无上限 → **已覆盖**（我方 `[P3] Next SEKAI 上架核验的翻页循环没有页数上限`）

- 我方条目位置：`Assets/Game/Runtime/OpenSekai/Infrastructure/Sonolus/SonolusClient.cs:128-149`。
- 复核对方额外那句"段位备歌也要等它结束"：**成立**。`App/Playback/DanSongPreparation.cs:77` 走 `client.GetLevelAsync(...)`，而 `GetLevelAsync` 内部 `await CheckNextSekaiPublicationAsync(...)`（`SonolusClient.cs:92-102`）。我方原条目未提段位，此处补记；不影响结论（同为无上限翻页）。

### P-N23 返回打歌时曲库整页同步构建 + 同帧预热另一布局 → **部分确认**

- **确认部分（返回打歌路径，必现）**：`LibraryScreen.Start` 在手上有结算时直接 `FinishBuild()`（`App/UI/LibraryScreen.cs:81-87`），而 `HomePageScreen.FinishBuild` 是
  ```csharp
  internal void FinishBuild() { while (!IsBuilt) AdvanceBuild(); _shapes = null; }   // HomePageScreen.cs:108-112
  ```
  `yield return null` 在 `FinishBuild` 里不产生帧，等于把全部分步构建压进同一帧。`LibraryView.BuildInitialListing` 的两个分帧循环因此变成同步循环：
  ```csharp
  _rowList.DeferBinding = _tileList.DeferBinding = !_presented;      // LibraryView.cs:195
  while (!ActiveList.BindNextVisibleCell()) yield return null;        // :200
  ...
  while (!_presented && other.PrewarmCell(_items.Count)) yield return null;   // :207
  ```
  `_presented` 在 `BeginBuild(context, parent, presented:false)` 时为 false，所以 `PrewarmCell` 循环会跑到"另一布局要显示的那一屏格子"全部造完为止——**同一帧里全部造出来**。`HomeScreen.ShowReadyLibrary`（`HomeScreen.cs:593-598`）同样走 `FinishBuild`。
- **只部分成立的部分**：用户在空闲预建（`PrepareHomePage` → `PrepareSelectedEntry`，2ms 预算）完成前点进曲库时，`PrepareContent` 是 `do { AdvanceBuild(); } while (!IsBuilt && now < deadline)`（`HomePageScreen.cs:82-86`），有 2ms 上限，**不会**把整页压成一帧；只有当单个构建步本身就超过 2ms 时才会出现长帧，而且此时卡片会停在展开态等构建完成（`HomeScreen.cs:714-722`）。所以该子命题应改为"最多一步长帧"，不是"整页同帧"。
- **影响**：从打歌返回（以及主题切换后的重建）那一帧承担全部曲库构建 + 两种布局预热，是明确的帧尖峰；对方归 P-2（性能悬崖）合理。
- **置信度**：高（同步语义确定）。

### P-N25 首页空闲预建完成后仍每帧执行 + 每帧 3 个字符串 → **部分确认**

- **确认部分**：`HomeScreen.Update` 在首页已显示且开场动画结束后每帧调用 `PrepareHomePage()`（`HomeScreen.cs:1406-1408`），而该函数在"预建全部完成"后没有终止条件：每帧仍然
  ```csharp
  for (int slot = 0; slot < HomeView.CARDS_PER_PAGE; slot++) {       // HomeScreen.cs:733
      using (FrameSpans.Measure("createPage")) screen = EnsureDestination(...);   // :738
      using (FrameSpans.Measure("prepare", screen.GetType().Name)) prepared = screen.PrepareIdle(size, 0d);  // :741
      if (!prepared) return; }
  ```
  即每帧 3 次 `EnsureDestination`（switch）+ 3 次 `PrepareIdle`（`IsBuilt` 后基本空转）+ 6 次 `FrameSpans.Measure` + 3 次 `GetType().Name`。`_settings` 建好后 `if (_settings == null)` 也只是跳过。
- **证伪部分**："每帧分配 3 个字符串"不成立：`FrameSpans.Measure(string,string)` 是
  ```csharp
  public static Scope Measure(string label, string detail) => new Scope(Active ? label + ":" + detail : null);  // FrameSpans.cs:27
  ```
  拼接发生在 `Active` 判断**之后**；release 下 `Active` 为 false（只有 `LongFrameLog.Install` 才置 true），所以**不分配**。参数求值确在 `Active` 之前（C# 语义），但求值的两个东西是 interned 字面量 `"prepare"` 与 `Type.Name`（IL2CPP 从元数据缓存的字符串），实践上不产生每帧分配。
- **修正后的结论**：这是一个"预建完成后仍在做无用每帧工作"的 P3（浪费但不分配、不尖峰），不是分配型 P2。
- **置信度**：高（`FrameSpans.cs:27` 明码）。

### P-N27 字形预热落在开场动画第二帧 → **部分确认**

- **确认部分（时机）**：`StartIntro` 先 `ShowHome(refreshSummary:false)`（`HomeScreen.cs:571`，`ShowHome` 里 `_homeShownFrame = Time.frameCount`、`:1342-1349`），再 `_introSummaryPending = true`（`:572`）；`Update` 里
  ```csharp
  if (_introSummaryPending && Time.frameCount > _homeShownFrame) {   // HomeScreen.cs:1394
      _introSummaryPending = false;
      using (FrameSpans.Measure("home.summary")) RefreshLibrarySummary();   // :1397 → WarmGlyphs
  }
  ```
  所以整库字形预热确实落在 `_splash.Play` 之后的第 2 帧（≈16ms 处），而不是首页绘制前的那一帧。
- **对"看不见"的判读**：首页此时确实"还没画出来"——`HomeSplash.Evaluate` 用 `_home.ApplyEnter(time - HOME_START)`，`HOME_START = 3.3s`（`HomeSplash.cs:43,397`），`ApplyEnter` 对负 elapsed 全部 `Span` 夹 0（`HomeView.cs:267-281`，注释写明"Before 0 everything is hidden"）。但**开场动画本身在动**（车道线 0.1s 起画，`HomeSplash.cs:23`），`Tick` 的 `MAX_FRAME_SECONDS = 0.05f`（`:83,196`）只是把这一帧的时间推进夹住，不会掩盖卡顿；这一帧的长耗时表现为开场动画**顿一下**。所以注释"where one long frame goes unseen"（`HomeScreen.cs:1623-1624`）不成立。
- **结论**：时机描述准确；"看不见"的判断需要修正（不是"不是首页画出来之前"，而是"首页不可见但动画可见"）。级别 P3。
- **置信度**：高。

### P-N29 导出改用 `"wt"` 打开输出流 → **部分确认**

- **确认部分（改动本身）**：`Assets/Plugins/Android/com/opensekai/ShareExportHelper.java:97-101`
  ```java
  if (code == REQUEST_CODE_SAVE) {
      try (InputStream input = new FileInputStream(request.source);
           OutputStream output = resolver.openOutputStream(uri, "wt")) {   // 旧实现是不带 mode 的 "w"
  ```
  旧代码是 `activity.getContentResolver().openOutputStream(destUri)`（见 diff `-` 行），新代码显式 `"wt"`。
- **无法静态确认的部分**："有的 DocumentsProvider 不支持 `wt`"——取决于具体 provider（云盘/文管实现），静态看不到；`DocumentsProvider.openDocument` 的 mode 支持面只能实测。
- **失败后果**：不是静默——`copy` 抛 `IOException` → `catch` → `request.finish("error:...")`（`:111-114`）→ C# `AndroidDocumentPicker.OnDocument` 抛 `IOException`（`:50-51`）→ 导出 UI 报错。所以最坏是"导出失败并提示"，不是丢数据。
- **结论**：改动确认；影响面无法静态确认；建议改回 `"w"` 或对 `"wt"` 失败回退 `"w"`。
- **置信度**：改动高、影响低。

---

## 我方独有（peer/G.md 未覆盖，交对方复核）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P1 | Android 文件选择在 worker 线程回调 Unity，导入/导出可能永不完成 | `Assets/Plugins/Android/com/opensekai/ShareExportHelper.java:93-115`、`App/Library/Storage/AndroidDocumentPicker.cs:24-41` |
| 2 | P2 | 索引残留但文件缺失的曲包：服务器页既不能下载也不能修好 | `App/UI/Server/SonolusLevelPage.cs:576`、`:613-619`、`Infrastructure/Sonolus/SonolusLevelInstaller.cs:133-145` |
| 3 | P2 | 剪辑的起止时间不做范围校验，保存区间与回放实际区间不一致 | `App/UI/Clips/ClipsScreen.cs:450-486`、`Game/Live/Runtime/PracticePlayback.cs:94-101` |
| 4 | P3 | 服务器详情页每次打开都重写 rank 缓存并触发曲库重绘 | `Infrastructure/Sonolus/SonolusLevelInstaller.cs:248-249`、`App/UI/LibraryPresenter.cs:75-85` |
| 5 | P3 | 首页「次游玩」与个人信息卡「次游玩」口径不同 | `App/UI/Home/HomeScreen.cs:1629-1651`、`:1680` |
| 6 | P3 | 剪辑页每次展示都在主线程重读三个文件 | `App/UI/Clips/ClipsScreen.cs:157-175`、`:290-346` |
| 7 | P3 | 一条坏剪辑记录会让整份剪辑不可读且无法在界面内修复 | `Game/Shared/Playback/PracticeClipStore.cs:29-36` |
| 8 | P3 | 非「首页/段位/服务器」页面回到前台时把剪贴板检查丢掉 | `App/UI/ClipboardImport.cs:96-104` |
| 9 | P3 | 系统日志行数上限调大后每 500ms 全量重写整个文件 | `Game/Shared/Diagnostics/LocalLogs.cs:78-96`、`:197` |
| 10 | P3 | 详情页刷新 Ranked 失败时异常逃出 `UniTaskVoid` | `App/UI/LibraryChartInfoPanel.cs:295-318` |
| 11 | P3 | 个人资料读取失败时成就/段位卡保留过期数字 | `App/UI/Home/HomeScreen.cs:1702-1707` |

（我方 `[P3] Next SEKAI 翻页无上限` 已被 P-N21 覆盖，未列入。）

## 复核范围说明

- 逐条回到 HEAD 源码核对，未采信 peer 给出的行号；peer 的 I10 行号（`GlyphWarmCache.cs:113-116`）与 HEAD 一致。
- 只核对了 peer 条目涉及的代码路径与本模块边界；`ShareExportHelper` 的 `wt` provider 行为、`opensekai.com` 的下载跳转方式属无法静态确认项，已单列。
- 未运行 Unity/构建；未修改除本文件外的任何文件。
