# 判定窗口

> 本页只列**数值**。判定权归属、通道分工、长条四段结构与不变量见[判定规则设计](../architecture/judging-design.md)。

本页记的是**当前实现的判定窗口**。改这里的数字等于改手感，提交时必须同时改本页。

## 数据表

判定窗口按**帧**配置（`Sekai.Live.LiveConfig`），`CalcFrameToTime(frame)` 固定按 60 fps 换算（`frame / 60f`），与实际帧率无关。八个数依次是 Perfect / Great / Good / Bad 的**早侧**与**晚侧**。

| 音符 | Perfect（早/晚） | Great | Good | Bad | 早界 | 晚界 |
| --- | --- | --- | --- | --- | --- | --- |
| `Normal` | 2.5 / 2.5（±41.7 ms） | 5 / 5 | 6.5 / 6.5 | 7.5 / 7.5 | 125 ms | 125 ms |
| `Normal_Critical` | 3.3 / 3.3（±55.0 ms） | 4.5 / 4.5 | 6.5 / 6.5 | 7.5 / 7.5 | 125 ms | 125 ms |
| `Flick` | 2.5 / 2.5（±41.7 ms） | 6.5 / 7.5 | 7 / 8 | 7.5 / 8.5 | 125 ms | 141.7 ms |
| `Flick_Critical` | 3.5 / 3.5（±58.3 ms） | 6.5 / 7.5 | 7 / 8 | 7.5 / 8.5 | 125 ms | 141.7 ms |
| `Long`（头） | 2.5 / 2.5 | 5 / 5 | 6.5 / 6.5 | 7.5 / 7.5 | 125 ms | 125 ms |
| `Long_Critical`（头） | 3.3 / 3.3 | 4.5 / 4.5 | 6.5 / 6.5 | 7.5 / 7.5 | 125 ms | 125 ms |
| `Long_End` / `Long_End_Flick`（含 Critical） | 3.5 / 4 | 6.5 / 8 | 7.5 / 8.5 | 7.5 / 8.5 | 125 ms | 141.7 ms |
| `Friction` / `LongHoldCombo`（普通谱面条内计分点） | ±5 帧（±83.3 ms）接触窗 | — | — | — | 83.3 ms | 83.3 ms |
| `Friction_Flick`（含 Critical） | 6.5 / 7.5 | 6.5 / 7.5 | 6.5 / 7.5 | 6.5 / 7.5 | 108.3 ms | 125 ms |
| `Friction_Long`（含 Critical） | 复制 `Friction` 的接触窗 | — | — | — | 83.3 ms | 83.3 ms |
| `Friction_Long_End`（含 Critical） | 复制对应的 `Long_End` / `Long_End_Critical` 表 | | | | 125 ms | 141.7 ms |

普通尾和划键尾实际评分走 `LongEndJudgement`，不是上表的 `Long_End` 行：Perfect、Great、Good 的早侧边界为 58.3 / 108.3 / 125 ms，晚侧为 66.7 / 133.3 / 141.7 ms，边界包含等号，没有 Bad 档。按下候选窗口 `PressCandidateWindow` 为单键与头 ±125 ms、划键早 125 / 晚 141.7 ms。

`IsJudgmentTiming` 的外边界是开区间。单键和普通长条头的输入窗口为早晚各 **125 ms**，普通划键的晚界为 **141.7 ms**。实际发布 Miss 的时机见[判定规则设计](../architecture/judging-design.md#五判定窗口)，条内尾部评分见下文。

这些窗口怎么用（准入、超时、掉帧、摩擦接触）见[判定规则设计 · 判定窗口](../architecture/judging-design.md#五判定窗口)。

## 数据来源与测试

普通谱与 NextRUSH+ 原生谱共用 Perfect 判定档，Bad 单独计数，自动播放记为 Auto。普通与高亮的独立 TraceFlick 使用提前 6.5 帧、延后 7.5 帧的输入窗口。普通长条尾和独立 Release 使用相同的近期按键保护：同指最近一次有效按键距抬手不超过 1/6 秒时，只有落在尾键 Perfect 窗内的抬手可以结算。

这八组帧数与项目早期整理的判定分析逐项吻合（83.3 / 110 / 116.7 / 125 / 125 / 141.7 全部对上），数值已固化在 `LiveConfig` 与测试里。早期分析资料未随仓库分发。测试 `Assets/Tests/EditMode/Live/JudgeFrameTableTests.cs` 把换算与窗口宽度钉死。

## 判定时机的两种模式（可在设置里切换）

判定时机有两种模式，曲库「设置 → 判定时机」切换，写入 `LiveSettingData.UseLegacyJudgeTiming`，下次开局生效：

| 模式 | 取值 | 行为 |
| --- | --- | --- |
| 触摸时刻（默认） | `false` | 用触摸事件自身的时间戳，映射偏移限制在 `[-250 ms, 0 ms]`，见 `LiveLogic.ResolveInputMusicTime` |
| 下一帧（旧式） | `true` | 沿用旧式公式 `(touch.time - gameTime) × 1/60 + frameTime`，延迟被缩小 60 倍，等价于按当前帧判定 |

旧式把秒当成了帧，不要把它当作更精确的模式。保留它只是为了让习惯那种手感的人不用改代码。两种模式的数值差异由 `Assets/Tests/EditMode/Live/JudgeFrameTableTests.cs` 里的 `LegacyTimingShrinksLatencyByOneFrame` / `LegacyTimingDoesNotClampButSampledTimingDoes` 固定。

另外两处机制**已经实现**，数值来自 `Assets/Graphics/Resources/live/config/LiveBundleBuildData.asset`（配置资产），不是硬编码：

| 项 | 取值 | 用法 |
| --- | --- | --- |
| 单键轨道容差 `_normalNoteOffsetX` | 1.25 轨 | `JudgeLaneStart = laneStart − offset`、`JudgeLaneEnd = laneEnd + offset`，判定时看触摸轨道是否落在区间内 |
| 长条 / 划键容差 `_longNoteOffsetX` / `_flickNoteOffsetX` | 1.5 轨 | 同上，按 `LiveUtility.GetLaneOffset(category)` 选择 |
| 划键滑动距离 `_flickDistance` | 0.0328 英寸/帧（**5 cm/s**） | 触摸位移先按 1/60 s 归一化，再要求 `sqrMagnitude > _flickDistance²`；经 `Screen.dpi / 2.54` 换成像素 |
| 划键方向 | 点积 ≥ 0 | `requiredDirection` 为 `(-1,1)` / `(1,1)` / 上；`Vector2.Dot(touchDelta.normalized, requiredDirection.normalized) >= 0`（±90°，合计 180° 范围） |

数值口径已定：划键距离现在是 **5 cm/s**（`JudgeTuning.SHIPPED_FLICK_DISTANCE_INCHES = 5/2.54/60`，资产 `_flickDistance = 0.032808` 英寸/帧），即先前分析里的「5 cm/s」；资产里曾经是 5 in/s ≈ 12.7 cm/s。

判定区间与滑动的分工：**时间**决定 Perfect/Great/Good/Bad，**轨道与滑动**决定这个音符收不收得到输入（`FlickNote.JudgmentFlick` 要求 `distance && trueDirection` 同时成立）。

## 装饰条（Guide）怎么判

装饰条不判、也不接输入；末端如果放了点按类的可判定音符，它按独立单键身份参与判定；划键末端按长条尾划键判（不需要按下，`Long_End_Flick` 窗口）。谱面给条上的点标了 `judgedOnDecoration` 时，这个点是真实点：目标时刻前后 ±83.3 ms 内有手指落在条身上即 Perfect，否则 Miss。规则（含谱面 `isDecoration` 标志的处理）见[判定规则设计 · 判定与可见是两个独立标志](../architecture/judging-design.md#41-判定与可见是两个独立标志)。真实谱面驱动用例：`Assets/Tests/EditMode/Live/DecorationTailFromChartTests.cs`（夹具 `Tools/fixtures/deco-tail-test10/score.json`）。

## 摩擦与隐藏（Friction / FrictionHide）

这两类在谱面里是两个**不同的** `category`，运行时也必须保持不同——2026-11-07 之前转换器把它们合并成同一个「无判定载体」，代价是摩擦既没有判定、也没有声音、也没有尾键（见 [判定通道与解耦收尾](../archive/judging-2026-11/judgment-channel-brief.md) §5.3）。

| 谱面类别 | 运行时类型 | 有判定 | 有声音 | 说明 |
| --- | --- | --- | --- | --- |
| `FrictionLong` | `FrictionLongNote` | 是 | 是（起手一声 `se_live_trace`，按住时与普通长条一样放 `se_live_long` 循环音） | 能擦的条，起手与尾巴都要能听出来 |
| `FrictionHideLong` | `FrictionHideLongNote` | 否 | 起手无声；按住时与普通长条一样放 `se_live_long` 循环音 | 隐藏起点的条，收持握输入驱动内部标记 |
| `Friction` | `FrictionNote` | 是 | 是（打到就一声 `se_live_trace`） | 单音符或长条末端 |
| `FrictionHide` | `FrictionHideNote` | 否 | 否 | 半拍隐藏标记 |

一次性的打击音只对**有判定的**摩擦音符成立；隐藏摩擦没有打击音，`TapEffectView` 对 `FrictionHide*` 类别显式 `return`。持续音按原游戏处理：不论起点是普通键、摩擦键还是隐藏，条被按住时都放长条循环音（`LongTapEffectView.HoldCueName`）。NextRUSH+ 条的持续音由 `NextRushConnectorAudio` 另行负责。

画面延迟只决定判定特效什么时候播放，不改变判定结果：TraceFlick 始终按自己的判定区间评级，同一次划动在画面延迟为 0 与非 0 时结果相同（`FrictionFlickTailArmingTests.VisualLatencyDoesNotChangeATraceFlickGrade`）。设置非零画面延迟后，Friction 的有效接触和 FrictionFlick 在命中点之前的正确划动（按自身区间本就是 Perfect）会在输入时结算，晚于命中点的划动仍按自身区间评级。NextRUSH+ 的 Trace、TraceFlick 及其长条端点也遵循此规则。提前命中时，擦键继续移动，到达画面判定线的那一帧播放打击音，同时显示判定文字和特效。如果命中时擦键已经到线，这三项反馈都在命中当帧触发。擦划方向错误但仍有打击音（例如 Great）时，也按画面到线时刻播放。擦键长条的头到线时，若手指仍按住，就开始播放持续音。吸附在判定线上的条头在画面中的条尾到线时消失。画面延迟为 0 时沿用原有时序。

普通音符按判定发生的谱面时刻显示反馈。例如，画面比判定时钟慢 100 ms 时，提前 60 ms 打出的 Great 仍比画面中的到线时刻早 60 ms。音符消失、判定文字、FAST/LATE、特效和准确度条一起更新，连击、分数与生命值按结算顺序显示。打击音和振动仍在输入结算时触发。练习跳转会清除上一遍待显示的反馈。

手动游玩时，画面延迟设为 −100 ms、判定延迟设为 +30 ms，准点命中的普通音符会在输入后约 70 ms 显示反馈。判定延迟改为 +100 ms 时，两条时钟对齐，反馈在判定当帧显示。自动游玩忽略判定延迟。

## 长条尾巴怎么判

抬手归属、去重和快速点按限制见[判定规则设计 · 抬起的归属](../architecture/judging-design.md#74-抬起的归属)，划键尾见同文第八节。这里只列数值：

- 普通尾按抬手样本映射出的音乐时间减尾键时间走 `LongEndJudgement`，边界见上文数据表；车道用尾键的 `JudgeLaneStart/JudgeLaneEnd`，普通尾与单键同为 1.25 轨容差。
- 划键尾的早划在手指抬起或离开尾键车道后 3/60 s（音乐时间，`LongNote.HoldGraceSeconds`）评分；尾时间及之后的有效划动立即评分。
- 条身丢手进入 `Last`（灰），宽限同为 `HoldGraceSeconds = 3/60 s ≈ 50 ms`，比较音乐时间。期间有手指回到车道则恢复按住态，否则进入 `Release`。

回归用例：`Assets/Tests/EditMode/Live/TailReleaseLaneTests.cs`、`Assets/Tests/EditMode/Live/HoldQuotaTests.cs`。

> 头、体、尾解耦的历史分析见 [条尾三类](../archive/judging-2026-11/tail-classes.md) §十二/§十三；其中待办描述对应记录时的状态。

## 倍速下的判定窗口与下落速度

练习、剪辑和段位都能以 1x 以外的倍速游玩。两项设置各自决定是否跟随倍速：

| 设置 | 跟随倍速 | 不跟随倍速 |
| --- | --- | --- |
| 判定窗口（`LiveConfig.PracticeWindowScale`） | 窗口按谱面时间计，2x 时每档窗口的实际时长减半 | 窗口保持 1x 时的实际时长 |
| 下落速度（`LiveConfig.PracticeScrollScale`） | 音符在屏幕上的停留时间按倍速缩短，2x 时下落快一倍 | 音符下落速度和 1x 相同 |

「不跟随」覆盖全部窗口：按下类窗口（`LiveConfig.GetJudgeWindow`）、长条尾与独立抬手（`LongEndJudgement`）、尾划（`FlickTailJudge`）、擦键与擦划（`FrictionNote`、`FrictionFlickNote`）、条身越线时刻（`LiveConfig.ScaledJudgeTime`）都乘同一个倍率，换算回真实时间与 1x 相同（`RateScaledWindowTests`）。

- **练习和剪辑**：由游玩模式卡里「下落速度跟随倍速」「判定窗口跟随倍速」两个开关决定，默认都打开（`LibraryModes.SpeedFollows` / `JudgmentFollows`）。
- **段位**：两项永远不跟随。设了倍速的曲目只是听起来更快或更慢，判定窗口和下落速度都和 1x 相同。
- **倍速标识**：不是 1x 时，打歌画面右下角显示倍速（例如「2x」，`LiveRateBadge`）。颜色只看判定窗口：跟随倍速是琥珀色，不跟随是天蓝色，下落速度跟不跟随都不影响颜色。练习的倍速可以中途调整，标识随之变化。
- **结算页**：全曲练习的结算页在「通关 / 手动演奏」后面加一个同样配色的标签，显示这一局经历过的倍速；中途调过倍速时写成范围，例如「0.7x–1x」。段位结算的逐曲成绩把每首的倍速写在难度后面，天蓝色。
- **终乐章**：段位里有任意一首倍速低于 1x 时，通过这个段位不计入「终乐章」。

## 相关文档

- [谱面与曲包](../architecture/chart-package.md)
- [Live 运行时](../architecture/live-runtime.md)
- [项目索引](../INDEX.md)
