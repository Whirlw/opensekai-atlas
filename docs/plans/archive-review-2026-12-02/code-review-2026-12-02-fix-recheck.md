# 代码审查修复汇报（2026-12-02，待复核）

对照 [代码审查最终报告（2026-12-02）](../code-review-2026-12-02-final.md) 的 139 条逐条修复后的汇报，请复核方逐条核对。修改在 `dev` 的工作区，尚未提交，复核结案后统一提交。条目编号沿用修复台账：`R-` 是对方报告的条目（`R-S*` 严重、`R-I*` 重要、`R-<模块>-g*` 一般），`X-` 是我方独有、按交叉复核第四节逐行编号的条目。

## 一、结论

- 139 条全部处理：有用例、实跑或真机核对的 76 条（TESTED），已改但只有编译通过的 47 条（DONE，含部分不改的 `X-B10`），部分修复 5 条，延后 4 条，核实后不改 6 条，不是缺陷 1 条。
- 两条严重问题都已修。`R-S1` 抬手、尾划、擦滑的窗口随倍率缩放；`R-S2` 按需求方口径修改：TraceFlick 用自身判定区间评级，画面延迟只影响判定特效的播放时刻。计分规则版本 `RULES_VERSION` 从 3 提到 4。
- `I5`（删除游玩记录撤销已兑换商品）按需求方确认的设计保留，不在 139 条内。
- 修复中另外发现并修了两处，另有一处只记录未修（曲库刷新时响度分析卡主线程）：一是历史文件读取未开共享写，后台预读会和另一个存档实例的保存冲突；二是 `PlayServiceDependencyTests` 有一条过期用例。见第五节。
- 未跑全量 EditMode/PlayMode：项目规则只在升版本号或用户要求时跑全量。每条改动都跑了对应的测试类，列在各条里。复核方要求时再跑全量。

## 二、状态说明

| 状态 | 含义 |
| --- | --- |
| TESTED | 修了，并有自动化用例覆盖改动的行为（用例名写在条目里）；`(实跑)`、`(真机)`、`(离线桩)` 表示用工具实跑、真机或本地桩验证 |
| DONE | 修了，编译通过，但没有新增自动化用例；写明了未覆盖的部分 |
| PARTIAL | 只修了其中一部分，余下的部分写明理由 |
| DEFER | 延后，写明理由 |
| NO-CHANGE | 核实后不改，写明理由 |
| NOT-A-DEFECT | 核实后不是缺陷 |

## 三、请复核方重点看的条目

### 改了口径或做法的

- `R-S2`：按需求方原话，TraceFlick 有自己的判定区间，画面延迟只决定判定特效何时播放，让早划的特效都在画面判定线上播放。实现上只保留命中点前的正确划动提前结算，等级取 `CalcNoteResult(target)`；`judging-design.md` 已同步。Connection/FrictionLong 的提前结算等级相同、只是发布更早，保留。
- `R-I2`：只跳过“损坏行”（非 JSON、非 UTF-8、空行）；可解析但不认识的新 schema 行仍然阻断导出，保留原设计。
- `R-I12`：bot 批准时只读检查时写进评论的记录，不重读服务器。残余风险：审后修改再重新检查的版本，仍要合并者在 PR 里核对，已写进 CONTRIBUTING。
- `X-G10` 的 `ScoringHoldChains`：原报告置信度低，这次用分叉谱面实测确认确有双计（2 链 1 点），改为每个 tick 只进第一条接受它的链。分叉谱面的 `holdChains` 会因此变小。
- `X-G7`：首页曲库卡的“次游玩”改标为“次游玩（现有曲包）”，与个人卡的全量历史区分，两处数字口径不变。

### 延后（DEFER）

| 条目 | 理由 |
| --- | --- |
| `R-A-g2` 练习终点 | 段末截断要给逻辑和输入时钟一个 BGM 结束之后的墙钟，属于练习传输的设计改动，需真机 |
| `R-A-g3` MemberwiseClone | 每首约 100 KB；改成窄快照要冻结所有视图读取的判定字段，收益抵不过风险 |
| `R-C-g3` 保存/切模式/卸载在主线程 | Store 的这几个 API 是同步的，页面在同一帧依赖返回的 State；改异步要重写 PackScreen 的写入流和 Capture 互斥，后台删目录还会和下一次导入竞争。导入路径的 Commit 本就在 `Task.Run` 里 |
| `X-B9` PracticeAudioBank 预生成 96 MB | 在预算内；抛异常的路径不可达（复核已同意）；改按需生成属练习音频重构 |

### 部分修复（PARTIAL）

| 条目 | 已修 | 未修与理由 |
| --- | --- | --- |
| `R-B-g4` 舞台每帧渲染 | 每帧只渲相机，`jacketModeRoot`/`DisableMovieMode` 只在初始化时做 | 去掉每帧相机渲染要改 shader 直接画 quad，延后 |
| `X-A7` | `SetRate` 不再截成 float；seek 后 HUD 重置正确且已节流 | Restart-in-Resting 需要旧的 Rest 开头模板，现在走不到 |
| `X-C5` 混搭编辑清空逐槽 | 编辑只移除指向本次被停用组的逐槽指定，并在提示里写明数量 | 没有加逐槽编辑界面，文档改为如实描述 |
| `X-C10` | `_picking` 异常回调 null、关闭 2 s 无回调自动解除；删除 PopToRoot；测试改名并写明覆盖范围；索引/临时目录不变量补进用例 | HashSet 顺序不是缺陷（只增不删的 HashSet 按插入顺序枚举）；Android `StatFs` 可注入化延后 |
| `X-D10` | 段位流程已有 5 条 PlayMode，补了 `DanResultHandoff` 一次性消费的断言；Ranking setter 不再为判等实例化；测试改用 override 隔离本机档案 | crest 缓存不改：键是档位 × 少数徽章尺寸，有上界（约 30 MB），徽章持有的精灵不能逐出 |

### 核实后不改（NO-CHANGE / NOT-A-DEFECT）

| 条目 | 理由 |
| --- | --- |
| `X-A2` 呈现队列离开 Playing 不排空 | 暂停时保留；正常结束等 `!HasPendingVisuals`；失败走 `PresentAfterFailure`；重试、退出、跳转都开新 attempt |
| `X-A4` 改速全量重绑 | `NotePool.Spawn` 按需扩容；改速只在暂停时发生 |
| `X-A6` TimingSample 取帧时间 | 静止按住的触点，`musicTime` 是最后一次移动的时刻，帧时间才是接触时刻的参照 |
| `X-A8` BuildTimelineSpan | first/last 已经过 `ChartToAudioTime` 换成时间轴时间，`musicEnd − audioAdvance` 在同一时间域 |
| `X-A12` LiveDemoController 每轮重建 | 与正式重试同一做法；LiveLogic 不订阅任何事件，旧对象可回收，没有泄漏 |
| `X-D5` 结算页同步构建 | 真机实测 42–58 ms，落在 418–492 ms 的切场景帧里（场景加载占 300–330 ms），回曲库是新场景，此前没有空闲帧可预建；分帧只会推迟结算出现 |
| `X-D7` Preload 阻塞读档 | 复核已认同不是回归：等进行中的预读不比同步读慢 |
| `X-B10` 中的几项 | 舞台 Sprite 是 AB 资源，由 bundle 持有、重复 Load 返回同一对象；1 帧分支每级各加一个 clip，下标与 stride 对齐；`SetSubMesh` 未带 `DontRecalculateBounds`，Unity 会重算子网格 bounds。其余几项已修 |
| `X-G9` 中的系统日志全量重写 | 已由 `R-B-g7` 改为追加写，超出配额四分之一才重写 |

## 四、逐条状态

### 真机核对（Redmi 22041216C，2460×1080，release 包）

用 `TestResults/ui-long-frame-tour-all.ps1` 跑了两轮全界面巡检（每个页面首开、长按、一局自动播放），对照修复前的 `fix8` 基线（同机同脚本）。下表只列帧时超过阈值的步骤，取最长一帧：

| 步骤 | fix8 基线 | 修复后第 1 轮（装包后首启） | 修复后第 2 轮 |
| --- | --- | --- | --- |
| 曲库首开 | 40.2 ms | 42.7 ms | 40.0 ms |
| 曲库切网格 | 31.2 ms | 77.3 ms | 未超阈值 |
| 曲库搜索 | 32.3 ms | 61.7 ms | 35.1 ms |
| 开局 | 768.6 ms | — | 937.3 ms |
| 退出一局回曲库 | 418.0 ms | — | 492.4 ms |
| 结算返回 | 38.9 ms | — | 39.2 ms |
| 个人信息首开 | 27.8 ms | — | 47.2 ms |

- 第 1 轮是装包后第一次启动，曲库网格和搜索偏慢；第 2 轮回到基线水平。我先怀疑 `R-G-g2` 的改动让正常进入曲库时也跳过了另一种布局的预热，第 2 轮网格切换低于阈值，说明预热仍在。
- 开局和退出两步的各个子项一致慢 15%–20%，包括这轮没改过的 `FrontUIView` 实例化（163→190 ms），当时 CPU 53 °C，基线是在凉机上跑的，判断为温度降频，不是回归。
- 个人信息首开多出的是 `canvases`（14.0→22.5 ms），仍在 50 ms 内；静置 15 s 零长帧（`X-F1`）。

逐项手动核对：

- `X-G1`：系统选择器按返回取消，状态栏显示“已取消导入”，导入按钮可再次使用；再从 Download 选 zip 导入，曲库 29→30 首并做完响度分析。测试曲包和 zip 已从手机删掉。5 s 超时放弃的路径没有在真机上触发。
- `X-D5`：打完一局回曲库，`library.showResult` 为 42–58 ms，落在 418–492 ms 的切场景帧里，结论见该条。
- `X-G4`：首页静置 93 fps、最差 16.6 ms；个人页 99 fps、16.6 ms。
- 两轮巡检的一局自动播放（含首个打击音、暂停、恢复）都没有长帧（`R-B-g2`、`R-I9`）。

需要人工的：`R-I9`、`R-B-g2` 的声音要人耳听；`X-B2` 要找带 2DMV 的曲目暂停后恢复；`X-E1`、`R-E-g5` 要换主题，本机没有已拥有的主题，换就要花金币，没有动；禁暂停段位的失焦覆盖层也没有在真机上点。

### 逐条台账

#### 严重

- `R-S1` 窗口随倍速缩放 TESTED（LongEndJudgement 按 PracticeWindowScale 换算；FlickTailJudge/LongNoteHead/FrictionFlick/LongNote.Body 改用缩放值；RateScaledWindowTests、FrictionFlickTailArmingTests.TraceFlickWindowStretches）
- `R-S2` 画面延迟进判定 TESTED（用户口径：TraceFlick 按自身区间评级，延迟只影响特效时刻；只保留命中点前的正确划动提前结算，等级取 CalcNoteResult(target)；VisualLatencyDoesNotChangeATraceFlickGrade；judging.md 已改。Connection/FrictionLong 的提前结算等级相同，仅发布早，保留）
- `R-A-g1` RULES_VERSION 3→4 DONE

#### 存档与结算

- `R-I3` dan/achievements 解析失败卡结算 TESTED（DecodeOrSetAside 改名 .corrupt-时间 后按空读；FinishAttempt 兜底 LogException；CorruptProfileFileTests）
- `R-I2` 坏行导出/清空 TESTED（只跳过“损坏行”=非 JSON/非 UTF-8/空；新 schema 等可解析但不认识的行仍阻断导出（保留原设计）；LocalLines 改宽松解码；删除/导入按同规则丢损坏行；LastExportSkippedRows + 导出 toast 提示条数；PlayerProfileStoreTests 新增/改 2 条）
- `R-I4` 换代 fsync + 回落 TESTED（AtomicFile durable 选项 + Sync；ActivateHistory 先 Sync 新代全部文件，再 durable 写 previous、active；旧代与根目录原历史留到下次换代 RetireInactiveGenerations 才删；ActivePlayerDirectory 指针坏/目标缺历史→previous→根目录，不再抛；PlayerProfileStoreTests +4 例）
- `X-D2` 段位最后一首保存失败丢通过 DONE（Attempt 先更新再存；SaveFailed 标志；DanScreen 按原因拼前缀；DanResultPage 直显；无自动化用例，需 PlayService）
- `R-I1` 完美模式结算 TESTED（ApplyFrameOutcome 查 PerfectBroken；PerfectModeFinishTests）

#### 卡死与崩溃

- `R-I6` 未知主题 id 软锁 TESTED（ShopScreen.ReadThemeInUse 把表外 id 归一为 null 再比 CurrentId；ResetUnownedGoods 也清表外 id；ShopPageTests.ASavedThemeThisVersionDoesNotSell…）
- `R-I10` 字形负码位 TESTED（ParseLine 拒负值；Read 捕获全部并删坏文件；HomeScreen.RefreshLibrarySummary 后半段拆 ShowLibrarySummary 包 try，失败置 _homeJacketsReady=true；WarmGlyphs 单独兜底；GlyphWarmCacheTests 加 FFFFFFFF/80000000）
- `R-I7` 素材包预览 OOM TESTED（PackMedia 预览卡解码预算 64MB=2×MAX_DECODED_BYTES，解码前按 PNG 头预占，超出抛 InvalidDataException→tile 显示无法预览；关卡片清零；PackMediaBudgetTests）

#### 回归

- `R-I9` 自动播放长条无声 DONE（去掉 !_autoplay；_longNotes 本就不含 NativeConnector 条；autoplay 下 !held 即停音；无自动化（SoundManager 单例），真机：自动播放整局无长帧；有没有声音需人耳确认，请复核方或需求方听）
- `R-I8` 选择器关闭仍重建网格 TESTED（LibraryUi.CanvasChainOf/IsChainShown 缓存整条画布链；VectorGraphic/MedalGradeTicker 改用，OnTransformParentChanged/OnCanvasHierarchyChanged 失效；LibraryUiCanvasChainTests）

#### issue bot 与 CI

- `R-C-g11` CommunityRanks 白名单 TESTED（不加白名单，改 ResourceCatalog.CommunityRankedList 类型化条目；verify-structure 通过）
- `R-I12` bot 批准重读 TESTED(离线桩)（check 把 entry/正文 sha256/revision 写进 bot 评论的 record；rank-add 只读 record，不重读服务器，正文变了拒绝并摘 approved；entry 变动计 revision，PR 评论列出 link/等级/哈希/版次供合并者核对。残余：审后改+重新检查的版本仍需合并者在 PR 核对，已写进 CONTRIBUTING）
- `R-I13` bot 评论冒名 TESTED(离线桩)（bot_comments 要求 user.login == github-actions[bot]）
- `R-H-g1` bot 字段类型 TESTED（bot：rating 有限数 1..1000、hash [0-9A-Za-z]{8,128}、tags 非 list 不崩；游戏：CommunityRanks.Parse 逐条 try，AMistypedEntrySkipsOnlyItself）
- `R-H-g2` one_line 绕过 TESTED(离线桩)（name 也过 one_line；output() 全部 one_line）
- `R-H-g3` GITHUB_TOKEN PR / 并发 DONE（rank-add 加全局 concurrency ranked-list；改滚动分支 ranked/pending + 单 PR；gh workflow run structure/editmode-tests；actions: write。未在 GitHub 实跑）
- `X-H9` bot 评论只读第一页、title 未转义 TESTED(离线桩)（comments 翻页；markdown() 转义并打断 @）

#### A Live 判定、时间轴、练习

- `R-A-g2` 练习终点 (L+J) DEFER（段末截断要给逻辑/输入时钟一个 BGM 之后的墙钟，属练习传输设计改动，需真机）
- `R-A-g3` MemberwiseClone DEFER（每首约 100KB；改窄快照需冻结所有视图读的判定字段，收益不抵风险）
- `X-A1` _held demo 不恢复 (P3) TESTED（BeginAsync 记 _paused；OnExit 恢复本 demo；Live 867 通过）
- `X-A2` 呈现队列离开 Playing 不排空 (P3) NO-CHANGE（暂停保留；正常结束等 !HasPendingVisuals；失败走 PresentAfterFailure；重试/退出/跳转开新 attempt）
- `X-A3` 拖动进度条每帧整局重建 TESTED（_nextScrubSeek 0.1s 节流+松手精确跳；PracticeInterfaceTests 改名用例）
- `X-A4` 改速全量重绑 NO-CHANGE（NotePool.Spawn 按需扩容；改速只在暂停时发生）
- `X-A5` 零判定 HUD 1,000,000/S TESTED（totalComboCount==0 时 HUD 显示 0/D；ScoreLogicTests）
- `X-A6` TimingSample 取帧时间 NO-CHANGE（静止按住的触点 musicTime 是最后移动时刻，帧时间才是接触参照）
- `X-A7` Restart Resting / seek HUD / SetRate PARTIAL（SetRate 不再截 float；seek HUD 重置正确且已节流；Restart-in-Resting 需旧 Rest 首模板，不可达）
- `X-A8` BuildTimelineSpan first/last NOT-A-DEFECT（first/last 经 ChartToAudioTime 已是时间轴，musicEnd−audioAdvance 同域）
- `X-A9` PracticeWindowScale Setup 不重置 TESTED（LiveDemoController.Configure 置 1；RetryProcess 非练习按 danRate 重置）
- `X-A10` SingleTimeSourceTests 守卫失效等 TESTED（守卫只豁免 App/UI 分帧建界面，用 GetFullPath 归一；HomeScreen 移出名单；手搓音符/FrameProbe 反射属测试重构，DEFER）
- `X-A11` 练习 Finish 截断/HUD Max/标记无上限/ContainsControl TESTED（ContainsControl 按菜单矩形命中；标记每谱上限 64，Load 截断、满时提示；AnOpenPauseMenuCapturesOnlyTouchesThatLandOnIt。Finish 截断走不到（练习不进 Finish，复核同意）；HUD Max 未定位）
- `X-A12` LiveDemoController 每轮重建 NO-CHANGE（与正式重试同一做法；LiveLogic 不订阅任何事件，旧对象可回收，无泄漏）

#### B Live 视图、音频、特效

- `R-B-g1` 每帧闭包 / Func<bool> DONE（LiveViewExt 每帧/每判定的 9 个入口改显式循环；LiveFrontView 缓存 HapticCheck 委托；Live 870 通过）
- `R-B-g2` 首响读 PCM / NoteAudioBus 懒创建 DONE（AudioCatalog.PredecodeSoundBundle 对打击音 cue 调 CriAtomAudioRuntime.PrewarmNoteClips：建总线+解码重采样；真机：两轮巡检整局（含首个打击音）无长帧，fix8 基线也无；首响声音本身需人耳）
- `R-B-g3` 准度条窗口 TESTED（档位取音符自身判定结果；只收 Normal/Long/Flick；AccuracyBarTests(PlayMode) 加 Critical 晚 50ms=Perfect、connection/friction 不计）
- `R-B-g4` 舞台每帧渲染 + DisableMovieMode（= X-B6 合并） PARTIAL（每帧只渲相机，jacketModeRoot/DisableMovieMode 仅初始化做；去掉每帧相机渲染需改 shader 直画 quad，DEFER）
- `R-B-g5` 视频失败跳过舞台 DONE（OnLoad 拆 SetupScene，OnMovieError 走同一路径）
- `R-B-g6` 切换音频设备长条无声 TESTED（NoteAudioBus.Generation；LongTapEffectView/NextRushConnectorAudio 见代数变化重新请求循环音；AHoldLoopStoppedByANewOutputDeviceIsVoicedAgain）
- `R-B-g7` LocalLogs 全量重写 TESTED（定时写只追加，超额 1/4 才重写；读取/Flush 精确到配额；ThePeriodicWriteAppends…）
- `X-B1` 拍档 SE 去重 TESTED（恢复上游 pair 去重，Great 与 Perfect 同类；PairNoteSoundTests 3 例）
- `X-B2` 2DMV 不重定位 DONE（Resume 一律 PlayMovieAt(musicTime)；需真机：带 2DMV 的曲目暂停后恢复，本轮未测）
- `X-B3` Burst 不生效 DONE（Accumulate 改 internal static，Burst 直调要求非 private；未用 Burst Inspector 确认）
- `X-B4` 暂停只停皮肤粒子 DONE（Pause 收集所有激活 ParticleSystemController 暂停；Resume 恢复；Clear/FadeOut 释放）
- `X-B7` 每帧写两次 Transform DONE（去掉 Move 前 RestorePose；Place 按分量判断是否被 Move 改写，只在变化时写；note view 无回读 transform）
- `X-B8` AccuracyBar 自动字号/Canvas 重建 TESTED（关自动字号固定 15；计数放独立子 Canvas）
- `X-B9` PracticeAudioBank 预生成 96MB (P3) DEFER（预算内设计；抛异常不可达（复核同意）；改按需生成属练习音频重构）
- `X-B10` 杂项 DONE/NO-CHANGE（重复槽位/cue 绑定改后者覆盖；LINQ 改单遍循环；舞台 Sprite 为 AB 资源由 bundle 持有、重复 Load 返回同一对象，NO-CHANGE；1 帧分支每级仍各加一个 clip，下标与 stride 对齐，NOT-A-DEFECT；控制器表/AudioListener 复核不成立；bounds：SetSubMesh 未带 DontRecalculateBounds，Unity 重算子网格 bounds，NOT-A-DEFECT）

#### C 素材包

- `R-C-g1` 导入主线程解码 TESTED（MaterialPackTexture.Verify 在 worker 上校验 CRC/块序/PLTE/inflate 行数与过滤字节，不再 LoadImage；MaterialPackTextureTests 3）
- `R-C-g2` 包图标原尺寸 DONE（PackMedia.Shrink 缩到 ≤256，ConvertTexture 后释放原图；DecodeTurn 每渲染帧一张）
- `R-C-g3` 保存/切模式/卸载主线程 DEFER（Store 的 Save/Uninstall/SetMode 是同步 API，页面在同一帧依赖返回的 State；改异步要重写 PackScreen 的写入流与 Capture 互斥，后台删目录又会和测试 TearDown/下一次导入竞争。导入路径的 Commit 本就在 Task.Run 里。Shared 的同步回退同理）
- `R-C-g4` ZIP 256 检查晚/OOM TESTED（MaterialPackArchive.CheckDirectory 先读 EOCD/ZIP64；MaterialPackArchiveTests 3）
- `R-C-g5` 卸载预算 DONE（Remove 逐类 Describe，超预算 InvalidDataException 时清该类选择与逐槽，影响卡显示 ResetCategories；无超预算 fixture 未加用例）
- `R-C-g6` 旧目录延迟删 TESTED（Uninstall 后 SettleBackup：Sync 主档、写 .bak、CollectOrphans；UninstallDeletesTheRevisionsFilesRightAwayAndKeepsTheIndexReadable）
- `R-C-g7` 索引双坏 TESTED（PackScreen.IndexUnreadable + 总览「重置索引」，SetAsideShared 移到 broken-<time>；AnIndexNeitherGenerationReadsCanBeSetAsideAndStartedOver）
- `R-C-g8` 内置预览 Sprite 泄漏 DONE（LoadBuiltinNote 按 bundle/name 静态缓存 Sprite）
- `R-C-g9` PlayHistoryPath 抛异常 DONE（随 I4 不再抛；LoadSummaries/ReloadSummaries catch 不再重新求值路径）
- `R-C-g10` v3→v4 主线程解析 TESTED（SongPackageSource.Read 用 JsonTextReader 只读顶层 pageUrl/downloadUrl、server/name，找到即停；TheSourceRecordIsReadFieldByFieldPastNestedDetails。升级后的 Save() 一次全量回写未改）
- `X-C1` 演示 RT 销毁重建 DONE（TextureForScreen 尺寸变化时新建 RT，新 demo 挂上、旧 demo 先 SetActive(false) 再销毁之后才释放旧 RT；需真机旋转/分屏验证）
- `X-C2` CreateAsync 不查 token DONE（CreateAsync 返回后若已取消或 _pending 已换，停用并销毁 next，不挂载）
- `X-C3` 隐藏页后台导入 DONE（SetPresented(false) 取消 _importCancel，与返回键一致；隐藏时的取消不再播音效/提示）
- `X-C4` 九类合计 288MB TESTED（MAX_TOTAL_TEXTURE_BYTES 96 MB，Validate 与 Bind 都查；ImageCategoriesShareOneTotalTextureBudget）
- `X-C5` 混搭编辑清空逐槽 PARTIAL（编辑只移除指向本次被停用组的逐槽指定并在提示里写明数量；逐槽编辑界面未加，文档改为如实描述）
- `X-C6` 循环槽 loopFrames vs 试听 DONE（试听循环槽只解码 [Start,End) 并循环 3 轮/至少 2 s，与局内一致；制包文档写明起音不播。未加 intro 语义）
- `X-C7` NFC 路径检查 TESTED（去掉 IsNormalized；ManifestNamesMayBeDecomposedButNotHuge 导入 NFD 文件名）
- `X-C8` layout-only combo / 字段长度 TESTED（无 slots 键的 combo 布局组可导入；id ≤128、名称/版本 ≤128、其余字符串 ≤512；AComboGroupMayCarryOnlyALayout + ManifestNamesMayBeDecomposedButNotHuge）
- `X-C9` Ranked 冷却/吞异常/catch NRE DONE（冷却只在服务器有应答时设置并顺带清过期项，AnUnreadableLocalChartAllowsAnImmediateRankCheckRetry；来源记录读不出时 LogWarning（界面不区分「来源不可读」，未改）；演示的意外异常改 LogException 并显示类型名）
- `X-C10` _picking/HashSet/PopToRoot/测试 PARTIAL（_picking：PickFile 异常回调 null，picker 关闭 2 s 无回调自动解除；PopToRoot 删除；HashSet 顺序 NOT-A-DEFECT——无删除的 HashSet 按插入顺序枚举，字符串哈希随机化只影响桶不影响 entries 顺序；SafeZipDestinationSpaceTests 改名 SafeZipFreeSpaceProbeTests 并写明覆盖范围，Android StatFs 可注入化 DEFER；索引/临时目录不变量补到 BadPackageCannotPublish 与取消导入用例 TESTED）

#### D 档案、开局、段位、结算

- `R-D-g1` 0 首中断记录 TESTED（仍在开局前存档以保证杀进程算中断；首曲没进 Core——失败/取消/重新挑战后起不来——就用 PlayerProfileStore.DiscardUnplayedDanAttempt 撤掉这条 0 首记录，只删 0 首且首曲从未开始的；OnlyAnAttemptWithNoSongPlayedCanBeTakenBack）
- `R-D-g2` 关休息无遮罩 DONE（Playing→StartingSong 时不论第几首都盖 LibraryLoadingOverlay「正在载入第 N 首…」，带放弃入口；原来只有重试回第 1 首才盖。段位 PlayMode 4 条通过，覆盖关休息路径但未断言遮罩）
- `R-D-g3` 导入金币对账提示 DONE（ConfirmImport 换代后 ReadCoins 的 IO 失败只记警告不上抛，界面报成功；下次读金币会重新对账。写入顺序本身属 X-E3）
- `R-D-g4` SHA-256 主线程 DONE（段位编辑器选曲先在线程池算音频哈希（ConcurrentDictionary 缓存），再在主线程拼引用；重复点击与中途关闭有保护）
- `X-D1` 失败记录被摘要丢弃 TESTED（每局都计次数与上次游玩，Best 只取完成局，可为 null；快照版本 4；FailedAndAbandonedRunsCountAsPlaysButNeverAsTheBest）
- `X-D3` 备份确认只校验字节数 TESTED（预览时记录历史/段位/成就领取/消费/档案文件的长度+写入时间指纹，确认时比对；AWriteFromAnotherStoreAfterThePreviewInvalidatesIt）
- `X-D4` 段位开局复制+解码 TESTED（音频改流式打开只验可读，不再整首解码；复制仍逐首做——钉住文件是有意的，见 DanSongPreparation 注释。段位 PlayMode 6 条通过）
- `X-D5` 结算页同步构建 NO-CHANGE（真机 Redmi 实测：打完一局回曲库时 library.showResult 为 42–58 ms，落在 418–492 ms 的切场景帧里，其中 early（场景加载）约 300–330 ms；这一帧本来就在过渡黑场之后，结算页是回来后要看到的第一屏，分帧构建只会把同样的工作摊到过渡之后并推迟结算出现。回曲库是新场景，此前没有空闲帧可以预建）
- `X-D6` 成就索引全量重算 TESTED（Preload 在后台建好 AchievementIndex 并带来源戳，主 store 戳一致时直接采用；APreloadedAchievementIndexReadsTheSameAsOneBuiltOnDemand）
- `X-D7` Preload 阻塞读档 NO-CHANGE（复核已认同非回归：等待进行中的预读不比同步读更慢）
- `X-D8` 禁止暂停段位失焦不暂停 TESTED（失焦/切后台一律停钟；禁止暂停的段位不弹暂停框，回到前台走倒计时自动续；按钮/返回键的主动暂停仍被禁止；DanCanPlayBothSongs…NoPauseOrRest 里 OnApplicationPause(true/false) 断言）
- `X-D9` 返回箭头分叉/倒计时 TMP/Overlay 常驻 DONE（箭头先交给结果页 TryHandleBack；倒计时文字只在秒数变化时写；Overlay 本体仍常驻（DontDestroyOnLoad 复用），课程结束回曲库时释放封面缩略图，缓存容量 96→4）
- `X-D10` 段位测试/crest 缓存/测试依赖本机 PARTIAL（测试：段位流程已有 5 条 PlayMode（通过/失败/中断重试/早失败/禁暂停），补了 DanResultHandoff 一次性消费断言；静态槽：Ranking setter 不再为判等实例化 Local，测试改用 RankingOverride 存取，PreviewMatchesProductionRules 用临时 override 隔离本机 debug-profile；crest 缓存 NO-CHANGE：键 = tier × 少数徽章尺寸，有上界（约 30 MB），徽章持有精灵不能逐出，注释改为实际量）

#### E 成就、个人页、商店、主题

- `R-E-g1` Save 返回值 DONE（SaveStage/SaveTheme 检查 Save 返回值，失败时还原内存缓存里的字段并抛 IOException，走已有「没有保存」提示；Shared store 无注入点，未加用例）
- `R-E-g2` 商店同帧全量绑定 DONE（动画打开时 Reload 只绑钱包和分类页签，商品交给 PlayEnter 的逐帧绑定；ShopPageTests 15 通过）
- `R-E-g3` 解锁切分类不更新 TESTED（列表重绑前先补发被打断的爆开：统计、最近解锁、奖励提示照常；页面隐藏时清空；SwitchingTheTabBeforeTheBurstStillCountsTheUnlock）
- `R-E-g4` BindAhead JSON 异常 DONE（过滤补 JsonException 与 InvalidOperationException，失败留到打开页面时报告）
- `R-E-g5` 撤销主题仍生效 DONE（离开个人信息与段位页时比对已存主题与当前主题，不一致就套用并重建首页；商店内已有同样处理。未加用例，待真机；真机未测：本机没有已拥有的主题，换主题要花金币，留给人工）
- `R-E-g6` 兑换记录全部重画 DONE（PurchaseRow 记住所显示商品，只在商品变了时重绑预览）
- `R-E-g7` 使用状态滚回顶部 DONE（ToggleUse/ToggleTheme 重绑商品时 keepScroll）
- `R-E-g8` 预览 RT 不释放 DONE（卡片关闭 Stop 时 Release GPU 侧，下次 EnsureTexture 重新 Create；对象本身随商店销毁）
- `X-E1` 换主题商店 FinishBuild DONE（重建后新首页在 Update 里按选中页预算逐帧 PrepareSelectedEntry 商店，建好再 ShowShopImmediately；期间是相机底色。待真机看观感；真机未测：本机没有已拥有的主题，换主题要花金币，留给人工）
- `X-E2` 成就页重开丢状态 TESTED（进度引用未变时保留已绑定状态；Reload 后也记为已准备；本次解锁过则下次重绑；ReopeningWithUnchangedProgressKeepsTheBoundPage）
- `X-E3` 金币读取回写默认当致命 TESTED（先写兑换记录再回写头像/背景/主题；回写失败只记警告，下次读金币重试；ARefusedSettingsWriteNeitherFailsTheCoinsNorKeepsATakenBackStageForGood）
- （新增）历史文件读取共享写 DONE（RankingHistory.Records 以 FileShare.ReadWrite 打开，后台预读不再让另一个 store 的保存撞共享冲突；AHistoryReadAheadIsUsedOnlyWhileTheFileIsAsItWas 冷编辑器下必现失败，修后通过）
- `X-E4` Filter≠All PrepareContent 早退 TESTED（去掉早退，不论上次停在哪个分类都预建商品卡；TheTilesAreMadeAheadWhateverShelfWasLeftChosen）
- `X-E5` 重读失败报没保存/合并备份空操作 DONE（商店：扣款与重读钱包分开，重读失败提示「兑换已保存，金币暂时读不出来」；成就：领取与重读分开，重读失败单独提示并 Reload；备份合并：ConfirmImport 末尾的 ReadCoins 失败只记警告（R-D-g3），不再报「没有写入」）
- `X-E6` 主题三表/静态构造/解锁文案/catch-all DONE（ListGoods 跳过没有外观的主题并 LogError，不再让静态构造炸掉整页；UiThemeTests 已断言每个在售主题都有外观和货架项；解锁提示只在确实新得头像时说获得头像；Reload catch 收窄到 IO/解码类，主题套用移出 try）
- `X-E7` SpecialPlateArt 每次新建几何 DONE（AchievementMedal 按徽记缓存 SpecialPlateArt，同一张不再重复 Show；隐藏时清记录；AchievementMedalArtTests 123 通过）
- `X-E8` 描边写死 1f / 测试 TESTED（成就/商店/剪辑/段位/个人信息页卡片、首页卡片、商店商品卡与货架改走 LibraryWidgets.Outline，用皮肤的 OutlineWidth 与框形圆角；已拥有商品描边为皮肤宽度+1；UnderAThemeWithThickerLinesEveryCardAndTileIsOutlinedInIt。成就页重开见 X-E2 用例）

#### F 奖牌

- `R-F-g1` 同家族两块 TESTED（佩戴/摘下前先清掉被同家族前一块挡住的隐藏奖牌，存的就是显示的；AHiddenTwinStaysOffWhenTheOtherSlotChanges）
- `R-F-g2` 边框纹理缓存 TESTED（离开 Library 场景时销毁没有任何 Image 在显示的边框、chip 边框与纹样，段位浮层自己的那张保留；再要时重画；LeavingTheLibraryDestroysOnlyTheFramesNothingShows）
- `R-F-g3` medal-lab DLL / CompileOnly DONE（从字节加载后立即删 DLL，并清理一小时前的旧 DLL（本机清掉 437 个）；-CompileOnly 不再用桩替换出错文件，有错即退出 1；实跑 compile-only 与 HOLD 绘制均通过）
- `R-F-g4` Dispose 循环不停 TESTED（Dispose 置位并作废当前打开序号，分步打开与预热都检查；PlayMode ThePickerOpensInStepsAndOnlyATapWears 末段在分步中销毁页面）
- `R-F-g5` 刷新重弹 TESTED（新增 MedalPicker.Refresh：已打开时原地换列表、保留滚动位置（超出时夹到末尾），不重放淡入和音效；RefreshingKeepsTheOpenCardWhereItWasScrolled）
- `R-F-g6` 欢迎牌灰 TESTED（SetLook 清掉空牌留下的灰；已置灰的牌换外观仍灰；APlateGivenItsFirstLookIsInColourAndAGreyedOneStaysGrey）
- `R-F-g7` 测试覆盖 TESTED（PlayMode：分步打开首帧少于整屏、真实长按后按输入模块规则松手不佩戴而短按佩戴、分步中销毁不报错；滚动抑制未单独断言）
- `X-F1` 紧凑 2 Canvas motion TESTED（按 (奖牌, 紧凑) 探测 GroundMotion/FrameMotion 是否画出东西，只有画得出的那层逐帧重绘，两层都空就不建独立 Canvas；GREAT-05 在 400×80 牌上从 2 层降为 1 层；AChipBuildsOnlyTheMotionsThatDrawOnIt。真机帧时未测；真机：个人信息页（2 枚佩戴奖牌）静置 15 s 零长帧，约 119 fps）
- `X-F2` medal-lab profile 尺寸 DONE（profile 与 picker 同为 ProfileView 的 400×80，与 AchievementMedalArtTests 一致；Tone/动作行同步）
- `X-F3` MedalStep.Level 顺序 TESTED（AMedalsLevelFollowsTheNumberInItsId：每系列按声明顺序 Level 递增且 id 编号严格递增）
- `X-F4` 槽位数硬编码 TESTED（页签按 Medal.SLOTS 生成；MedalCopy.Slot 越界时生成「第 N 块」；Worn 校验改为任意槽不重复；EverySlotHasANameAndATab）
- `X-F5` 缓存键漏 disc DONE（MedalEmblemView 的已绘制键加入 disc）
- `X-F6` 特殊档 tier 5 TESTED（特殊段位牌保留课程自身档位，KeepsTierFrame 的画法拿到设计过的 0–4 档边框，不再出现无人设计的第 6 档；ADrawingThatKeepsTheTierFrameGetsTheCoursesTier）
- `X-F7` 空槽不佩戴无反馈/空表测试空转 TESTED（空槽点「不佩戴」提示「这一块还没有佩戴奖牌」；授予表校验抽成 Problem() 并用一条正确行和四条错误行验证；TheGrantedRowChecksCatchAWrongRow）

#### G 首页、曲库、服务器、剪辑、Android

- `R-G-g1` quick search 翻页无上限 TESTED（SonolusClient.PUBLICATION_PAGES = 5，超出抛 SonolusException，上架状态留为未知；APublicationCheckStopsAfterAFewPagesAndLeavesItUnknown）
- `R-G-g2` 返回曲库同帧构建 TESTED（HomePageScreen.IsFinishing；隐藏曲库被一次建完时不再推迟另一种布局、也不预热，之后补 Refresh；PlayMode AHiddenLibraryFinishedAtOnceLeavesTheOtherLayoutForLater；真机巡检第 1 轮（装包后首启）曲库网格首切 77 ms，第 2 轮低于长帧阈值、与 fix8 基线一致，正常进入曲库的路径预热仍在）
- `R-G-g3` 空闲预建每帧 DONE（SpanName 缓存 GetType().Name，空闲预建不再每帧分配类型名）
- `R-G-g4` 字形预热第二帧 DONE（StartIntro 在首页首次绘制前预热；LibraryText 不再含 description）
- `R-G-g5` "wt" 回退 "w" DONE（openForWriting 先 "wt"，提供方不支持时回退 "w"；javac 通过）
- `R-I11` 缺元数据→Unranked TESTED（RecordWebDownload 在 zone 为空时 Forget(key)，保持「待检查」；DownloadWithoutRankMetadataStaysToBeChecked）
- `X-G1` UnitySendMessage / PickAsync 超时 TESTED(真机)（Java 在复制线程前先发 "received"，新增 Abandon()；C# 回到前台 5 s 内既无结果也无 received 则放弃并返回 null；真机 Redmi：系统选择器返回键取消→状态栏“已取消导入”，导入按钮可再次使用；再从 Download 选 zip→曲库 29→30 首并做完响度分析。5 s 超时放弃路径没有在真机上触发）
- `X-G2` 残留索引曲包修不好 TESTED（PlayableStateOf：索引在但文件缺失时按未下载处理，可重新下载；ACopyWhoseScoreWasDeletedIsNotDownloadedAsFarAsItsPageGoes）
- `X-G3` 剪辑起止不夹取 TESTED（ReadRange 带曲长：起点 ≥ 曲长、终点 > 曲长 + 1 s 拒绝并在提示里写出曲长；ARangePastTheSongIsRefusedWithItsLength）
- `X-G4` 首页每帧改 chrome DONE（HomeEdgeHandle.Apply 只写变化的值，箭头与状态点各自独立 Canvas；需真机测重批；真机：首页静置 93 fps、最差帧 16.6 ms，个人页 99 fps、16.6 ms；重批前后没有对照数据）
- `X-G5` 曲库 Render 重绑整屏 TESTED（搜索按 200 ms 停顿防抖，连续键入只重绘一次，清空立即生效；其它 Render 取消挂起的搜索；ASearchTypedQuicklyFiltersOnceTypingPauses。未改 VirtualListView 的 ReleaseAll）
- `X-G6` SDF 图集无上限 TESTED（LibraryText 去重后最多 1024 个不同字符、前面的曲包优先，其余由首次显示的标签自行添加；预热整段计入 home.glyphs；TheHomeWarmsEachLibraryCharacterOnceAndStopsAtItsBudget）
- `X-G7` rank 缓存重写/次游玩口径 TESTED（ChartRankCache.Save 遇到相同 verdict 不写盘不广播；SeeingTheSameVerdictAgainWritesAndRedrawsNothing。首页曲库卡标注「次游玩（现有曲包）」，与个人卡的全量历史区分）
- `X-G8` 剪辑页同步等读盘 TESTED（SetPresented 不再阻塞：读盘未完成时先显示，读完再 Reload，较新的重载作废旧读取；练习返回的 draft 读完才套用；读盘异常按读取错误显示。PlayMode TheClipsPageBackFromPracticeShowsAtOnceAndPutsTheDraftOnOnceRead。LoadItems 本就是内存缓存）
- `X-G9` 坏剪辑/剪贴板/日志全量重写/未观察异常 TESTED（坏记录跳过并警告，保存时原文件留成 .bad；ABadClipIsLeftOutAndTheRestCanStillBeSaved。剪贴板在不提示的页面保留待检查，回到首页再提示；剪贴板 PlayMode 用例新增一段。系统日志全量重写已由 R-B-g7 改为追加，NO-CHANGE。刷新 Ranked 捕获意外异常，显示「暂时无法更新」可重试，无单测）
- `X-G10` PracticeSequence/ScoringHoldChains 测试 TESTED（练习序列、区间解析、剪辑存储已有用例：PracticeSequenceTests 13 条、PracticeInterfaceTests、PracticeTemplateStoreTests；补返回时自动保存的 PlayMode 断言。ScoringHoldChains 双计确有其事：分叉 head 上的 tick 进两条链（测得 2 链 1 点），改为只进第一条接受它的链；ATickOwnedByAForkedHeadCountsInOneChain）
- 附带：PlayServiceDependencyTests 过期用例改名 PracticeBootShowsTheStartEffectExceptForTheRangePicker，Practice 期望 true，与 7a6f0e48 的有意改动一致

#### H 编辑器、截图、工具脚本

- `R-H-g4` -Theme 白等 900s（= 共有 H1） TESTED(实跑)（theme 校验与等曲库移进受保护的 Setup，失败时每镜记「setup failed」并照常收尾：恢复音量/步长、写报告、调 onDone、销毁宿主；报告写失败只记日志。实跑 -Theme sakure 13 s 结束并报错，随后正常主题一轮 14 s 成功）
- `R-H-g5` StyleGuide 写真实曲库 TESTED(实跑)（capture-screens 在 -Sample/-StyleGuide 时先读 ProjectSettings 的 companyName，不是 OpenSekaiSample 就在启动 Unity 前报错；LibraryStatesShot 开头 RequireWorkspace；screenshot-tools.md 同步）
- `R-H-g6` sample ProjectSettings DONE（new-sample-workspace 在副本里对 ProjectSettings.asset 设 skip-worktree；文档同步。未新建副本实跑）
- `X-H1` capture-screens 超时不结束 Unity TESTED(实跑)（等待段包进 try/finally：超时/出错/Ctrl+C 时 taskkill /T 本次启动的 Unity；删除本次的 start-*.cs，正常结束或本次进程时一并删 request/status；开着的编辑器超时则留下它仍在用的 request/status。实跑后 Library/OpenSekaiShots 不再残留本次文件）
- `X-H2` Interrupt 不还原静态 DONE（序列替换的 CaptureScheduler/MedalClock.Held/CaptureIntroClock 存进驱动，WithSequence 的 finally 与 Interrupt 共用 RestoreSequenceStatics；Interrupt 也清预览包临时目录，报告写失败不再抛；SaveReport 先建目录。未实测半途停 Play Mode）
- `X-H3` 单帧写盘不原子 TESTED(实跑)（单张与序列帧共用 WritePng：写 .part 再移入/替换，失败删 .part。实跑同目录连拍两次、26 帧序列均无 .part 残留）
- `X-H4` push-device-test-chart TESTED(真机)（推送前清空目标曲包目录；目录名参数限制为单个文件夹名；chmod 只给 CustomMusicScores 本身与本次目录。真机推送成功）
- `X-H5` no_tests 非终态 DONE（no_tests 持续 20 s 即按 0 个用例的空运行结束。EditMode/PlayMode 空筛选在本机都 2 s 内以 completed 返回，挂起未复现，属防御性修改）
- `X-H6` PackEditorTimeline IO 断连 DONE（.ready 删不掉时下次扫描重试，12 次后给这一帧写 failed 状态且不再重试；扫描中的 IO/权限异常只警告不断连；会话目录被删不断连，只有根目录没了才断开。未接打包编辑器实测）
- `X-H7` AwardClip finally 盖异常 TESTED(实跑)（DeleteTemporary：finally 里删临时目录失败只记日志；Clips 两处与 More 改用。achievement-unlock 序列实跑通过）
- `X-H8` 4K 序列超时 TESTED(实跑)（预估行加上分钟数与未压缩体积；未显式给 -TimeoutSec 时按 max(900, 300 + 2 × 帧数 × 每帧秒数) 放大，每帧按 4K 1 s 按像素折算、不低于 0.25 s）

## 五、修复中另外发现的问题

- **历史文件读取未开共享写**（DONE）：`RankingHistory.Records` 改用 `FileShare.ReadWrite` 打开，后台预读不再让另一个存档实例的保存撞上共享冲突。冷启动编辑器下 `AHistoryReadAheadIsUsedOnlyWhileTheFileIsAsItWas` 必现失败，修后通过。
- **过期用例**：`PlayServiceDependencyTests` 的 `PracticeBootShowsTheStartEffectOnlyForClips` 还按 `7a6f0e48` 之前的行为断言练习开局不播开场效果。该提交是有意改动，用例改名为 `PracticeBootShowsTheStartEffectExceptForTheRangePicker`，练习期望改为 true。
- **曲库刷新时响度分析卡主线程**（未修，不在 139 条内）：真机上点刷新后，`LibraryLoudnessScanner` 逐首重测 30 首曲子的响度，每首 `DownloadHandlerAudioClip.GetContent` 在主线程解码 250–530 ms，期间界面一直卡顿。导入单首只测新曲，影响较小。改成后台解码要自己解 WAV/OGG，属于音频加载的改动，建议另开一项处理。
- `SingleTimeSourceTests.JudgingNeverCountsEngineFrames` 曾因 UI 分帧建界面用帧数而变红，归入 `X-A10` 处理：守卫只豁免 `App/UI` 的分帧建界面。

## 六、静态检查

- `Tools/verify-structure.ps1 -CheckAssemblies -RequireNoEmptyDirectories`：通过。
- `Tools/verify-coding-standards.ps1`：全仓 52 条报告，其中落在本轮改动行上的 2 条（测试里的局部常量命名）已改；其余 50 条在未改动的行上，是原有问题，不在本轮范围。
