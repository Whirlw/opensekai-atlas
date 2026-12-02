# Module A 审查报告（A-R1，运行时正确性与状态机主视角）

审查范围：`c8a4891b..af6b4f73`，模块 A（Live 判定、时间轴、练习模式）117 文件 / 新增 6813 行。
方法：通读 `module-A.diff` 全部生产代码段（11940 行的 1–6485 行），对下列怀疑点回到源码逐条复核行号；未运行 Unity、未构建、未改仓库。
视角：开局/暂停/恢复/退出/重开迁移、协程与 async 回调、判定点重复/漏发布、三通道代劳、输入时间戳回推与三个补偿量、练习 seek/loop/变速/中途退出、`throw null` 端口的新调用链。全模块仍在视角之外做了扫读。

## 汇总

| 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- |
| P1 | 画面延迟设置直接进入判定路径，同一输入在不同设置下得到不同评级 | `FrictionFlickNote.cs:109`、`FrictionLongNote.cs:100`、`ConnectionNote.cs:166`、`NoteBase.cs:35` | 中 |
| P2 | 被 `_held` 停住的旧 demo 永不恢复，资源包页/商店 demo 会永久冻结 | `LiveDemoController.cs:213`、`:122`、`:395` | 中 |
| P2 | 呈现队列在离开 `Playing` 后不再排空，`Reset()` 直接丢弃：带画面延迟时暂停/重试/退出会丢判定特效、打击音与 HUD 快照 | `LivePresentationBridge.cs:103`、`:188`；`SoloLiveController.cs:275`、`:296` | 高 |
| P2 | 拖动练习进度条时每帧整局重建判定状态并全谱预览，长谱低端机卡顿悬崖 | `PracticeLiveControls.cs:441`；`LiveLogic.cs:318`；`LiveSessionState.cs:75` | 中 |
| P3 | 接触类音符的 `TimingSample` 取帧时间而非触摸采样时间，与其它判定路径不同源 | `ConnectionNote.cs:164` | 高 |
| P3 | `PracticePlayback.Restart()` 在 Resting 相位下只跳位置不改相位，重启后仍停在同一段静默里 | `PracticePlayback.cs:105`、`:164` | 中 |
| P3 | 练习 seek 后 `SetScoreLogic` 把 HUD 分数条重置，拖动/暂停期间分数条反复闪回 0 | `LiveLogic.cs:318`、`:232`；`PracticeLiveControls.cs:442` | 中 |
| P3 | `PracticePlayback.SetRate` 用 `(float)` 截断并静默丢弃越界值，UI 与内部 `_rate` 可能不同步 | `PracticePlayback.cs:157` | 中 |

---

### [P1] 画面延迟设置直接进入判定路径，同一输入在不同设置下得到不同评级

- **位置**：
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Notes/FrictionFlickNote.cs:109`
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Notes/FrictionLongNote.cs:100`
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Notes/ConnectionNote.cs:166`
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Notes/NoteBase.cs:35`（`HasTimedTraceFeedback`，被 `LivePresentationBridge.FeedbackTime`、`JudgmentScheduler.cs:637`、`NextRushConnectorAudio.cs:96` 读取）
- **证据**：
  ```csharp
  // FrictionFlickNote.cs:109
  if (LiveConfig.HasVisualLatency && UsesTraceFeedback
      && sampleTime > MusicScoreInfo.time - NextRushEarlyWindow && sampleTime < MusicScoreInfo.time + NextRushLateWindow)
  {
      HasNextRushHit = IsNextRush;
      FinishNextRushHead((NoteResult.Perfect, NoteResultDescription.None));
  }
  else if (!IsTailFlickOwner && sampleTime >= MusicScoreInfo.time + LiveConfig.OnTimeWindowHalfSeconds)
      FinishTraceFlick(sampleTime, true);
  ```
  ```csharp
  // FrictionLongNote.cs:100
  if (HasJudgment && !Head.IsSettled && (LiveConfig.HasVisualLatency || now >= MusicScoreInfo.time))
      SettleRubHead();   // SettleRubHead -> Head.Settle((NoteResult.Perfect, None))
  ```
  ```csharp
  // ConnectionNote.cs:166
  if (OffsetJudgeTime < 0f && !(LiveConfig.HasVisualLatency && UsesTraceFeedback))
  { State = NoteState.Input; return false; }   // 无画面延迟：延后到时间点再结算
  FinishContact(NoteResult.Perfect);           // 有画面延迟：提前立即结算
  ```
- **触发**：把设置里的「画面延迟」调成非 0（蓝牙耳机/电视等真实场景），演奏 rub / trace flick 系音符：
  - 尾巴型 trace flick（`IsTailFlickOwner`，早窗口 `NextRushEarlyWindow = 7.5/60 ≈ 125 ms`）在音符时间**之前**出现一次正确方向的滑动，就在该采样点直接判 `PERFECT`；画面延迟为 0 时同一输入走 `SettleNextRushHead`/`FinishTraceFlick` 的偏移评级（`CalculateLongEndFlickNoteResult`），两侧代码明确给出不同结果。
  - friction-long 条在接触窗口内提前触摸，头部立即以 `PERFECT` 结算，而不是等到 `now >= MusicScoreInfo.time` / `Progress >= 1`。
  - 带痕迹的音符在提前接触时立即 `FinishContact(Perfect)`，不再进入 `Input` 等待。
- **影响**：判定等级、`perfectCount`/`fastCount`/`lateCount`、Flick 统计与最终评级随**显示设置**变化；`docs/architecture/judging-design.md` 的不变量「三个补偿量各管一处：画面延迟只移视图」「判定不读视图状态」被破坏，同一份谱面/同一手操作会因为玩家是否设置画面延迟而得到不同成绩。
- **置信度**：中。代码事实确定（两条路径给出不同 `NoteResult`），但哪一侧是"预期"需要产品判断；另外没有实机验证不同 `VisualLatencyMs` 下 rub/trace 谱面的成绩差异幅度。缺的信息：`docs/architecture/judging-design.md` 是否有"痕迹类反馈允许按视觉时间结算"的例外条款（本次未读该文件正文）。
- **建议**：把这四处改成只影响**呈现**（交给 `LivePresentationBridge.FeedbackTime`/`JudgmentViewTime`），判定本体不再读 `LiveConfig.HasVisualLatency`。
- **需实测**：是。真机 + 含 friction-long/trace flick 的谱面，分别在画面延迟 0 / 100 ms 下对照同一段录制的判定序列。

---

### [P2] 被 `_held` 停住的旧 demo 永不恢复，资源包页/商店 demo 会永久冻结

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveDemoController.cs:213`、`:122`、`:395`
- **证据**：
  ```csharp
  // BeginAsync (213)：新 demo 开始准备时把当前 demo 挂起
  LiveDemoController previous = Current;
  if (previous != null) previous._held = true;
  ...
  // OnUpdate (395)
  if (_held || state != LiveControllerState.Playing || _logic == null) return;
  ...
  // 只有 CreateAsync 的 catch 分支恢复（122）
  previous._held = false;
  ```
- **触发**：资源包页的 demo 正在播放时，打开商店/详情页并成功创建第二个 demo（`CreateAsync` 成功路径）。此后第一个 demo 的 `_held` 永远是 `true`；第二个 demo 销毁时 `OnExit` 只做 `if (Current == this) Current = null`，没有任何代码把 `previous._held` 复位。
- **影响**：返回资源包页后 demo 停在最后一帧不动（画面冻结），也不再播判定/结果特效；同一场景里还留着它的 render texture 与视图。玩家可见，不是崩溃，故 P2。
- **置信度**：中。取决于产品层是否真的会在旧 demo 存活期间创建新 demo（`Current` 是静态、跨页共享，类注释明确说"a demo that is already playing waits"，说明该并发是设计内的）；未读 `LiveDemoController` 的调用方（资源包页/商店页）确认两条路径是否可能同时存在。
- **建议**：记录被挂起的实例并在 `OnExit`/`Current` 交接时恢复（`previous._held = false`），或改为"同一时刻只允许一个 demo，旧的就地销毁"。
- **需实测**：是。资源包页 → 商店详情（带 stage 预览）→ 返回，观察 demo 是否恢复。

---

### [P2] 呈现队列在离开 `Playing` 后不再排空，`Reset()` 直接丢弃：带画面延迟时暂停/重试/退出会丢判定特效、打击音与 HUD 快照

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LivePresentationBridge.cs:103`、`:188`、`:168`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.cs:275`、`:296`
- **证据**：
  ```csharp
  // LivePresentationBridge.cs:188 判定期望在"视图时间"才播放
  double time = FeedbackTime(note);
  if (ViewTime < time) { note.JudgmentViewTime = time; Queue(new Pending { ... Kind = ViewEvent.Judgment }); }
  ...
  // :103 Reset() 直接清空队列，不补播
  public void Reset() { _pending.Clear(); _lastHudTime = double.NegativeInfinity; ... }
  ```
  ```csharp
  // SoloLiveController.cs:275 —— 练习未播放（暂停/倒计时/过渡）时直接 return，不再 OnView/TickViews
  if (_practice != null && !_practice.IsPlaying) { HideSkip(); _practice.Tick(Time.unscaledDeltaTime); return; }
  // :296 —— state != Playing 时同样 return（PresentAfterFailure 只喂 failure 动画的那一小段）
  ```
- **触发**：把「画面延迟」设为正值（队列里因此总有 `Time > ViewTime` 的条目），然后：
  1. 在判定后立即暂停（练习：暂停菜单 / 系统返回；普通 live：暂停键）——暂停期间 `OnView` 不再调用，练习分支把 `PresentDue` 整段跳过；
  2. 暂停菜单里点「重试」——`OnRetry` → `RetryProcess` → `LiveLogic.Setup` → `Session.Reset(_presentation)` → `presentation.Reset()` **清空**队列；
  3. 退出/结算：`state == Finish` 分支只对 `result == 2` 调 `PresentAfterFailure`，其余（正常通关/中途退出）队列里的特效与打击音直接丢掉。
- **影响**：带画面延迟时，最后一两个判定的打击音、判定文本、`PERFECT/GREAT` 特效与 combo/score HUD 快照不会出现（"按了没反应"）。同一次运行里设置 `VisualLatencyMs=0` 就没有该现象，属于特定设置下的反馈丢失。
- **置信度**：高（代码路径确定）。未确认的影响范围：`Queue` 里最长滞留时间等于 `FeedbackTime` 与视图时间的差（`min(逻辑时间, TimingSample)`，通常 < 1 帧 + 延迟），所以一次普通暂停最多丢一两帧的反馈；重试/退出丢的是"最后一帧之后仍在队列里的全部"。
- **建议**：`Reset()` 前先 `PresentDue(views)` 或显式丢弃时也补发一次；`state != Playing` 与练习 hold 分支保留一次 `_presentation.PresentDue(_session.Views)`。
- **需实测**：是。画面延迟 120 ms + 蓝牙耳机，打完最后一个音符立刻暂停/退出，观察是否有特效/音效缺失。

---

### [P2] 拖动练习进度条时每帧整局重建判定状态并全谱预览，长谱低端机卡顿悬崖

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/PracticeLiveControls.cs:441`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveLogic.cs:318`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveSessionState.cs:75`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveNoteFrame.cs:26`
- **证据**：
  ```csharp
  // PracticeLiveControls.cs:441
  if (!_slider.Scrubbing) _scrubbed = float.NaN;
  else if (_scrubbed != _slider.value) SeekTo(_scrubbed = _slider.value);   // 手指移动即每帧一次
  ```
  ```csharp
  // LiveLogic.cs:318 —— 每次 Seek 都做整局重建
  internal void SeekPractice(float chartSeconds, double endChartSeconds = double.PositiveInfinity)
  {
      ConnectorAudio.Reset();
      Session.Reset(_presentation);              // 全体音符 ResetNote + 事件游标 + 呈现队列
      Session.SelectPracticeRange(chartSeconds, endChartSeconds);   // 全谱两层遍历
      SetScoreLogic(scoreLogic); SetSkillLogic(skillLogic);         // 重新 CountChartJudgments + SetupScore
      Input.Reset(resetDevices: false);
      Scheduler.ResetDamageInputs();
      Clock.ResetFrameHistory();
  }
  ```
  随后 `SoloLiveController.PracticeTransport.PracticeJump` 还调用 `PreviewPractice` → `LiveNoteFrame.PreviewPractice`（再次两层遍历全谱 + `WalkNativeVisuals`）。
- **触发**：长谱（数千音符，NextRUSH 谱面尤甚）暂停后拖动进度条，每帧一次连续拖动（60 fps 即 60 次/秒）。
- **影响**：单帧成本 ≈ O(全谱音符) × 3 遍 + 分数全量重算 + 视图预览，Android/IL2CPP 低端机上拖动进度条会明显掉帧甚至卡住；这也是唯一每帧都会跑全谱重建的交互。属于"明显性能悬崖"（P2 定义）。
- **置信度**：中。没有 profile 数据；`SelectPracticeRange`/`PreviewPractice` 的复杂度已核实，但音符数量上限（谱面规模）与 `LiveNoteFrame.PreviewPractice` 是否对远未来音符早退未完全确认（它只对 `State == Done` 与 `NativeScroll != null` 早退）。
- **建议**：拖动期间降频（如每 3–5 帧一次）或用轻量预览（只更新视图时间，不重建判定）；把 `SeekPractice` 拆成"判定状态重建"和"仅视图预览"两档。
- **需实测**：是。3000+ 音符谱面，真机拖进度条，Profiler 看 `Session.Reset`/`SelectPracticeRange` 的 GC 与耗时。

---

### [P3] 接触类音符的 `TimingSample` 取帧时间而非触摸采样时间，与其它判定路径不同源

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Notes/ConnectionNote.cs:164`；对照 `NormalNote.cs:112`、`FlickNote.cs:265`、`LongNoteHead.cs:163`
- **证据**：
  ```csharp
  // ConnectionNote.cs:164
  TimingSample ??= MusicScoreInfo.time + OffsetJudgeTime;   // = 本帧 currentFrameInfo.time
  // 其它路径（NormalNote/FlickNote/LongNoteHead）都是：
  TimingSample = touch.musicTime;
  ```
- **触发**：任何 trace/contact 类音符（friction、visible tick）被判定的那一帧，`LivePresentationBridge.FeedbackTime` 使用 `min(_logicTime, TimingSample)`。
- **影响**：同一帧里"接触类音符"的反馈基准比"按下类音符"晚最多一帧（并叠加输入时间戳回推的 −250..0 ms），带画面延迟时 `Judged` 的排期与打击音会和其它音符错开；`OffsetJudgeTime` 是帧级量，不携带触摸时间戳，因此接触判定实际上丢掉了 −250..0 ms 的回推精度。
- **置信度**：高（事实清楚）；影响量级小（≤1 帧 + 采样延迟），故 P3。
- **建议**：接触路径同样写 `TimingSample = touch.musicTime`（`touch` 已在参数里）。
- **需实测**：否。

---

### [P3] `PracticePlayback.Restart()` 在 Resting 相位下只跳位置不改相位，重启后仍停在同一段静默里

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/PracticePlayback.cs:105`、`:164`
- **证据**：
  ```csharp
  // Restart() (85-107)
  _sequence = new PracticeSequence(_plan.Template, start, end);
  _setBoundary(end);
  if (Resting) _jump(start, false);   // 位置跳到段首，但 _sequence 仍处于 Resting
  ApplyStep();                        // ApplyStep 见 Resting -> _hold() 直接返回
  ...
  // TogglePause (164)
  Paused = !Paused;
  if (Resting) return;                // 静默里按暂停不会 _hold()，但 IsPlaying 已为 false
  ```
- **触发**：模板带 Rest 步（旧版存档/手写 JSON；`PracticeForm.ReadSequence` 已拒绝 `s` 步，但 `PracticeTemplate` 的 JSON 构造器仍接受 `PracticeStepKind.Rest`），在静默段按「回到锚点/重播」。
- **影响**：重启后画面停在段首但 `Resting` 未结束，静默继续按墙钟流逝，玩家看到"按了重播却什么都没发生"；且静默期间暂停的语义（`Paused` 置位但不 `_hold`）与其它状态不一致。当前 UI 生成的模板不含 Rest，故只是数据兼容路径。
- **置信度**：中。`PracticeSequence` 的相位推进实现未读（`PracticeSequence.Advance` 在 Resting 时的行为未知），因此"静默继续流逝"是按 `Tick` 里 `_sequence.Advance(_position(), deltaSeconds)` 推断的。
- **建议**：`Restart()` 显式把序列推进到下一个 Play 步，或在 Resting 时按"从头开始"重建序列。
- **需实测**：否（构造带 Rest 步的模板即可复现）。

---

### [P3] 练习 seek 后 `SetScoreLogic` 把 HUD 分数条重置，拖动/暂停期间分数条反复闪回 0

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveLogic.cs:232`、`:318`；`Assets/Game/Runtime/OpenSekai/App/UI/PracticeLiveControls.cs:442`
- **证据**：
  ```csharp
  // LiveLogic.cs:318 SeekPractice -> 每次都 SetScoreLogic(scoreLogic)
  internal void SetScoreLogic(ScoreLogic logic)
  {
      scoreLogic = logic;
      scoreLogic?.Setup(Session.BootData, Session.MusicScore);   // _score = default
      _lastShownRemainingNotes = logic?.RemainingNoteCount ?? 0;
      _presentation.SetupScore(Session.Views, logic?.HudScore ?? default);  // 分数条/评级盘清空
  }
  ```
- **触发**：练习暂停后拖动进度条（每帧一次 Seek），或暂停期间点 ±10ms/±100ms 步进。
- **影响**：拖动过程中比分/评级盘每帧被重置并重新从 0 长出来，视觉抖动；同时 `ScoreLogic.Setup` 里的 `CountChartJudgments` 每次全谱重扫。不是数据错误（练习不记成绩），但玩家可见且叠加在上一条的性能成本上。
- **置信度**：中（重置行为确定，实际观感取决于视图端的 `SetupScore` 是否真的清空——`LiveViewExt.SetupScore` 未读）。
- **建议**：seek 时只重置判定/连击，不重建计分显示；或拖动结束后再 `SetupScore` 一次。
- **需实测**：是（练习暂停拖动进度条观察 HUD）。

---

### [P3] `PracticePlayback.SetRate` 用 `(float)` 截断并静默丢弃越界值，UI 与内部 `_rate` 可能不同步

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/PracticePlayback.cs:157`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.PracticeTransport.cs:20`
- **证据**：
  ```csharp
  public void SetRate(double speed)
  {
      if (_closed || !double.IsFinite(speed) || speed < PracticeStep.MIN_SPEED || speed > PracticeStep.MAX_SPEED) return;
      _rate = (float)speed;          // double 字段写 float
      ...
  }
  // PracticeRate 对越界直接抛异常（走到这里说明两处校验口径必须一致）
  if (!(rate >= PracticeStep.MIN_SPEED && rate <= PracticeStep.MAX_SPEED)) throw new ArgumentOutOfRangeException(nameof(rate));
  ```
- **触发**：`PracticeLiveControls` 的倍速输入框/`Nudge` 传入 `0.001` 附近的极值（`MIN_SPEED = 0.001`，`RATE_STEP = 0.05`），或后续有人把 `PracticePlayback` 的上下界与 `PracticeStep` 改得不一致。
- **影响**：`_rate` 变成截断后的近似值，`PracticeLiveControls.Refresh` 会把该值回写输入框（"0.001" 变 "0.001"），大部分情况无感；危险点在于两处校验重复且口径耦合：一旦 `PracticePlayback` 的边界比 `PracticeStep` 宽/窄，`_setRate` 会在 `Tick` 内部抛出 `ArgumentOutOfRangeException`，把整个 `OnUpdate` 断掉（每帧抛）。
- **置信度**：中（当前两侧常量相同，属于潜在风险而非现行 bug）。
- **建议**：统一用一个校验函数并在 `Tick`/`Cut` 的调用点不做抛出，越界时 clamp。
- **需实测**：否。

---

## 覆盖与未读

**已读**：
- `.review/diffs/module-A.diff` 第 1–6485 行（全部生产代码 hunk，含 Core/Scoring、Core/Simulation、Live/Notes、Live/Runtime、App/UI 的新增/修改）；测试段只看了 `JudgeWindowTests`、`LiveTimelineSpanTests`、`ScoreGaugeTests`、`TimingCompensationTests` 的改动与两个新增练习测试的用例名。
- 回源精读：`BaseLiveController`（时间轴/时钟/Seek/PreExit）、`SoloLiveController`（OnUpdate/OnPause/OnRetry/PreExit/OnFinished/OnExit/ResultAnim）、`SoloLiveController.Practice`、`SoloLiveController.PracticeTransport`、`PracticePlayback`、`PracticeRateHistory`、`LiveLogic`、`LiveNoteFrame`、`LiveNoteSession`、`LiveSessionState`、`LivePresentationBridge`、`JudgmentScheduler`（1–140 行 + 全部 hunk）、`ResultPublication`、`NoteBase`（740–873）、`LongHoldCombo`、`LongNote.Points`、`ConnectionNote`（130–189）、`FrictionFlickNote`（60–180）、`FrictionLongNote`、`ScoreLogic`、`HoldPointNote`、`InputSystemTouchSource`、`LiveDemoController`、`PracticeLiveControls`（430–459）、`PracticePlan`、`PracticeTemplate`、`ClipRangePicker`、`LibraryModes`（80–125）、`FreeLiveBootData`。

**只得略读/未读**（剩余风险集中在这里）：
- 视图层：`LiveFrontView`、`LongNoteView`、`LongTapEffectView`、`NotesViewManager`、`LiveViewExt`、`LiveViewFactory` 只通过 diff 片段看过调用点，`SetupScore`/`Resume`/`Retreat`/`ClearPracticeFrame` 的实际语义未核实——上面 P3 的 HUD 重置与练习暂停的观感结论依赖它们。
- 判定细节：`LongNote.cs`/`LongNote.View.cs`/`LongNoteTail`/`FlickTailJudge`/`NextRush*` 与 `LiveCandidatePipeline` 的完整源码未逐行读，只按 diff 判断；`HoldPointNote` 对 `ConnectionNote` 可见 tick 的接管是否会让某些谱面 tick 从"接触判定"整体迁移到"点位判定"（窗口从 `Early/LateContactSeconds` 变成固定 `CONTACT_WINDOW_SECONDS`）**未验证**，这是本模块我认为最大的剩余风险点之一。
- `LiveTimelineSpan`/`JudgeWindow`/`ScoreGauge`/`TimingCompensation` 的语义改动（音频延迟只移播放、Perfect 取代 JustPerfect、评级阈值改为 990k/975k/950k/900k）我只核对了实现与新增测试，没有核对产品文档与结算/榜单口径是否同步。
- App 侧 `DanChallengeService`、`PlayService`、`PlayResultHandoff`、`PracticeMarkerStore` 的契约未读，因此 Dan/结算相关改动（`IPlayHistoryRecorder.Finish` 签名、`_settlement` 只写一次）只做了接口一致性检查。
- 未读 `docs/architecture/judging-design.md` 正文，P1 条目的"预期行为"判断因此标为中置信度。
- 未运行任何 Unity/测试，异步协程与 `Awaitable`（`LiveDemoController.CreateAsync`/`RunSteps`）的取消与场景卸载行为只做了静态推断。
