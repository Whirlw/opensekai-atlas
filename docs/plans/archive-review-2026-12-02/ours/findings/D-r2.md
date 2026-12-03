# 模块 D 审查报告（D-R2，独立审查员）

审查范围：`.review/scope/module-D.md`（79 文件，新增 17.1k；生产 60 文件 13.4k）与 `.review/diffs/module-D.diff`（18461 行）。
主视角：档案/历史的持久化与原子性、schema 与损坏恢复、备份合并、练习/自动排除、段位规则与结算数值、Ranking Score/徽章阈值、结算显示与 Live 结果一致性、json culture/浮点/溢出、`RULES_VERSION`。
只读静态审查，未运行 Unity、未构建、未改仓库。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | P2 | 日志出现一条损坏行后，备份导出永久失败，连带「删除全部历史」永久不可用 | `App/Library/Storage/ProfileBackupArchive.cs:47`、`PlayerProfileStore.Deletion.cs:48` | 高 |
| 2 | P2 | 失败/中途退出的记录被游玩摘要整体丢弃：首页「次游玩」与「上次游玩」不再更新 | `App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:145` | 中 |
| 3 | P2 | 段位最后一首保存失败时整局通过被静默丢弃，且理由文案说「后续曲目没能开始」 | `App/Playback/DanChallengeService.cs:159`、`App/UI/Dan/DanResultPage.cs:404` | 高 |
| 4 | P2 | 备份确认只校验历史文件字节数：预览后改动的段位/成就/购买会被旧快照覆盖 | `App/Library/Storage/PlayerProfileStore.Backup.cs:171` | 低 |
| 5 | P3 | 段位结算页「完成 N-1 / N 首」与理由「已打完全部 N 首」同时出现 | `App/UI/Dan/DanResultPage.cs:406`、`:497` | 高 |
| 6 | P3 | `RULES_VERSION` 只写不读：计分规则版本对 Best30/金币/成就没有任何作用 | `App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:225` | 高 |
| 7 | P3 | 读取档案会写盘：`ReadCoins()` 在读取路径上重写 profile/spending，且写序可让档案永久读不出来 | `App/Library/Storage/PlayerProfileStore.Coins.cs:166` | 高 |
| 8 | P3 | 本机建过段位就不再从备份恢复昵称/头像/佩戴段位牌 | `App/Library/Storage/PlayerProfileStore.Backup.cs:127`、`PlayerProfileStore.Dan.cs:94` | 中 |

没有 P0/P1。模块结论：**修完 P2 可发布**。核心的 Best30 计算、段位规则表、结算数值与 play history schema 复核后未发现算错；风险集中在「损坏数据的恢复路径」和「写失败的降级路径」。

---

## 详细发现

### [P2] 日志出现一条损坏行后，备份导出永久失败，连带「删除全部历史」永久不可用

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/ProfileBackupArchive.cs:47`（导出逐行校验）、`:178-191`（校验失败即抛）；`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Deletion.cs:48-49`（清空历史必须先有备份）；`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayHistorySummaryCache.cs:69-80`（追加路径明确允许尾行残缺）
- **证据**：
  ```csharp
  // ProfileBackupArchive.cs:44-47 (Write —— 导出)
  foreach (string line in LocalLines(historyPath))
  {
      cancel.ThrowIfCancellationRequested();
      ReadHistoryRow(line, ++lineNumber);   // 任何一行解析失败 → InvalidDataException → 整个导出中止

  // PlayerProfileStore.Deletion.cs:48-49
  bool backedUp = HasCurrentBackup;
  if (play == null && !backedUp) throw new InvalidOperationException("Export the current history first.");
  ```
  另一侧，追加路径把残缺尾行当成已知状态：
  ```csharp
  // PlayHistorySummaryCache.cs:69-72
  // An interrupted append can leave an incomplete JSON object without a final newline.
  // Keep the next completed record on a line the history reader can recover independently.
  ```
- **触发**：任意一次追加在写完半行时被打断（进程被杀 / 磁盘写失败；安卓上很常见）。下一次启动后正文读取完全正常（`RankingHistory.Records` 用 `File.ReadLines` + `catch (JsonException) continue`；摘要 `Summarize` 同样跳过），但用户点「导出备份」时 `ReadHistoryRow` 对该行抛 `InvalidDataException("Invalid history record at line N")`；`MarkBackupSaved` 从不执行，`HasCurrentBackup` 恒为 false，于是「清空全部历史」也被 `ReplaceHistory(null)` 的前置条件挡住。单条删除也救不了：残缺行不产生可见的 `CustomMusicScorePlayHistoryRecord`（被跳过），用户无法在列表里选中它。
- **影响**：一次写中断就让该玩家永久无法导出备份、永久无法清空历史；卸载重装才会丢数据。这条残缺行还会被后续的 `Merge`（`Backup.cs:240-242` 逐行原样保留）和 `CopyExcept`（`Deletion.cs:82-100` 原样复制）复制进新一代档案，永远不会自愈。
- **置信度**：高（两条路径的代码互为矛盾，且没有其它修复/跳过入口；grep 过全仓，能重写日志的只有 `Append`、`ReplaceHistory`、`Prepare`）。
- **建议**：导出时把不可解析的行降级为「跳过并记录」，或先提供一个清理残缺尾行的入口；至少让 `DeleteAllHistory` 在存在不可解析行时仍可用。
- **需实测**：是——在 `PlayHistory.jsonl` 末尾人为追加半行，再走「导出备份 / 清空历史」。

### [P2] 失败/中途退出的记录被游玩摘要整体丢弃：首页「次游玩」与「上次游玩」不再更新

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:137-161`（注释与新增守卫冲突）；消费方 `Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1640-1651`、`Assets/Game/Runtime/OpenSekai/App/UI/LibraryDetailPanel.cs:544`、`Assets/Game/Runtime/OpenSekai/App/UI/LibraryModel.cs:444-448`
- **证据**：
  ```csharp
  /// Adds one run to its package's summary: it becomes the best only when it beats the current
  /// best, the last-played time moves forward and the play count goes up.
  internal static CustomMusicScorePlayHistorySummary Fold(...)
  {
      if (record == null || string.IsNullOrEmpty(record.ScoreKey) ||
          (record.EndReason.HasValue && record.EndReason != PlayResultKind.Completed))
          return null;                       // ← Failed / Retired 整条记录被丢掉
  ```
  首页统计直接吃 `PlayCount` / `LastPlayedAtUtc`：
  ```csharp
  // HomeScreen.cs:1640-1649
  plays += summary.PlayCount;
  if (DateTimeOffset.TryParse(summary.LastPlayedAtUtc, out DateTimeOffset when)) played.Add((item, when));
  played.Sort((a, b) => b.When.CompareTo(a.When));
  ```
- **触发**：正常游玩一局并中途退出（暂停 → 退出）或生命耗尽失败。新增记录 `EndReason = Retired/Failed`，`Fold` 返回 null，摘要的 `PlayCount` 与 `LastPlayedAtUtc` 都不前进。同一个谱面的「个人信息 → 历史」里能看到这局，首页卡片与库详情「上次游玩」却还是更早一局（库列表按最近游玩排序时该谱面也不会前移）。
- **影响**：首页「次游玩」少计所有未通关的局；库详情「上次游玩」显示过期时间；按最近游玩排序忽略失败局。摘要快照 `SNAPSHOT_VERSION` 已从 2 升到 3，说明格式变化是自觉的，但注释没有同步，且行为与「上次游玩」的语义相反。
- **置信度**：中（机制确定；「只有通关局算游玩」也可能是有意，但那样注释与 UI 文案「次游玩 / 上次游玩」都应改）。
- **建议**：拆成两个判断——`Best` 只收 `Completed`，`LastPlayedAtUtc`/`PlayCount` 收所有写进日志的记录。
- **需实测**：是——失败一局后返回首页看「次游玩」与库详情时间。

### [P2] 段位最后一首保存失败时整局通过被静默丢弃，且理由文案说「后续曲目没能开始」

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Playback/DanChallengeService.cs:151-167`（收尾回调里 `catch` 只记 `Error`，不再更新 `Attempt`）；`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanResultPage.cs:404`、`:487-512`
- **证据**：
  ```csharp
  var updated = Attempt.Append(Definition, row);
  try
  {
      NewlyAwarded = Profile.SaveDanAttempt(Definition, updated, out var reached);
      ...
      Attempt = updated;
  }
  catch (Exception e) { Error = e.Message; }     // 保存失败：updated 被丢弃，Attempt 仍是上一首之后的状态
  ```
  ```csharp
  // DanResultPage.cs:404
  _error.text = model.Error != null ? "后续曲目没能开始：" + model.Error : string.Empty;
  ```
- **触发**：最后一首打完、`SaveDanAttempt` 写 `dan.json` 抛 `IOException`/`UnauthorizedAccessException`（磁盘满、目录只读、并发写锁）。`Attempt` 不会被替换成含最后一首的版本，`Outcome` 保持 `Interrupted`；`NewlyAwarded` 为 false，段位牌不发放。结果页仍显示上一版 `Attempt`，`Reason()` 走 `default` 分支，用 `_error` 文案说「后续曲目没能开始」——可玩家已经把整套打完了。`PlayResult` 有「重新保存」，段位记录没有任何重试入口。
- **影响**：一次瞬时写失败就让玩家白打一整套（多首连续挑战、最长可达十几首），并永久丢失这次通过；文案把「存档写失败」说成「曲目没开始」，误导玩家与日志排查。
- **置信度**：高（代码路径确定；触发需要写失败，属条件受限）。
- **建议**：保留 `updated` 并让结果页区分「打完但未保存」，提供类似 `RetrySave` 的重试；至少文案改成「成绩保存失败」。
- **需实测**：是——把 `CustomMusicScores` 目录设只读（或注入一个会抛 IOException 的 store）后打通一套段位。

### [P2] 备份确认只校验历史文件字节数：预览后改动的段位/成就/购买会被旧快照覆盖

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Backup.cs:171-176`（确认时唯一的一致性检查）；同一函数 `:122-152`（预览时生成 dan/claims/spending 快照）、`:183-187`（整体切换档案目录）
- **证据**：
  ```csharp
  public PlayerProfileSnapshot ConfirmImport(string previewId)
  {
      RequirePreview(previewId);
      if (HistoryLength() != _previewHistoryLength ||
          SongPackageStorage.ActivePlayerDirectory(_root) != _directory)
      {
          CancelPendingPreview();
          throw new InvalidOperationException("Local player data changed. Preview the backup again.");
      }
  ```
  `Prepare` 阶段把合并后的 `dan.json` / `achievements.json` / `coin-spending.json` / `profile.json` 写进 stage，`ActivateHistory` 直接把 `_directory` 指向 stage，本地目录里之后发生的任何写入都不再被读取。
- **触发**：预览生成之后、点「确认合并」之前，本机发生任何不改历史文件字节数的写入——领取成就（`WriteClaims`）、段位挑战记录（`SaveDanAttempt`）、商店兑换（`SpendCoins`）、改昵称（`SetAppearance`）。这些都会被 stage 里的旧快照覆盖。当前 UI 里预览是模态卡片、离开个人信息页会在 `SetPresented(false)` 里 `DiscardPreview()`，所以正常操作很难命中；我无法排除测试/工具 store、或将来把预览做成非模态（或允许在预览期间后台结算）后的可达性。
- **影响**：一旦可达，玩家的成就解锁、段位通过记录、已购商品会被静默回滚，且提示语只说「本机档案在预览之后有变化」而实际没检测到这些变化。
- **置信度**：低（缺少「预览打开期间是否真的没有任何写入入口」的确认；需要跑一遍 UI 流程或查 `ProfileImportPanel` 的输入拦截）。
- **建议**：确认时同时校验 dan/claims/spending 的版本号（或 mtime+length），任一变化即判定预览过期；或把预览期间的所有写入直接拒绝（`RequireIdle` 认 `_preview != null`）。
- **需实测**：是——预览打开时通过任意入口写一次档案再确认。

### [P3] 段位结算页「完成 N-1 / N 首」与理由「已打完全部 N 首」同时出现

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanResultPage.cs:405-407`（`Cleared` 只数 `Completed`）、`:495-497`（`FailOnZero == false` 时按「全部打完」措辞）；`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCopy.cs:202-212`
- **证据**：
  ```csharp
  int cleared = DanCopy.Cleared(attempt);
  _listSummary.text = "完成 " + cleared + " / " + definition.Songs.Count + " 首  ·  共 " + ... ;
  ...
  case DanOutcome.Failed:
      if (!model.Definition.FailOnZero) return "已打完全部 " + count + " 首，剩余生命值为 0";
  ```
  ```csharp
  internal static int Cleared(DanAttempt attempt)   // 只数 Kind == Completed
  ```
- **触发**：`failOnZero = false` 的段位，玩家把最后一首打到底但生命值为 0（`SoloLiveController.OnFinished` 会把它判成 `Failed`）。此时 `Songs` 有 N 条但最后一条 `Kind == Failed`，`Cleared` 得 N-1；页面左侧理由说「已打完全部 N 首」，右侧摘要说「完成 N-1 / N 首」。
- **影响**：同一页两处自相矛盾，玩家无法判断自己到底打完了没有（还影响 `DanRecord.FurthestCleared` 与列表行「最远完成 N-1 / N 首」）。
- **置信度**：高（代码路径确定）。
- **建议**：`Cleared` 区分「打完的曲目数」与「通关曲目数」，摘要按打完计数。
- **需实测**：否（构造一个 `failOnZero=false`、最后一首 0 生命的 `DanAttempt` 即可）。

### [P3] `RULES_VERSION` 只写不读：计分规则版本对 Best30/金币/成就没有任何作用

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:225`、`:311-312`（写入并序列化）；`Assets/Game/Runtime/OpenSekai.Game/Shared/Playback/PlaySessionContext.cs:13-18`（契约要求改计分规则必须提升）
- **证据**：
  ```csharp
  RulesVersion = rulesVersion,        // 写进每条历史
  ...
  [JsonProperty("rulesVersion")] public int RulesVersion { get; init; }
  ```
  全仓 grep `RulesVersion` 只有这 3 处生产引用（写入、属性、`LiveContext` 传递）；`Best30Index.Eligibility`（`Best30Index.cs:76-86`）只检查 `SchemaVersion`/`FormulaVersion`/`MaximumScore`，`RankingHistory.CanRank`（`:265-266`）只看 `SchemaVersion == 3`。
- **触发**：把 `RULES_VERSION` 从 3 提升到 4（例如 Great 分数权重再改一次）。此后新旧成绩的 `totalScore` 不再可比，但旧记录照常参与 Best30、照常按新公式折算积分、照常发金币。
- **影响**：项目约定的「改计分规则必须提升 RULES_VERSION」目前只是记账；提升版本没有实际效果，跨规则的成绩混算会悄悄发生。字段本身还占历史行空间。
- **置信度**：高（字段无消费方这一点可穷举确认）。
- **建议**：在 `CanRank`/`Eligibility` 里比较 `RulesVersion` 与当前值（或明确写注释说明它仅用于诊断）。
- **需实测**：否。

### [P3] 读取档案会写盘：`ReadCoins()` 在读取路径上重写 profile/spending，且写序可让档案永久读不出来

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Coins.cs:163-180`（`ReadCoins` 的补偿写）、`:186-201`（`ResetUnownedGoods` 失败即抛 `IOException`）；调用方 `PlayerProfileStore.cs:108-112`（`Read()`）
- **证据**：
  ```csharp
  public long ReadCoins()
  {
      var spending = Spending;
      var next = spending.Reconcile(CoinIncome(History, ReadClaims()), out long balance);
      if (next != spending)
      {
          RequireIdle();
          var appearance = ReadAppearance();
          var adjusted = PurchasedAppearance(appearance, next);
          if (appearance != adjusted)
              AtomicFile.WriteAllText(ProfilePath, JsonConvert.SerializeObject(adjusted)); // ① 先改外观
          ResetUnownedGoods(next);                                                        // ② 可能抛 IOException
          AtomicFile.WriteAllText(SpendingPath, JsonConvert.SerializeObject(next));       // ③ 后写收支
  ```
- **触发**：金币收入低于已支出（例如删掉一局贡献了金币的历史，单条删除不要求先备份），同时 `LiveSettingsStore.Save` 失败（磁盘满/只读）。①已把头像改回默认并落盘，②抛 `IOException`，③永不执行；下一次 `Read()` 仍会判定负余额并再次抛错，个人信息页停在「档案读取失败」，且用户无法从页面里修正（要外部改文件）。即便②不失败，`Read()` 这个纯读路径也会重写三份文件——首页/个人信息每次刷新都可能隐式写盘，与「读取」语义不符（也与基线的「设置原地写盘」是同一类问题）。
- **影响**：负余额 + 设置写失败时，个人信息整页不可读（自我维持）；正常情况下读操作产生意外写盘与 UI 卡顿。
- **置信度**：高（写序与异常点确定）。
- **建议**：先写 spending 与设置，再改 profile；把 `ResetUnownedGoods` 的失败降级为告警；把对账从 `Read()` 里拆出去，只在明确的操作后执行。
- **需实测**：是——把 settings 文件设只读并制造负余额。

### [P3] 本机建过段位就不再从备份恢复昵称/头像/佩戴段位牌

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Backup.cs:127`（用本机 dan 档案否决外观恢复）、`:248`（恢复条件原文）；`PlayerProfileStore.Dan.cs:94`（佩戴只在 `RestoresAppearance` 时合并）
- **证据**：
  ```csharp
  // Backup.cs:127
  if (dan.Definitions.Count != 0 || dan.Attempts.Count != 0) preview.RestoresAppearance = false;
  ...
  // Backup.cs:248
  preview.RestoresAppearance = !hasLocalPlays && !File.Exists(ProfilePath);
  ```
  ```csharp
  // PlayerProfileStore.Dan.cs:94
  if (preview.RestoresAppearance) Worn = (string[])incoming.Worn.Clone();
  ```
- **触发**：新设备上先新建/粘贴了一套段位（或打过一次段位），`dan.json` 存在但没有 `profile.json`；此时导入旧设备的备份：`RestoresAppearance` 被强制 false，备份里的昵称、头像、佩戴的段位牌都不恢复，`ProfilePath` 也不会写入。用户只能手动再编一次昵称/头像。
- **影响**：备份「恢复身份」的能力在一类常见操作序列下失效，且没有提示（合并摘要只会说合并了段位记录）。若佩戴的是段位牌，还会因为本机没有该段位记录而无法佩戴。
- **置信度**：中（条件与后果都确定；是否有意「只在不曾使用过的设备上恢复身份」需要产品确认）。
- **建议**：外观恢复只取决于「本机没有 profile.json」，把 dan 的判断挪到「是否覆盖佩戴」上单独处理。
- **需实测**：是——新档案先建一套段位，再导入带昵称/头像/佩戴的备份。

---

## 覆盖与未读

**完整读过（逐行）**：`PlayerProfileStore.cs` / `.Backup.cs` / `.Dan.cs` / `.Medals.cs` / `.Coins.cs` / `.Deletion.cs` / `.Achievements.cs` / `.Debug.cs`、`ProfileBackupArchive.cs`、`ProfileBackupPicker.cs`、`AndroidDocumentPicker.cs`、`RankingHistory.cs`、`Best30Index.cs`、`PlayHistorySummaryCache.cs`、`CustomMusicScorePlayHistoryStorage.cs`、`Medal.cs`、`DanHistory.cs`、`AchievementClaims.cs`、`AchievementIndex.cs`、`DanDefinition.cs`、`DanChallengeService.cs`、`DanSongPreparation.cs`、`DanLibrarySong.cs`、`PlayService.cs`、`PlaySession.cs`、`PlayRequest.cs`、`SettlementSamples.cs`、`LegacyLiveBootAdapter.cs`、`LegacyPlayPorts.cs`、`FreeLiveBootData.cs`、`LiveMusicData.cs`、`PlaybackSettingsSnapshot.cs`、`DanResultPage.cs`、`DanView.cs`、`DanScreen.cs`、`DanCopy.cs`、`DanRewardPanel.cs`、`ResultPage.cs`、`ResultPage.Build.cs`、`ResultCopy.cs`、`RankingBadge.cs`、`RankingTiers.cs`、`RankingCrests.cs`、`PlaySessionContext.cs`、`LiveContext.cs`、`DanLiveSong.cs`、`ScoreGauge.cs`、`SongPackageStorage.cs`、`AtomicFile.cs`、`SceneManager.cs`（只看 `RequestScene` 相关段）。

**只略读 / 只查关键点**：`RankingCrestArt.cs`（811 行绘制代码，只确认了 `HasCrest` 的 0–6 区间与层枚举）、`DanCourseOverlay.cs`（750 行）、`DanEditorPanel.cs`（928 行，只看了规则字段与保存路径）、`DanSharePanel.cs`、`DanPreparePanel.cs`、`DanWidgets.cs`、`DanStyles.cs`、`DanDeletePanel.cs`、`DanLibraryPicker.cs`、`DanAwardCeremony.cs`、`AchievementGoals.cs`（只核对了 B30-01..06 阈值与 `RankingRules._tierStarts` 一致、奖品字段）、`ProfileDebugCodes.cs`、`ShopAvatars.cs`、`RankingBadgeClock.cs`、`ProfileScreen.cs`（只读备份/导入/读取相关段）、`HomeScreen.cs`（只读段位回场与首页统计段）、`SoloLiveController.cs`（只看 `OnRetry`、`PreExit`、`OnFinished`、`FinishAttempt` 段）。**没读**：`Assets/Tests/**`（只看了 `ResultPageTests` 的期望值来核对积分公式，未逐条审测试）、`ProfileView.cs` / `ProfileImportPanel.cs` / `AchievementScreen.cs` 等模块外的消费方（按需 grep）、`RankingCrestArt` 的像素算法。

**剩余风险**：
1. 段位课程与 play history 的关系（课程曲目不发金币、不进 Best30、不更新库的最近游玩）我判断是有意设计，没有报；若产品预期相反，应另立一条。
2. `RankingRules.BasePoints` 的分段线性与 `Best30` 的 30 名容量我用 `ResultPageTests` 的期望值（7790/7850/310/267/272）反算过一致，但边界（Lv 33 以上、分数恰好等于各 `SCORE_*` 阈值、`MaximumScore` 非 1,000,000 的旧记录）没有逐点枚举。
3. 备份/恢复的原子性依赖 `AtomicFile`（临时文件 + `File.Replace`/`File.Move`），没有 fsync；断电时序问题在 `AtomicFile` 这一层（基线代码）就存在，我按「不报既有问题」处理，但 `ActivateHistory` 先写 `active` 指针再删旧目录的顺序会放大该风险。
4. 时间盒内没有核对 `DanEditorPanel` 的输入边界（`restSeconds`、`songRates`、颜色/文字长度）与 `DanDefinition` 构造函数的报错映射是否一一对应，只确认了 `DanDefinition.Parse` 会拒绝未知字段与非法数值。
