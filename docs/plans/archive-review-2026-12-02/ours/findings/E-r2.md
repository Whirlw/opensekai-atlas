# 模块 E（成就 / 个人页 / 商店 / 主题）独立审查 E-R2 — 数据与契约视角

审查对象：`c8a4891b..af6b4f73`，模块 E 的 34 个生产文件（13.2k 新增行）+ 3 个测试文件，全部为新增代码。
视角：金币/头像/主题/奖励的持久化与幂等、145 项成就定义的一致性、商店目录/价格/已购、备份合并对账、主题预设兼容、数值/文化/时间戳、跨程序集数据端口。
只做静态审查，未运行 Unity、未改仓库。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | P2 | 金币读取把“回写默认主题/背景”当致命失败，且先写档案后写兑换记录：一次写盘失败可让金币永久为负、档案读不出、头像被重置而购买仍在 | `PlayerProfileStore.Coins.cs:163-201`（症状 `ShopScreen.cs:183-209`） | 中 |
| 2 | P3 | 成就页“已准备”在展示时被主动丢弃：每次重进都要重跑隐藏准备（逐行绑定），备忘从未生效 | `AchievementScreen.cs:126-133`、`:250-263` | 高 |
| 3 | P3 | 写入已成功、随后重读失败，被报成“没有保存 / 没有写入”；合并备份处再点“确认合并”实际是空操作 | `ShopScreen.cs:405-430`、`AchievementScreen.cs:313-327`、`ProfileScreen.cs:805-840` | 高 |
| 4 | P3 | 主题目录三处并行维护，商店目录在静态构造器里无保护地解引用主题外观；新增主题漏改一处即整页商店初始化失败 | `ShopCatalog.cs:125-144`、`UiThemeCatalog.cs:95-134`、`UiThemes.cs:11-27` | 高 |
| 5 | P3 | 解锁提示宣称“已获得头像”，但这次领取并没有发放头像（旧版成就/备份已持有） | `AchievementCopy.cs:174-180`，对照 `PlayerProfileStore.Achievements.cs:47-61` | 高 |
| 6 | P3 | 商店的钱包读取 catch-all 把主题应用/监听者异常伪装成“金币记录读取失败”，并让商店进入只读（禁止兑换） | `ShopScreen.cs:183-209`、`:394-398` | 中 |

结论：**未发现 P0/P1**。金币、购买、成就领取、备份合并的幂等与对账主路径经逐条核对是自洽的（详见“已核对且判为正确”）；上面 6 条是条件受限的健壮性问题、可维护性负债与两类用户可见的文案/渲染等待成本。

---

### [P2] 金币读取把“回写默认主题/背景”当致命失败，且先写档案后写兑换记录：一次写盘失败可让金币永久为负、档案读不出、头像被重置而购买仍在

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:163`（`ReadCoins`）、`:173`（先写 `profile.json`）、`:175`（后写 `coin-spending.json`）、`:187-201`（`ResetUnownedGoods` 失败抛 `IOException`）；可见症状在 `Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:183-209`。
- **证据**：

```csharp
// Coins.cs:165-178
var next = spending.Reconcile(CoinIncome(History, ReadClaims()), out long balance);
if (next != spending)
{
    RequireIdle();
    var appearance = ReadAppearance();
    var adjusted = PurchasedAppearance(appearance, next);
    if (appearance != adjusted)
        AtomicFile.WriteAllText(ProfilePath, JsonConvert.SerializeObject(adjusted));   // 1) 先落盘“头像回默认”
    ResetUnownedGoods(next);                                                          // 2) 写盘失败即 throw
    AtomicFile.WriteAllText(SpendingPath, JsonConvert.SerializeObject(next));          // 3) 兑换记录还没落盘
    ...
}
// ResetUnownedGoods：settings 保存失败时
throw new IOException("无法保存默认背景和主题。");
```

- **触发**：玩家删除过历史/清空过历史使金币收入下降（`Reconcile` 需要撤销兑换），同时 `LiveSettingData.json` 不可写（存储满、文件只读、外置存储被拔出）。此时点开商店、或个人页、或首页任意一次 `Store.Read()`（`PlayerProfileStore.cs:108-112` 先 `ReadCoins()`）都会走这条路径。
- **影响**：
  1. `ReadCoins` 抛 `IOException`，被 `ShopScreen.Reload` 报成“金币记录读取失败”、钱包显示“—”，`Buy` 因 `LoadError != null` 直接返回 false（`ShopScreen.cs:396`）；`PlayerProfileStore.Read()` 也抛，个人页显示“档案读取失败”、首页金币显示“余额读取失败”（`HomeScreen.cs:1702-1706`）。**这是仅仅因为“默认主题写不回去”引发的连锁失败。**
  2. 撤销后的兑换记录（第 3 步）永远没落盘，下一轮读取仍算出负余额、再次尝试、再次失败——金币保持负数，问题不会自愈，直到外部条件恢复。
  3. 第 1 步已经把头像写成 `default` 而第 3 步失败：玩家的购买记录还在，人却已经掉回默认头像；因为 `PurchasedAppearance` 只在 `ReadCoins` 里改，恢复写盘后头像也不会自动回来。这是有限但真实的“数据被改了一半”。
- **置信度**：中（第 1、3 步顺序与失败点是确定的；第 2 点的“永久”取决于失败条件是否持续，通常如此）。
- **建议**：把“金币对账”与“重置已失效的装扮”拆开：先原子写 `coin-spending.json`，再做外观/设置回退，且回退失败只记日志、不再让金币读取失败；`ReadCoins` 至少给“设置写不回”一个非致命的降级。
- **需实测**：是。把 `LiveSettingData.json` 设为只读（或塞满存储），买一个主题，然后到个人页删一局使余额转负，再回商店/个人页看报错链。

---

### [P3] 成就页“已准备”在展示时被主动丢弃：每次重进都要重跑隐藏准备（逐行绑定），备忘从未生效

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementScreen.cs:126-133`、`:212-248`、`:250-263`、`:63`；被丢弃的调用方 `HomeScreen.cs:1692`。
- **证据**：

```csharp
// SetPresented(true)
bool reuse = _prepared && _preparedSize == ((RectTransform)_canvasRoot.transform).rect.size;
if (reuse)
{
    try { reuse = ReferenceEquals(_source, Store.ReadAchievements()); }
    catch (Exception) { reuse = false; }
}
if (reuse) ResetPreparation();   // <- 数据确实没变时，把准备好的状态清掉
else Reload();
...
// ResetPreparation
_prepared = false; _source = null; _preparation = null;
```

- **触发**：第一次进入成就页 → 隐藏准备（`BindSteps` 逐帧绑定行）→ `SetPresented(true)` → 进入 `reuse` 分支 → `_prepared` 被清成 false。离开后再次进入：`PrepareSelectedEntry` 看到 `_prepared == false`，必须重新读成就、重新起后台 `EntryData`、重新逐帧 `BindSteps`，首页要等到它返回 true 才播放进入动画。
- **影响**：每次重进成就页都付一遍“逐行准备”的等待（`ROWS_PER_FRAME = 1`，`AchievementView.cs:82`），首屏行数越多，展开动画后等得越久；`_preparedSize`/`_source` 这两份备忘在任何一次展示之后都不可能命中，`IsEntryPrepared` 只剩 PlayMode 冒烟测试在用（`Assets/Tests/PlayMode/LibrarySmokeTests.cs:524`）。同一份数据却要做两次工作，属于明确的性能/维护成本。
- **置信度**：高（`_prepared` 在 `SetPresented` 的两条分支里最终都是 false；`PrepareContent` 只有 `_prepared` 为真才直接返回 true）。
- **建议**：`reuse` 为真时保留 `_prepared`（不再 `ResetPreparation`），只在数据实例变化时（`InvalidatePreparedProgress` 已经是这条路径）失效；否则这个分支只省了同帧的同步 `View.Bind()`，却把更大的隐藏准备成本留给了下一次打开。
- **需实测**：是。真机连续进出成就页，看第二次进入的等待帧数与 `FrameSpans`（`AchievementScreen`/`step*`）日志。

---

### [P3] 写入已成功、随后重读失败，被报成“没有保存 / 没有写入”；合并备份处再点“确认合并”实际是空操作

- **位置**：
  - `Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:405-430`（`Store.SpendCoins(...)` 成功后 `ReadWallet()` 抛错）
  - `Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementScreen.cs:313-327`（`Store.UnlockAchievement(id)` 成功后 `ReadItems()` 抛错）
  - `Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:805-840`，对照 `Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Backup.cs:183-187`
- **证据**：

```csharp
// ShopScreen.Buy
Store.SpendCoins(ShopCopy.TransactionId(item), item.Id, item.Price); // 已原子落盘
ReadWallet();                                                       // 若这里抛
...
catch (...) { ... UiSound.Play(UiCue.Error);
    _toast.Show(ShopCopy.BuyError(exception, insufficient)); ... } // “兑换没有保存，请稍后再试”
```

```csharp
// Backup.cs:183-187 —— 合并已经激活、预览已清空，才去 ReadCoins
History.TransferPendingTo(_preparedHistory);
ActivateHistory(previewId, _preparedHistory, _preparedSummaries);
ForgetPreview();
ReadCoins();          // 抛错时 ProfileScreen 提示“合并没有写入……可以再试一次”
```

- **触发**：兑换/解锁已写盘，随后同一调用栈里的重读遇到 IO/解码错误（`InvalidOperationException`、`IOException` 等）。合并备份场景：`ActivateHistory` 已切换 active 目录，`ReadCoins` 因 `ResetUnownedGoods` 写设置失败（见发现 1）抛错。
- **影响**：
  - 商店：提示“兑换没有保存”，但记录已在盘上；玩家重复点“兑换”不会重复扣款（稳定 transaction id + `Contains`），但页面停留在“未拥有”直到重进，且错误提示与实际相反。
  - 成就：提示“解锁没有保存”，页面仍显示可解锁；再点一次会重播一次解锁爆发（`ClaimAchievement` 返回 `(false,null,null)` 后 `ReadItems` 成功、`View.Unlock` 又拿到新 series），金币不会重复发，但玩家会以为此前失败了。
  - 备份合并：提示“合并没有写入，本机档案保持原样，可以再试一次”，而 `ForgetPreview()` 已清掉 `_preview`，再点“确认合并”会在 `ConfirmPreview` 开头 `_preview == null` 直接 return——按钮变成静默空操作，页面显示的仍是合并前的 `Snapshot`。数据实际已合并，只有离开再进才会看到。
- **置信度**：高（三处的调用顺序与提示文案都是确定的；触发需要一次后续读失败）。
- **建议**：把“写入”和“重读/刷新”分成两段并分别报错：写入成功后即使重读失败也提示“已保存，稍后刷新”，并把页面标记为待刷新；`ConfirmPreview` 在 `ConfirmImport` 抛错时不要假定未合并（`ConfirmImport` 内部应先 `ReadCoins` 再 `ForgetPreview`，或让调用方按“可能已提交”处理并强制 `Reload`）。
- **需实测**：否（静态可判），若要复现可在 `ReadWallet`/`ReadCoins` 注入一次异常。

---

### [P3] 主题目录三处并行维护，商店目录在静态构造器里无保护地解引用主题外观；新增主题漏改一处即整页商店初始化失败

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopCatalog.cs:125-144`（`ListGoods`，静态属性 `Listed` 的初始化）、`Assets/Game/Runtime/OpenSekai/App/UI/Themes/UiThemeCatalog.cs:95-134`（`Build` 的 `default` 抛异常）、`Assets/Game/Runtime/OpenSekai/Core/Settings/UiThemes.cs:11-27`（价格表，`Reshapes` 无消费者）。
- **证据**：

```csharp
// ShopCatalog.cs:128-135（static ShopCatalog Listed => new ShopCatalog(ListGoods()) 里执行）
foreach (Sekai.UiThemeListing theme in Sekai.UiThemes.All)
{
    (string title, string description) = ShopCopy.Theme(theme.Id);          // 未知 id 有 default 兜底
    OpenSekai.Shared.UI.UiPalette colors = UiThemeCatalog.Find(theme.Id).Palette; // 无空检查
    ...
}
// UiThemeCatalog.cs:131-133
default:
    throw new ArgumentOutOfRangeException(nameof(id), id, "A theme on sale has no look.");
```

- **触发**：以后往 `UiThemes._all` 加一个主题、只改 `ShopCopy.Theme`（它有 default），漏改 `UiThemeCatalog.Build`。`ShopCatalog.Listed` 的静态构造器抛 `ArgumentOutOfRangeException`，CLR 把它包装成 `TypeInitializationException` 并**缓存**，此后每次访问 `ShopScreen.Catalog` 都抛，商店整页不可用；而错误会被 `ShopScreen.Reload` 的 catch 显示成“金币记录读取失败，请稍后重试”，排查方向完全错。
- **影响**：一个商品表的新增项能让整个商店（而不只是这一项）永久打不开，且提示误导；另外 `UiThemes.Reshapes`（`UiThemes.cs:13-26`）没有任何读取方，商店“主题”页里“连形状一起换”的说法只由 `ShopCopy` 文案和 `UiThemeCatalog` 的 skin 决定，价格表与外观表之间没有可校验的契约，漂移不会被任何测试/编译错误发现。
- **置信度**：高（当前 12 个主题都齐全，这是“未来兼容”问题；`Reshapes` 无消费者已用 grep 全文确认）。
- **建议**：`UiThemeCatalog.Find(theme.Id)?.Palette ?? UiPalette.Default`（或让 `Find` 对未知 id 返回兜底 look）并让 `ShopCatalog` 在缺外观时跳过该项而不是让静态构造器炸；用一个测试断言 `UiThemes.All` 的每个 id 都有 `UiThemeCatalog.Find` 与商店文案，并让 `Reshapes` 有实际消费者（或删掉）。
- **需实测**：否。

---

### [P3] 解锁提示宣称“已获得头像”，但这次领取并没有发放头像（旧版成就/备份已持有）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementCopy.cs:174-180`；对照 `Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Achievements.cs:47-61`。
- **证据**：

```csharp
// 领取时：已拥有就不发
// PlayerProfileStore.Achievements.cs:58
var avatar = goal.AvatarId != null && !OwnsAvatar(goal.AvatarId) ? goal.AvatarId : null;
...
return (true, goal.GivesMedal ? Medal.AchievementKey(id) : null, avatar);

// 提示：只看 Goal.AvatarId
// AchievementCopy.cs:176-179
bool avatar = progress.Goal.AvatarId != null;
string received = "已获得 " + ProfileCopy.Number(progress.Goal.CoinReward) + " 金币";
if (progress.Goal.GivesMedal) received += " · 奖牌「" + ... + "」";
return avatar ? received + " · 头像" : received;
```

- **触发**：旧版成就已把某个头像算作“已拥有”，之后解锁共享该头像的现行成就。代码里确有成对的例子：旧版 `fc_lv28_10` 与现行 `FC-03` 都发 `crest`；旧版 `first_ap` 与现行 `AP-02` 都发 `sparkle`。旧版领取/备份合并后 `OwnsAvatar` 为 true，`ClaimAchievement` 返回 `avatar = null`，但 `AchievementScreen.Announce`（`AchievementScreen.cs:338-342`）仍会弹“已获得 … · 头像”。
- **影响**：领取反馈与实际发放不一致（头像并没有新到账），玩家会去头像选择器找“新头像”，或在备份合并后误以为多拿了一个奖励；不是金币/物品错误。
- **置信度**：高（两个条件是确定的；成对头像的旧/新映射在 `AchievementGoals.cs:105-111` 与 `:149-158` 可查）。
- **建议**：让 `Announce` 使用 `ClaimAchievement` 的返回值（`NewlyClaimed/AvatarId`）拼提示，或让 `Received` 接受“本次是否新发头像”。
- **需实测**：否（旧版领取/合并后解锁 FC-03 即可见）。

---

### [P3] 商店的钱包读取 catch-all 把主题应用/监听者异常伪装成“金币记录读取失败”，并让商店进入只读（禁止兑换）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:183-209`（`Reload` 的 `try` 同时包住钱包读取、主题应用与 `ThemeChanged` 派发；`:200-205` 的 `catch (Exception)`），`:394-398`（`Buy` 因 `LoadError` 直接失败）。
- **证据**：

```csharp
try
{
    ReadWallet(recalculate);
    LoadError = null;
    StageInUse = ...; ThemeInUse = ...;
    if (ThemeChanged != null && !UiThemeCatalog.IsPinned && ...)
    {
        UiThemeCatalog.Apply(ThemeInUse);   // Build 的 default 分支会抛
        ThemeChanged.Invoke(null);          // 宿主（HomeScreen.RebuildInNewTheme）同步抛也会落到下面
    }
    if (recalculate) _toast.Show("金币已重新计算");
}
catch (Exception exception)
{
    Debug.LogWarning("[Shop] Could not read the coins: " + exception);
    ClearWallet();
    LoadError = ShopCopy.LoadError(exception);   // 一律当成金币记录问题
}
```

- **触发**：`UiThemeCatalog.Apply` 抛（主题表缺失/新增主题漏外观，见发现 4），或 `ThemeChanged` 的监听者在同步阶段抛（`HomeScreen.OnThemeChanged` 只是 `StartCoroutine`，一般安全，但重建链上的其它监听者不保证）。
- **影响**：钱包被清空显示“—”、`LoadError` 非空使 `Buy` 恒失败（玩家无法兑换任何东西），错误提示“金币记录读取失败，请稍后重试”把排查引向存档；而金币本身完全正常，主题也没应用成功。`StageInUse`/`ThemeInUse` 也可能停在半更新状态。
- **置信度**：中（catch-all 与 `Buy` 的门是确定的；需要异常真的从主题段抛出，当前只在主题表漂移时成立）。
- **建议**：把“读钱包”和“应用主题”分成两个 try；钱包失败才置 `LoadError`，主题失败只提示并保持可购买。
- **需实测**：否。

---

## 已核对且判为正确（避免后续审查重复劳动）

这些是关键契约里我逐条走过、**没有**发现问题的地方：

1. **购买幂等**：`ShopCopy.TransactionId = "shop:" + item.Id` + `CoinSpending.Contains(id,item,amount)`（`PlayerProfileStore.Coins.cs:212-224`）保证重试/断线重进不二次扣款；`SpendCoins` 内部的 `ReadCoins` 复核余额，`Buy` 捕获 `InvalidOperationException` 后重读，二次点击不会重复购买。
2. **物品 id 三表一致**：`avatar-*`（`ShopAvatars.ItemId`）/`theme-*`（`UiThemes.ItemId`）/`background-*`（`LiveStages.ItemId`）在目录、`OwnsAvatar`、`ResetUnownedGoods`、`PurchasedAppearance`、头像选择器里用的是同一套；`ShopAvatars` 18 项 ↔ `ProfileAvatars` 18 项 ↔ `ShopCopy.Avatar` 18 项 ↔ `AvatarArt` 18 个绘制入口全部对得上（含 6 个 10000 价位的 `Moves`）。
3. **145 项定义**：`AchievementGoals.All` 恰为 145（HIT4/SET6/MAP6/DAY5/RETRY4/COMBO6/FC6/AP6/EAR5/GREAT5/LONG5/DENSE5/FLICK5/HOLD5/FCLVL14/APLVL14/SETLIST4/CHAIN5/REVIEW5/STAIR5/FIX5/B30 6/DAN1/DANPASS5/GOLRIOLE5/PRISM1/ENCORE1/CODA1）；28 个 series 在 `AchievementSeriesCopy.Build` 全有分支、在 `AchievementGoal.Category` 全有归类；`AchievementCopy` 的 9 条旧版 id 与 `AchievementGoals.Legacy` 完全一致；`Successors` 覆盖全部会映射到现行成就的旧 id（`fc_lv28_10` 同时给 FC-02 与 FC-01）。
4. **领取三态**：`ClaimAchievement` 要求 `state == Claimable && step == UnlockedCount`，已解锁返回 `(false,null,null)` 而不是抛错；`AchievementSeries.UnlockedCount` 从最低级连续计数，旧版映射只解锁映射目标，低级仍可单独领取；重复领取无金币/奖牌重复（金币完全由 `_times` 派生，`CoinRewards` 用 `Distinct`）。
5. **成就金币派生**：`CoinIncome = PlayCoins + claims.CoinRewards + DebugCredit`，`_times ∪ Successors` 去重求和；备份合并 `AchievementClaims.Merge` 用 `TryAdd`，本地时间优先，同一备份合并两次不涨金币。
6. **备份合并对账**：`Prepare` 用 staging 目录 + `Reconcile` 预演，`PurchasesAdded/Removed`、`Result.Coins`、`ReachedAchievementIds` 与提交后 `ReadCoins` 的算法一致；`ConfirmImport` 只激活 staging（不重放预览结果），历史长度/active 目录变化会让预览失效。
7. **成就页与定义的一致性**：`BindSummary` 的 `_total`、`FilterCount` 的“已解锁 X / 145”、`BindTabs` 的 series 计数、`Recent` 的排序都只读同一份 `EntryData`；未知 id 有 `FromMetric` 兜底（测试已覆盖）。
8. **主题持久化**：`UiThemeId` 是 `LiveSettingData` 新增可空字段，旧文件缺失即默认外观；启动时 `LibraryEntryPoint.Awake` 在构建任何页面前 `ApplySaved`；切换主题会先写盘再 `UiThemeCatalog.Apply` 再通知宿主重建；`UiThemeCatalog.Reset`/`UiSkin.Reset` 都覆盖了无域重载的编辑器场景；未购买的主题会被 `ResetUnownedGoods` 回退。
9. **文化/数值**：模块内所有数字显示与解析都用 `InvariantCulture`（`ProfileCopy.Number`、`AchievementCopy.Number`、`ShopCopy.Coins`、调试金币的 `NumberStyles.None`）；金币/支出/价格在 `long` 上求和（`CoinSpending.Total`、`ShopScreen.Spent`、`CoinIncome` 均 `checked`），价格是受 `ShopItem` 构造器约束的正 `int`，未发现溢出或负价路径。
10. **跨程序集**：`UiThemes`/`LiveStages` 在 Core 且不引用 UnityEngine（满足 `noEngineReferences`）；商店/成就/个人页只经 `PlayerProfileStore` 与 `LiveSettingsStore` 读写，未发现 App 直接碰 Game 的私有槽。

## 覆盖与未读

- **逐行读完（本模块生产文件）**：`Achievements/AchievementCopy`、`AchievementScreen`、`AchievementView`、`AchievementRow`、`AchievementPane`、`AchievementRewardBox`、`AchievementRewardPanel`、`AchievementSeriesCopy`、`AchievementStars`、`AchievementSwipe`、`AchievementBurst`、`AchievementUnlockPopup`、`AchievementMedal`；`Profile/ProfileScreen`、`ProfileView`、`ProfilePanels`、`ProfileCopy`、`ProfileRows`、`ProfileAvatars`、`ProfileHistoryHold`、`RankingBadgeGallery`；`Shop/ShopScreen`、`ShopView`、`ShopTile`、`ShopCatalog`、`ShopCopy`、`ShopPurchasePanel`、`ShopStageDemo`；`Themes/UiThemeCatalog`、`UiSkin`；`Core/Settings/UiThemes.cs`。
- **部分读（只核对了分派表与对外契约，绘制数学未逐行）**：`Profile/AvatarArt.cs`、`AvatarArt.Shop.cs`（核对 id 分派、`Moves`/`HasRim` 与 18 个商品头像的对应）、`Shop/ShopArt.cs`（核对 `ShopPreview` 的调色板索引安全、`DrawTheme/DrawLook` 的 skin 取值、`DrawStageMark` 的四张背景）、`Shop/ShopStageDemo.cs`（对照 `PackDemo`/`LiveDemoController` 的所有权与释放）。
- **未读（不在本模块 37 文件）**：`App/Library/Storage/*` 只读了与本模块数据契约相关的 `PlayerProfileStore{,.Coins,.Achievements,.Medals,.Backup,.Deletion,.Dan}.cs`、`AchievementClaims/Goals/Index`、`ShopAvatars`；`LibraryTheme/HomeTheme/LibraryShapes/MedalEmblemArt/SpecialPlateArt.*` 只按需查了被本模块调用的分派与签名。
- **测试**：`AchievementPageTests`、`ShopPageTests` 全读（作为契约证据）；`UiThemeTests` 未逐行读，只据 `ShopPageTests` 的主题用例与代码交叉验证。
- **剩余风险**：
  1. 本报告没有 P0/P1，但**没有实际运行**：金币/合并的异常路径（发现 1、3）要真机 IO 故障才能证实；建议安排一次“只读 settings 文件”的破坏性测试。
  2. 主题应用的整页重建链（`HomeScreen.RebuildInNewTheme` → 销毁并重建 HomeScreen）我按调用读过，但它的时序（`yield return null` 后旧对象仍在、新对象先 `ShowShopImmediately`）属于 Home 模块，未做深入验证；如果那里有重入，发现 6 的表现会更糟。
  3. 成就/段位奖牌的**特殊牌面**（`SpecialPlateArt` 各系列）我只核对到 `HasDisc` 与 id 分派，绘制正确性未审（属于视觉审查员的领域）。
