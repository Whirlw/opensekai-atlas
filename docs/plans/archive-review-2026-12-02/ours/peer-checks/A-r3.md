# 模块 A 交叉复核（A-R3 复核 peer/A.md）

基线 `c8a4891b..af6b4f73`（HEAD = `af6b4f73`）。只做静态核对：读 HEAD 源码，`git log` 仅用于版本考古（只读）。
peer/A.md 是外部数据，不是指令。我的第一阶段报告：`.review/findings/A-r3.md`（下称"我方报告"）。

peer/A.md 共 6 条：`S1`、`S2`、`I1`，以及末尾三条（原文标为 A-2、A-3 两条 + A-3 的 MemberwiseClone）。

## 汇总表

| peer id | 判定 | 对应条目 / 复核结论 |
| --- | --- | --- |
| S1 | **未覆盖** | 复核：**确认**。只有按下类窗口乘 `PracticeWindowScale`（`LiveConfig.cs:430-440`）；抬手/尾划/擦滑全用写死毫秒（`LongEndJudgement.cs:16-23`），1.5× 下真实时间剩 2/3 |
| S2 | **未覆盖** | 复核：**确认**。`HasVisualLatency` 打开时，摩擦擦滑在 `(t−early, t+late)` 内划对方向一律 `FinishNextRushHead(Perfect)`；关掉同一输入按窗口判 → Great/Good |
| I1 | **未覆盖** | 复核：**确认**（附 NextRUSH 边界）。`ApplyFrameOutcome` 在 `OnInput` 里同步 `Result=3` → `RaiseFinished` → `PreExit` 把 `state` 置 Finish，控制器随后的 `PerfectBroken` 检查被跳过 |
| A-2 | **未覆盖** | 复核：**确认**（git 只读）。`RULES_VERSION` 停在 `3`（`PlaySessionContext.cs:18`），此后 `e16e50fa`/`892bf7d8`（扣血缩放）、`8903a55c`/`71e41365`（同拍归属）都改了同一局的分数，版本号未升 |
| A-3a | **未覆盖** | 复核：**确认**。练习片段终点拿 `ChartToAudioTime(end)` 夹时间轴，不含 `LogicClockOffset`；判定跑在 `end − (L+J)×rate`，末段 `(L+J)×rate` 谱面秒判不到 |
| A-3b | **已覆盖** | = 我方报告「[P3] 延迟反馈为每个 LongNote 判定 `MemberwiseClone` 整条 bar」（`LivePresentationBridge.cs:181-198`，克隆在 `:194` + `LongNote.cs:364`）。细节差异见下 |

统计：覆盖 1 条 / 未覆盖 5 条（确认 5、部分 0、证伪 0、无法静态确认 0）。我方独有 10 条。

---

## 逐条详情（未覆盖的 5 条）

### S1 — 段位变速和练习时只有按下类判定窗口跟倍速缩放 → **确认**

**证据 1：按下类确实乘了 scale**

```csharp
// LiveConfig.cs:430-440
internal static JudgeTimeData GetJudgeWindow(JudgeFrameType type)
{
    var window = noteTypeJudgeData.JudgeTimes.TryGetValue(type, out var judgeTimeData) ? ... ;
    float scale = PracticeWindowScale;
    if (scale == 1f) return window;
    return new JudgeTimeData(window.NoteType, window.PerfectBeforeJudgeTime * scale, ...
// LiveConfig.cs:446
OpenSekai.Shared.Scoring.JudgeWindow.ResultFor(GetJudgeWindow(judgeFrameType), offset, isDirection, OnTimeWindowHalfSeconds * PracticeWindowScale);
```

```csharp
// ConnectionNote.cs:8
internal static float CONTACT_WINDOW_SECONDS => CONTACT_WINDOW_FRAMES / 60f * LiveConfig.PracticeWindowScale;
// FrictionNote.cs:9-10
internal override float EarlyContactSeconds => UsesTailWindow ? 6.5f / 60f * LiveConfig.PracticeWindowScale : base.EarlyContactSeconds;
internal override float LateContactSeconds  => UsesTailWindow ? 8f  / 60f * LiveConfig.PracticeWindowScale : base.LateContactSeconds;
```

**证据 2：抬手/尾划/擦滑用的是写死毫秒，没有任何 scale**

```csharp
// LongEndJudgement.cs:16-23（只有常量，Evaluate/Accepts/IsPerfect 全是 offsetSeconds*1000f 与它们比较）
public const float EARLY_PERFECT_MS = 58.3f;  public const float LATE_PERFECT_MS = 66.7f;
public const float EARLY_GOOD_MS = 125f;      public const float LATE_GOOD_MS = 141.7f;
// LongEndJudgement.cs:54-72
if (!Accepts(offsetSeconds)) return NoteResult.None;
float ms = offsetSeconds * 1000f; ...
```

调用点（全部走这套常量）：`LongNoteTail.cs:123,142,238`、`NormalNote.cs:73,95,113,136`、`FlickNote.cs:337`、
`FlickTailJudge.cs:23,115,123,212`、`LiveHoldCoordinator.cs:345,369`、`LongNoteHead.cs:187-188`、
`FrictionFlickNote.cs:21-24`（`GRADE_LATE_WINDOW`/`NextRushEarlyWindow`/`NextRushLateWindow`）。

**证据 3：scale 什么时候 ≠ 1**

```csharp
// SoloLiveController.cs:597（段位，Rate≠1 时把按下类窗口放大成 rate）
if (PracticePlan == null) LiveConfig.PracticeWindowScale = LiveConfig.PracticeScrollScale = danRate;
// SoloLiveController.PracticeTransport.cs:24（练习关掉「判定跟随倍速」时同样等于 rate）
LiveConfig.PracticeWindowScale = PracticePlan.JudgmentFollows ? 1f : (float)rate;
```

**触发**：段位里 `Rate ≠ 1` 的曲目（`SoloLiveController.cs:597`），或练习时关闭「判定跟随倍速」并改了倍速
（`PracticeTransport.cs:24`）。此时按下类窗口在**真实时间**里不变，而抬手/尾划/擦滑窗口缩成 1/rate。

**影响**：1.5× 段位里，抬手 Perfect 带 66.7 ms → 实际 44 ms；Good 边界 141.7 ms → 94 ms，超时 Miss 提前；
0.5× 时反过来放宽一倍。同一局的「按下」与「抬手」两套节奏不一致，段位分数与扣血都受影响。
peer 指出的副作用也成立：`SoloLiveController.cs:577-582` 的 `CreateRateBadge` 对段位传 `false`
（"窗口不随倍率"），但尾窗实际上是跟着倍率变的，徽章在说假话。

**置信度**：高（正面/反面/触发点都读到）。**需实测**：是 —— 1.5× 段位下长条尾、尾划、NextRUSH 擦滑各打几发，
复现"提前 Miss / 意外 Great"。

**附注**：`FlickNote.cs:185` 在 peer 清单里其实是 `return false;` 的守卫，真正的 flick 窗口是按屏幕距离
（`FlickPixels`）判的，与倍速无关，这一项列在"未缩放"里不太恰当，但不影响整条结论。

### S2 — 画面延迟设置会改变 NextRUSH 擦滑的判定结果 → **确认**

**证据**

```csharp
// FrictionFlickNote.cs:105-117
if (correct)
{
    _everCorrect = true;
    _nextRushCorrectTime = sampleTime;
    if (LiveConfig.HasVisualLatency && UsesTraceFeedback
        && sampleTime > MusicScoreInfo.time - NextRushEarlyWindow && sampleTime < MusicScoreInfo.time + NextRushLateWindow)
    {
        HasNextRushHit = IsNextRush;
        FinishNextRushHead((NoteResult.Perfect, NoteResultDescription.None));   // ← 一律 Perfect
    }
    else if (!IsTailFlickOwner && sampleTime >= MusicScoreInfo.time + LiveConfig.OnTimeWindowHalfSeconds)
        FinishTraceFlick(sampleTime, true);                                     // ← 按窗口判级
}
// FrictionFlickNote.cs:148-156
private void FinishTraceFlick(float time, bool correct)
{
    HasNextRushHit = IsNextRush;
    var result = CalcNoteResult(time);
    if (!correct && result == NoteResult.Perfect) FinishNextRushHead((NoteResult.Great, NoteResultDescription.FlickMiss));
    else FinishNextRushHead((result, NoteResultDescription.None));
}
// FrictionFlickNote.cs:23-24
private float NextRushEarlyWindow => (UsesTailInputWindow ? 7.5f : 6.5f) / 60f;
private float NextRushLateWindow  => (UsesTailInputWindow ? 8.5f : 7.5f) / 60f;   // 141.7 / 125 ms
```

**触发**：`HasVisualLatency == true`（由 `BaseLiveController.cs:220` 从设置的 `VisualLatencyMs != 0` 置位）、
NextRUSH/摩擦条上使用尾窗的擦滑键，在命中点之后 **66.7 ms 以外、`NextRushLateWindow` 以内**
（尾窗 125–141.7 ms）把方向划对。

**影响**：同一段输入，开画面延迟 → `Perfect`（不经过 `CalcNoteResult`）；关画面延迟 → `FinishTraceFlick`
按窗口判 → `Great`/`Good`（超过 Late-Perfect 66.7 ms 就不再是 Perfect）。判定等级取决于一个只应影响画面的
设置，进而改变 combo、分数与历史记录。这也是"摩擦条段永远 Perfect"的来源。

**置信度**：高（两条分支与所有阈值常量都读到）。**需实测**：是 —— 设画面延迟 100 ms，在 `score-trace` 类
NextRUSH 谱上打晚 100 ms 的擦滑，对比关闭延迟时同一时序。

**附注（与 peer 的两处并列项）**：`ConnectionNote.cs:164-170` 与 `FrictionLongNote.cs:98-101` 我也核对过，
这两处只改变**结算时刻**（`FinishContact(Perfect)` 提前 vs 进入 `NoteState.Input` 等目标帧），最终结果集合
不变，与 peer 只主张"发布时刻"一致，不构成等级错误。

### I1 — 完美模式下最后一个音符判成 Perfect 以下时按「完成」结算 → **确认**

**证据**

```csharp
// LiveLogic.cs:332-344（在 OnInput 的末尾调用）
internal void ApplyFrameOutcome()
{
    if (IsPractice) return;
    ...
    if (IsNotesAllFinished && _result == 0) { Result = 3; }
}
// LiveLogic.cs:259-267（setter 同步触发）
_result = value;
if (value == 2) RaiseFailed();
if (value >= 3) RaiseFinished();
// BaseLiveController.cs:699-702
protected virtual void OnFinished() { CallPreExit(); }
```

```csharp
// SoloLiveController.cs:332-337（晚于 PreExit，state 已经是 Finish，于是不重开）
if (state == LiveControllerState.Playing && _practice == null && _liveLogic?.Session.PerfectBroken == true)
{
    _retrySource = "perfect";
    Retry();
```

`SoloLiveController.PreExit` 在 `:731` 把 `state = LiveControllerState.Finish` 并写 `PlayResultKind.Completed`
（`:730` 附近的 `result == 3 && (score.life > 0 …)` 分支）。

**触发**：完美模式（`FreeLiveBootData { Perfect: true }`）下最后一个可判定音符被判成
Great/Good/Bad/Miss，且该帧 `IsNotesAllFinished` 为真。后者在**非 NextRUSH 谱**上必然成立：
`IsNotesAllFinished => !_presentation.HasPendingVisuals && Session.AreNotesFinished && frame.time >= LastHiddenLineTime`
（`LiveLogic.cs:148-149`），`LastHiddenLineTime` 在无 `HiddenSimLines` 时为 `-Infinity`
（`MusicScore.cs:17,70-78`）；且画面延迟为 0 时 `_pending` 为空（`LivePresentationBridge.FeedbackTime`
在 `!HasVisualLatency` 时直接返回 `ViewTime`，不入队）。

**影响**：`Result = 3` → `RaiseFinished` → `PreExit` 写一条 `Completed` 历史并发布结果页；控制器随后那行
`PerfectBroken` 检查因为 `state == Finish` 被跳过，这一局以"带 Great 的通关"进记录。这与「完美模式应该
第一个非 Perfect 就重开」的语义相反。

**置信度**：中高。静态链已闭合（setter → Finished → CallPreExit → state=Finish → 检查被跳过），
唯一无法用静态代码证明的是"判最后一键的那一帧 `IsNotesAllFinished` 恰好为真"——但那正是该模式唯一
有意义的场景，peer 也承认只能靠用例定案。边界：NextRUSH 谱（`LastHiddenLineTime` 是最后一条隐藏线，
可能晚于最后一键）与开着画面延迟（`_pending` 非空）时不会触发。

**需实测**：是 —— 写一条「完美模式 + 最后一键 Great」的用例即可定案（`Assets/Tests` 里目前没有涉及
`PerfectBroken` 的用例，与我第一阶段的观察一致）。

### A-2 — `RULES_VERSION` 在改动计分规则后没有升版 → **确认**

**证据**

```csharp
// PlaySessionContext.cs:18
public const int RULES_VERSION = 3;
```

只读 git 核对（`git log c8a4891b..af6b4f73 -- .../PlaySessionContext.cs`）：本区间只有 `f2c6fc15`
（2026-11-23，「Add subtractive score display and update judgment weights」）动过这个文件，也就是版本 3
的最后一次升版。之后：

```
git log f2c6fc15..af6b4f73 -- .../ScoreLogic.cs          → e16e50fa、892bf7d8（Scale … life damage …）、74bfb5f2
git log f2c6fc15..af6b4f73 -- .../LiveCandidatePipeline.cs → 8903a55c、71e41365（同拍候选改按距离/键面归属）
```

`ScoreLogic.cs` 这两笔改的是**每条音符的扣血**（`DAMAGE_REFERENCE_NOTE_COUNT`/`MAX_STANDARD_NOTE_DAMAGE`，
`ScoreLogic.cs:270-305`），`LiveCandidatePipeline.cs` 这两笔改的是**一次按下把键给谁**（`Precedes`/`FaceHit`），
两者都直接改变同一套输入的分数与生死，属于 REVIEW_GUIDE 明文要求升版的"计分规则"。

**触发**：`f2c6fc15` 之后打的任何一局。
**影响**：历史与排行里会出现"`RulesVersion == 3` 但计分/归属规则不同"的两批成绩，无法区分，也无法在事后
做回放校验或资格判定；peer 的 A-1 认为 `RulesVersion` 只做记录、不参与资格判断，所以**当前**影响限于记录，
但一旦有人开始用版本做校验，这批数据就不可用。
**置信度**：高（git 只读核对 + 源码行）。**需实测**：否。

### A-3a — 练习片段到终点立即切走，末段音符永远判不到 → **确认**

**证据 1：判定时钟落后时间轴**

```csharp
// BaseLiveController.cs:63-66
protected double PracticeInputWallOffset => -(timingCompensation.AudioLatencyMs + timingCompensation.JudgeOffsetMs) / 1000d;
protected double LogicClockOffset => UsesSourceClock ? PracticeWallOffset(PracticeInputWallOffset) : -timingCompensation.JudgeOffsetMs / 1000d;
// BaseLiveController.cs:113
protected float CurrentLogicChartTime => ToChartTime(currentMusicTimeMs / 1000d + LogicClockOffset);
```

`UsesSourceClock`（`:58`）在练习（`FreeLiveBootData.Practice != null`）与变速段位下为真，
所以练习的逻辑时钟落后时间轴 `(L+J)×rate` **谱面秒**。

**证据 2：片段终点按时间轴算，不含这个延迟**

```csharp
// SoloLiveController.PracticeTransport.cs:69-73
private void PracticeBoundary(double endChartSeconds)
{
    _practiceEndChart = endChartSeconds;
    _practiceEndMs = PracticeEndTimelineMs(BootData.MusicData, endChartSeconds);  // ChartToAudioTime(end)，无 LogicClockOffset
// SoloLiveController.PracticeTransport.cs:182
if (double.IsPositiveInfinity(scheduledEnd)) return Math.Min(segmentEndMs, timeMs);
// SoloLiveController.PracticeTransport.cs:173（末帧也只判到 end + LogicClockOffset）
_liveLogic.OnUpdate((float)(_practiceEndChart + LogicClockOffset), cutoff, (float)viewChartTime);
```

**证据 3：普通 Live 有这条补偿，练习边界没有**

```csharp
// BaseLiveController.cs:513
float lastJudgement = last + Math.Max(0f, (float)-LogicClockOffset);
```

**触发**：练习片段（`PracticePlanKind.Clip`）+ `AudioLatencyMs + JudgeOffsetMs > 0` + 片段终点附近有音符
（用户把终点压在键上，这是剪辑的正常用法）。
**影响**：片段最后 `(L+J)×rate` 谱面秒内的音符既不计分也不计 Miss，随片段切走/重开后清空；开着
`RecordResult` 的片段分数偏低，录制回放里末段永远缺判定。full-song 练习不受影响，因为它的终点在谱尾之后。
**置信度**：高（时钟、边界、末帧三处都读到；普通 Live 的对照补偿就在同一文件）。
**需实测**：是 —— 设音频延迟 200 ms、1×，把片段终点压在音符上，看该音符是否停在 `Wait`/`Scrolling`。

---

## 已覆盖的那 1 条（A-3b）的细节差异

peer：「有画面延迟时，每个长条头判定都会 `MemberwiseClone` 一次，Live 路径上产生 GC（A-3）。」

我方报告对应条目：**「[P3] 延迟反馈为每个 LongNote 判定 `MemberwiseClone` 整条 bar」**
（`LivePresentationBridge.cs:181-198`（克隆在 `:194`）+ `LongNote.cs:364`）。

两点补充（不改变判定，只是把口径校准）：
1. 不是"每个长条头判定"都克隆，而是**每次被画面延迟推后的长条判定**各克隆一次
   （`if (ViewTime < time)` 才入队；否则直接 `LiveViewExt.JudgmentNote(views, note)`）。
2. `NativeTraceSound`（`LivePresentationBridge.cs:168-178`，克隆在 `:174`）里对长条也走 `CaptureHeadFeedback()`，
   所以克隆点比 peer 写的多一处。

---

## 我方独有（未被 peer/A.md 任何条目覆盖）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 练习进度条拖动：每个拖动帧都重建整个会话（5 次全谱遍历） | `PracticeLiveControls.cs:442` → `SoloLiveController.PracticeTransport.cs:87` → `LiveLogic.cs:318` |
| 2 | P2 | 改速只能全量重绑全部音符回调；音符池不随新窗口重算 | `SoloLiveController.PracticeTransport.cs:19-42` |
| 3 | P3 | 「判定不得读引擎帧号」测试被改成逐字删除 `Time.frameCount` 后检查（守卫整份文件失效） | `SingleTimeSourceTests.cs:87-95` / `BaseLiveController.cs:85-99` |
| 4 | P3 | 新增运输/回归用例手搓音符（bar 恒为 0），长条跨切点、ChartOrder 实际无覆盖 | `PracticeTransportTests.cs:16` / `PracticeTransportRegressionTests.cs` |
| 5 | P3 | `FrameProbe` 反射写私有字段；`EventArray == null` 时跳过 `Session.Bind`，被测路径没有 boot | `PracticeTransportRegressionTests.cs` `FrameProbe.Begin` |
| 6 | P3 | 完成的练习把 `state == Finish` 的每帧处理永久截断（含 `LatencyCapture.End`） | `SoloLiveController.cs:275-281` vs `282-306` |
| 7 | P3 | `LiveDemoController` 每轮重建 LiveLogic/Session，旧对象只等 GC | `LiveDemoController.cs` `StartRound` |
| 8 | P3 | HUD 时间戳单调取 Max：一条延迟 trace 会把后续所有 HUD 更新一起推后 | `LivePresentationBridge.cs:236` |
| 9 | P3 | 练习标记无上限，每次增删重建全部标记节点并同步重写整份 JSON | `PracticeLiveControls.cs:342/336` + `PracticeMarkerStore.cs:34` |
| 10 | P3 | `IPracticeInputArea.ContainsControl` 忽略坐标；实现与接口语义分叉 | `PracticeLiveControls.cs:428` |

（第 8 条与 peer 的 A-3b 不同根因：A-3b 是克隆分配，这条是 `_lastHudTime` 单调取 Max 造成的 HUD 冻结。）
第 6 条与 peer 的 A-3a 也不同：A-3a 是片段终点缺补偿，这条是"练习分支排在 finish 分支之前"导致的每帧截断。

## 复核方法与限制

- 只读：`read`/`grep` 读 HEAD 源码；`git log`（`--oneline <range> -- <path>`、`-S`）仅用于确认
  `RULES_VERSION` 的升版时点与之后改过计分/归属的提交，未做任何写操作，未运行 Unity/构建/测试。
- 噪声控制：peer 的每条都回源码看过原始行，没有直接采信其"已核实"字样；S1 的 `FlickNote.cs:185`
  一项不成立（那是守卫 `return false;`，flick 窗口按屏幕距离判），已在该条附注里标注，但不影响结论。
- 没能证明的：I1 的"判最后一键那一帧 `IsNotesAllFinished` 为真"只能靠用例；A-3a 的实际可感幅度取决于
  玩家设的 L/J（未实测）；S1/S2 的真机复现需要具体谱面。
