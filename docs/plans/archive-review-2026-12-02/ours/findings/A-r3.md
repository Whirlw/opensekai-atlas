# 模块 A 审查报告 — 独立审查员 A-R3

范围：`.review/scope/module-A.md`（117 文件，+6813 行；生产 66 文件 / 测试 51 文件），
diff：`.review/diffs/module-A.diff`（11940 行，已按块读完生产部分 28–6486、测试部分 6486–11940）。
主视角：性能、资源、测试有效性。仍覆盖整个模块（Live 判定、时间轴、练习模式）。
只做静态审查，未运行 Unity、未构建、未改仓库。

**模块结论：不可判定为「可直接发布」。** 本地视角没有 P0/P1：判定与时间轴的改写有几处结构性隐患
（练习拖动/改速的整段会话重建、完成的练习把 finish 分支永久截断、延迟反馈克隆整条 LongNote），
但都不构成"正常玩家路径必然出错"。真正需要在本轮修掉的是 **P2 两条（练习拖动与改速的性能悬崖）**；
另外有两条不变量测试被"改成通过"（`SingleTimeSourceTests` 放过 `Time.frameCount`），以及一批
新增用例手搓音符，导致练习/运输路径的断言强度低于测试名字的承诺。

## 汇总

| 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- |
| P2 | 练习进度条拖动：每个拖动帧都重建整个会话（5 次全谱遍历） | `PracticeLiveControls.cs:442` → `SoloLiveController.PracticeTransport.cs:87` → `LiveLogic.cs:318` | 高 |
| P2 | 改速只能全量重绑全部音符回调；音符池不随新窗口重算 | `SoloLiveController.PracticeTransport.cs:19-42` | 中 |
| P3 | 「判定不得读引擎帧号」测试被改成逐字删除 `Time.frameCount` 后检查 | `SingleTimeSourceTests.cs:87-95` | 高 |
| P3 | 新增运输/回归用例手搓音符（bar 恒为 0），不覆盖 bar/ChartOrder 相关路径 | `PracticeTransportTests.cs` / `PracticeTransportRegressionTests.cs` | 高 |
| P3 | `FrameProbe` 反射写私有字段；`EventArray == null` 时跳过 `Session.Bind`，被测路径与生产不同 | `PracticeTransportRegressionTests.cs` `begin` | 中 |
| P3 | 完成的练习把 `state == Finish` 的每帧处理永久截断（含 `LatencyCapture.End`） | `SoloLiveController.cs:275-281` vs `282-306` | 高 |
| P3 | `LiveDemoController` 每轮重建 LiveLogic/Session，旧对象只等 GC | `LiveDemoController.cs` `StartRound` | 中 |
| P3 | 延迟反馈为每个 LongNote 判定 `MemberwiseClone` 整条 bar | `LivePresentationBridge.cs:194` + `LongNote.cs:364` | 中 |
| P3 | HUD 时间戳单调取 Max：一条延迟 trace 会把后续所有 HUD 更新一起推后 | `LivePresentationBridge.cs:236` | 中 |
| P3 | 练习标记无上限，且每次增删都重建全部标记节点并同步重写整份 JSON | `PracticeLiveControls.cs:342` + `PracticeMarkerStore.cs:34` | 高 |
| P3 | `IPracticeInputArea.ContainsControl` 忽略坐标；实现与接口语义不一致（暂停时可以吞掉车道触摸） | `PracticeLiveControls.cs:428` | 中 |

---

### [P2] 练习进度条拖动：每个拖动帧都重建整个会话

- **位置**
  - `Assets/Game/Runtime/OpenSekai/App/UI/PracticeLiveControls.cs:442`（拖动每帧一次 seek）
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/PracticePlayback.cs:185`（`Seek` → `_jump`）
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.PracticeTransport.cs:87`（`PracticeJump`）
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveLogic.cs:318`（`SeekPractice`）
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveSessionState.cs:60`（`Reset`）、`:75`（`SelectPracticeRange`）
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/ScoreLogic.cs:50`（`CountChartJudgments`）
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveNoteFrame.cs:26`（`PreviewPractice`）
- **证据**

  ```csharp
  // PracticeLiveControls.cs:442 —— 拇指移动的每一帧都 seek 一次
  else if (_scrubbed != _slider.value) SeekTo(_scrubbed = _slider.value);

  // LiveLogic.cs:318 —— 一次 seek 的全部代价
  internal void SeekPractice(float chartSeconds, double endChartSeconds = double.PositiveInfinity)
  {
      IsPractice = true;
      ConnectorAudio.Reset();
      Session.Reset(_presentation);              // Notes.Reset + MusicScore.ResetNote()/ResetEvent() 全谱
      Session.SelectPracticeRange(chartSeconds, endChartSeconds);   // 全谱
      Result = 0;
      SetScoreLogic(scoreLogic);                 // → ScoreLogic.Setup → CountChartJudgments 全谱
      SetSkillLogic(skillLogic);
      Input.Reset(resetDevices: false);
      Scheduler.ResetDamageInputs();
      Clock.ResetFrameHistory();
  }
  ```

  `PracticeJump` 在此之后又调用一次 `PreviewPractice`（`LiveNoteFrame.cs:31` 再全谱遍历一遍，
  并对每个可见音符 `PreviewPosition` + `PreloadView`），再 `LiveViewExt.MusicSeek` + `LiveViewExt.OnUpdate`，
  最后 `PracticeHold()` → `SoundManager.Instance.Pause()`。
- **触发**：练习暂停后（Clip 或 Pick）按住进度条拇指横向拖动；松手前每一帧一次。
- **影响**：一次拖动帧 = `Notes.Reset` + `MusicScore.ResetNote/ResetEvent`（逐音符重置状态、`TimingSample`、
  `JudgmentViewTime`）+ `SelectPracticeRange` + `ScoreLogic.Setup`（`_flicks`/`_holdPoints` 两个 HashSet
  清空并按全谱重填，`JudgedPoints` 逐条长条遍历）+ `PreviewPractice` + HUD `SetupScore`，共 4–5 次
  O(音符数) 遍历，外加一次音频源暂停。2000+ 音符谱面在低端 Android 上拖动即是可见掉帧，而拖动正是
  练习模式唯一的精确定位手段（±10ms/±100ms 按钮只覆盖单步）。
- **置信度**：高（代价路径全部在源码里点到了；掉帧幅度未实测）。
- **建议**：把「重建」限制在被切断的那一小段——按 `chartSeconds` 用已有的 `_noteIndex` 游标定位，
  只重置游标之后/之前的音符；拖动中节流（例如每 3 帧或位移超过 0.5% 才 seek），松手再补一次精确 seek。
- **需实测**：是。低端 Android + 2000 音符以上谱面，Profiler 看拖动期间主线程耗时与 GC Alloc。

### [P2] 改速只能全量重绑全部音符回调；音符池也不随新窗口重算

- **位置**
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.PracticeTransport.cs:19-42`（`PracticeRate`）
  - `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/JudgmentScheduler.cs` `BindNoteCallbacks`（每音符 6–7 个委托赋值）
  - `Assets/Game/Runtime/OpenSekai.Game/Live/View/NotesViewManager.cs:58-62`（池已存在即 `yield break`）
  - `Assets/Game/Runtime/OpenSekai.Game/Live/View/NotePool.cs:87-90`（池不够时现场 `CreateNote`）
- **证据**

  ```csharp
  // SoloLiveController.PracticeTransport.cs:29-36
  if (session.NoteDisplayTimeOffset != lead)
  {
      session.NoteDisplayTimeOffset = lead;
      session.Notes.BindNativeVisuals(lead);
      foreach (var view in _liveViews)
          if (view is LiveFrontView front) front.SchedulePracticeLines(session.MusicScore, lead);
      _liveLogic.Scheduler.BindNoteCallbacks(session.Notes.Notes);   // 全谱重绑
  }
  ```

  `LiveConfig.PracticeScrollScale = PracticePlan.SpeedFollows ? 1f : (float)rate;`（`:25`）：
  只有当练习的滚动**不**跟随倍速时，scroll scale 才等于 rate，`lead` 才会变；此时每一次 ±0.05
  都走一次全量重绑。
- **触发**：练习片段/曲目设成「滚动不跟随倍速」，暂停中点 `+`/`-` 或提交倍速输入框。
- **影响**：
  1. `BindNoteCallbacks` 里 `note.OnJudgment = OnJudgment; note.OnUpdateCombo = ...; note.OnUpdateScore = ...;
     note.OnDamage = ...; note.OnUpdateResult = ...; note.CalcTimeOffset = _noteFrame.CalcTimeOffset;`
     全是实例方法组转换，每次转换新建一个委托。2000 音符 ≈ 1.2–1.4 万次委托分配/次改速；外加一次
     `new HashSet<NoteBase>()` 与（含反向流速事件的谱面）一次 `Array.Exists` 全谱扫描。
  2. 池的容量在 `LiveLogic.Setup` 时按**改速前**的 `NoteDisplayTimeOffset` 算好；`CreateNotePoolSteps`
     此后因 `_notePoolDict != null` 直接 `yield break`。改到更慢（rate>1 时窗口按 rate 放大）后可见音符数
     变多，超出部分只能在 `NotePool.Spawn` 里现场 `CreateNote` → 演奏中一帧 Instantiate；改回 1× 后多出来的
     视图永久留在池里。
- **置信度**：中（委托分配与池定容早于改速都可从源码确认；掉帧/内存幅度未实测）。
- **建议**：把「重绑」拆成只影响未来的音符（用 `_noteIndex` 之后的切片），或让 `BindNoteCallbacks`
  缓存每个音符的委托（按 `JudgmentScheduler` 实例缓存一份）；改速后按新窗口重算池大小（或预热到
  模板最高倍速）。
- **需实测**：是。低端机 + 长谱面，反复点 `+` 看 GC Alloc 与是否有 Instantiate 峰值。

### [P3] 「判定不得读引擎帧号」测试被改成逐字删除 `Time.frameCount` 后检查

- **位置**：`Assets/Tests/EditMode/Live/SingleTimeSourceTests.cs:87-95`；被放过的代码在
  `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/BaseLiveController.cs:85-99`
- **证据**

  ```csharp
  // SingleTimeSourceTests.cs:87-94
  if (file.Name == "BaseLiveController.cs")
  {
      // Autoplay samples its DSP clock once per rendered frame. ...
      text = text.Replace("if (_noteClockFrame != Time.frameCount)", string.Empty)
          .Replace("_noteClockFrame = Time.frameCount;", string.Empty);
  }
  if (text.Contains("Time.frameCount")) { offenders.Add(file.Name); }
  ```

  ```csharp
  // BaseLiveController.cs:89-98
  if (_noteClockFrame != Time.frameCount)
  {
      _noteClockFrame = Time.frameCount;
      double origin = AudioSettings.dspTime - CurrentLogicChartTime / rate;
      ...
      _noteClockLead = Math.Clamp(Time.unscaledDeltaTime, 1f / 60, .1f)
          + 2d * frames / AudioSettings.outputSampleRate;
  }
  ```

- **触发**：任何人以后在 `BaseLiveController.cs` 里再加一处 `Time.frameCount`。
- **影响**：这条测试是「判定不得依赖渲染帧号」的守卫，现在它对整个文件失效（两处都被逐字删除后才做
  `Contains` 检查）。同时 `NoteDspTime` 的 lead 还含 `Time.unscaledDeltaTime`，意味着**自动演奏**的
  击打音时间随帧率变化（30fps 与 120fps 不同）——这是本次新增、但没有任何用例断言的行为。
  它只影响自动演奏的音效（`TapEffectView.cs:421/485` 取 `_controller.NoteDspTime(note)`），不影响判定结果，
  所以是守卫失效而不是可用性 bug。
- **置信度**：高（代码就是这么写的）。
- **建议**：改成白名单 + 精确断言（例如允许 `Time.frameCount` 只出现在 `NoteDspTime` 的缓存判断/赋值里，
  其它位置一律报），并新增一个「不同 `unscaledDeltaTime` 下 `NoteDspTime` 的 lead 有界」的用例。
- **需实测**：否。

### [P3] 新增运输/回归用例手搓音符（bar 恒为 0），不覆盖 bar/ChartOrder 相关路径

- **位置**：`Assets/Tests/EditMode/Live/PracticeTransportTests.cs`（`Tap()`）；`Assets/Tests/EditMode/Live/PracticeTransportRegressionTests.cs`（`Key()` / `Bar()`）。
  对照 `Assets/Tests/EditMode/Live/LiveHarness.cs:1-3` 的文件头约定与 CLAUDE.md「判定测试不要手搓音符」。
- **证据**

  ```csharp
  // PracticeTransportTests.cs:16
  private static NormalNote Tap(float seconds, int id) =>
      new NormalNote(new MusicScoreInfo(0, 0f, seconds, 120f, 4f, 1f, 1f), id, 4, 4,
          NoteCategory.Normal, 1f, NoteType.Default, 0f);
  ```

  ```csharp
  // PracticeTransportRegressionTests.cs — Key(...)
  NormalNote Key(int id, float time) => new(new MusicScoreInfo { time = time, speedRatio = 1 }, ...);
  ```

- **触发**：读这些用例判断「片段边界判定 / 补偿帧 / 拖回重判」有没有被真实覆盖时。
- **影响**：所有手搓音符的 `bar == 0`、`barProgress == 0`、没有 `NoteList`/`TailNote`、没有
  high-speed 事件。于是这两条用例名字承诺的场景其实没有覆盖到对应的分支：
  - `SegmentJudgesOnlyRealTouchesAndNotesInsideItsHalfOpenInterval` 只用单音符，`SelectPracticeRange`
    里「长条跨越切点 → `bar.Head.SkipForPractice()` + 子节点 Done」这条分支没被这条用例碰到（那是另一条
    用真实 fixture 的用例 `SeekingInsideAHoldSkipsItsHeadWithoutScoringOrDroppingItsTail` 覆盖的）；
  - `ChartOrder` / `PrecedesForOneFinger` 的「同一时刻按谱面顺序」分支在这些用例里恒为 0 与 0 比较；
  - `NoteSpeedRatio.FindApproachStart`（按 `bar`/`barProgress` 反推）在 `bar == 0` 时永远走不到真实条件。
  也就是说：练习模式最重要的「长条被切」与「同刻键顺序」两类不变量的实际覆盖，只剩一条依赖
  `Tools/fixtures/head-settlement/score.json` 的用例。
- **置信度**：高。
- **建议**：给「跨切点长条」「bar 内多个 hold point」「同刻两个键」各补一条走
  `ChartJson.Read` → `RuntimeChartConverter.Convert` → `LiveHarness` 的用例。
- **需实测**：否。

### [P3] `FrameProbe` 反射写私有字段；`EventArray == null` 时跳过 `Session.Bind`，被测路径与生产不同

- **位置**：`Assets/Tests/EditMode/Live/PracticeTransportRegressionTests.cs`（`FrameProbe.Begin`）
- **证据**

  ```csharp
  var views = harness.Logic.Session.Views ?? Array.Empty<LiveViewBase>();
  if (score.EventArray != null) harness.Logic.Session.Bind(boot, views);   // ← 手搓谱为 null，跳过
  ...
  typeof(SoloLiveController).GetField("_liveLogic", FIELDS).SetValue(this, harness.Logic);
  typeof(SoloLiveController).GetField("_liveViews", FIELDS).SetValue(this, views);
  OnRhythmGameStart();
  ```

- **触发**：`new MusicScore(null, null, new[] { key })`（`CombinedOffsetsShowAPerfectOnceAtTheCorrectFrame`、
  `LeadingPictureDrawsAKeyBeforeItsLogicDisplayWindowOpens`、`SegmentJudgesOnly…` 都是这种）时。
- **影响**：`Session.BootData` 保持 `null`，而生产永远有 boot。于是 `Session.IsAuto`、
  `ApplyFrameOutcome` 里依赖 `BootData is FreeLiveBootData { DanSong/Death/Perfect }` 的分支、
  `CanPublishResult` 的绑定在用例里走的都是"无 boot"路径。用例通过不能推出生产通过；
  另外直接反射 `_liveLogic`/`_liveViews` 让 `SoloLiveController` 的任何字段重命名都会静默失败
  （`GetField` 返回 null → `SetValue` 抛 NullReference，测试变红但原因是反射而非行为）。
- **置信度**：中。
- **建议**：无条件 `Session.Bind(boot, views)`；用 `LiveHarness` 已有的公开入口
  （`Arrange`/`BindViews`）加一个 `BindBoot(boot)`，不要反射私有字段。
- **需实测**：否。

### [P3] 完成的练习把 `state == Finish` 的每帧处理永久截断

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.cs:275-281`（practice 早退）
  与 `:282-306`（finish / 非 Playing 处理）
- **证据**

  ```csharp
  if (_practice != null && !_practice.IsPlaying)          // 275
  {
      HideSkip();
      _practice.Tick(Time.unscaledDeltaTime);
      return;                                            // ← 282 之后的 finish 处理永远到不了
  }
  if (state == LiveControllerState.Finish && _resultEffectAtMs is long dueMs) { UpdateMusicTime(); ... }
  ...
  if (state != LiveControllerState.Playing) { ...; LatencyCapture.End("play_stopped"); return; }
  ```

- **触发**：full-song practice（`PracticePlan.RecordResult == true`）打到谱尾 → `QuitPractice()` →
  `PreExit` 把 `state` 置 `Finish`；此后 `_practice` 一直非空且 `Completed == true`（`IsPlaying` 恒假）。
- **影响**：从那一刻起每帧都命中 275 行返回：`UpdateMusicTime()` 不再推进、`PresentAfterFailure` 与
  `LatencyCapture.End("play_stopped")` 不再执行，延迟捕获（`latency-*.tsv`）要等到
  `OnDestroy`/`LatencyCapture.End("destroy")` 才收尾。今天可见后果很小（结果动画走的是独立的
  `ResultAnim` 协程），但这是「练习分支先于 finish 分支」的结构性截断：以后任何加在 finish 阶段的
  逻辑都会被练习静默跳过，且不会有人发现。
- **置信度**：高。
- **建议**：完成/退出练习时把 `_practice` 置回 `null`（或加 `_practiceEnded` 标志），让 275 行只承担
  「暂停/切换中冻结一帧」，不要吃掉 finish 阶段。
- **需实测**：否（副作用需实测延迟捕获文件）。

### [P3] `LiveDemoController` 每轮重建 LiveLogic/Session，旧对象只等 GC

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveDemoController.cs` `StartRound()`
- **证据**

  ```csharp
  if (_logic != null)
  {
      _logic.ConnectorAudio.Reset();
      LiveViewExt.Result(_views, (int)LiveResultAnimationType.None);
      LiveViewExt.Retry(_views);
  }
  ...
  using (FrameSpans.Measure("demo.logic"))
  {
      _logic = new LiveLogic(liveBundleBuildData);
      SetUpLogic(_logic);          // → LiveLogic.Setup → Session.Bind + Scheduler.BindNoteCallbacks
  }
  ```

- **触发**：商店/资源包页的演示（以及 `stageOnly` 之外的所有轮次）——每轮约
  `0.9 + 5 × 3.2 ≈ 17 s` 一次。
- **影响**：每轮新增 `LiveLogic` + `LiveSessionState` + `LiveNoteFrame` + `LivePresentationBridge`
  以及 `BindNoteCallbacks` 的全谱委托分配，旧的一整组对象直接变垃圾（没有任何 `Dispose`/`Reset` 之外的
  释放路径）。视图侧的音符池不会重建（`NotesViewManager.CreateNotePoolSteps` 因 `_notePoolDict != null`
  `yield break`），所以这不是池泄漏，而是**托管堆 churn**：页面常开时周期性 GC，低端机上手感是每隔
  十几秒卡一下。注释里已经为「每轮第一帧的重建成本」做了分帧，但没有解决"为什么每轮要重建逻辑"。
- **置信度**：中（重建与 GC 事实可从源码确认；对页面手感的影响未实测）。
- **建议**：`LiveLogic` 复用到下一轮——`Session.Reset` + `ScoreLogic.Setup` + `PracticeRates/Clock` 复位
  已足够回到起点；确需新逻辑时，至少让 `BindNoteCallbacks` 的委托按实例缓存一份。
- **需实测**：是。商店页常开 5 分钟，Profiler 看 GC Alloc/帧尖峰。

### [P3] 延迟反馈为每个 LongNote 判定 `MemberwiseClone` 整条 bar

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LivePresentationBridge.cs:181-198`（`Judged`，克隆在 `:194`），
  `Assets/Game/Runtime/OpenSekai.Game/Live/Notes/LongNote.cs:364`（`CaptureHeadFeedback`）
- **证据**

  ```csharp
  // LivePresentationBridge.cs:188-196
  double time = FeedbackTime(note);
  if (ViewTime < time)
  {
      note.JudgmentViewTime = time;
      if (views != null)
          foreach (var view in views) view?.JudgmentInputFeedback(note);
      Queue(new Pending { Time = time, Note = note is LongNote bar ? bar.CaptureHeadFeedback() : note,
          Kind = ViewEvent.Judgment });
  }
  ```

  ```csharp
  // LongNote.cs:364
  // A short bar may move lanes and acquire its tail verdict before the head effect is drawn.
  internal NoteBase CaptureHeadFeedback() => (LongNote)MemberwiseClone();
  ```

- **触发**：`LiveConfig.HasVisualLatency == true`（玩家设了画面延迟），且该帧的判定因为视觉延迟被推后；
  长条判定越密集，克隆越多。
- **影响**：
  1. 每个被推后的长条判定 `MemberwiseClone` 一整条 `LongNote`（含 `NoteList`/`ViewNoteList`/所有委托
     字段的浅拷贝）进 `_pending` 队列，队列本身还按时间做 `List.Insert` 移位。一次密集长条段（例如
     同时在线的多根 hold）会产生多次克隆，属于延迟反馈路径上的额外 GC。
  2. 克隆与真身共享子列表与回调：一旦以后有人在 `JudgmentVisualFeedback`/`NativeHitSound` 里写
     `note` 状态，写的是克隆（当前这两处只读，所以是隐患不是 bug）。
- **置信度**：中（克隆与共享是确定的；触发频率与 GC 占比未实测）。
- **建议**：队列里存一个轻量快照（`Id / lane / style / effectKind / time / result`）而不是克隆整条 bar。
- **需实测**：是。开启画面延迟、打一首长条密集的谱面，看 Profiler 里 `MemberwiseClone` 的调用次数。

### [P3] HUD 时间戳单调取 Max：一条延迟 trace 会把后续所有 HUD 更新一起推后

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LivePresentationBridge.cs:231-240`（`PresentHud`）
- **证据**

  ```csharp
  private void PresentHud(LiveViewBase[] views, NoteBase note, ViewEvent kind, LiveScore score, int addScore = 0)
  {
      // Cumulative counters must not go backwards if a trace and a regular key present out of order.
      if (note != null) _lastHudTime = System.Math.Max(_lastHudTime, FeedbackTime(note));
      var item = new Pending { Time = _lastHudTime, Kind = kind, Score = score, AddScore = addScore };
      if (ViewTime < item.Time) Queue(item);
      else Dispatch(views, item);
  }
  ```

- **触发**：`FeedbackTime(note)` 对 `HasTimedTraceFeedback` 的音符返回 `note.VisualTargetTime`（一个**未来**
  的谱面时间，见 `:56`）。一条这样的 trace 判定会把 `_lastHudTime` 顶到未来；此后同一帧内其它普通音符的
  combo/score/life 快照全部以这个未来时间入队。
- **影响**：combo 计数器、分数与生命条会在 trace 音符的视觉延迟时长内**冻结**，然后一次性跳变。表现是
  "摩擦条段落里 HUD 卡一下再跳"。设计意图（防止累计值倒退）是对的，但单调 Max 让这条延迟粘到了后续
  无关音符上，而不是只用于同一批快照排序。
- **置信度**：中（机制清楚，用户可见幅度取决于视觉延迟设置，未实测）。
- **建议**：把 `_lastHudTime` 的用途收窄成"同一输入帧内排序"，每帧开始（`BeginFrame`）复位成
  `-inf`，或对普通音符用 `Max(反馈时间, 已发出快照时间)` 但允许 trace 用独立通道。
- **需实测**：是。开画面延迟 100ms+，打一段 friction/friction-flick，录屏看 HUD 是否冻结。

### [P3] 练习标记无上限，且每次增删都重建全部标记节点并同步重写整份 JSON

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/PracticeLiveControls.cs:342`（`ShowMarks`）、`:336`（`SaveMarks`）；
  `Assets/Game/Runtime/OpenSekai.Game/Shared/Playback/PracticeMarkerStore.cs:34-50`
- **证据**

  ```csharp
  // PracticeLiveControls.cs:342
  private void ShowMarks()
  {
      Clear(_markViews);
      Clear(_markHits);
      foreach (double mark in _marks)
      {
          ...
          Image image = LibraryWidgets.Panel("Mark", _markViews, 9f, grey);
          ...
          Image reach = LibraryUi.CreateImage("Hit", _markHits, Color.clear);
          ...
          reach.gameObject.AddComponent<PracticeMarkHit>().Tapped = OnMarkTapped;
      }
  }
  ```

  ```csharp
  // PracticeMarkerStore.cs:39-48 —— 每次保存都读全量、写全量
  Dictionary<string, List<double>> all = ReadAll();
  ...
  AtomicFile.WriteAllText(_path, JsonConvert.SerializeObject(all, Formatting.Indented));
  ```

- **触发**：在同一个谱面上反复点「添加标记 / 删除标记 / 重置标记」。
- **影响**：每次增删都 `Destroy`（`DestroyImmediate` 之外还先 `SetParent(null)`）并重建**所有**标记的
  2 个 GameObject（可见 pill + 大命中区），再加上 `PracticeMarkHit` 组件与闭包；同时主线程同步重写整份
  `practice-markers.json`（包含所有谱面的标记）。标记数量没有上限，`_marks` 可以任意长 —— 长谱上密集
  打点后，一次点击的代价与标记数的平方（重建 × 写盘）相关，文件也无限增长。暂停中卡顿不明显，
  但写盘发生在 `ToggleMark` 的点击回调里。
- **置信度**：高（逻辑确定；实际手感需实测）。
- **建议**：增量增删单个标记节点；给每谱（例如 64 个）和全局谱面数设上限；写盘改为延迟/合并（脏了就写一次）。
- **需实测**：否（上限与写盘策略可直接改）。

### [P3] `IPracticeInputArea.ContainsControl` 忽略坐标；实现与接口语义不一致

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/PracticeLiveControls.cs:428`（`public bool ContainsControl(Vector2 position) => _menu.gameObject.activeSelf;`）；
  接口在 `Assets/Game/Runtime/OpenSekai.Game/Shared/Playback/IPracticeInputArea.cs`；
  调用方 `Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveInputCollector.cs:206-218`
- **证据**

  ```csharp
  // PracticeLiveControls.cs
  public bool ContainsControl(Vector2 position) => _menu.gameObject.activeSelf;
  ```

  ```csharp
  // LiveInputCollector.cs
  internal bool IsPracticeControlTouch(int id, InputTouchPhase phase, Vector2 startPosition)
  {
      if (PracticeInputArea == null) return false;
      if (phase == InputTouchPhase.Began || !_practiceContacts.TryGetValue(id, out bool captured))
      {
          captured = PracticeInputArea.ContainsControl(startPosition);   // 参数被忽略
          _practiceContacts[id] = captured;
      }
      ...
  }
  ```

- **触发**：菜单打开时按下任意位置（包含车道）。
- **影响**：生产实现忽略坐标 —— 只要菜单可见，**任何**触摸都被判成"控件触摸"并被吞到抬起为止。
  今天无害（暂停时 `SoloLiveController.OnUpdate` 在 `:275` 早退，根本不收集输入），但这是两个实现
  语义分叉：测试里的 `Area` 按坐标判断（`PracticeInterfaceTests.cs` 的 `Area`），生产按可见性判断，
  所以"控件外的触摸不吞"这条语义没有任何用例能守住。一旦有人把输入收集挪到暂停之前（或把
  `ContainsControl` 用于半透明/常驻面板），车道触摸会被静默丢弃且测试仍是绿的。
- **置信度**：中。
- **建议**：让实现真的用 `position`（`RectTransformUtility.RectangleContainsScreenPoint(_menu, position, null)`），
  或把接口签名改成 `bool ControlsOpen`，并补一条"菜单打开时车道触摸仍被判为车道"的用例。
- **需实测**：否。

---

## 覆盖与未读

**已读**
- `.review/REVIEW_GUIDE.md`、`.review/scope/module-A.md` 全文。
- `.review/diffs/module-A.diff`：生产部分（28–6486 行）逐块读完；测试部分（6486–11940 行）逐块读完
  （含 `PracticeLiveControls/PracticeForm/PracticeWidgets/LiveDemoController/PracticePlayback/
  PracticeRateHistory/SoloLiveController*`/`ScoreLogic`/`LivePresentationBridge`/`LiveNoteFrame`/
  `LiveSessionState`/`JudgmentScheduler`/`NoteBase`/`HoldPointNote`/`LongNote.*` 全部 hunk）。
- 为核对行号与上下文回读的源码：`BaseLiveController.cs`(12–240, 340–440, 520–680)、
  `SoloLiveController.cs`(112–151, 255–334)、`SoloLiveController.PracticeTransport.cs`(14–73)、
  `LiveLogic.cs`(305–359)、`LiveSessionState.cs`(58–107)、`LiveNoteFrame.cs`(24–53)、
  `LiveNoteSession.cs`(230–316)、`LivePresentationBridge.cs`(20–149)、`LiveInputCollector.cs`(20–99)、
  `ScoreLogic.cs`(44–93)、`PracticePlayback.cs`(1–260 由 diff 全文)、`PracticeRateHistory.cs`、
  `PracticeMarkerStore.cs` 全文、`PracticeSequence.cs` 全文、`NotesViewManager.cs`(20–139)、
  `NotePool.cs`(55–108)、`LiveConfig.cs`(judge window/静态节)、`LongNote.cs`(CaptureHeadFeedback)、
  `TapEffectView.cs`(405–444)、`SingleTimeSourceTests.cs`、`LiveHarness.cs` 全文、
  `LiveTrace.cs`(300–356)、`JudgeTimeData.cs`（确认是 struct）。

**只略读**
- `Core/Scoring/*`（`JudgeWindow`/`ScoreGauge`/`LiveScore`/`NoteResult`）：版本差异读完，未追调用方语义
  （属于计分/判定视角）。
- `Core/Simulation/*`（`InputTimeMapping`/`TimingCompensation`/`LiveTimelineSpan`）：读了 diff；
  音频延迟改造后的**时钟语义正确性**没有系统验证——只确认了三处 `PlaybackForTimeline`/`TimelineForPlayback`
  的往返一致，`MusicReady` 里 `PrepareIngameBGM(cue, currentMusicTimeMs/1000)` 传的是时间轴值而不是
  播放值（比 `StartMusicPlayback` 的 seek 早 L ms），我没有把握判定这是 bug，故未列入。
- `App/UI/LivePausePanel.cs`：只读了 diff（`ArmableRow` 抽成 `LibraryActionRow`、`ApplyCourse` 读
  `DanChallengeService.Local`）；`ApplyCourse` 会往 `_modal.Subtitle.text` 前插一行，`Show` 每次先重置
  subtitle，所以重复暂停不会累积——我看过但没发现新问题。
- 视图层（`LongNoteView`/`NoteLineView`/`PairNoteLineView`/`AccuracyBarView`/`NotesViewManager` 其余部分）：
  只按 grep 命中的行看了，没有逐帧路径通读。
- `Assets/Tests/PlayMode/MaterialPackNoteTests.cs`（+304 新增）：只读了 diff，判断是 PlayMode 素材包绑定
  测试，与本模块不变量关系弱，未评估；`Assets/Tests/PlayMode/LiveMotionTests.cs` 只有删除，未评估删除后
  的覆盖空缺。
- `Assets/Tests/EditMode/Live/FrictionHeadLifetimeTests.cs`(+334)、`LiveMotionClockTests.cs`(+201)、
  `NegativeSpeedSectionTests.cs`(+111)、`NoteLineDrawListTests.cs`(+67)、`BuiltinJudgmentViewTests.cs`(+55)、
  `EditModeAudioTests.cs`(+113)、`LatencyCaptureTests.cs`(+75)、`InteriorPointWindowTests.cs`(+61)：
  只看了 diff 里的断言形状，没有逐条核对是否断言了真实不变量。

**未读 / 判断不了**
- `PracticeTemplate`/`PracticePlan`/`ClipRangePicker`/`ClipPassOverlay`/`PracticeStep` 的源码
  （不在本模块文件清单里，但 `PracticeLiveControls` 与 `PracticeInterfaceTests` 依赖它们）。
- `LiveUtility.CalculateMaxSimultaneousNotes` 的实现（只读了 diff 里"用 `NoteDisplayTimeOffset` 调它"的那行），
  所以上面 P2-2 里"池定容早于改速"的影响幅度只能定性。
- 真机/Profiler 数据：本视角的 P2 都需要实测才能定量；报告里的耗时估计是从遍历次数推出来的，没有采样。
- 音频延迟（`AudioAdvanceMs`/`TimelineForPlayback`）的端到端行为：需要真机听感 + `LatencyCapture`，
  静态审查判断不了，可能藏着别的审查员的 P1。

**剩余风险（按我判断）**
1. 练习拖动/改速的整段重建是本模块最可能被玩家感知的性能问题，也是我唯一有把握的 P2。
2. 练习模式与时间轴交互的**正确性**（片段边界、倍速下的判定窗口、拖回重判、片段结束那一帧的输入）
   主要靠 `PracticeTransport*` 三组用例守，而它们有相当一部分用手搓音符 → 真实谱面的回归风险仍在。
3. `NoteResult.JustPerfect` 被删除、`NoteResult` 枚举值从 7/8 变成 7：我在仓库里没找到按数字序列化
   `NoteResult` 的新代码，但如果外部回放/统计文件按数字存过 8，取出来会变成 `Perfect`（同名不同义）——
   这一类跨版本数据兼容我没有能力静态确认，留给父会话判断是否需要专项检查。
