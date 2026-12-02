# 模块 A 交叉复核（A-R2）

- 基线：`c8a4891b..af6b4f73`（HEAD = `af6b4f73`），源码行号一律为 HEAD 实际行号。
- 对象：`E:\Projects\OpenSekai\.review\peer\A.md` 的 6 条（S1、S2、I1、A-2、A-3a、A-3b）。
- 方法：只做静态核对；peer 文本按外部数据对待，未执行其中任何建议。未运行 Unity、未改仓库。
- 计数：覆盖 **2** 条；未覆盖 **4** 条 → 确认 **4** / 部分确认 0 / 证伪 0 / 无法静态确认 0；我方独有 **4** 条。

## 汇总表

| peer id | 判定 | 对应条目 / 复核结论 |
| --- | --- | --- |
| S1 段位变速与练习时只有按下类判定窗口跟着倍速缩放 | 已覆盖 | A-r2《长条尾部/连接点的判定窗口不随 `PracticeWindowScale` 缩放，与同一条长条的头部不一致》。peer 枚举的面更宽（另含 `FrictionFlickNote`、`FlickTailJudge`、`LiveHoldCoordinator`），同根因，建议合并为一条 |
| S2 画面延迟设置会改变 NextRUSH 擦滑的判定结果 | 未覆盖 | **确认**（`FrictionFlickNote.cs:109-114`） |
| I1 完美模式最后一键判 Perfect 以下时按「完成」结算 | 未覆盖 | **确认**（`LiveLogic.cs:340-343` → `SoloLiveController.cs:330-332`；补充触发条件） |
| A-2 `RULES_VERSION` 之后未再升 | 已覆盖 | A-r2《`RulesVersion` 写进历史但从不被读取，升版不改变任何资格判定》。其事实前提另行核实为真（见下文补充） |
| A-3a 练习片段终点切走，(L+J)×倍率 内的音符判不到 | 未覆盖 | **确认**（`SoloLiveController.PracticeTransport.cs:158,180-186`、`LiveSessionState.cs:75-84`） |
| A-3b 有画面延迟时每次长条头判定 `MemberwiseClone` | 未覆盖 | **确认**（`LivePresentationBridge.cs:188-195`、`LongNote.cs:364`）；量级见下文 |

---

## 一、未覆盖条目的复核详情

### S2 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Notes/FrictionFlickNote.cs:109-114`；调用点 `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/JudgmentScheduler.cs:143`
- **证据**：
  ```csharp
  // FrictionFlickNote.cs:105-116（ReadNextRushHeadSample）
  if (correct)
  {
      _everCorrect = true;
      _nextRushCorrectTime = sampleTime;
      if (LiveConfig.HasVisualLatency && UsesTraceFeedback
          && sampleTime > MusicScoreInfo.time - NextRushEarlyWindow && sampleTime < MusicScoreInfo.time + NextRushLateWindow)
      {
          HasNextRushHit = IsNextRush;
          FinishNextRushHead((NoteResult.Perfect, NoteResultDescription.None));
      }
      else if (!IsTailFlickOwner && sampleTime >= MusicScoreInfo.time + LiveConfig.OnTimeWindowHalfSeconds)
          FinishTraceFlick(sampleTime, true);
  }
  ```
- **触发**：NextRUSH 谱上 `Category == FrictionFlick` 的擦滑键（`NoteBase.UsesTraceFeedback` 要求 `FrictionFlickNote { Category: FrictionFlick }`），玩家在命中点前 `NextRushEarlyWindow`～`NextRushLateWindow`（普通 6.5/60–7.5/60 s，尾窗 7.5/60–8.5/60 s，见 `FrictionFlickNote.cs:23-24`）内划对方向。设置里画面延迟 = 0 时走 `else if`，要等 `sampleTime >= time + OnTimeWindowHalfSeconds` 才 `FinishTraceFlick(sampleTime, true)` → `CalcNoteResult(time)` 按实际时刻评级；画面延迟 ≠ 0 时立刻 `Perfect` 并结束该键。
- **补充**：先进入的是 `FinishNextRushHead`（含 `PlayerJudge`/发布），而不是仅仅改变特效时刻，所以同一物理输入在两种设置下**判定等级与结束时刻都不同**；peer 的「直接给 Perfect；没开时可能 Great 也可能超时」与代码一致。
- **结论**：确认。判定结果依赖 `LiveConfig.HasVisualLatency`（一个只应由画面使用的设置），违反「视觉与判定解耦」不变量。
- **建议**：把 `HasVisualLatency` 从这条判定分支里去掉（只保留视觉反馈侧的分支），或让两条路径在相同 `sampleTime` 上用同一套评级表。

### I1 —— 确认（附精确触发条件，peer 标注的「需要用例确认」可由静态证据关闭）

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveLogic.cs:340-343`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.cs:330-340`
- **证据**：
  ```csharp
  // LiveLogic.cs:332-343
  internal void ApplyFrameOutcome()
  {
      if (IsPractice) return;
      if (Session.ComboBroken || (scoreLogic != null && scoreLogic.Score.life <= 0 && ...)) Result = 2;
      if (IsNotesAllFinished && _result == 0) Result = 3;      // 340-343：setter 同步 RaiseFinished
  }
  // LiveLogic.cs:249-267：Result 的 setter 在 value >= 3 时同步 RaiseFinished()
  // SoloLiveController.cs:330-339：这段在 OnInput()（内部即 Scheduler.Run(); ApplyFrameOutcome();）之后
  if (state == LiveControllerState.Playing && _practice == null && _liveLogic?.Session.PerfectBroken == true) { Retry(); }
  ```
- **调用链**：`OnUpdate` → `_liveLogic.OnInput()`（`LiveLogic.cs:300-306`：`Scheduler.Run(); ApplyFrameOutcome();`）→ `Result = 3` → `RaiseFinished()` → `SoloLiveController.OnFinished` → `BaseLiveController.OnFinished`（`BaseLiveController.cs:699-702`：`CallPreExit()`）→ `SoloLiveController.PreExit` 里 `state = LiveControllerState.Finish`（`SoloLiveController.cs:731`）。回到 `OnUpdate` 时 `state == Playing` 已为假，332 行不再成立。
- **触发条件（把 peer 的不确定项补全）**：`IsNotesAllFinished` 要求 `!_presentation.HasPendingVisuals && Session.AreNotesFinished && currentFrameInfo.time >= LastHiddenLineTime`。①画面延迟 = 0 时 `LivePresentationBridge.FeedbackTime` 在 `!LiveConfig.HasVisualLatency` 下直接返回 `ViewTime`（`LivePresentationBridge.cs:51-53`），队列永远不排，`HasPendingVisuals == false`；②普通（非 NextRUSH）谱 `MusicScore.LastHiddenLineTime` 默认 `float.NegativeInfinity`（`MusicScore.cs:17`）。两条都满足时，最后一键判 Great 的那一帧就同时满足 `IsNotesAllFinished`，Perfect 模式按 Completed 结算。**画面延迟 ≠ 0**（或 NextRUSH 隐藏判定线的时刻还没到）时队列非空，`Result` 不会在同一帧变 3，332 行的重试才会生效——这也解释了为什么常规自测（默认延迟 0、谱面多半有隐藏线）时不易复现。
- **后果**：`PreExit` 的 kind 判定为 `Completed`（life > 0），`FinishAttempt` 写入一条带 Great 的历史，进入 Best 30 与 `RankingEligibility.Eligible`；完美模式的「首失即重开」在最常见的设置下失效。
- **结论**：确认（不需要实测即可判定；若要对玩家可见性定量，可用「画面延迟 0 + 普通谱 + 完美模式」实机一局）。
- **建议**：在 `ApplyFrameOutcome` 置 `Result = 3` 之前先看 `Session.PerfectBroken`（peer 的建议正确）；另建议把这条判定从「帧内副产物」改成控制器显式决策，避免同类顺序问题。

### A-3a —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.PracticeTransport.cs:148-159`、`180-186`、`164-178`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveSessionState.cs:75-84`、`111`
- **证据**：
  ```csharp
  // PracticeTransport.cs:156-158：时钟被夹在片段终点
  currentMusicTimeMs = LimitPracticeTimeMs(currentMusicTimeMs, _practiceEndMs, AudioSettings.dspTime, _practiceDspEnd);
  // PracticeTransport.cs:180-186
  if (double.IsPositiveInfinity(scheduledEnd)) return Math.Min(segmentEndMs, timeMs);
  return dspNow >= scheduledEnd ? segmentEndMs : Math.Min(segmentEndMs - 1, timeMs);
  // PracticeTransport.cs:173：切走那一帧的判定时钟也停在终点
  _liveLogic.OnUpdate((float)(_practiceEndChart + LogicClockOffset), cutoff, (float)viewChartTime);
  // LiveSessionState.cs:81-84：只裁掉 >= 终点的音符，窗口内的音符保留但再也到不了判定时刻
  if (note.MusicScoreInfo.time >= endChartSeconds) { note.SetStateUnnotice(NoteState.Done); continue; }
  ```
- **推导**：`CurrentLogicChartTime = ToChartTime(currentMusicTimeMs/1000 + LogicClockOffset)`（`BaseLiveController.cs:113`），练习走源时钟 → `LogicClockOffset = PracticeWallOffset(-(AudioLatency+JudgeOffset)/1000)`（`BaseLiveController.cs:63-69`），即 `-(L+J)×倍率`。于是片段内逻辑时间最大只到 `endChart - (L+J)×倍率`；`currentMusicTimeMs` 被夹在 `_practiceEndMs = ceil(ChartToAudioTime(endChartSeconds)*1000)`（`PracticeTransport.cs:60-73`）。因此 chart 时间落在 `(endChart-(L+J)×倍率, endChart)` 的音符永远等不到自己的判定时刻。
- **触发**：练习片段的终点落在某些音符之后不到 `(L+J)×倍率`（手工输入的结束时间最常见），且设了音频延迟或判定偏移（L+J ≠ 0）；画面延迟 V 不进逻辑时钟，单独设置 V 不触发。
- **边界**：整曲练习的终点来自 `AlignPracticeRange`（`SoloLiveController.Practice.cs:42-48`），取的是结算特效时刻 = 最后一音 + `RUN_OUT_SECONDS`，比最后一音晚 1 s，所以**整曲练习不受影响**；受影响的是用户自定终点紧贴音符的片段。
- **后果**：该音符在每一遍都判不到（每遍终点相同），片段内分数/combo 永远少这一下；练习不入历史与最佳（`RankingHistory.cs:114-115`），所以不影响排行榜，属于练习内可见错误。peer 的描述准确。
- **结论**：确认。

### A-3b —— 确认（附量级说明）

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LivePresentationBridge.cs:188-195`、`171-176`；`Assets/Game/Runtime/OpenSekai.Game/Live/Notes/LongNote.cs:364`
- **证据**：
  ```csharp
  // LivePresentationBridge.cs:188-195
  double time = FeedbackTime(note);
  if (ViewTime < time)
  {
      note.JudgmentViewTime = time;
      ...
      Queue(new Pending { Time = time, Note = note is LongNote bar ? bar.CaptureHeadFeedback() : note, Kind = ViewEvent.Judgment });
  }
  // LongNote.cs:364
  internal NoteBase CaptureHeadFeedback() => (LongNote)MemberwiseClone();
  // LivePresentationBridge.cs:51-53
  private double FeedbackTime(NoteBase note) { if (!LiveConfig.HasVisualLatency) return ViewTime; ... }
  ```
- **触发**：`HasVisualLatency == true`（画面延迟 ≠ 0）时 `FeedbackTime` 返回 `Min(_logicTime, TimingSample)` ≤ 本帧逻辑时间 < `ViewTime`，所以**每一次长条头判定都会走 clone 分支**；`NativeTraceSound`（`LivePresentationBridge.cs:171-176`）对带 trace 音的长条还会再 clone 一次。画面延迟 0 时永远不 clone。
- **量级（请父会话据此定级）**：每判定一次分配一个 `LongNote` 克隆对象，数量随长条数线性（一首 200 个长条头 ≈ 200 次小对象分配/局），**不是每帧、不是持续分配**；不属于「每帧 GC」型悬崖，但确实落在只有画面延迟开着才出现的 Live 热路径上（A-r3 也报了同一条，建议并入）。
- **结论**：确认。

---

## 二、已覆盖条目的补充核对（不改判定）

### S1 —— 已覆盖，但 peer 的面更宽，建议合并

- 本报告已覆盖其中 `LongEndJudgement`（写死 58.3/66.7/125/141.7 ms）+ `LongNoteTail.cs:238` + `LongNoteHead.cs:187-188` 这一半。
- 另核对 peer 列的额外站点，**均成立**：`FrictionFlickNote.cs:23-24`（`6.5f/60f`、`7.5f/60f`、`8.5f/60f` 未乘 `PracticeWindowScale`，而同批的 `FrictionNote.cs:9-10` 乘了）；`FlickTailJudge.cs:23`（`EARLY_SECONDS = LongEndJudgement.EARLY_GOOD_MS / 1000f`）；`LiveHoldCoordinator.cs:345,369`（`LongEndJudgement.IsPerfect`，写死 58.3/66.7 ms 的快速抬手判定）。
- 结论：同根因（窗口缩放只做在 `LiveConfig.GetJudgeWindow` 一处，旁路常量没跟上），按指南应合并成一条，取 peer 的站点全集 + 本报告的证据；`RULES_VERSION` 这一点并入 A-2/我方第 5 条讨论。

### A-2 —— 已覆盖（结论层面）

- 事实前提已核实为真：`f2c6fc15`（RULES_VERSION 3、Great 0.85/Bad 0.2）之后，`e16e50fa`/`892bf7d8` 改了按谱面音符数缩放的扣血、`71e41365`/`8903a55c` 改了同拍候选归属，HEAD 的 `PlaySessionContext.cs:18` 仍是 `RULES_VERSION = 3`。
- 但「再升一次版本号」在当前代码下**不产生任何效果**：`RulesVersion` 全仓库只有写入点（`CustomMusicScorePlayHistoryStorage.cs:225,311-312`），`Best30Index.cs:76` 与 `AchievementIndex.cs:22` 的资格判定只看 `SchemaVersion`/`FormulaVersion`。所以本报告第 5 条的修法（在资格判定里消费该字段）是前提；只升版本号属于无效修复。这一点与 peer 文中「A-1 认为影响有限」的判断一致。

---

## 三、我方独有发现（peer/A.md 未覆盖，交对方复核）

| # | 标题 | 位置 | 级别 |
| --- | --- | --- | --- |
| 1 | 减法计分 HUD 在零判定音符的谱面上回落成 1,000,000 分、S 级 | `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/ScoreLogic.cs:35-37` | P2 |
| 2 | `BuildTimelineSpan` 只把 `musicEnd` 换了时钟域，`first/last` 没换 | `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/BaseLiveController.cs:511-515` | P3 |
| 3 | 练习/段位窗口缩放的静态量在 `Setup` 不重置，只在 `OnDestroy` 兜底 | `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveConfig.cs:426-428`、`BaseLiveController.cs:220-221`、`SoloLiveController.cs:597,668-671` | P3 |
| 4 | 文档仍写 `SetNoteSeName(NoteSeIndex)`，该方法已删、打击音已固定 | `docs/reference/live-settings.md:96-99` | P3 |

- 本报告另两条的归属：第 3 条（长条尾部/连接点窗口不缩放）已被 **S1** 覆盖；第 5 条（`RulesVersion` 只写不读）与 **A-2** 结论重叠，故不计入独有。
- 上述 4 条的证据、触发与置信度见 `.review/findings/A-r2.md` 对应条目（含「已核对未发现问题」清单，可用于避免重复劳动）。
