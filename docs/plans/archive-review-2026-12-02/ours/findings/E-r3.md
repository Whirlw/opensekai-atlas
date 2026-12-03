# 模块 E 独立审查（审查员 E-R3）

范围：`.review/scope/module-E.md` 的 37 个文件（生产 34 / 13.2k 行，测试 3 / 1.2k 行），
`App/UI/Achievements`、`App/UI/Profile`、`App/UI/Shop`、`App/UI/Themes`、`Core/Settings/UiThemes.cs`。
主视角：性能、资源、测试；仍覆盖整个模块。只做静态审查，未运行 Unity / 未构建。

## 汇总

| 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- |
| P2 | 换主题后商店由 `FinishBuild()` 同步整页构建，绕开分帧构建与形状预生成 | `HomeScreen.cs:1261`、`ShopScreen.cs:88`、`HomePageScreen.cs:108` | 高 |
| P2 | 成就页每次关闭后再打开都会丢弃“已准备好”状态，重读进度并重建列表 | `AchievementScreen.cs:126`、`:255`、`:212` | 高 |
| P2 | 动态背景预览每张卡都重建整台 live，并长期占用 720p + 深度 24 的 RenderTexture | `ShopStageDemo.cs:100`、`:138`、`ShopPurchasePanel.cs:80` | 中 |
| P3 | `SpecialPlateArt.Create` 每次绑定都新建一套几何（特殊奖牌行的滚动分配） | `AchievementMedal.cs:179`、`SpecialPlateArt.cs:171` | 高 |
| P3 | 新页面的卡片描边写死 1f，`UiSkin.OutlineWidth` 对它们不生效（BLOCK 主题失效） | `AchievementView.cs:662`、`ProfileView.cs:523`、`ShopView.cs:566`、`ShopTile.cs:59` | 高 |
| P3 | 测试缺口：成就页“重开”路径、`ShopStageDemo`、换主题后的宿主重建都没有断言 | `AchievementPageTests.cs:348`、`ShopPageTests.cs:501` | 高 |
| P3 | `ShopScreen.Update` 上的 XML 注释是 `SetFilter` 的，`SetFilter` 自己没注释 | `ShopScreen.cs:211` | 高 |

结论：**未发现 P0/P1**。新增的成就、个人页、商店、主题代码在“每帧分配”“纹理泄漏”“列表一次性建满”三项上基本干净（详见「覆盖与未读」的复核结论），
需要修的是上面三条 P2 的性能/资源问题（都不阻塞发布，但都在玩家能看到的时刻发生）。

---

### [P2] 换主题后商店由 `FinishBuild()` 同步整页构建，绕开分帧构建与形状预生成

- **位置**：
  - `Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1261`（`RebuildInNewTheme`）
  - `Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:88`（`SetPresented` 第一行 `FinishBuild()`）
  - `Assets/Game/Runtime/OpenSekai/App/UI/Home/HomePageScreen.cs:108`（`FinishBuild` 循环吃完整个 `Build()`）
- **证据**：
  ```csharp
  // ShopScreen.cs:88-90
  internal override void SetPresented(bool presented, bool animate)
  {
      FinishBuild();            // deferBuild:true 的页面，这里把整页一次建完
  // HomePageScreen.cs:108-112
  internal void FinishBuild()
  {
      while (!IsBuilt) AdvanceBuild();   // 主线程一次性推进 Build() 的所有 yield
      _shapes = null;                    // 形状预生成直接丢弃，不 Advance
  }
  // HomeScreen.cs:1261-1270
  private System.Collections.IEnumerator RebuildInNewTheme(string message)
  {
      yield return null;                       // 下一帧
      HomeScreen next = Rebuild();             // Destroy 旧 HomeScreen，新建
      next.ShowShopImmediately();              // -> EnsureShop().SetPresented(true, false)
  ```
- **触发**：在商店里对已拥有的主题点「使用」/「停止使用」（`ShopScreen.ToggleTheme`，`:342` 调 `UiThemeCatalog.Apply` 后 `ThemeChanged.Invoke`），下一帧宿主重建，
  `ShowShopImmediately()`（`HomeScreen.cs:368`）里 `EnsureShop()` 用 `deferBuild: true` 新建 `ShopScreen`，随后 `SetPresented(true,false)` 直接 `FinishBuild()`。
- **影响**：正常路径下商店页是 `PrepareSelectedEntry` 逐帧建出来的（`ShopScreen.PrepareContent` 还专门分帧建商品格），
  这条路径把它变成**单帧内建完整页**：整个 `Build()` 迭代器（背景光斑、`ShopView.Build` 的十几次 yield、`ShopCoin` 的分步构建、橱窗、兑换卡、Toast、幕布）+ 所有未命中的圆角/环形精灵的 CPU 生成与纹上传都在同一帧。
  换主题是玩家盯着屏幕看的一次操作，表现就是“主题切过去时卡一下”。同理，任何 `PrepareEntry` 里本应处理的形状预生成也不会发生（`_shapes` 被 `FinishBuild` 置空）。
- **置信度**：高（代码路径确定；量级未实测）。
- **建议**：宿主重建时不要走 `SetPresented` 的同步兜底，改为让新商店页按正常的 `PrepareSelectedEntry`/`PrepareIdle` 分帧准备（幕布或过渡动画期间完成），或在 `SetPresented` 里先 `PrepareEntry` 再 show。
- **需实测**：是——真机（Dimensity 8100 级）在商店里切换主题，记录切换帧的长帧日志（看 `ShopScreen` 的 `step*` 与首次 `LibraryShapes` 命中间隔）。

### [P2] 成就页每次关闭后再打开都会丢弃“已准备好”状态，重读进度并重建列表

- **位置**：
  - `Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementScreen.cs:126`（`reuse` 判定）
  - 同文件 `:212`（`PrepareContent`）、`:255`（`ResetPreparation`）
- **证据**：
  ```csharp
  // :126-133  “数据没变就不用重读”——但紧接着把 prepared 也清掉了
  bool reuse = _prepared && _preparedSize == ((RectTransform)_canvasRoot.transform).rect.size;
  if (reuse) { try { reuse = ReferenceEquals(_source, Store.ReadAchievements()); } catch { reuse = false; } }
  if (reuse) ResetPreparation();     // _prepared = false; _source = null; _preparation = null; _binding.Dispose()
  else Reload();
  // :255-263
  private void ResetPreparation()
  {
      _binding?.Dispose(); _binding = null; _prepared = false; _prepareFailed = false; _source = null; _preparation = null;
  }
  ```
- **触发**：进一次成就页 → 退出回首页（成就卡所在的那一页）→ 首页空闲循环 `PrepareHomePage` 对当前页的 4 个目的各调 `PrepareIdle`（`HomeScreen.cs:733-742`）；
  此时 `_prepared == false`，于是 `PrepareContent` 重新 `Store.ReadAchievements()`、重新 `Store.ReadHistory(0,1)`、重新 `Task.Run(new EntryData(source))`（145 项重新 Group/Sort），
  再跑一遍 `View.BindSteps()`（`AchievementView.cs:218`，`BeginList` 会把 `_listContent.anchoredPosition` 归零、停滚动、逐行重建可见行）。
  下一次进成就页 `PrepareSelectedEntry` 通过后 `SetPresented` 又走一遍 `reuse → ResetPreparation`，循环往复。
- **影响**：`reuse` 分支把自己刚校验过的状态作废：**每次访问成就页都多付一次完整准备**（一次进度文件读 + 一个工作线程任务 + 一次可见行重建），
  真正的收益（`_prepared` 命中后 `PrepareContent` 立即返回）永远拿不到；且这份工作发生在**首页可见时**，会让首页掉一帧。
  `IsEntryPrepared`（`:63`）在呈现后恒为 false，`HomeScreen.InvalidatePreparedProgress`（`HomeScreen.cs:1692`）的语义也一起失效。
- **置信度**：高（纯控制流；未实测耗时）。
- **建议**：`reuse` 分支保留 `_prepared = true`（只跳过 `Reload()`，不调 `ResetPreparation()`）；`ResetPreparation` 只在尺寸变化/存储换源/进度失效时调用。
- **需实测**：否（可在 EditMode 补一个「SetPresented(false) → SetPresented(true) 后不再产生新的 EntryData/绑定」的断言，见 P3 测试缺口）。

### [P2] 动态背景预览每张卡都重建整台 live，并长期占用 720p + 深度 24 的 RenderTexture

- **位置**：
  - `Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopStageDemo.cs:100`（`StartAsync`）、`:138`（`EnsureTexture`）
  - `Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopPurchasePanel.cs:80`（每张兑换卡一个实例）、`:126`（`Open` 即 `_demo.Show`）
- **证据**：
  ```csharp
  // ShopStageDemo.cs:138-149
  _texture = new RenderTexture(width, 720, 24, RenderTextureFormat.ARGB32) { ... };
  _texture.Create();                       // 只在 Dispose 里 Release（:91-98）；Stop() 不释放
  // ShopStageDemo.cs:62-77  Show(): 同一个 stage 直接 return，换一张卡则 Stop() 后重新 StartAsync
  if (string.Equals(stageId, _wanted, StringComparison.Ordinal) && (_current != null || _pending != null)) return;
  Stop();                                   // Destroy(_current.gameObject) —— 整台 live 视图树丢掉
  StartAsync(stageId, cancellation).Forget();  // 280 ms settle + 逐帧重建 views + 新 LiveLogic
  ```
- **触发**：打开任意一个「动态背景」商品的兑换卡；关掉，再打开另一个动态背景卡；或反复开关同一张卡。
- **影响**：① 每张卡都要先等 `SETTLE_MILLISECONDS = 280 ms`，再逐帧建 `LiveDemoController`（`LiveViewFactory` + note 预载 + `LiveLogic.Setup`），
  低端机上开卡明显慢；② 首张卡之后 RenderTexture（1280×720 RGBA32 + 24 位深度 ≈ 6.5 MB）在 `ShopScreen` 存活期间一直占着，
  即使兑换卡早已关闭、玩家再也不看背景；③ 卡片打开期间整台 `LiveDemoController.OnUpdate`（判定/视图/autoplay）每帧都在跑，没有任何帧率或分辨率上限。
- **置信度**：中（成本路径确定；“是否构成体验问题”需要真机数字；`LiveDemoController` 属既有代码，这里报的是新调用方的用法）。
- **建议**：预览 `Stop()` 时释放 RenderTexture（下次用时再建，或按屏幕比例缓存尺寸）；同一 `ShopScreen` 内复用同一台 demo，换 stage 只换背景 id 而不是整树重建。
- **需实测**：是——真机记录开卡到出画的时间、常驻内存增量、以及卡片打开时的帧时间。

---

### [P3] `SpecialPlateArt.Create` 每次绑定都新建一套几何（特殊奖牌行的滚动分配）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementMedal.cs:179`；`App/UI/Medals/SpecialPlateArt.cs:171`
- **证据**：
  ```csharp
  // AchievementMedal.cs:172-181  Bind() 每次调用都走这里
  internal void Bind(AchievementLook look, AchievementState state, float progress)
  {
      SpecialPlateArt special = lit ? SpecialPlateArt.Create(look.Emblem) : null;
  // SpecialPlateArt.cs:183-187  Create 每次都 new 一个画师对象
  SpecialPlateArt art = Of(step);         // Of() 里 new Keystrokes/ChartMap/…，各自带 Path/Point 数组
  art._step = step; art._faceId = faceId; return art;
  ```
- **触发**：在成就页滚动（回收行换绑新成就时 `AchievementRow.Bind` → `Draw` → `AchievementPane.Bind` → `AchievementMedal.Bind`），
  每次遇到特殊奖牌系（HIT/SET/MAP/DAY/RETRY/COMBO/FC/AP/… 中的 Emblem 型）就新建一套几何与路径数组。
- **影响**：滚动时的瞬时 GC 分配；成就列表 145 项里特殊奖牌占比不低，一行 2 个 pane 各一份。不在每帧路径上，所以不是悬崖。
- **置信度**：高（代码直接可见；未做 profiler 量级）。
- **建议**：按 `faceId` 做一份静态缓存（`SpecialPlateArt` 已是不可变画师），`Bind` 只取缓存。
- **需实测**：否（可用 Profiler 的 GC Alloc 复核）。

### [P3] 新页面的卡片描边写死 1f，`UiSkin.OutlineWidth` 对它们不生效

- **位置**：`App/UI/Achievements/AchievementView.cs:662`、`App/UI/Profile/ProfileView.cs:523`、`App/UI/Shop/ShopView.cs:566`、`App/UI/Shop/ShopTile.cs:59`（另 `ShopPurchasePanel.cs:83`）
- **证据**：
  ```csharp
  // AchievementView.cs:662（ProfileView.cs:523 / ShopView.cs:566 是同三行）
  Image outline = LibraryWidgets.Shape("Outline", root, LibraryShapes.Ring(CARD_RADIUS, 1f), LibraryTheme.Colors.Hairline);
  // LibraryWidgets.cs:56-65 只有走 Outline() 的地方才吃 skin.OutlineWidth
  Image outline = Shape("Outline", panel.transform, LibraryShapes.Ring(radius, skin.OutlineWidth), ...);
  // UiThemeCatalog.cs:122   BLOCK 主题：OutlineWidth = 2f
  ```
- **触发**：装备 BLOCK 主题后进成就页 / 个人信息页 / 商店页 / 商店商品格。
- **影响**：BLOCK 主题承诺“描边加粗到 2”，但四个新页面的卡片、商品格、兑换卡外框仍是最细的 1 px，主题在视觉上不完整（同样的写法在既有页面也有，属系统性；这里列模块 E 内的代表位置）。
- **置信度**：高（静态可见；未截图比对）。
- **建议**：这几处改用 `LibraryWidgets.Outline`（或给 `LibraryShapes.Ring` 传 `UiSkin.Current.OutlineWidth`）。
- **需实测**：是（BLOCK 主题下的截图对比最直接）。

### [P3] 测试缺口：成就页“重开”路径、`ShopStageDemo`、换主题后的宿主重建都没有断言

- **位置**：`Assets/Tests/EditMode/App/AchievementPageTests.cs:348`（`Open()`）、`Assets/Tests/EditMode/App/ShopPageTests.cs:501`
- **证据**：
  ```csharp
  // AchievementPageTests.cs:348-355  每个用例都新建一个 screen，从不重复呈现
  private AchievementScreen Open(PlayerProfileStore store)
  {
      AchievementScreen screen = AchievementScreen.Create();   // deferBuild:false
      screen.Store = store; screen.SetPresented(true, false);  // 只有这一次
  // ShopPageTests.cs:501-516  换主题只验证“事件被抛了”，宿主重建（HomeScreen.Rebuild）完全在测试之外
  screen.ThemeChanged += said.Add; ... Assert.That(said, Is.EqualTo(new[] { "正在使用「琥珀」" }));
  ```
- **触发**：静态阅读测试；`Application.isPlaying == false` 时 `ShopStageDemo.Show` 直接 `Stop()`（`ShopStageDemo.cs:64-69`），EditMode 永远覆盖不到它。
- **影响**：上面三条 P2 恰好都落在没有断言的路径上：成就页重开（第二条）、商店预览的 RenderTexture 生命周期（第三条）、主题切换后的整页重建（第一条，P2 里最靠玩家的那条）。
  已有测试对**不变量**的覆盖是好的（购买只扣一次钱、余额不足不可兑换、已拥有不重复扣、领奖只发一次、主题 token 与对比度、静态状态在 TearDown 复原），缺的是“第二次进入/切换之后仍然成立”。
- **置信度**：高。
- **建议**：补 3 个小用例：① 成就页 `SetPresented(false/true)` 两次后不产生新的 `EntryData`（或用 `IsEntryPrepared` 断言）；② 商店预览在 `isPlaying` 下的 RT 建/释放（可放 PlayMode 或把纹理工厂抽成可注入）；③ 换主题后商店再次打开时的 `Filter`/`ThemeInUse` 保持。
- **需实测**：否。

### [P3] `ShopScreen.Update` 上的 XML 注释是 `SetFilter` 的，`SetFilter` 自己没注释

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:211`
- **证据**：
  ```csharp
  /// <summary>Shows only the goods of <paramref name="category"/>; <see cref="ShopCategory.All"/> shows every one.</summary>
  private void Update() => View?.ContinueBinding();

  internal void SetFilter(ShopCategory category)
  ```
- **触发**：静态阅读 / 生成的 API 文档。
- **影响**：`Update` 被描述成“筛选商品”，`SetFilter` 反而无文档；读代码的人会把 `View?.ContinueBinding()` 误解成筛选逻辑。同一文件 `:212` 处的 `Update` 才是真正的分帧绑定推进。
- **置信度**：高。
- **建议**：把 `/// <summary>` 挪回 `SetFilter` 上。
- **需实测**：否。

---

## 覆盖与未读

**逐行读过（生产）**：`UiThemes.cs`、`Themes/UiThemeCatalog.cs`、`Themes/UiSkin.cs`、
`Achievements/AchievementView.cs`、`AchievementScreen.cs`、`AchievementRow.cs`、`AchievementPane.cs`、`AchievementMedal.cs`、
`AchievementStars.cs`、`AchievementSwipe.cs`、`AchievementCopy.cs`、`AchievementRewardBox.cs`、`AchievementBurst.cs`、
`Shop/ShopScreen.cs`、`ShopView.cs`、`ShopTile.cs`、`ShopArt.cs`、`ShopCatalog.cs`、`ShopPurchasePanel.cs`、`ShopStageDemo.cs`、
`Profile/ProfileScreen.cs`、`ProfileView.cs`、`ProfilePanels.cs`、`ProfileAvatars.cs`、`RankingBadgeGallery.cs`。
**为判断调用约定而读的相邻文件**：`Home/HomePageScreen.cs`、`Home/HomeScreen.cs`（相关段）、`VirtualListView.cs`、`LibraryShapes.cs`（1–210）、
`LibraryWidgets.cs`（1–80）、`VectorGraphic.cs`、`PlayerProfileStore.Achievements.cs`、`PlayerProfileStore.Coins.cs`、`PlayerProfileStore.cs`、
`RankingHistory.cs`（1–130）、`AchievementGoals.cs`（300–353）、`LiveDemoController.cs`。
**测试**：3 个文件全读（作为“是否断言真实不变量”的证据）。

**只略读或没读**：
- `Profile/AvatarArt.cs`（940 行）与 `AvatarArt.Shop.cs`（1008 行）：只读了文件头、`Draw/Moves/DrawMotion/FindSold` 的分派与 `Tones` 的结构，
  以及逐个 avatar 的绘制函数签名清单；**每个 emblems 的具体几何没有逐行审**。因此“某个头像画错/越界”这类视觉 bug 不在本次覆盖内。
- `Achievements/AchievementSeriesCopy.cs`（163）、`AchievementRewardPanel.cs`（174）：只 grep 了构造函数与 `Bind` 的调用点，未逐行读。
- `Achievements/AchievementUnlockPopup.cs`：读过 80–199（`Bind`/`Play`/`Seek`），开头 1–79 与结尾 200–255 未读。
- `Profile/ProfileRows.cs`（170）、`ProfileCopy.cs`（209）、`ProfileHistoryHold.cs`（66）、`Shop/ShopCopy.cs`（201）：未读（纯文案/行布局）。
- 没有运行 Unity、没有构建、没有真机，所有“每帧/内存/长帧”的结论都是静态推断，量级未实测。

**复核后认为干净的点（免得下游重复怀疑）**：
1. **列表没有一次性建满**：成就的 145 项走 `VirtualListView` + 行池（`AchievementView.RefreshRows` 只绑定可见区间，新行还按 `Steps` 分帧建）；
   商店商品格在 `PrepareContent` 里一帧一个 `PrepareNextTile`，筛选切换后 `TILES_PER_FRAME = 2` 每帧铺开；个人页历史/最佳 30 用 `VirtualListView`，预热的格数被 `PrewarmCell` 限制在“一屏 + 缓冲”。
2. **头像/奖牌不是每帧重画**：`VectorGraphic.Update` 只在 `_animated && !canvasRenderer.cull && GetInheritedAlpha() > 0 && IsShown(canvas.rootCanvas)` 时才 `SetVerticesDirty()`，
   且动画层各自挂独立 `Canvas`；`AvatarArt.Moves` 只对 6 个 10000 金币头像为真；`ProfileAvatarView.SetAvatar` 同 id 直接 return；
   成就行的 burst/stars/pulse 都是改 `Image.color`/`localScale`，`AchievementBurst.Apply` 里没有分配；`Tones` 是 `readonly struct`，`DrawMotion` 不产生堆分配。
3. **纹理没有泄漏**：`LibraryShapes` 的圆角/环/图标/阴影/辉光全部按 key 缓存（含 9-slice 小图），`PrepareShapes` 只是把未命中的预生成挪到工作线程；
   `JacketThumbnails` 在 `ProfileScreen.OnDestroy` 里 `Dispose`；商店预览的 RenderTexture 是唯一“长期持有”的纹理，已单列为 P2。
4. **商店购买/领奖的不变量在代码和测试里都是真的**：`Store.SpendCoins` 用交易 id 幂等 + 余额二次校验（`SpendCoins` 里 `if (balance < amount) throw`），
   `ClaimAchievement` 校验 `step == UnlockedCount && Claimable` 并拒绝重复领取；`ShopPageTests` 断言了只扣一次、余额不足不扣、重开页面读数一致。
5. **主题静态状态有清理**：`UiSkin`/`UiTheme`/`UiThemeCatalog` 各有 `SubsystemRegistration` 重置；三个测试类的 `TearDown` 都复原了 `RankingHistory`、`HomeMotion.CaptureScheduler`、`UiSound.Volume`、`UiThemeCatalog.Apply(null)`。
