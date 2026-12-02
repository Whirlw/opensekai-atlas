# E-R2 交叉复核：peer/E.md（模块 E）

基线：`af6b4f73`（HEAD），只读静态核对。peer/E.md 共 9 条（`I6` + 8 条无编号条目，下文按文件顺序编号 `E-1`…`E-8`；`E-1` 就是“保存背景/主题没检查 `Save` 返回值”那条，以此类推）。
我方报告：`.review/findings/E-r2.md`（P0 0 / P1 0 / P2 1 / P3 5）。

## 汇总

| peer id | 判定 | 对应我方条目 / 复核结论 |
| --- | --- | --- |
| I6 存档主题 id 不在表中 → 无限重建首页 | 未覆盖 | **确认**（`ShopScreen.cs:193-196` + `UiThemeCatalog.cs:61-67` + `HomeScreen.cs:1254-1270`，每帧重建一次） |
| E-1 保存背景/主题忽略 `Save` 返回值 | 未覆盖 | **确认**（`ShopScreen.cs:237-242`、`:257-262`、`:327-338`；`LiveSettingsStore.cs:43-58`） |
| E-2 动画打开商店同帧已全量绑定 | 未覆盖 | **确认**（`ShopScreen.cs:108`、`:122`、`:339`；`ShopView.cs:235`、`:276-280`） |
| E-3 解锁后 0.26 s 内切分类丢统计/最近/提示 | 未覆盖 | **确认**（`AchievementRow.cs:151`、`:290-292`、`:305-320`；`AchievementView.cs:288-293`） |
| E-4 `BindAhead` 异常过滤漏 JSON 解析异常 | 未覆盖 | **确认**（`ShopScreen.cs:532-533`；`ProfileBackupArchive.cs:168-174`；`Coins.cs:105-111`；`HomeScreen.cs:1385-1408`） |
| E-5 商店外扣回金币时被撤销主题仍生效 | 未覆盖 | **确认**（`Coins.cs:186-201`；`ShopScreen.cs:192-197`；`UiThemeCatalog.cs:82-86`） |
| E-6 兑换后所有兑换记录预览同帧重画 | 未覆盖 | **确认**（`ShopScreen.cs:408`、`:458`；`ShopView.cs:316-329`、`:470-494`、`:647-656`；`ShopArt.cs:317-322`、`:332-340`） |
| E-7 卡片切背景「使用」使商品网格滚回顶部 | 未覆盖 | **确认**（`ShopScreen.cs:315`；`ShopView.cs:218`、`:249-253`） |
| E-8 背景预览 `RenderTexture` 关闭卡片后不释放 | 未覆盖 | **确认**（`ShopStageDemo.cs:80-98`、`:138-150`；`ShopPurchasePanel.cs:187-199`；`ShopScreen.cs:634-642`） |

- 已覆盖：**0 条**（peer/E.md 的模块 E 条目全部落在我上一轮“数据与契约”视角之外）。
- 未覆盖：**9 条**；复核结论 **确认 9 / 部分确认 0 / 证伪 0 / 无法静态确认 0**。
- 我方独有（不被 peer 任一条覆盖）：**6 条**，见文末。

## 逐条复核详情（未覆盖的 9 条）

### I6 —— 确认

- **位置（peer 所引一致）**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:193-196`、`Assets/Game/Runtime/OpenSekai/App/UI/Themes/UiThemeCatalog.cs:61-67`、`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1254-1270`。
- **证据**：

```csharp
// ShopScreen.cs:193-197（Reload，由 SetPresented(true) 调用）
if (ThemeChanged != null && !UiThemeCatalog.IsPinned && !string.Equals(ThemeInUse, UiThemeCatalog.CurrentId, StringComparison.Ordinal))
{
    UiThemeCatalog.Apply(ThemeInUse);
    ThemeChanged.Invoke(null);
}
// UiThemeCatalog.cs:45-47, 63-64：未知 id 直接返回 null，于是 CurrentId 被写成 null
if (UiThemes.Find(id) == null) return null;          // Find
UiThemeLook look = Find(id); CurrentId = look?.Id;   // Apply：未知 id => null
```

- **触发**：`LiveSettingData.json` 的 `UiThemeId` 是当前 `UiThemes` 表里没有的字符串（主题下架、从新版本降级、恢复了新版本的备份、手工改过设置）。进入商店（或任何一次主题重建后新首页的 `ShowShopImmediately`）。
- **复核备注**：`ThemeInUse` 是原样的存档字符串（`ShopScreen.cs:255`），`CurrentId` 是 `look?.Id`，所以 `未知 != null` 恒成立；`ResetUnownedGoods` 只清理 `UiThemes.Find(theme) != null` 的 id（`PlayerProfileStore.Coins.cs:193`），未知 id 不会被清理；`HomeScreen` 的 `_rebuilding` 是实例字段（`HomeScreen.cs:1256`），而 `Rebuild()` 每次新建 HomeScreen（`:1276-1296`），守卫跨不过重建；`RebuildInNewTheme` 只 `yield return null` 一帧就重建（`:1261-1269`），新店的 `SetPresented` 又同步 `Reload` → 再触发。**每帧完整重建一次首页 + 曲库**，与 peer 描述一致，属 P1 级别（未进入无法退出的死循环，只是持续重建）。null id 不会进循环（`null == null`），我认可 peer 的这句限定。
- **建议（同 peer）**：比较用 `UiThemes.Find(ThemeInUse)?.Id`，或读到未知 id 时按默认主题写回设置。

### E-1 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:237-242`、`:257-262`、`:300-311`、`:327-338`；`Assets/Game/Runtime/OpenSekai/Game/Shared/Settings/LiveSettingsStore.cs:43-58`（实际路径 `Assets/Game/Runtime/OpenSekai.Game/Shared/Settings/LiveSettingsStore.cs`）。
- **证据**：

```csharp
// ShopScreen.cs:237-242 / 257-262：返回值被丢掉
settings.LiveBackgroundId = id;
OpenSekai.Shared.Settings.LiveSettingsStore.Shared.Save(settings);   // bool 未使用
// LiveSettingsStore.cs:43-58：Save 自己吞掉所有异常，只返回 false
public bool Save(LiveSettingData data)
{
    _cached = data ?? new LiveSettingData();
    try { ... AtomicFile.WriteAllText(...); return true; }
    catch (Exception e) { Debug.LogWarning(...); return false; }
}
```

- **触发**：`LiveSettingData.json` 不可写（只读/存储满/外部存储卸载）时在兑换卡片点「使用」或「换回默认」。
- **复核备注**：`ToggleUse`/`ToggleTheme` 只捕获 `IOException || UnauthorizedAccessException`（`:305`、`:332`），而 `Save` 把这两类异常都在内部吃掉了，所以生产路径下 `STAGE_NOT_SAVED`（`:309`、`:336`）**确实永远走不到**；`StageInUse`/`ThemeInUse` 被无条件更新（`:303`、`:330`），`ToggleTheme` 还会 `UiThemeCatalog.Apply(next)`（`:342`）并通知宿主重建，界面显示「正在使用」，下次启动却回退。只有测试/工具替换了 `WriteStage`/`WriteTheme` 并抛异常时 catch 才可达，这正是 peer 所说的“失败提示的代码永远走不到”。
- **附带后果**：`Save` 在写盘前就把 `_cached = data`，失败后内存缓存已是新主题（`LiveSettingsStore.cs:45`），这会让 `ReadSavedTheme()` 与 `CurrentId` 一致，从而掩盖失败（下次启动才回退）。

### E-2 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:105-123`、`:183-209`、`:331-341`；`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopView.cs:201-205`、`:218-243`、`:276-280`。
- **证据**：

```csharp
// ShopScreen.SetPresented(true, animate)：先同步 Reload（内部 View.Bind → BindGoods(false)），再 PlayEnter
ShowCanvas(presented);   // :106
Reload();                // :108  → View.Bind() → BindGoods(false)（animate=false）
...
_curtain... ; View.PlayEnter();   // :122 → BindGoods(true)
// ShopView.BindGoods：animate=false 时一次绑完全部
int bound = animate && Application.IsPlaying ? Mathf.Min(shown, 1) : shown;   // :235
for (int i = 0; i < _tiles.Count; i++) { ... BindTile(i, items[i]); }          // :236-242
```

- **触发**：以动画方式进入商店（正常点商店卡片的路径），且货架上有 >1 件商品。
- **复核备注**：分步绑定仍然决定了随后的淡入与激活（`_pendingGoods`/`ContinueBinding`），但**昂贵的逐件绑定已在 `Reload` 的同一帧全部做完**，`PlayEnter` 的 `BindGoods(true)` 是第二遍；打开商店的那一帧因此仍是一次性全量 `BindTile`（peer 的描述准确）。如果页面在 `PrepareContent` 里已 `BindAhead` 过，`Reload` 仍会无条件再全绑一次（`:208`）。

### E-3 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementRow.cs:27`、`:151`、`:199-208`、`:250-292`、`:305-320`；`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementView.cs:281-299`、`:466-487`；`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementScreen.cs:288-294`。
- **证据**：

```csharp
// AchievementRow.ApplyUnlock：0.26 s 才回调“已释放”
private const float RELEASE = 0.26f;                       // :27
if (!released || _released) return; _released = true; _onReleased?.Invoke();   // :290-292
// AchievementRow.Stop：取消并清掉回调
_unlock.TryCancel(); ... IsUnlocking = false; _onReleased = null; _onDone = null;   // :305-320
// AchievementView.BeginList（切分类时经 BindList 调用）
row.Stop(); row.Root.gameObject.SetActive(false);           // :289-293
```

- **触发**：点一下可解锁的成就，在 0.26 s 内点另一个分类页签（`AchievementScreen.SetFilter` → `View.BindList(true)`，`:288-294`）。
- **复核备注**：`AchievementView.Unlock` 在播放动画前就已 `_screen.Unlock(goal.Id)` 落盘（`:469`），所以**数据没问题**；但 `Released`（`BindSummary` 的环/计数、`BindRecent`、`_screen.Announce` 的“已获得…”提示，`:476-487`）只在 `_onReleased` 里跑，而 `Stop()` 把它清空并取消 motion（`TryCancel` 不触发 `WithOnComplete`），于是左侧统计、最近解锁、奖励提示都停在解锁前；`BindList` 只重画右侧列表与 `FilterCount`（`BeginList` 的 `BindFilterCount`），不会补左侧。要等下次 `Bind()`/`BindSteps()`（重进页面）才恢复。与 peer 完全一致。
- **补充**：`Settled()`（解锁后的重新排序，`:490-520`）同样丢失，但 `BeginList` 会按过滤后的 `_screen.Filtered()` 重排，用户可见影响主要是左侧与提示。

### E-4 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:519-539`；`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:105-111`；`Assets/Game/Runtime/OpenSekai/App/Library/Storage/ProfileBackupArchive.cs:168-174`；`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1385-1408`。
- **证据**：

```csharp
// ShopScreen.BindAhead：过滤列表不含 JsonException
catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
    || exception is InvalidDataException || exception is FormatException)      // :532-533
{ ClearWallet(); _boundAhead = 2; return true; }
// Coins.cs:107：不会把 JsonException 包成 InvalidDataException
var spending = ProfileBackupArchive.Parse(json).ToObject<CoinSpending>();
// ProfileBackupArchive.cs:170-173：JObject.Load 抛 JsonReaderException（JsonException 子类）
var row = JObject.Load(reader, new JsonLoadSettings { ... });
if (reader.Read()) throw new InvalidDataException("Trailing JSON content.");
```

- **触发**：`coin-spending.json` 是坏 JSON（截断/手改），或 `transactions` 字段缺失/类型不对（`Required.Always` → `JsonSerializationException`），玩家首次进入/准备商店页。
- **复核备注**：调用链 `HomeScreen.Update → PrepareHomePage → PrepareSelectedEntry/PrepareIdle → PrepareContent → BindAhead → ReadWallet → ReadPurchases → ReadCoins → LoadSpending → CoinSpending.Decode`，`HomeScreen.Update` 与 `PrepareHomePage` 都没有 try（`HomeScreen.cs:1385-1409`），所以 `JsonException` 确实抛进 `Update`。两点细化：(1) `_boundAhead` 在 try 之前就置 1（`:524`），所以**同一个 ShopScreen 实例只抛这一次**，下一帧走 `case 1` 直接 `View.BindGoods(false)` 返回 true（注意此时 `BindHeader` 从未执行，钱包头停在初始 "0"）；(2) 之后真正打开商店时 `Reload` 的 catch-all 会把它显示成金币读取错误。因此“异常抛进 Update”成立，但影响是**每次新建商店页一次**（主题重建循环 I6 会放大成每帧），不是每帧风暴。`achievements.json`/历史行的解码都会包成 `InvalidDataException`（`AchievementClaims.cs:131-132`、`ProfileBackupArchive.cs:187-190`），被过滤覆盖；**只有 `coin-spending.json` 这条路径裸抛 JSON 异常**，peer 定位准确。
- **建议**：过滤里补 `Newtonsoft.Json.JsonException`（并把 `TypeInitializationException` 之外的空引用排除在外），或让 `CoinSpending.Decode` 像 `AchievementClaims.Decode` 一样统一包成 `InvalidDataException`。

### E-5 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:186-201`；`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:190-197`；`Assets/Game/Runtime/OpenSekai/App/UI/Themes/UiThemeCatalog.cs:82-86`；`Assets/Game/Runtime/OpenSekai/App/Bootstrap/LibraryEntryPoint.cs:38-41`。
- **证据**：

```csharp
// Coins.cs:192-197：被撤销的主题只写回设置，不重新 Apply
bool dropTheme = Sekai.UiThemes.Find(theme) != null && !spending.Bought(Sekai.UiThemes.ItemId(theme));
if (dropStage) settings.LiveBackgroundId = null;
if (dropTheme) settings.UiThemeId = null;
if (_liveSettings.Save(settings)) return;
// UiThemeCatalog.cs:82-86：只有启动时按存档 Apply
internal static void ApplySaved(string id) { if (!IsPinned) Apply(id); }
```

- **触发**：在个人页删一局/清空历史使金币转负，`ReadCoins` 撤销了主题购买并把 `UiThemeId` 置空；回到首页（或任何不经过商店的页面）。
- **复核备注**：`ResetUnownedGoods` 只写设置，`UiTheme.Current`/`UiSkin.Current` 保持旧主题；全工程里把“当前存档主题”应用到界面的入口只有 `LibraryEntryPoint.Awake`（启动/从 Live 回库）与 `ShopScreen.Reload`（打开商店时，`:193-197`）。所以玩家会继续看到已不属于自己的主题，直到进一次商店触发重建（或下次回库/重启）。背景不受影响（`LiveBackgroundId` 在开局时才读）。与 peer 一致。
- **补充风险**：这条与 E-1 叠加——若撤销时的设置写盘也失败，`ResetUnownedGoods` 会抛 `IOException`（`:200`），把金币读取一起打断（这是我方报告 P2-1 的一部分，见“我方独有”）。

### E-6 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:405-410`、`:458`；`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopView.cs:316-329`、`:453-494`、`:647-656`；`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopArt.cs:317-322`、`:332-340`。
- **证据**：

```csharp
// ShopView.Bought → BindWallet → BindHistory：当帧遍历所有兑换记录行
for (int i = 0; i < _historyRows.Count; i++) { ...; _historyRows[i].Bind(purchases[i], title, item); }   // :480-487
// PurchaseRow.Bind → ShopPreview.Bind；只有同一 item 引用才跳过，否则 Draw 销毁并重建全部子节点
if (ReferenceEquals(_drawn, item)) return; _drawn = item; Draw(...);                                       // ShopArt.cs:319-321
for (int i = _drawing.childCount - 1; i >= 0; i--) { child.SetActive(false); ... Destroy(child); }          // :334-340
```

- **触发**：任何一次兑换成功（`Exchange → View.Bought`）。
- **复核备注**：兑换记录列表是“最新在前”，插入一条后每个行索引对应的购买都换了（同一 item 不会买两次），所以除非法记录行（`item == null` 走 `_plain`）外，**所有**记录行的 `ShopPreview` 都会在点按那一帧 `Destroy` 全部子节点并重画（头像预览还会 new 一个 `ProfileAvatarView`）；记录越多越重（上限为目录大小 36 + 已下架记录）。peer 描述准确。
- **补充**：同一帧 `Bought` 还会 `BindGoods(false, keepScroll: true)`（`:320`）重绑全部商品瓷砖；这与 E-2 同源但发生在兑换帧，不是同一处。

### E-7 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:299-317`；`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopView.cs:218`、`:249-253`。
- **证据**：

```csharp
// ShopScreen.ToggleUse（背景分支）——结束时不带 keepScroll
UiSound.Play(...); _toast.Show(...);
View.BindGoods(false);                 // :315，第二参缺省 false
// ShopView.BindGoods
if (!keepScroll)
{
    _gridContent.anchoredPosition = Vector2.zero;   // :251
    _gridScroll.StopMovement();
}
```

- **触发**：把商品网格滚到中间，打开一个已拥有的动态背景的兑换卡片，点「使用」或「换回默认」。
- **复核备注**：主题分支在正常宿主下会 `ThemeChanged` 后整页重建（滚动本来也回顶），而背景分支走 `ToggleUse` → `BindGoods(false)`，直接把网格拉回顶部；`ShopScreen.Buy` 的重绑用的是 `keepScroll: true`（`:320`），说明折叠滚动是刻意支持的能力，这里漏传。确认。

### E-8 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopStageDemo.cs:80-98`、`:138-150`；`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopPurchasePanel.cs:187-199`；`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:634-642`。
- **证据**：

```csharp
// ShopStageDemo.Stop：只销毁 demo，不动 _texture
_pending?.Cancel(); _pending = null; _wanted = null;
if (_current == null) return; UnityEngine.Object.Destroy(_current.gameObject); _current = null;
// Dispose 才释放；而 Dispose 只由面板 Dispose 调，面板 Dispose 只由 ShopScreen.OnDestroy 调
_texture.Release(); UnityEngine.Object.Destroy(_texture); _texture = null;
// 分配点：EnsureTexture（约 720 * 720*aspect，ARGB32 + 24 位深度，数 MB）
```

- **触发**：打开任意动态背景的兑换卡片（`ShopPurchasePanel.Open → _demo.Show(stageId)` 触发 `EnsureTexture`），然后关闭卡片。
- **复核备注**：`Close()`（`ShopPurchasePanel.cs:187-192`）只 `_demo.Stop()`；`Dispose()`（`:194-199`）才 `_demo.Dispose()`，而它由 `ShopScreen.OnDestroy`（`:634-642`）调用。所以 RT 会活到 ShopScreen 被销毁——正常是 Library 场景结束，主题重建时也会提前销毁。peer 的描述成立；“一直活到 Library 场景结束”在同一次会话里基本正确（除非换主题触发重建）。属残留内存 P3，不是泄漏增长（只一份，`EnsureTexture` 复用）。

## 我方独有（不被 peer/E.md 任何条目覆盖，交对方复核）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 金币读取把“回写默认主题/背景”当致命失败，且先写档案后写兑换记录：一次写盘失败可让金币永久为负、档案读不出、头像被重置而购买仍在 | `Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:163-201`（症状 `ShopScreen.cs:183-209`） |
| 2 | P3 | 成就页“已准备”在展示时被主动丢弃：每次重进都要重跑隐藏准备（逐行绑定），备忘从未生效 | `Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementScreen.cs:126-133`、`:250-263` |
| 3 | P3 | 写入已成功、随后重读失败，被报成“没有保存/没有写入”；合并备份处再点“确认合并”实际是空操作 | `ShopScreen.cs:405-430`、`AchievementScreen.cs:313-327`、`ProfileScreen.cs:805-840`（对照 `PlayerProfileStore.Backup.cs:183-187`） |
| 4 | P3 | 主题目录三处并行维护，商店目录在静态构造器里无保护地解引用主题外观；新增主题漏改一处即整页商店初始化失败（另：`UiThemes.Reshapes` 无消费者） | `Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopCatalog.cs:125-144`、`UiThemeCatalog.cs:95-134`、`Core/Settings/UiThemes.cs:11-27` |
| 5 | P3 | 解锁提示宣称“已获得头像”，但这次领取并没有发放头像（旧版成就/备份已持有，`crest`、`sparkle` 有成对映射） | `Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementCopy.cs:174-180`，对照 `PlayerProfileStore.Achievements.cs:58` |
| 6 | P3 | 商店 `Reload` 的 catch-all 把主题应用/监听者异常伪装成“金币记录读取失败”，并让商店进入只读（`LoadError` 非空禁止兑换） | `Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:183-209`、`:394-398` |

**与 peer 条目的邻接关系（但不构成覆盖）**：
- 我方 #1 与 peer E-1 都涉及 `LiveSettingsStore.Save` 失败，但 E-1 是商店写盘时**不看返回值**（静默成功），#1 是 `ResetUnownedGoods` **检查了返回值并抛**、以及 `ReadCoins` 的写序（这才会让金币读取整体失败）；两条的修法不同。
- 我方 #4 与 peer I6 都是“主题表与存档不一致”，但 I6 是运行期未知 id 造成的重建循环，#4 是新增主题漏改 `UiThemeCatalog.Build` 让 `ShopCatalog.Listed` 的静态构造器抛 `TypeInitializationException`（整店不可用）；两者互不替代。
- 我方 #6 与 peer E-4 都在商店的异常处理上，但 #6 是 `Reload` 的 catch-all 把主题异常误报成金币错误（并锁死购买），E-4 是 `BindAhead` 的过滤漏了 JSON 异常；修的位置不同。

## 复核方法与局限

- 全部结论基于 HEAD 源码逐行核对；peer 条目所引行号我都在源码里重新定位过（`ShopScreen.cs:190-197`、`:237-262`、`:315`、`:405-430`、`:519-550`；`ShopView.cs:218-253`、`:316-329`、`:453-494`；`AchievementRow.cs:151/199-208/290-292/305-320`；`AchievementView.cs:281-299`；`ProfileBackupArchive.cs:168-174`；`LiveSettingsStore.cs:43-58` 等）。
- 未运行 Unity、未做真机复现；E-2/E-3/E-6/E-7 的“耗时/掉帧”结论来自代码路径与既有 `FrameSpans` 注释（分别注明 ~12 ms / ~15 ms / ~21 ms 的实测背景），我没有新的性能数据。
- I6 的“每帧重建”结论依赖 `RebuildInNewTheme` 的时序（`yield return null` 后重建）与 `ShowShopImmediately → SetPresented → Reload` 的同步链；这条链跨 Home 模块，若 Home 侧另有全局守卫（我没找到）则强度会下降，但 peer 已标“已核实”。
