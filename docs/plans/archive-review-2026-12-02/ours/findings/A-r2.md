# 模块 A 独立审查（审查员 A-R2）

- 范围：`c8a4891b..af6b4f73`，`module-A.md` 的 117 文件（生产 66 / 测试 51），主读 `module-A.diff`（11940 行）。
- 主视角：**数据与契约**——判定/计分结果与谱面数据是否一致（空谱/单音/超长/变速/负时间/NaN）、时间轴 tick 与拍号约束、`RULES_VERSION` 与计分改动的配套、跨场景静态槽的写入/清理时序、练习结果是否进入历史/最佳、判定等级/combo/life/gauge 的边界、序列化与版本兼容。
- 方法：只做静态审查，未运行 Unity、未构建。所有位置均回到源码确认过行号。
- 说明：模块 A 另有 A-r1、A-r3 两份报告。已核对两者的标题，**本报告不重复**它们已列的问题（`ContainsControl` 忽略坐标、demo `_held` 冻结、呈现队列不排空、拖动每帧重建会话、`SetRate` 截断、`TimingSample` 取帧时间等）；本报告只补数据/契约角度**未被他俩覆盖**的部分。

## 汇总

| 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- |
| P2 | 减法计分 HUD 在零判定音符的谱面上回落成 1,000,000 分、S 级 | `ScoreLogic.cs:35-37` | 中 |
| P3 | `BuildTimelineSpan` 只把 `musicEnd` 换了时钟域，`first/last` 没换 | `BaseLiveController.cs:511-515` | 中 |
| P3 | 长条尾部/连接点的判定窗口不随 `PracticeWindowScale` 缩放，与同一条长条的头部不一致 | `LongEndJudgement.cs:16-23`、`LongNoteTail.cs:238`、`LiveConfig.cs:430-440` | 高 |
| P3 | 练习/段位窗口缩放的静态量在 `Setup` 不重置，只在 `OnDestroy` 兜底 | `LiveConfig.cs:426-428`、`BaseLiveController.cs:220-221`、`SoloLiveController.cs:597,668-671` | 中 |
| P3 | `RulesVersion` 写进历史但从不被读取，升版不改变任何资格判定 | `CustomMusicScorePlayHistoryStorage.cs:225,311-312`、`PlaySessionContext.cs:18` | 高 |
| P3 | 文档仍写 `SetNoteSeName(NoteSeIndex)`，该方法已删、打击音已固定 | `docs/reference/live-settings.md:96-99` | 高 |

---

### [P2] 减法计分 HUD 在零判定音符的谱面上回落成 1,000,000 分、S 级

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/ScoreLogic.cs:35-37`；相关：`ScoreLogic.cs:134-147`（`totalComboCount` 可为 0）、`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveDemoController.cs:398-412`（舞台预览用空谱跑逻辑）
- **证据**：
  ```csharp
  var hud = _score;
  hud.totalScore += _score.totalComboCount > 0
      ? CumulativeBaseScore(_scoredNoteCount + RemainingNoteCount) - CumulativeBaseScore(_scoredNoteCount)
      : DEFAULT_TOTAL_SCORE;          // ← 没有音符时直接加到 1,000,000
  hud.rank = _gauge.RankOf(hud.totalScore);
  ```
- **触发**：设置里开启减法计分（`UseSubtractiveScore`），进入商店的舞台预览（`ShopStageDemo` → `LiveDemoController.CreateAsync(..., stageOnly: true)`，其谱面按设计可以没有任何音符），或任何判定音符数为 0 的谱面（`LiveUtility.CalculateTotalComboCount` 与 `MusicData.TotalNoteCount` 都为 0）。
- **影响**：没有可判定音符的舞台上，分数条与评级显示 **1,000,000 / S**；同一次会话的 `PlayResult.Score`/`Rank` 却是 0 / D，两处数值互相矛盾。真实提交的谱面若全是不计分音符（`HasJudgment == false` 的装饰谱）也会走到这条分支。
- **置信度**：中。空谱进入正式开局是否被加载器拒绝没有在本模块内确认（`RuntimeChartLoader` 不在 A 范围），但舞台预览这条路径确定存在。
- **建议**：`totalComboCount <= 0` 时不要加投影值（返回 `_score` 或把 hud.score 归 0），只在有限音符时做 `CumulativeBaseScore` 投影。
- **需实测**：是。开减法计分 → 商店舞台预览看分数条/评级。

---

### [P3] `BuildTimelineSpan` 只把 `musicEnd` 换了时钟域，`first/last` 没换

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/BaseLiveController.cs:511-515`；相关：`BaseLiveController.cs:171-173`（`MusicEndMs`）、`Assets/Game/Runtime/OpenSekai.Core/Simulation/LiveTimelineSpan.cs:93-96`
- **证据**：
  ```csharp
  float audioAdvance = UsesSourceClock ? 0f : timingCompensation.AudioAdvanceMs / 1000f;
  float lastJudgement = last + Math.Max(0f, (float)-LogicClockOffset);
  timelineSpan = new ...LiveTimelineSpan(
      musicStart, musicEnd - audioAdvance, first, lastJudgement, leadIn, playbackStart, playbackEnd);
  ```
- **触发**：设置里音频延迟 ≠ 0（`MIN_AUDIO_LATENCY_MS = -200`、`MAX_AUDIO_LATENCY_MS = 500`，见 `TimingCompensation.cs:9-10`），普通（非练习、非段位变速）开局。`musicStart`、`first`、`lastJudgement` 都按「音频/谱面位置」直接传入，只有 `musicEnd` 减了 `audioAdvance`；构造器随后在同一个域里做 `EndSeconds = Math.Max(MusicEndSeconds, LastNoteSeconds)`（`LiveTimelineSpan.cs:93`），把两个不同域的秒数放进同一个 `Max`。
- **影响**：`EndSeconds` / `ResultEffectSeconds`（进而 `ResultEffectMs`、`OutroSkipAvailableSeconds`、`HasOutroSkip`）在设置了音频延迟时最多偏移 500 ms：结算特效/outro skip 窗口可能在曲子真正结束前后错开（曲尾被切掉一段，或空等多半秒）。默认延迟 0 时无影响，所以不容易在常规自测里暴露。
- **置信度**：中。两处必定同域或都换算才自洽，这一点是确定的；具体偏差方向的绝对值取决于 `TryGetIngameAudibleRange` 返回的是文件位置还是播放位置，我未在 A 范围内追到该实现。
- **建议**：统一域——要么 `musicEnd` 不减 `audioAdvance`，要么把 `first/lastJudgement` 与 `musicStart` 一起换算，并在 `LiveTimelineSpan` 的文档里写明构造参数属于哪个域。
- **需实测**：是。把音频延迟设到 ±200 ms，观察结算特效与曲尾的对齐。

---

### [P3] 长条尾部/连接点的判定窗口不随 `PracticeWindowScale` 缩放，与同一条长条的头部不一致

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Live/LongEndJudgement.cs:16-23`；`Assets/Game/Runtime/OpenSekai.Game/Live/Notes/LongNoteTail.cs:238`；`Assets/Game/Runtime/OpenSekai.Game/Live/Notes/LongNoteHead.cs:187-188`；缩放源：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveConfig.cs:430-440`、`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.PracticeTransport.cs:24`
- **证据**：
  ```csharp
  // LongEndJudgement.cs：写死的毫秒常量，EvaluateHit 里没有任何 PracticeWindowScale
  public const float EARLY_PERFECT_MS = 58.3f;
  public const float EARLY_GOOD_MS = 125f;
  // LongNoteTail.cs:238
  var hit = LongEndJudgement.EvaluateHit(currentTime - Child.MusicScoreInfo.time);
  // LiveConfig.cs:437-439：只有 JudgeTimes 表里的窗口被缩放
  return new JudgeTimeData(..., window.PerfectBeforeJudgeTime * scale, ...);
  ```
- **触发**：练习 plan 的 `JudgmentFollows == false`（`PracticeTransport.cs:24` 于是 `PracticeWindowScale = rate`），把倍速调到 0.5× 或 2×。同一根长条：头部走 `GetJudgeWindow(JudgeFrameType.Long)`（已缩放），尾部走 `LongEndJudgement`（未缩放），`LongNoteHead.cs:187-188` 的连接点入场窗口也未缩放。
- **影响**：慢速（0.5×）练习时头部的谱面窗口缩到一半、尾部仍是原宽度（按真实时间算尾部宽容度翻倍）；快速（2×）时相反，尾部按真实时间只有一半宽容度。玩家在同一个音符的两端得到不同的判定宽容度，练习成绩与实战手感不可比；`docs/architecture/judging-design.md` 的「窗口只在判定偏移处移动」要求这类窗口同源。
- **置信度**：高（代码事实）。是否有意让长尾窗口永远是固定毫秒，没有文档依据。
- **建议**：`LongEndJudgement` 的四个常量乘 `LiveConfig.PracticeWindowScale`（或在 `EvaluateHit`/`Accepts` 入口按缩放后的值判定），并让 `LongNoteHead` 的连接点窗口共用同一处换算。
- **需实测**：是。0.5× 练习里打长条尾判，观察 Early/Late 的宽容度。

---

### [P3] 练习/段位窗口缩放的静态量在 `Setup` 不重置，只在 `OnDestroy` 兜底

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveConfig.cs:426-428`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/BaseLiveController.cs:220-221`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.cs:597,668-671`
- **证据**：
  ```csharp
  // LiveConfig.cs
  internal static float PracticeScrollScale { get; set; } = 1f;
  internal static float PracticeWindowScale { get; set; } = 1f;
  // BaseLiveController.Setup：只重置这两个，没碰上面两个
  LiveConfig.HasVisualLatency = timingCompensation.VisualLatencyMs != 0f;
  LiveConfig.ViewLeadSeconds = timingCompensation.ViewLeadSeconds;
  // SoloLiveController
  if (PracticePlan == null) LiveConfig.PracticeWindowScale = LiveConfig.PracticeScrollScale = danRate;   // 597
  protected override void OnDestroy() { ... LiveConfig.PracticeWindowScale = LiveConfig.PracticeScrollScale = 1f; }  // 668-671
  ```
- **触发**：任何让上一次开局不经过 `SoloLiveController.OnDestroy` 的退出（异常卸载、编辑器域重载打断、以后新增的其它 `BaseLiveController` 子类——`LiveDemoController` 就不碰这两个量）。下一次开局在 `Setup`→`Session.Bind` 之前读到的就是上一局的窗口/滚动缩放。
- **影响**：与判定窗口、note 显示提前量相关的静态量跨局残留：上一局是 0.5× 段位（`PracticeWindowScale = 0.5`）时，下一局普通开局的判定窗口会整体缩到一半，`NoteDisplayTimeOffset` 也按 0.5 缩放——玩家会觉得判定突然变严格、音符提前量突然变短，且无法在设置里解释。当前靠 `OnDestroy` 兜底，正常流程能覆盖，属于时序型缺陷。
- **置信度**：中。正常 `Exit()` 路径会走 `OnDestroy`；我只确认了「`Setup` 不重置」这一事实，没有构造出必定触发的退出路径。
- **建议**：把 `PracticeWindowScale/PracticeScrollScale` 的归 1 放进 `BaseLiveController.Setup`（与 `ViewLeadSeconds` 同一处），让每次开局都从确定状态开始；段位/练习再在自己的流程里覆盖。
- **需实测**：否（静态判断即可），若要复现可在编辑器里打断一次段位退出。

---

### [P3] `RulesVersion` 写进历史但从不被读取，升版不改变任何资格判定

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Playback/PlaySessionContext.cs:18`（`RULES_VERSION = 3`）；写入：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:225`、`:311-312`；应当消费的地方：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/Best30Index.cs:76-86`
- **证据**：
  ```csharp
  // PlaySessionContext.cs
  /// 3 = Great 得 85% 基分，Bad 得 20% 基分。
  public const int RULES_VERSION = 3;
  // CustomMusicScorePlayHistoryStorage.cs
  RulesVersion = rulesVersion,          // 只写
  [JsonProperty("rulesVersion")] public int RulesVersion { get; init; }   // 全仓库无读取点
  // Best30Index.cs:76：资格判定只看 schema 和公式版本，不看 rulesVersion
  if (play.SchemaVersion != 3 || !RankingRules.SupportsFormula(play.FormulaVersion) || ...
  ```
- **触发**：本次提交把 Great 0.85 / Bad 0.2 与新的生命扣减、新的评级门槛（S 990,000 / A 975,000 / B 950,000 / C 900,000，`ScoreGauge.cs:19-23`）一起上线，并按要求把 `RULES_VERSION` 提到 3；但 Best30、成就、玩家资料一律不比较这个字段，v2 记录和 v3 记录继续混在同一个池子里。
- **影响**：同一张谱的 950,000 分在旧门槛下是 S、新门槛下是 C，两条记录都留在历史/最佳里参与 `Ranking Score` 与「`Rank` 为 S」类成就的判定（`AchievementIndex.cs:246-259` 直接读存下来的 `p.Rank` 字符串）。玩家档案里出现「同分不同级」，而 `RULES_VERSION` 这个本该标记差异的字段没有任何作用，改计分规则时按项目规矩升版本号并不能保护旧数据。
- **置信度**：高（已全仓库 grep `RulesVersion`/`rulesVersion`，除写入与测试外没有读取点）。
- **建议**：在资格判定里加 `play.RulesVersion == PlaySessionContext.RULES_VERSION`（或允许一个显式白名单），不匹配的记录标成 `UnknownRules`——`RankingEligibility.UnknownRules` 与它的文案（`ResultCopy.cs:50`）已经存在，缺的只是这个判断。
- **需实测**：否。

---

### [P3] 文档仍写 `SetNoteSeName(NoteSeIndex)`，该方法已删、打击音已固定

- **位置**：`docs/reference/live-settings.md:96-99`；代码：`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveConfig.cs:90-91`、`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/BaseLiveController.cs:298-302`
- **证据**：
  ```markdown
  SetNoteSkinAssetBundleName(Mathf.Clamp(liveSettingData.NoteSkinIndex, 0, 1));
  SetNoteSeName(liveSettingData.NoteSeIndex);      // ← 方法已在本次删除
  SetNoteEffectName(liveSettingData.NoteEffect);
  ```
  ```csharp
  public const string BUILTIN_HIT_SOUND_BUNDLE = "live/tap_se/live_se_key";
  public const string LIVE_COMMON_SOUND_BUNDLE = "live/sound/live_se/common";
  ```
- **触发**：阅读该文档（或被文档指导去改打击音选择）。`LiveConfig.SetNoteSeName` / `GetNoteSeName` / `NoteSeViewName` 本次全部删除，`NoteSeIndex` 成为只被 `MaterialBuiltinSelection.FromLegacy` 迁移的遗留字段；文档同一段还写着「打击音加载也读取这份快照」，而实际固定加载 `live/tap_se/live_se_key`。`LiveSettingData.NoteSeIndex` 仍是可序列化字段（`LiveSettingData.cs:115`），`PlaybackSettingsSnapshot.WithBuiltinSets` 仍会写它，读者很容易以为它还在生效。
- **影响**：文档与实现不符，会误导后续改动去重新接一条已被删除的链路；`NoteSeIndex` 的「历史字段」解释只写在同目录另一处（`live-settings.md:67`），同一页内自相矛盾。
- **置信度**：高。
- **建议**：把示例改成实际的三个 `Set*` 调用并删掉 `SetNoteSeName` 行，把「打击音加载读快照」改成「打击音固定 `live_se_key`，资源包可按槽覆盖」。
- **需实测**：否。

---

## 覆盖与未读

**逐行读过（diff + 源码复核）**：
`OpenSekai.Core/Scoring/{JudgeWindow,LiveScore,NoteResult,ScoreGauge}.cs`、`Core/Simulation/{InputTimeMapping,LiveTimelineSpan,TimingCompensation}.cs`、
`Game/Live/Notes/{ConnectionNote,FlickNote,FlickTailJudge,Friction*,HoldPointNote,LongHoldCombo,LongNote*,NoteBase,ResultPublication,NormalNote}.cs`、
`Game/Live/Runtime/{BaseLiveController,JudgmentScheduler,LiveCandidatePipeline,LiveClock,LiveConfig,LiveContext,LiveDemoController,LiveInputCollector,LiveInputRouter,LiveLogic,LiveNoteFrame,LivePresentationBridge,LiveSessionState,LiveTimeline,PracticePlayback,PracticeRateHistory,ScoreLogic,SoloLiveController,SoloLiveController.Practice,SoloLiveController.PracticeTransport}.cs`、
`Shared/Live/{LongEndJudgement,NoteSpeedRatio}.cs`、`App/UI/{LivePausePanel,PracticeForm,PracticeWidgets}.cs`、`App/UI/PracticeLiveControls.cs`（结构层面，UI 细节略读）。

**只略读**：`App/UI/PracticeLiveControls.cs` 的控件布局/动画数值；`LiveDemoController.cs` 的异步分帧细节（A-r1/A-r3 已覆盖其中的 `_held` 与队列问题）；测试文件全部只读用例名与断言片段，未逐行审。

**没读**：`Core/Charts/{NextRushCompatibility,NextRushScrollTimeline}.cs` 的上下文（本次各 1–2 行改动，已按 diff 判断不影响本视角）；`LiveMotion.cs`、`LiveTouchSample.cs`、`MusicScore.cs`、`NextRushConnectorAudio.cs` 只看了改动块；模块外的消费方（`PlayService`、`CustomMusicScorePlayHistoryStorage`、`Best30Index`、`AchievementIndex`、`DanChallengeService`）只核对到能判定契约为止，未做完整审查。

**已核对、判定为「不是问题」的高风险点**（避免父会话以为漏看）：
- 全 Perfect 严格 = 1,000,000：`CumulativeBaseScore` 与原 `(1e6·i + n/2)/n` 逐位等价，`TakeNextNoteBaseScore` 的 `total <= 0` 分支有守卫（`ScoreLogic.cs:252-268`）。
- `CountChartJudgments` 的 `_holdPoints` 分母：`NextRushChartLoader.ScoringHoldChains()` 只收 `HoldPointNote && HasJudgment`，不会把不可判定点算进分母（`NextRushChartLoader.cs:315-338`）。
- 减法计分 HUD 的槽位错位：`ExpiredHead` 无 score 回调、`RemainingNoteCount` 少减一次，投影公式 `Cumulative(_scored+Remaining) - Cumulative(_scored)` 恰好等于“剩余可得分”，与「超时头消耗槽位」一致（`ResultPublication.cs:19-20,100-110`；`ScoreLogic.cs:162`）。
- 练习结果不入历史/最佳：`LiveContext` 在 `RecordResult == false` 时把 `PlayHistory` 置空（`LiveContext.cs:27`），且 `RankingHistory.Submit` 遇到 `exclusion` 直接不落盘（`RankingHistory.cs:114-115`），`RankingEligibility.Practice` 有对应文案（`ResultCopy.cs:48`）——三条路径都通。
- 序列化兼容：`NoteResult.JustPerfect` 与 `LiveScore.justPerfectCount` 删除后全仓库无 `(NoteResult)` 数值转换/持久化点（已 grep）；新增 `flickJudgments/holdPoints/...` 是 `int?`，`SchemaVersion` 仍为 3，旧记录读成 null 后 `>=`/`==` 判定为 false（`AchievementIndex.cs:22,260-264`）。
- `RULES_VERSION` 确实被提到 3，且在改动同一提交（`f2c6fc15`）里，形式上满足项目约束（因此只报“没有消费点”，不报“忘了升版本”）。
- 段位 0 生命规则三处一致：`DanHistory.cs:113` 与 `SoloLiveController.cs:700-704,729-730` 对「最后一首 0 生命必失败」「非最后一首且 `FailOnZero:false` 可完成」的判断相同，`PreExit` 的 `FailOnZero == false` 分支不是死代码。

**剩余风险**：① 时间轴域换算（本报告第 2 条）只做到「内部不自洽」这一层，真实偏差量取决于 `SoundManager.TryGetIngameAudibleRange` / `GetAudioSyncedUnityTimer` 的域，建议并入模块里审音频时钟的人复核；② 段位/练习的倍速与判定窗口联动只从代码推演，没有实机手感验证；③ 音频/视觉/判定三个补偿量在新时钟模型下的组合只验算了代数一致性，没有逐场景跑通。
