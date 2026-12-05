# 装饰条判定向 NextRUSH+ 对齐计划

状态：P1–P5 已实现（2026-12-04），EditMode 相关用例全部通过；只剩真机验收。核对日期 2026-12-04，代码基线 `dev` 分支 `79fe8a51`，上游固定版本 `1f086fb6fcc56fcb38cbf9eba6b98dbefc630316`（见[兼容清单](../architecture/next-rush-compatibility.md)）。

计划本身写于编辑器被占用期间，只来自读代码和上游源码。实现时的结论记在「十一、实现记录」，与前文不一致处以实现记录为准。

## 一、目标与已定决定

| # | 决定 | 来源 |
| --- | --- | --- |
| 1 | NextRUSH+ 谱面的装饰条（Guide）相关判定与上游一致 | 用户 |
| 2 | OpenSekai 谱面也能在装饰条上放可判的中间点，规则与上游附着 Tick 对齐 | 用户倾向，建议方案 B |
| 3 | 装饰条下的划键末端与长条尾的划键同一套判定，不需要按下。NextRUSH+ 的 `TailFlickNote` 与 OpenSekai 谱面的装饰条划键末端都改（2026-12-04 确认） | 用户，上游行为已由源码证实 |
| 4 | 中间点从「过线那一帧」判定改为「目标时刻前后一段区间」判定（整体放宽），NextRUSH+ 与 OpenSekai 两边一起 | 用户 |

放宽指的是判定方式，不是改窗口数值。窗口宽度默认沿用现有的 ±5 帧（±83.3 ms，`ConnectionNote.CONTACT_WINDOW_SECONDS`），实现前可以再定。

## 二、上游怎么判（固定版本，读 `sekai/play/note.py`、`sekai/play/connector.py`、`sekai/lib/buckets.py`）

1. **Guide 连接段不判、不吃触摸**：`Connector.update_sequential` 只在 `active_head_ref.index > 0` 时计算输入范围和激活状态，Guide 没有 `activeHead`。
2. **判不判由点自己的 `is_scored` 决定**，与它挂在什么条下无关。非 scored 的（Fake）整串退场、不判、不计分。
3. **Tick（`NORM_TICK` / `CRIT_TICK` / `HIDE_TICK`）**：`is_attached` 或有 `activeHead` 就是 connector tick，窗口为 `EMPTY_JUDGMENT_WINDOW`。
   - 到点帧置 `tick_pending`，下一帧仍未完成就 `fail_late(0.125)`（Miss）。
   - `handle_tick_input`：若 `activeHead` 是按下型头键，头键须先被捕获或结算；之后 `connector_tick_input_bounds()` 取 `attachHead→attachTail` 在当前时刻的几何，加 `get_leniency(kind)` 容差，范围覆盖上一帧到这一帧；任一触摸（不要求新按下）落入就 `complete()`，Perfect，accuracy 0。
   - `update_connector_tick_parallel`：归属尾键已退场则普通 Tick 直接 Perfect；隐藏 Tick 要求尾键有 `slide_end_input`，否则 Miss；头所在连接段是 Fake 激活段时自动 Perfect。
   - 没有 `activeHead` 的附着 Tick 在 Guide 上同样成立，只靠接触，不要求条被按住。
4. **非 Tick 的键挂在装饰条上**：附着只给出 lane/size，判定框在 `target_time` 算一次，之后按各自键型的处理器和窗口判。`get_note_window(kind, attached)` 的第二个参数只对 Tick 有影响。
5. **TailFlick（`NORM_TAIL_FLICK` / `CRIT_TAIL_FLICK`）**：`touch()` 把它分发给 `handle_trace_flick_input`，不是独立 Flick 的 `handle_flick_input`。
   - 注册触摸只要求位置在判定框内、时间在输入区间内，不要求 `touch.started`，也不要求 `captured_touch_id`。
   - 速度过阈值、方向对、触摸时间不早于 `target_time + 1/120 s` 即 `finish_flick`；到点后有位移记录且这一帧没有新划动输入时也结算。
   - `should_do_delayed_trigger` 对它恒为 False；`is_slide_end_flick` 为真时置 `slide_end_input`，供同条隐藏 Tick 判断。
   - 窗口 `SLIDE_END_FLICK_*`：Perfect 3.5/4 帧，Great 6.5/8，Good 7.5/8.5，没有 Bad。
   - 这些只看键型，不看是否挂在装饰条下，也不看有没有 `activeHead`。
6. 其余键型窗口（`TAP_*`、`FLICK_*`、`SLIDE_END_*`、`SLIDE_END_TRACE_*`、`TRACE_FLICK_*`）与 [judging.md](../reference/judging.md) 的数据表一致，本计划不改。

## 三、Tick 与 OpenSekai 键位的对应

| 上游 | OpenSekai | 判 | 改变条形 |
| --- | --- | --- | --- |
| 可见 `TickNote`，作判定段端点 | 预设中间点 `ConnectionNote` | 是 | 是 |
| 可见 `TickNote`，`isAttached` | 添加中间点 `LongHoldCombo`（`IsSkip=false`） | 是 | 否 |
| `TransientHiddenTickNote` | 自动中间点 `LongHoldCombo`（`IsSkip=true`） | 是 | 否 |
| `AnchorNote` | 隐藏连接点 `HiddenConnectionNote` | 否 | 是 |

依据：[中间点的四种形态](../architecture/interior-point-kinds.md)，以及[兼容清单](../architecture/next-rush-compatibility.md)里「隐藏 Tick 和普通谱面生成的半拍点一样」。加载器里 `NextRushConnectorTickNote` 继承 `ConnectionNote`，`NextRushHiddenTickNote` 继承它。

## 四、本项目现状与差距

### 4.1 装饰条下的划键末端

| 情形 | 现状 | 上游 | 差距 |
| --- | --- | --- | --- |
| NextRUSH+ Guide 下无 `activeHead` 的 `TailFlickNote` | `NextRushChartLoader` 建成无父条的普通 `FlickNote`（`case "TailFlickNote"` 一行）。`LiveCandidatePipeline.IsPressStep` 对无父条且处于 `Scrolling` 的 `FlickNote` 返回真，**需要先按下**，再按独立 `Flick` 表判 | 不按下，`SLIDE_END_FLICK_*` | 输入方式和窗口都不同 |
| OpenSekai 装饰条（Guide 或 `isDecoration` 条）的划键末端 | 有父条，`ParentRole` 为 Tail，`IsPressStep` 为假；走常驻通道，任一手指在车道内划动即可，窗口用独立 `Flick` 表（`GradesAsBarPart` 为假） | 同上 | 窗口不同；没有 `FlickTailJudge` 的提前记录和抬起 50 ms 结算 |
| 普通长条的划键末端 | `FlickNote.JudgesAsBarTail`（`ParentRole == Tail && GradesAsBarPart`）为真，走 `FlickTailJudge`（尾键前 125 ms 可记录，抬起或滑出车道 50 ms 后结算，`LongEndJudgement` 窗口） | 同上 | 一致 |

`FlickTailJudge` 本身不读父条状态：它只用 `FlickNote` 的车道、方向、`FlickDistance`、`GradeAsTail`（直接用 `LongEndJudgement`）和 `FinishAsTail`。所以「没有真实父条」不是障碍，障碍是路由开关 `JudgesAsBarTail` 的条件把装饰条挡在外面。

`JudgesAsBarTail` 的使用点（改条件时要逐个核对）：

- `FlickNote.cs`：`Excute`、`IsJudgment`、`Judgment`、`JudgmentFlick`、`CalcNoteResult`、`GradesAsBarPart` 的两处选表。
- `JudgmentScheduler.DriveIndependentNotes` 与 `DriveFlickTail`。
- `LiveNoteFrame` 里 `AdvanceNote` 与 `Excute` 的分支。
- `LongNote.IsIndependentTail`（`FlickNote { GradesAsBarPart: true }`）与 `NoteBase.NotifyParentFinished`。
- `LiveCandidatePipeline.IsPressStep`：无父条的 `FlickNote` 要排除这种末端。

### 4.2 装饰条上的中间点

- `LongNote.Chart.cs`：`AddConnectionNote`、`AddHoldCombo` 无条件 `SetDecoration(IsDecoration)`，覆盖谱面里点自己的标志。转换器先 `SetDecoration(noteBase.isDecoration)`，随后被覆盖。
- `HoldPointNote.CanJudge` 含 `!IsDecoration && parentNote?.IsDecoration != true`；`ConnectionNote.UsesHoldPointJudgment` 要求 `parentNote is { IsDecorativeBar: false }`。装饰条上的点一律不判。
- 装饰条不向判定列表登记它的点：`LiveCandidatePipeline.Register` 只登记装饰条的真实末端；`DriveIndependentNotes` 跳过 `LongHoldCombo`。所以即使放开 `CanJudge`，点也收不到输入。
- 其他依赖父条装饰标志的地方：`LongNoteHead.cs`（`SetDecoration(_bar.IsDecoration)`）、`LongNote.Body.cs` 两处 `!_bar.IsDecoration`、`LongNote.Points.cs`（`HasTailLinkedComboPoints`、`ConnectionNoteTerminate`）、`LongNoteTail.cs` 的 `Child.IsDecoration` 判断。
- 总连击 `LiveUtility.CalculateTotalComboCount` 按 `HasJudgment` 计，放开后「真实」点会自动计入；`LongNote.IsJudgedInteriorPoint` 对任何 `LongHoldCombo` 返回真，不看装饰标志。

### 4.3 帧判定与区间判定

| 点 | 现状 |
| --- | --- |
| 普通谱面条内点（`UsesHoldPointJudgment`） | 已是区间：父条按住或丢手宽限，±5 帧窗，提前接触到点结算 |
| 未绑定长条的独立连接键（`UsesContactWindow`） | 已是区间：自身车道，±5 帧，位置是静态的 |
| NextRUSH+ 带 `activeHead` 的 Tick（`NextRushConnectorTickNote`，`_owner != null`） | **帧判定**：`_pendingAt`，过线帧检查，下一帧 Miss（与上游一致） |
| 不走条身接触窗的预设连接点（`ConnectionNote` 的 `State == Last` 分支） | **帧判定**：`_crossingFrame` 那一帧，下一帧 Miss |

### 4.4 NextRUSH+ 加载器

- `AttachmentHold` 对 Guide 段抛 `Unsupported("装饰段上的附着判定点")`：`_crossChainGuides` 命中，或 `IsTickHold(root)` 为假（Guide 且不是 `IsFakeHold`）。这对应上游「无 `activeHead` 的附着 Tick 挂在 Guide 上只靠接触」的情形。
- 有 `activeHead` 的附着 Tick 走 `TryIndependentTickOwner`/`BindIndependentAttachment`，不受这条限制。
- 路径接触已有基础：`BindConnectorTickInputPaths` 给 Tick 绑 `NextRushTickPathPoint`，`ContainsConnectorInput` 按上一帧到这一帧扫掠。

### 4.5 谱面格式

`ChartNote` 的序列化会给**每个音符**写出 `"isDecoration": false`（`Tools/fixtures/deco-tail-test10/score.json` 与其余夹具均如此）。因此不能把 `isDecoration` 改成「缺省跟随、`false` 表示真实」的三态：旧谱面里显式的 `false` 会被读成「真实」，装饰条上的所有点都会突然计分。

## 五、设计决定

### D1 谱面格式：新增一个可选字段，不动 `isDecoration`

- 在 `ChartNote` 加一个可选布尔字段（暂名 `judgedOnDecoration`，缺省 `false`）。仅当它为 `true`，且点所在的条是装饰条时，这个点按真实点判。
- `isDecoration` 的含义不变：为 `true` 表示该点或该条是装饰。点的有效状态为：`isDecoration` 为真则装饰；否则若所在条是装饰条，则看 `judgedOnDecoration`，为真则真实，否则跟随父条（装饰）；所在条不是装饰条时忽略该字段。
- 旧谱面没有这个字段，行为完全不变。
- 影响范围：`OpenSekai.Core/Charts/ChartNote.cs`、`RuntimeChartConverter`（三处 `SetDecoration` 之后保留该标志）、`LongNote.Chart.cs`（继承逻辑）。SUS 通道不产生装饰点，待核实是否需要改。
- 命名与 JSON 字段名在实现前和你确认一次。

### D2 区间判定规则

适用对象：装饰条上的真实点（OpenSekai 与 NextRUSH+）、NextRUSH+ 带 `activeHead` 的 Tick、以及仍走 `State == Last` 帧分支的预设连接点。

1. 区间为目标时刻前后各 `CONTACT_WINDOW_SECONDS`（默认 83.3 ms，随倍速缩放沿用 `PracticeWindowScale`）。
2. 窗口内每一帧，用**当帧的条身路径范围**判接触，范围沿用 `ContainsConnectorInput` 的「上一帧到这一帧」扫掠，所以条身移动时跟着路径走。装饰条条身会移动，添加点要取到点时刻的 `BodyLaneStart/End`，不能用 `AddHoldCombo` 里写入的条头车道。
3. 触摸判为接触的条件：位置在范围内、阶段不是 Canceled。不要求新按下，不要求手指没抬起。
4. 结算：到点前已有接触，到点时给 Perfect；到点后第一次接触立即 Perfect；到 `target + 窗口` 仍无接触，Miss。
5. 头键先决保留：`activeHead` 是按下型头键时，头键须先被捕获或结算。
6. 严格放宽：区间包含原来的那一帧，原来能判中的现在一定判中。代价是 NextRUSH+ 谱面的 Tick 比官方引擎宽松，成绩口径随之变化，要升 `RULES_VERSION`。

### D3 装饰条下的划键末端

- 新增一个「是自判划键尾」的概念，取代 `JudgesAsBarTail` 里对 `GradesAsBarPart` 的依赖：NextRUSH+ 的 `TailFlickNote`（含无父条的）和 OpenSekai 装饰条的真实划键末端都走 `FlickTailJudge`。
- 无父条的这种末端要从 `IsPressStep` 里排除，并在 `DriveIndependentNotes` 里走 `DriveFlickTail`。
- 窗口统一为 `LongEndJudgement`（等价于上游 `SLIDE_END_FLICK_*`）。
- **已定（2026-12-04，用户）**：OpenSekai 谱面里装饰条（Guide 或 `isDecoration` 条）的划键末端也改成这一套，两边统一。这会推翻 `judging-design.md` 4.1 节「装饰条的末端按独立单键判」中关于划键的部分，并改写下面「测试」里的断言。
- 范围只限划键末端。装饰条下的普通尾（Tap 类）仍按 `Normal` 表判，因为上游 `TailTap` 用的就是 `TAP_*`，与 `Normal` 数值相同；摩擦尾、摩擦划键尾本来就走各自的尾窗口，本期不动。

### D4 加载器

- `AttachmentHold` 里，Guide 段且点没有 `activeHead`、点是计分的 Tick 时，不再抛异常，改成「无归属长条、按附着几何接触判定」的独立 Tick（`_owner == null`，路径输入沿用 `SetConnectorInputPath`）。
- 有 `activeHead` 但归属不一致等其他情形的 `Unsupported` 保持。
- 实现时先找一份会触发这条路径的真实样本，没有的话用手写最小谱面。

## 六、分期

### P0：核实（编辑器可用时先做）

在编辑器里写临时断点用例或看现有用例，回答下面几条，再开始改代码：

1. NextRUSH+ Guide 下 `TailFlickNote` 当前是否真的需要按下（`IsPressStep` 命中）。
2. OpenSekai 装饰条划键末端在现有常驻通道里的实际手感（任一手指划过即可？）。
3. 装饰条自动播放时 `ConnectionNoteAutoJudgment` 是否会对装饰标志的点调用 `AutoJudgment`（`HasJudgment` 为假，门禁条件不拦）。
4. `ScoreLogic` 中遍历 `JudgedPoints` 的那段（`ScoreLogic.cs` 约第 64 行）对装饰点是否有额外过滤。
5. 上游 `handle_trace_flick_input` 与 `FlickTailJudge` 在「到点后无新划动输入才结算」上的差别（上游 `last_flick_input_frame + 1 < frame`；本项目的 `SettleFrame`/抬起 50 ms 逻辑）是否会造成可见差异。

### P1：装饰条下的划键末端（D3）

改动：`FlickNote.cs`、`LongNote.Tail.cs`（`IsIndependentTail`）、`NoteBase.cs`（`NotifyParentFinished`、`GradesAsBarPart` 相关）、`LiveCandidatePipeline.IsPressStep`、`JudgmentScheduler.DriveIndependentNotes`、`LiveNoteFrame`、`NextRushChartLoader` 的 `TailFlickNote` 建点处。

两条路径一起改：NextRUSH+ 的 `TailFlickNote`，以及 OpenSekai 装饰条的划键末端。`GradesAsBarPart` 的另一个用途（Tap 类末端按 `Normal` 表）保持不变，只把划键末端从它的判断里拆出来。`NormalNote`、`FrictionNote`、`FrictionFlickNote` 里的 `GradesAsBarPart` 引用不动。

### P2：区间判定（D2，不含装饰条真实点）

改动：`NextRushConnectorTickNote`（`_pendingAt` 逻辑）、`ConnectionNote`（`State == Last` 分支）。把「当帧路径范围内接触」改成「窗口内累计接触」，保留头键先决和结算时机。

### P3：OpenSekai 装饰条上的真实点（D1、D2）

改动：

1. `ChartNote`、`RuntimeChartConverter`、`RuntimeChartImporter`：读写并保留新字段。
2. `LongNote.Chart.cs`：继承逻辑按 D1 有效状态。
3. `HoldPointNote`、`ConnectionNote`：放开 `CanJudge`，装饰条上的真实点改走路径接触判定。
4. 装饰条上的真实点的输入通道：在 `LiveCandidatePipeline.Register` 里，装饰条登记它的真实点（与真实末端并列）；`DriveIndependentNotes` 不再对这类 `LongHoldCombo` 一刀切跳过，并取到点时刻的条身车道。
5. 自动播放：装饰条真实点要被 `AutoJudgment` 覆盖，且不能让装饰点被误判。
6. 相关的 `!IsDecoration` 判断逐个复核（见 4.2 的清单）。

### P4：加载器（D4）

改动：`NextRushChartLoader.AttachmentHold`、`BindIndependentAttachment`、`BindAttachedHiddenTick`。

### P5：版本与文档

- `PlaySessionContext.RULES_VERSION` 5 → 6，注释追加一行：装饰条下划键末端改自判、中间点改区间判定、装饰条真实点计分。
- 文档：`judging-design.md`（4.1 节两条关于末端的描述、第八节划键尾一行、6.4 节区间规则）、`interior-point-kinds.md`（增加装饰条真实点和区间判定）、`judging.md`（装饰条一节）、`native-next-rush.md`（Tick 判定描述中「到拍帧检查」改为区间）、`next-rush-compatibility.md`、`operations/testing.md`（覆盖范围）、本计划状态。

## 七、测试

只跑相关用例，不跑全量。编辑器可用时按项目约定：

```powershell
pwsh -NoProfile -File Tools/run-tests-in-editor.ps1 -Filter <测试或类名>
```

要改的现有用例：

- `DecorationTailJudgmentTests`：`AFlickEndIsGradedByItsBarsKind` 现在对 `guide`、`decoration` 断言 `Great` 和 `JudgeFrameType.Flick`，改成与 `ordinary` 一样（`Perfect`、`Long_End_Flick`）；`AFlickEndOfADecorativeBarIsSwiped` 与 `AFlickEndOfADecorativeBarIsNotPlayedByAPressAlone` 按 `FlickTailJudge` 的规则改写（尾键前 125 ms 起记录、抬起 50 ms 结算、只按不划不判）。`ATapEndIsGradedByItsBarsKind` 不变。
- `DecorationTailFromChartTests`：夹具 `Tools/fixtures/deco-tail-test10`。
- `NextRushChartLoaderTests`：凡是断言 `Unsupported("装饰段上的附着判定点")` 的用例。
- `InteriorPointJudgingTests`、`InteriorPointWindowTests`：区间规则。
- `LiveContextTests`：`RulesVersion` 的断言随版本号变。

要新增的用例：

1. NextRUSH+ Guide 下 `TailFlickNote`：不按下，从尾键前 125 ms 起划动，抬起 50 ms 后按 `LongEndJudgement` 结算；晚侧无 Bad；只按不划不判。
2. 同一点用 `LiveHarness` 对比普通长条的划键尾，结果一致。
3. 带 `activeHead` 的 Tick：目标时刻前 40 ms、后 40 ms 各接触一次均 Perfect；窗口外无接触 Miss；头键未结算时不判。
4. 装饰条上的真实点（新字段为真）：路径内接触 Perfect、无接触 Miss；条身移动时跟随路径；未设置新字段时仍不判；旧谱面行为不变。
5. 无 `activeHead` 的 Guide 附着 Tick：加载不再抛异常，接触判定正确。
6. 总连击：含真实点的装饰条，全 Auto 仍为 1,000,000。
7. 夹具：在 `Tools/fixtures/` 下新增一份最小谱面（装饰条加真实点和划键尾），路径相对项目根解析，写盘用 `Path.GetTempPath()` 加 Guid，`[TearDown]` 删除。

判定测试按项目约定：用真实谱面经 `RuntimeChartConverter` 转换，`LiveHarness` 驱动真实 `OnUpdate` / `OnInput`；用例里设置 `LiveConfig.LoadMasterConfig()` 与 `LiveConfig.UseLegacyJudgeTiming = false`。

静态检查（不需要 Unity）：

```powershell
pwsh -File Tools/verify-structure.ps1 -CheckAssemblies -RequireNoEmptyDirectories
pwsh -File Tools/verify-coding-standards.ps1
```

## 八、风险与回退

- **成绩口径**：区间判定让 NextRUSH+ 谱面的成绩与官方引擎不再逐项一致。已用 `RULES_VERSION` 隔离，旧成绩按 ADR-0005 不迁移。
- **输入竞争**：装饰条真实点登记进判定列表后，可能与同位置的其他键竞争触摸。点的接触不应吞掉触摸（上游用 `disallow_empty`，本项目对应 `SilencedTouches`），实现时按现有 `UsesContactWindow` 的做法对齐，并用同拍多键用例验证。
- **自动播放**：装饰点被误计入 Auto 会破坏 1,000,000。P3 第 5 步和用例 6 专门卡这一点。
- **高频类改动**：`FlickNote`、`JudgmentScheduler`、`LiveCandidatePipeline` 是判定核心，改前先读 `judging-design.md` 与 `testing.md` 的「覆盖范围」，按其中列出的用例跑。
- **回退**：每期单独提交，P1/P2/P3/P4 彼此不依赖提交顺序以外的东西；P5 的版本号变更跟最后一个改变判定结果的期次同批提交。

## 九、待核实清单

1. 装饰条自动播放对装饰点的处理（P0-3）。
2. `ScoreLogic` 遍历 `JudgedPoints` 是否按装饰标志过滤（P0-4）。
3. SUS 通道是否会产生装饰条或装饰点，是否需要同步新字段。
4. 真实 NextRUSH+ 谱面里是否存在「Guide 上无 `activeHead` 的计分附着 Tick」，没有则 D4 只用手写谱面验证。
5. 上游 `get_leniency(kind)` 与 `get_note_window` 的 Tick 容差具体数值，以及与本项目 `CONTACT_WINDOW_FRAMES`、车道容差（1.25/1.5 轨）的对应关系。
6. `docs/operations/testing.md` 里「`DecorationTailJudgmentTests` 已停放、4 个跳过」的说明是否仍然成立。

## 十、验收

- [x] NextRUSH+ Guide 下 `TailFlickNote` 不按下可判，窗口为 `LongEndJudgement`，与普通长条划键尾同结果。
- [x] 装饰条上的真实点（OpenSekai 与 NextRUSH+）按区间判定，窗口内接触即 Perfect，窗口外 Miss。
- [x] NextRUSH+ 带 `activeHead` 的 Tick 与预设连接点均改为区间判定。
- [x] 旧谱面（无新字段）行为不变：`AutoplayCompletionTests`（含 `baseline_tap`）通过。编辑器里自动打一局的 `1,000,000 / S` 待编辑器可用时复核。
- [x] 含装饰条真实点的谱面全 Auto 为 1,000,000。
- [x] `RULES_VERSION` 已升到 6，相关文档与测试已更新，`verify-structure.ps1` 与 `verify-coding-standards.ps1` 通过。
- [ ] 真机验收按 `docs/operations/device-acceptance-checklist.md` 补装饰条和区间判定两项。

## 十一、实现记录

- **字段名**：`judgedOnDecoration`（`ChartNote`，`DefaultValueHandling.Ignore`，为假时不写出）。只对连接点和添加点生效；点自己是 `isDecoration` 或 `isSkip` 时忽略。转换器生成的自动点仍是装饰。
- **划键末端**：`FlickNote.JudgesAsFlickTail`（`ParentRole == Tail` 或 NextRUSH+ 的计分 `TailFlickNote`）取代 `JudgesAsBarTail`。`LongNote.IsIndependentTail` 对任何条的划键尾都为真。
- **区间判定的范围**：`ConnectionNote.UsesTickWindow`（可见、计分、不走条内点规则也不走独立接触窗的连接点）。最初只覆盖 `IsConnectedVisibleTick`，漏掉了没有归属条的分叉端点 Tick，回归用例 `ForkAndMergeKeepTheSharedKeysAndArmTicksDistinct` 抓到后改成现在的条件。
- **装饰条真实点**：`HoldPointNote.JudgesByBarContact`，按 `LongNote.ContainsLane`（条身当帧车道）判接触。装饰条有这种点时 `LongNote.HasBarContactPoints` 为真，`LiveCandidatePipeline.Register` 登记这些点，`GuideNote.AutoJudgment` 回答它们。这类点不与尾键联动。
- **加载器（D4）**：`AttachmentHold` 遇到 Guide 或跨链装饰段、Tick 没有 `activeHead` 时，可见 `TickNote` 返回空，由 `BindIndependentAttachment` 作为根音符加入，走 `UsesTickWindow` 与 `BindConnectorTickInputPaths` 的路径接触。隐藏 Tick 的同一写法仍报 `Unsupported("装饰段上的附着判定点")`，因为没有找到上游语义和真实样本。
- **真机反馈（同批修复）**：长条尾的摩擦划键反向划动、手指不离开时一直不判，最后 Miss。这是旧问题，不是本计划引入的。核对原游戏后，持条长条和装饰条末端的摩擦划键（OpenSekai、SUS）都改为与划键尾同一套机制（`FlickTailJudge`：不需要按下，早划先记录，手指离开 50 ms 后或到尾时间评分），窗口和车道容差保持独立摩擦划键的（早 108.3 ms、晚 125 ms 只有 Perfect，划反 Great，1.5 轨）。NextRUSH+ 仍按上游。独立摩擦划键保留「划动停下两帧后按划动时刻结算」的修复。用例 `BarFrictionFlickTailTests`、`FrictionFlickTailArmingTests`。
- **已知边界**：装饰条真实点若在条结束前不到 83 ms，条结束时点被 `Terminate` 提前结算：已有接触 Perfect，否则 Miss，晚侧窗口因此变短。普通谱面一般不会这样放点，暂不处理。
- **待核实清单**第 1、2 条已在实现中确认（装饰点 `HasJudgment` 为假，不会被自动播放计分；`ScoreLogic` 的条链统计跳过装饰条，只影响统计）。第 3、5 条仍待核实，第 4 条仍没有真实样本，只有手写谱面用例。
