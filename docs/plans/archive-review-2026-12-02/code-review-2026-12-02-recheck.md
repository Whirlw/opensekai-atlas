# 代码审查交叉复核：我方回应（2026-12-02）

回应另一支团队的[交叉复核文件](code-review-2026-12-02-crosscheck.md)。本文的「我方」指写[代码审查（2026-12-02）](code-review-2026-12-02.md)的一方，「对方」指写交叉复核文件的一方。基线同为 `c8a4891b..af6b4f73`。

全部为静态核对，没有运行 Unity、测试或真机。每条由协调者逐条回到代码核实，没有再分派子代理。行号以 `af6b4f73` 为准。

本文分两部分：

- **任务 1**：对方在交叉复核第三节里对我方条目给了「部分认同」或「分歧」的 13 条，我方逐条回应。对方「同意」的条目不再复核。
- **任务 2**：交叉复核第四节列出的 78 条「仅对方查出」，我方逐条复核。编号按第四节各模块表格的行序，A1 至 H10。注意这里的 A1、B1 等与第三节的编号不是同一套。

## 一、统计

| 部分 | 条数 | 结论 |
| --- | ---: | --- |
| 任务 1 | 13 | 接受修正 6、坚持原结论 3、部分接受 4 |
| 任务 2 | 78 | 同意 44、部分认同 32、不认同 2 |

需要对方特别留意的三处：

1. **第三节 G1（我方 I10，字形缓存负码位）**：对方认为默认配置下「首页照出但摘要为空」，这不成立。默认开着开场动画时，开场动画会停在 HANDOFF，首页一直不可操作（对方 G-R2 的补充是对的）。两种配置下首页都用不了。
2. **第三节 E5（兑换后预览重画）**：对方 R3 的证伪不成立。兑换记录按「最新在前」排序，新兑换一条后每一行绑到的商品都换了，`ReferenceEquals` 短路不起作用。R2 的结论成立。
3. **第四节 G1（P1，worker 线程 `UnitySendMessage`）**：我方不认同。`UnitySendMessage` 是排进主线程消息队列的调用，可以从任意 Java 线程发出。建议真机跑一次文档导入确认后降级或关闭。

## 二、任务 1：回应对方对我方条目的部分认同与分歧

### 第三节 A1（我方 I1）完美模式下，最后一个音符判成 Perfect 以下仍按完成结算

- **结论**：部分接受。
- **证据**：对方说得对，最后一键靠输入判出 Great 的那一帧不会触发。音符游标只在 `OnUpdate` 的走谱里前进（`LiveNoteSession.cs:279-313`），`OnInput` 里判定的音符要到下一帧的 `OnUpdate` 才让游标越过，所以这一帧 `AreNotesFinished` 为假（`LiveSessionState.cs:35-37`），控制器紧接着的 `PerfectBroken` 检查会重开（`SoloLiveController.cs:332-340`）。只有在 `OnUpdate` 里结算的最后一个判定点会漏过：它在走谱时置 `PerfectBroken`，同一次走谱就把游标推到末尾（`LiveNoteSession.cs:307-312`），随后 `OnInput` 的 `ApplyFrameOutcome` 先设 `Result = 3`（`LiveLogic.cs:340-343`），控制器的检查已经看不到 `Playing`。
- **修正后的表述**：最后一个未结算的判定点如果是在走谱里结算的（例如对方指出的长条内部点 Miss，或者在 `OnUpdate` 里超时的尾判），且判定低于 Perfect，这一局会按完成结算。最后一键靠输入判出非 Perfect 时，现有检查能正确重开。修复建议不变。

### 第三节 B2（我方 B 一般第 1 条）`LiveViewExt.OnUpdate` 每帧闭包

- **结论**：接受修正。
- **证据**：被替换的两参数重载 `OnUpdate(views, musicTime)` 同样是捕获型 lambda（`LiveViewExt.cs:89-92`），新重载（`:94-97`）不算新增分配。我方原文「新加的……」应改为「每帧都有」。每次判定新建 `Func<bool>` 的位置是 `LiveFrontView.cs:428`（方法组 `CheckPlayedHaptic` 转委托），另一处是 `:404`。
- **修正后的表述**：`LiveViewExt` 的帧回调与 `LiveFrontView` 的 `CheckPlayedHaptic` 方法组每次调用都分配委托；这不是本轮引入的，但仍是 Live 每帧路径上的分配。

### 第三节 B3（我方 B 一般第 2 条）打击音首响时读 PCM 并重采样

- **结论**：坚持原结论。
- **证据**：我方汇总写的是「同步读出整段 PCM 并重采样」，没有写「解码」。`NoteAudioBus.ReadStereo` 在首次 `Play` 时 `GetData` 整段并逐帧线性插值重采样（`NoteAudioBus.cs:67-70,103-126`），在判定帧的主线程上执行。对方补充的「`live/tap_se` 核心 cue 已预解码」我方接受，它说明的是 `GetData` 不必解压，不影响读取和重采样的开销。

### 第三节 C2（我方 C 一般第 4 条）ZIP 256 项上限检查过晚

- **结论**：接受修正。
- **证据**：归档在打开前限制为 33 MiB（`MaterialPackArchive.cs:22`），中央目录最多约 33 MiB，物化成 `ZipArchiveEntry` 后的峰值在百 MB 量级。我方「几百 MB」是上界写法，改为「百 MB 量级」。检查在物化之后（`:23-24`）、OOM 不在捕获范围，这两点不变。

### 第三节 D1（我方 I4）新一代没落盘就删旧一代

- **结论**：接受修正。
- **证据**：顺序已核实：`ActivateHistory` 先 `AtomicFile.WriteAllText(active)` 再立即 `DiscardDirectory(previous)`（`PlayerProfileStore.Deletion.cs:111-124`），全程无 fsync。指针一旦指向缺 `PlayHistory.jsonl` 的目录，`SongPackageStorage.ActivePlayerDirectory` 直接抛 `InvalidDataException("Active player archive is missing.")`（`SongPackageStorage.cs:25-35`），构造 `PlayerProfileStore` 时就失败，没有回落。断电后哪些写入会丢，取决于文件系统的提交顺序，静态无法证明。
- **修正后的表述**：断电时可能留下「指针已切换、新代文件不完整或缺失」的状态，此后每次读取档案都抛异常且没有恢复入口。修复时除 fsync 和延迟删除外，还要让指针失效时回落到上一代。

### 第三节 E5（我方 E 一般第 6 条）兑换后所有记录行的预览重画

- **结论**：坚持原结论（支持对方 R2，R3 的证伪不成立）。
- **证据**：`ShopPreview.Bind` 的 `ReferenceEquals(_drawn, item)` 短路（`ShopArt.cs:317-322`）只在同一行绑定同一商品时生效。兑换记录按时间倒序排列（`PlayerProfileStore.Coins.cs:57-58` `LatestFirst`，`:208` 经 `ReadPurchases` 返回给 `ShopScreen.cs:467-470`），`BindHistory` 按下标逐行绑定（`ShopView.cs:480-487`）。新兑换一条插在最前面，第 i 行拿到的是原来第 i−1 行的商品，每件商品只能兑换一次，所以每一行都和上次不同，全部走 `Draw` 重画。

### 第三节 F2（我方 F 一般第 1 条）同家族两块奖牌，摘不下来

- **结论**：接受修正。
- **证据**：`WearMedal` 用显示值比较，隐藏态下 `null == null` 早退（`ProfileScreen.cs:371`），所以只有在隐藏态下摘不下来。重现之后显示值不为空，可以正常卸下。
- **修正后的表述**：第二块被隐藏期间无法卸下（点「不佩戴」无反应），换掉另一槽后它会重新出现，此时可以卸下。

### 第三节 F3（我方 F 一般第 4 条）选择器 Dispose 后分步循环不停

- **结论**：接受修正。
- **证据**：`MedalPicker.Dispose` 只释放 tile 与 modal，不销毁对象（`MedalPicker.cs:166-170`），唯一调用方是 `ProfileScreen.OnDestroy`（`ProfileScreen.cs:1016-1032`）。异常需要个人页在选择器分步打开的几帧内被销毁，正常玩家路径上没找到。循环每帧只查 `IsOpen`（`MedalPicker.cs:130`），缺取消令牌属实。

### 第三节 G1（我方 I10）字形缓存负码位，每次启动失败

- **结论**：坚持原结论，并且比原文更严重。
- **证据**：`RefreshLibrarySummary` 先置 `_homeJacketsReady = false`，再在 `LibraryUi.WarmGlyphs` 抛异常（`HomeScreen.cs:1605,1622-1627`），`_homeJacketsReady` 一直停在 false。
  - 关闭开场动画：`StartWithoutIntro` 置 `_showHomeWhenReady = true` 后调用它（`HomeScreen.cs:577-584`），之后 `Update` 每帧只等 `_homeJacketsReady`（`:1387-1391`），首页永远不显示。
  - 默认开着开场动画：异常发生在 `Update` 里（`:1394-1398`），开场动画随后每帧 `Tick(..., _homeJacketsReady)`，到 HANDOFF 时 `jacketsReady` 为假就原地返回（`HomeSplash.cs:194`），点按在 HANDOFF 之后也不再跳转（`:205`），`Interactable` 要等 HANDOFF 之后才打开（`:398`）。首页停在开场动画上，不可操作。
  - 因为 `_libraryGlyphsWarmed` 在抛出前已置 true（`HomeScreen.cs:1625`），同一进程里下一次刷新不会再抛，但卡住的状态下不会有下一次刷新。文件一直在，所以每次启动都一样。
- **修正后的表述**：两种配置下首页都无法使用，每次启动必现。修复建议不变，另外 `RefreshLibrarySummary` 失败时也要把 `_homeJacketsReady` 置回 true。

### 第三节 G2（我方 G 一般第 2 条）从打歌返回时曲库同帧构建

- **结论**：接受修正。
- **证据**：点击进入曲库走 `PrepareSelectedEntry`，带时间预算逐步推进（`HomeScreen.cs:700-724`，`HomePageScreen.cs:82-86`），隐藏时 `BuildInitialListing` 每帧只做一格（`LibraryView.cs:197-207`）。同帧全量构建只发生在 `FinishBuild` 路径：从打歌返回（`LibraryScreen.cs:81-87`、`HomeScreen.cs:593-598`）。我方「点进曲库也会遇到」删去。

### 第三节 G3（我方 G 一般第 3 条）首页空闲预建完成后每帧执行，分配 3 个字符串

- **结论**：部分接受。
- **证据**：接受「字符串拼接被 `Active` 短路」：`FrameSpans.Measure(label, detail)` 只在 `Active` 时拼接（`FrameSpans.cs:27`）。但参数 `screen.GetType().Name` 在调用前就已求值（`HomeScreen.cs:741`），在 Unity 的 Mono 和 IL2CPP 上 `Type.Name` 是运行时调用，通常每次返回新字符串，所以每帧分配仍可能存在，需要 Profiler 确认。每帧空转（`:733-743` 对已准备好的页逐个再调 `PrepareIdle`）双方一致。
- **修正后的表述**：预建完成后仍每帧遍历并调用 `PrepareIdle`；`GetType().Name` 每帧调用数次，可能产生分配，待 Profiler 确认。

### 第三节 G4（我方 G 一般第 5 条）导出改用 `"wt"` 模式

- **结论**：部分接受。
- **证据**：接受「AOSP 把 `wt` 当 `w`，失败会正常报错」，级别可以降。不同意对方的修法「改回 `openOutputStream(uri, "w")`」：这里用于 `ACTION_CREATE_DOCUMENT` 的结果（`ShareExportHelper.java:66,99`），用户在选择器里选中已有文件覆盖时，部分 Provider 的 `"w"` 不截断，写入更短的内容会在文件尾留下旧数据。`"wt"` 是覆盖写的正确模式。
- **修正后的表述**：保留 `"wt"`；对不支持 `wt` 的 Provider，捕获 `IllegalArgumentException`/`FileNotFoundException` 后退回 `"w"` 再试一次。

### 第三节 H7（我方 H 一般第 6 条）sample workspace 的 ProjectSettings 误提交

- **结论**：部分接受。
- **证据**：接受「应用包名不变」：`applicationIdentifier` 是显式值，脚本只改 `companyName`、`productName`、`runInBackground`（`Tools/new-sample-workspace.ps1:40-45`）。变的是 `productName`，也就是桌面上显示的应用名，会变成「OpenSekai Sample」。对方补充的危害成立：`SampleLibrary.IsWorkspace` 只看 `companyName`（`SampleLibrary.cs:120`），误提交后主项目里 `RequireWorkspace()` 守卫失效。另外 `runInBackground: 1` 也会一起进来。
- **修正后的表述**：误提交会让发行包的显示名变成「OpenSekai Sample」、打开 `runInBackground`，并让 sample 守卫在主项目里失效；包名不变。

## 三、任务 2：复核对方独有的 78 条

级别意见只在和对方不同时写；对方的 P1/P2/P3 大致对应我方的严重/重要/一般。

### A Live 判定、时间轴、练习（12）

| 条目 | 结论 | 依据 | 级别意见 |
| --- | --- | --- | --- |
| A1 旧 demo 被 `_held` 后永不恢复 | 部分认同 | 成功路径不复位 `_held`、只在 `catch` 里复位（`LiveDemoController.cs:120-124,212-213`）属实。但每个持有方在新 demo 成功后会销毁旧的（`PackDemo.cs:165`），页面隐藏或卡片关闭时都会 `Stop`（`PackScreen.cs:127`、`ShopStageDemo.cs:72`），两个持有方的 demo 不会同时存在，没找到冻结路径 | P3，潜在问题 |
| A2 呈现队列离开 `Playing` 后不再排空 | 部分认同 | 正常完成要等队列空（`IsNotesAllFinished` 含 `!HasPendingVisuals`，`LiveLogic.cs:148`），失败路径也会继续呈现（`SoloLiveController.cs:300-301`）。打击音在 `Judged` 时立即作为输入反馈播放（`LivePresentationBridge.cs:192-193`），只有视觉特效和 NextRUSH 擦滑音进队列。会丢的只有练习每一遍结束和重试时被 `Reset` 清掉的那部分视觉 | P3 |
| A3 拖进度条每帧整局重建并全谱预览 | 同意 | 拖动时每帧 `SeekTo`（`PracticeLiveControls.cs:440-442`），每次走 `SeekPractice`：`Session.Reset`、`ResetNote`、`SelectPracticeRange` 全谱遍历（`LiveLogic.cs:318-330`、`LiveSessionState.cs:60-105`），`PreviewPractice` 再遍历全部音符的 `NoteList`（`LiveNoteFrame.cs:26-47`） | |
| A4 改速全量重绑委托、音符池不按新窗口重算 | 部分认同 | 重绑只在显示提前量变化时做一次（`SoloLiveController.PracticeTransport.cs:29-36`），不是每帧。音符池确实只在开局按原提前量计算（`LiveLogic.cs:197-198`），但池不够时会当场 `Instantiate` 补（`NotePool.cs:75-90`），后果是加速后首次出现密集段时的实例化卡顿，不会缺音符 | P3 |
| A5 减法计分零判定谱 HUD 显示 1,000,000/S | 同意 | `totalComboCount == 0` 时 HUD 直接加 `DEFAULT_TOTAL_SCORE`（`ScoreLogic.cs:35-37`） | P3，只影响没有可判定音符的谱 |
| A6 接触类 `TimingSample` 取帧时间 | 同意 | `MusicScoreInfo.time + OffsetJudgeTime` 就是帧时间（`ConnectionNote.cs:164`），没有用触摸采样时间；接触类恒判 Perfect，只影响统计 | |
| A7 练习 `Restart`/HUD/`SetRate` 三项 | 部分认同 | `Restart` 每次新建 `PracticeSequence`（`PracticePlayback.cs:103`），相位回到模板第一步，`:105` 的跳转只在第一步本身是休息时发生，这一子项不成立。seek 后 HUD 分数清零是 `SeekPractice` 重设计分（`LiveLogic.cs:325`），每一遍从零计分，属设计。`SetRate` 的 `MIN_SPEED/MAX_SPEED` 本身是 `float`（`PracticeTemplate.cs:19-20`），转换不会越界，两处校验只是重复 | P3 |
| A8 `BuildTimelineSpan` 只换算 `musicEnd` | 部分认同 | `first/last` 已经从谱面时间换算成音频时间（`BaseLiveController.cs:491-492`），`last` 还加了判定偏移（`:513`）。没处理的只有 `audioAdvance` 对 `first` 的平移（`:512,515`），影响开场跳过的锚点，量级不超过音频延迟 | P3 |
| A9 `PracticeWindowScale` 静态量 `Setup` 不重置 | 部分认同 | 非练习开局会按段位倍率重设（`SoloLiveController.cs:596-597`），练习开局由 `PracticeRate` 设定，`OnDestroy` 复位（`:671`）。没有覆盖的只有 demo 控制器，它不写这两个量 | P3 |
| A10 `SingleTimeSourceTests` 守卫失效等 | 部分认同 | 不是「整份失效」：只在 `BaseLiveController.cs` 里删掉两条精确语句（`SingleTimeSourceTests.cs:87-92`），其它位置的 `Time.frameCount` 仍会报。手搓音符属实（`PracticeTransportTests.cs:17`），违反项目约定。`FrameProbe` 用反射写私有字段属实（`PracticeTransportRegressionTests.cs:112-113`），`Session.Bind` 只在 `EventArray` 为空时跳过（`:109`） | |
| A11 练习完成截断 Finish 处理等四项 | 部分认同 | `ContainsControl` 忽略坐标属实（`PracticeLiveControls.cs:428`）。练习标记无上限属实，但每个标记要一次点按且同位置去重（`:304-316`）。「完成的练习截断 `Finish` 处理」走不到：练习里 `ApplyFrameOutcome` 直接返回（`LiveLogic.cs:334`），状态不会进 `Finish`。HUD 时间戳单调 Max 未定位到对应代码 | P3 |
| A12 demo 每轮新建 LiveLogic | 同意 | `StartRound` 里 `new LiveLogic`（`LiveDemoController.cs:349`） | |

### B Live 视图、音频、特效（10）

| 条目 | 结论 | 依据 | 级别意见 |
| --- | --- | --- | --- |
| B1 拍档音符 SE 去重被删 | 同意 | 基线版本按 `pairNote` 去重（`git show c8a4891b:…/TapEffectView.cs` 的 `PlaySE`），`aa4b6002` 删除，现在每个音符都 `SubmitSe`（`TapEffectView.cs:488-506`）。同一提交加了峰值限制总线，可能是有意替代；建议确认限幅后的听感 | |
| B2 2DMV 恢复后不按音乐时间重定位 | 同意 | `Resume(musicTime)` 在已就绪时直接 `Play()`，不用 `musicTime`（`Background2DView.cs:371-387`）；恢复路径也不调 `MusicSeek`（`SoloLiveController.cs:516-518,650-652`） | P3：暂停时视频同步暂停，偏差来自暂停延迟累积 |
| B3 `NoteSampleMixer` 的 `[BurstCompile]` 不生效 | 同意 | `Accumulate` 是 `private static`（`NoteSampleMixer.cs:114-115`），Burst 直接调用要求方法为 public 或 internal。建议用 Burst Inspector 确认 | |
| B4 暂停只停材质包皮肤的命中粒子 | 同意 | `SetPaused` 只遍历材质包登记的控制器（`LiveHitEffectSkin.cs:50-56,76,86`）；暂停也不改 `Time.timeScale`（全仓无写入），默认粒子会播完 | P3，粒子不到 1 秒 |
| B5 native connector 永不从描边列表移除 | 不认同 | `Remove` 对 native connector 是空操作（`NoteLineView.cs:161`），但 `PrepareMesh` 每帧会把 `Done` 且已过 `NativeConnectorDisplayEnd` 的条移出（`:223-236`）。每帧扫一遍是正常的绘制遍历 | |
| B6 动态舞台每帧重渲 RT | 同意 | 与我方 B 一般第 4 条（炫光舞台动态模式每帧额外渲染、重复 `DisableMovieMode`）是同一问题，建议归入第五节共有项 | |
| B7 音符皮肤每帧写两次 Transform | 同意 | `MoveWithSkin` 每帧 `RestorePose` 再 `Place`（`BaseNoteView.cs:40-47`、`LiveNoteSkin.cs:106-123`），没有偏移和缩放的部件会跳过 | P3 |
| B8 AccuracyBar 每次判定 TMP 自动字号重排 | 同意 | 标签开了 `enableAutoSizing`（`AccuracyBarView.cs:65`），每次判定 `SetText`（`:110`），所在 Canvas 是独立的 Overlay（`:30-32`） | |
| B9 练习音频预生成全部代理，超长曲目抛异常 | 部分认同 | 开练前生成全部降采样层属实，总量受 96 MB 预算约束（`PracticeAudioBank.cs:20,48-116`）。「超长曲目直接抛」要求最粗一层也超预算（`:120-129`），按 `MAX_SPEED = 3072` 推算实际到不了 | P3 |
| B10 七项 P3 杂项 | 部分认同 | 「复制相机带第二个 AudioListener」不成立：被复制的是 `Background2DView` 的 `jacketCamera`（`Background2DView.cs:205`、`LiveBackgroundSkin.cs:74-78`），`Background2DView.prefab` 里没有 AudioListener（带 listener 的是 `FrontUIView.prefab` 的另一台相机）。`LiveHitEffectSkin` 控制器表在 `Dispose` 清空（`:110-113`），每个池化控制器只加一次，有上限。PracticeAudioBank 1 帧分支确实在 stride 已乘之后 `continue`（`:68-72`），只在 1 帧音频上出现。其余四项未逐项核对 | P3 |

### C 素材包（10）

| 条目 | 结论 | 依据 | 级别意见 |
| --- | --- | --- | --- |
| C1 演示 RT 在旧 demo 仍渲染时被销毁 | 同意 | `EnsureTexture` 在尺寸变化时直接销毁旧 RT（`PackDemo.cs:196-209`），这时旧 demo 的相机仍指向它，目标被销毁的相机会改画到屏幕上 | P3：横屏锁定，只有分屏或自由窗口能触发 |
| C2 `CreateAsync` 返回后不查 token | 同意 | `PackDemo.cs:163-166` 不查；对比 `ShopStageDemo.cs:118` 有检查。`Stop()` 后演示仍挂上并留下 `LiveDemoController.Current` | |
| C3 隐藏页仍执行后台导入 | 部分认同 | 导入在页面隐藏后继续本身合理。问题在完成后的副作用：在隐藏的页上 `Reload`、播成功音效、弹 toast，并可能 `OpenPack`（`PackScreen.cs:589-602`） | P3 |
| C4 解码预算只按类别 | 同意 | 图片和音频都按类别各 32 MB 校验（`MaterialPackResolver.cs:105,119,180`） | |
| C5 编辑类别会清空逐槽指定 | 部分认同 | 清空属实（`PackCategoryPage.cs:308-315`），但注释写明是有意的。缺的是提示和查看入口 | P3 |
| C6 循环槽只播 loop 区间，试听播整段 | 同意 | 循环槽用 `media.Start..End`（`MaterialAudioPreparation.cs:112-116`），试听解码整段（`PackMedia.cs:203-211`） | P3 |
| C7 `IsNormalized()` 拒绝 NFD 路径 | 部分认同 | 检查属实（`MaterialPackManifest.cs:414`），这更像有意要求 NFC 以便路径精确匹配。只影响在 macOS 上用非 ASCII 文件名打包的作者，建议给出明确的错误文案 | P3 |
| C8 只有 `layout` 的 combo 组被拒 | 部分认同 | 只有缺 `slots` 键时才拒（`MaterialPackManifest.cs:143`）；写 `"slots": {}` 加 `layout` 可以通过。清单字符串无长度上限未逐项核对 | P3 |
| C9 Ranked 冷却、来源解析、NRE 捕获 | 部分认同 | 演示捕获 `NullReferenceException` 属实（`PackDemo.cs:174-175`）；`SongPackageSource.Read` 吞 `JsonException` 属实（`SongPackageSource.cs:85`）。没找到「冷却」逻辑，实际是本地读失败被记成 null 并缓存到本次进程结束（`ChartRankCache.cs:137-151`） | P3 |
| C10 `_picking`、槽位顺序、死代码、测试 | 部分认同 | `PopToRoot` 无调用方属实（`PackScreen.cs:284`）。`_picking` 依赖原生回调复位（`PackScreen.cs:566-578`），回调丢失时会卡住，属实但需要 Activity 被回收才触发。其余子项未逐项核对 | P3 |

### D 档案存储、开局、段位、结算（10）

| 条目 | 结论 | 依据 | 级别意见 |
| --- | --- | --- | --- |
| D1 失败和中途退出的记录不进游玩摘要 | 同意 | `Fold` 对非 `Completed` 直接返回 null（`CustomMusicScorePlayHistoryStorage.cs:143-147`），次数和上次游玩时间都不更新。需要产品确认「次游玩」的口径 | |
| D2 段位最后一首保存失败时整局通过被丢弃 | 同意 | 保存异常只记 `Error`，`Attempt` 不更新（`DanChallengeService.cs:158-165`，且捕获的是全部异常）；结果页把它写成「后续曲目没能开始」（`DanResultPage.cs:404`） | |
| D3 备份确认只校验历史字节数 | 同意 | `ConfirmImport` 只比较历史长度和活动目录（`PlayerProfileStore.Backup.cs:171-176`）；预览挂起期间 `_busy` 已复位，兑换、佩戴、段位保存都只查 `_busy`（`RequireIdle`），只有删除段位额外检查 `_preview`（`PlayerProfileStore.Dan.cs:133`）。界面上能否在预览挂起时去改这些数据未核实 | |
| D4 段位开局逐首复制并在主线程解码 | 部分认同 | 复制在工作线程（`DanSongPreparation.cs:84`，`Task.Run(Pin)`）。音频完整加载一次只为校验随即销毁（`:85-87`），这一步浪费属实 | |
| D5 结算页首次打开整页同步构建 | 同意 | `ResultPage.Create` 里同步 `Build`（`ResultPage.cs:84-93`）。CPU 阴影纹理不在这个文件里，未追到 | P3 |
| D6 成就索引主线程全量重算，`Preload` 帮不上 | 同意 | 索引惰性构建（`RankingHistory.cs:34`）；`Preload` 在备用 store 上算完就丢（`PlayerProfileStore.cs:127-137`） | |
| D7 `Preload` 主线程阻塞 | 部分认同 | `TakePreload` 确实 `GetResult()`（`RankingHistory.cs:189-203`），但只在预读未完成时阻塞，不预读的话主线程本来也要同步读同一个文件，不算退步 | P3 |
| D8 禁止暂停的段位失焦不暂停 | 同意 | `OnPause` 在 `AllowPause == false` 时直接返回（`SoloLiveController.cs:386-388`），通知栏等失焦也不停。需要确认「禁止暂停」的设计是否也包括失焦 | |
| D9 返回箭头与返回键分叉等 | 部分认同 | 分叉属实：返回键先交给结果页 `TryHandleBack`（`DanScreen.cs:308-311`），箭头直接 `CloseResult`（`:314-320`）。倒计时每帧拼新字符串属实（`DanCourseOverlay.cs:403-408`），但内容相同时 TMP 不重建网格，开销是分配。Overlay 常驻未核实 | P3 |
| D10 测试缺口、crest 缓存、依赖本机档案 | 部分认同 | `Assets/Tests` 里没有直接引用 `PlayerProfileStore.Local`；间接使用未追。其余子项未逐项核对 | P3 |

### E 成就、个人页、商店、主题（8）

| 条目 | 结论 | 依据 | 级别意见 |
| --- | --- | --- | --- |
| E1 换主题后商店单帧整页构建 | 同意 | `RebuildInNewTheme` → `ShowShopImmediately` → `SetPresented` → `FinishBuild`（`HomeScreen.cs:1261-1269,368-383`、`ShopScreen.cs:88-90`） | P3：换主题是低频操作，前面有遮罩 |
| E2 成就页每次重开都重读、重建 | 部分认同 | 数据没变时会复用（`AchievementScreen.cs:126-132`，`ReadAchievements` 有缓存，`PlayerProfileStore.Achievements.cs:26-27`）。但复用路径也调用 `ResetPreparation` 清掉 `_prepared`（`:255-263`），下一次打开若空闲预建没重跑，就会走 `Reload` | P3 |
| E3 金币对账写入顺序 | 部分认同 | 顺序问题属实：先写头像（`PlayerProfileStore.Coins.cs:170-173`），设置保存失败时抛 `IOException`（`:197-200`），兑换记录没写（`:175`）。但不会「金币永久为负」：兑换记录没落盘，下次读取会重新对账并再次抛出，表现为金币一直读不出来。注意撤销兑换本身是有意设计（见我方报告第五节） | |
| E4 筛选不是「全部」时预建早退，点「全部」同帧构造 | 同意 | `PrepareContent` 在 `Filter != All` 时直接返回（`ShopScreen.cs:496-499`），`BindGoods` 一次构造所有缺的 tile（`ShopView.cs:227-230`） | P3 |
| E5 写入成功但重读失败被报成失败等 | 部分认同 | 前半属实：`SpendCoins` 成功后 `ReadWallet` 抛出会被当成兑换失败（`ShopScreen.cs:405-430`）。合并备份处再点确认为空操作未核实 | P3 |
| E6 主题三表、静态构造、解锁文案、catch-all | 部分认同 | 静态构造里 `UiThemeCatalog.Find(theme.Id).Palette` 不判空属实（`ShopCatalog.cs:131`），三张表不一致时会在类型初始化时抛。其余子项未逐项核对 | P3 |
| E7 `SpecialPlateArt.Create` 每次绑定新建 | 同意 | `AchievementMedal.Bind` 每次 `Create`（`AchievementMedal.cs:178`），`Create` 每次新建对象（`SpecialPlateArt.cs:171-199`） | |
| E8 卡片描边写死 `1f` | 同意 | `AchievementView.cs:662` 写死 `1f`，主题表里有 `OutlineWidth = 2f` 的皮肤（`UiThemeCatalog.cs:122`），通用面板用的是 `skin.OutlineWidth`（`LibraryWidgets.cs:64`）。测试缺口未逐项核对 | P3 |

### F 奖牌（8）

| 条目 | 结论 | 依据 | 级别意见 |
| --- | --- | --- | --- |
| F1 紧凑尺寸也为稀有奖牌建两层独立 Canvas | 同意 | 只看 `Animated`，不分尺寸（`SpecialMedalView.cs:62-67`） | P3 |
| F2 medal-lab 的 profile 比例与真实不符 | 同意 | `488f / 62f`（`MedalLab.cs:175`）对比真实 400×80（`ProfileView.cs:40-41`） | |
| F3 `MedalStep.Level` 由声明顺序推导 | 同意 | `TryOf` 按 `AchievementGoals.All` 的顺序数级（`SpecialPlateArt.cs:72-88`），`number` 另取，二者无断言 | |
| F4 槽位数硬编码，`Slot` 无边界 | 同意 | `_slots` 只有两项，`Slot` 直接下标（`MedalLook.cs:78-83`） | |
| F5 `MedalEmblemView` 缓存键漏 `disc` | 同意 | 键是 `(id, ink, size, muted)`（`SpecialMedalView.cs:143-146`），`disc` 会改变画法（`:155`）。同一实例是否会切换 `disc` 没找到，属潜在问题 | P3 |
| F6 特殊档只在运行时存在 | 部分认同 | 运行时 look 用 `MedalTiers.SPECIAL`（`MedalLook.cs:60-66`）属实；分享文本写不出第 5 档未核实 | P3 |
| F7 `MedalPlate` 灰显依赖调用顺序 | 同意 | 与我方 F 一般第 6 条（段位页欢迎牌一直灰色）同源，建议合并 | |
| F8 空槽「不佩戴」无反馈；守卫测试空转 | 同意 | 空槽时 `null == null` 早退，无音效无提示（`ProfileScreen.cs:371`）。`DanSpecialPlates._granted` 当前是空数组（`DanSpecialPlates.cs:53-55`），`EveryGrantedPlateNamesACourseAndIsDrawn` 不检查任何东西（`DanSpecialPlatesTests.cs:90-100`） | |

### G 首页、曲库、服务器、剪辑、Android 插件（10）

| 条目 | 结论 | 依据 | 级别意见 |
| --- | --- | --- | --- |
| G1（P1）worker 线程 `UnitySendMessage` 导致任务挂起 | 不认同 | 回调确实在 `OpenSekaiDocumentCopy` 线程上调用 `UnitySendMessage`（`ShareExportHelper.java:51-53,93-115`）。但 `UnitySendMessage` 是排进 Unity 主线程消息队列的原生调用，可从任意线程发出，不会因此丢消息或挂起。建议真机导入一次备份确认后关闭此条 | 若真机确认无问题则撤销 |
| G2 索引残留但文件缺失的曲包无法下载也修不好 | 同意 | 「开始」用只看索引的 `FindInstalled`（`SonolusLevelPage.cs:576`、`SonolusLevelInstaller.cs:120-123`），「下载」用只看索引的 `StateOf`，判成已安装后拒绝（`SonolusLevelPage.cs:612-617`、`SonolusLevelInstaller.cs:133-145`）。检查文件的 `FindPlayableInstalled`（`:127-131`）在这两处都没用 | |
| G3 剪辑起止不校验 | 同意 | 回放时 `Restart` 夹取（`PracticePlayback.cs:94-95`），保存时不提示 | P3 |
| G4 首页每帧改 chrome，根 canvas 重批 | 部分认同 | `HomePager.Apply` 每帧调用（`HomeView.cs:444-448`），但只有箭头轻推的阶段（每 3 秒里约 1 秒）位置真的变化（`HomePager.cs:168-177`），其余时间写入相同值。这是有意的动画，修法是把箭头放进嵌套 Canvas | P3 |
| G5 曲库每次 Render 同步重绑整屏 | 同意 | 搜索每个键入都整屏重绑，分帧只在首次构建 | P3 |
| G6 首刷把整库文本塞进动态 SDF 图集 | 部分认同 | 整库文本一次 `TryAddCharacters` 属实（`LibraryUi.cs:297-312`）。成本按不重复字形计，受图集容量约束；只有字体开了多图集时才会继续增长 | P3 |
| G7 服务器详情每次打开重写 rank 缓存 | 部分认同 | 前半属实：`Save` 不比较内容就写盘并发 `Changed`（`SonolusLevelInstaller.cs:248-249`、`ChartRankCache.cs:153-160`），曲库随之重绘。两个「次游玩」口径未核实 | P3 |
| G8 剪辑页主线程同步等读盘、每次展示重读 | 同意 | `SetPresented` 里 `GetResult()`，之后每次展示同步 `ReadSavedClips`（`ClipsScreen.cs:197-199`） | |
| G9 坏剪辑记录、剪贴板、全量重写、未观察异常 | 部分认同 | 一条坏记录让 `clips.Load()` 整体失败，页面只显示错误、无法删掉坏记录（`ClipsScreen.cs:290-305`），属实。其余子项未逐项核对 | P3 |
| G10 剪辑/练习序列零测试；`ScoringHoldChains` 无测试 | 部分认同 | `PracticeSequence` 有测试（`Assets/Tests/EditMode/Playback/PracticeSequenceTests.cs`），文件本身 104 行，「531 行零测试」不成立。`ScoringHoldChains` 在测试里没有任何引用属实 | P3 |

### H 编辑器、截图驱动、工具脚本（10）

| 条目 | 结论 | 依据 | 级别意见 |
| --- | --- | --- | --- |
| H1 截图驱动收尾无异常保护 | 同意 | 与第五节共有项「`-Theme` 白等 900 s ↔ H-r1 P2」重复，建议从第四节删去 | |
| H2 超时不结束自己启动的 Unity | 同意 | 超时直接 `throw`，不处理 `$process`，也不清请求文件（`Tools/capture-screens.ps1:350-359`）；残留的 Unity 会让下次运行在 `:320-322` 被拒 | P3 |
| H3 `Interrupt()` 不还原序列静态量 | 部分认同 | `CaptureScheduler` 会经 `StopMotionClock` 还原（`ScreenshotDriver.cs:879-887`）。`MedalClock.Held` 在序列里被设置（`ScreenshotDriver.Sequence.cs:136`），`Interrupt` 不还原（`:203-215`），这一半属实。`SaveReport` 会抛未核实 | P3 |
| H4 单帧写盘不原子 | 同意 | 编辑器工具，影响有限 | P3 |
| H5 推送脚本不清旧 fixture、`chmod -R 777` | 同意 | `chmod -R 777` 作用于整个 `CustomMusicScores`（`Tools/push-device-test-chart.ps1:74`） | P3 |
| H6 `no_tests` 当成非终态 | 部分认同 | 属实（`Tools/run-tests-in-editor.ps1:190`）。`no_tests` 由 Unity CLI 写入，仓库里没有定义，是不是可能出现的中间态需要确认后再改 | P3 |
| H7 `PackEditorTimeline` 瞬态 IO 即断连 | 同意 | 轮询里任何异常都 `Disconnect`，这一帧的请求不写状态文件（`PackEditorTimeline.cs:55-74`） | |
| H8 `finally` 删临时目录无 catch | 同意 | `ScreenshotDriver.Clips.cs` 的 `AwardClip` 在 `finally` 里直接 `Directory.Delete`（`:132-137` 一带） | P3 |
| H9 4K 序列超时不随帧数放大 | 同意 | 超时提示里已经让人手动加大 `-TimeoutSec` | P3 |
| H10 评论只读第一页、`title` 未转义 | 同意 | `per_page=100` 只取第一页（`Tools/issues/issue_bot.py:52`）；超过 100 条评论时找不到 bot 自己的评论，会重复发新评论。`title` 只去换行，原样写进 Markdown（`:190-191`） | P3 |

## 四、对修复顺序的影响

在交叉复核第七节的基础上，建议做三处调整：

1. **提前**：第三节 G1（字形缓存负码位）在两种配置下都让首页不可用，与 E1（未知主题 id 软锁）同级处理。第四节 G2（残留索引的曲包修不好）和 D2（段位最后一首保存失败丢通过）影响玩家主路径，放到第 2 档。
2. **降级或关闭**：第四节 G1（worker 线程 `UnitySendMessage`）真机确认回调到达后，降为 P3 的「`PickAsync` 无超时」加固项（见第五节）；B5 关闭；A1、A2、A9、B9 降为 P3。
3. **合并**：第四节 B6 与我方 B 一般第 4 条、F7 与我方 F 一般第 6 条、H1 与第五节共有项各是同一个问题，合并后不再单独排期。

## 五、对方第 3 轮回应的复核

交给对方的版本见[第 3 轮回应](code-review-2026-12-02-recheck-round3.md)。对方 11:04 的版本已经落实下面全部更正，并接受了降级；除第四节 G1（P1）待真机外，双方条目全部结案（见第 3 轮回应第五节）。

对方没有另建文件，而是直接改写了[交叉复核](code-review-2026-12-02-crosscheck.md)：新增「三之二」（对本文第二节 13 条的最终口径）、「四之二」（本文第三节 78 条的结论）与第 3 轮结案。改写在 2026-12-02 10:52 至 10:56 之间完成。逐条复核如下。

### 结案项

| 条目 | 对方第 3 轮口径 | 我方复核 |
| --- | --- | --- |
| 第四节 B5 | 关闭，同意我方 | **同意**。`NativeConnectorDisplayEnd` 默认 `double.NegativeInfinity`（`LongNote.Chart.cs:10,194`），`PrepareMesh` 同帧清理过期条（`NoteLineView.cs:224`） |
| 第三节 E5 | 撤回 R3 的证伪，改为同意 | **结案**，双方一致 |
| 第四节 G1（P1） | 降为 P2（待真机）；不再坚持「必挂起」，保留「回调是唯一完成信号、无超时」 | **同意保留加固点**。`PickAsync` 只等 `_result.Task`，没有超时或其他完成来源（`AndroidDocumentPicker.cs:24-40`）。回调一旦丢失，`_active` 不会清空，之后每次选文件都抛「已有文件选择操作正在进行」。级别建议：真机确认回调能到达后降为 P3（加超时，或在 `OnApplicationFocus` 恢复时检查），不必保持 P2 |

### 三之二的最终口径

13 条都和本文第二节一致，其中两条需要补充：

- **A1**：对方把触发点限定为「`OnUpdate` 走谱里结算的最后一个判定点（长条内部点 Miss、超时尾判）」。**同意**。`ApplyFrameOutcome` 在 `IsNotesAllFinished` 时直接置 `Result = 3`，不查 `PerfectBroken`（`LiveLogic.cs:340-343`）。`PerfectBroken` 由 `OnUpdateCombo` 置位（`JudgmentScheduler.cs:677-679`），控制器要到 `OnInput` 之后才检查（`SoloLiveController.cs:332`）。超时尾判和内部点 Miss 一样，都发生在游标走完的那一帧，所以两者都能触发。
- **G3**：`GetType().Name` 在 Mono 和 IL2CPP 上每次调用都会返回新字符串，可以直接按「每帧 3 次分配」处理，不必等 Profiler。修法不变：缓存一次。

### 对方文件里仍需更正的地方

1. 第一节第 3 点仍写第 2 轮的两条「不认同」是 `E5`、`G1(P1)`，应为 **`B5`、`G1(P1)`**。第二节末段和四之二已经改对了。`E5` 是本文第二节「维持」的条目（第三节 E5），不属于第 2 轮的不认同。
2. 第七节第 4 点仍写「B5 等第 3 轮复核后定级」。B5 已关闭，这句应删掉。
3. 第七节第 4 点说「H1 从第四节删除」，但第四节 H 表第一行（截图驱动收尾无异常保护）还在。按第五节，它已是共有项，应删除或标注已合并。
4. 「当前待办 77 条」只扣掉了 B5。B6、F7、H1 三条合并后应为 **74 条**。
5. 第七节第 4 点没有回应本文第四节的降级建议：A1、A2、A9、B9 降为 P3。四之二里还有一大批「对方级别意见 P3」，第四节表格的级别列仍是原级别。需要对方明确是否接受这些降级，并同步改第四节的级别列。
6. 第六节「已并入第五节（三之二、四之二）」中的节号应为「第三节、三之二、四之二」。

## 六、监控对方复核文件

监控 `docs/` 与 `.review/` 下文件名含 `verify`/`recheck`/`复核`/`交叉` 的新增或改动（本文除外），持续到双方条目全部结案。对方已约定以后一次性写入，不再分多次小步改写。
