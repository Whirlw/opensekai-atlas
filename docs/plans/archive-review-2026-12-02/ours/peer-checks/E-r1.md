# 模块 E · 交叉复核（E-R1 视角）

对象：`E:\Projects\OpenSekai\.review\peer\E.md`（对方报告模块 E 条目原文），基线 `c8a4891b..af6b4f73`，判定基于 HEAD 源码。
方式：只读静态核对，不运行 Unity。行号均为源码实际行号。
peer 文件中只有第一条带编号（`I6`），其余为无编号条目；本文按出现顺序编为 `U1..U8`，并保留原文首句以便对照。

## 汇总表

| peer id | 原文首句（截断） | 判定 | 对应我方条目 / 复核结论 |
|---|---|---|---|
| I6 | 存档里的主题 id 不在当前主题表里时，打开商店会无限重建首页 | 未覆盖 | **确认**（并能补精确触发面：备份不含设置文件，故"恢复备份"这条不成立） |
| U1 | 商店保存背景或主题时没检查 `LiveSettingsStore.Save` 的返回值 | 未覆盖 | **确认**（更强：`Save` 从不抛出，失败分支是死代码，且失败会先写内存缓存） |
| U2 | 动画打开商店时，同一帧先同步绑定了全部商品 | 未覆盖 | **确认** |
| U3 | 点解锁后 0.26 秒内切换成就分类，左侧统计、最近解锁和奖励提示都不会更新 | 已覆盖 | 我方「[P2] 解锁动画被中断后，解锁进度环与「最近解锁」停留在旧值，奖励提示不出现」；并修正我方窗口为 0.26 s |
| U4 | `BindAhead` 的异常过滤漏掉了 JSON 解析异常 | 未覆盖 | **确认**（根因定位到 `CoinSpending.Decode` 未包 `JsonException`；后果比原文更重：软锁在首页/进不去商店） |
| U5 | 在商店之外扣回金币时，被撤销的主题会一直生效到下次进商店 | 已覆盖 | 我方「[P3] 主题/背景被金币回收后，整局继续穿未拥有的主题，直到再进一次商店」 |
| U6 | 兑换之后，所有兑换记录行的预览都在点按那一帧销毁并重画 | 未覆盖 | **确认**（机制：最新优先列表整体位移一格，绕过 `ShopPreview` 的同实例早退） |
| U7 | 在兑换卡片上切换背景的「使用」状态，后面的商品网格会滚回顶部 | 未覆盖 | **确认** |
| U8 | 商店背景预览的 `RenderTexture` 在卡片关闭后不释放，一直活到 Library 场景结束 | 未覆盖 | **部分确认**（事实对；但定性为"泄漏"偏重：单例复用、`Dispose` 会 Release/Destroy） |

计数：覆盖 **a = 2**；未覆盖 **b = 7**（确认 **6** / 部分确认 **1** / 证伪 **0** / 无法静态确认 **0**）。
我方独有 **g = 6**（见文末清单）。

---

## 逐条详情

### I6 — 未知主题 id 导致商店无限重建首页 · **未覆盖 → 确认**

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:190-197`、`Assets/Game/Runtime/OpenSekai/App/UI/Themes/UiThemeCatalog.cs:61-67`、`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1254-1270`
- **证据**：
  ```csharp
  // ShopScreen.Reload()（每次 SetPresented(true) 都会走）
  ThemeInUse = (ReadTheme ?? ReadSavedTheme)();
  if (ThemeChanged != null && !UiThemeCatalog.IsPinned && !string.Equals(ThemeInUse, UiThemeCatalog.CurrentId, StringComparison.Ordinal))
  { UiThemeCatalog.Apply(ThemeInUse); ThemeChanged.Invoke(null); }
  // UiThemeCatalog.Apply：未知 id -> Find 返回 null -> CurrentId = null
  UiThemeLook look = Find(id);  CurrentId = look?.Id;  UiSkin.Current = look?.Skin;  UiTheme.Apply(look?.Palette);
  // HomeScreen.RebuildInNewTheme：一帧后整页重建，新商店 SetPresented(true,false) 又 Reload
  HomeScreen next = Rebuild(); next.ShowShopImmediately(); next._shop.SetFilter(filter); next._shop.Say(message);
  ```
- **复核结论**：成立。`_rebuilding` 是旧 `HomeScreen` 实例的字段，`Rebuild()` 每次都新建实例，跨实例没有闸门；`ReadSavedTheme()` 读的是 `LiveSettingsStore` 的内存缓存（`LiveSettingsStore.cs:21-23, 43-45`），**没有任何代码把未知 id 写回或规整**，`ResetUnownedGoods`（`PlayerProfileStore.Coins.cs:192-193`）用 `Sekai.UiThemes.Find(theme) != null &&` 先判存在，未知 id 直接跳过不清。因此 `ThemeInUse("x") != CurrentId(null)` 恒成立 → 每帧重建一次首页+曲库+商店，直到进程结束。
  null 时确如原文所说不会循环（`null == null`）。
- **对原文的修正（一处触发面）**：备份归档不包含 `LiveSettingData`——`ProfileBackupArchive.Write`（`ProfileBackupArchive.cs:27-60`）只写 `profile.json` / `PlayHistory.jsonl` / `DAN_FILE` / `ACHIEVEMENTS_FILE` / manifest，全文无 `LiveSettingData`/`UiThemeId` 字样。所以"恢复了新版本导出的备份"不会造成该状态。**成立的触发**是：新版本写入过某个主题 id、玩家降级回本版本（主题已下架/改名），或设置文件被手工改成表外 id（注意：文件**格式损坏**时 `Load()` 会 catch 后回落默认值，`UiThemeId` 为 null，不触发循环；只有"合法 JSON + 表外 id"才触发）。
- **严重度建议**：这条不是 P3，是打开商店即软锁（每帧重建整个首页，且玩家无法操作），建议按 P0/P1 处理。

### U1 — 保存背景/主题不检查 `Save` 返回值 · **未覆盖 → 确认**

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:237-242`、`:257-262`（`SaveStage`/`SaveTheme`）、`:300-316`（`ToggleUse`）、`:327-351`（`ToggleTheme`）；`Assets/Game/Runtime/OpenSekai.Game/Shared/Settings/LiveSettingsStore.cs:43-58`
- **证据**：
  ```csharp
  private static void SaveStage(string id) { var settings = LiveSettingsStore.Shared.Load(); settings.LiveBackgroundId = id;
      LiveSettingsStore.Shared.Save(settings); }        // 返回值丢弃
  // LiveSettingsStore.Save：先改缓存，再 try/catch 一切，失败只 LogWarning + return false，从不抛出
  _cached = data ?? new LiveSettingData();
  try { ... AtomicFile.WriteAllText(...); return true; } catch (Exception e) { Debug.LogWarning(...); return false; }
  // ShopScreen.ToggleUse 的失败分支因此不可达
  catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException) { _toast.Show(ShopCopy.STAGE_NOT_SAVED); return; }
  ```
- **复核结论**：成立，且比原文更严重两点：
  1. `Save` 内部把异常全吃掉，**生产路径上 `ToggleUse`/`ToggleTheme` 的 catch 是死代码**，`ShopCopy.STAGE_NOT_SAVED`（"设置没有保存"）永远不会显示；玩家会收到 `UiCue.Success` 与「正在使用「X」」。
  2. `Save` 在写盘前就 `_cached = data`，所以失败后内存缓存已是新值：本局内 `ReadSavedStage()/ReadSavedTheme()` 都返回"未落盘的新值"，界面与后续读取一致，**只有重启后才静默回退**，玩家更难察觉。
  旁证：同一份代码里另有调用点正确检查了返回值——`PlayerProfileStore.Coins.cs:197 if (_liveSettings.Save(settings)) return;` 然后回滚字段并 `throw new IOException(...)`，说明 `Save` 的 bool 契约是被约定的，`ShopScreen` 是例外。
- **建议**：`SaveStage`/`SaveTheme` 返回 `bool` 并抛 `IOException`（或让 `ToggleUse/ToggleTheme` 检查返回值），否则把 `Save` 改成失败即抛。

### U2 — 动画打开商店时同帧先全量绑定，分步绑定失去意义 · **未覆盖 → 确认**

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:106-122`（`SetPresented`）、`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopView.cs:199-214`（`Bind`→`BindGoods(false)`）、`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopView.cs:218-274`（`BindGoods` 的 `bound`）
- **证据**：
  ```csharp
  ShowCanvas(presented);
  Reload();               // -> View.Bind(); -> BindHeader(); BindGoods(false);  // bound = shown：全部瓷砖同帧绑定
  ...
  View.PlayEnter();       // -> BindGoods(true)：bound = Mathf.Min(shown, 1)，其余瓷砖 SetActive(false) 后逐帧补绑
  int bound = animate && Application.isPlaying ? Mathf.Min(shown, 1) : shown;
  ```
- **复核结论**：成立。`Reload()` 在 `PlayEnter()` 之前、同一个呈现帧里已经把全部瓷砖绑了一遍（头像类还会各画一次 `ShopPreview`），随后 `BindGoods(true)` 把它们全部关掉再逐帧重绑——分步绑定只减少了"重绑"这一遍的开销，**打开帧的全量成本没有被省掉**。而且首次打开前 `BindAhead` 已经在隐藏时做过一次同样的全量绑定（`ShopScreen.cs:543-546`），实际是同一份工作做了三遍（预绑定 → Reload 全量 → 逐帧重绑）。
- **建议**：`SetPresented(true)` 的 `Reload()` 在 `animate` 时改为 `BindHeader()` + `BindGoods(true)`，或让 `Reload` 接受一个"是否动画"参数。

### U3 — 解锁后 0.26 s 内切分类，统计/最近解锁/奖励提示不更新 · **已覆盖 → 我方条目**

- **我方对应**：`E-r1.md` 第 1 条「[P2] 解锁动画被中断后，解锁进度环与「最近解锁」停留在旧值，奖励提示不出现」（`AchievementView.cs:281`、`:476`、`AchievementRow.cs:305`）。
- **补充核对（并修正我方窗口）**：原文的 0.26 s 更精确——`AchievementRow.RELEASE = 0.26f`（`AchievementRow.cs:27`），`ApplyUnlock` 只在 `time >= RELEASE` 时首次调用 `_onReleased`（`:290-292`），而 `_onReleased` → `AchievementView.Released`（`:476-487`）是刷新 `BindSummary` + `BindFilterCount` + `Announce` 的唯一入口。所以我方写的"1.5 s 时间轴结束前"应改为"**0.26 s 内**（即 `RELEASE` 之前）"；0.26 s–1.46 s 之间打断只会丢掉 `Settled()` 的重排动画，统计已经刷新。
- **结论**：同一根因，覆盖成立；两方标题等价（我方的"最近解锁/奖励提示"对应原文的"最近解锁和奖励提示"）。

### U4 — `BindAhead` 异常过滤漏 JSON 解析异常，异常抛进首页 Update · **未覆盖 → 确认**

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:519-550`（`BindAhead` 的 filter）、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:105-111`（`CoinSpending.Decode`）、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/AchievementClaims.cs:128-133`（对照：这里包了）、`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1406-1412`
- **证据**：
  ```csharp
  // ShopScreen.BindAhead：白名单里没有 JsonException
  catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
      || exception is InvalidDataException || exception is FormatException) { ClearWallet(); _boundAhead = 2; return true; }
  // CoinSpending.Decode 直接 Parse，未像 AchievementClaims.Decode 那样把 JsonException 转成 InvalidDataException
  var spending = ProfileBackupArchive.Parse(json).ToObject<CoinSpending>();
  // 对照 AchievementClaims.cs:131-132
  try { claims = ProfileBackupArchive.Parse(json).ToObject<AchievementClaims>(); }
  catch (JsonException e) { throw new InvalidDataException("Invalid achievement archive.", e); }
  // HomeScreen.Update：PrepareHomePage 无 try/catch，且返回键分派在其后
  else if (_homeShownFrame < Time.frameCount) { PrepareHomePage(); }
  ...
  if (!NativeInput.BackPressedThisFrame || DialogBase.OwnsHardwareBack) return;
  ```
- **复核结论**：成立，且后果比原文更重。`ProfileBackupArchive.Parse`（`ProfileBackupArchive.cs:168-174`）用 `JObject.Load` 抛的是 `JsonReaderException`（`JsonException` 子类），只有"尾部多余内容"才转 `InvalidDataException`。因此 `coin-spending.json` 内容损坏（合法文件、非法 JSON）时，`ReadWallet()` → `CoinSpending.Decode` 抛 `JsonReaderException`，**直接穿过 `BindAhead` 的 filter**，一路冒泡到 `HomeScreen.Update`（无 try/catch）。Unity 只会记日志并中断当帧 `Update` 的剩余部分，而返回键分派就在 `Update` 里 `PrepareHomePage()` 之后 → **首页返回键每帧都失效**；更糟的是玩家点商店卡进入时走 `PrepareSelectedEntry` → 同一个 `BindAhead`，异常使 `_cardCovered && ready` 永不成立，`_navigating` 保持 true（`HomeScreen.cs:1420 if (_navigating) return;`）→ **进不去商店也退不出去 = 软锁**。
  成就文件那条线不受影响（`AchievementClaims.Decode` 已转 `InvalidDataException`，恰好落在白名单里），这也是这个 bug 一直没被发现的原因：只有金币账本会触发。
- **建议**：`CoinSpending.Decode` 照 `AchievementClaims.Decode` 的写法把 `JsonException` 包成 `InvalidDataException`；同时给 `BindAhead` 加一个总兜底（与 `Reload` 的 `catch (Exception)` 对齐）。

### U5 — 商店外扣回金币导致被撤销的主题一直生效 · **已覆盖 → 我方条目**

- **我方对应**：`E-r1.md` 第 5 条「[P3] 主题/背景被金币回收后，整局继续穿未拥有的主题，直到再进一次商店」（`ShopScreen.cs:192`、`PlayerProfileStore.Coins.cs:187`）。
- **补充核对**：清空历史 → 下一次 `ReadCoins()` 里 `Reconcile` 删兑换 → `ResetUnownedGoods` 只改设置文件；`UiThemeCatalog.Apply(null)` 的唯一调用点是商店 `Reload` 与启动时的 `LibraryEntryPoint.cs:40 ApplySaved`。所以返回首页后整局仍以旧主题渲染，直到再进商店或重启。与我方结论一致。

### U6 — 兑换后所有兑换记录行预览在点按帧销毁重画 · **未覆盖 → 确认**

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopView.cs:470-494`（`BindHistory`）、`:647-656`（`PurchaseRow.Bind`）、`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopArt.cs:317-322`（`ShopPreview.Bind` 的早退）、触发点 `ShopView.cs:316-329`（`Bought` → `BindWallet` → `BindHistory`）
- **证据**：
  ```csharp
  for (int i = 0; i < _historyRows.Count; i++) { ... var item = ...; _historyRows[i].Bind(purchases[i], title, item); }
  // PurchaseRow.Bind -> _preview.Bind(item)
  internal void Bind(ShopItem item) { if (ReferenceEquals(_drawn, item)) return; _drawn = item; Draw(...); }
  ```
- **复核结论**：成立。我起初以为 `ShopPreview.Bind` 的同实例早退会挡住重画，但 `_screen.Purchases` 是 `LatestFirst()`，**买完一笔后整个列表索引整体后移一格**：行 `i` 绑定的 item 从 `P[i]` 变成 `P[i-1]`，于是所有已有行的 `ReferenceEquals` 都不成立 → 每行的 `Draw()` 全部执行（先 `SetActive(false)`/`Destroy` 旧子物体，再重建）。一次兑换 = O(已有兑换数) 行预览重建 + 一行新建，全在同一帧。列表越长越贵。
- **附注**：同一函数 `:490-491` 还把兑换记录的滚动位置重置到顶部（`anchoredPosition = Vector2.zero; StopMovement()`），与 U7 同族但对方未提。

### U7 — 卡片上切换「使用」把商品网格滚回顶部 · **未覆盖 → 确认**

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:315`（`View.BindGoods(false)`）、`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopView.cs:218`（`keepScroll` 默认 false）、`:250-253`
- **证据**：
  ```csharp
  internal void BindGoods(bool animate, bool keepScroll = false) {
      ...
      if (!keepScroll) { _gridContent.anchoredPosition = Vector2.zero; _gridScroll.StopMovement(); }
  ```
- **复核结论**：成立。`ShopScreen.ToggleUse`（背景/主题的「使用」「换回默认」）只传 `animate: false`，没有传 `keepScroll: true`，所以卡片还开着时网格就被重置到顶部；关掉卡片后玩家看到货架回到第一行。对照：同一文件里 `Bought` 加了 `keepScroll: true`（`:320`），说明这是漏传而非设计。顺带这一帧也是全量重绑（`bound = shown`）。

### U8 — 背景预览 `RenderTexture` 卡片关闭后不释放 · **未覆盖 → 部分确认**

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopStageDemo.cs:79-98`（`Stop` / `Dispose`）、`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopPurchasePanel.cs:187-199`、`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:634-642`
- **证据**：
  ```csharp
  internal void Stop() { _pending?.Cancel(); _pending = null; _wanted = null; if (_current == null) return;
      UnityEngine.Object.Destroy(_current.gameObject); _current = null; Changed?.Invoke(); }   // 不碰 _texture
  public void Dispose() { Stop(); if (_texture == null) return; _texture.Release(); Object.Destroy(_texture); _texture = null; }
  ```
- **复核结论**：事实成立——关闭卡片只 `Stop()` 直播，`RenderTexture`（`TEXTURE_HEIGHT = 720`，宽按屏幕比例，ARGB32 + depth 24，16:9 约 3.7 MB）留到 `ShopPurchasePanel.Dispose()`/`ShopScreen.OnDestroy()` 才释放。但把它定性为"泄漏"偏重：这是**有意的复用**（下一张卡片、同一个 `ShopStageDemo` 直接复用同一张 RT，`EnsureTexture` 只在宽高变化时重建），生命周期上限是一个 `ShopScreen`，场景切换、主题重建都会释放；不存在"永不释放"。我方不将其列为缺陷，仅记录为已知的常驻显存开销。
- **若要收紧**：可在 `Stop()` 里 `_texture.Release()` 并置空（下次 `EnsureTexture` 重建），或给卡片关闭加一个延迟释放（避免来回开关时反复重建）。

---

## 我方独有发现（peer/E.md 未覆盖，待对方复核）

| # | 级别 | 标题 | 位置 |
|---|---|---|---|
| 1 | P2 | 商店顶栏「刷新金币」作废调试赠币，`Reconcile` 遂从最新一笔起删兑换记录（已购物品/主题消失，无确认） | `ShopScreen.cs:181`、`PlayerProfileStore.Coins.cs:146`、`:75` |
| 2 | P2 | 从窄分类切回「全部」时，缺失的商品瓷砖在同一帧里全部构建（含整幅预览绘制） | `ShopView.cs:228`、`ShopScreen.cs:496` |
| 3 | P3 | 成就页 `if (reuse) ResetPreparation()` 语义反了：每次离开都在后台重做整套分组与全列表重绑 | `AchievementScreen.cs:126` |
| 4 | P3 | 导入合并的异常白名单漏项，且 `SetWorking(true)` 无兜底：面板可卡在不可用、已提交的合并不刷新 | `ProfileScreen.cs:805`、`:832` |
| 5 | P3 | 页面隐藏后逐帧绑定仍在跑（商店瓷砖 / 成就行），`_pendingGoods` 未在 `Stop` 里清 | `ShopScreen.cs:212`、`ShopView.cs:283`、`:353`、`AchievementView.cs:272` |
| 6 | P3 | 离开个人信息页只 `Cancel` 不清 `_operation`，立刻重进时 `IsBusy` 仍为真，编辑/奖牌/备份全被挡住 | `ProfileScreen.cs:136`、`:71` |

**与 peer 条目的相邻关系（避免重复计）**：
- 我的第 2 条与 peer **U2** 同属"商店瓷砖绑定时机"一族，但触发与修法不同：U2 是打开帧的全量绑定（`Reload`→`Bind`→`BindGoods(false)`），我的是"瓷砖**构造**不受步进约束"（`while (_tiles.Count < shown) new ShopTile(...)`），需要分别在 `PrepareContent`/`BindGoods` 与 `ContinueBinding` 上改。
- 我的第 5 条与 peer **U2** 都涉及 `ContinueBinding`，但 U2 讲"同一帧做了多余的绑定"，我讲"页面隐藏后仍继续做绑定"，守卫位置不同（`SetPresented(false)` / `Update`）。
- 我的第 1 条与 peer **U5** 都会表现为"已购物品消失/主题失效"，但根因不同：U5 是回收后没人同步 `UiThemeCatalog`（显示层残留），我的是"刷新按钮本身触发回收"（数据层删除）。两者需分别修。

## 核对方法与局限

- 只读源码，不运行 Unity、不改仓库；每条都回到 HEAD 源码确认行号与代码片段。
- 对 peer 条目我从"对方的结论是否成立"和"对方的机制解释是否准确"两面核对：I6 的机制成立但触发面有一条不成立（备份不含设置），U6 我一开始按早退守卫判为"证伪"，随后发现 LatestFirst 索引位移使其成立——已如实记录判断过程。
- 未覆盖的剩余风险：`LiveSettingsStore.Load()` 的缓存语义（`_cached` 首次读入后不再重读）我只静态阅读，未验证是否存在其他写回路径；`HomeScreen.Rebuild()` 在同帧内的旧对象销毁时序（`Destroy` 延迟到帧末）没有实测，若 LitMotion 对已销毁对象仍回调，I6 的循环里还会叠一层 `MissingReferenceException` 噪声。
