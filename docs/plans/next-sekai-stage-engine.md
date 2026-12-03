# Next SEKAI 动态舞台引擎计划

> 状态：方案阶段，尚未动工。第 7 节的四项决策已于 2026-12-03 由用户确认。
> 制定日期：2026-12-03，仓库基线 `c799eab7`。
> 上游锁定：Next SEKAI 官方引擎 `bfe61449e20484fd403d5314aba61a740aab3486`（2026-11-01）；NextRUSH+ `5dd119156a7f9041403086134cd0a10c66a3d4c1`（2026-11-28）。两者均为 MIT 许可，NextRUSH+ 是官方引擎的 fork，舞台实体的字段一致。
> 关系：本文取代 [NextRUSH+ 完整谱面支持计划](next-rush-support-plan.md) 中 P5（动态舞台）的做法。固定舞台的原生谱面继续走现有加载器，见 [NextRUSH+ 原生加载](../architecture/native-next-rush.md)。

## 1. 目标与边界

为 Next SEKAI 系谱面（Next SEKAI 官方服的 `coconut-next-sekai-1`、Sbuga 的 `next-rush`、UntitledCharts 的 NextRUSH+）中带动态舞台的谱面，单独实现一套打歌引擎。它与现有引擎（`LiveLogic`、`NoteBase` 体系、`LaneView`）分开，有自己的谱面编译、每帧求值、输入判定和渲染，只在时钟、音频、计分、结算这些与舞台无关的地方复用现有代码。

目标是在锁定的上游版本下，画面几何与判定框和上游一致：镜头、多舞台、舞台变换、遮罩、轨道中心、判定线高度、样式，以及挂在舞台上的全部音符和连接。

不做的事：

- Sonolus 虚拟机或通用 Sonolus 引擎。只实现 Next SEKAI 系这一套语义。
- 技能与 Fever。沿用 [NextRUSH+ 计划 3.2 节](next-rush-support-plan.md#32-技能与-fever-的明确处理) 的约定，相关实体只校验语法后忽略。上游依赖 Fever 的绘制（`fever_boundary`）也不实现。
- 预览（preview）和观看（watch）模式。只做游玩，以及游玩引擎里的自动播放。
- 旧 JSON / SUS 谱面。它们与动态舞台无关，继续走现有引擎。

## 2. 为什么单独做

动态舞台推翻了现有引擎的几条底层假设，在原引擎上打补丁的代价比另起一套更大：

| 现有引擎的假设 | 在哪里 | 动态舞台下的情况 |
| --- | --- | --- |
| 触点先换算成一个轨道小数，之后全部在一维轨道坐标上判定 | `TouchLane.Resolve`、`LiveInputRouter.ResolveJudgmentLane`、`LiveConfig.JudgmentPositions` | 同一触点在不同舞台上对应不同轨道，舞台旋转后轨道轴可以是竖的；判定框是每个音符一个屏幕空间四边形 |
| 只有一条全局判定线 | `LiveConfig.JudgmentPositions`、`widthX` | 每块舞台各有判定线，高度（`yOffset`）随时间变 |
| 音符从固定出生点线性插值到判定线，按进度缩放 | `BaseNoteView.CalcNotePosition` | 上游用指数接近曲线，透视强度 `stageTilt` 可在 0–1 间变化，再叠加每块舞台的仿射变换 |
| 长条网格在轨道空间一次建好 | `LongNote` 与原生连接渲染 | 首尾可以挂在不同舞台上，条身要在两端的变换之间插值，需要逐段细分 |
| 舞台是固定美术资源 | `LaneView`、`LanePart` | 分割线、边框、判定线样式、颜色和透明度都由谱面事件驱动，要程序化绘制 |

另外，上游的舞台格式在 2026 年 4 月到 11 月改过多次（`ZoomChange` 换成 `CameraChange`、加入单块舞台的变换、遮罩移进遮罩事件、9 月加入抬升、11 月加入可配置的旋转中心），`revision` 0/1/2 的抬升含义也不同。把这些放在独立引擎里，跟进上游时不会牵动 JSON / SUS 和固定舞台谱面的判定。

## 3. 上游模型摘要

以下按锁定版本的 `sekai/play/dynamic_stage.py`、`sekai/lib/stage.py`、`sekai/lib/layout.py` 和 `sekai/play/note.py` 整理，实施时以源码为准。

### 3.1 实体

| 实体 | 字段 | 作用 |
| --- | --- | --- |
| `Stage` | `fromStart`、`untilEnd`、四条事件链的首项 | 一块舞台。一局可同时有多块，各有判定线 |
| `CameraChange` | `lane`、`size`、`zoom`、`zoomTargetLane`、`zoomTargetY`、`zoomVerticalAlign`、`rotate`、`stageTilt`、`ease`、`next` | 全局镜头：平移与视野、缩放、旋转、透视强度 |
| `StageTransformChange` | `rotate`、`xLaneTranslate`、`yLaneTranslate`、`elevation`、`anchor`、`rotationCenter`、`rotationCenterXOffset`、`rotationCenterYOffset`、`ease`、`next` | 单块舞台的旋转、平移、抬升 |
| `StageMaskChange` | `lane`、`size`、`maskNotes`、`ease`、`next` | 可见宽度；`maskNotes` 同时裁剪音符画面和判定框 |
| `StagePivotChange` | `lane`、`divisionSize`、`divisionParity`、`yOffset`、`yBeatOffset`、`ease`、`next` | 轨道中心、分割线规格、判定线高度 |
| `StageStyleChange` | `laneColor`、`judgeLineColor`、`judgeLineStyle`、左右边框、`fullWidth`、`laneAlpha`、`judgeLineAlpha`、`divisionLineAlpha`、`noteAlpha`（`alpha` 已弃用）、`ease`、`next` | 外观 |

事件按 `next` 成链，用 0–41 号缓动插值。音符、锚点和连接端点通过 `stage` 字段挂到舞台上。镜像会翻转轨道、旋转角、平移和左右边框。

### 3.2 坐标管线

1. 镜头（`CameraInfo`）决定一个基础布局 `LayoutTransform`：`size` 换算成横向缩放，`lane` 是横向平移，再按 `zoom` 绕目标点缩放、按 `rotate` 旋转。
2. 轨道坐标经接近曲线投到屏幕。`stageTilt` 为 1 时是完整透视（`APPROACH_SCALE^(1-x)` 形式），为 0 时是平面线性，中间按保持消失线不动的切片插值。
3. 每块舞台叠一个 2×3 仿射矩阵 `StageScreenTransform`：先做抬升投影，再绕旋转中心旋转，最后平移。有舞台变换时强制锁定宽高比。
4. 反算触点用矩阵的逆；舞台被压成一条线时改用伪逆。

### 3.3 音符与舞台

- 音符保存相对轨道中心的偏移 `rel_lane`。判定用的轨道在预处理时按判定时刻的轨道中心定死；画面上的轨道随当前轨道中心移动。
- 判定框在预处理时按判定时刻的镜头和舞台姿态算好，是屏幕空间四边形（`compute_hitbox_at_time`）。挑选音符时比较触点到判定线段的距离。
- 长按、滑条和空按每帧按舞台当前几何重算（`FrameInputGeometryContext`）。空按归给最近那块舞台的轨道。
- Flick 方向要扣掉镜头和舞台的旋转角。
- 附着点和长条两端挂在不同舞台时，轨道、判定线高度、透明度和变换都在两端之间插值。

## 4. 架构

### 4.1 程序集与目录

| 部分 | 位置 | 说明 |
| --- | --- | --- |
| 纯数据与数学 | `Runtime/OpenSekai.Core/NextSekai/`，命名空间 `OpenSekai.NextSekai` | 舞台与镜头事件的编译和求值、接近曲线、仿射变换、判定框、遮罩。纯 C#，测试放 `Assets/Tests/Core` |
| 引擎运行时 | 新程序集 `OpenSekai.NextSekai`，目录 `Runtime/OpenSekai.NextSekai/` | 每帧调度、输入与判定、渲染、场景入口。引用 Core 和 Game |
| 接入 | `OpenSekai.App` | 路由、开局、结算回到曲库或服务器详情页 |

依赖方向变为 `App → NextSekai → Game → Core`，App 同时直接引用 Game 和 Core。Game 不得引用 `OpenSekai.NextSekai`。新程序集要加进 `Tools/verify-structure.ps1 -CheckAssemblies` 的边界规则，禁止它引用 App 和 Editor。

纯数学放 Core 而不另建程序集，是因为谱面解析（`NextRushChart`、`NextRushCompatibility`）和缓动（`NextRushScrollTimeline`）已经在 Core，且 `OpenSekai.Tests.Core` 规定只引用 Core 一个项目程序集。

### 4.2 与原引擎的共享边界

| 复用 | 现有代码 |
| --- | --- |
| 谱面解析与兼容预检 | `NextRushChart`、`NextRushCompatibility` |
| 分组变速与 0–41 号缓动 | `NextRushScrollTimeline`（Core）、`NextRushScrollCompiler` 的规则 |
| 时钟与补偿 | `TimingCompensation`、`InputTimeMapping`、`AudioOutputPlan`、`LiveClock` 的音乐时间回推 |
| 原始触摸采集 | `LiveInputCollector`。新场景的正交相机直接用上游屏幕坐标系，`SimTouch.WorldPosition` 即为上游坐标，不用改采集器 |
| 判定窗口与计分 | `JudgeWindow`、`LiveScore`、`ScoreGauge`，数值见 [判定参考](../reference/judging.md) |
| 结算与历史 | `PlayResult`、`PlayResultHandoff`、`IPlayHistoryRecorder`、`PlaySessionContext` |
| 素材 | 当前皮肤的音符、箭头、长条贴图和音效包；连接颜色沿用 `NextRushPalette` 的约定 |

不复用：`LiveLogic`、`NoteBase` 体系、`LiveInputRouter`、`TouchLane`、`JudgeLaneRange`、`BaseNoteView`、`LongNote` 网格、`LaneView`、`ScreenManager` 的打歌页面。

这样分开后，固定舞台谱面的连接、附着、Guide、Damage、Fake 等语义会在两套引擎里各有一份实现。处理方式见第 7 节的决策 2。

### 4.3 开局与路由

- `NextRushCompatibility` 的报告里出现第 3.1 节任一实体时，App 把谱面交给新引擎；否则仍走 `NextRushChartLoader`。`NextRushChartLoader.cs` 里对动态舞台的拒绝改为交给路由判断。
- 新引擎的开局数据放在 `OpenSekai.NextSekai` 自己的静态槽里，由 `PlayService` 在切场景前写入。App 直接引用新程序集，不需要在 Game 里开端口。
- 新引擎用自己的场景（暂名 `NextSekaiLive.unity`，加入构建场景列表），经 `TransitionBlank` 进入，与 `Core` 场景互不加载。
- 成绩经 `PlayResultHandoff` 返回，历史记录走 `PlayHistoryRecorder.Current`，与现有引擎相同。

### 4.4 每帧流程

每帧求两个时间：判定时间（音乐时间加判定偏移）和画面时间（加画面延迟）。

1. 按判定时间采样镜头和各舞台的事件轨，得到判定几何；按画面时间再采样一次，得到画面几何。两次采样都是纯函数，只读编译好的数据。
2. 判定：处理本帧触点，见 4.5 节。
3. 画面：按画面几何生成舞台、音符、连接、特效的四边形，提交渲染。

事件轨采样用游标前进，不在事件之间二分查找。静止的轨在编译时标记为常量，跳过采样。上游 10–11 月的性能提交（变换复用、事件游标、采样区间缓存）可以直接参考。

### 4.5 输入与判定

- 保留 [判定设计](../architecture/judging-design.md) 的不变量：每个可计分判定点只发布一次；按下、抬起、常驻三条通道各管一类事；判定不读视图状态。
- 按下与抬起：音符的判定框在编译时按判定时刻求好。触点落在多个判定框里时，按到判定线段的距离和时间先后挑选。
- 常驻（长按、滑条、Trace）：每帧按判定时间的舞台几何，把触点反算回该舞台的轨道坐标，再检查覆盖。
- Flick：方向先扣掉镜头和舞台的旋转角，再和音符方向比较。
- 空按：归给最近那块舞台的轨道，只决定特效和音效位置，不计分。
- 遮罩：`maskNotes` 打开时裁剪判定框；只影响画面的遮罩不能删掉输入候选。

### 4.6 渲染

- 一台正交相机，坐标系与上游屏幕坐标一致。
- 所有四边形在 CPU 上算好顶点，写进按层排序的动态网格，每层一次绘制。排序键是上游的 z 序（舞台抬升、层级、音符种类）。
- 舞台由程序化四边形拼成：轨道底、分割线（按轨道中心和奇偶）、三种边框、判定线样式、全宽遮盖，样式切换按上游做交叉淡化。舞台贴图沿用项目现有的代码绘制流程：在 `ArtSource/Tools/render.ps1` 里加入分割线、边框、判定线样式等部件，从现有轨道和判定线（如 `HUD/judgeLine.png`）的画法改出来，按 [界面美术风格指南](../reference/ui-style-guide.md) 绘制，来源登记为自制，见 [素材来源](../operations/asset-provenance.md)。不使用上游参考皮肤。
- 长条与连接按段细分，每个顶点各自套用该点插值出的舞台变换。
- 打击特效只取锚点的位置和旋转，保持原尺寸。背景随镜头缩放做补偿。

### 4.7 性能约束

和 [打歌运行时](../architecture/live-runtime.md) 一样，真机开局后关 GC，每帧零分配。编译阶段把事件链展开成数组，运行时不建对象、不用 LINQ、不装箱。网格写入用 `NativeArray`。参考设备 60 FPS，用 Life Reset Button 一类的大谱面和多舞台样本测量。

## 5. 分阶段

| 阶段 | 内容 | 退出条件 |
| --- | --- | --- |
| S0 规格与基准 | 锁定上游版本；搭建在 CPython 里运行上游 `sekai.lib` 的基准生成脚本（上游 `tests/` 已用 `unittest` 直接导入这些模块）；收集真实样本 | 基准脚本能对任意谱面和时刻输出镜头、舞台变换、音符屏幕坐标和判定框；至少 3 张公开可分享的动态舞台谱面入库 |
| S1 Core 模型 | 舞台与镜头事件的编译和求值、接近曲线、仿射与伪逆、判定框、遮罩，以及各 `revision` 的差异 | 与基准逐项比对通过，误差上限在测试里写明 |
| S2 引擎骨架与画面 | 新程序集、场景、开局与结算路径、时钟与音频；音符、连接、舞台绘制；只开放自动播放 | 样本自动播放完整跑完，关键拍和上游渲染截图比对一致；不可上 Rank |
| S3 输入与判定 | 4.5 节全部内容；建立新引擎自己的判定测试夹具，用真实谱面驱动 | 判定用例通过；手动演奏可玩；多舞台交叠、旋转、移动、遮罩的参考用例通过 |
| S4 画面补全 | 全部样式与交叉淡化、特效、粒子、背景补偿、镜像 | 样本逐项核对无缺失 |
| S5 性能与真机 | 零分配、帧耗时、发热 | 参考设备达标，按 [真机验收清单](../operations/device-acceptance-checklist.md) 完成验收，再决定是否开放 Rank |

## 6. 验证

- **几何基准**：S0 的脚本对锁定版本求值，导出 JSON 放在 `Tools/fixtures/next-sekai-stage/`。Core 测试读取后逐项比较，覆盖镜头各字段、旋转中心的各种取值、抬升翻转保护、舞台压成线时的伪逆、`stageTilt` 中间值、镜像。
- **判定**：不手搓音符。用真实谱面经新引擎的编译器转换，由新夹具驱动真实的每帧流程，时钟只前进。
- **画面**：在关键拍用编辑器截图，和上游在同一时刻的渲染对比。截图含第三方谱面内容的不提交。
- **真实样本**：Next SEKAI 官方服的 `coconut-next-sekai-26843` 已知包含动态舞台，可作为第一个样本。另外补充多舞台、相机旋转、抬升、遮罩各至少一张。
- **回归**：现有引擎的测试不应受影响。路由改动后跑 [测试说明](../operations/testing.md) 中 NextRUSH+ 相关的用例。

## 7. 已定决策

以下四项已于 2026-12-03 由用户确认。

1. **判定窗口与计分**：沿用项目规则（`JudgeWindow` 与累积摊分），与现有成绩、Best 30 口径一致。成绩记录里另用一个规则标识，与现有引擎的成绩分开。不照搬上游的判定窗口和计分模式。
2. **新引擎的范围**：先只接动态舞台谱面。新引擎稳定后，再决定是否让它接管全部 Next SEKAI 系谱面，并让现有原生路径退回只服务 JSON / SUS，以免两套连接语义长期并存、行为分叉。
3. **Rank**：S5 前一律不可上 Rank。之后是否开放，看判定手感的真机验收结果。
4. **舞台素材**：用项目自己的代码绘制流程改出来，不使用上游参考皮肤。做法见 4.6 节。

## 8. 风险

- **上游变动快**：锁定版本后跟进上游时，先更新基准再改代码，在本文记录每次升级的差异。
- **两套语义分叉**：见第 7 节决策 2。在接管之前，固定舞台的修复要评估是否同步到新引擎。
- **手感**：判定框按判定时刻定死，舞台高速移动时，画面上看到的音符位置可能和判定框有偏差。这是上游的设计，照搬，并在真机验收中专门检查。
- **工作量**：上游舞台和布局相关代码约 5000 行（`lib/layout.py` 2933 行，`lib/stage.py` 2055 行，`play/dynamic_stage.py` 402 行），还不算音符和连接里接舞台的部分。

## 9. 参考

- Next SEKAI 官方引擎（锁定版本）：[`sekai/play/dynamic_stage.py`](https://github.com/Next-SEKAI/sonolus-next-sekai-engine/blob/bfe61449e20484fd403d5314aba61a740aab3486/sekai/play/dynamic_stage.py)、[`sekai/lib/stage.py`](https://github.com/Next-SEKAI/sonolus-next-sekai-engine/blob/bfe61449e20484fd403d5314aba61a740aab3486/sekai/lib/stage.py)、[`sekai/lib/layout.py`](https://github.com/Next-SEKAI/sonolus-next-sekai-engine/blob/bfe61449e20484fd403d5314aba61a740aab3486/sekai/lib/layout.py)
- NextRUSH+（锁定版本）：[源码树](https://github.com/UntitledCharts/sonolus-next-rush-engine/tree/5dd119156a7f9041403086134cd0a10c66a3d4c1)，其中 `tests/test_dynamic_stage_effects.py`、`tests/test_stage_transform_cache.py`、`tests/test_stage_event_cursors.py` 可作为基准用例的参照
- [NextRUSH+ 兼容基线](../architecture/next-rush-compatibility.md)：实体和字段清单
- [NextRUSH+ 完整谱面支持计划](next-rush-support-plan.md)：固定舞台部分的进度
- [开局数据契约](../architecture/play-session.md)
