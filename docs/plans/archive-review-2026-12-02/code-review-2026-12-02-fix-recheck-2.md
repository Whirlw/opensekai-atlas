# 代码审查修复第二轮汇报（2026-12-02，待复核）

回应 [修复复核](code-review-2026-12-02-fix-verification.md) 第二节的 27 条未闭环条目和第三节的 14 条新发现。第一轮的修复汇报见 [代码审查修复汇报](code-review-2026-12-02-fix-recheck.md)。修改仍在 `dev` 的工作区，未提交，结案后统一提交。复核方已经接受的 DEFER / NO-CHANGE 条目不再重复论证，只在第一节列出。

## 一、结论

| 处理 | 条目 |
| --- | --- |
| 本轮补修，有新用例 | `R-S2`、`X-A11`、`X-A1`（新发现 6）、`R-E-g6`（含新发现 8）、`X-E6`、`X-G3`、`X-G5`、`R-F-g7`、`R-H-g1`，新发现 3、4、5、7、13、14 |
| 本轮补修，无自动化用例（静态核对或编译） | `X-A8`、`R-C-g5`、`X-G1`、`R-H-g3`，新发现 1、2、9、10、11、12 |
| 改判为接受风险 | `X-D4`、`R-G-g2`、`X-D5` |
| 采用复核方意见改写 | `X-D10`（注释）、`X-B10`（撤回 AudioListener 一句） |
| 复核方已接受，不再改 | `R-A-g2`、`R-A-g3`、`X-A2`、`X-A6`、`X-A12`、`X-B9`、`R-C-g3`、`X-C5`、`X-A7`、`R-B-g4` |

另外，跑 PlayMode 时发现 `ClipsScreen` 销毁时没有取消提示条的动画，提示条显示中离开剪辑页，下一帧会访问已销毁的 `CanvasGroup` 报错。已在 `OnDestroy` 里 `Dispose`，见第二节末尾。

## 二、逐条

### A Live 判定/时间轴/练习

- `R-S2` 已补：无画面延迟时，命中点前的正确划动也按命中点评级（`GradeTime`），且在判 Miss 之前先结算，掉帧后第一帧已过 Miss 线也不会变 Miss。用例 `FrictionFlickTailArmingTests.AHitchAfterAnEarlySwipeKeepsItsGrade`（无延迟/有延迟各 3 组，掉帧 130–200 ms 均为 Perfect；改前无延迟两组为 Miss）。
- `X-A11` 已补三处：
  - 暂停菜单命中只算面板和进度条本身（遍历 PauseMenu 的直接子节点），面板之间的空隙（含判定线）留给轨道，暂停时搭在判定线上的手指恢复后照常判定。`AnOpenPauseMenuCapturesOnlyTouchesThatLandOnIt` 改为 19×19 网格逐点核对，并断言面板内外都有点。
  - 标记上限补用例 `AChartKeepsAtMostSixtyFourMarkers`：文件里 70 个乱序带 NaN，读出最低的 64 个；满了再加被拒并提示“最多 64 个标记”。
  - 复核说得对，练习会进 Finish（`QuitPractice` 的片段退出、记成绩的整曲练习走 `PreExit`）。原来 `!_practice.IsPlaying` 的早退把 Finish 也截住了，现在 Finish 状态不再走练习分支：跟普通一局一样进结果效果/跳过尾奏的处理，且不再 `Tick`，避免已退出时倒计时走完又恢复音频。
- `X-A8` 改判为已修：复核说得对，原 NOT-A-DEFECT 理由不成立。按 `judging-design.md`“音乐文件位置 = 时间轴 + L”，`musicEnd − L` 是最后一个采样送出的时刻，结果效果的 1 s 收尾因此被 L 吃掉（L=500 时只剩 0.5 s；L 为负时多等）。已去掉 `− audioAdvance`，`BuildTimelineSpan` 加注释说明时间域。没有新增用例（span 在 MonoBehaviour 里，依赖已加载的音频），靠静态核对。
- `X-A1`（新发现 6）补了用例和重建：PlayMode `LiveDemoHandoffTests` 覆盖两种情况。一是 A 被 B 暂停，B 退出后 A 接着画回自己的纹理，纹理被 Release 过也会重建。二是纹理被页面销毁时 A 保持暂停并关掉相机，不会画到整个屏幕上。实现为 `LiveDemoController.PlayOn()`。顺带修了用例暴露的问题：`ShopStageDemo.Stop` 在相机还指着纹理时就 Release，Unity 报错；现在商店和素材包的演示在释放纹理前先清空相机的 `targetTexture` 再停用。
- 新发现 7 `FlickTailJudge` 划速门限已修：参考帧随 `PracticeWindowScale` 一起伸缩。窗口在真实时间里保持原长时，速度门限也按真实时间算；净位移仍按一帧参考位移判。用例 `FlickTailJudgeTests.TheFlickSpeedBarStretchesWithTheSongRate`：每帧移动 0.8 个划动距离，1× 不算划、1.5× 算划；改前 1.5× 也不算。

### B Live 视图/音频

- `X-B10` 撤回一句：汇报里“AudioListener 每帧查找”不成立（prefab 里没有 AudioListener），这部分没有改动也不需要改。绑定、LINQ、一帧分支三处成立。bounds 一项维持 DONE，无用例。
- `R-B-g4` 维持部分修复：每帧整机渲染仍在。“舞台 + 动态背景”同开的真机帧时数据没有补测，列入第四节。

### C 素材包

- 新发现 1 `SongPackageSource` 句柄：Newtonsoft 的 `JsonReader.CloseInput` 默认是 true，释放 reader 时会关掉底层流，原写法其实不漏句柄。仍给 `StreamReader` 单独加了 `using`，不再依赖这个默认值。
- 新发现 2 `R-C-g8` 已修：`PackMedia.LoadBuiltinNote` 先查缓存，Sprite 和 Texture 两种资源都只在进程内加载一次，不再每次预览给 bundle 加一次引用。
- `R-C-g5` 已补：逐类处理之后再做一次整体校验。96 MB 合计仍超时，把这次卸载动到的类别从后往前逐个改回内置，直到整体通过。卸载确认框用同一个 `Remove` 预演，所以这些类别会出现在“将改回内置”的提示里。没有做超预算图片包 fixture（要造多类大图），靠静态核对；`MaterialPackStoreTests` 55 条、`MaterialPackConfigurationTests` 36 条通过。

### D 档案/开局/段位/结算

- 新发现 3 `R-I2` 误判已修：`LocalLines` 改为按字节逐行严格 UTF-8 解码，非 UTF-8 的行换成非 JSON 的占位串（因此算损坏）；`IsDamagedHistoryLine` 不再看 U+FFFD。用例 `PlayerProfileStoreTests.ARowWhoseTextHoldsAReplacementCharacterIsKept`：合法 UTF-8 写的 U+FFFD 行导出时不跳过，清空后可恢复；改前会被跳过。原有的 0xFF 0xFE 行照旧跳过。
- 新发现 4 `R-I4` 已修：`active` 不存在但 `previous` 存在时，说明换代写指针时断电，先回落 `previous`，两个都没有才回根目录。`ACutOffActivePointerFallsBackToTheGenerationItReplaced` 加 `"pointer gone"` 用例。
- 新发现 5 `X-D1` 已修：有游玩次数但没有完成记录时，详情页写“已游玩 N 次，还没有完成记录”和“打完整首（不失败、不中途退出）后……”，不再说“还没有游玩记录”。断言加在 PlayMode `WebChartShowsBothSourceLinksAndCanPrepareALegacyChartForDan`。
- `X-D4` 改判为接受风险：复制在 `Task.Run` 后台做，不占主线程。钉住副本是为了让整套段位打的正是预检时核对过哈希的文件；换成开打前再复制，本地曲包在两首之间被替换时会失去这个保证。代价是首曲前多一次磁盘复制。
- `X-D10` crest：注释改为“约 39 MB，上限约 40 MB”，采用复核方的计算。
- `X-D5` 改判为接受风险：复核说得对，“没有空闲帧”只在曲库路径上真机测过（结算显示 42–58 ms，落在 418–492 ms 的切场景帧里）。从服务器详情页开局的返回路径没有真机数据，不下结论。

### E 成就/个人页/商店/主题

- `R-E-g6` 已修（含新发现 8）：兑换记录的行按 `purchase.Id` 绑定。新兑换插在最上面时，旧行带着自己的预览下移，不再整体重画；`ShopPreview` 的同对象短路因此在每一行都生效。用例 `ShopPageTests.AnotherPurchaseMovesTheOlderRowsDownWithTheirPreviews`。
- `X-E6` 已修：`UiThemeCatalog.Build` 遇到没有外观的主题返回 null（原来抛 `ArgumentOutOfRangeException`），`Find` 随之返回 null，商店的守卫真正可达。用例 `UiThemeTests.AThemeWithNoLookIsTheDefaultLookRatherThanAnError`。
- 新发现 9 `X-E1` 返回键已修：重建商店的那几帧里按返回，取消恢复商店、回到首页（与从商店返回的去向一致）。没有自动化用例。

### F 奖牌

- `R-F-g7` 已补滚动抑制和 `Warm` 的用例：
  - EditMode `MedalPickerTests.WarmingDrawsOnePlateAStepAndAScrollReportOfTheClosedCardDrawsNoMore`：预热每步只画一块，每步之间发一次滚动回调也不多画；预热完打开，显示的就是预热好的那些块；卡片打开时不再预热。
  - PlayMode `MedalPickerStepTests.AScrollReportWhileOpeningAndARefreshDrawOnlyAFewPlatesAFrame`：分步打开的第一帧之后发滚动回调，显示的块数不变。
- 新发现 14 已修：
  - `Refresh` 绕过逐帧预算：现在和打开一样，点刷新那一帧最多画 `PLATES_PER_FRAME`（4）块，其余在后续帧补齐。同一个 PlayMode 用例把列表倒序后刷新，断言刷新那一帧显示的块少于整屏，30 帧后补齐。改前整屏同帧画完，这条断言会失败。
  - 场景钩子：PlayMode `MedalPickerStepTests.LeavingALibrarySceneReleasesTheFramesNothingShows` 走真实的 `sceneUnloaded`。先卸载一个别名场景，边框保留；再 `CreateScene("Library")` 后卸载，没有图片显示的边框被销毁。

### G 首页/曲库/服务器/剪辑

- `X-G1` 已补：插件把每个结果也存进 `ShareExportHelper.TakeOutcome` 可取的表里，以接收对象名为键。C# 收到 `received` 之后不设截止时间（复制可能很长），而是每秒取一次结果，消息丢了也能拿到；正常收到消息后在 `finally` 里清掉表里的副本。Java 用 javac 对 android-36 和 Unity `classes.jar` 编译通过。没有真机复测，也没有自动化用例（需要 Android 运行时），列入第四节。
- `X-G3` 已补：开局和保存（`TryRead`）也带曲长检查。曲长先取包里记录的 `secForMusicScoreMaker`，为 0 时（Sonolus 包）取已加载音乐测得的长度减去前置空白（`AudioLengthMs / 1000 − fillerSec`）。两者都没有时不检查，由 Live 夹到歌曲范围内。用例 `PracticeInterfaceTests.AClipIsCheckedAgainstTheMusicWhenThePackageRecordsNoLength`。
- `X-G5` 已补：`VirtualListView.SetItemCount` 在布局没变时原地重绑：仍在屏上的格子先 release 再 bind，但不停用、不回池、不再启用；只有移出可见范围的格子回池。视口尺寸变了才走原来的整体 `Rebuild`。用例 `VirtualListViewTests.NewItemsRefillTheCellsOnScreenWhereTheyStand`：换数量后同一批格子留在原位、从未触发 `OnDisable`、每格 release 一次。`LibrarySmokeTests` 31 条通过。
- 新发现 13 `R-G-g1` 已修：按 ID 的 quick search 翻满 5 页没找到时，再用谱面标题搜一次（标题等于 ID 或谱面名时跳过）。两次都翻满才记“未知”，任一次读完全部页都没找到就记未上架。短 ID 被大量其他谱面淹没的情况，“检查”现在能定下来。用例 `ServerChartImportTests.ALevelAShortIdBuriesIsFoundByItsTitle`：ID 搜 5 页都没有，标题第 1 页找到，判为已上架；原 `APublicationCheckStopsAfterAFewPagesAndLeavesItUnknown`（无标题）照旧只发 5 次请求、记未知。
- `R-G-g2` 改判为接受风险：整页同帧构建仍在，真机 42–58 ms 超出 25 ms 预算。分帧构建要改页面装配顺序，这轮不做。

### H 编辑器/截图/工具

- `R-H-g1` 已补 bot 侧：`valid_rating` 对整数直接比较，不再转 float，超长整型返回 false，不抛 `OverflowError`。本地核对了 `10**400`、`-10**400`、`inf`、`nan`、`True`、`"25"`、`1e308`、上限和上限 + 1。
- `R-H-g3` 已补：
  - 去掉 rank-add 的 `ranked-list` 并发组。GitHub 的并发组只保留一个等待中的运行，第三个批准会顶掉第二个。现在每次批准各自跑：从 `ranked/pending` 当前提交（合入 dev）开始加名单、提交、推送；推送被拒说明别的批准先推了，就从对方的提交重来，最多 6 次。都失败时在 issue 留言请重新加标签，不再静默丢失。
  - 两个批准同时发现没有 PR 时，后一个 `gh pr create` 失败后改为查已有的 PR。
  - 顶层的按 issue 并发组按事件分开：检查（opened/edited）一组，每个标签各一组。改前同一 issue 的编辑事件、bot 自己加的 needs-info 标签都可能顶掉等待中的批准。
  - YAML 用 PyYAML 解析通过，脚本 `bash -n` 通过，没有在 GitHub 上实跑。
- 新发现 11 `BOT_LOGIN` 已改：读环境变量 `ISSUE_BOT_LOGIN`，未设时仍是 `github-actions[bot]`；workflow 顶部注释写明换 token 时要设它。补充一点：派发 structure/editmode-tests 用的是 `workflow_dispatch`，`GITHUB_TOKEN` 本来就能触发，`R-H-g3` 并不需要换 PAT。
- 新发现 10 `R-H-g4` 已补：输出目录的 `CreateDirectory` 移进 setup 的保护，失败时所有镜头记失败并照常结束运行。收尾的 `LeaveLive` 改走 `Protected`，抛出只记日志，运行照常结束、报告照常写出。
- 新发现 12 `X-H3` 已修：`CaptureFrame` 的 `EncodeToPNG` 和写盘放进 `try`，`Destroy(texture)` 放进 `finally`；宽高在销毁前取出，供报告使用。`ScreenshotSequenceTests` 14 条通过。

### 跑测试时发现的

- `ClipsScreen.OnDestroy` 没有 `Dispose` 提示条（其他页面都有）。提示条的 LitMotion 动画在页面销毁后继续回调，访问已销毁的 `CanvasGroup` 抛 `MissingReferenceException`。`LibrarySmokeTests` 全组跑时，`WebChartShowsBothSourceLinksAndCanPrepareALegacyChartForDan` 因一条来自 `UiToast` 动画回调的这种异常失败，该用例本身不建提示条。在建提示条的页面里只有 `ClipsScreen` 不释放它，所以判断异常来自前面用例留下的剪辑页（没有逐个用例二分确认）。补了 `_toast?.Dispose()` 后，该用例单独跑和全组 31 条都通过。

## 三、测试

只跑了与改动相关的测试类，未跑全量（项目规则只在升版本号或用户要求时跑全量）：

- EditMode：`FrictionFlickTailArmingTests`、`FlickTailJudgeTests` 等判定类、`PracticeInterfaceTests`（53）、`PlayerProfileStoreTests`（30）、`ShopPageTests`（18）、`UiThemeTests`（6）、`MaterialPackStoreTests`（55）、`MaterialPackConfigurationTests`（36）、`VirtualListViewTests`（5）、`ServerChartImportTests`（57）、`MedalPickerTests`（10）、`AndroidBackupPickerTests`（1）、`ScreenshotSequenceTests`（14），全部通过。
- PlayMode：`LibrarySmokeTests`（31，含整曲练习、片段练习、跳过前奏/尾奏和 `WebChartShows…`）、`MedalPickerStepTests`（2）、`LiveDemoHandoffTests`（1）、`MaterialPack*`（28）、`ReviewInteractionTests`（2）、`SonolusBrowseTests`（4）、`ProfileHistoryInteractionTests`（4）、`AchievementInteractionTests`（6）、`HiddenCanvasTests`（3），全部通过。
- 静态检查：`verify-structure.ps1 -CheckAssemblies -RequireNoEmptyDirectories` 通过。`verify-coding-standards.ps1` 对改动文件报的 23 条都在已提交的旧行上，本轮没有新增。

## 四、仍需人工或真机核对

- `X-G1`：选择器结果在 `received` 之后丢失的路径无法人为制造。至少要在新包上真机走一遍导入曲包、导入/导出备份，确认 `TakeOutcome` 正常。本轮没有重新出包。
- `R-B-g4`：舞台和动态背景同开时的真机帧时。
- `X-D5`：从服务器详情页开局、结算返回那一帧的真机耗时。
- 第一轮列出的听感与外观项（`R-I9`/`R-B-g2` 听感、`X-B2` 2DMV 暂停恢复、`X-E1`/`R-E-g5` 换主题、禁暂停段位失焦）不变。

## 五、第三轮补修（回应复核第五节）

复核第五节判定第二轮 25 条确认、3 条部分修复。三条都已补，附带处理了几条确认项里提到的残余。

- `X-D10` 已补：用一次性 EditMode 探针实测了缓存大小（跑完已删）。逐档位按各自实际拥有的图层渲染，在四个页面用到的徽章尺寸（58、118、148、260，对应密度 96、192、224、416）上各渲染一遍，合计 13.4 MB（0.46 + 1.84 + 2.50 + 8.64 MB）。复核方的“约 14 MB”成立。原注释的 39 MB 是按最大一档乘以档位数估的，高估了。`RankingCrests` 注释改为“约 14 MB，实测 13.4 MB”，并写明各尺寸的分项。
- `X-G1` 已补齐复核指出的三处：
  - 插件按接收对象记每次选取的状态：复制中为 `received`，完成后为结果，直到游戏取走；游戏放弃后记为已放弃。游戏不论是否收到消息，每秒问一次 `Poll`。`received` 消息丢失时，轮询照样拿到复制中，不会在 5 s 宽限后误判为取消；宽限到点前还会再问最后一次。
  - `received` 之后加了截止：复制超过 `COPY_DEADLINE_SECONDS`（600 s）判为失败，提示“复制文件超时，请重试”，不再无限等待。600 s 是给云端提供方的大曲包留的余量。
  - 结果表与放弃路径配成一对：放弃时（宽限超时或复制超时）调 `Abandon(接收对象)`。复制还在跑的，之后完成时直接删掉自己复制出的临时文件，不入表、不发消息；已入表但没取走的结果连文件一起删。正常交付后 `finally` 调 `Forget`，只清表、不删文件（文件归调用方）。`Abandon` 也只清属于这个接收对象的 `pending`。
  - 不夺焦点的情况：轮询不依赖焦点，只要游戏在跑就会取到结果。焦点从未回来时宽限计时不开始，但结果一旦入表照样能取到。
  - 用例：`AndroidBackupPickerTests` 新增 4 条，用替换的时钟和插件桩驱动 `Tick`。①两条消息都丢失时，轮询先拿到复制中、10 s 后不判取消，再拿到文件路径。②焦点回来 5 s 无结果时，放弃前多问一次，判取消并调 `Abandon`。③复制超时判 `IOException` 并调 `Abandon`。④消息和轮询给出同一个结果时只认一次，完成后不再轮询。
  - Java 用 javac `-Xlint:all` 编译通过，无警告。真机仍未复测，列在第四节。
- `R-H-g1` 已补段位侧：`inspect_dan` 对解析结果先确认是对象。`null`、数组、数字、字符串都按“分享文本不完整或被改动过”处理；`style` 不是对象时当作空；嵌套过深的 JSON（`RecursionError`）也按损坏处理。谱面检查的 `read_level` 和读评论记录的 `reviewed` 一并捕获 `RecursionError`。本地核对了 9 种畸形输入，都返回提示，不抛异常。

顺带处理的残余：

- `R-H-g3`：与 dev 合并冲突时在 issue 留言说明，不再裸 `exit 1`。空提交不会卡住：`git commit` 失败后推送是空操作，照常留言。
- 新发现 11：三个调用 bot 的步骤都透传 `ISSUE_BOT_LOGIN: ${{ vars.ISSUE_BOT_LOGIN }}`。仓库变量未设时为空串，bot 回落 `github-actions[bot]`。
- 新发现 10：`TrySaveReport` 改为捕获所有异常（非法路径、序列化失败等），运行照常结束，`_onDone` 照常拿到内存里的报告。

维持不改的残余：

- `X-E1` 落在首页第 0 页是有意的：重建期按返回等同于从商店返回，去向一致。
- `R-G-g1` 最坏请求数从 5 翻到 10，只发生在 ID 搜满 5 页仍没找到的谱面上；没有做负缓存，因为“检查”就是要重新问。
- `X-G3` 中没加载过音频的 Sonolus 包不校验：没有可信的曲长，仍由 Live 夹到歌曲范围内。

本轮测试：EditMode `AndroidBackupPickerTests`（5）、`ScreenshotSequenceTests`（14）通过；本轮改动文件 `verify-coding-standards` 0 条；bot 改动用 Python 本地核对，YAML 用 PyYAML 解析通过。

## 六、第四轮补修（回应复核第六节）

- `R-H-g3` 已补：复核说得对，Actions 的 `run` 以 `bash -e` 执行，裸 `git commit` 遇到空提交会直接中止，推送和留言都到不了。现在 `git add` 之后先 `git diff --cached --quiet` 判空：分支上已有同一条目（例如重复批准）时，视为已在 PR 里，跳过提交和推送，照常在 PR 和 issue 留言。脚本 `bash -n` 通过；在临时仓库里用 `bash -e` 模拟了“无改动”分支，走到跳过，没有中止。
- 两条残余顺手处理：
  - `TrySaveReport` 的日志改为输出完整异常，带堆栈。
  - `RankingCrests` 注释里的实测值统一写成 MiB（13.4 MiB，分项也用 MiB）；“约 14 MB”是十进制概数，与复核方的 14.10 MB 一致。
- 维持不改：`X-G1` 的放弃判定仍由焦点回来后计时触发。这是“选择器关掉却没有任何回音”的唯一信号：游戏不在前台时 Update 不跑，焦点不回来就没有“已经关掉”的依据。取结果本身不依赖焦点。

本轮测试：EditMode `ScreenshotSequenceTests`（14）通过（编辑器脚本编译）。

## 七、结案后

复核第七节结案（确认 126、部分 0）。按其最后一条残留补了一行防御：跳过提交且没有开启的 PR 时（条目已合入 dev），`$url` 为空，改为直接在 issue 留言“已经在收录名单里，不需要新的 PR”并结束，不再执行 `gh pr comment ""`。
