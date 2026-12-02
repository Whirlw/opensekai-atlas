# 代码审查修复复核（2026-12-02）

对象：[修复汇报](code-review-2026-12-02-fix-recheck.md)里的 139 条。方法：原 24 位审查员按模块逐条回工作区源码核对（`git diff` + 源码 + 测试源码），每条独立判定，静态核对，不运行 Unity/构建/测试。

## 一、结论

| 判定 | 条数 |
| --- | ---: |
| 确认修复 | 112 |
| 部分修复 | 17 |
| 未修复 | 9 |
| 无法静态确认 | 1 |
| **合计** | **139** |

> 下表是第一轮结果；第二轮复核与累计结论见第五节。

- 未修复的 9 条里，8 条是汇报中已声明并接受理由的 DEFER / NO-CHANGE / NOT-A-DEFECT，1 条是**声称 DONE 但实际未修**：`R-E-g6`（兑换记录预览仍全部重画）。
- 两条严重：`R-S1` 确认修复；`R-S2` **部分修复**——等级已改为 `CalcNoteResult(target)`，但 `FrictionFlickNote.cs:116` 仍用 `HasVisualLatency` 决定是否立即结算，掉帧 ≥125 ms 时同一次早划仍可能 Perfect vs Miss。
- 声称与实测不符的 13 条：9 条 TESTED 实为部分（`R-S2`、`X-A11`、`X-D4`、`R-F-g7`、`R-G-g2`、`X-G1`、`X-G3`、`X-G5`、`R-H-g1`），3 条 DONE 实为部分（`R-C-g5`、`X-E6`、`R-H-g3`），1 条 DONE 实为未修（`R-E-g6`）。

| 模块 | 确认 | 部分 | 未修 | 无法 |
| --- | ---: | ---: | ---: | ---: |
| A Live 判定/时间轴/练习 | 9 | 3 | 6 | 0 |
| B Live 视图/音频/特效 | 13 | 2 | 1 | 0 |
| C 素材包 | 19 | 2 | 1 | 0 |
| D 档案/开局/段位/结算 | 14 | 2 | 0 | 1 |
| E 成就/个人页/商店/主题 | 15 | 1 | 1 | 0 |
| F 奖牌 | 14 | 1 | 0 | 0 |
| G 首页/曲库/服务器/剪辑 | 13 | 4 | 0 | 0 |
| H 编辑器/截图/工具 | 15 | 2 | 0 | 0 |

## 二、未闭环条目（27）

| ID | 声称 | 复核 | 说明 |
| --- | --- | --- | --- |
| `R-S2` | TESTED | 部分修复 | 等级对齐；`FrictionFlickNote.cs:116` 仍按 `HasVisualLatency` 决定立即结算，掉帧 ≥125 ms 时结果可变 |
| `X-A7` | PARTIAL | 部分修复 | `SetRate` 已修；seek 仍每次 `SetupScore` 重置 HUD（节流 0.1 s），Restart-in-Resting 不可达 |
| `X-A11` | TESTED | 部分修复 | 标记上限 64 已修但无用例；`ContainsControl` 仍吞判定线上的触点；「练习不进 Finish」与 `Practice.cs` 矛盾 |
| `R-A-g2` | DEFER | 未修复（延后） | 练习终点截断需给 BGM 之后一个墙钟，属练习传输设计改动 |
| `R-A-g3` | DEFER | 未修复（延后） | 每首约 100 KB；窄快照要冻结所有视图读取的判定字段，风险大于收益 |
| `X-A2` | NO-CHANGE | 未修复（接受） | 暂停保留、正常结束等 `!HasPendingVisuals`、失败走 `PresentAfterFailure`；attempt 结束丢队列可接受 |
| `X-A6` | NO-CHANGE | 未修复（接受） | 静止按住的触点时间戳本就陈旧，帧时间才是接触参照 |
| `X-A8` | NOT-A-DEFECT | 未修复（理由不成立） | `ChartToAudioTime` 只加 filler，不碰 `audioAdvance`；`EndSeconds` 混域，结算/outro 最多偏 500 ms |
| `X-A12` | NO-CHANGE | 未修复（接受） | 无泄漏成立，但 demo 每轮重建的分配 churn 未消解 |
| `R-B-g4` | PARTIAL | 部分修复 | `DisableMovieMode` 已移出每帧，每帧整机渲染仍在；缺「舞台 + 动态背景」真机数据 |
| `X-B9` | DEFER | 未修复（延后） | 预算内；抛异常路径经复核算术确认不可达，按需生成属重构 |
| `X-B10` | DONE | 部分修复 | 绑定/LINQ/1 帧分支成立；AudioListener 不成立（prefab 0 个）；bounds 无法静态确认 |
| `R-C-g3` | DEFER | 未修复（延后） | 六个写入口仍同帧同步；`g6` 又加 fsync + 孤儿扫描，风险略增 |
| `R-C-g5` | DONE | 部分修复 | 逐类超预算处理对，但 `Uninstall` 后整体 `Validate` 的 96 MB 合计仍可拒卸载，确认框无提示，无 fixture |
| `X-C5` | PARTIAL | 部分修复 | 只丢指向被停用组的 pin；逐槽编辑界面仍缺，文档已如实改写 |
| `X-D4` | TESTED | 部分修复 | 主线程整首解码已消除（stream）；首曲前逐首全量复制曲包仍在 |
| `X-D10` | PARTIAL | 部分修复 | 覆盖与一次性断言到位；crest 仅改注释，实际约 39 MB 而非 30 MB |
| `X-D5` | NO-CHANGE | 无法静态确认 | 未改代码；42–58 ms 能否接受需真机；「没有空闲帧」只对曲库路径成立 |
| `R-E-g6` | DONE | **未修复** | `_shown` 与 `ShopPreview._drawn` 等价，按索引绑定，整体位移后仍全部重画；应按 `purchase.Id` 绑行 |
| `X-E6` | DONE | 部分修复 | `look == null` 守卫不可达（`UiThemeCatalog.Find` 抛 AOORE），静态构造仍可能炸整页 |
| `R-F-g7` | TESTED | 部分修复 | 分步打开/真实长按/分步中销毁已钉住；滚动抑制与 `Warm` 预热仍零用例 |
| `R-G-g2` | TESTED | 部分修复 | 预热与分帧压平已移除；整页同帧构建仍在，真机 42–58 ms 仍超预算，应标「接受风险」 |
| `X-G1` | TESTED | 部分修复 | 看门狗/`Abandon` 已加；结果仍在复制线程 `UnitySendMessage`，`_received` 会关看门狗，丢失即永久等待 |
| `X-G3` | TESTED | 部分修复 | 只修「选取片段」；开局/保存走 `TryRead` 不传曲长，且长度取 `secForMusicScoreMaker`（Sonolus 包为 0） |
| `X-G5` | TESTED | 部分修复 | 200 ms 防抖把 N 次变 1 次；`VirtualListView` 未改，单次搜索仍整屏重绑 |
| `R-H-g1` | TESTED | 部分修复 | 游戏侧逐条 try 已修；bot 的 `valid_rating` 对超长整型 rating 抛 `OverflowError`，`check` 崩且不回复 |
| `R-H-g3` | DONE | 部分修复 | `concurrency` + 单 PR 已加；连续批准 ≥3 时中间那次被取消，名单不写、issue 无提示 |

## 三、复核中新发现（不在 139 条）

1. **`SongPackageSource` 句柄泄漏（C，新引入）**：`SongPackageSource.cs:80` 的 `JsonTextReader` 未关（`CloseInput` 默认 false），全库重扫会漏数百个句柄，一行可修。
2. **`R-C-g8` 只修一半（C）**：`PackMedia.cs:117` 命中缓存前仍先 `LoadAsset<Sprite>`，AB 计数 +1，bundle 仍不卸载。
3. **`R-I2` 误判（D）**：`IsDamagedHistoryLine` 先看 U+FFFD，会把「能解析但标题含 U+FFFD」的记录当损坏跳过；导出后清空会永久丢这条。
4. **`R-I4` 指针文件缺失不回落（D）**：`SongPackageStorage.cs:36` 在 active 文件缺失时直接回根目录、不试 previous，第二次换代后断电可静默丢历史。
5. **`X-D1` 详情页矛盾（D）**：失败局在首页计「次游玩」，曲库详情页仍显示「还没有游玩记录」（`LibraryDetailPanel.cs:557`）。
6. **`X-A1` 无用例且恢复不重建 RT（A）**：汇报标 TESTED，但 `Assets/Tests` 无 `LiveDemoController` 用例；恢复用 `paused._target`，页面若 `Release()` 过会渲染空纹理。
7. **`FlickTailJudge` 划速门限未缩放（A）**：`FlickTailJudge.cs:287-307` 按「距离/音乐秒」，1.5× 下尾划需要 1.5 倍真实手速。
8. **`R-E-g6` 同源残余（E）**：即使按 id 绑行，`ShopPreview` 的同对象短路也只在「同商品重绑」时生效，需与行复用一起改。
9. **`X-E1` 重建期返回键失效（E）**：`Update` 在 `_shopAfterRebuild` 时最前面 return，约 3–10 帧内返回键无效、只有相机底色。
10. **`R-H-g4` 只闭合 2/3（H）**：`ScreenshotDriver.cs:71` 的 `CreateDirectory` 与 `:302` 的 `LeaveLive` 仍在保护外，抛出会重现「白等 900 s」。
11. **`BOT_LOGIN` 硬编码（H）**：`issue_bot.py:36` 写死 `github-actions[bot]`，与 `R-H-g3` 的「换 token 触发 CI」互斥，换 PAT 后批准流程整体失效。
12. **`X-H3` 纹理泄漏（H）**：`CaptureFrame` 的 `Destroy(texture)` 不在 `finally`，写盘失败会漏一帧 4K 纹理（约 33 MB）。
13. **`R-G-g1` 不自愈（G）**：已上架但排在 quick search 第 6 页之后的谱面会被记为「未知」，且「检查」走同一条链不会自愈。
14. **`R-F-g2`/`R-F-g5` 覆盖缺口（F）**：场景钩子零断言；`Refresh` 绕过逐帧预算，一屏 16 块可能同帧重画。

## 四、方法与限制

- 24 位审查员只读核对，未运行 Unity、未跑测试；`TESTED` 的判定是「用例存在且断言覆盖所声称行为」，不等于实跑通过。
- 工作区有 160+ 个未提交文件，审查员只按分配到的条目核对相关 hunk；汇报里的真机/实跑数据按外部数据接受，未独立复现。
- 仍建议真机复核：`R-I9`/`R-B-g2` 听感、`X-B2` 2DMV 暂停恢复、`X-E1`/`R-E-g5` 换主题、禁暂停段位失焦、`G1(P1)` 的选择器超时路径。


## 五、第二轮修复复核（2026-12-02）

第二轮汇报见 [修复汇报（第二轮）](code-review-2026-12-02-fix-recheck-2.md)：针对本文第二节 27 条未闭环与第三节 14 条新发现。复核覆盖本轮真正改动或改判的 28 项（含顺带修的 `ClipsScreen` 提示条）：

| ID | 判定 | 说明 |
| --- | --- | --- |
| `R-S2` | 确认修复 | 等级统一取命中点，新增“先于 Miss 结算”分支；两条用例 3×2 组与 7 组断言到位 |
| `X-A11` | 确认修复 | 暂停菜单只命中直接子节点、标记上限有用例、Finish 不再被练习分支截住 |
| `X-A8` | 确认修复 | 去掉 `−audioAdvance`，与 `judging-design.md` 时间域一致；缺口是无用例 |
| `X-A1`（新 6） | 确认修复 | `PlayOn` 重建纹理、释放顺序修正，PlayMode 用例覆盖 Release/Destroy 两路 |
| 新 7（划速门限） | 确认修复 | 参考帧随倍率伸缩，1× 不武装/1.5× 武装有用例 |
| `X-B10` | 确认修复 | 撤回成立；绑定/LINQ/1 帧分支成立，bounds 仍无法静态确认 |
| 新 1（句柄） | 确认修复 | `StreamReader`/`JsonTextReader` 均 using；但原前提不成立（`CloseInput` 默认 true），属防御性收紧 |
| 新 2（`R-C-g8`） | 确认修复 | 缓存查询前移到 `LoadAsset` 之前，计数不再随预览增长 |
| `R-C-g5` | 确认修复 | 逐类 + 合计两段预算，确认框同源；无 fixture，但有现成构造方法 |
| 新 3（`R-I2`） | 确认修复 | 按字节严格解码，U+FFFD 不再误判；正反用例都在 |
| 新 4（`R-I4`） | 确认修复 | active 缺失回落 previous；新增 "pointer gone" 分支 |
| 新 5（`X-D1`） | 确认修复 | 详情页按 `PlayCount` 分支，快照 v4 闭环；正文未断言 |
| `X-D10` | **部分修复** | 注释 39 MB 仍高估：实际约 14 MB、最坏约 34 MB |
| `R-E-g6` | 确认修复 | 行按 `purchase.Id` 复用，旧行带预览下移；用例对 `Glyph/Preview` 的断言偏弱 |
| `X-E6` | 确认修复 | `Build` 返回 null，守卫可达；用例只反射调私有方法，未覆盖 `ShopCatalog` 跳过 |
| 新 9（`X-E1`） | 确认修复 | 重建分支前接管返回键；落点是首页第 0 页而非商店页，且无用例 |
| `R-F-g7` | 确认修复 | 滚动抑制与 `Warm` 预热均有真断言；注入点问题使删守卫仍可能绿 |
| 新 14（F） | 确认修复 | 场景钩子走真实 `sceneUnloaded`；`Refresh` 接逐帧预算（4 块/帧） |
| `X-G1` | **部分修复** | 结果表与 5 s 放弃路径不成对、`received` 后无截止、`received` 丢失/不夺焦点会误判 |
| `X-G3` | 确认修复 | 保存/开局/选取三路都传曲长；未加载音频的 Sonolus 包仍不校验 |
| `X-G5` | 确认修复 | `SetItemCount` 原地重绑，用例三条断言命中；整屏同帧仍在，缺真机数据 |
| 新 13（`R-G-g1`） | 确认修复 | 5 页 ID 搜不到再用标题搜一次；最坏请求 5→10 且无负缓存 |
| `ClipsScreen` 提示条 | 确认修复 | `OnDestroy` 补 `Dispose`，8 处 `UiToast` 均有释放 |
| `R-H-g1` | **部分修复** | rating 整数路径已好；段位 `inspect_dan` 的 `course["songs"]`/`style.get` 缺 dict 守卫，仍抛 `AttributeError` |
| `R-H-g3` | 确认修复 | 并发组拆分、重试基线正确、失败留言；merge 冲突/空提交仍裸 `exit 1` |
| 新 10（`R-H-g4`） | 确认修复 | `CreateDirectory` 有 catch-all、`LeaveLive` 走 `Protected`；非 IO 的报告写失败仍会跳过 `_onDone` |
| 新 11（`BOT_LOGIN`） | 确认修复 | 读 `ISSUE_BOT_LOGIN`，未设回落；workflow 未透传 env |
| 新 12（`X-H3`） | 确认修复 | 宽高先取、写盘进 try、`Destroy` 进 finally；无自动化覆盖 |

**本轮结果：确认 25 / 部分 3 / 未修复 0 / 无法确认 0。**

**累计（139 条）**：确认 123、部分 3（`X-D10`、`X-G1`、`R-H-g1`）、接受或未修 12、无法静态确认 1（`X-D5`）。另有 14 项新发现全部确认修复。

**仍然开着的**：`X-D10` 的注释数值、`X-G1` 的三处 Android 结果/超时路径、`R-H-g1` 的段位 dict 守卫；真机项（`X-G1` 实机、`R-B-g4` 舞台+动态背景、`X-D5` 服务器开局返回）未变。


## 六、第三轮补修复核（2026-12-02）

第三轮补修见 [修复汇报（第二轮）](code-review-2026-12-02-fix-recheck-2.md) 末尾第五节，针对本文第五节的 3 条未闭环与 3 条顺带残余：

| ID | 判定 | 说明 |
| --- | --- | --- |
| `X-D10` | 确认修复 | 注释改为「约 14 MB，实测 13.4 MB」并写分项；4 尺寸/6 档/逐档图层口径与代码一致，13.4 MiB 可逐层复算（十进制 14.10 MB）。残余：MiB/MB 混用、`_jobs` 未取缓冲未说明 |
| `X-G1` | 确认修复 | 状态机按接收对象记 `received`/结果/已放弃，`Poll` 每秒取、宽限前再问一次；600 s 复制超时判失败；放弃后 worker 删临时文件且不发消息；取结果不依赖焦点。4 条用例覆盖丢失/超时/最后一次询问/完成即停。残余：放弃仍只由焦点事件触发、无「不依赖焦点」直接用例、真机未复测 |
| `R-H-g1` | 确认修复 | `inspect_dan` 先确认 dict，`style` 非对象当空，`RecursionError` 三处捕获；离线 14 组畸形输入全部返回提示、零 traceback |
| `R-H-g3` | **部分修复** | merge 冲突已改为先留言再 `exit 1`；但「空提交不会卡住」不成立：`bash -e` 下裸 `git commit` 非 0 立即中止，`git push` 与留言都到不了。改法：提交前 `git diff --cached --quiet` 判空，或让 `rank_add` 输出 `changed=false` |
| `ISSUE_BOT_LOGIN` | 确认修复 | 三个 job 的步骤都透传 `${{ vars.ISSUE_BOT_LOGIN }}`，空串回落 `github-actions[bot]`；需用仓库变量而非 secret |
| `TrySaveReport` | 确认修复 | 无过滤 `catch (Exception)`，失败恒返回内存报告，`_onDone` 无条件调用；`Interrupt` 也改用它。残余：只打 `Message` 丢堆栈、`report.json` 写失败调用方看不出 |

**本轮结果：确认 5 / 部分 1。**

**累计（139 条）**：确认 125、部分 1（`R-H-g3`）、接受或未修 12、无法静态确认 1（`X-D5`）；14 项新发现全部确认修复。

**仍开着的**：`R-H-g3` 的空提交分支（一处 `git diff --cached --quiet` 即可）。其余为已接受的 DEFER/NO-CHANGE/风险项，以及只在真机上才能定的听感、2DMV、换主题、失焦、`X-G1` 实机导入、舞台+动态背景、服务器开局返回。


## 七、第四轮补修复核（结案）

第四轮补修见 [修复汇报（第二轮）](code-review-2026-12-02-fix-recheck-2.md) 第六节，针对本文第六节最后 1 条未闭环与 2 条残余：

| ID | 判定 | 说明 |
| --- | --- | --- |
| `R-H-g3` | 确认修复 | `git add` 后、`commit` 前用 `git diff --cached --quiet` 判空；跳过提交/推送但照常走 PR 与 issue 留言；`bash -e` 复刻中无改动分支 exit 0 且留言可达，有改动分支正常提交，重新加 approved 场景闭合。残留：跳过时若无开启 PR，`$url` 为空会让 `gh pr comment ""` 中止在 ✅ 之前，建议 url 空时改发 issue 留言 |
| `TrySaveReport` | 确认修复 | `+ error.Message` 改为 `+ error`（`Exception.ToString()`，类型+消息+完整堆栈）；catch 无过滤、仍返回内存报告、`_onDone` 照常 |
| `X-D10` 注释 | 确认修复 | 13.4 MiB = 14.10 MB 与逐层求和 14,098,184 B 自洽，分项 0.5/1.8/2.5/8.6 MiB 一致；`_jobs` 缓冲说明未补，按口径接受 |

`X-G1` 的放弃判定仍由焦点回来后计时：游戏不在前台时 `Update` 不跑，焦点是“选择器已关闭”的唯一信号；取结果本身不依赖焦点。该口径接受，不再改动。

**本轮结果：确认 3 / 部分 0。**

**最终累计（139 条）**：确认 **126**、部分 **0**、接受或未修 **12**、无法静态确认 **1**（`X-D5`）。14 项新发现全部确认修复。**审查与修复复核结案。**

剩余仅为真机/人工项：`R-I9`/`R-B-g2` 听感、`X-B2` 2DMV 暂停恢复、`X-E1`/`R-E-g5` 换主题、禁暂停段位失焦、`X-G1` 实机导入与超时、`R-B-g4` 舞台+动态背景帧时、`X-D5` 服务器开局返回耗时；另有 `R-H-g3` 的 url 空残留（一行防御）。



## 附录：139 条逐条判定

| ID | 模块 | 声称 | 复核 |
| --- | --- | --- | --- |
| R-S1 | A | TESTED | 确认修复 |
| R-S2 | A | TESTED | 部分修复 |
| R-A-g1 | A | DONE | 确认修复 |
| R-I3 | D | TESTED | 确认修复 |
| R-I2 | D | TESTED | 确认修复 |
| R-I4 | D | TESTED | 确认修复 |
| X-D2 | D | DONE | 确认修复 |
| R-I1 | A | TESTED | 确认修复 |
| R-I6 | E | TESTED | 确认修复 |
| R-I10 | G | TESTED | 确认修复 |
| R-I7 | C | TESTED | 确认修复 |
| R-I9 | B | DONE | 确认修复 |
| R-I8 | F | TESTED | 确认修复 |
| R-C-g11 | C | TESTED | 确认修复 |
| R-I12 | H | TESTED | 确认修复 |
| R-I13 | H | TESTED | 确认修复 |
| R-H-g1 | H | TESTED | 部分修复 |
| R-H-g2 | H | TESTED | 确认修复 |
| R-H-g3 | H | DONE | 部分修复 |
| X-H9 | H | TESTED | 确认修复 |
| R-A-g2 | A | DEFER | 未修复 |
| R-A-g3 | A | DEFER | 未修复 |
| X-A1 | A | TESTED | 确认修复 |
| X-A2 | A | NO-CHANGE | 未修复 |
| X-A3 | A | TESTED | 确认修复 |
| X-A4 | A | NO-CHANGE | 确认修复 |
| X-A5 | A | TESTED | 确认修复 |
| X-A6 | A | NO-CHANGE | 未修复 |
| X-A7 | A | PARTIAL | 部分修复 |
| X-A8 | A | NOT-A-DEFECT | 未修复 |
| X-A9 | A | TESTED | 确认修复 |
| X-A10 | A | TESTED | 确认修复 |
| X-A11 | A | TESTED | 部分修复 |
| X-A12 | A | NO-CHANGE | 未修复 |
| R-B-g1 | B | DONE | 确认修复 |
| R-B-g2 | B | DONE | 确认修复 |
| R-B-g3 | B | TESTED | 确认修复 |
| R-B-g4 | B | PARTIAL | 部分修复 |
| R-B-g5 | B | DONE | 确认修复 |
| R-B-g6 | B | TESTED | 确认修复 |
| R-B-g7 | B | TESTED | 确认修复 |
| X-B1 | B | TESTED | 确认修复 |
| X-B2 | B | DONE | 确认修复 |
| X-B3 | B | DONE | 确认修复 |
| X-B4 | B | DONE | 确认修复 |
| X-B7 | B | DONE | 确认修复 |
| X-B8 | B | TESTED | 确认修复 |
| X-B9 | B | DEFER | 未修复 |
| X-B10 | B | DONE | 部分修复 |
| R-C-g1 | C | TESTED | 确认修复 |
| R-C-g2 | C | DONE | 确认修复 |
| R-C-g3 | C | DEFER | 未修复 |
| R-C-g4 | C | TESTED | 确认修复 |
| R-C-g5 | C | DONE | 部分修复 |
| R-C-g6 | C | TESTED | 确认修复 |
| R-C-g7 | C | TESTED | 确认修复 |
| R-C-g8 | C | DONE | 确认修复 |
| R-C-g9 | C | DONE | 确认修复 |
| R-C-g10 | C | TESTED | 确认修复 |
| X-C1 | C | DONE | 确认修复 |
| X-C2 | C | DONE | 确认修复 |
| X-C3 | C | DONE | 确认修复 |
| X-C4 | C | TESTED | 确认修复 |
| X-C5 | C | PARTIAL | 部分修复 |
| X-C6 | C | DONE | 确认修复 |
| X-C7 | C | TESTED | 确认修复 |
| X-C8 | C | TESTED | 确认修复 |
| X-C9 | C | DONE | 确认修复 |
| X-C10 | C | PARTIAL | 确认修复 |
| R-D-g1 | D | TESTED | 确认修复 |
| R-D-g2 | D | DONE | 确认修复 |
| R-D-g3 | D | DONE | 确认修复 |
| R-D-g4 | D | DONE | 确认修复 |
| X-D1 | D | TESTED | 确认修复 |
| X-D3 | D | TESTED | 确认修复 |
| X-D4 | D | TESTED | 部分修复 |
| X-D5 | D | NO-CHANGE | 无法静态确认 |
| X-D6 | D | TESTED | 确认修复 |
| X-D7 | D | NO-CHANGE | 确认修复 |
| X-D8 | D | TESTED | 确认修复 |
| X-D9 | D | DONE | 确认修复 |
| X-D10 | D | PARTIAL | 部分修复 |
| R-E-g1 | E | DONE | 确认修复 |
| R-E-g2 | E | DONE | 确认修复 |
| R-E-g3 | E | TESTED | 确认修复 |
| R-E-g4 | E | DONE | 确认修复 |
| R-E-g5 | E | DONE | 确认修复 |
| R-E-g6 | E | DONE | 未修复 |
| R-E-g7 | E | DONE | 确认修复 |
| R-E-g8 | E | DONE | 确认修复 |
| X-E1 | E | DONE | 确认修复 |
| X-E2 | E | TESTED | 确认修复 |
| X-E3 | E | TESTED | 确认修复 |
| X-E4 | E | TESTED | 确认修复 |
| X-E5 | E | DONE | 确认修复 |
| X-E6 | E | DONE | 部分修复 |
| X-E7 | E | DONE | 确认修复 |
| X-E8 | E | TESTED | 确认修复 |
| R-F-g1 | F | TESTED | 确认修复 |
| R-F-g2 | F | TESTED | 确认修复 |
| R-F-g3 | F | DONE | 确认修复 |
| R-F-g4 | F | TESTED | 确认修复 |
| R-F-g5 | F | TESTED | 确认修复 |
| R-F-g6 | F | TESTED | 确认修复 |
| R-F-g7 | F | TESTED | 部分修复 |
| X-F1 | F | TESTED | 确认修复 |
| X-F2 | F | DONE | 确认修复 |
| X-F3 | F | TESTED | 确认修复 |
| X-F4 | F | TESTED | 确认修复 |
| X-F5 | F | DONE | 确认修复 |
| X-F6 | F | TESTED | 确认修复 |
| X-F7 | F | TESTED | 确认修复 |
| R-G-g1 | G | TESTED | 确认修复 |
| R-G-g2 | G | TESTED | 部分修复 |
| R-G-g3 | G | DONE | 确认修复 |
| R-G-g4 | G | DONE | 确认修复 |
| R-G-g5 | G | DONE | 确认修复 |
| R-I11 | G | TESTED | 确认修复 |
| X-G1 | G | TESTED | 部分修复 |
| X-G2 | G | TESTED | 确认修复 |
| X-G3 | G | TESTED | 部分修复 |
| X-G4 | G | DONE | 确认修复 |
| X-G5 | G | TESTED | 部分修复 |
| X-G6 | G | TESTED | 确认修复 |
| X-G7 | G | TESTED | 确认修复 |
| X-G8 | G | TESTED | 确认修复 |
| X-G9 | G | TESTED | 确认修复 |
| X-G10 | G | TESTED | 确认修复 |
| R-H-g4 | H | TESTED | 确认修复 |
| R-H-g5 | H | TESTED | 确认修复 |
| R-H-g6 | H | DONE | 确认修复 |
| X-H1 | H | TESTED | 确认修复 |
| X-H2 | H | DONE | 确认修复 |
| X-H3 | H | TESTED | 确认修复 |
| X-H4 | H | TESTED | 确认修复 |
| X-H5 | H | DONE | 确认修复 |
| X-H6 | H | DONE | 确认修复 |
| X-H7 | H | TESTED | 确认修复 |
| X-H8 | H | TESTED | 确认修复 |






