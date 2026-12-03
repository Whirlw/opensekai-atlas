# 模块 D 交叉复核（D-R2 对 peer/D.md）

基线：`c8a4891b..af6b4f73`（HEAD）。只做静态核对，对照 `.review/peer/D.md` 与 `.review/findings/D-r2.md`。
peer/D.md 共 8 条：编号条目 4 条（I2、I3、I4、I5）+ 尾部无编号条目 4 条（下文记作 N1–N4）。

统计：**已覆盖 1 条（I2）**；**未覆盖 7 条**（I3、I4、I5、N1、N2、N3、N4），复核结论：**确认 5 / 部分确认 1 / 证伪 1 / 无法静态确认 0**。
**我方独有 7 条**（见第三节）。

## 一、判定表

| peer id | 判定 | 对应条目 / 复核结论 |
| --- | --- | --- |
| I2 坏行让导出与清空永久失败 | 已覆盖 | 我方 #1《[P2] 日志出现一条损坏行后，备份导出永久失败，连带「删除全部历史」永久不可用》 |
| I3 `dan.json`/`achievements.json` 解析失败后每局都写不进历史、结算卡住 | 未覆盖 | **确认**（`RankingHistory.cs:124` 的 `_ = Achievements;` 在只捕 IO 的 try 内；`PreExit` 先把 `state` 置 Finish 再调 `FinishAttempt`，异常后无任何退出路径） |
| I4 新一代未落盘就删旧一代 | 未覆盖 | **部分确认**（切指针→删旧目录的顺序确认，`AtomicFile` 无 fsync 确认；断电后是否真丢数据无法静态证明；但指针指向缺 `PlayHistory.jsonl` 的目录后**无恢复路径**可静态确认） |
| I5 删除记录会撤销已兑换商品（已撤回） | 未覆盖 | **证伪**（peer 已自行撤回；`Reconcile`/`ResetUnownedGoods` 的注释与实现都表明这是有意的对账，不是缺陷） |
| N1 首曲开局失败/取消留下 0 首中断记录并计入挑战次数 | 未覆盖 | **确认**（`BeginAttempt` 在准备完成之后、首曲真正启动之前落盘；但「准备阶段失败/取消」发生在 `BeginAttempt` 之前，**不会**留记录——比 peer 的描述窄） |
| N2 关闭曲间休息后换曲无遮罩、无法放弃 | 未覆盖 | **确认**（休息遮罩与放弃按钮都绑定 `DanPhase.BetweenSongs`；关闭休息时不进该阶段，且 `DanCourseOverlay.Update` 在 `!_restShown` 时直接 return，硬件返回键也不处理） |
| N3 确认导入已换代后金币对账抛 IO，界面却说「档案保持原样」 | 未覆盖 | **确认**（`ConfirmImport` 先 `ActivateHistory` 再 `ReadCoins()`；`ProfileScreen` 把 IOException 一律当成「没写入」） |
| N4 段位编辑器选未算过哈希的歌时主线程 SHA-256 整首音频 | 未覆盖 | **确认**（`DanEditorPanel.PickLibrarySong` 主线程调 `ReferenceFor`→`AudioHashOf`→`SongPackageHash.Compute`；预热只覆盖已保存段位引用的曲目） |

## 二、未覆盖条目逐条复核

### I3 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/RankingHistory.cs:34`、`:124`、`:136`；`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Dan.cs:103-110`；`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Achievements.cs:16-18`；`Assets/Game/Runtime/OpenSekai/App/Library/CustomScorePlayHistoryRecorder.cs:24-25`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.cs:731`、`:745`、`:770-775`
- **证据**：
  ```csharp
  // RankingHistory.cs:34 —— 第一次取值就会解码 dan.json 与 achievements.json
  private AchievementIndex Achievements => _achievements ??= AchievementIndex.Build(_timeline, DanSource?.Invoke(), ClaimsSource?.Invoke()?.RetryEvents);

  // RankingHistory.cs:123-136
  // Load existing progress before the write; a failed append cannot award anything.
  _ = Achievements;
  ...
  catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)   // JsonException / InvalidDataException / FormatException 不被捕获
  ```
  ```csharp
  // SoloLiveController.cs:729-745 —— state 先置 Finish，再写历史
  var kind = ...;
  state = LiveControllerState.Finish;
  HideSkip();
  ...
  FinishAttempt(kind);              // → PlayHistory.Finish → RankingHistory.Submit → 抛
  ```
  ```csharp
  // SoloLiveController.cs:711-714 —— 之后任何一次 PreExit 都早退
  if (state == LiveControllerState.Finish) { return; }
  ```
  `PreExit` 外层没有 try/catch；`OnFinished`→`CallPreExit`→`PreExit`（`BaseLiveController.cs:699-706`）同样没有；`SoloLiveController.OnBackKey`（`BaseLiveController.cs:671-681`）只在 `Playing`/`Pause` 状态做事，`Finish` 状态下返回键无效。
- **触发**：`dan.json` 或 `achievements.json` 在启动时已损坏（`AtomicFile` 不 fsync，断电/写空；或内容过不了 `DanArchive.Decode`/`AchievementClaims.Decode` 的严格校验），然后正常手动打完一局（非段位、非练习）。`Submit` 在 `_ = Achievements` 处抛 `InvalidDataException`/`FormatException`/`ArgumentException`，穿过 `Finish`、`FinishAttempt`、`PreExit`；结果不发布、`state` 已是 `Finish`，之后每一局重复。
- **与 peer 的差别**：peer 说「异常沿 `FinishAttempt` 抛进 `PreExit`，这时状态已经是 `Finish`」——与源码一致。补充：损坏状态会在**本次会话内持续**（`_achievements` 缓存为 null，异常不被记忆），且个人信息页只是显示错误、不会清理坏文件，所以重启后依旧。
- **建议**：解码失败时把坏文件改名归档并按空档案继续（并在 UI 上提示「段位/成就档案已损坏，已重置」），`PreExit` 外层加兜底保证至少能回曲库。
- **需实测**：是——把 `dan.json` 截断后打一局普通谱面。

### I4 —— 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Deletion.cs:111-139`；`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Backup.cs:129-142`、`:184`；`Assets/Game/Runtime/OpenSekai.Game/Shared/Settings/AtomicFile.cs:14-42`；`Assets/Game/Runtime/OpenSekai.Game/Shared/Packages/SongPackageStorage.cs:25-35`
- **证据**：
  ```csharp
  // PlayerProfileStore.Deletion.cs:115-124 —— 先切指针，再删旧一代；新目录文件是刚才 File.WriteAllText 写的，没有 fsync
  AtomicFile.WriteAllText(Path.Combine(Archives, "active"), id);
  _directory = next;
  ...
  if (previous != _root) DiscardDirectory(previous);
  ```
  ```csharp
  // SongPackageStorage.cs:32-34 —— 指针指向的目录若缺日志，直接抛
  string directory = Path.Combine(root, "PlayerArchives", generation);
  if (!File.Exists(Path.Combine(directory, PLAY_HISTORY_FILE_NAME)))
      throw new InvalidDataException("Active player archive is missing.");
  ```
- **触发**：删除/导入“完成”后几秒内断电或内核崩溃。指针（`Archives/active`，经 `AtomicFile` 的 rename）可能已持久化，而 stage 目录里的 `PlayHistory.jsonl` 数据块还在页缓存里。
- **确认了什么**：①`ActivateHistory` 的顺序确实是「写指针 → 换目录 → 立即删旧一代」，中间没有任何 flush/fsync；②`AtomicFile.cs` 只在 `File.Replace`/`File.Move` 前后删临时文件，从不 fsync；③一旦指针指向缺日志的目录，`ActivePlayerDirectory` 抛 `InvalidDataException`，`PlayerProfileStore` 构造函数（`PlayerProfileStore.cs:103`）随之抛，全仓**没有任何代码会清除或回退这个指针**——每次访问都抛，玩家只能清数据。
- **未能静态确认的**：ext4/f2fs 的写序在断电场景下是否真的会让「rename 已持久化、目标文件内容未持久化」发生（需要真机断电实验或内核语义论证）。
- **建议**：与 peer 一致——stage 文件 flush/fsync 后再写指针；旧一代保留到下次启动确认新一代可读再删。
- **需实测**：是（真机断电/强杀时机）。

### I5 —— 证伪（peer 已撤回；我方也判定为有意设计）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:75-87`、`:186-201`
- **证据**：
  ```csharp
  // Coins.cs:75-87 —— 负余额时从最新到最旧撤销兑换，返回可能变小的 spending 集合
  internal CoinSpending Reconcile(long income, out long balance)
  {
      balance = income - Total;
      if (balance >= 0) return this;
      ...
  ```
  ```csharp
  /// Puts the default stage and the default theme back where the one in use is no longer paid for.
  private void ResetUnownedGoods(CoinSpending spending)
  ```
  余额 = 游戏收入 − 支出，收入由历史派生；撤销兑换并重置未付费外观是对账的既定语义，代码注释与 `ProfileScreen` 的调用位置都表明这是有意为之。
- **触发**：删除一条贡献金币的历史使余额为负。行为是设计本身，不是缺陷；peer 的 2026-12-02 结论与之一致。
- **备注**：这条与我方 #7 共享 `Coins.cs:163-180`，但问题不同（我方说的是「读路径写盘 + 写序可让档案永久读不出来」），不要当成重复。

### N1 —— 确认（比 peer 描述更窄）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Playback/DanChallengeService.cs:104-113`、`:134-142`；`Assets/Game/Runtime/OpenSekai/App/Library/Storage/DanHistory.cs:95-120`；`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanView.cs:386`
- **证据**：
  ```csharp
  // DanChallengeService.cs:110-113 —— 准备全部完成后先落一条 0 首记录，再启动第一首
  preparationToken.ThrowIfCancellationRequested();
  BeginAttempt();                                   // SaveDanAttempt(definition, Attempt)（0 首，Outcome=Interrupted）
  var result = await StartSong(SceneManager.Scene.Library, preparationToken);
  if (!result.Started) EndOperation(result.Message, result.Status == PlayStartStatus.Cancelled);
  ```
  ```csharp
  // DanHistory.cs:97-98 —— 0 首的 Interrupted 记录能通过校验
  if (!Guid.TryParseExact(Id, "N", out _) || StartedUtc == default || DefinitionId != definition.Id ||
      Songs.Count > definition.Songs.Count) throw new InvalidDataException(...);
  ```
  `DanView.cs:386` 用 `record.Attempts.Count` 作为「挑战次数」，所以这条记录会 +1，并在「最近挑战」里显示成 `完成 0 / N 首后中断`（`DanCopy.Attempt` 的 default 分支）。
- **触发**：所有曲目准备成功 → `BeginAttempt` 落盘 → 第一首 `PlayService.StartAsync` 返回失败（如音乐文件读不出）或在这段时间内被取消（`CancelStart`）。**注意**：准备阶段（下载/校验/复制曲包）失败或取消发生在 `BeginAttempt` 之前，**不会**留下记录，与 peer 的措辞略有出入。
- **影响**：段位的「挑战次数」与「最近挑战」被从未开始的局污染；可删段位才能清掉。
- **建议**：`BeginAttempt` 推迟到首曲 `StartAsync` 成功之后（或失败/取消时删掉这条空记录）。
- **需实测**：否（构造一次首曲启动失败即可，或把第一首的曲包音频删掉）。

### N2 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Playback/DanChallengeService.cs:191-208`；`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCourseOverlay.cs:153-169`、`:183`、`:225`、`:263-266`
- **证据**：
  ```csharp
  // DanChallengeService.cs:199-208 —— 只有开启休息才进 BetweenSongs，否则直接 StartingSong
  else
  {
      SongNumber++;
      if (Definition.RestEnabled && Definition.RestSeconds > 0) await RestBetweenSongs(token);
  }
  var result = await StartSong(SceneManager.Scene.Core, token);
  ```
  ```csharp
  // DanCourseOverlay.cs:225 —— 遮罩没显示时，返回键与放弃入口的逻辑整段不跑
  private void Update()
  {
      if (_preview || !_restShown) return;
  ```
  ```csharp
  // DanCourseOverlay.cs:263-266 —— 放弃按钮也只在休息阶段生效
  private void OnQuitClicked()
  {
      if (_service == null || _service.Phase != DanPhase.BetweenSongs) return;
  ```
  遮罩只在 `case DanPhase.BetweenSongs:` 里 `ShowRest(true)`（`:153-169`）；`StartingSong` 分支只在 `_restShown` 为真时才 `SetLoading`（`:183`）。
- **触发**：`restEnabled=false`（或 `restSeconds=0`）的段位，打完第 k 首进入第 k+1 首的加载窗口。此时没有遮罩、没有「放弃挑战」按钮，`DanCourseOverlay.Update` 直接 return，硬件返回键不会被它消费；旧 Core 已被替换，新场景加载期间玩家没有任何操作入口。
- **影响**：加载卡住（网络/音频注册慢）时无法放弃，只能杀进程；杀进程会留下 Interrupted 记录（本身是设计），但玩家没有主动退出的手段。
- **建议**：把「正在载入第 N 首」的遮罩与放弃入口也用于 `StartingSong`，与是否开启休息解耦。
- **需实测**：是——关闭休息的段位，在换曲窗口按返回键。

### N3 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Backup.cs:183-187`；`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:166-177`、`:186-201`；`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:832-840`
- **证据**：
  ```csharp
  // PlayerProfileStore.Backup.cs:183-187 —— 换代已经生效，随后才做金币对账
  History.TransferPendingTo(_preparedHistory);
  ActivateHistory(previewId, _preparedHistory, _preparedSummaries);
  ForgetPreview();
  ReadCoins();                 // 可能抛 IOException（ResetUnownedGoods / AtomicFile）
  ```
  ```csharp
  // ProfileScreen.cs:832-840 —— 一律当成「没写入」
  catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
  {
      // Nothing switched; the same preview can be confirmed again.
      _import.SetWorking(false);
      ShowToast("合并没有写入，本机档案保持原样，可以再试一次");
  ```
  `ReadCoins` 在负余额分支里会 `RequireIdle()` → 改 profile → `ResetUnownedGoods`（保存设置失败即 `throw new IOException("无法保存默认背景和主题。")`）→ 写 spending。
- **触发**：导入的备份里支出大于收入（合并后余额为负），且设置写盘失败（磁盘满/只读）；或 `ReadCoins` 里任意 `AtomicFile.WriteAllText` 抛 IO。此时 `ActivateHistory` 已经完成，旧目录已被删除，`_preview` 已被 `ForgetPreview` 清空，但界面提示「保持原样，可以再试一次」；再点一次「确认合并」只会得到 `InvalidOperationException`（未知 preview），走 stale 分支。
- **影响**：档案其实已经换代（且可能停在半对账状态：profile 已重置、spending 未写），提示语与事实相反，玩家会以为可以重试。
- **建议**：把 `ReadCoins()` 移出「提交」事务，或让 UI 区分「已换代、对账失败」；`ReadCoins` 的写序问题见我方 #7。
- **需实测**：是（可用注入的 settings store 制造保存失败）。

### N4 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanEditorPanel.cs:524-537`；`Assets/Game/Runtime/OpenSekai/App/Playback/DanLibrarySong.cs:47-61`、`:70-96`；预热范围 `Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanScreen.cs:148-155`
- **证据**：
  ```csharp
  // DanEditorPanel.cs:524-537 —— UI 点击回调里同步取引用
  private void PickLibrarySong(SongPackageItem item)
  {
      string reference;
      try { reference = DanLibrarySong.ReferenceFor(item); }
  ```
  ```csharp
  // DanLibrarySong.cs:47-61 → :93-96
  internal static string ReferenceFor(SongPackageItem item)
  {
      ...
      string audioHash = AudioHashOf(item.Entry.AudioPath);
  ...
      string hash = SongPackageHash.Compute(path);        // 整份文件 SHA-256
  ```
  ```csharp
  // DanLibrarySong.cs:70-73 —— 作者自己标注的代价
  /// Hashing a song takes over ten milliseconds on a mid-range phone,
  /// and a course page asks for every one of its songs each time it opens.
  ```
  预热只覆盖「已保存段位引用到的曲目」：`DanScreen.WarmSongLookups()` 遍历 `Store.ReadDanDefinitions()` 的 `definition.Songs`；`DanLibraryPicker` 列曲库时只读 manifest，不做哈希。
- **触发**：段位编辑器 → 「从曲库添加」→ 选一首从未被任何段位引用过的谱面（或音频被替换后 size/mtime 变化，缓存失效）。命中 `AudioHashOf` 的缓存未命中分支，在主线程对整首音频（数 MB）做 SHA-256。
- **影响**：单次点击卡顿数十到数百毫秒（10 ms 是低端机下限，长曲/无损音频更久），且会连续点选多首时累加。
- **建议**：选中时先落一个占位，哈希放到 `Task.Run`/`UniTask` 里，完成后回填；或对整库做一次后台预热。
- **需实测**：是——真机选一首长曲，观察点击到列表刷新的帧间隔。

## 三、我方独有（peer/D.md 未覆盖，交给对方复核）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 失败/中途退出的记录被游玩摘要整体丢弃：首页「次游玩」与「上次游玩」不再更新 | `App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:145`；消费方 `App/UI/Home/HomeScreen.cs:1640-1651`、`App/UI/LibraryDetailPanel.cs:544` |
| 2 | P2 | 段位最后一首保存失败时整局通过被静默丢弃，且理由文案说「后续曲目没能开始」 | `App/Playback/DanChallengeService.cs:159-166`；`App/UI/Dan/DanResultPage.cs:404` |
| 3 | P2 | 备份确认只校验历史文件字节数：预览后改动的段位/成就/购买会被旧快照覆盖 | `App/Library/Storage/PlayerProfileStore.Backup.cs:171-176`（置信度低，UI 暂挡） |
| 4 | P3 | 段位结算页「完成 N-1 / N 首」与理由「已打完全部 N 首」同时出现 | `App/UI/Dan/DanResultPage.cs:406`、`:497` |
| 5 | P3 | `RULES_VERSION` 只写不读：计分规则版本对 Best30/金币/成就没有任何作用 | `App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:225` |
| 6 | P3 | 读取档案会写盘：`ReadCoins()` 在读取路径上重写 profile/spending，且写序可让档案永久读不出来 | `App/Library/Storage/PlayerProfileStore.Coins.cs:166-177`（与 peer I5 共享文件但问题不同） |
| 7 | P3 | 本机建过段位就不再从备份恢复昵称/头像/佩戴段位牌 | `App/Library/Storage/PlayerProfileStore.Backup.cs:127`、`:248`；`PlayerProfileStore.Dan.cs:94` |

## 四、备注

1. I2 的「严格 UTF-8 解码」细节（`ProfileBackupArchive.cs:25` 的 `new UTF8Encoding(false, true)` + `LocalLines` 的 `StreamReader`）我方报告没单独写：我方的 #1 覆盖了同一个根因（导出对每一行做严格解析），但修复建议只提到「跳过不可解析行」，对无效字节抛 `DecoderFallbackException` 的场景需要同时放宽解码。这一点算覆盖、但修法要补。
2. I3 与 N1 都落在段位/历史的写失败面上，但根因不同（I3 是**读**损坏档案，N1 是**写**空记录），不要合并。
3. 本节所有行号基于 HEAD 源码逐条回读确认；peer 中 I5 已撤回，仍按要求给出证伪证据。
