# OpenSekai 代码审查（2026-12-02）

**范围**：`c8a4891b..af6b4f73`，即上次审查（2026-11-20）归档之后的 244 个提交。审查了其中改动或新增的 488 个代码文件（C#、Java、PowerShell、Python、CI 配置），约 7.2 万行新增，测试代码只作为佐证，不单独审查。其中 `94f040c..e4583de` 这一段另有 [0.7.0 至 0.8.0 代码审查](../../archive/code-review-0.7.0-to-0.8.0.md)，当时修掉的问题在 HEAD 上已不存在，本轮没有重复报告。

**方法**：按代码位置分成 8 个模块，每个模块由 3 名审查者（Opus 子智能体）各自独立做静态审查，共 24 份报告，原文在 [archive-review-2026-12-02/](README.md)。审查期间没有运行 Unity、测试或真机。协调者合并了重复条目，按统一标准重新评级。对严重和重要的条目，协调者又回到代码里逐条核实，结果在每条的「核实」一栏。

**统计**：原始报告共 111 条，合并后 65 条，另有协调者跑结构检查时发现的 1 条；I5 经确认是有意设计，已撤回。共 65 条：严重 2、重要 12、一般 51。

| 模块 | 严重 | 重要 | 一般 |
| --- | ---: | ---: | ---: |
| A Live 判定、时间线与练习模式 | 2 | 1 | 3 |
| B Live 视图、音频与特效 | 0 | 1 | 7 |
| C 素材包 | 0 | 1 | 11 |
| D 档案存储、开局、段位与结算 | 0 | 3 | 4 |
| E 成就、个人页、商店与主题 | 0 | 1 | 8 |
| F 奖牌 | 0 | 1 | 7 |
| G 首页、曲库、服务器与 Android 插件 | 0 | 2 | 5 |
| H 编辑器、截图驱动与工具脚本 | 0 | 2 | 6 |

评级标准与简报一致。严重：判定或计分出错、存档或成绩丢失、发行版可触发的崩溃或安全问题。重要：玩家可见的功能错误、泄漏、明显卡顿。一般：边角问题、测试缺口。「n/3」表示 3 名审查者中有几人独立报了同一问题。

## 一、结论

1. **判定是这轮最需要先修的地方。** 段位变速和练习的「判定不跟随倍速」只缩放了按下类窗口（3/3）。11-26 的提交让「画面延迟」设置改变了 NextRUSH 擦滑的判定结果，违反了「画面延迟只移视图」（2/3）。两条都已核实。完美模式最后一键的问题也在同一块代码里。
2. **存档在出错路径上不够稳。** 历史文件里只要出现一行半截记录，备份导出和清空就永远失败（3/3）。`dan.json` 或 `achievements.json` 解析失败时，之后每局都写不进历史，结算卡住。这两条都不是正常使用能触发的，但一旦触发，应用内没有任何恢复手段。
3. **几处坏数据会让应用卡死或崩溃**：未知主题 id 让商店无限重建首页（3/3），字形缓存里的负码位让每次启动都失败，第三方素材包可以让预览卡把内存耗尽。
4. **12-02 的长帧优化带进了一个回归**：奖牌选择器改成开关自己的画布（`stayAwake`）之后，关着的选择器里的动效奖牌仍然每帧重建网格（3/3）。
5. 其余多是性能和边角问题。审查者也明确核对过一批没有问题的地方，见[第五节](#五已核对无问题的点)。

## 二、严重

### S1 段位变速和练习时，只有按下类判定窗口跟着倍速缩放（A 3/3）

- **位置**：缩放只做在 `LiveConfig.cs:428-446`（`GetJudgeWindow`、`ResultFor`）、`ConnectionNote.cs:8`、`FrictionNote.cs:9-10`。没有缩放的地方：`LongEndJudgement.cs:15-73`（调用点 `LongNoteTail.cs:123,142,238`、`NormalNote.cs:73,95,113,136`、`FlickNote.cs:337`）、`FlickTailJudge.cs:23,115,212`、`LongNoteHead.cs:187-188`、`LiveHoldCoordinator.cs:345,369`、`FrictionFlickNote.cs:21-24,77,115,136,243`、`FlickNote.cs:185`。
- **触发**：段位里 `Rate ≠ 1` 的曲目（`SoloLiveController.cs:596-597` 把 `PracticeWindowScale` 设为倍率），或者练习时关掉「判定跟随倍速」并调了倍速。
- **后果**：在 1.5× 下，抬手、尾划和 NextRUSH 擦滑的窗口在真实时间里只剩原来的 2/3，超时 Miss 也提前到来；0.5× 时则放宽到 2 倍。段位的计分和扣血因此出错，`LiveRateBadges` 显示的「窗口不随倍率」也就不成立了。
- **核实**：已核实。`LongEndJudgement` 的窗口是写死的毫秒常量，`FrictionFlickNote` 的 `6.5f / 60f` 等常量没有乘 `PracticeWindowScale`，而同一批改动里的 `FrictionNote` 乘了。
- **建议**：统一从 `LiveConfig` 取窗口，或者在这些地方乘上 `PracticeWindowScale`。补一组 1.5× 段位下长条尾、尾划、擦滑的判定用例。改完后提升 `RULES_VERSION`。

### S2 画面延迟设置会改变 NextRUSH 擦滑的判定结果（A 2/3）

- **位置**：`FrictionFlickNote.cs:109-116`。同类问题是发布时刻随画面延迟变化：`ConnectionNote.cs:166`、`FrictionLongNote.cs:100`。
- **触发**：画面延迟不为 0（这时 `BaseLiveController.cs:220` 会设置 `LiveConfig.HasVisualLatency = true`），在 NextRUSH 谱面上对使用尾窗的擦滑键，在命中点之后约 125–141 ms 内划对方向。
- **后果**：开了画面延迟时，这一下直接给 Perfect；没开时走另一条分支，可能是 Great，也可能超时。同一个输入，判定等级取决于一个本应只影响画面的设置。
- **核实**：已核实。`if (LiveConfig.HasVisualLatency && UsesTraceFeedback && …) FinishNextRushHead((NoteResult.Perfect, …))` 来自 `47940a45`（2026-11-26，「Align trace hit feedback … with the visual clock」）。这次提交的本意是让反馈跟着画面时钟走，结果把判定分支也绑到了画面延迟上。
- **建议**：只让视觉反馈的时刻跟随 `HasVisualLatency`，判定结果和发布时刻与它无关。补一条用例：画面延迟取 0 和取非 0 时，判定结果必须相同。

## 三、重要

### I1 完美模式下，最后一个音符判成 Perfect 以下时，这一局按「完成」结算（A 1/3）

- **位置**：`LiveLogic.cs:332-344`（`ApplyFrameOutcome`）、`SoloLiveController.cs:330-340`。
- **后果**：`OnInput` 里 `ApplyFrameOutcome` 发现音符全部结束，设置 `Result = 3`，同步触发 `Finished` → `PreExit`，写入一条 `Completed` 历史并发布结果页。等到控制器检查 `PerfectBroken` 时，状态已经不是 `Playing`，所以不会重开。这一局会作为带 Great 的通关记入 Best 30。
- **核实**：调用链已核实（`Result` 的 setter 会同步调 `RaiseFinished`），但判最后一键的那一帧里 `IsNotesAllFinished` 是否已经为真，从代码上看不出来，需要写用例确认。`Assets/Tests` 里目前没有任何涉及 `PerfectBroken` 的用例。
- **建议**：在 `ApplyFrameOutcome` 设置 `Result = 3` 之前先检查 `Session.PerfectBroken`。

### I2 历史文件里有一行坏掉，备份导出就永远失败，清空也做不了（D 3/3）

- **位置**：`ProfileBackupArchive.cs:44-47`（导出时逐行 `ReadHistoryRow`，遇错即抛）、`:25,136-143`（严格的 UTF-8 解码）；`PlayerProfileStore.Deletion.cs:49`（清空前要求有当前备份）、`:86-97`、`PlayerProfileStore.Backup.cs:237-241`（删除和导入会把坏行原样带进新档案）。
- **触发**：写历史时中途失败，留下半行。例如磁盘满时 `RankingHistory.Submit` 遇到 `IOException`，或者进程在两次刷写之间被杀。代码其实预料到了这种情况：`PlayHistorySummaryCache` 会补换行，`RankingHistory` 读取时也会跳过残行。
- **后果**：导出提示「超过备份上限」或解析失败，「已备份」标记一直拿不到，清空全部记录也就一直用不了。坏行会跟着删除和导入一起保留下来，应用里没有修复入口。
- **核实**：已核实，导出路径对每一行都做严格解析。
- **建议**：导出时跳过最后一行残行，或者跳过所有无法解析的行，并告诉玩家跳过了几条。恢复时用同一套规则。

### I3 `dan.json` 或 `achievements.json` 解析失败后，每一局都写不进历史，结算卡住（D 1/3）

- **位置**：`RankingHistory.cs:124`（写入前先读取 `Achievements`，会解码段位和成就档案）、`:136`（只捕获 IO 异常）；`PlayerProfileStore.Dan.cs:55-63,110`、`PlayerProfileStore.Achievements.cs:17-18`；`CustomMusicScorePlayHistoryStorage.Finish` 和 `CustomScorePlayHistoryRecorder` 都没有再捕获。
- **触发**：这两个文件被截断或写空（`AtomicFile` 不做 fsync，断电后可能出现），或者内容通不过 `DanArchive.Decode` 的严格校验。
- **后果**：异常沿 `FinishAttempt` 抛进 `PreExit`。这时状态已经是 `Finish`，结果没有发布，这一局也没有记录。之后每一局都会这样。
- **核实**：已核实，调用链上没有一处捕获 `JsonException` 或 `InvalidDataException`。
- **建议**：解码失败时把坏文件改名备份，再按空档案继续，并且不阻断写历史。`PreExit` 外层兜底，至少保证能回到曲库。

### I4 删除记录或导入备份时，新一代数据还没落盘就删掉了旧一代（D 2/3）

- **位置**：`PlayerProfileStore.Deletion.cs:58-73,111-139`、`PlayerProfileStore.Backup.cs:121-142`、`AtomicFile.cs:14-42`。
- **后果**：操作完成后几秒内断电、没电关机或内核崩溃的话，可能整份历史丢失，或者档案指针指向一个不完整的新目录，从此读不出来。应用自身崩溃不会触发这个问题。
- **核实**：未逐行核实。两名审查者给出的位置一致，置信度均为中。
- **建议**：先对新文件 fsync，再切换指针，旧一代留到下次启动确认新一代可读之后再删。

### I5（撤回）删除游玩记录会撤销已兑换的商品

D-3 报告：删掉一条带来金币的记录，余额变为负数时，会从新到旧撤销兑换（`PlayerProfileStore.Coins.cs:163-180`）。2026-12-02 已确认这是有意设计，不计入问题，见[第五节](#五已核对无问题的点)。编号保留，以免后文引用错位。

### I6 存档里的主题 id 不在当前主题表里时，打开商店会无限重建首页（E 3/3）

- **位置**：`ShopScreen.cs:190-197`、`UiThemeCatalog.cs:61-66`、`HomeScreen.cs:1254-1270`。
- **后果**：`Apply` 遇到未知 id，把 `CurrentId` 设为 null，于是 `ThemeInUse != CurrentId` 永远成立。每次重建出的新商店读取后又会触发一次重建，应用每帧都在重建整个首页和曲库。
- **触发**：主题下架、从新版本降级、恢复了新版本导出的备份，或者设置文件被改过。
- **核实**：已核实。id 为 null 时不会进入循环，只有未知的 id 会。
- **建议**：读取主题设置时，未知 id 按默认主题处理并写回设置；或者比较时用 `Find(id)?.Id`。

### I7 第三方素材包可以让预览卡把内存耗尽（C 3/3）

- **位置**：`PackPanels.cs:256-281`（每块 tile 立即 `LoadTile`）、`PackMedia.cs:94-109`（解码结果一直保留到卡片关闭）、`MaterialPackStore.cs:770-797`（`DescribeGroup` 列出组内全部项）。
- **后果**：压缩包限制为 32 MB、256 个文件，但 PNG 的压缩率极高，单张最大可以解码成 2048² RGBA，约 16 MB。32 MB 的解码预算只校验混搭里实际用到的图，预览卡把组内所有图一次性全部解码，总量可以到 GB 级，低内存设备会因 OOM 闪退。同一路径上的解码都在主线程同步执行，见第四节 C 的长帧条目。
- **核实**：已核实，限制条件和预算的作用范围如上所述。
- **建议**：给预览卡设一个解码预算，超出部分不预览；只为可见的 tile 解码；导入时校验每个组解码后的总大小。

### I8 奖牌选择器关上以后，里面的动效奖牌仍在每帧重建网格（F 3/3）

- **位置**：`VectorGraphic.cs:88-93`、`MedalGradeTicker.cs:39-47`；起因是 `MedalPicker.cs:65`（`stayAwake: true`）和 `:149-164`（`Warm`）。
- **后果**：选择器关闭时只关掉了自己的嵌套画布。稀有奖牌的动效 `VectorGraphic` 判断可见性时取的是 `canvas.rootCanvas`，看不到中间那层被关掉的画布，于是每帧照样 `SetVerticesDirty` 并重建网格；ω 和乱码等级的 `MedalGradeTicker` 也照常改写文字。个人页显示期间一直有一笔看不见的 CPU 开销。
- **核实**：已核实。仓库里已经有处理这种情况的 `LibraryUi.IsOnShownCanvas`，它的注释写的正是 `stayAwake` 的情形，但这两处没有用它。这个问题是 `af6b4f73` 引入的。
- **建议**：这两个 `Update` 改用 `IsOnShownCanvas`，并在 `OnCanvasHierarchyChanged` 时刷新缓存。

### I9 普通谱（JSON/SUS）自动播放时，长条持续音完全不响（B 1/3）

- **位置**：`LongTapEffectView.cs:236`。
- **后果**：长条经过判定线时光环和粒子正常，但没有持续音。手动打有声音，NextRUSH 谱自动播放也有声音（由 `NextRushConnectorAudio` 负责）。
- **核实**：已核实。`00e611d3`（11-21，「fix long hold visuals」）把条件从 `!pair.SoundRequested` 改成了 `!_autoplay && !pair.SoundRequested`。`PlayHoldLoop` 只有这里和 `NextRushConnectorAudio` 两个调用方，而普通谱的 `ConnectorSounds` 是空的。看起来是修视觉问题时顺带把声音也关掉了。
- **建议**：只对由 `NativeConnector` 负责发声的条跳过，普通条在自动播放下照常起音。

### I10 字形缓存文件里出现负数码位后，每次启动都会失败（G 1/3）

- **位置**：`GlyphWarmCache.cs:113-116`（`ParseLine`）、`:30-43`（只捕获 IO 异常）；调用链 `LibraryUi.WarmGlyphs` → `HomeScreen.cs:1622-1627`。
- **后果**：`int.TryParse(..., NumberStyles.HexNumber, ...)` 会把 `FFFFFFFF` 解析成 −1，−1 通过了 `<= 0x10FFFF` 的检查，`char.ConvertFromUtf32(-1)` 随即抛出 `ArgumentOutOfRangeException`。这个异常没被捕获，首页在建出来之前就中断了，而且每次启动都一样。
- **核实**：已核实。游戏只会写入合法的码位，所以要靠文件损坏才会触发。
- **建议**：`ParseLine` 增加 `codePoint >= 0` 的检查；`Read` 捕获所有异常并删除缓存文件。

### I11 内置浏览器下载的 opensekai.com 曲包，元数据没对上时会被永久记为 Unranked（G 1/3）

- **位置**：`ServerChartDownloads.cs:102-132`、`ChartBrowserActivity.java:151-157,177-196`。
- **后果**：任务里没有写入 `chartZone`，C# 一侧退回 `FromUnreadableResponse` 并落盘，界面显示「发布方返回的数据无法解析」，也不会再出现「检查」按钮。实际情况是没拿到元数据，并不是数据无法解析。在玩家手动刷新之前，这期间的成绩都进不了 Best 30。
- **核实**：未核实。其中一条触发路径取决于站点的下载跳转方式，无法静态确认。
- **建议**：没拿到元数据时记为「待检查」，不要当作无法解析的结果落盘。

### I12 issue bot 在批准时重新读取 issue 并重新抓取服务器，写进名单的不一定是审过的版本（H 3/3）

- **位置**：`Tools/issues/issue_bot.py:221-235`（`rank_add` 再次调用 `inspect_rank`）、`.github/workflows/issue-requests.yml:44-86`。
- **后果**：维护者审核之后、打 `approved` 标签之前，申请人可以改 issue 正文，或者改自己服务器上的数据（哈希、等级）。PR 里写进去的是打标签那一刻的内容。
- **核实**：已核实。
- **建议**：`check` 时把审核用的内容（哈希、等级、链接）写进 bot 评论，`rank-add` 从评论里取这些值，并核对正文没有变过；对不上就拒绝。

### I13 issue bot 只按前缀认「自己的」评论，任何人都能让它去改写别人的评论（H 2/3）

- **位置**：`Tools/issues/issue_bot.py:49-57`。
- **后果**：任何人发一条以 `<!-- issue-bot -->` 开头的评论，bot 之后就会去 PATCH 这条评论，真正的 bot 回复不再更新。这条评论的作者仍是发评论的人，他之后还能改成「审核通过」之类的假结论。
- **核实**：已核实，`mine` 只按前缀筛选，没有核对作者。
- **建议**：再加一个条件，`c["user"]["login"] == "github-actions[bot]"`（或 `performed_via_github_app` 匹配）。

## 四、一般

每条后面括号里是来源报告。所在位置和触发条件见对应的原始报告。

### A Live 判定、时间线与练习模式

- `RULES_VERSION` 升到 3（`f2c6fc15`）之后，又有提交改了扣血缩放（`892bf7d8`）和同拍候选的归属（`8903a55c`、`71e41365`），版本号没有再升（A-2）。A-1 也看过同一段，认为 `RulesVersion` 只做记录、不参与资格判断，所以影响有限。修 S1、S2 时一起升版本即可。
- 练习片段在时间线到达终点时立即切走，设置了音频延迟或判定偏移的话，片段最后约 (L+J)×倍率 内的音符永远判不到（A-3）。
- 有画面延迟时，每个长条头判定都会 `MemberwiseClone` 一次，Live 路径上产生 GC（A-3）。

### B Live 视图、音频与特效

- 新加的 `LiveViewExt.OnUpdate(views, musicTime, chartTime)` 每帧分配一个闭包和一个委托，是 Live 每帧路径上唯一剩下的分配（B 3/3）。`LiveFrontView.cs:404,427` 每次判定还会新建一个 `Func<bool>`。
- 每种打击音第一次响时，在判定那一帧的主线程上同步读出整段 PCM 并重采样；`NoteAudioBus` 也要等到第一个音符才创建（B-1、B-2）。
- 准度条一律按 Normal 音符的窗口分档，Critical、Flick、长条尾和变速下的颜色与实际判定不符；trace/connection 的接触时刻也被当成输入偏差统计（B-1、B-2）。
- 炫光舞台的动态模式每帧额外完整渲染一次相机，并重复调用 `DisableMovieMode` 和 `VideoPlayer.Stop`（B-1）。
- 谱面视频播放失败时直接退回静态背景，跳过了玩家选的商店舞台（B-1）。
- 局中切换音频设备后，正在按住的长条循环音一直无声，直到松手（B-2）。
- `LocalLogs` 每次 Flush 都把整个文件重写一遍，开销随保留行数（上限 10 万行）增长（B-2）。

### C 素材包

- 导入校验在主线程逐张全尺寸解码所有 PNG，导入期间持续出现长帧（C 3/3）。
- 包图标按原尺寸（最大 2048²）在主线程解码并一直保留，进资源包页时可能在同一帧里连续解码好几张（C-1、C-3）。
- 保存混搭、切换模式、卸载都在主线程同步完成：多次往返 JSON、校验、两次原子写，`CollectOrphans` 还会递归删除目录（C-2、C-3）。
- ZIP 的 256 项上限要等整个中央目录物化之后才检查，构造过的 ZIP 能在工作线程上分配几百 MB，而 OOM 不在 `RunImport` 的捕获范围内（C-2、C-3）。
- 卸载时会重新校验预算，被遮住的后备组顶上来后可能超出预算导致卸载被拒，确认框里事先没有提示（C-2、C-3）。
- 卸载后，旧版本目录要等到下一次任意写入才删除（C-2）。
- 主索引和 `.bak` 两份都读不出来时没有恢复入口，导入也随之被封死（C-3）。
- 内置音符预览遇到 `Texture2D` 资源时，每次都新建一个 `Sprite` 且从不销毁（C-3）。
- `SongPackageStorage.PlayHistoryPath` 现在可能抛异常，而历史汇总的 catch 里又会求它的值，异常因此逃出 `LoadSummaries`（C-1）。
- 曲库扫描和 v3→v4 快照升级在主线程为每个曲包解析整份 `sonolus-source.json`（C-1）。
- `CommunityRanks.cs:84` 直接调用 `Resources.Load<TextAsset>`，不在白名单里，`verify-structure.ps1` 因此失败，CI 的 structure 检查在 `dev` 上是红的。由 `53b3ce4c`（12-01）引入。这条是协调者跑结构检查时发现的，不在原始报告里。改走 `ResourceCatalog`，或者把这个文件连同理由加进白名单。

### D 档案存储、开局、段位与结算

- 首曲开局失败或被取消（包括从结果页重新挑战），都会留下一条 0 首的「中断」挑战记录，计入挑战次数（D-1、D-2）。
- 关闭曲间休息的段位，换曲期间没有遮罩，也没法放弃（D-1）。
- 确认导入后换代已经生效，之后的金币对账可能抛出 IO 异常，界面却提示「本机档案保持原样，可以再试一次」（D-1）。
- 段位编辑器里从曲库选一首没算过哈希的歌时，会在主线程上对整首音频做 SHA-256（D-2）。

### E 成就、个人页、商店与主题

- 商店保存背景或主题时没检查 `LiveSettingsStore.Save` 的返回值，写盘失败时仍显示「正在使用」，失败提示的代码永远走不到（E 3/3）。
- 动画打开商店时，同一帧先同步绑定了全部商品，再拆成逐帧绑定，分步绑定没有起到作用（E 3/3）。
- 点解锁后 0.26 秒内切换成就分类，左侧统计、最近解锁和奖励提示都不会更新（E 3/3）。
- `BindAhead` 的异常过滤漏掉了 JSON 解析异常，存档损坏时异常会抛进首页的 `Update`（E 3/3）。
- 在商店之外扣回金币时，被撤销的主题会一直生效到下次进商店（E-3）。
- 兑换之后，所有兑换记录行的预览都在点按那一帧销毁并重画（E-3）。
- 在兑换卡片上切换背景的「使用」状态，后面的商品网格会滚回顶部（E-3）。
- 商店背景预览的 `RenderTexture` 在卡片关闭后不释放，一直活到 Library 场景结束（E-3）。

### F 奖牌

- 旧存档里同一家族戴了两块时，第二块被隐藏，但换掉另一个槽位后它又会出现，而且摘不下来（F 3/3）。
- 奖牌边框贴图按「阶 × 尺寸」永久缓存，每份是两张不压缩的 RGBA32（F-1、F-3）。F-3 估计最多约 70 MB，F-1 认为实际用到的尺寸很少，两人都没有实测。
- `medal-lab` 每次运行都在 `%TEMP%\medal-lab` 留下一个编译出的 DLL（F-1、F-3）。`-CompileOnly` 在编译失败时仍输出 compiled 并以 0 退出（F-2）。
- 选择器被 Dispose 后，分步打开的异步循环不会停，下一帧抛 `MissingReferenceException`（F-1）。
- 选择器里的「刷新」会把整张卡重新弹出：淡入和打开音效都重来一遍，列表也滚回顶部（F-2）。
- 段位页「你的第一块段位牌」的欢迎牌一直是灰色锁定状态，调用时传了 `glow: true` 却看不到光晕（F-3）。
- 分步打开、滚动抑制和预热都没有测试覆盖；「长按不会佩戴」的用例绕开了真正要防的点击路径（F-1、F-2）。

### G 首页、曲库、服务器与 Android 插件

- Next SEKAI 谱面的上架检查把 quick search 的结果从头到尾翻完，翻页没有上限，谱面详情和段位备歌都要等它结束（G 3/3）。
- 从打歌返回时，曲库整页同步构建，`BuildInitialListing` 还在同一帧里把另一种布局的格子全部预热；用户在空闲预建完成前点进曲库时也会遇到（G-2、G-3）。
- 首页空闲预建全部完成后仍然每帧执行，每帧分配 3 个字符串（`FrameSpans.Measure` 的参数在判断 `Active` 之前就已求值）（G-1）。
- 默认开着开场动画时，整库文字的字形预热落在开场动画的第二帧，而不是注释说的首页画出来之前（G-2）。
- 导出到系统文档时改用 `"wt"` 模式打开输出流，有的 DocumentsProvider 不支持这个模式（G-2）。

### H 编辑器、截图驱动与工具脚本

- issue bot 不校验服务器返回字段的类型：可能直接崩溃而不回复；非字符串的 `dataHash` 或超大的 rating 一旦合入，会让游戏的 `CommunityRanks.Parse` 整体失效（H 3/3）。
- `one_line` 的清洗会被 `or name` 回退绕过，带换行的谱面名可以写进 `GITHUB_OUTPUT` 和评论（H-1、H-3）。
- bot 用 `GITHUB_TOKEN` 开的 PR 不会触发 structure 和 EditMode CI；两个申请同时获批时，第二个 PR 必然冲突（H-1、H-2）。
- `capture-screens.ps1 -Theme` 写错时，截图协程在保护范围之外抛异常，状态一直停在 running，脚本要白等 900 秒（H-1、H-3）。
- `capture-screens.ps1 -StyleGuide` 在主项目里运行时不会提前拒绝，会在玩家的真实曲库上改写并保存分组和视图偏好（H-2）。
- sample workspace 是和主仓库共享的 worktree，被改过的 `ProjectSettings.asset` 一旦误提交，发行包名就会变成「OpenSekai Sample」（H-2）。

## 五、已核对无问题的点

下面这些审查者专门检查过，结论是没有问题，记在这里以免以后重复检查：

- `danRate` 写入 `LiveConfig.PracticeWindowScale` 后，普通局的 `RetryProcess` 每次都会重写为 1，`OnDestroy` 会复位，练习重试时由 `ResetPracticeRate` 复位，不会泄漏到下一局（A-1）。
- 非源时钟模式下，三个补偿量符合不变量：音频延迟只平移背景音乐，判定只减判定偏移，画面只加画面延迟。练习和变速段位改走源时钟，这是刻意的设计（A-1）。
- `NoteSampleMixer` 和 `NoteAudioBus` 的线程模型是干净的：音频线程只读 volatile 字段，结束信号通过 `ConcurrentQueue` 交回主线程，唯一碰到的 Unity API 是 `AudioSettings.dspTime`（B-3）。
- 删除游玩记录后金币余额变为负数时，从新到旧撤销兑换并重置正在使用的商品，这是有意设计，金币必须和历史一致（D-3 报为问题，2026-12-02 确认按设计）。
- `FrameSpans` 在发行版里只构造一个空的 Scope，不计时，也不拼字符串（B-3）。不过 G 指出，调用方传入的参数仍会先求值，见第四节 G 第 3 条。

## 六、建议的修复顺序

0. **CI**：先处理 `CommunityRanks.cs` 的 `Resources.Load` 白名单（第四节 C 最后一条），让 structure 检查恢复绿色。
1. **判定**：S1、S2、I1，一起补用例，修完后提升 `RULES_VERSION`。改之前按 `docs/operations/testing.md` 的「覆盖范围」确定必须跑的用例。
2. **存档**：I3（每局都存不进）、I2、I4。
3. **卡死与崩溃**：I6、I10、I7。
4. **回归**：I8（`af6b4f73` 引入）、I9（`00e611d3` 引入）。
5. **issue bot**：I12、I13，以及第四节 H 的第 1、2 条。
6. 其余一般项按模块排期。

