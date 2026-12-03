# 模块 E 交叉复核（E-R3 对 `docs/plans/code-review-2026-12-02.md` 的 E 条目）

基线：`c8a4891b..af6b4f73`（HEAD）。只做静态核对：未运行 Unity、未构建、未改源码。
对方条目原文见 `.review/peer/E.md`（9 条）。我方报告：`.review/findings/E-r3.md`。

## 汇总表

| peer id | 判定 | 对应我方条目 / 复核结论 |
| --- | --- | --- |
| E1（I6）主题 id 不在表里 → 打开商店无限重建首页 | 未覆盖 | **确认**（严重度高于对方描述：首页导航一起被锁死） |
| E2 `LiveSettingsStore.Save` 返回值未检查 | 未覆盖 | **确认** |
| E3 动画打开商店时同一帧先全量绑定，分步绑定失效 | 未覆盖 | **确认** |
| E4 解锁后 0.26 s 内切分类，左侧统计/最近解锁/奖励提示不更新 | 未覆盖 | **确认** |
| E5 `BindAhead` 异常过滤漏掉 JSON 解析异常 | 未覆盖 | **确认**（范围比对方所说窄：只有 `coin-spending.json` 会漏，`achievements.json` 已被包成 `InvalidDataException`） |
| E6 商店之外扣回金币，被撤销的主题仍生效 | 未覆盖 | **确认** |
| E7 兑换后所有兑换记录行的预览在点按帧销毁重画 | 未覆盖 | **证伪**（只有新增的那一行画一次，既有行按对象引用短路） |
| E8 卡片上切「使用」后商品网格滚回顶部 | 未覆盖 | **确认** |
| E9 背景预览的 RenderTexture 卡片关闭后不释放 | 已覆盖 | 我方 **P2「动态背景预览每张卡都重建整台 live，并长期占用 720p + 深度 24 的 RenderTexture」** |

计数：覆盖 1；未覆盖 8（确认 7 / 部分确认 0 / 证伪 1 / 无法静态确认 0）。

---

## 未覆盖条目的逐条复核

### E1 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:188-197`、`App/UI/Themes/UiThemeCatalog.cs:61-67`、`App/UI/Home/HomeScreen.cs:1254-1270`
- **证据**：
  ```csharp
  // ShopScreen.cs:190-196
  StageInUse = (ReadStage ?? ReadSavedStage)();
  ThemeInUse = (ReadTheme ?? ReadSavedTheme)();          // 存档里的未知 id，例如 "retired"
  if (ThemeChanged != null && !UiThemeCatalog.IsPinned &&
      !string.Equals(ThemeInUse, UiThemeCatalog.CurrentId, StringComparison.Ordinal))
  { UiThemeCatalog.Apply(ThemeInUse); ThemeChanged.Invoke(null); }

  // UiThemeCatalog.cs:63-66
  UiThemeLook look = Find(id);      // UiThemes.Find(id) == null -> null
  CurrentId = look?.Id;             // 未知 id -> null（永远不等于 ThemeInUse）

  // HomeScreen.cs:1261-1269
  yield return null; HomeScreen next = Rebuild(); next.ShowShopImmediately();   // 新首页立刻重开商店 -> Reload 再次进入上面那段
  ```
- **触发**：设置文件里 `uiThemeId` 是当前 12 个主题之外的字符串（主题下架、降级、恢复新版本备份、手改设置），然后进商店；每次宿主重建都会立刻 `ShowShopImmediately()` 重开商店。
- **补充确认**：`null` 不会循环（`ReadCoins` 调 `ResetUnownedGoods`，`PlayerProfileStore.Coins.cs:192-193` 只在 `UiThemes.Find(theme) != null` 时才清空，未知 id 不会被清）；`HomeScreen._rebuilding` 是新实例的字段，重建后归 false，不构成刹车。
- **影响升级**：每帧一次「销毁重建整个 HomeScreen + 同步建商店页」（见我方 P2-1），首页持续卡顿/内存增长，实质不可用。对方没写“首页导航也被锁死”，我复核时看到它是重建循环的副产品，不额外单列。
- **需实测**：是——把 `LiveSettingData.json` 的 `uiThemeId` 改成 `"retired"` 后进商店，看是否 1 帧 1 次重建。

### E2 — 确认

- **位置**：`App/UI/Shop/ShopScreen.cs:237-242`（`SaveStage`）、`:257-262`（`SaveTheme`）、`:300-311` / `:328-338`（catch 分支）
- **证据**：
  ```csharp
  // ShopScreen.cs:237-242
  private static void SaveStage(string id)
  { Sekai.LiveSettingData settings = LiveSettingsStore.Shared.Load(); settings.LiveBackgroundId = id;
    LiveSettingsStore.Shared.Save(settings); }                       // 返回值被丢弃
  // LiveSettingsStore.cs:43-58  失败时不抛，取 false（并且把失败的 data 记进 _cached）
  catch (Exception e) { Debug.LogWarning("LiveSettingData could not be saved. ..."); return false; }
  // ShopScreen.cs:305-310
  catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
  { ... _toast.Show(ShopCopy.STAGE_NOT_SAVED); return; }             // 默认 store 下永远走不到
  ```
- **触发**：`persistentDataPath` 写盘失败（磁盘满、目录权限、被其它进程锁住）时，在兑换卡上点「使用」/「停止使用」。
- **影响**：后台 `Save` 已 log 一条 warning 并返回 false，界面仍旧弹「正在使用「x」」，`_cached` 里也是新值，所以本次会话看起来一切正常，重启后设置回退——玩家会认为主题时好时坏。`ShopCopy.STAGE_NOT_SAVED` 这条兜底提示在默认实现下是死代码（只有注入 `WriteStage/WriteTheme` 的工具/测试能走到）。
- **需实测**：是——把 `LiveSettingData.json` 设为只读后切换背景，观察提示与实际设置。

### E3 — 确认

- **位置**：`App/UI/Shop/ShopScreen.cs:108`、`:122`；`App/UI/Shop/ShopView.cs:201-205`、`:235-245`、`:283-302`
- **证据**：
  ```csharp
  // ShopScreen.cs:106-122
  ShowCanvas(presented); if (!presented) return;
  Reload();                                     // -> View.Bind() -> BindGoods(false)：全部商品同步绑定
  if (!animate) { View.SkipEnter(); return; }
  ...; View.PlayEnter();                        // -> BindGoods(true)：bound = min(shown, 1)，余下交给 ContinueBinding
  // ShopView.cs:235
  int bound = animate && Application.isPlaying ? Mathf.Min(shown, 1) : shown;
  ```
- **触发**：任意一次带动画的进商店（正常路径）。
- **影响**：真正的 N 次 `BindTile`（含 `Place` + `ShopTile.Bind` → `Prepare`）发生在 `Reload()` 的 `BindGoods(false)` 里，即玩家点按后那一帧；随后 `PlayEnter` 又按 1+2 帧/个重绑一遍已经绑好的格子（此轮 `Prepare` 因 `ReferenceEquals(Item, item)` 提前返回，所以只是把格子关掉再打开）。`ShopView.cs:233-234` 注释里“binding the whole shelf in the tap's frame took ~12 ms on a Dimensity 8100”的成本，每次进场都还在付，分步只是让淡入动画有东西做。
- **需实测**：是——进场帧的长帧日志里 `shop.tile` 总耗时。

### E4 — 确认

- **位置**：`App/UI/Achievements/AchievementView.cs:466-473`、`:476-487`、`:253-269`、`:281-299`；`AchievementRow.cs:27`、`:204-207`、`:290-292`、`:304-320`
- **证据**：
  ```csharp
  // AchievementView.cs:472  解锁动画的 onReleased 才去刷左侧与提示
  row.Unlock(after, () => Released(goal), Settled);
  // AchievementView.cs:476-487
  private void Released(AchievementProgress goal)
  { UiSound.Play(UiCue.Achievement); BindSummary(); BindFilterCount(_screen.Filtered()); ...; _screen.Announce(goal); }
  // AchievementRow.cs:204-207 / 304-320  onReleased 只在时间线走到 RELEASE=0.26s 时触发；Stop() 直接 TryCancel，没有 WithOnCancel
  _unlock = LMotion.Create(0f, length, length).WithOnComplete(EndUnlock).Bind(...);
  internal void Stop() { _slide.TryCancel(); _unlock.TryCancel(); ... _onReleased = null; ... }
  // AchievementView.cs:288-293  BeginList() 会先 Stop() 所有可见行
  foreach (AchievementRow row in _rows) { if (!row.Root.gameObject.activeSelf) continue; row.Stop(); row.Root.gameObject.SetActive(false); }
  ```
- **触发**：点一个「可解锁」的成就 → 0.26 s 内点分类页签（`AchievementScreen.SetFilter` → `View.BindList(true)` → `BeginList` → `row.Stop()`）。
- **影响**：`row.Stop()` 取消解锁时间线，`_onReleased` 永不执行 → 左侧圆环计数/累计统计、`_recentRows` 最近解锁、以及「已获得 N 金币 · 奖牌」的 Toast 都不更新；而磁盘上的领取早已成功、`_data` 已刷新（`AchievementScreen.Unlock` 里 `ReadItems()`），新的行会以「已解锁」显示。结果同一页面上“列表说已解锁、左侧说没解锁”，并且金币已进账但没有提示；只有重进本页（`Reload`）才会自愈。右侧的分类计数（`BindFilterCount`）因为 `BeginList` 自己会调，是唯一会更新的那部分，与对方原话一致。
- **需实测**：是——点解锁后 0.2 s 内切页签，看左侧 `Count` 与是否弹 Toast。

### E5 — 确认（范围比对方描述窄）

- **位置**：`App/UI/Shop/ShopScreen.cs:523-539`（`BindAhead` 的 catch 过滤）、`App/Library/Storage/PlayerProfileStore.Coins.cs:105-111`、`App/Library/Storage/ProfileBackupArchive.cs:168-174`、`App/UI/Home/HomeScreen.cs:1406-1409`
- **证据**：
  ```csharp
  // ShopScreen.cs:532-533
  catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
      || exception is InvalidDataException || exception is FormatException)
  // PlayerProfileStore.Coins.cs:105-111  这里的 JSON 异常没有被包
  internal static CoinSpending Decode(string json)
  { var spending = ProfileBackupArchive.Parse(json).ToObject<CoinSpending>(); ... }
  // ProfileBackupArchive.cs:170-171  JObject.Load 抛 JsonReaderException(JsonException)
  // 对照：AchievementClaims.cs:131-132 把 JsonException 包成 InvalidDataException（所以成就档能兜住）
  // HomeScreen.cs:1408
  else if (_homeShownFrame < Time.frameCount) { PrepareHomePage(); }
  ```
- **触发**：`coin-spending.json` 损坏（截断、非法 JSON、缺 `Required.Always` 字段）时，首页空闲准备商店页：`PrepareContent` → `BindAhead` case 0 → `ReadWallet` → `ReadCoins` → `LoadSpending` → `JsonReaderException`；另有 `DebugCredit` 的 `long.Parse` 溢出（`OverflowException`）同样漏网。
- **影响**：异常从 `PrepareIdle/PrepareSelectedEntry` 逃出 `HomeScreen.Update`（第 1408 行）。该帧 `Update` 后半段全部跳过（含返回键处理）；`_boundAhead` 保持 0，所以**每帧重试并每帧再抛一次**（日志刷屏）；`OpenDestination` 已把 `_navigating = true`，异常使 `_cardCovered/ready` 分支永远到不了 → 商店打不开且首页导航被锁。对照：正常 `Reload()` 用的是宽 catch（`ShopScreen.cs:200`），损坏时会显示「金币读取失败，请稍后重试」，所以两条读取路径的行为不一致。
- **备注**：对方把它归为“异常会抛进首页 Update”，实际后果比这更重；我按“确认”记，但建议按 P2 处理。

### E6 — 确认

- **位置**：`App/Library/Storage/PlayerProfileStore.Coins.cs:186-201`（`ResetUnownedGoods`）、`:163-180`（`ReadCoins` 里做对账）、`Bootstrap/LibraryEntryPoint.cs:40`（唯一一处启动时 `ApplySaved`）、`Shop/ShopScreen.cs:193-197`
- **证据**：
  ```csharp
  // PlayerProfileStore.Coins.cs:192-193、195-196  金币被扣回时把设置里的主题清掉（写盘成功才生效）
  bool dropTheme = Sekai.UiThemes.Find(theme) != null && !spending.Bought(Sekai.UiThemes.ItemId(theme));
  if (dropTheme) settings.UiThemeId = null;
  // LibraryEntryPoint.cs:40  全仓唯一的启动应用点
  UiThemeCatalog.ApplySaved(settings.UiThemeId);
  ```
- **触发**：在**商店之外**让金币变少并且对账撤销了主题那笔兑换：清空/删除游玩记录（`ProfileScreen.ApplyDeletion` → `Reload` → `Store.Read` → `ReadCoins` → `Reconcile`）、合并备份、Debug「重新计算金币」。
- **影响**：设置文件里的 `uiThemeId` 被写成 `null`，但 `UiThemeCatalog.CurrentId`/`UiSkin` 还是旧主题，全仓没有第二处会在非启动时重新应用（`ApplySaved` 只有 `LibraryEntryPoint.cs:40` 一处）；于是“未付费的主题”继续生效到下次进商店（`ShopScreen.Reload` 的 193-197 行才会纠正）或重启。
- **置信度**：高（机制确定；触发依赖“被撤销的正好是主题那笔”，`Reconcile` 按时间从最新往回撤）。

### E7 — 证伪

- **位置**：`App/UI/Shop/ShopView.cs:470-494`（`BindHistory`）、`:647-656`（`PurchaseRow.Bind`）、`App/UI/Shop/ShopArt.cs:317-322`（`ShopPreview.Bind`）、`App/UI/Shop/ShopScreen.cs:376-380`（`Describe` → `Catalog.Find`）
- **证据**：
  ```csharp
  // ShopView.cs:472-478  只补新增的行，既有行复用
  while (_historyRows.Count < purchases.Count) { var row = new PurchaseRow(_historyContent, _historyRows.Count); ...; _historyRows.Add(row); }
  // ShopView.cs:649-651
  _preview.Root.gameObject.SetActive(item != null);
  _plain.gameObject.SetActive(item == null);
  if (item != null) _preview.Bind(item);
  // ShopArt.cs:319-321  同一个 ShopItem 实例直接短路，不会进 Draw 的销毁循环
  if (ReferenceEquals(_drawn, item)) return;
  _drawn = item; Draw(item.Category, ...);
  ```
- **复核结论**：兑换后 `ShopScreen.Exchange` → `View.Bought`（`ShopView.cs:316-329`）→ `BindWallet` → `BindHistory`：只有**新增的那一行**（第 `purchases.Count` 行）是新建的，它的 `ShopPreview._drawn` 为 null，会 `Draw` 一次；既有行的 `item` 来自 `ShopScreen.Describe` → `Catalog.Find(purchase.Item)`（`ShopScreen.cs:376-380`），每次返回同一个 `ShopItem` 实例，`ReferenceEquals` 成立 → `Draw` 的“销毁所有子物体再重画”根本不执行。`CoinSpending.LatestFirst()` 返回的也是缓存里的同一批 `CoinPurchase` 实例。
- **触发**：按对方描述（兑换一次后观察所有历史行）——实际只有新行有一次绘制，其余行只多了一次 `SetActive` 调用。
- **需要对方补充**：如果他们指的是“新行在点按帧绘制”，那是对的但不可避免；如果他们观察到的是别的路径（例如替换 `Catalog`），请给出具体断言。

### E8 — 确认

- **位置**：`App/UI/Shop/ShopScreen.cs:313-317`（`ToggleUse`）；`App/UI/Shop/ShopView.cs:218`、`:249-253`
- **证据**：
  ```csharp
  // ShopScreen.cs:314-316
  _toast.Show(next != null ? ShopCopy.NowUsing(item) : ShopCopy.BACK_TO_DEFAULT);
  View.BindGoods(false);                        // 没有 keepScroll: true
  // ShopView.cs:249-253
  if (!keepScroll) { _gridContent.anchoredPosition = Vector2.zero; _gridScroll.StopMovement(); }
  ```
- **触发**：打开一个已拥有的「动态背景」兑换卡，点「使用」/「停止使用」。
- **影响**：卡片后面的商品网格立刻回到顶部，玩家收起卡片后看到的不是刚才滚动到的位置；同一文件 `Bought()`（`:320`）显式传了 `keepScroll: true`，说明这是漏传而不是有意。`ToggleTheme` 在无监听者（工具/单独页）时同样走 `View.BindGoods(false)`（`:350`），问题一致。
- **需实测**：否（控件位置可静态确认）。

---

## 我方独有（peer/E.md 未覆盖）

| 级别 | 标题 | 位置 |
| --- | --- | --- |
| P2 | 换主题后商店由 `FinishBuild()` 同步整页构建，绕开分帧构建与形状预生成 | `HomeScreen.cs:1261`、`ShopScreen.cs:88`、`HomePageScreen.cs:108` |
| P2 | 成就页每次关闭后再打开都会丢弃“已准备好”状态，重读进度并重建列表 | `AchievementScreen.cs:126`、`:212`、`:255` |
| P3 | `SpecialPlateArt.Create` 每次绑定都新建一套几何（特殊奖牌行的滚动分配） | `AchievementMedal.cs:179`、`SpecialPlateArt.cs:171` |
| P3 | 新页面卡片描边写死 `1f`，`UiSkin.OutlineWidth` 对它们不生效（BLOCK 主题失效） | `AchievementView.cs:662`、`ProfileView.cs:523`、`ShopView.cs:566`、`ShopTile.cs:59` |
| P3 | 测试缺口：成就页“重开”路径、`ShopStageDemo`、换主题后的宿主重建都没有断言 | `AchievementPageTests.cs:348`、`ShopPageTests.cs:501` |
| P3 | `ShopScreen.Update` 上的 XML 注释是 `SetFilter` 的，`SetFilter` 自己没注释 | `ShopScreen.cs:211` |

注：我方 P2「动态背景预览每张卡都重建整台 live，并长期占用 720p + 深度 24 的 RenderTexture」与对方 E9 重叠，不计入独有；
但我方那条还包含“每张卡重建整台 live（280 ms settle + 逐帧建视图）”这一半，对方只提了 RT 不释放，复核时请一并看。

## 复核方式与限制

- 全部结论基于 HEAD 源码静态阅读；未运行 Unity、未改源码、未做真机验证。
- 对方条目只给了少量行号，我按语义在源码中定位后重新确认（例如 E2 的“保存返回值”实际在 `ShopScreen.cs:237-242/257-262`，E5 的 `BindAhead` 在 `ShopScreen.cs:519-550`）。
- 涉及“耗时/内存量级”的判断（E3 的 12 ms、E1 的重建频率、我方 P2 的 RT 占用）仍是静态推断。
