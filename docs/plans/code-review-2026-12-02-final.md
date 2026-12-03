# OpenSekai 代码审查最终报告（2026-11-20 基线之后）

基线 `c8a4891b`（2026-11-20）→ `af6b4f73`（2026-12-02），共 244 个提交。两支团队各自 24 名审查员独立审查、三轮交叉复核后合并为本文。全部为静态核对，没有运行 Unity、构建或真机。过程文档（两份主报告、24+24 份原始报告、三轮复核文件）已归档在 [archive-review-2026-12-02/](archive-review-2026-12-02/README.md)。

## 一、范围与方法

- 按主题分 8 个模块 A–H：Live 判定/时间轴/练习、Live 视图/音频/特效、素材包、档案/开局/段位/结算、成就/个人页/商店/主题、奖牌、首页/曲库/服务器/剪辑/Android、编辑器/截图/工具脚本。
- 两支团队各用 24 名互不可见的审查员（每模块 3 人），审查同一基线；测试代码只作证据，不逐行审。
- 三轮交叉复核：我方复核对方独有的 41 条；对方复核我方独有的 78 条；再复核 2 条分歧。最终 `B5` 关闭、`E5` 双方一致、`G1(P1)` 降为 P2（待真机）。
- `I5`（删除游玩记录会撤销已兑换商品）已确认为有意设计，不计入问题。

## 二、统计

| 来源 | 条数 | 严重 | 重要 | 一般 |
| --- | ---: | ---: | ---: | ---: |
| 对方报告（剔除 I5） | 65 | 2 | 12 | 51 |
| 我方新增（对方未查出） | 74 | 0 | 35 | 39 |
| **合并后** | **139** | **2** | **47** | **90** |

双方都查出的 24 条只计一次（列在“来源”为“双方”的行）。我方原有 1 条 P1（Android worker 线程 `UnitySendMessage`）经复核降为 P2、待真机，故“严重”只剩对方的 2 条。

## 三、结论

1. **判定仍是第一优先。** 段位变速与练习只缩放了“按下类”窗口，抬手、尾划、NextRUSH 擦滑的真实时间窗口不随倍率变化（严重）；画面延迟设置会改变 NextRUSH 擦滑的判定等级（严重）；完美模式最后一个“走谱结算”的判定点低于 Perfect 时仍按完成结算。
2. **存档的失败路径最脆弱。** 一条半截历史行会让备份导出与清空永久失败；`dan.json`/`achievements.json` 解析失败后每局写不进历史、结算卡在结束态；换代删旧代没有 fsync，指针可能指向不完整的新代且无回落。
3. **坏数据能让应用卡死或崩溃。** 未知主题 id 触发每帧重建首页并锁死返回键；字形缓存负码位让启动卡在开场动画；第三方素材包预览可以耗尽内存。
4. **两处本轮回归需要修。** 自动播放时长条持续音完全不响；奖牌选择器关闭后内部动效仍逐帧重建网格。
5. **其余集中在主线程重活与状态钉死**：段位开局逐首解码、成就索引全量重算、曲库/首页同步构建、`_navigating` 一类一次性状态在异常路径上不复位。

## 四、严重与重要问题（49 条）

> 位置为 `af6b4f73` 的行号；“来源”标双方/对方/我方。证据与修改意见见归档的对应报告。

### A Live 判定、时间轴、练习（6）

| 级 | 问题 | 位置 | 来源 |
| --- | --- | --- | --- |
| 严重 | 段位变速和练习时，只有按下类判定窗口跟着倍速缩放 | `LiveConfig.cs:428-446`、`LongEndJudgement.cs:15-73`、`FlickTailJudge.cs` | 双方 |
| 严重 | 画面延迟设置会改变 NextRUSH 擦滑的判定结果 | `FrictionFlickNote.cs:109-116`、`ConnectionNote.cs:166` | 双方 |
| 重要 | 完美模式下，走谱结算的最后一个判定点低于 Perfect 时仍按「完成」结算 | `LiveLogic.cs:332-344`、`SoloLiveController.cs:330-340` | 对方 |
| 重要 | 练习拖动进度条每帧整局重建判定状态并全谱预览 | `PracticeLiveControls.cs:441`、`LiveLogic.cs:318` | 我方 |
| 重要 | 改速全量重绑全部音符委托，音符池不按新窗口重算 | `SoloLiveController.PracticeTransport.cs:19-42` | 我方 |
| 重要 | 减法计分下零判定音符的谱面 HUD 回落 `1,000,000/S`，与 PlayResult 的 0/D 矛盾 | `ScoreLogic.cs:35-37` | 我方 |

### B Live 视图、音频、特效（7）

| 级 | 问题 | 位置 | 来源 |
| --- | --- | --- | --- |
| 重要 | 普通谱自动播放时长条持续音完全不响 | `LongTapEffectView.cs:236` | 对方 |
| 重要 | 拍档音符 SE 去重被删，同帧两份命中音叠成约 +6dB | `TapEffectView.cs:488/516/407` | 我方 |
| 重要 | 暂停/切后台后 2DMV 只继续播放，不按音乐时间重定位 | `Background2DView.cs:371/343` | 我方 |
| 重要 | `NoteSampleMixer` 的 `[BurstCompile]` 完全不生效 | `NoteSampleMixer.cs:11/94` | 我方 |
| 重要 | 暂停只停「材质包皮肤已登记」的命中粒子，默认皮肤下特效继续播完 | `LiveFrontView.cs:494`、`LiveHitEffectSkin.cs:50` | 我方 |
| 重要 | 音符皮肤下每帧对每个渲染器写两次 Transform | `BaseNoteView.cs:40`、`LiveNoteSkin.cs:106/117` | 我方 |
| 重要 | AccuracyBar 每次判定触发 TMP 自动字号重排 + 独立 Overlay Canvas 重建 | `AccuracyBarView.cs:65/110/30` | 我方 |

### C 素材包（7）

| 级 | 问题 | 位置 | 来源 |
| --- | --- | --- | --- |
| 重要 | 第三方素材包可以让预览卡把内存耗尽 | `PackPanels.cs:256-281`、`PackMedia.cs:94-109` | 双方 |
| 重要 | 演示 RT 在旧 demo 仍渲染时被销毁重建（旋转/分屏可触发） | `PackDemo.cs:158` | 我方 |
| 重要 | 演示 `CreateAsync` 返回后不再查 token，`Stop()` 后仍挂演示并残留 `LiveDemoController.Current` | `PackDemo.cs:163-166` | 我方 |
| 重要 | 隐藏页仍执行后台导入 | `PackScreen.cs` | 我方 |
| 重要 | 解码预算只按类别，九类合计理论可达 288 MB 纹理 | `MaterialPackResolver.cs:105` | 我方 |
| 重要 | 混搭里编辑任一类别会静默清空该类逐槽指定，界面无处查看/重建 | `PackCategoryPage.cs:308-315` | 我方 |
| 重要 | 循环槽只播 `loopFrames` 区间、WAV 前段永不播，试听却播整段 | `MaterialAudioPreparation.cs:113-116` | 我方 |

### D 档案、开局、段位、结算（11）

| 级 | 问题 | 位置 | 来源 |
| --- | --- | --- | --- |
| 重要 | 历史文件里一行坏掉，备份导出与清空永久失败 | `ProfileBackupArchive.cs:44-47`、`Deletion.cs:49` | 双方 |
| 重要 | `dan.json`/`achievements.json` 解析失败后每局写不进历史、结算卡住 | `RankingHistory.cs:124/136` | 双方 |
| 重要 | 删除/导入时新一代未落盘就删旧代，且指针失效无回落 | `PlayerProfileStore.Deletion.cs:111-124`、`AtomicFile.cs` | 对方 |
| 重要 | 失败/中途退出的记录被游玩摘要整体丢弃，首页「次游玩/上次游玩」不更新 | `CustomMusicScorePlayHistoryStorage.cs:145` | 我方 |
| 重要 | 段位最后一首保存失败时整局通过被静默丢弃，理由却写「后续曲目没能开始」 | `DanChallengeService.cs:159-166` | 我方 |
| 重要 | 备份确认只校验历史字节数，预览后改动的段位/成就/购买会被旧快照覆盖 | `PlayerProfileStore.Backup.cs:171-176` | 我方 |
| 重要 | 段位开局逐首全量复制曲包并在主线程完整解码音频 | `DanSongPreparation.cs:84` | 我方 |
| 重要 | 结算页首次打开整页同步构建（含 CPU 阴影纹理），未分帧 | `ResultPage.cs:85` | 我方 |
| 重要 | 成就索引按「历史条数 × 154 目标」在主线程全量重算 | `RankingHistory.cs:34` | 我方 |
| 重要 | `RankingHistory.Preload` 在主线程 `GetAwaiter().GetResult()` 阻塞读档 | `RankingHistory.cs:196` | 我方 |
| 重要 | 禁止暂停的段位在失去焦点时不暂停，谱面继续跑 | `DanDefinition.cs:68`、`SoloLiveController.cs:386` | 我方 |

### E 成就、个人页、商店、主题（5）

| 级 | 问题 | 位置 | 来源 |
| --- | --- | --- | --- |
| 重要 | 存档主题 id 不在表里时，打开商店无限重建首页并锁死返回键 | `ShopScreen.cs:190-197`、`UiThemeCatalog.cs:61-66` | 对方 |
| 重要 | 成就页每次重开都丢弃已准备状态，重读进度并重建可见行 | `AchievementScreen.cs:126` | 我方 |
| 重要 | 主题重建后 `Filter ≠ All` 时 `PrepareContent` 永早退，点「全部」同帧构造 20+ 瓷砖 | `ShopView.cs:228`、`ShopScreen.cs:496` | 我方 |




| 重要 | 换主题后商店由 `FinishBuild()` 单帧整页构建，绕开分帧 | `HomeScreen.cs:1261`、`ShopScreen.cs:88` | 我方 |
| 重要 | 金币读取把「回写默认主题/背景」当致命失败且先写档案后写兑换记录 | `PlayerProfileStore.Coins.cs:163-201` | 我方 |

### F 奖牌（2）

| 级 | 问题 | 位置 | 来源 |
| --- | --- | --- | --- |
| 重要 | 选择器关闭后，内部动效奖牌仍每帧重建网格 | `MedalPicker.cs:65`、`VectorGraphic.cs:88-93` | 双方 |
| 重要 | 紧凑（picker/chip）为每块稀有奖牌建 2 个独立 Canvas 的 motion 图层 | `SpecialMedalView.cs:62/78` | 我方 |

### G 首页、曲库、服务器、剪辑、Android（8）

| 级 | 问题 | 位置 | 来源 |
| --- | --- | --- | --- |
| 重要 | worker 线程发 `UnitySendMessage`（降 P2，待真机；保留无超时加固） | `ShareExportHelper.java:52/93`、`AndroidDocumentPicker.cs:24-40` | 我方 |
| 重要 | 索引残留但文件缺失的曲包：服务器页既不能下载也不能修好 | `SonolusLevelPage.cs:576/613` | 我方 |
| 重要 | 剪辑起止不校验/不夹取，保存区间与回放不一致且无提示 | `ClipsScreen.cs:450`、`PracticePlayback.cs:94` | 我方 |
| 重要 | 首页可见期间每帧改 chrome，整张根 canvas 每帧重批 | `HomePager.cs:168`、`HomeView.cs:444` | 我方 |
| 重要 | 曲库每次 Render（搜索每个键入）同步重绑整屏 | `LibraryPresenter.cs:124` | 我方 |
| 重要 | 首页首刷把整库文本塞进两张 2048² 动态 SDF 图集，成本无上限 | `HomeScreen.cs:1622`、`LibraryUi.cs:297` | 我方 |
| 重要 | 网页下载缺元数据被永久记为 Unranked | `ServerChartDownloads.cs:102-132` | 双方 |
| 重要 | 字形缓存负码位导致每次启动失败（开场动画/首页卡死） | `GlyphWarmCache.cs:113-116` | 对方 |

### H 编辑器、截图、工具脚本（3）

| 级 | 问题 | 位置 | 来源 |
| --- | --- | --- | --- |
| 重要 | `capture-screens.ps1` 超时不结束自己启动的 Unity、不清请求文件 | `capture-screens.ps1:325-359` | 我方 |
| 重要 | issue bot 批准时重读 issue/重抓服务器，写进名单的不一定是审过的版本 | `issue_bot.py:221-235` | 对方 |
| 重要 | issue bot 只按前缀认自己的评论，可被冒名改写 | `issue_bot.py:49-57` | 对方 |

## 五、一般问题

共 90 条（对方 51、我方 39），按模块分布：A 12、B 9、C 15、D 6、E 12、F 13、G 9、H 14。完整清单与逐条证据见归档的两份主报告与 48 份原始报告：

- 对方的一般问题：`archive-review-2026-12-02/code-review-2026-12-02.md` 第四节。
- 我方的一般问题：`archive-review-2026-12-02/code-review-2026-12-02-crosscheck.md` 第四节（74 条，含 P3）。
- 逐条复核与修改意见：同目录的 `code-review-2026-12-02-recheck.md`、`code-review-2026-12-02-recheck-round3.md`。

## 六、交叉复核结论

| 事项 | 结论 |
| --- | --- |
| 双方共有 | 24 条，只计一次 |
| 仅对方查出 | 41 条，我方 28 同意、12 部分认同、1 分歧（`E5` 后撤回证伪、双方一致） |
| 仅我方查出 | 78 条，对方 44 同意、32 部分认同、2 不认同（`B5` 关闭、`G1(P1)` 降 P2 待真机） |
| 最终待办 | 74 条（78 − `B5` − `B6` − `F7` − `H1`） |

## 七、修复顺序

1. **严重**：S1 判定窗口随倍速缩放、S2 画面延迟不进入判定；一并补用例并升 `RULES_VERSION`。
2. **每局必现的存档/结算**：`dan.json`/`achievements.json` 解析失败的兜底、坏行导出/清空、换代 fsync 与回落、段位最后一首保存失败。
3. **卡死与崩溃**：未知主题 id 软锁、字形缓存负码位、素材包预览 OOM。
4. **回归**：自动播放长条无声、奖牌选择器关闭仍耗 CPU。
5. **性能与工具**：按模块排期，优先主线程重活（段位开局解码、成就索引、曲库/首页构建）与截图流水线的超时/清理。

## 八、修复与复核状态（2026-12-02）

修复分四轮：第一轮 [修复汇报](archive-review-2026-12-02/code-review-2026-12-02-fix-recheck.md)，第二至四轮 [修复汇报（第二轮）](archive-review-2026-12-02/code-review-2026-12-02-fix-recheck-2.md)。24 位原审查员逐条静态复核，结论见 [修复复核](archive-review-2026-12-02/code-review-2026-12-02-fix-verification.md)：

| 累计判定（139 条） | 条数 |
| --- | ---: |
| 确认修复 | 126 |
| 部分修复 | 0 |
| 接受或未修 | 12 |
| 无法静态确认 | 1 |

- 四轮补修：第一轮 27 条未闭环 + 14 条新发现 → 28 项复核（25 确认 / 3 部分）；第三轮 3 条 + 3 条残余（5 确认 / 1 部分）；第四轮最后 3 项全部确认。14 项新发现全部确认修复。
- `R-H-g3` 最后的一行防御已补：`.github/workflows/issue-requests.yml` 在 `$url` 为空时直接退出。其余 12 条为已接受理由的 DEFER / NO-CHANGE / 风险接受；`X-D5` 保持无法静态确认（需真机）。
- 两条严重均已确认修复：`R-S1` 窗口随倍率缩放；`R-S2` 按命中点评级并新增“先于 Miss 结算”分支，掉帧不再改变等级。
- **审查与修复复核结案**，剩余只有真机/人工项。
- 静态门禁：`verify-structure.ps1 -CheckAssemblies -RequireNoEmptyDirectories` 通过（258 个 Markdown、程序集边界、生成资产、门面行数）；编辑器 `script recompile` 为 `up_to_date`。复核未跑 Unity/测试，`TESTED` 只表示用例存在且断言覆盖所声称行为。
- 仍需人工/真机确认：`R-I9`/`R-B-g2` 听感、`X-B2` 2DMV 暂停恢复、`X-E1`/`R-E-g5` 换主题、禁暂停段位失焦、`X-G1` 实机导入与超时、`R-B-g4` 舞台+动态背景帧时、`X-D5` 服务器开局返回耗时。

## 九、过程档案

- [审查过程归档](archive-review-2026-12-02/README.md)：两支团队的主报告、24+24 份原始报告、三轮复核文件、审查简报。
- 我方原始报告与复核记录：`archive-review-2026-12-02/ours/`。
- 对方原始报告：`archive-review-2026-12-02/A-1.md` … `H-3.md` 与 `brief.md`。


