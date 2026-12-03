# 模块 D 审查报告（D-R1，运行时正确性与状态机视角）

审查范围：`.review/scope/module-D.md`（79 文件，新增 17.1k 行；生产 60 文件 13.4k 行）
审查基线：`c8a4891b..af6b4f73`，材料 `.review/diffs/module-D.diff`（18461 行）
方式：静态审查，回源码逐条核实；未运行 Unity / 未构建 / 未改仓库。

## 汇总

| 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- |
| P2 | 禁止暂停的段位课程在失去焦点时不暂停，谱面继续跑 | `DanDefinition.cs:68`、`DanEditorPanel.cs:133`、`SoloLiveController.cs:386` | 高 |
| P2 | 每次「再次挑战」先落盘一条 0 首的空 attempt：挑战次数虚增、空记录常驻存档 | `DanChallengeService.cs:137`、`DanChallengeService.cs:195` | 高 |
| P2 | 普通打歌结算路径新增对 dan.json 的强制解析：存档异常会让 `PreExit` 抛出、live 卡在结束 | `RankingHistory.cs:124`、`PlayerProfileStore.cs:105`、`SoloLiveController.cs:745` | 中 |
| P3 | 段位页「返回箭头」与「硬件返回键」行为分叉 | `DanScreen.cs:317`、`DanScreen.cs:265`、`DanView.cs:86` | 高 |
| P3 | 休息界面每帧重设倒计时 TMP 文本（每帧分配 + 重建） | `DanCourseOverlay.cs:403`、`DanCourseOverlay.cs:230` | 高 |
| P3 | 段位多曲流程、结算交接没有自动化测试 | `Assets/Tests/{EditMode,PlayMode}` | 高 |
| P3 | 课程结束后 `DanCourseOverlay` 仍常驻 DontDestroyOnLoad 并持有缩略图/纹理缓存 | `DanCourseOverlay.cs:86`、`DanCourseOverlay.cs:677` | 高 |

结论：**本模块主流程（开局前置条件、双击重复开局、`PlayService` 失败/取消回收、段位三态切换、结算 handoff、返回目标场景）在静态审查中未发现 P0/P1**。段位状态机的守卫比预期扎实：`_operation` 换代、`_finishedSong` 去重、`TryHandleBack` 分级、`SceneManager.RequestScene(Core)` 会走 `OnExitScene` 释放 `PlayService.IsStarting`、`Core→Library` 经 `TransitionBlank` 从而让 `HomeScreen` 以 `coldStart=false` 走到 `RestoreDanAfterCourse`，这些链路都对得上。剩余风险集中在 P2 三条。

---

### [P2] 禁止暂停的段位课程在失去焦点时不暂停，谱面继续跑

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Playback/DanDefinition.cs:68`（`AllowPause` 入库）、`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanEditorPanel.cs:133`（编辑器「暂停：禁止」开关）、`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.cs:386`
- **证据**：
  ```csharp
  // SoloLiveController.cs:373
  protected override void OnApplicationFocus(bool hasFocus)
  {
      ...
      // The notification shade, an incoming-call overlay and the like take focus on Android
      // without pausing the app. The live has to stop for them too.
      if (!hasFocus && !Application.isEditor) { OnPause(); }

  // SoloLiveController.cs:386
  protected override void OnPause()
  {
      if (DanSong?.AllowPause == false) return;   // ← 焦点丢失也走这里
  ```
- **触发**：编辑器里建一套 `暂停：禁止` 的段位（`_allowPause=false` → `DanDefinition.AllowPause=false` → `DanLiveSong.AllowPause=false`），开始挑战；某首曲目进行中下拉通知栏 / 来电浮层 / 悬浮窗抢焦点（不发 `OnApplicationPause`，只发 `OnApplicationFocus(false)`）。
- **影响**：`OnApplicationFocus(false)` → `OnPause()` 被 `AllowPause == false` 挡掉，音乐不停、`currentMusicTimeMs` 继续推进（`MusicPhase.Playing` 从音频计时取时间），判定照常执行 → Miss 累积、生命值被扣。玩家拉一下通知栏就可能把一整场段位打废；`OnApplicationPause` 那条路有 `CriAtomAudioRuntime.OnSystemSuspend` 兜住（`CriAtomShim.cs:1402-1411`），焦点丢失这条路没有。`AllowPause` 的原意是「玩家不能主动暂停」，不该连带关掉非自愿暂停。
- **置信度**：高（代码路径与注释意图都明确；唯一的实测未验证项是 Android 上「下拉通知栏是否只发 focus 而不发 pause」——项目自己的注释已经确认是这样）。
- **建议**：把 `AllowPause` 的判定从 `OnPause` 里挪到 UI 入口（`ShowPauseDialog` / HUD 暂停按钮 / 返回键），让 `OnApplicationPause`、`OnApplicationFocus(false)` 无条件进入暂停。
- **需实测**：是。Android 真机，`暂停：禁止` 的段位挑战中下拉通知栏，观察生命值是否继续下降。

---

### [P2] 每次「再次挑战」先落盘一条 0 首的空 attempt：挑战次数虚增、空记录常驻存档

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Playback/DanChallengeService.cs:137`（`BeginAttempt` 首次落盘）、`DanChallengeService.cs:195`（重试路径调 `BeginAttempt`）、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Dan.cs:146`、`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCopy.cs:298`
- **证据**：
  ```csharp
  // DanChallengeService.cs:134
  private void BeginAttempt()
  {
      ReachedAchievementIds = Array.Empty<string>();
      Attempt = DanAttempt.Begin(Definition);
      Profile.SaveDanAttempt(Definition, Attempt);   // Songs 为空、Outcome=Interrupted，也照样写盘
      ...
  }
  // DanChallengeService.cs:194
  if (restart) { BeginAttempt(); }                    // 每次重试先写一条空记录
  ```
  ```csharp
  // DanCopy.cs:298（列表行）
  return "最远完成 " + record.FurthestCleared + " / " + count + " 首  ·  挑战 " + record.Attempts.Count + " 次";
  // DanCopy.cs:318（最近挑战行）
  return attempt.Songs.Count == 0 || ... ? "完成 " + Cleared(attempt) + " / " + count + " 首后中断" : ...
  ```
- **触发**：段位进行到第 2 首，暂停卡点「再次挑战」（`LivePausePanel.cs:97` 文案「从第一首曲目开始，重置生命值」）→ `OnRetry` → `_restartDan=true` → `OnRetireByMySelf` → `DanSong.Exit(true)` → `LeaveSongAsync(true)` → `BeginAttempt()` 先写一条 `Songs.Count==0`、`Outcome==Interrupted` 的 attempt；随后 `StartSong` 若因任何原因没开始（曲包被删、`PlayService` Busy、用户又点了放弃 → `LeaveSongAsync` 直接 `EndOperation`），这条空记录就永久留下。每点一次「再次挑战」都会多一条。
- **影响**：玩家可见两处错误数据：段位列表的「挑战 N 次」被虚增（`DanView.cs:435-437` 直接渲染），最近挑战里出现一条「完成 0 / N 首后中断」的空记录（`DanView.cs:426-441` 取 `RECENT_ATTEMPTS` 条）。空记录还会进 `dan.json`、进备份、进 `AchievementIndex`（`AchievementEvent.FromSong` 对它没有贡献，但会占一条历史），并且没有任何清理逻辑。另外 `DanView.cs:448` 用 `record.Attempts.Count > 0` 决定按钮写「开始挑战」还是「再次挑战」，于是从没打过的人也会看到「再次挑战」。
- **置信度**：高（`DanHistory.cs:76-77` 的 `Begin` 不落盘就是为「首曲开始前不留痕」准备的，这里提前落盘把一个还没开始的尝试写成了历史）。
- **建议**：`BeginAttempt` 不写盘，改成在第一首曲目真正 `Started` 之后（`StartSong` 返回 `Started`）或第一条 `DanSongResult` 落盘时再持久化。
- **需实测**：否（读存档即可复现：连点两次「再次挑战」后 `dan.json` 的 `attempts` 长度）。

---

### [P2] 普通打歌结算路径新增对 dan.json 的强制解析：存档异常会让 `PreExit` 抛出、live 卡在结束

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/RankingHistory.cs:124`（写盘前强制构建成就）、`RankingHistory.cs:34`（构建时读段位存档）、`PlayerProfileStore.cs:105`（`DanSource = ReadDanArchive`）、`PlayerProfileStore.Dan.cs:110`、`SoloLiveController.cs:745`
- **证据**：
  ```csharp
  // RankingHistory.cs:34
  private AchievementIndex Achievements => _achievements ??=
      AchievementIndex.Build(_timeline, DanSource?.Invoke(), ClaimsSource?.Invoke()?.RetryEvents);
  // RankingHistory.cs:123
  // Load existing progress before the write; a failed append cannot award anything.
  _ = Achievements;
  try { ... }
  catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { ... }
  ```
  ```csharp
  // PlayerProfileStore.Dan.cs:55 / 110 / 95：读盘 → Decode → 每条 attempt.Validate，不合法抛 InvalidDataException
  // SoloLiveController.cs:745（PreExit 内，无 try/catch）
  FinishAttempt(kind);
  ```
- **触发**：`dan.json` 无法解析（被外部改坏、半截写入、旧布局、手工编辑、备份合并后字段越界等）→ `DanArchive.Decode` 抛 `InvalidDataException`（`PlayerProfileStore.Dan.cs:57-73`，包括 `DanDefinition.Parse` 失败和 `attempt.Validate` 失败）。任意一次**普通**打歌（非段位）结算都会走 `Submit → _ = Achievements`，异常不是 `IOException/UnauthorizedAccessException`，不会被 `catch` 兜住，直接穿出 `CustomMusicScorePlayHistoryStorage.Finish` → `FinishAttempt` → `PreExit`。
- **影响**：(1) `PreExit` 在 `state = LiveControllerState.Finish`（`SoloLiveController.cs:731`）之后、`SetFinish(...)`（`:760`）之前抛出，`_finishCoroutine` 不会启动，`Exit()` 没人调 → live 停在结束态，不写历史、不发布 `PlayResultHandoff`、不回曲库，只能杀进程；(2) 同一份历史每次都被重新读，玩家每局都会踩；(3) 顺带把「整份 dan.json 的解析 + 全历史成就重算」放到退出 live 的那一帧上（首次 `Submit` 必然触发一次全量 `AchievementIndex.Build`）。
- **置信度**：中（异常传播链已逐行核对；不确定的是「损坏的 dan.json」在实际发行版里出现的概率——目前 `WriteDan` 走 `AtomicFile`，但备份合并/手工编辑/未来 schema 变化都会造出这种文件。缺的是一份真实损坏样本的复现）。
- **建议**：`FinishAttempt` 外层加 try/catch（失败时仍发布一个「未记录」的 `PlayResult` 并照常退出）；`Achievements` 的构建失败降级为「无成就」而不是抛出，段位存档的读取失败也不该阻断普通打歌结算。
- **需实测**：是。故意写一份字段越界的 `dan.json`，打一局普通曲目，观察是否卡在结束画面。

---

### [P3] 段位页「返回箭头」与「硬件返回键」行为分叉

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanScreen.cs:317`（`Back()`）、`DanScreen.cs:265`（`TryHandleBack()`）、`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanView.cs:86`
- **证据**：
  ```csharp
  // DanView.cs:86
  RectTransform bar = ServerWidgets.TopBar(_root, "段位", screen.Back, screen.OpenSettings, ...);

  // DanScreen.cs:317
  internal void Back()
  {
      if (_result.IsOpen) { CloseResult(); return; }
      BackRequested?.Invoke();     // ← 不看 _prepare/_editor/_share/_delete/_settings
  }

  // DanScreen.cs:274-306（硬件返回键则逐个关卡片）
  if (_prepare.IsOpen) { _prepare.Hide(); ... return true; }
  if (_editor.IsOpen) { _editor.Back(); ... return true; }
  ```
- **触发**：段位页打开「编辑段位」/「粘贴段位」/「删除」/「准备挑战」任一卡片，点左上角返回箭头。
- **影响**：硬件返回键只关卡片，页面返回箭头直接 `BackRequested` → `HomeScreen` 走 `ReturnFromDan` → `SetPresented(false)` 退出整个段位分区，卡片里的输入（编辑器草稿、粘贴文本）全部丢弃；同一页面上两个「返回」语义不同，玩家很容易误操作丢一次编辑。另外 `Back()` 也没像 `OpenCreate/OpenEdit/OpenPaste` 那样检查 `IsStarting`（虽然 `SetPresented(false)` 会取消，结果一致，但两条路径不同步）。
- **置信度**：高（两处代码都按行确认）。
- **建议**：让 `Back()` 直接复用 `TryHandleBack()`，失败再 `BackRequested`。
- **需实测**：否。

---

### [P3] 休息界面每帧重设倒计时 TMP 文本（每帧分配 + 重建）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCourseOverlay.cs:403`（`SetCountdown`）、`DanCourseOverlay.cs:230`（`Update` 里每帧调用）
- **证据**：
  ```csharp
  // Update（每帧，休息期间）
  SetCountdown(service.RestRemaining);

  // SetCountdown
  _countdown.text = Math.Ceiling(seconds).ToString(CultureInfo.InvariantCulture) + " 秒后自动开始";
  _countdownFill.rectTransform.anchorMax = new Vector2(_restDuration > 0 ? Mathf.Clamp01(seconds / _restDuration) : 0f, 1f);
  ```
- **触发**：段位曲间休息（默认 50 秒，`DanDefinition.DEFAULT_REST_SECONDS`），每次都这样。
- **影响**：50 秒里每帧一次 `string` 拼接 + `ToString(CultureInfo)` 装箱/分配，并强制 TMP 重新生成网格 + 进度条 RectTransform 改动触发 canvas 重建。这是玩家会长时间停留的静态界面，白付 50 秒的每帧 GC 与网格重建；低端机上休息页会一直有帧抖动。功能正确，纯代价。
- **置信度**：高。
- **建议**：只在这秒数变化（`Mathf.CeilToInt` 结果不同）时才写文本，进度条用变换/材质参数而不是每帧改 anchorMax。
- **需实测**：否。

---

### [P3] 段位多曲流程、结算交接没有自动化测试

- **位置**：`Assets/Tests/EditMode/App/DanRewardPanelTests.cs`、`DanSpecialPlatesTests.cs`、`RankingBadgeGalleryTests.cs`、`RankingCrestTests.cs`、`ResultPageTests.cs`（全部只覆盖绘制/文案/段位牌）
- **证据**：本模块新增的段位状态机（`DanChallengeService` 的 `Preparing → StartingSong → Playing → BetweenSongs → Finished/Error`）、曲间休息与 `ContinueNow`、重试、放弃、`DanResultHandoff.TakeFinished` 的三方约定（`DanScreen.cs:22-42`、`HomeScreen.cs:1070-1078`）、`PlayService` 的段位分支（`IsRequestSceneReady` 的 `DanSong != null` 分支、跳过 `PrepareLiveLoadingAsync`、`EnterCore` 而非 `PushLiveLoading`）没有任何用例。
- **触发**：任何后续改动 `DanChallengeService`/`DanResultHandoff`/`PlayService` 段位分支的人，都没有回归网；上面 P2-2 那种「多写一条记录」的缺陷正是这类漏测。
- **影响**：三首歌的循环、休息取消、重试重置生命值、放弃后回曲库并打开结算——这些只能在真机上人工过，回归成本高。
- **置信度**：高（测试清单见 `scope/module-D.md`）。
- **建议**：至少补一个 EditMode 用例：用可注入的 `PlayService`/`PlayerProfileStore` 假件驱动 `DanChallengeService` 走完 2 首课程，断言 `dan.json` 里只有一条 Passed attempt、没有空 attempt；以及一个 `DanResultHandoff` 的一次性消费用例。
- **需实测**：否。

---

### [P3] 课程结束后 `DanCourseOverlay` 仍常驻 DontDestroyOnLoad 并持有缩略图/纹理缓存

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCourseOverlay.cs:86`（`Ensure` + `DontDestroyOnLoad`）、`DanCourseOverlay.cs:514`（`new JacketThumbnails(...)`）、`DanCourseOverlay.cs:677`（`OnDestroy` 只在进程退出时跑）
- **证据**：
  ```csharp
  var host = new GameObject("DanCourseOverlay");
  DontDestroyOnLoad(host);
  ...
  _thumbnails = new JacketThumbnails(Path.Combine(Application.temporaryCachePath, THUMBNAIL_DIRECTORY), JacketThumbnails.DETAIL_SIZE);
  ```
- **触发**：打完任意一场段位（或中途放弃）后回到曲库，玩家再也不进段位页。
- **影响**：`DanCourseOverlay` 实例、它的全屏 Canvas（`sortingOrder = 150`）、`JacketThumbnails` 里缓存的封面纹理、可能已创建的 `LibrarySettingsPanel` 一直留在内存里，直到进程结束；没有「课程结束即释放」的路径。对内存吃紧的 Android 设备是纯浪费，也让 `Refresh`/`Update` 持续挂在 `DanChallengeService.Local.Changed` 和 Unity 的帧循环上（`Update` 每帧 `_preview || !_restShown` 早退，成本很小）。
- **置信度**：高。
- **建议**：`DanPhase.Finished/Error` 且已回到曲库后，延时销毁 host（或 `_thumbnails.Dispose()` + 关闭 Canvas），下次 `Ensure` 再建。
- **需实测**：否。

---

## 覆盖与未读

**逐行读过并回源码核实行号**：
- `App/Playback/`：`PlayService.cs`、`DanChallengeService.cs`、`DanSongPreparation.cs`、`DanDefinition.cs`、`PlayRequest.cs`、`PlaySession.cs`、`LegacyPlayBootAdapter.cs`、`LegacyPlayPorts.cs`、`IPlaySurface.cs`、`MaterialAudioPreparation.cs`（为判断 finally 里的 `material?.Audio.Dispose()` 是否可空而读）。
- `Game/Data/`：`FreeLiveBootData.cs`、`LiveMusicData.cs`（diff 形式）；`Core/Settings/PlaybackSettingsSnapshot.cs`。
- `App/UI/Dan/`：`DanScreen.cs`、`DanView.cs`（重点段）、`DanCourseOverlay.cs`、`DanResultPage.cs`、`DanPreparePanel.cs`、`DanEditorPanel.cs`（保存/校验段）、`DanCopy.cs`（文案与统计段）。
- `App/UI/Result/`：`ResultPage.cs`（全文）、按需引用的 `RankingFor/RetrySave/ApplyRanking`。
- `App/Library/Storage/`：`PlayerProfileStore.cs`、`.Dan.cs`、`.Backup.cs`、`.Deletion.cs`、`.Achievements.cs`、`.Coins.cs`、`DanHistory.cs`、`RankingHistory.cs`、`Best30Index.cs`、`AchievementIndex.cs`、`AchievementGoals.cs`、`CustomMusicScorePlayHistoryStorage.cs`。
- 跨模块只读（判断调用方是否已经兜住）：`SoloLiveController.cs`（PreExit/OnExit/OnRetry/OnPause）、`ScoreLogic.cs`（Dan 扣血）、`LiveLogic.cs`（`Result`/`Failed`）、`JudgmentScheduler.cs`（`ComboBroken`）、`SceneManager.cs`、`HomeScreen.cs`（`RestoreDanAfterCourse`/返回键分发）、`LibraryEntryPoint.cs`、`LibraryLoadingOverlay.cs`、`LivePausePanel.cs`、`DanLiveSong.cs`、`PlayResultHandoff`。

**只略读/抽样**：
- `ResultPage.Build.cs`（只看了 `ResultPage.cs` 引用到的字段来源与布局锚点）、`RankingBadge.cs`、`RankingBadgeClock.cs`、`RankingCrestArt.cs`（811 行，纯绘制/程序化纹理，只扫了与 `ResultPage` 交互的 `HasCrest/TryGet/SetTier/SetUpgrade/Advance/Tick` 契约）、`RankingCrests.cs`、`RankingTiers.cs`、`ResultCopy.cs`、`DanStyles.cs`、`DanWidgets.cs`、`DanAwardCeremony.cs`、`DanRewardPanel.cs`、`DanSharePanel.cs`、`DanDeletePanel.cs`、`DanLibraryPicker.cs`。
- `PlayerProfileStore.Medals.cs`、`.Debug.cs`、`ProfileBackupArchive.cs`、`ProfileBackupPicker.cs`、`ProfileDebugCodes.cs`、`AndroidDocumentPicker.cs`、`Medal.cs`、`ShopAvatars.cs`、`AchievementClaims.cs`：只审了与段位/结算/删除相关的入口，压缩包写入校验、原子写细节未逐行核对。

**明确没读**：
- `Assets/Tests/**`（19 个测试文件只按清单判断「有无覆盖」，未逐行审）。
- `RankingCrestArt.cs` 的绘图主体与 `ResultPage.Build.cs` 的布局主体（属于视觉/绘制，不是我的主视角）。

**剩余风险判断**：
1. `PlayerProfileStore` 的备份/导入路径（`ProfileBackupArchive` 的 zip 读校验、`Prepare` 在 `Task.Run` 里写 `_preview/_preparedHistory` 字段、`RequireIdle` 与 UI 的配合）只做了入口审查；这是唯一「写坏玩家数据」类的面，值得再找一位审查员专门过。
2. 段位课程的运行时行为（实际三首循环、休息倒计时、`ContinueNow`、真机焦点丢失）没有测试也没有运行验证，我只能从代码路径判断；P2-1 需要真机确认。
3. 本报告没有 P0/P1，是「核过的链路确实有守卫」，不是「没找」——特别确认过：双击开始挑战、开局失败/取消回收 `IsStarting`、`Core→Core` 重载会触发 `OnExitScene` 释放锁、课程结束经 `TransitionBlank` 回曲库从而 `coldStart=false` 打开段位结算、`DanSong.Finish/Exit` 的两次调用去重、`Retired` 行只出现在 attempt 末尾从而能通过 `DanAttempt.Validate`。
