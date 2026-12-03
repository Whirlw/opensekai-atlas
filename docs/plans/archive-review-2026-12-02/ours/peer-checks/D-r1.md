# 模块 D 交叉复核（D-R1 视角：运行时正确性与状态机）

对象：`.review/peer/D.md`（对方报告 `docs/plans/code-review-2026-12-02.md` 中属于模块 D 的条目）
基线：HEAD 源码（`c8a4891b..af6b4f73`）；方式：纯静态核对，未运行 Unity、未改仓库。
我方报告：`.review/findings/D-r1.md`

> peer 文件末尾的四条 bullet 在原文件中没有编号，本表依次记为 **N1–N4**，便于逐条引用。

## 汇总表

| peer id | 判定 | 对应我方条目 / 复核结论 |
| --- | --- | --- |
| I2 坏行导致导出永远失败、清空也做不了 | 未覆盖 | **确认**（`ProfileBackupArchive.cs:47`、`Deletion.cs:49`；失败提示确实是「游玩记录超过备份上限，无法导出」） |
| I3 `dan.json`/`achievements.json` 解析失败后每局都写不进历史、结算卡住 | 已覆盖 | 我方「[P2] 普通打歌结算路径新增对 dan.json 的强制解析：存档异常会让 `PreExit` 抛出、live 卡在结束」 |
| I4 换代时新一代还没落盘就删掉旧一代 | 未覆盖 | **确认**（`Deletion.cs:115,124`、`Backup.cs:183-186`、`AtomicFile.cs:22-33`：切换指针后同一次调用内删旧目录，全程无 fsync） |
| I5（对方已撤回）删除记录会撤销已兑换商品 | 未覆盖 | **证伪**（与对方撤回一致）：`Coins.cs:75-87` 的 `Reconcile` 与 `Coins.cs:163-180` 的对账是「收入是唯一来源」的必然结果，且删除必须先有当前备份（`Deletion.cs:48-49`），不是缺陷 |
| N1 首曲开局失败/取消留下 0 首「中断」记录并计入挑战次数 | 已覆盖 | 我方「[P2] 每次「再次挑战」先落盘一条 0 首的空 attempt：挑战次数虚增、空记录常驻存档」 |
| N2 关闭曲间休息的段位，换曲期间没有遮罩也没法放弃 | 未覆盖 | **确认**（`DanChallengeService.cs:202` 直接跳过 `RestBetweenSongs`；`DanCourseOverlay.cs:225,241` 的退出键与 `:151-202` 的遮罩都只挂在 `BetweenSongs`/`_restShown` 上） |
| N3 确认导入换代生效后金币对账抛 IO，界面却说「本机档案保持原样」 | 未覆盖 | **确认**（`Backup.cs:177-187`：先 `ActivateHistory` 再 `ReadCoins`；`Coins.cs:163-180,197-200` 可抛 `IOException`；`ProfileScreen.cs:832-839` 的文案与事实相反） |
| N4 段位编辑器选一首没算过哈希的歌，主线程对整首音频做 SHA-256 | 未覆盖 | **确认**（`DanEditorPanel.cs:524-532` 点击回调里同步调 `ReferenceFor` → `DanLibrarySong.cs:55,92-95` 缓存未命中即整文件哈希；`WarmAudioHashes` 只预热已有段位引用的曲目） |

计数：peer 共 **8** 条；已覆盖 **2** 条（I3、N1），未覆盖 **6** 条（I2、I4、I5、N2、N3、N4）。
未覆盖条目复核结论：确认 **5**、部分确认 **0**、证伪 **1**（I5，与对方撤回一致）、无法静态确认 **0**。
我方独有 **5** 条（见文末）。

---

## 已覆盖条目的表述差异（I3、N1）

两条都在我方报告里有对应条目，不必再复核，但记两处**措辞差异**，供汇总时对齐口径：

- **I3**：peer 把「哪两个文件」写全了（`dan.json` **和** `achievements.json`），我方只写了 `dan.json`（`PlayerProfileStore.Achievements.cs:17-18` 的 `AchievementClaims.Decode` 同样会抛，且同样不在 `RankingHistory.cs:136` 的 catch 范围内）。结论一致，我方的根因描述偏窄，应以 peer 的版本为准。
- **N1**：peer 把触发面写得更准——**首曲开局失败或被取消也会留下 0 首记录**，因为我方的落盘点同样在首曲 `StartSong` 之前的 `BeginAttempt()` 里；我方原文只在「再次挑战」语境下描述。结论一致，触发面以 peer 的版本为准。

---

## 逐条详情（仅未覆盖条目）

### I2 历史文件里有一行坏掉，备份导出就永远失败，清空也做不了 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/ProfileBackupArchive.cs:43-52`、`:178-191`、`:25,136-143`；`PlayerProfileStore.Deletion.cs:46-50`、`:86-97`；`PlayerProfileStore.Backup.cs:236-247`；`App/UI/Profile/ProfileCopy.cs:164-165`
- **证据**：
  ```csharp
  // ProfileBackupArchive.cs:44-52（导出：每一行都必须能被导入路径接受，否则整次导出失败）
  foreach (string line in LocalLines(historyPath))
  {
      ReadHistoryRow(line, ++lineNumber);   // 行 182-190：解析失败 → throw new InvalidDataException("Invalid history record at line " + lineNumber)
      ...
      writer.Write(line);
  }
  ```
  ```csharp
  // PlayerProfileStore.Deletion.cs:48-49（清空/删除以「有当前备份」为前提）
  bool backedUp = HasCurrentBackup;
  if (play == null && !backedUp) throw new InvalidOperationException("Export the current history first.");
  // Deletion.cs:24-25（备份标记里写的是字节数，历史一变就失效）
  return File.Exists(marker) && File.ReadAllText(marker) == BackupMarker(HistoryLength());
  ```
  ```csharp
  // ProfileCopy.cs:165（导出的 InvalidDataException 会被解释成「超过上限」）
  case InvalidDataException _:
      return importing ? "备份文件无效或已损坏，没有导入任何内容" : "游玩记录超过备份上限，无法导出";
  ```
- **触发**：写历史中途失败留下半行——`RankingHistory.Submit` 写盘遇 `IOException`（磁盘满、被查杀）或进程在两次刷写之间被杀；外加 `LocalLines` 用 `new UTF8Encoding(false, true)`（`ProfileBackupArchive.cs:25`），把一个多字节字符截断的行连 `ReadLine` 都会抛。
- **影响**：逐行核实的三段都在：(1) `Write` 对每一行先 `ReadHistoryRow`，任何一行不合法 → `InvalidDataException` → `ProfileScreen.cs:745-750` 弹「游玩记录超过备份上限，无法导出」，与真实原因无关；(2) 导出从未成功 → `MarkBackupSaved` 不执行（`Backup.cs:55-56`）→ `HasCurrentBackup` 为假 → 「清空全部记录」被 `Deletion.cs:49` 挡住；同一路径上「导出后清空」（`ProfileScreen.cs:731-734`）也永远进不去；(3) 删单条（`Deletion.cs:86-97 CopyExcept`）和导入（`Backup.cs:237-241`）都逐行原样搬运，坏行不会被修复，应用里没有修复入口——与 peer 描述完全一致。
- **置信度**：高（调用链、提示文案、门槛条件三处都对上；缺的只是「半行」样本本身）。
- **备注**：这与 I3 不是同一个根因——I3 是 `dan.json`/`achievements.json` 整文件解码失败阻断写入，I2 是历史文件里的**单行**阻断「导出/清空」。两者都要修，但修法不同。

---

### I4 删除记录或导入备份时，新一代数据还没落盘就删掉了旧一代 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Deletion.cs:58-73`、`:111-139`；`PlayerProfileStore.Backup.cs:121-142,183-186`；`Assets/Game/Runtime/OpenSekai.Game/Shared/Settings/AtomicFile.cs:22-33`
- **证据**：
  ```csharp
  // Deletion.cs:59-62（新一代用普通 StreamWriter 写，没有 flush(true)/fsync）
  using (var writer = new StreamWriter(path, false, ProfileBackupArchive.Utf8))
  {
      if (play != null) CopyExcept(play, writer);
  }
  ```
  ```csharp
  // Deletion.cs:115-124（先把指针换过去，再在同一个调用里删旧目录）
  AtomicFile.WriteAllText(Path.Combine(Archives, "active"), id);
  _directory = next;
  ...
  if (previous != _root) DiscardDirectory(previous);
  ```
  ```csharp
  // Backup.cs:183-186（导入：换代先发生，随后还有可能抛异常的读盘/对账）
  History.TransferPendingTo(_preparedHistory);
  ActivateHistory(previewId, _preparedHistory, _preparedSummaries);
  ForgetPreview();
  ReadCoins();
  ```
  ```csharp
  // AtomicFile.cs:25-33（只有 rename，没有 fsync）
  writeTemporary(tempPath);
  if (File.Exists(path)) File.Replace(tempPath, path, null); else File.Move(tempPath, path);
  ```
- **触发**：一次删除/导入完成后、操作系统把页缓存写回磁盘之前（通常数秒内）断电、没电关机或内核崩溃。`AtomicFile` 的注释只承诺「crash mid-write never leaves half a file」，不承诺持久性；`File.Replace`/`File.Move` 也没有 `FileStream.Flush(true)`。
- **影响**：新一代的 `PlayHistory.jsonl`/`dan.json`/`spending.json`/`achievements.json` 与 `archives/active` 指针可能只有一部分真正落盘，而旧一代已经被 `DiscardDirectory` 删掉——最坏是整份历史丢失，次坏是指针指向一个空/截断的目录，从此读不出来（`RankingHistory.Load` 会得到空时间线，玩家看到的成绩和 Ranking Score 变成 0）。应用自身崩溃不触发（进程内是顺序执行的），所以只有在断电类事件里才暴露，玩家也无法复现或举证。
- **置信度**：高（代码顺序与「无 fsync」两点逐行确认）；**后果**是断电才发生的，无法静态证实，也无法在 CI 里复现。
- **备注**：修复顺序应当是「新文件 fsync → 指针 fsync → 下次启动确认可读后再删旧一代」，与 peer 建议一致。这一条和 I2/I3 构成同一族问题（存档写入的持久性/可恢复性），建议一起排期。

---

### N2 关闭曲间休息的段位，换曲期间没有遮罩，也没法放弃 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Playback/DanChallengeService.cs:202`；`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCourseOverlay.cs:151-202`、`:225`、`:241`
- **证据**：
  ```csharp
  // DanChallengeService.cs:200-203（休息关掉就完全没有 BetweenSongs 阶段）
  else
  {
      SongNumber++;
      if (Definition.RestEnabled && Definition.RestSeconds > 0) await RestBetweenSongs(token);
  }
  ```
  ```csharp
  // DanCourseOverlay.cs:171-186（只有 _restShown 时才给换曲加遮罩）
  case DanPhase.StartingSong:
      if (previous == DanPhase.Playing && service.SongNumber == 1) { ... }
      else if (_restShown) SetLoading("正在载入第 " + service.SongNumber + " 首…");
      break;
  case DanPhase.Playing:
      if (_restShown) SetLoading("正在进入第 " + service.SongNumber + " 首…");
  ```
  ```csharp
  // DanCourseOverlay.cs:225,241（返回键与放弃都只在休息屏上有效）
  if (_preview || !_restShown) return;
  ...
  if (service.Phase != DanPhase.BetweenSongs) return;
  ```
- **触发**：编辑器里关掉「曲间休息」（`_restEnabled=false`，或把 `restSeconds` 设为 0），跑一套 2 首以上的段位，在第 1 首结束到第 2 首开始的这段准备时间里（`LeaveSongAsync` → `StartSong` → `PlayService.StartAsync`：读谱面、注册音乐、`PrepareChart` 在 worker 上跑，再加上 `_surface.EnterCore()` 的 `LoadScene`）。
- **影响**：这段时间 `DanChallengeService` 处于 `StartingSong`，旧 Core 场景还在（`Exit()` 只做了 `LiveViewExt.OnUnload` 与 `StopAll`，场景要等 `LoadScene` 才换），而 `DanCourseOverlay` 因为 `_restShown == false` 什么都不画，玩家看到的是上一首已经结束、元素被卸载的画面；同时返回键、`放弃挑战`（只在休息屏的按钮上）、暂停卡（live 控制器已 Exit）三条退出路径全部不可用。配合 `allowPause=false` 就是「除了杀进程没有别的出路」。窗口通常不到一秒，但在慢设备 + 大音频上会被拉长，且失败/卡住时不会自愈。
- **置信度**：高（三处代码路径都是确定性的）；窗口长短需要真机测量。
- **建议**：把 `StartingSong` 的换曲遮罩从「`_restShown`」改为「`SongNumber > 1`」，并让 `StartingSong` 也能取消（`Cancel` 走 `Quit`）。

---

### N3 确认导入换代生效后金币对账抛 IO，界面却说「本机档案保持原样」 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Backup.cs:177-187`；`PlayerProfileStore.Coins.cs:163-180`、`:187-200`；`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:832-839`
- **证据**：
  ```csharp
  // Backup.cs:183-187（换代在 ReadCoins 之前）
  History.TransferPendingTo(_preparedHistory);
  ActivateHistory(previewId, _preparedHistory, _preparedSummaries);
  ForgetPreview();
  ReadCoins();                       // ← 这一句可能抛
  ```
  ```csharp
  // Coins.cs:174-177, 197-200（ReadCoins 内部会写盘，失败抛 IOException）
  ResetUnownedGoods(next);
  AtomicFile.WriteAllText(SpendingPath, JsonConvert.SerializeObject(next));
  ...
  if (_liveSettings.Save(settings)) return;
  settings.LiveBackgroundId = stage; settings.UiThemeId = theme;
  throw new IOException("无法保存默认背景和主题。");
  ```
  ```csharp
  // ProfileScreen.cs:832-839（catch 假定「什么都没切换」）
  catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
  {
      // Nothing switched; the same preview can be confirmed again.
      ...
      ShowToast("合并没有写入，本机档案保持原样，可以再试一次");
  ```
- **触发**：确认导入时 `ActivateHistory` 已成功，紧接着 `ReadCoins()` 里因为（a）`ResetUnownedGoods` 发现选中的背景/主题不再有兑换凭据且 `LiveSettingsStore.Save` 失败，或（b）写 `spending.json`/`profile.json` 时磁盘写入失败（磁盘满、无权限）而抛 `IOException`/`UnauthorizedAccessException`。
- **影响**：注释与提示都写着「Nothing switched / 本机档案保持原样」，但此刻 `_directory` 已经指向新档案、`History`/`Summaries`/`_cachedDan` 已经换代，`archives/active` 指针也写过了。玩家按提示「再试一次」会拿同一个 preview 再确认一次——而 `RequirePreview` 已经因为 `ForgetPreview()` 抛 `InvalidOperationException`（"Unknown backup preview."），于是落到 `ProfileScreen.cs:821-831` 的「本机档案在预览之后有变化，请重新选择备份」，体验完全对不上。中间态还可能留下「档案已换、金币未对账」的不一致（下次 `ReadCoins` 会重试对账，最终一致，但当时余额、已购头像/背景的显示是旧的）。
- **置信度**：高（顺序与文案都逐行确认）；触发条件是写盘失败，属低频。
- **建议**：把 `ReadCoins()` 移到换代之前（或包一层 try 只记日志），并在失败时不声称「没有写入」。

---

### N4 段位编辑器选一首没算过哈希的歌，会在主线程对整首音频做 SHA-256 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanEditorPanel.cs:524-532`；`Assets/Game/Runtime/OpenSekai/App/Playback/DanLibrarySong.cs:47-62`、`:75-96`、`:102-124`
- **证据**：
  ```csharp
  // DanEditorPanel.cs:524-527（按钮回调里同步走完，没有任何 await/后台预热）
  private void PickLibrarySong(SongPackageItem item)
  {
      string reference;
      try { reference = DanLibrarySong.ReferenceFor(item); }
  ```
  ```csharp
  // DanLibrarySong.cs:55 → 92-95（缓存未命中就整文件哈希，注释自己写了代价）
  string audioHash = AudioHashOf(item.Entry.AudioPath);
  ...
  /// Hashing a song takes over ten milliseconds on a mid-range phone
  if (_audioHashes.TryGetValue(path, out var known) && known.Length == length && known.Written == written) return known.Hash;
  string hash = SongPackageHash.Compute(path);
  ```
  ```csharp
  // DanLibrarySong.cs:113-122（预热只覆盖「已经在段位里被引用」的曲目，不是曲库全部）
  foreach (SongPackageItem item in manager.LoadItems())
      if (IsCandidate(item) && keys.Contains(item.ScoreKey)) paths.Add(item.Entry.AudioPath);
  ```
- **触发**：新建/编辑段位 → 从曲库添加 → 选一首**从未被任何段位引用过**的曲包（`_audioHashes` 以路径 + 长度 + 写入时间为键，只有 `DanScreen.WarmSongLookups` 预热过既有段位的曲目）。
- **影响**：`SongPackageHash.Compute` 在点击回调里同步读完整个 `AudioPath` 并算 SHA-256——期间主线程停帧，从点行到行被填进列表之间卡一下；每选一首**从未被段位引用过**的歌都重来一次（第二首起命中 `_audioHashes` 缓存）。`DanLibrarySong.cs:70-74` 的注释自己承认「a course page asks for every one of its songs each time it opens / Hashing a song takes over ten milliseconds on a mid-range phone」，而编辑器这条路径连「已有段位的预热」都拿不到。这一步本身是必要的（引用格式里带音频哈希，用来防「同名不同版本」），问题只在它落在 UI 线程且不可取消。
- **置信度**：中（同步哈希本身确定；具体卡顿时长未实测，属于「必然发生、幅度未知」）。
- **建议**：`ReferenceFor` 拆成异步版本（`Task.Run` 哈希 + 取消），或打开 picker 时对 `_matches` 里的候选做一次 `WarmAudioHashes` 预热。

---

## 我方独有（peer/D.md 未覆盖，交对方复核）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 禁止暂停的段位课程在失去焦点时不暂停，谱面继续跑 | `DanDefinition.cs:68`、`DanEditorPanel.cs:133`、`SoloLiveController.cs:386` |
| 2 | P3 | 段位页「返回箭头」与「硬件返回键」行为分叉（卡片打开时按箭头会退出整个段位分区） | `DanScreen.cs:317`、`DanScreen.cs:265`、`DanView.cs:86` |
| 3 | P3 | 休息界面每帧重设倒计时 TMP 文本（每帧字符串分配 + 网格重建） | `DanCourseOverlay.cs:403`、`DanCourseOverlay.cs:230` |
| 4 | P3 | 段位多曲流程、结算交接没有自动化测试 | `Assets/Tests/EditMode/App/Dan*Tests.cs`、`Assets/Tests/PlayMode/LibrarySmokeTests.cs` |
| 5 | P3 | 课程结束后 `DanCourseOverlay` 仍常驻 DontDestroyOnLoad 并持有缩略图/纹理缓存 | `DanCourseOverlay.cs:86`、`:514`、`:677` |

补充说明（便于对方复核优先级）：
- 第 1 条是我方唯一一条 P2 且**能力面最大**的：`AllowPause == false` 把「玩家主动暂停」和「系统强制暂停（失焦）」一起关掉了，而 `SoloLiveController.cs:377-383` 的注释明确写了通知栏这类场景必须停。它和 peer 的 N2 是同一族（段位的退出/暂停能力缺失），但触发面不同，不合并。
- 第 2 条是新页面自己的两条返回路径不一致，属「同一现象两个入口行为不同」，我方判 P3（误操作代价是丢一次编辑草稿）。
- 第 4 条是覆盖缺口，不是缺陷；如果对方只关心代码缺陷可跳过，但它解释了 N1 这类「多写一条记录」为什么没被回归网拦住。

---

## 复核方法与已知局限

- 所有行号均回到 HEAD 源码确认；peer 引用的行号（`ProfileBackupArchive.cs:44-47`、`RankingHistory.cs:124,136`、`Deletion.cs:49,58-73,111-139`、`Backup.cs:121-142,237-241`、`Coins.cs:163-180`、`AtomicFile.cs:14-42`）与我在源码里看到的实际位置一致，没有发现引用错位。
- I2、I4 的**后果**依赖「窗口内断电/写盘失败」，只能静态确认机制，无法静态确认发生频度；I3 与 N1 是确定性触发（给定文件损坏/给定操作序列），我方判高置信度。
- 我没有复核 peer 报告中不属于模块 D 的条目，也没有读 `docs/plans/code-review-2026-12-02.md` 的其余章节（只用了 `.review/peer/D.md` 的摘录）。
- 本轮仍未运行 Unity、未构造损坏存档、未在 Android 上验证失焦与导入失败，因此四条「确认」都只到「代码路径确定」这一层，最后一公里建议由能跑真机的人补。
