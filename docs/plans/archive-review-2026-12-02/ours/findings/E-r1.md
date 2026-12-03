# 模块 E（成就 / 个人信息 / 商店 / 主题）独立审查 · E-R1

审查对象：`c8a4891b..af6b4f73`，模块 E 的 34 个生产文件（13.4k 新增行）。
主视角：运行时正确性与状态机（购买扣币/发货/回滚、成就解锁时序与重入、个人页面板切换、主题重建、返回键与生命周期），同时覆盖全模块。
方式：纯静态审查，逐文件读源码（不用 diff 行号），报告行号均为源码实际行号。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
|---|------|------|------|--------|
| 1 | P2 | 解锁动画被中断后，解锁进度环与「最近解锁」停留在旧值，奖励提示不出现 | `AchievementView.cs:281`、`:476`、`AchievementRow.cs:305` | 高 |
| 2 | P2 | 商店顶栏「刷新金币」作废调试赠币，进而永久回滚最近的兑换记录（已购物品/主题消失） | `ShopScreen.cs:181`、`PlayerProfileStore.Coins.cs:146`、`:75` | 高 |
| 3 | P2 | 从窄分类切回「全部」时，缺失的商品瓷砖在同一帧里全部构建（含整幅预览绘制） | `ShopView.cs:228`、`ShopScreen.cs:496` | 高 |
| 4 | P3 | 成就页 `if (reuse) ResetPreparation()` 语义反了：每次离开都在后台重做整套分组与全列表重绑 | `AchievementScreen.cs:126` | 中高 |
| 5 | P3 | 主题/背景被金币回收后，整局继续穿未拥有的主题，直到再进一次商店 | `ShopScreen.cs:192`、`PlayerProfileStore.Coins.cs:187` | 中高 |
| 6 | P3 | 导入合并的异常白名单漏项，且 `SetWorking(true)` 无兜底：面板可卡在不可用、已提交的合并不刷新 | `ProfileScreen.cs:805`、`:832`、`ProfilePanels.cs:557` | 中 |
| 7 | P3 | 页面隐藏后逐帧绑定仍在跑（商店瓷砖 / 成就行），`_pendingGoods` 未在 `Stop` 里清 | `ShopScreen.cs:212`、`ShopView.cs:283`、`AchievementView.cs:272` | 高 |
| 8 | P3 | 离开个人信息页只 `Cancel` 不清 `_operation`，立刻重进时 `IsBusy` 仍为真，编辑/奖牌/备份全被挡住 | `ProfileScreen.cs:136`、`:71` | 中 |

模块结论：**修完 P1 可发布**——本模块没有发现 P0/P1（购买链路有事务 ID 幂等、写盘原子、失败不改状态；成就解锁有 store 侧 `step == UnlockedCount && Claimable` 双重守卫）。P2 主要是"时序被打断后的汇总不刷新"和"刷新按钮能回滚已购记录"两类，建议排进本迭代。

---

### [P2] 解锁动画被中断后，解锁进度环与「最近解锁」停留在旧值，奖励提示不出现
- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementView.cs:281`（`BeginList` 停掉正在解锁的行）、`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementView.cs:476`（`Released` 是唯一刷新汇总的地方）、`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementRow.cs:305`（`Stop` 清掉 `_onReleased`）
- **证据**：
  ```csharp
  // AchievementView.BeginList()：切分类时把所有可见行停掉（含正在解锁的那一行）
  foreach (AchievementRow row in _rows) { if (!row.Root.gameObject.activeSelf) continue; row.Stop(); row.Root.gameObject.SetActive(false); }
  ...
  BindFilterCount(_items);   // 只刷新了 "已解锁 x / N"，没有 BindSummary()
  // AchievementRow.Stop()：直接丢掉回调，EndUnlock 的 WithOnComplete 不会跑
  _unlock.TryCancel(); IsUnlocking = false; _before = null; _after = null; _onReleased = null; _onDone = null;
  ```
- **触发**：在成就页点一个可解锁行的「点击解锁」，在 1.5 s 的解锁时间轴结束前点另一个分类标签（或把该行滚出回收区后触发 `RefreshRows`，但标签是最稳的入口）。
- **影响**：store 里这次解锁已经落盘，行在重绑后也是新状态，但左侧「解锁进度」环的 `_unlocked/_total` 与「最近解锁」列表仍是旧值，`UiCue.Achievement` 与「已获得 N 金币 · 奖牌…」的 toast 都不出现；玩家看到的是"解锁没生效"。只有离开再进页面（走 `Reload` → `View.Bind`）才自愈。
- **置信度**：高（路径完全确定，`BeginList` 只在同一行 `RefreshRows` 里补 `BindFilterCount`）
- **建议**：把 `BindSummary()`（或至少重算 `_unlocked/_total` + `Recent` 重绑）移进 `BeginList`/`SetFilter` 的固定流程，而不是只挂在 `Released` 上；`AchievementRow.Stop` 里若有 `_onReleased` 未触发，应先补一次回调再清。
- **需实测**：是——点解锁后立刻切分类，看左侧环与「最近解锁」。

---

### [P2] 商店顶栏「刷新金币」作废调试赠币，进而永久回滚最近的兑换记录
- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:181`（`RefreshCoins`）、`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:198`（唯一提示语）、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:146`（`RecalculateCoins` 删 `debug-coins.txt`）、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:75`（`Reconcile` 从最新一笔开始删）
- **证据**：
  ```csharp
  // ShopScreen.RefreshCoins -> Reload(true) -> ReadWallet(true) -> Store.ReadPurchases(out balance, recalculate: true)
  if (recalculate) _toast.Show("金币已重新计算");            // 只有这一句
  // PlayerProfileStore.RecalculateCoins
  if (File.Exists(DebugCreditPath)) File.Delete(DebugCreditPath);
  _debugCredit = 0;
  // CoinSpending.Reconcile：income 变小 -> 从 LatestFirst 头开始逐笔删兑换记录，直到余额 >= 0
  foreach (var row in LatestFirst()) { next._transactions.Remove(row.Id); balance += row.Amount; if (balance >= 0) break; }
  ```
- **触发**：设置 → 开发者 → 兑换调试金币码（`+10000`，`PlayerProfileStore.Coins.cs:123`）→ 在商店买一件（例如 10000 的主题）→ 点商店顶栏刷新图标（`ShopView.cs:97` 的 `Refresh`）。
- **影响**：赠币被删 → income 掉 10000 → `Reconcile` 把**最近的那笔兑换记录删掉**（玩家刚买的主题/背景/头像变成"未拥有"），`ResetUnownedGoods` 顺手把正在用的主题与背景清空。玩家只看到「金币已重新计算」。数据（购买凭证）真的丢了，重买需要金币。清空游玩历史走的是同一套回收逻辑（那是设计意图），但"刷新"按钮不该是回收入口。
- **置信度**：高（`RecalculateCoins` 必定删赠币文件；`Reconcile` 必定从最新记录删）
- **建议**：`RecalculateCoins` 保留 `debug-coins.txt`（或把赠币计入 income），或者把刷新按钮改成需要确认、且明确写出"可能回滚兑换"。
- **需实测**：是——兑换调试码 → 买一件 → 点刷新 → 看物品与兑换记录。

---

### [P2] 从窄分类切回「全部」时，缺失的商品瓷砖在同一帧里全部构建
- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopView.cs:228`、`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:496`（`PrepareContent` 的步进预建条件）
- **证据**：
  ```csharp
  // ShopView.BindGoods：步进只作用于"绑定"（bound），构造成本是这一行一把做完的
  while (_tiles.Count < shown) { _tiles.Add(new ShopTile(_gridContent, _tiles.Count, _screen.OpenItem)); }
  ...
  int bound = animate && Application.isPlaying ? Mathf.Min(shown, 1) : shown;
  // ShopScreen.PrepareContent：只有 Filter == All 且页面仍隐藏时才逐帧预建
  if (Filter != ShopCategory.All) return true;
  if (!_tilesPrepared) { ... View.PrepareNextTile(Catalog.Items) ... }
  ```
- **触发**：进商店（`全部` 26 件，预建好）→ 点「头像」标签（`BindGoods` 隐藏多余瓷砖，但 `_tiles` 里保留 26 个）→ 点「全部」（不再新增）；反过来：先「头像」（只剩 6 件时 `_tiles` 仍是 26，所以也不再新增）。真正的触发点是**页面尚未预建就被展示**：主题重建后 `HomeScreen.RebuildInNewTheme` 用 `SetFilter(旧 Filter)` 打开新商店（`HomeScreen.cs:1264-1268`），此后 `Filter != All`，`PrepareContent` 永远早退，`_tilesPrepared` 永远为 false；玩家此时点「全部」，`_tiles.Count(0) < shown(26)` 一次 `while` 造 26 个 `ShopTile`，每个都 `Prepare()`→`ShopPreview.Draw()`（头像那几件还会构建一个完整 `ProfileAvatarView` 并跑 `AvatarArt.Draw`）。
- **影响**：一次点击一帧内 20+ 个 uGUI 层级 + 矢量绘制，按文件里自述的量级（"binding the whole shelf in the tap's frame took ~12 ms on a Dimensity 8100"）明显超过一帧预算，低端机可感到顿卡/掉帧。
- **置信度**：高（构造与绑定是两段代码，`while` 不受 `bound` 限制）
- **建议**：把瓷砖的"构造"也纳入步进（`ContinueBinding` 里按 `TILES_PER_FRAME` 造），或让 `PrepareContent` 在 `Filter != All` 时也按 `Catalog.Items` 预建。
- **需实测**：是——主题换肤后进商店切「全部」，Devices 上抓一帧耗时。

---

### [P3] 成就页 `if (reuse) ResetPreparation()` 语义反了：每次离开都在后台重做整套分组与全列表重绑
- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementScreen.cs:126`
- **证据**：
  ```csharp
  bool reuse = _prepared && _preparedSize == ((RectTransform)_canvasRoot.transform).rect.size;
  if (reuse) { try { reuse = ReferenceEquals(_source, Store.ReadAchievements()); } catch { reuse = false; } }
  if (reuse) ResetPreparation();   // ← "可以复用"时反而把准备好的一切丢掉
  else Reload();
  ```
- **触发**：每次进入成就页后返回首页（数据无变化，`Store.ReadAchievements()` 返回缓存实例 ⇒ `reuse == true`）。
- **影响**：`ResetPreparation()` 把 `_prepared`、`_source`、`_preparation` 全清空，于是首页空闲时又走一遍 `Store.ReadAchievements()` + `Task.Run(new EntryData(source))`（145 个目标重新 Group/Sort）+ `View.BindSteps()`（重算汇总、清空 `_steps`、把列表滚回顶部、按 1 行/帧重绑可见行与「最近解锁」）。也就是说 `PrepareContent` 的"提前准备"在每次离开后都白做一次；并且首页已经通过 `HomeScreen.cs:1692 _achievements?.InvalidatePreparedProgress(progress)` 做过失效判断，这里再重置是重复的。
- **置信度**：中高（代码路径确定；"应当保留"由注释「so nothing of the old pages is still running」「reuse」命名与 `InvalidatePreparedProgress` 的存在推断）
- **建议**：改成 `if (!reuse) Reload();`，复用分支什么都不做。
- **需实测**：否（可用 `FrameSpans` 的 `AchievementScreen` 分片观察首页空闲帧）。

---

### [P3] 主题/背景被金币回收后，整局继续穿未拥有的主题，直到再进一次商店
- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:192`（唯一 Apply + 重建入口）、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:187`（`ResetUnownedGoods` 只清设置文件）
- **证据**：
  ```csharp
  // Coins.cs：余额不足时把设置里的主题/背景清掉
  if (dropTheme) settings.UiThemeId = null;
  // ShopScreen.Reload：只有商店重新读钱包时才把"设置里的选择"同步回 UiThemeCatalog 并触发重建
  if (ThemeChanged != null && !UiThemeCatalog.IsPinned && !string.Equals(ThemeInUse, UiThemeCatalog.CurrentId, ...))
  { UiThemeCatalog.Apply(ThemeInUse); ThemeChanged.Invoke(null); }
  ```
- **触发**：在个人信息页清空全部历史（金币收入归零，`ProfileScreen.ApplyDeletion` → `Store.DeleteAllHistory`）→ 备份里/账户里的主题购买被 `Reconcile` 删掉、`ResetUnownedGoods` 把 `UiThemeId` 置空 → 返回首页/曲库。
- **影响**：`UiThemeCatalog.CurrentId` 仍是旧主题（没有任何人调用 `Apply(null)`），整个首页/曲库/个人信息继续按该主题配色渲染；商店页会把该主题显示为"未拥有"，形成"界面穿着没买的主题"的不一致。重启后（`LibraryEntryPoint.cs:40 ApplySaved(settings.UiThemeId)`）才恢复默认。数据没丢，属可见一致性缺陷。
- **置信度**：中高（`ApplySaved` 只在启动时调用，`Apply` 的另一处调用点只有商店）
- **建议**：`ResetUnownedGoods` 清空主题后，由调用方（`ReadCoins` 的返回处）通知一次 `UiThemeCatalog.ApplySaved(...)`+重建，而不是等商店页。
- **需实测**：是——清空历史让余额不足 → 返回首页看配色。

---

### [P3] 导入合并的异常白名单漏项，且 `SetWorking(true)` 无兜底
- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:805`（`ConfirmPreview`）、`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:832`（只接两种异常）、`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfilePanels.cs:557`（`SetWorking`）
- **证据**：
  ```csharp
  _import.SetWorking(true);                       // 两个按钮都禁用
  try { result = store.ConfirmImport(preview.Id); }
  catch (InvalidOperationException e) { ... }     // 预览失效
  catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _import.SetWorking(false); ... }
  // ConfirmImport 内部：ForgetPreview() 之后才 ReadCoins()（Backup.cs:185-186），ReadCoins 可抛 InvalidDataException
  ```
- **触发**：确认合并时 `ConfirmImport` 在"历史已切换、预览已忘记"之后由 `ReadCoins()` 抛出 `InvalidDataException`（金币账本/成就领取文件损坏）或 `ArgumentException` 等其他类型。
- **影响**：异常逃出按钮回调 → `_import` 停在 `SetWorking(true)`（确认/取消都不可点，只能靠返回键或右上关闭），并且已经提交的合并不会触发 `Reload()`，页面继续显示旧档案直到重新进入。
- **置信度**：中（异常类型成立；具体能否在"预览已校验通过"之后再触发 `InvalidDataException` 需要构造损坏文件）
- **建议**：`ConfirmPreview` 加一个 `catch (Exception)` 兜底（`SetWorking(false)` + 通用失败提示 + `Reload()`），`ConfirmImport` 把 `ForgetPreview()` 挪到 `ReadCoins()` 之后。
- **需实测**：否。

---

### [P3] 页面隐藏后逐帧绑定仍在跑，`_pendingGoods` 未在 `Stop` 里清
- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:212`、`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopView.cs:283`（`ContinueBinding`）、`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopView.cs:353`（`Stop` 不清 `_pendingGoods`）、`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementView.cs:272`
- **证据**：
  ```csharp
  private void Update() => View?.ContinueBinding();   // 没有 IsPresented 守卫
  internal void ContinueBinding()
  {
      if (_pendingGoods == null || Time.frameCount == _goodsFrame) return;
      int end = Mathf.Min(_pendingGoods.Count, _tilesInUse + TILES_PER_FRAME);
      for (int i = _tilesInUse; i < end; i++) { BindTile(i, _pendingGoods[i]); _tiles[i].Root.gameObject.SetActive(true); }
  ```
- **触发**：打开商店、在首帧淡入（此时只绑了 1 个瓷砖、`_pendingGoods` 有 25 件）后立刻返回首页；或成就页首帧后立刻返回。
- **影响**：页面已经隐藏，`Update` 仍每帧构造/绑定 2 个 `ShopTile`（含 `ShopPreview` 绘制）与 1 个成就行，共十几帧；这些工作完全不可见，属于隐藏在后台的 UI 构建开销（成就行还会 `FrameSpans` 计时，污染长帧统计）。
- **置信度**：高（`Update` 无守卫、`Stop()` 只取消 motion）
- **建议**：`Stop()` 里清 `_pendingGoods`/`_rowsPending`，或 `Update` 里加 `if (!_presented) return;`。
- **需实测**：否。

---

### [P3] 离开个人信息页只 Cancel 不清 `_operation`，立刻重进时 `IsBusy` 仍为真
- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:136`（`SetPresented(false)` 里 `_operation?.Cancel()`）、`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:71`（`IsBusy => _operation != null`）
- **证据**：
  ```csharp
  if (!presented) { ...; _operation?.Cancel(); ... }   // 只有 Cancel，_operation 在 await 的 finally 中才置 null
  internal bool IsBusy => _operation != null;
  // OpenEditor/OpenMedals/Export/Import 都以 IsBusy 为闸门，提示「备份正在进行，完成后再…」
  ```
- **触发**：导出备份 → 系统保存对话框打开时按返回/离开页面 → 立刻再进个人信息并点「编辑资料」或奖牌。
- **影响**：`_operation` 要等 `ProfileBackupPicker.ExportAsync/PickImportAsync` 真正抛 `OperationCanceledException` 才在 `finally` 里清空；Android 文件选择器不保证立刻返回时，这一小段时间里所有写操作都被挡住并给出"备份正在进行"的错误提示。
- **置信度**：中（取决于 `ProfileBackupPicker` 对取消的响应速度，未读该实现）
- **建议**：`SetPresented(false)` 里 Cancel 后直接把 `_operation` 置空（并让异步回调改为比较实例），或给 `IsBusy` 加 `_presented` 条件。
- **需实测**：是——真机上导出中点返回再进。

---

## 覆盖与未读

**逐行读完（按主视角重点读）**：`ShopScreen.cs`、`ShopView.cs`、`ShopPurchasePanel.cs`、`ShopCatalog.cs`、`ShopCopy.cs`、`ShopStageDemo.cs`、`ShopTile.cs`、`ProfileScreen.cs`、`ProfileView.cs`、`ProfilePanels.cs`、`ProfileAvatars.cs`、`ProfileRows.cs`、`ProfileHistoryHold.cs`、`RankingBadgeGallery.cs`、`ProfileCopy.cs`、`AchievementScreen.cs`、`AchievementView.cs`、`AchievementRow.cs`、`AchievementPane.cs`、`AchievementRewardPanel.cs`、`AchievementUnlockPopup.cs`、`AchievementStars.cs`、`AchievementSwipe.cs`、`UiThemeCatalog.cs`、`UiSkin.cs`、`UiThemes.cs`。
**略读（绘图实现，只查状态/生命周期与逐帧分配）**：`AvatarArt.cs`（940）、`AvatarArt.Shop.cs`（932）、`ShopArt.cs`（570，读了 `ShopCoin`/`ShopPreview`/`Draw*` 的状态部分）、`AchievementMedal.cs`、`AchievementBurst.cs`、`AchievementRewardBox.cs`、`AchievementCopy.cs`、`AchievementSeriesCopy.cs`。
**没读**：三个测试文件只按用例名与断言抽查（`ShopPageTests`、`AchievementPageTests`、`UiThemeTests`），未逐行审。
**跨模块取证**：读了 `HomePageScreen.cs`、`HomeScreen.cs`（页面呈现/主题重建/返回键分派/`RebuildInNewTheme`）、`PlayerProfileStore.Coins.cs`/`.Achievements.cs`/`.Backup.cs`、`AchievementGoals.cs`、`LibraryShapes.cs`、`LibraryDemoController`（`LiveDemoController.cs`）等用于确认守卫与调用方。

**已核实并排除（避免假阳性，列出以免复读）**：
- 购买重复点击/重试：`ShopCopy.TransactionId = "shop:" + item.Id` 是确定性的，`SpendCoins` 同 ID 返回 false，`Exchange` 对已拥有项直接关卡片；扣币成功后 `ReadWallet` 不会再失败（余额必 ≥ 0，`Reconcile` 不改文件），所以"扣币成功却报失败"不成立。
- `ShopScreen.Buy` 的失败路径：`SpendCoins` 先写盘后返回，异常时状态未变，符合"失败不留痕"。
- `_owned` 的"最早一笔为准"：`LatestFirst()` 迭代 + 覆盖写，最后一次写入正是最早那笔，与注释一致。
- `AchievementRow.Outline/Unlock` 的 `Steps[UnlockedCount]` 越界：`AchievementSeries.State` 在 `IsComplete` 时返回 `Unlocked`，两处调用都有 `State == Claimable` 守卫；`OpenCount` 恒 ≥ 1，不会出现 `OpenStep = -1` 的 `Show(-1)`。
- `AchievementView.RefreshRows` 的 `_indices[key]`：`SetItems` 与行绑定始终成对发生，未能构造出 KeyNotFound 的触发路径（若将来 `Filtered()` 的成员集合会随解锁变化，这里会立刻变成崩溃点，值得加断言）。
- `ShopStageDemo` 的取消/销毁：`CreateAsync` 自身在 catch 里销毁半成品，`BaseController.OnDestroy → Exit → OnExit` 会释放 boot/纹理；`Dispose` 也释放 RenderTexture。
- `UiSkin` 与 `LibraryShapes` 的缓存：形状缓存 key 含 corner 种类，换肤不会串用旧形状。
- `UiThemeCatalog.Find` 只对 `UiThemes.All` 内的 id 构造，`ShopCatalog.Listed` 的 `palette[0]` 不会越界。

**剩余风险**：
1. 商店购买/主题重建这条链只做了静态推演，没有跑 Unity；`RebuildInNewTheme` 与"玩家在重建帧里按返回"的竞争（旧页面 `PlayExit` 回调落到已销毁对象）我没能确认 LitMotion 在对象销毁后是否被取消，故未单列。
2. 「金币回收 → 主题复位」的具体触发强度取决于 `ReadCoins` 何时被调用（删除历史后不一定立刻调用），我按"下一次商店 Reload"推演。
3. 成就页的三个计数器（环/筛选计数/最近解锁）分散在 `BindSummary` 与 `BindFilterCount`，本次只报了"中断后不刷新"这一条；如果后续给 `SetFilter` 加别的入口，同类不一致会再出现。
