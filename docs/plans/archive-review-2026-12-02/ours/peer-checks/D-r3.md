# 模块 D 交叉复核（D-R3）

- 对象：`E:\Projects\OpenSekai\.review\peer\D.md`（对方报告模块 D 条目，外部数据）。
- 基线：HEAD 源码（`af6b4f73`）。只读静态核对，未运行 Unity、未改动仓库。peer 文中的定位一律回到源码核对了实际行号。
- 判定口径：「已覆盖」= 我方 [D-r3.md](../findings/D-r3.md) 已有同一条发现（给标题）；「未覆盖」= 我方未报，需重新复核（结论取 确认 / 部分确认 / 证伪 / 无法静态确认）。
- peer 文件共 8 条：带编号的 I2、I3、I4、I5（已撤回），以及 4 条无编号短条目，本表记为 N1–N4。

## 汇总

| peer id | 判定 | 对应条目 / 复核结论 |
|---|---|---|
| I2 | 已覆盖 | 【P2】历史日志含一个被截断的多字节字符时，严格 UTF-8 解码抛 `DecoderFallbackException`，导出/清空/删除单条记录永久失败且无提示（我方 #5；仅覆盖其「解码异常」分支，见备注） |
| I3 | 未覆盖 | **确认**（链路完整：`RankingHistory.Submit:124` 的 `_ = Achievements` → dan/成就解码异常 → `:136` 只捕 IO → `PreExit:731` 已置 `Finish` 后抛出 → 无结果、无退出，之后每局复现） |
| I4 | 未覆盖 | **确认**（`ActivateHistory` 先换指针、同一次调用里立刻删旧代，`AtomicFile` 无 `fsync`/无目录 fsync；断电后可「静默丢整份历史」或指针指向缺 `PlayHistory.jsonl` 的目录而 `ActivePlayerDirectory` 直接抛异常、无恢复出口） |
| I5 | 未覆盖 | **证伪（作为问题）**（peer 已自行撤回；`Reconcile` 的撤销行为由 `PlayerProfileStoreTests` 明确断言为有意设计） |
| N1 | 未覆盖 | **确认**（`BeginAttempt()` 在 `StartSong` 之前写盘：每次开课、首曲失败/取消、结果页「再次挑战」都会多一条 0 首 Interrupted 记录，`DanCopy.Status` 计入「挑战 N 次」，最近挑战显示「完成 0 / N 首后中断」） |
| N2 | 未覆盖 | **部分确认**（换曲确实没有任何遮罩、也没有放弃入口；但「没法放弃」只在换曲那一瞬与「休息关闭 + 禁止暂停」组合下成立，允许暂停时歌曲内仍可退出/重试） |
| N3 | 未覆盖 | **确认**（`ConfirmImport` 先 `ActivateHistory` 再 `ReadCoins()`；后者写盘失败抛 IOException 后被 `ProfileScreen.cs:832` 的 catch 当成「Nothing switched」，提示与事实相反，且预览已被 forget，重试只会再报「本机档案有变化」） |
| N4 | 未覆盖 | **确认**（`DanEditorPanel.PickLibrarySong` → `DanLibrarySong.ReferenceFor` → `AudioHashOf` 在主线程对整首音频做 SHA-256；仅 Sonolus 直链曲包走早退，本机导入的曲包都命中） |

计数：覆盖 1 条；未覆盖 7 条（确认 5 / 部分确认 1 / 证伪 1 / 无法静态确认 0）；我方独有 8 条。

---

## 一、已覆盖

### I2 —— 坏行让导出永久失败、清空做不了

对应我方条目：**【P2】历史日志含一个被截断的多字节字符时，严格 UTF-8 解码抛 `DecoderFallbackException`，导出/清空/删除单条记录永久失败且无提示**（`.review/findings/D-r3.md` 第 5 条）。

**备注（不是新的独立问题，但请合并时注意）**：我方条目只覆盖了「非法 UTF-8 字节」这一分支。peer 的 I2 还覆盖「半行 JSON 被 `ReadHistoryRow` 拒绝」的分支（`ProfileBackupArchive.cs:47` → `InvalidDataException`），这个分支是**本仓库有意为之**且被测试锁定：`PlayerProfileStoreTests.UnrestorableJournalCannotReplaceAGoodBackupOrAuthorizeClearing`（`Assets/Tests/EditMode/Packages/PlayerProfileStoreTests.cs:303-331`）明确断言 `ExportBackup` 抛 `InvalidDataException`、备份文件字节不变、`DeleteAllHistory` 继续被拒。因此 peer 的建议「导出时跳过无法解析的行」会与既有设计/测试相反；真正缺的是**显式的修复出口**（例如“导出可读部分 + 报告跳过条数 + 清除标记”这条单独授权的路径）。合并时建议把两条合为一条，保留「坏行没有修复入口」这个结论，但不要采纳“静默跳过”。

---

## 二、未覆盖条目逐条复核

### I3 —— `dan.json` / `achievements.json` 解析失败后每局都写不进历史、结算卡死

**结论：确认。** 链路与 peer 描述一致，且后果比“写不进历史”更重：整局 live 软锁。

- **位置 / 证据**
  - `Assets/Game/Runtime/OpenSekai/App/Library/Storage/RankingHistory.cs:124`、`:136`、`:34`
    ```csharp
    _ = Achievements;                       // :124 写入前先构建成就索引
    ...
    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)   // :136
    // :34 Achievements => _achievements ??= AchievementIndex.Build(_timeline, DanSource?.Invoke(), ClaimsSource?.Invoke()?.RetryEvents);
    ```
  - `Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Dan.cs:110`（`DanArchive.Decode` 会抛 `JsonException`/`InvalidDataException`）、`PlayerProfileStore.Achievements.cs:17-18`（`AchievementClaims.Decode` 把 `JsonException` 包成 `InvalidDataException`）
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.cs:731`、`:745`、`:749`、`:760`
    ```csharp
    state = LiveControllerState.Finish;     // :731 先置 Finish
    ...
    FinishAttempt(kind);                    // :745 这里抛
    ...
    PlayResultHandoff.Publish(...);          // :749 不再执行
    SetFinish(delay, waitTime, ...);        // :760 不再执行（结果动画/退出协程都不会启动）
    ```
  - `SoloLiveController.cs:711-714`：`if (state == LiveControllerState.Finish) return;` —— 之后任何 `CallPreExit()`（包括暂停菜单退出）都直接返回。
- **触发**：`dan.json` / `achievements.json` 被截断、写空或内容通不过 `DanArchive.Decode` / `AchievementClaims.Decode` 的严格校验（`AtomicFile` 不 fsync，断电可产生）。`RankingHistory.Submit` 的 catch 过滤器不含 `JsonException`/`InvalidDataException`，`CustomMusicScorePlayHistoryStorage.Finish`、`CustomScorePlayHistoryRecorder`、`FinishAttempt`、`PreExit` 都没有兜底。
- **后果**：`state` 已是 `Finish`、结果未发布、`SetFinish` 未执行，玩家停在打完的谱面上，返回键/暂停退出都被 `:711` 挡掉——坏档之后每一局都会这样，只能杀进程。严重度实为 P1（而 peer 标 D 1/3）。
- **建议**：同 peer；另外强烈建议在 `PreExit` 里把 `FinishAttempt` + publish + `SetFinish` 包一层，异常时仍发布一个 `LoadError`/未记录结果并走 `RequestScene(Library)`，保证不软锁。

### I4 —— 删记录/导入时新一代没落盘就删了旧一代

**结论：确认**（代码顺序与 peer 描述一致；「丢历史」需要断电/内核崩溃这类文件系统级丢失，不是应用崩溃）。

- **位置 / 证据**
  - `Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Deletion.cs:111-124`
    ```csharp
    AtomicFile.WriteAllText(Path.Combine(Archives, "active"), id);   // 先换指针
    _directory = next;
    ...
    if (previous != _root) DiscardDirectory(previous);               // 同一次调用里立刻删旧代
    ```
  - `Assets/Game/Runtime/OpenSekai.Game/Shared/Settings/AtomicFile.cs:14-42`：`File.WriteAllText(tempPath)` → `File.Replace/Move`，**没有 `FileStream.Flush(true)`，也没有对父目录 fsync**（文件 21-33 行）。
  - `Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Backup.cs:184`（导入确认同样走 `ActivateHistory`）；阶段文件由 `Prepare` 的 `File.WriteAllText` 写出并被 `IndexHistory` 读回，但读回不等于落盘。
  - `Assets/Game/Runtime/OpenSekai.Game/Shared/Packages/SongPackageStorage.cs:25-36`：指针目录缺 `PlayHistory.jsonl` 时直接 `throw new InvalidDataException("Active player archive is missing.")`，且**没有任何代码会重置坏指针**——若断电后目录项没保住，`PlayerProfileStore` 构造即抛，整个档案（含头像/金币/段位）从此读不出来，只能清应用数据。
- **触发**：`ConfirmImport` / `DeleteHistory` / `DeleteAllHistory` 成功后数秒内断电、内核崩溃或强制断电；ext4/f2fs 的延迟分配 + rename 早于数据落盘时。
- **后果**：① 新 `PlayHistory.jsonl` 内容为空/部分，旧代已删 → 静默丢全部历史；② 指针指向缺文件的目录 → 档案不可读且应用内无恢复入口（比 peer 写的“读不出来”更糟，因为连 `Local` 都建不起来）。
- **建议**：同 peer；另外 `SongPackageStorage.ActivePlayerDirectory` 应在异常时回退到上一个仍可读的 generation，而不是把整个 store 打死。

### I5（撤回）—— 删除游玩记录会撤销已兑换的商品

**结论：证伪（作为问题）。** peer 已自行撤回，我核对确认这是有意行为且被测试锁定。

- **位置 / 证据**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:160-180`（`Reconcile` 用收入重算余额，不足时从新到旧撤销兑换）；`Assets/Tests/EditMode/Packages/PlayerProfileStoreTests.cs:76-78`
  ```csharp
  _target.DeleteHistory(_target.ReadHistory(0, 1).Records.Single());
  Assert.That(_target.ReadCoins(), Is.EqualTo(30));
  Assert.That(_target.ReadPurchases(), Is.Empty);
  ```
- **触发**：删除一条带来金币的记录使收入 < 已消费。
- **结论**：把“删除记录 → 余额回退 → 撤销兑换”当成 bug 与既有测试相反；保持撤回即可，不需要再提。

### N1 —— 首曲开局失败/取消（含结果页再次挑战）留下 0 首「中断」记录并计入挑战次数

**结论：确认。**

- **位置 / 证据**
  - `Assets/Game/Runtime/OpenSekai/App/Playback/DanChallengeService.cs:111-113`、`:137-139`
    ```csharp
    BeginAttempt();                                   // :111 先把 attempt 写进 dan.json
    var result = await StartSong(SceneManager.Scene.Library, preparationToken);
    if (!result.Started) EndOperation(result.Message, result.Status == PlayStartStatus.Cancelled);   // :113 attempt 仍留着
    ...
    Attempt = DanAttempt.Begin(Definition);           // :137 0 首、Interrupted
    Profile.SaveDanAttempt(Definition, Attempt);      // :138
    ```
  - `Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanView.cs:145`、`:386`（`挑战次数` 取 `record.Attempts.Count`）；`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCopy.cs:298`、`:318-319`
    ```csharp
    return "最远完成 " + record.FurthestCleared + " / " + count + " 首  ·  挑战 " + record.Attempts.Count + " 次";
    ... ? "完成 " + Cleared(attempt) + " / " + count + " 首后中断"
    ```
- **触发**：点「开始挑战」后准备/首曲开局失败或取消；以及在段位结算页点「再次挑战」（`DanScreen.StartChallenge` → 新 `StartAsync` → `BeginAttempt`）；含首曲在 live 内被中途退出。
- **后果**：`dan.json` 里累积 0 首 Interrupted 记录，`挑战次数` 与最近挑战列表出现「完成 0 / N 首后中断」；记录只增不减（`DeleteDanDefinition` 才会清）。
- **建议**：不要在 `StartAsync` 成功前落盘 attempt（或在 `EndOperation` 里当 `Songs.Count == 0` 且结果为失败/取消时删除该条），并把 0 首记录排除在 `挑战次数` 之外。

### N2 —— 关闭曲间休息的段位，换曲期间没有遮罩、也没法放弃

**结论：部分确认。**

- **位置 / 证据**
  - `Assets/Game/Runtime/OpenSekai/App/Playback/DanChallengeService.cs:202`：`if (Definition.RestEnabled && Definition.RestSeconds > 0) await RestBetweenSongs(token);` → 关闭休息时直接 `StartSong(Core)`，`DanCourseOverlay` 收不到 `BetweenSongs`，`_restShown` 始终 false。
  - `Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCourseOverlay.cs:151-202`：只有 `BetweenSongs` 分支 `BindRest`+`ShowRest` 并给出「放弃挑战」；`StartingSong` 分支只在 `previous == Playing && SongNumber == 1`（重开首曲）时创建一个 `LibraryLoadingOverlay`，第 2 首及以后什么都不显示。
  - `DanCourseOverlay.cs:223-225`：`Update` 在 `!_restShown` 时直接返回（连返回键都不处理）。
  - `Assets/Game/Runtime/OpenSekai.Game/Screens/SceneManager.cs:96-126`：Core → Core 不经过 `TransitionBlank`，`ResolveLoadScene` 直接返回 Core，因此也没有全局遮罩。
- **部分确认的理由**：「换曲期间没有遮罩」成立（场景直切，overlay 不画东西）；「没法放弃」只在换曲那一两秒成立——若该段位 `AllowPause = true`（`DanDefinition.cs:68`，默认 true），歌曲内暂停卡仍提供「重试 / 退出」（`SoloLiveController.cs:528-535`、`:435`），退出会把课程结束回曲库。只有「休息关闭 + 禁止暂停」的组合才完全没有放弃入口，而这组合在编辑器里可以独立勾选（`DanEditorPanel.cs:133` 的 `AllowPause` 与 `RestEnabled` 两个开关）。
- **建议**：休息关闭时也在 `StartingSong` 阶段给一个轻量遮罩（与首曲重开同一条路径），并把「放弃挑战」挂到暂停卡/遮罩上，避免依赖暂停开关。

### N3 —— 确认导入后换代已生效，金币对账抛 IO 却提示「本机档案保持原样，可以再试一次」

**结论：确认。**

- **位置 / 证据**
  - `Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Backup.cs:183-187`
    ```csharp
    History.TransferPendingTo(_preparedHistory);
    ActivateHistory(previewId, _preparedHistory, _preparedSummaries);   // :184 指针与 _directory 已切换
    ForgetPreview();
    ReadCoins();                                                       // :186 这里可能抛 IOException（写 spending/profile/设置）
    ```
  - `PlayerProfileStore.Coins.cs:166-177`（`Reconcile` 命中时 `AtomicFile.WriteAllText` 写盘）、`:187-201`（`ResetUnownedGoods` 保存失败时显式 `throw new IOException`）
  - `Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:832-839`
    ```csharp
    catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
    {
        // Nothing switched; the same preview can be confirmed again.
        ...
        ShowToast("合并没有写入，本机档案保持原样，可以再试一次");
    }
    ```
- **触发**：确认导入 → `ReadCoins` 需要撤销未获付款的商品/写回 spending 或 profile → 磁盘满、只读、设置文件写失败等。
- **后果**：换代其实已经生效（`_directory` 已指向新档案），提示却说“保持原样、可以再试一次”；`ForgetPreview()` 已执行，再点确认只会命中 `InvalidOperationException` 分支，提示“本机档案在预览之后有变化，请重新选择备份”。玩家被告知两条互相矛盾且都不真实的信息。
- **建议**：把 `ReadCoins()` 移到 `ActivateHistory` 之前（或包在 try 里只降级提示），并在 catch 里区分“切换前失败”和“切换后失败”。

### N4 —— 段位编辑器从曲库选一首没算过哈希的歌，会在主线程对整首音频做 SHA-256

**结论：确认。**

- **位置 / 证据**
  - `Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanEditorPanel.cs:525-527`
    ```csharp
    try { reference = DanLibrarySong.ReferenceFor(item); }
    catch (Exception exception) when (exception is System.IO.IOException or System.IO.InvalidDataException
        or UnauthorizedAccessException or FormatException) { reference = null; }
    ```
  - `Assets/Game/Runtime/OpenSekai/App/Playback/DanLibrarySong.cs:49-61`、`:75-96`
    ```csharp
    if (source?.SonolusLevelUrl != null && ... installed ...) return source.SonolusLevelUrl;   // Sonolus 直链早退
    string audioHash = AudioHashOf(item.Entry.AudioPath);                                      // 否则整首 SHA-256
    ```
  - 缓存只有按 `(path, length, mtime)` 的记忆（`:92-95`），而预热（`DanScreen.cs:148-162` → `WarmAudioHashes`）只覆盖**已保存段位**引用到的曲目。
- **触发**：在段位编辑器点「从曲库添加」选一首不属于任何已保存段位的本机导入曲包（新导入的、或本次启动后尚未被任何页面哈希过的）。
- **后果**：点击那一帧在主线程做一次完整文件 SHA-256（代码注释自己写“over ten milliseconds on a mid-range phone”，音频越大越久），玩家感知为点击无响应。Sonolus 直链曲包不受影响。
- **建议**：把 `ReferenceFor` 的哈希放到后台（选中后先插入占位行、算完再回填），或复用 `DanLibrarySong.WarmAudioHashes` 在曲库页准备阶段覆盖全部候选曲目。

---

## 三、我方独有发现（peer/D.md 未覆盖，交给对方复核）

以下均出自 `.review/findings/D-r3.md`，级别为原报告级别。除第 5 条外都与 peer 条目无对应关系。

| # | 级别 | 标题 | 位置 |
|---|---|---|---|
| 1 | P2 | 段位开局为每首歌全量复制曲包并在主线程完整解码音频，全部做完才开第一首 | `App/Playback/DanSongPreparation.cs:84`（+ `PackageAudio.cs:130`、`DanChallengeService.cs:104`） |
| 2 | P2 | 结算页首次打开是整页同步构建（含 CPU 生成阴影纹理），未像段位结算页那样分帧 | `App/UI/Result/ResultPage.cs:85`（+ `ResultPage.Build.cs:104`、`UI/LibraryView.cs:346`） |
| 3 | P2 | 成就索引首次构建是「历史条数 × 约 154 个目标」的主线程全量重算；`Preload` 再算一遍却帮不到主 store | `App/Library/Storage/RankingHistory.cs:34`（+ `AchievementIndex.cs:85/126`、`PlayerProfileStore.cs:127`） |
| 4 | P2 | `RankingHistory.Preload` 的“读前加速”在主线程 `GetAwaiter().GetResult()` 上阻塞等待，大历史时首屏照样卡 | `App/Library/Storage/RankingHistory.cs:196` |
| 5 | P2 | 历史日志含被截断的多字节字符时严格 UTF-8 解码抛 `DecoderFallbackException`，导出/清空/删除永久失败且无提示 | `App/Library/Storage/ProfileBackupArchive.cs:25`（+ `PlayerProfileStore.Deletion.cs:48`、`UI/Profile/ProfileScreen.cs:485`）——**注：与 peer I2 重叠，合并时以 I2 为主体** |
| 6 | P3 | `RankingCrests` 的 crest 纹理缓存无上限、跨页面永不释放；260 尺寸徽章单 tier 最多约 3.4 MB | `App/UI/Result/RankingCrests.cs:21`、`:143` |
| 7 | P3 | 测试经 `Ranking` 静态槽恢复 `null` 会实例化 `PlayerProfileStore.Local`；`PreviewMatchesProductionRules` 的结果依赖开发者本机 `debug-profile.json` | `Assets/Tests/EditMode/Packages/RankingHistoryTests.cs:24`、`:224`（+ `CustomMusicScorePlayHistoryStorage.cs:54`、`ResultPageTests.cs:42`） |
| 8 | P3 | 段位休息页每次进入时对全部曲目重新 `Resolve`（含 `LoadItems` 扫描与 manifest 读盘） | `App/UI/Dan/DanCourseOverlay.cs:156`（+ `DanCopy.cs:87`） |
| 9 | P3 | 休息页倒计时每帧新建字符串并写 TMP 文本（休息最长 50 s） | `App/UI/Dan/DanCourseOverlay.cs:223`、`:403` |

（编号沿用我方报告：1–9，其中 5 号与 peer I2 重叠，故“独有”实际为 8 条。）

## 四、限制

- I4 的“断电后文件是否真的不落盘”依赖 Android 文件系统与设备行为，静态只能确认**代码顺序**（无 fsync、换指针后立刻删旧代）与**后果的代码级放大**（`ActivePlayerDirectory` 缺文件即抛、无恢复出口）；要坐实丢档需要断电注入实验。
- N2 的“没法放弃”结论依赖暂停卡在实际构建里确实提供退出（`LivePauseMenus` / `SoloLiveController.cs:435`），我核对到的是库内暂停卡这条路径；若某分辨率/流程下暂停卡不出现，N2 的范围会扩大。
- N4 的“10+ ms”来自 `DanLibrarySong.cs:71-74` 的注释，未实测；Sonolus 直链曲包不触发。
