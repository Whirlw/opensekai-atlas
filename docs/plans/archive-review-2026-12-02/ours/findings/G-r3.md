# 模块 G 审查报告（独立审查员 G-R3）

- 审查范围：`c8a4891b..af6b4f73`，模块 G（首页、曲库、服务器、剪辑、Android 插件），131 文件 / +15639 行
- 主视角：性能与资源（25 ms 帧预算下的分帧构建、隐藏页渲染、封面与虚拟化、`VectorMesh`/`LibraryShapes` 生成成本、网络解析分配、每帧闭包/LINQ），同时覆盖整个模块
- 只做静态审查：未运行 Unity、未构建、未改仓库
- 结论：**有阻塞（4 条 P2）**，无 P0/P1。首页/曲库的分帧构建骨架是可信的（见「已验证不变量」），问题集中在三处：整库字形预热的规模无上限、首页可见期间每帧污染根 canvas、以及「网页下载 → rank 记录」在抓取失败时把谱面落成 Unranked。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | P2 | 首页首刷把整个曲库的文本一次塞进两张 2048² 动态 SDF 图集，成本与内存随曲库线性增长 | `HomeScreen.cs:1622`、`LibraryUi.cs:297` | 高 |
| 2 | P2 | 首页可见期间每帧改 chrome 的 RectTransform/CanvasGroup，整张根 canvas 每帧重新批处理 | `HomePager.cs:168`、`HomeView.cs:444`、`HomeCards.cs:577` | 中 |
| 3 | P2 | 曲库每次 Render（搜索每个键入）都同步释放并重绑整屏单元格，分帧绑定只在首次构建生效 | `LibraryPresenter.cs:124`、`LibraryView.cs:244`、`VirtualListView.cs:98` | 高 |
| 4 | P2 | 网页下载读不到发布信息时写入 UnreadableResponse，曲库把它当 Unranked（此前是「待确认」），且列表/分组不可自动恢复 | `ChartRankCache.cs:120`、`ServerChartDownloads.cs:132` | 中 |
| 5 | P3 | 剪辑页 `SetPresented` 在主线程同步等后台读盘（返回路径无 IsCompleted 检查） | `ClipsScreen.cs:197` | 高 |
| 6 | P3 | 剪辑/练习序列子系统（531 行新代码）零自动化测试，区间解析与剪辑持久化不变量无断言 | `PracticeSequence.cs`、`PracticeClipStore.cs`、`PracticeForm` | 高 |
| 7 | P3 | 新增 `ScoringHoldChains` 无测试；一条 tick 可进多条链，与 `HoldPoints >= HoldChains` 的计数不变量未对齐 | `NextRushChartLoader.cs:301`、`ScoreLogic.cs:70` | 低 |

---

### [P2] 首页首刷把整个曲库的文本一次塞进两张 2048² 动态 SDF 图集，成本与内存随曲库线性增长

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1622`（首次刷新调用预热）、`HomeScreen.cs:1588`（`LibraryText` 拼全库文本）、`Assets/Game/Runtime/OpenSekai/App/UI/LibraryUi.cs:297`（`WarmGlyphs`）、`LibraryUi.cs:310`
- **证据**：
  ```csharp
  // HomeScreen.cs:1588
  text.Append(manifest.title).Append(manifest.scoreTitle).Append(manifest.composer).Append(manifest.lyricist)
      .Append(manifest.arranger).Append(manifest.singer).Append(manifest.description).Append(manifest.userName);
  // LibraryUi.cs:309-313: 整库文本 + 历史缓存一次性加进两张正文字体
  string cjk = SYMBOL_WARM_CHARACTERS + text;
  fonts[0]?.TryAddCharacters(cjk + _keptGlyphs[0]);
  fonts[1]?.TryAddCharacters(cjk + _keptGlyphs[1]);
  ```
- **触发**：冷启动首次进入首页（`_libraryGlyphsWarmed` 为 false 的第一次 `RefreshLibrarySummary`）。曲库越大（尤其带长 `description` 的谱面）`text` 越长；`TryAddCharacters` 同步光栅化每一个此前不存在的字形并写入动态图集。
- **影响**：`SourceHanSansSC-Medium/Bold SDF_Dynamic.asset` 均为 `m_AtlasWidth/Height = 2048`、`m_IsMultiAtlasTexturesEnabled = 1`，即每张图集 4 MB（Alpha8）且会继续开新图集。曲库文本里出现的汉字数随曲库无上限增长：三千字上下就要多开 1–2 张 4 MB 图集，并产生一次数百毫秒级的主线程光栅化。这次操作**不在任何 `FrameSpans.Measure` 区间内**（`HomeScreen.cs:1626` 裸调用），长帧日志里会出现一个无法归属的长帧，调性能时会被误判成别的模块。注释说「First called before the home is drawn, where one long frame goes unseen」，但 splash 后仍有一帧是可见的（`StartIntro` 路径下 `RefreshLibrarySummary` 由 `Update` 的 `_introSummaryPending` 分支在 splash 播放期间触发，此时画面在动）。
- **置信度**：高（字体资产参数与代码路径均已核实；具体毫秒数未实测）
- **建议**：只预热「当前屏会显示的字」+ 历史缓存，其余交给逐帧摊销（每帧最多 N 个字符，或按包分批），并给这段加 `FrameSpans.Measure`。
- **需实测**：是，真机 + 500 首以上曲库，测冷启动首页首帧与动态图集数量。

### [P2] 首页可见期间每帧改 chrome 的 RectTransform/CanvasGroup，整张根 canvas 每帧重新批处理

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomePager.cs:168`（`HomeEdgeHandle.Apply`）、`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeView.cs:444`（`ApplyHandles` 每帧调用）、`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeCards.cs:577`（`HomeFeatureCard.Tick` 每帧写状态点颜色）
- **证据**：
  ```csharp
  // HomePager.cs:168-177，每帧在 idle 时钟里被调用
  internal void Apply(float shown, double time)
  {
      _group.alpha = shown;
      _group.blocksRaycasts = usable;
      _button.interactable = usable;
      float nudge = Mathf.Sin(HomeMotion.Span(phase, 0f, 0.35f) * Mathf.PI);
      _glyph.anchoredPosition = new Vector2(_direction * 5f * nudge, 0f);
  }
  // HomeView.cs:251 —— Tick 每帧调用 ApplyHandles()
  // HomeCards.cs:580-583 —— 每帧写 _statusDot.color
  ```
- **触发**：首页可见且 idle 动画在跑（`HomeScreen.StartIdle` 的 `LMotion` 每帧回调 `TickIdle`）。`HomeEdgeHandle` 建在 `chrome` 上（`HomeView.cs:180-184`），`HomeFeatureCard` 的状态点在卡片框体上——两者都不在各自卡片为动画专门建的子 Canvas 里。
- **影响**：`_glyph.anchoredPosition` 在 2/3 的时间片里每帧变化，RectTransform 变更会把**根 canvas** 标脏，于是整张首页 canvas（header/footer/tabs/九个卡片框体）每帧重新批处理。这正是代码自己量过的量级：`HomeScreen.cs:1356-1357` 的注释提到切 canvas 会「rebatched the whole home（12.1）」，而各卡片把动态美术放进自己的 Canvas 就是为了避免这件事（`VectorGraphic.cs:19-22`、`HomeCards.cs:180`、`HomePlayerCards.cs:103/134`）。现在 chrome 的每帧写入把这层保护抵掉了。首页是常驻页面，这是稳态开销，不是一次性长帧。
- **置信度**：中（写入路径与层级已核实；实际重批成本需 Profile 确认，Unity 对相同值的 RectTransform/CanvasGroup 赋值是否提前返回未逐一核实）
- **建议**：`Apply` 里先比较再写（`if (_group.alpha != shown)` 等），并把 chevron 的 nudge 挪进它自己的子 Canvas；状态点颜色同样只在变化时写。
- **需实测**：是，真机在首页静置，看 `[FrameWork]` 的 `afterCanvases`/`canvases` 均值与 UGUI 重批次数。

### [P2] 曲库每次 Render（搜索每个键入）都同步释放并重绑整屏单元格，分帧绑定只在首次构建生效

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/LibraryPresenter.cs:124`（`SetSearch` 直接 `Render()`，无防抖）、`Assets/Game/Runtime/OpenSekai/App/UI/LibraryView.cs:244`（`list.SetItemCount`）、`Assets/Game/Runtime/OpenSekai/App/UI/VirtualListView.cs:98`（`Rebuild` → `ReleaseAll` → `Refresh(int.MaxValue)`）
- **证据**：
  ```csharp
  // LibraryPresenter.cs:124
  internal void SetSearch(string text) { _model.SearchText = text ?? string.Empty; Render(); }
  // VirtualListView.cs:98-106
  internal void Rebuild()
  {
      ReleaseAll();                                  // 每格 Release：取消封面加载、清空文本
      _layout = _layoutForWidth(_viewportSize.x);
      _content.sizeDelta = ...;
      ClampScroll();
      Refresh();                                     // DeferBinding=false → 绑定预算 int.MaxValue
  }
  // VirtualListView.cs:109 / 143-150：DeferBinding 只在首次构建时被 LibraryView 打开
  ```
- **触发**：在曲库顶栏搜索框输入任意字符（`search.onValueChanged` → `SetSearch`）、切分组/排序/视图模式、导入后 `Refresh()`。每次都会 `LibraryModel.Build` 全量过滤排序 + `ReleaseAll` 丢弃整屏格子 + 单帧内重绑整屏。
- **影响**：`LibraryView.cs:203-207` 的注释自己量过：「the first switch between list and grid made a screenful of them at once（~42 ms for the grid on a Dimensity 8100）」。搜索路径每键入一次就走一遍同量级的工作（网格模式尤其），而这一页的分帧机制（`BindNextVisibleCell` / `PrewarmCell`）只覆盖首次构建和预热，不覆盖 Render。25 ms 预算下，低端机连续输入会出现每键一次掉帧，且每次都重新排队封面解码。
- **置信度**：高（路径与预算值均来自源码；具体毫秒依赖曲库规模）
- **建议**：`SetSearch` 走 150–250 ms 防抖；`SetItemCount` 在条目数不变时只重绑、不 `ReleaseAll`；重绑改用现有 `BindNextVisibleCell` 的逐帧预算（把 `DeferBinding` 临时打开并按帧推进）。
- **需实测**：是，真机网格模式、1000 首曲库，连续输入 6 个字符测每帧时长。

### [P2] 网页下载读不到发布信息时写入 UnreadableResponse，曲库把它当 Unranked（此前是「待确认」），且列表/分组不可自动恢复

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/ChartRankCache.cs:120`（`RecordWebDownload` 的兜底）、`ChartRankCache.cs:27`（`Matches` 要求 `Ranked`）、`Assets/Game/Runtime/OpenSekai/App/UI/ServerChartDownloads.cs:132`（调用点）、`Assets/Game/Runtime/OpenSekai/App/UI/LibraryView.cs:707`（`ChartInfoAccessFor`）
- **证据**：
  ```csharp
  // ChartRankCache.cs:120-121
  internal static void RecordWebDownload(string key, string zone, int publishedLevel, string hash, int installedLevel) =>
      Save(key, FromWeb(zone, publishedLevel, hash) ?? FromUnreadableResponse(hash, installedLevel));
  // ServerChartDownloads.cs:102 —— zone 只在内置浏览器 JS 抓取命中时才有值
  string zone = item["chartZone"]?.Type == JTokenType.String ? (string)item["chartZone"] : null;
  // ChartRankLookup.cs:146-150 —— 有 verdict 就不是 PENDING，于是标签是 UNRANKED
  internal static string Label(Verdict verdict, string hash, int level) =>
      verdict == null ? PENDING : verdict.Matches(hash, level) ? RANKED : UNRANKED;
  ```
- **触发**：从内置浏览器下载曲包，但 `ChartBrowserActivity.captureChart`（`ChartBrowserActivity.java:175-203`）没能拿到 zone/level——它的 `matched` 要求下载发起页是 `/download` 且 JS 在 `section.detail .detail-labels` 里读到 `zone-badge`，站点改版、从 `/chart` 页直接点 CDN 下载、或旧记录没有 `chartZone` 字段，都会落到 `zone=null, level=0`。
- **影响**：这类谱面会写入一个 `Ranked=false, UnreadableResponse=true` 的永久 verdict；`LibraryModel.IsRanked` 因此为 false，列表徽章、`LibraryModel:403` 的分组列都按 Unranked 呈现。而在本次改动之前，没有 verdict 时标签是「待确认」（PENDING），`ChartInfoAccessFor` 会给出「检查」按钮。现在 `CachedLabel != PENDING` 成立，按钮变成「详情」，玩家必须进详情卡再点一次「刷新」才会重新联网核验（`LibraryChartInfoPanel.cs:295-318`）。也就是说：一次抓取失败会把一张 Ranked 谱面按 Unranked 记进曲库，并额外要求玩家手动操作才能纠正。
- **置信度**：中（链路已核实；实际命中率取决于发布站点 DOM 与下载入口，无法静态确定；未确认是否有意如此设计）
- **建议**：抓取失败时只记 `ScoreKey`/`Level` 而不落 `UnreadableResponse`（保持 PENDING 语义），或者让 `CachedLabel` 对 `UnreadableResponse` 返回 PENDING 以便列表直接给出「检查」入口。
- **需实测**：是，真机从内置浏览器任意入口下载一张 Ranked 谱面，看曲库里它是「待确认」还是 Unranked。

---

### [P3] 剪辑页 `SetPresented` 在主线程同步等后台读盘（返回路径无 IsCompleted 检查）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Clips/ClipsScreen.cs:197`
- **证据**：
  ```csharp
  internal override void SetPresented(bool presented, bool animate)
  {
      FinishBuild();          // 首次展示时把整页建完（同步）
      ...
      var saved = _entryRead?.GetAwaiter().GetResult();   // 没有 IsCompleted 检查
      _entryRead = null;
      Reload(saved ?? ReadSavedClips(ClipStore, TemplateStore));
  ```
- **触发**：练习结束回到曲库场景时，`HomeScreen.RestoreClipsAfterPractice` → `EnsureClips()`（新建、`deferBuild: true`）→ `Restore(draft)` → `SetPresented(true, false)`。正常首页路径靠 `ClipsScreen.PrepareSelectedEntry` 里的 `&& _entryRead.IsCompleted`（`:144-148`）挡住，返回路径没有这层保护。
- **影响**：主线程阻塞在 `Task.Run(ReadSavedClips)` 的磁盘读取上（读全部剪辑 + 模板 JSON）；同时 `FinishBuild()` 在这一帧把整页构建完。两者叠加在「练习结束回曲库」这个正常路径上，表现为返回时一次可感知的卡顿。
- **置信度**：高
- **建议**：`SetPresented` 改成异步等待（未完成时先显示已缓存的列表、完成后再 `Reload`），或让返回路径也走 `PrepareSelectedEntry`。
- **需实测**：是，剪辑页存 20+ 条剪辑，真机反复开局/返回。

### [P3] 剪辑/练习序列子系统（531 行新代码）零自动化测试，区间解析与剪辑持久化不变量无断言

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Playback/PracticeClipStore.cs`、`PracticeSequence.cs`、`PracticeTemplate.cs`、`PracticePlan.cs`、`PracticeMarkerStore.cs`、`Assets/Game/Runtime/OpenSekai/App/UI/PracticeForm.cs`；对照 `Assets/Tests/EditMode/` 下本模块新增的 11 个测试文件
- **证据**：本模块新增测试只有 `BrandArtTests`、`GlyphWarmCacheTests`、`RowButtonShapeTests`、`NextRushChartLoaderTests`、`LocalLogTests`、`LibraryPresenterTests`、`FramerateUtilityTests`、`SonolusInstallIndexTests`、`SonolusLiveServerTests`、`SonolusProtocolTests`。没有任何一个覆盖 `PracticeForm.ReadRange`/`ReadSequence`、`PracticeClipStore.Save/Delete`、`PracticeSequence.Advance` 的相位推进，或 `ClipsScreen.Restore` + `SaveOnReturn` 的自动保存。
- **触发**：修改区间语法、时长格式化、模板 JSON 形状或 `Clip` 的 repeat 语义时，回归只能靠手点真机发现。
- **影响**：「剪辑区间」这条主路径（`0.1 s` 最短、`to == null` 表示到谱尾、`END_SLACK_SECONDS` 判等、`WithoutRests` 去掉休止）全部没有机器可验证的边界；`PracticeSequence.Advance` 里 `while (Phase == Resting && elapsed >= RestRemainingSeconds)` 的多次跨休止推进也没有用例。`NextRushChartLoaderTests` 已证明本仓愿意写细粒度用例，这里属于明显缺口。
- **置信度**：高
- **建议**：补 3 类纯 C# 用例：`ReadRange("62.5"/"1:02.5"/"")` 的边界与异常；`PracticeSequence` 在 `repeat` 与跨多休止下的一次 `Advance`；`PracticeClipStore` 的增改删往返 + 损坏文件报错。
- **需实测**：否

### [P3] 新增 `ScoringHoldChains` 无测试；一条 tick 可进多条链，与 `HoldPoints >= HoldChains` 的计数不变量未对齐

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Charts/NextRushChartLoader.cs:301`（`ScoringHoldChains`）、`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/ScoreLogic.cs:70`（消费端）、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/AchievementIndex.cs:263`（成就门槛）
- **证据**：
  ```csharp
  // NextRushChartLoader.cs:313 / 330-331：同一个 owner 的全部 section 都会被加进去
  var byHead = sections.Values.Distinct().ToLookup(section => section.head);
  else if (owner != null)
      foreach (var section in byHead[owner]) Add(section);
  // ScoreLogic.cs:72-73
  _score.holdChains = chart.ScoringHoldChains.Length;
  foreach (var chain in chart.ScoringHoldChains) _holdPoints.UnionWith(chain);
  // AchievementIndex.cs:263：要求点数不少于链数
  return p.HoldChains >= goal.Threshold && p.HoldPoints >= p.HoldChains && p.PerfectHoldPoints == p.HoldPoints
  ```
- **触发**：分支谱面里两个（head 相同、tail 不同的）判定区间共享同一个 `activeHead` 时，落在两段重叠范围内的 tick 会被同时加入两条链。此时 `holdChains`（链数）可能大于 `holdPoints`（并集大小），成就门槛的第一项恒不成立。
- **影响**：「全 hold 点 Perfect」类成就对分支谱面可能永远无法解锁；`LiveScore.holdChains` 的显示值也可能偏大。仅影响 NextRUSH 分支/跨链谱面，普通谱面不受影响。
- **置信度**：低（无法静态确认这种分支形态在真实谱面中的可达性；缺一份真实分支谱面 fixture 来判定 `byHead` 是否真的会返回 >1 个共享 head 的 section）
- **建议**：给 `ScoringHoldChains` 加「每条评分 tick 恰好属于一条链」的单元断言（用现有 `NextRushChartLoaderTests` 的谱面构造方式），或在生成端显式保证一个 tick 只归属一条链（按 `_graphBars` 的确定顺序取第一条）。
- **需实测**：是，找一张带分支 Connector 的 NextRUSH 谱面跑一局，比对 `holdChains`/`holdPoints`。

---

## 已验证不变量（不报为问题）

以下是我按主视角重点核对后**确认成立**的点，记录在此以免后来者重复排查：

1. **隐藏页面不渲染**：每个部分（Library / Server / Clips / Home / Shop / Profile / Dan / Achievements）各自持有 `Camera` + `RenderMode.ScreenSpaceCamera` 的 canvas，隐藏只关相机与 raycaster（`HomeScreen.cs:1361-1366`、`LibraryView.cs:653-676`、`HomePageScreen.cs:67-78`）。`LibraryUi.IsShown`（`LibraryUi.cs:79-80`）把「相机被关」也算作隐藏，`VectorGraphic.Update`（`VectorGraphic.cs:88-93`）据此停掉每帧重绘。canvas 保持 enabled 是有意的（避免回来时整页重建），代价为「隐藏期间若有人写标签会重绘一次」，可接受。
2. **被选中页面的构建预算**：`SELECTED_PAGE_BUILD_SECONDS = 0.002`（`HomeScreen.cs:31`、`:711`），`HomePageScreen.PrepareContent` 的 `do/while` 保证每帧至少推进一步、最多推到 deadline（`HomePageScreen.cs:82-86`）；idle 路径 `deadline = 0` 时严格一帧一步（`HomeScreen.cs:741`）。`RoundPreload.Advance` 在 worker 上跑光栅化，主线程只做纹理上传且每帧至少一个、到 deadline 就停（`LibraryShapes.cs:136-166`），滑动手感关键的大圆角不会卡在主线程生成。
3. **曲库虚拟化与封面缓存**：`VirtualListView` 复用池 + 视图范围字典无每帧分配（`Dictionary` 枚举器是结构体，`_releaseScratch` 复用）；`JacketThumbnails` 把文件读、缩放、调色板都放到线程池，解码 sprite 走有界 LRU，失败结果也缓存（`JacketThumbnails.cs:137-167`）。`LibraryPreview.MusicVolume` 每帧读的 `ApplicationLocalSettings.LoadFromStorage()` 有静态缓存（`ApplicationLocalSettings.cs:74-98`），不是每帧反序列化。
4. **排行榜天空/奖章的每帧成本被隔离**：`HomeRankingSky`（24 颗漂移星 + 10 条连线 + 3 轨道 + 10 个微粒，共约 65 个 `Image` 每帧写颜色/位置）与 `RankingBadge` 都挂在卡片自己的子 Canvas 下（`HomePlayerCards.cs:103`、`:134`），只重批自己那一层；`RankingBadge` 用预生成的 crest 精灵，不是每帧重画 `VectorMesh`。
5. **`VectorMesh` 网格生成**：顶点/索引列表复用、`IShade` 用 `readonly struct` 避免每帧装箱（`VectorMesh.cs:21-22`、`:492-497`）；`Segments`/`Glow` 的细分数按半径与 feather 自适应并夹在 9..72 / 10..24，未发现随屏幕尺寸爆炸的路径。
6. **`FrameSpans` 在未开启长帧日志时零成本**：`Measure(label, detail)` 在 `Active == false` 时不拼 `label + ":" + detail`（`FrameSpans.cs:24-27`），`Scope` 是结构体。
7. **`NextRushChartLoader` 可在线程池跑**：该文件不引用任何 `UnityEngine`（全文件 grep 无匹配），`ReadDownloadedChartAsync` 里 `LiveBundleConfig` 也在进入线程池前取好（`SonolusLevelInstaller.cs`），`InstallAsync` 的谱面校验放到 worker 是对的。
8. **`ScoringHoldChains` 的字典取值不会 KeyNotFound**：`SeparateBranchedSections` 先于 `BindGraphEdges` 执行（`NextRushChartLoader.cs:172/177`），`_graphEdges` 的键必在 `_graphBars` 中；`_outgoingBars.Count == _edges.Count`（`:189`）保证 `_outgoingBars[entity]` 对每个 `_edges` 键都存在。
9. **Android 文档复制移出了主线程**：`ShareExportHelper.OnActivityResult` 现在把 `copy()` 放到 `OpenSekaiDocumentCopy` 线程并加了字节上限（`ShareExportHelper.java:93-129`），比旧的同步 `copyFileToUri` 好；`MiniWebView` 的下载记录从「路径字符串」升级为带 `pageUrl/downloadUrl/chartZone/chartLevel` 的 JSON 且兼容旧记录（`MiniWebView.java:108-111`）。

## 测试评价（本模块内）

- **真断言、值得保留**：`LibraryPresenterTests.RankGroupsFollowThePublisherVerdictForEachInstalledCopy`（同一 `UnCh-` 键下 4 个安装副本，逐一断言 Ranked/Unranked 分组与计数、以及 verdict 变化后列表分组是否重排）确实覆盖了 rank 缓存的真实不变量；`ImportWithoutAManifestReportsFailureAndKeepsTheLibrary` 覆盖导入失败不破坏曲库；`NextRushChartLoaderTests` 新增的 8 个用例覆盖了 guide 前导、跨附着链、trace/flick 音效归属、恒定滚动等判定侧不变量。
- **仍有缺口**：见 P3 #6（剪辑/练习序列全零）、#7（ScoringHoldChains）；另外 `BrandArtTests`/`RowButtonShapeTests` 只断言几何/角点取值，属于把绘制常量钉住，价值有限（不单独报）。

## 覆盖与未读

- **逐行读完**：`HomeScreen.cs`、`HomeView.cs`、`HomePager.cs`、`HomePageScreen.cs`、`HomeRankingSky.cs`、`HomePlayerCards.cs` 关键段（前 380 行 + Tick/绑定段）、`HomeCards.cs`（Tick 段与卡片骨架）、`VectorMesh.cs`、`VectorGraphic.cs`、`LibraryShapes.cs`、`LibraryUi.cs`、`LibraryView.cs`、`LibraryPresenter.cs`、`VirtualListView.cs`、`LibraryScreen.cs`、`LibraryScreen.Build.cs`、`LibraryModes.cs`（前 200 行）、`LibraryPreview.cs`、`ClipsScreen.cs`、`ClipsView.cs`（前 500 行 + 绑定段）、`ClipRangePicker.cs`、`ClipboardImport.cs`、`LibraryChartInfoPanel.cs`（Rank 段）、`ChartRankCache.cs`、`ChartRankLookup.cs`、`SongPackageSource.cs`、`SonolusClient.cs`、`SonolusPreviewPlayer.cs`、`ServerScreen.cs`（Build 段）、`ServerChartDownloads.cs`（diff）、`NextRushChartLoader.cs`（Build 主流程 + 分支图段）、`LongFrameLog.cs`、`FrameSpans.cs`、`GlyphWarmCache.cs`、`PracticeClipStore.cs`、`PracticeSequence.cs`、`ApplicationLocalSettings.cs`、`JacketThumbnails.cs`、三个 Android Java 文件、`ShareExportHelper`/`ChartBrowserActivity`/`MiniWebView` 的 diff。
- **只略读（依赖 diff 与调用点判断）**：`HomeSplash.cs`、`BrandEmblem.cs`、`BrandSprites.cs`、`HomeShopArt.cs`、`HomeClipArt.cs`、`HomeMultiplayerCard.cs`、`HomeTheme.cs`、`LibraryCells.cs`、`LibraryBadges.cs`、`LibraryDetailPanel.cs`、`LibrarySettingsPanel.cs`、`LibraryDropdown.cs`、`LibraryWidgets.cs`、`LibraryTheme.cs`、`HomeCards.cs` 的美术类、`LibraryChartInfoPanel` 的滚动/布局段、`SonolusLevelPage.cs`、`SonolusText.cs`、`ServerListPage.cs`、`LocalLogPanel.cs`、`LocalLogExport.cs`、`PerformanceHud.cs`、`NextRushScrollCompiler.cs`、`SonolusLevelInstaller.cs`（仅读了 diff 与 `FindPlayableInstalled`/`ObserveRankAsync` 相关段）。
- **未读**：`LibraryActionRow.cs`、`LibraryLongPress.cs`、`LibraryModal.cs`、`LibraryImport.cs`、`LibraryRankRulesPanel.cs`、`RateBadge.cs`、`UiPalette*.cs`、`LiveRateBadges.cs`、`LibraryWordmark/BrandArt` 细节、`Dan`/`Shop`/`Profile`/`Achievements`/`Packs` 包（非本模块）、`Core/Settings/LiveSettingData.cs`、`Game/Screens/*`、`Shared/Diagnostics/LatencyCapture.cs`/`LiveTrace.cs` 其余部分、`PlayResult.cs`、`RankingSettlement.cs`、`DanLiveSong.cs`、`LocalLogs.cs` 只读了主体（Tests 对应的配额/过期逻辑未逐行核对）、`Assets/Tests/*` 只读了 `LibraryPresenterTests` 全文与其余测试的方法名清单。
- **剩余风险**：
  1. 首页/曲库的**稳态**帧成本（P2 #2、#3）只能靠真机 Profile 定论，我给出的量级依据全部来自代码注释里的既有测量。
  2. 服务器/个人/商店/成就页只做了结构核对，没有逐个核对「每帧写图形」的路径——同类问题可能在这些页面的卡片 Art 里也存在（它们的 Art 也确实多数落在自己的子 Canvas 下，风险中等偏低）。
  3. `UnreadableResponse`（P2 #4）是否属于刻意设计，需要产品侧确认；从代码看它把「读不到」和「不是 Ranked」在标签层合并了。
  4. 剪辑子系统的 `PracticeLiveControls`/`ClipPassOverlay` 播放控制（音频/视频开销）我只读了 `ClipPassOverlay` 的 `LateUpdate → Refresh` 与 `ClipRangePicker` 的 `Update`（两者都只在控件存在期间运行，未见每帧分配），真机上的剪辑循环播放开销未评估。
