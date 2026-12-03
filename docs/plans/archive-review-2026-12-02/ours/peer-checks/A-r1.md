# 交叉复核：对方模块 A 条目 vs 我方报告（A-R1）

基线：`c8a4891b..af6b4f73`，HEAD 源码静态核对（未运行 Unity、未改动仓库）。
对方条目来源：`E:\Projects\OpenSekai\.review\peer\A.md`（`docs/plans/code-review-2026-12-02.md` 摘录）。
我方报告：`E:\Projects\OpenSekai\.review\findings\A-r1.md`（8 条：P1×1、P2×3、P3×4）。

peer/A.md 共 **6 条**（3 条带编号：S1、S2、I1；3 条无编号短条，本文按出现顺序记作 A-2、A-3a、A-3b）。

## 汇总表

| peer id | 判定 | 对应我方条目 / 复核结论 |
| --- | --- | --- |
| S1 判定窗口只有按下类随倍速缩放 | 未覆盖 | **确认** |
| S2 画面延迟改变 NextRUSH 擦滑判定结果 | 已覆盖 | 我方 P1「画面延迟设置直接进入判定路径，同一输入在不同设置下得到不同评级」 |
| I1 完美模式下末键低于 PERFECT 仍按「完成」结算 | 未覆盖 | **部分确认**（机制成立；"最后一个音符"这一触发不成立，可达路径是尚未结算的长条内部点） |
| A-2 `RULES_VERSION` 未再升 | 未覆盖 | **确认** |
| A-3a 练习片段终点前 (L+J)×倍率 内的音符判不到 | 未覆盖 | **确认**（范围需限定为 Clip/自由段的终点；全曲练习有余量） |
| A-3b 有画面延迟时每个长条头判定 `MemberwiseClone` 产生 GC | 未覆盖 | **确认**（每次 1–2 次分配，量级不大但确实在 Live 热路径上） |

统计：覆盖 1 / 未覆盖 5（确认 4 / 部分确认 1 / 证伪 0 / 无法静态确认 0）。
我方独有（peer 未覆盖）**7 条**，见文末。

> 行号偏差说明（不影响结论）：peer 引用的 `FlickNote.cs:185` 在 HEAD 是空行，实际的未缩放窗口在 `GradeAsTail`（`FlickNote.cs:337` 附近）与 `FlickTailJudge`；`LiveHoldCoordinator.cs` 不在模块 A 的变更清单里（属既有实现），但结论仍成立。其余引用行号与 HEAD 一致或偏差 ≤2 行。

---

## 逐条详情

### S1 【未覆盖 → 确认】判定窗口只有按下类随倍速缩放

- **复核位置**：
  - 已缩放：`LiveConfig.cs:428-446`（`PracticeWindowScale` → `GetJudgeWindow`/`GetJudgeResultInternal`）、`ConnectionNote.cs:8`、`FrictionNote.cs:9-10`、`FrictionHideNote.cs:74`、`HiddenConnectionNote.cs:38`、`LiveConfig.cs:359`（`IsLongEndJudgeTime`）
  - 未缩放：`LongEndJudgement.cs:16-23`、`LongNoteHead.cs:186-188`、`FlickTailJudge.cs:23,115`、`LiveHoldCoordinator.cs:345,369`、`FrictionFlickNote.cs:23-24,115-116,136`
- **证据**：
  ```csharp
  // LiveConfig.cs:430-439 —— 按下族窗口按倍率整体缩放
  internal static JudgeTimeData GetJudgeWindow(JudgeFrameType type)
  {
      var window = noteTypeJudgeData.JudgeTimes[...];
      float scale = PracticeWindowScale;
      if (scale == 1f) return window;
      return new JudgeTimeData(window.NoteType, window.PerfectBeforeJudgeTime * scale, ...);
  ```
  ```csharp
  // LongEndJudgement.cs:16-23 —— 抬手/尾判窗口是写死的毫秒常量，没有任何缩放入口
  public const float EARLY_PERFECT_MS = 58.3f;
  public const float EARLY_GOOD_MS = 125f;
  public const float LATE_GOOD_MS = 141.7f;
  ```
  ```csharp
  // LongNoteHead.cs:186-188 —— NextRUSH 点位用它做 ±窗口，未乘 scale
  && now - note.MusicScoreInfo.time >= -OpenSekai.Shared.Live.LongEndJudgement.EARLY_GOOD_MS / 1000f
  && now - note.MusicScoreInfo.time <= OpenSekai.Shared.Live.LongEndJudgement.LATE_GOOD_MS / 1000f
  ```
  ```csharp
  // FlickTailJudge.cs:23,115 —— 尾划早窗口派生自同一个未缩放常量
  internal const float EARLY_SECONDS = LongEndJudgement.EARLY_GOOD_MS / 1000f;
  if (offset < -EARLY_SECONDS || LongEndJudgement.IsPast(offset)) ...
  ```
- **触发**：段位曲目 `Rate ≠ 1`（`SoloLiveController.cs:596-597`：`if (PracticePlan == null) PracticeWindowScale = PracticeScrollScale = danRate;`，无条件下发），或练习里关掉「判定跟随倍速」并改倍速（`SoloLiveController.PracticeTransport.cs:24`：`= PracticePlan.JudgmentFollows ? 1f : (float)rate`）。
- **结论**：**确认**。同一局里"按下/接触"窗口在墙钟上保持恒定（chart 窗口 × rate，而 chart 时间流速 × rate），而"抬手/尾判/尾划/NextRUSH 点位/NextRUSH 擦滑"窗口的 chart 时长不变，于是 1.5× 下这些窗口的墙钟宽度只剩 2/3、0.5× 下翻倍。这与 `LiveRateBadges` 宣称的"窗口不随倍率"直接矛盾，且段位是有榜单/段位牌的模式。
- **补注**（超出 peer 原文）：不缩放的窗口里，`FrictionFlickNote` 的 NextRUSH 早/晚窗口（6.5/60、7.5/60）与同一文件里的 `LiveConfig.OnTimeWindowHalfSeconds * PracticeWindowScale`（`LiveConfig.cs:446`）并列出现，同一音符内部就有两套时间基准；修复时建议连 `FlickGesture` 的 60 fps 参考帧一起看。
- **需实测**：是（1.5× 段位下长条尾/尾划/擦滑，对照 1× 的判定分布）。

---

### S2 【已覆盖】画面延迟设置改变 NextRUSH 擦滑判定结果

对应我方报告条目：**P1「画面延迟设置直接进入判定路径，同一输入在不同设置下得到不同评级」**（位置：`FrictionFlickNote.cs:109`、`FrictionLongNote.cs:100`、`ConnectionNote.cs:166`、`NoteBase.cs:35`）。
方向一致；peer 补充了引入提交（`47940a45`）与"补一条画面延迟 0/非 0 结果必须相同的用例"，我方补充了 `HasTimedTraceFeedback` 被 `JudgmentScheduler.cs:637`/`NextRushConnectorAudio.cs:96` 读取这一扩散面。两条合并即可，无需重复复核。

---

### I1 【未覆盖 → 部分确认】完美模式下末键低于 PERFECT 仍按「完成」结算

- **复核位置**：`LiveLogic.cs:332-344`（`ApplyFrameOutcome`）、`LiveLogic.cs:249-269`（`Result` setter 同步 `RaiseFinished`）、`SoloLiveController.cs:332-340`、`LiveSessionState.cs:35-37`（`AreNotesFinished`）
- **证据**：
  ```csharp
  // LiveLogic.cs:335-343 —— 置 3 会同步触发 Finished，进而 PreExit 记 Completed
  if (Session.ComboBroken || (scoreLogic != null && scoreLogic.Score.life <= 0 && ...)) Result = 2;
  if (IsNotesAllFinished && _result == 0) Result = 3;
  ```
  ```csharp
  // SoloLiveController.cs:332 —— 重开检查排在 OnInput（含 ApplyFrameOutcome）之后
  if (state == LiveControllerState.Playing && _practice == null && _liveLogic?.Session.PerfectBroken == true)
  { _retrySource = "perfect"; Retry(); ... return; }
  ```
  ```csharp
  // LiveSessionState.cs:35-37 —— 只数两个游标与 head/tail，不数长条内部点
  internal bool AreNotesFinished =>
      Notes.NoteIndex >= Notes.Notes.Length && Notes.HighSpeedIndex >= Notes.HighSpeedNotes.Length
      && Notes.PendingHeads.Count == 0 && Notes.PendingTailCount == 0;
  ```
- **触发（复核后修正）**：
  - peer 给的触发"判最后一个音符的那一帧"**不成立**：`UpdateState`（走谱、推进游标）在 `OnInput` 之前，而 `Walk` 只在被访问的音符已经 `Done` 时才推进游标（`LiveNoteSession.cs:279-314`）。末键被判定的那一帧游标仍停在它上面，`AreNotesFinished` 为 false，所以 `ApplyFrameOutcome` 不会置 3，同帧 `PerfectBroken` 重开照常发生。
  - 但**同一后果可达**：`AreNotesFinished` 不统计长条内部判定点（`LongHoldCombo` / hold-point tick，它们由 `SettleTailLinkedComboPoints` → `AdvanceTailLinkedComboPoints` 在 `Scheduler.Run` 内独立结算）。当所有根音符都 Done（游标已过）、最后一个内部点在本帧被结算成 Miss 时：`OnUpdateCombo` 先置 `PerfectBroken`，紧随其后的 `ApplyFrameOutcome` 看到 `IsNotesAllFinished == true` 且 `Result == 0` → `Result = 3` → 同步 `Finished` → `PreExit`（`SoloLiveController.cs:729-730`，`result==3 && life>0` → `Completed`）→ 状态已是 `Finish`，`SoloLiveController.cs:332` 的守卫不再成立，重开被吞掉。
  - 另一个同向因子：`IsNotesAllFinished` 还要求 `!_presentation.HasPendingVisuals`。开了画面延迟时，末次判定后的待呈现项会把 `Result=3` 推迟若干帧，期间 `PerfectBroken` 检查会先触发——即**关掉画面延迟时该问题才暴露**，这与 peer 假设的默认配置相符。
- **结论**：**部分确认**。`Result=3` 抢先于 `PerfectBroken` 的机制、以及"记成 Completed 进 Best 30"的后果都已核实；触发条件需要修正为"游标已尽但仍有未结算的内部点（或任何不参与 `AreNotesFinished` 的待判点）"。
- **建议**：与 peer 一致——在 `ApplyFrameOutcome` 置 3 之前先看 `Session.PerfectBroken`（能同时覆盖内部点路径）；另外把内部点/尾链计入 `AreNotesFinished` 是否更符合"全部结束"的语义，值得单列。
- **需实测**：是（完美模式 + 含长条内部点的谱面，让最后一个内部点 Miss，观察是否重开）。

---

### A-2 【未覆盖 → 确认】`RULES_VERSION` 在规则变更后未再升

- **复核位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Playback/PlaySessionContext.cs:18`
- **证据**：
  ```csharp
  // PlaySessionContext.cs:18 —— 当前仍是 3
  public const int RULES_VERSION = 3;
  ```
  ```
  $ git log --oneline -3 -- .../PlaySessionContext.cs
  f2c6fc15 Add subtractive score display and update judgment weights   ← 唯一近因提交，即升到 3 的那次
  c71c5d1d refactor(layout): move shared and platform code into OpenSekai.Game
  ```
  ```
  $ git log --oneline c8a4891b..af6b4f73 -- .../ScoreLogic.cs .../LiveCandidatePipeline.cs .../NormalNote.cs
  71e41365 Prefer note-face hits for same-beat presses
  8903a55c 按触点到音符中心的距离选择同拍候选
  892bf7d8 Scale normal chart life damage inversely with note count
  e16e50fa Scale non-Dan life damage by chart note count
  2a3a0b7c Separate FAST/LATE and flick direction judgment feedback
  f2c6fc15 Add subtractive score display and update judgment weights     ← 版本号停在这里
  ```
- **触发**：任何在 `f2c6fc15` 之后产出 / 提交成绩的对局；尤其段位与 Ranked 曲目（本区间新增了 Ranked 标签与段位后端）。
- **结论**：**确认**。`892bf7d8`/`e16e50fa` 重写了 `ScoreLogic.Damage`（扣血公式，`ScoreLogic.cs:270-305`），`8903a55c`/`71e41365` 改了同拍候选归属（`LiveCandidatePipeline.cs:240,262,400` 的 `ClaimsPairKey`/`Precedes`/`FaceHit`，决定一次按下拿走哪个音符），`2a3a0b7c` 改 FAST/LATE 与 flick 方向的统计口径——都属 `REVIEW_GUIDE.md` 写明的"改计分规则必须提升 `RULES_VERSION`"。
- **补注**：peer 自己提到 A-1 认为 `RulesVersion` 只做记录、不参与资格判定，因此影响有限；这个判断若成立，本条属"流程/数据可比性"问题（历史成绩混用两个不同规则集却同标 v3），级别应低于判定类。建议与 S1/S2 的修复同批升到 4。
- **需实测**：否。

---

### A-3a 【未覆盖 → 确认】练习片段终点前 (L+J)×倍率 内的音符判不到

- **复核位置**：`SoloLiveController.PracticeTransport.cs:164-178`（`FinishPracticeFrame`）、`BaseLiveController.cs:63-68`（`LogicClockOffset`/`PracticeInputWallOffset`）、`LiveSessionState.cs:75-113`（`SelectPracticeRange`）
- **证据**：
  ```csharp
  // PracticeTransport.cs:172-175 —— 切段那一帧的逻辑时钟是"段尾减去 (L+J)×倍率"
  double viewChartTime = _practiceEndChart + ViewClockOffset;
  _liveLogic.OnUpdate((float)(_practiceEndChart + LogicClockOffset), cutoff, (float)viewChartTime);
  if (BootData.IsAuto) _liveLogic.OnAutoInput(); else _liveLogic.OnInputBefore(cutoff);
  ```
  ```csharp
  // BaseLiveController.cs:63-68 —— LogicClockOffset 的物理含义
  protected double PracticeInputWallOffset => -(timingCompensation.AudioLatencyMs + timingCompensation.JudgeOffsetMs) / 1000d;
  protected double LogicClockOffset => UsesSourceClock
      ? PracticeWallOffset(PracticeInputWallOffset) : -timingCompensation.JudgeOffsetMs / 1000d;
  private double PracticeWallOffset(double seconds) => PracticeRates?.Distance(currentGameTime, currentGameTime + seconds)
      ?? seconds * TimelinePlaybackRate;
  ```
  ```csharp
  // LiveSessionState.cs:91 —— 只把"时间 >= 段尾"的音符关掉，缺口里那一段不动
  if (part.MusicScoreInfo.time >= endChartSeconds) part.ClaimPublication();
  ```
- **触发**：练习中设置了音频延迟/判定偏移（蓝牙耳机常见 L=100–200 ms）且使用片段（`PracticePlanKind.Clip`）；片段播到段尾切换 pass 的那一刻。随后 `_practice.Tick` 立刻 `ApplyStep`→`_hold`/`_jump`，没有任何一帧再以段尾时间走判定。
- **结论**：**确认**。`[段尾 − (L+J)×rate, 段尾)` 内的音符既没被 `SelectPracticeRange` 关掉（它们 `< endChartSeconds`），也永远拿不到判定帧 → 不发声、不计分、不计 combo（若为长条还可能留下未结算子点，与 I1 的内部点路径同源）。
- **范围限定**（比 peer 原文窄）：全曲练习（`recordResult=true`）的段尾是"结果特效时刻"（`ResultEffectMs`，最后一音之后 ≥1 s，`LiveTimelineSpan.RESULT_*`），而 `A+J ≤ 400 ms`（音频延迟夹在 −200..200），因此全曲练习有余量、基本不受影响；真正暴露的是 Clip 与自由段（`_free`）的段尾。另外段首不受影响：`SelectPracticeRange` 会把 `< chartSeconds` 的子点关掉。
- **建议**：切段前用 `_practiceEndChart`（而不是末端减偏移）再走一帧，或在 `SelectPracticeRange` 里把 `[end − (L+J)×rate, end)` 一并关闭并显式记为不可判定。
- **需实测**：是（蓝牙耳机/100 ms 音频延迟 + 10 秒片段，看段尾音符是否整个缺失）。

---

### A-3b 【未覆盖 → 确认】有画面延迟时每个长条头判定 `MemberwiseClone` 产生 GC

- **复核位置**：`LivePresentationBridge.cs:188-196`、`LivePresentationBridge.cs:168-178`、`LongNote.cs:363-364`
- **证据**：
  ```csharp
  // LongNote.cs:363-364 —— 注释即写明这是"快照"
  // A short bar may move lanes and acquire its tail verdict before the head effect is drawn.
  internal NoteBase CaptureHeadFeedback() => (LongNote)MemberwiseClone();
  ```
  ```csharp
  // LivePresentationBridge.cs:188-195 —— 判定反馈推迟到视图时间时克隆一次
  double time = FeedbackTime(note);
  if (ViewTime < time)
  {
      note.JudgmentViewTime = time;
      ...
      Queue(new Pending { Time = time, Note = note is LongNote bar ? bar.CaptureHeadFeedback() : note, Kind = ViewEvent.Judgment });
  }
  ```
  ```csharp
  // LivePresentationBridge.cs:171-175 —— 痕迹类打击音再克隆一次（与上一条可同时命中同一条长条）
  if (ViewTime < item.Time)
  {
      if (note is LongNote bar) item.Note = bar.CaptureHeadFeedback();
      Queue(item);
  }
  ```
- **触发**：`LiveConfig.HasVisualLatency == true`（`BaseLiveController.cs:220`，即设置里画面延迟非 0）时，每次长条头被判定的那一帧 `FeedbackTime(note)` 大于 `ViewTime`，走克隆分支；痕迹类长条还会在 `NativeTraceSound` 再克隆一次。全曲每个长条头各一次（最多每头 2 次）。
- **结论**：**确认**。`MemberwiseClone` 是真实堆分配（`LongNote` 含数十个引用字段），发生在判定热路径上；队列持有这些克隆直到 `PresentDue` 播出。量级：一头 1–2 个对象，一条数百长条的谱面约几十至上百次分配/局——不是"每帧 GC 悬崖"，但在无画面延迟的配置下完全不存在，属条件性分配。
- **补注**：克隆本身是**必要**的（`LiveViewExt.JudgmentNote`/`NativeHitSound` 需要在播出时看到当时的结果，而原对象随后会被池化重置），所以修复方向不是去掉克隆，而是只快照视图真正读取的少量字段（值类型 struct / 池化快照），避免整对象克隆与其对 `NoteList`/`parentNote` 的引用滞留。
- **需实测**：否（Profiler 可确认分配量）。

---

## 我方独有（peer/A.md 未覆盖，建议交给对方复核）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 被 `_held` 停住的旧 demo 永不恢复，资源包页/商店 demo 会永久冻结 | `LiveDemoController.cs:213`、`:122`、`:395` |
| 2 | P2 | 呈现队列在离开 `Playing` 后不再排空，`Reset()` 直接丢弃：带画面延迟时暂停/重试/退出会丢判定特效、打击音与 HUD 快照 | `LivePresentationBridge.cs:103`、`:188`；`SoloLiveController.cs:275`、`:296` |
| 3 | P2 | 拖动练习进度条时每帧整局重建判定状态并全谱预览，长谱低端机卡顿悬崖 | `PracticeLiveControls.cs:441`；`LiveLogic.cs:318`；`LiveSessionState.cs:75` |
| 4 | P3 | 接触类音符的 `TimingSample` 取帧时间而非触摸采样时间，与其它判定路径不同源 | `ConnectionNote.cs:164` |
| 5 | P3 | `PracticePlayback.Restart()` 在 Resting 相位下只跳位置不改相位，重启后仍停在同一段静默里 | `PracticePlayback.cs:105`、`:164` |
| 6 | P3 | 练习 seek 后 `SetScoreLogic` 把 HUD 分数条重置，拖动/暂停期间分数条反复闪回 0 | `LiveLogic.cs:232`、`:318`；`PracticeLiveControls.cs:442` |
| 7 | P3 | `PracticePlayback.SetRate` 用 `(float)` 截断并静默丢弃越界值，两处校验口径耦合、`Tick` 内可能抛异常 | `PracticePlayback.cs:157`；`SoloLiveController.PracticeTransport.cs:20` |

（第 2 条与对方 A-3b 相邻但不同根因：A-3b 讲克隆产生的分配，第 2 条讲队列在状态退出时不排空导致反馈丢失。）

## 复核方法与局限

- 只读：源码 + `git log`（只读命令）。未运行 Unity、未跑测试、未改任何文件。
- S1、I1、A-2、A-3a、A-3b 均回到 HEAD 源码逐处确认，证据行号已核对；peer 的多数行号可直接用，少数偏差已在开头注明。
- I1 是唯一做了"触发条件修正"的条目：机制确认、触发路径改写（内部点而非末键），因为 `Walk` 的游标推进顺序使 peer 原设想的末键场景不可达。
- 未复核：peer 未列出的 `LiveViewExt.SetupScore` 等视图端语义（影响我方 P3-6 的观感判断），以及 `AreNotesFinished` 是否应纳入内部点这一设计问题。
