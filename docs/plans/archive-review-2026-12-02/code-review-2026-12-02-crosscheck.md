# 代码审查交叉复核（2026-12-02）

同一基线（`c8a4891b..af6b4f73`）上有两份独立审查：

- **我方**：24 份审查报告（每模块 3 名互不可见的审查员），原文在 `.review/findings/`，范围与去重口径见 `.review/report.md`。
- **对方**：汇总在[对方报告](code-review-2026-12-02.md)，66 条（2 严重 / 13 重要 / 51 一般），原始报告在 [archive-review-2026-12-02/](README.md)。

本文件记录**差集**、三轮交叉复核与监控状态，不重复两份报告里已有的完整论证。审查全部为静态核对，没有运行 Unity、构建或真机。

## 一、方法与轮次

按「一条问题只派给一个复核人」执行，共三轮：

1. **第 1 轮（已完成）**：我方复核**仅对方查出**的 41 条（第三节）。判定三档：同意 / 部分认同 / 不认同；内部冲突标「分歧」。
2. **第 2 轮（已完成）**：对方复核**仅我方查出**的 78 条（第四、四之二节），并回应第三节里我方「部分认同/分歧」的 13 条（三之二节）。
3. **第 3 轮（已完成）**：对方确认 `B5` 关闭、`E5` 一致。对方在第 2 轮提出的 2 条「不认同」为 `B5` 与 `G1(P1)`：`B5` 关闭，`G1(P1)` 降为 P2（待真机）。

对方条目里 `I5`（删除游玩记录会撤销已兑换商品）已由项目方确认为有意设计，从第 1 轮剔除，不计入统计。

## 二、统计

| 模块 | 对方条目 | 双方共有 | 仅对方查出 | 仅我方查出（按主题合并） |
| --- | ---: | ---: | ---: | ---: |
| A Live 判定、时间轴、练习 | 6 | 4 | 2 | 12 |
| B Live 视图、音频、特效 | 8 | 1 | 7 | 8 |
| C 素材包 | 12 | 7 | 5 | 10 |
| D 档案、开局、段位、结算 | 7 | 3 | 4 | 10 |
| E 成就、个人页、商店、主题 | 9 | 3 | 6 | 8 |
| F 奖牌 | 8 | 2 | 6 | 7 |
| G 首页、曲库、服务器、剪辑 | 7 | 3 | 4 | 10 |
| H 编辑器、截图、工具脚本 | 8 | 1 | 7 | 9 |
| **合计** | **65** | **24** | **41** | **74** |

对方 66 条剔除 `I5` 后 65 条，与本表 24 + 41 对齐。

第 2 轮由对方复核我方 78 条：**同意 44、部分认同 32、不认同 2**（`B5` 与 `G1(P1)`）。第 3 轮后：`B5` 关闭、`E5` 双方一致、`G1(P1)` 降为 P2（待真机）；`B6`、`F7`、`H1` 并入共有项。**当前待办 74 条**（78 − B5 − B6 − F7 − H1）。

## 三、仅对方查出（第 1 轮复核）

> 条目文字是对方报告的缩写；级别沿用对方评级。修改意见是「改哪里、怎么改」，不重复对方已写的论证。第 2 轮对方对其中 13 条提出回应，**最终口径以「三之二」为准**，本节保留第 1 轮判定作过程记录。

### A. Live 判定、时间轴、练习

| # | 级 | 条目 | 复核 | 修改意见 |
| --- | --- | --- | --- | --- |
| A1 | 重要 | 完美模式下，最后一个音符判成 Perfect 以下时仍按「完成」结算 | **部分认同**：机制成立；但“最后一键那一帧”不成立——走谱在 `OnInput` 之前且游标只在音符 `Done` 后前进。可达路径是游标已尽、尚未结算的长条内部点本帧判 Miss | `LiveLogic.ApplyFrameOutcome` 在置 `Result = 3` 之前先查 `Session.PerfectBroken`；补一条「长条内部点 Miss + 完美模式」用例 |
| A2 | 一般 | 练习片段在时间线终点立即切走，带音频延迟/判定偏移时末段 `(L+J)×倍率` 内的音符判不到 | **同意**：`PracticeTransport` 用 `ChartToAudioTime(end)` 夹时钟，判定跑在 `end + LogicClockOffset`；普通 Live 有 `lastJudgement` 补偿，练习边界没有 | 片段终点计算把 `LogicClockOffset` 计入，或在切 pass 前允许末段结算完；补 1.5× 与带延迟的终点用例 |

### B. Live 视图、音频、特效

| # | 级 | 条目 | 复核 | 修改意见 |
| --- | --- | --- | --- | --- |
| B1 | 重要 | 普通谱自动播放时，长条持续音完全不响 | **同意**：`LongTapEffectView.cs:236` 的 `!_autoplay` 守卫；普通谱 `ConnectorSounds` 为空，`PlayHoldLoop` 无其它调用方 | 去掉 `!_autoplay`，只对由 `NativeConnector` 发声的条跳过；补一条自动播放长条音用例 |
| B2 | 一般 | `LiveViewExt.OnUpdate` 每帧闭包 + `LiveFrontView` 每次判定新建 `Func<bool>` | **部分认同**：分配存在，但替换掉的 2 参重载同样捕获，净增量不是“新增每帧分配” | 缓存 views 回调与判定委托，避免每判定新建；顺带把 `:427` 行号改为 `:428` |
| B3 | 一般 | 每种打击音第一次响时在判定帧主线程读整段 PCM 并重采样 | **部分认同**：读+重采样与 `NoteAudioBus` 懒创建属实；“解码”不成立，`live/tap_se` 核心 cue 已预解码 | 开局预热 `NoteAudioBus` 并预取首个 cue；保留懒创建但移到加载段 |
| B4 | 一般 | 准度条一律按 Normal 窗口分档；trace/connection 接触时刻被当输入偏差 | **同意**，且更严重：`_edges` 只在 `Create` 时快照，`PracticeWindowScale` 变速后整条边界过期；before/after 不对称也被压平 | 按音符族取窗口；`PracticeWindowScale` 变化时重建 `_edges`；trace/connection 不计入输入偏差 |
| B5 | 一般 | 视频播放失败退回静态背景，跳过玩家选的商店舞台 | **同意**：`SetupStaticBackground` 走 `TrySetupComposition(null)`，舞台材质与 `AddFloor` 都不执行 | 回退时保留 `_composition`/舞台，仅在无舞台时用静态背景；补视频失败用例 |
| B6 | 一般 | 局中切换音频设备后，按住中的长条循环音一直无声 | **同意**：`NoteAudioBus.AudioChanged → StopAll`，而 `SoundRequested` 只由松手清除，没有复位入口 | `AudioChanged` 后清 `SoundRequested` 或重建循环音；补一条切换设备用例 |
| B7 | 一般 | `LocalLogs` 每次 Flush 重写整个文件，开销随保留行数增长 | **同意**（补正：Flush 在 timer 线程且有 `_dirty` 门控） | 改增量 append + 轮转；该文件属 `Shared/Diagnostics`，由 G/H 线负责人跟进 |

### C. 素材包

| # | 级 | 条目 | 复核 | 修改意见 |
| --- | --- | --- | --- | --- |
| C1 | 一般 | 包图标按原尺寸（最大 2048²）在主线程解码并一直保留 | **同意**（“同一帧连解多张”是可能而非必然） | 图标按显示尺寸解码并设缓存上限；批量解码排队到帧预算内 |
| C2 | 一般 | ZIP 的 256 项上限要等中央目录物化之后才检查，OOM 不在捕获范围 | **部分认同**：顺序与捕获缺口成立；“几百 MB”是上界，33 MiB 归档把峰值压到百 MB 量级 | 构造 `ZipArchive` 前先读 EOCD/条目数并拒绝超限；`RunImport` 捕获 OOM 并回报 |
| C3 | 一般 | 卸载时重新校验预算，后备组顶上来超预算导致卸载被拒，确认框无提示 | **同意**；补充：预设模式下还会校验未被使用的混搭 | 卸载只校验使用中的混搭；确认框提前展示预算冲突与将被替换的后备组 |
| C4 | 一般 | 卸载后旧版本目录要等下一次任意写入才删 | **同意**，且更严重：`CollectOrphans` 把卸载前的 `.bak` 当保留集，跨重启也不回收 | 保留集不要包含卸载前的 `.bak`；在下次启动做一次孤儿回收 |
| C5 | 一般 | 主索引与 `.bak` 双损坏时没有恢复入口，导入也被封死 | **同意**：构造函数重抛后写入全封，导入本可作修复手段 | 提供“重置索引/从备份恢复”入口；导入流程允许在双坏时重建空索引 |

### D. 档案存储、开局、段位、结算

| # | 级 | 条目 | 复核 | 修改意见 |
| --- | --- | --- | --- | --- |
| D1 | 重要 | 删除记录或导入备份时，新一代还没落盘就删掉旧一代 | **部分认同**：顺序与无 fsync 成立；断电后果无法静态证明，但指针指向缺 `PlayHistory.jsonl` 的目录后会抛异常且无恢复路径 | 新代文件与目录 fsync 后再切指针；旧代延迟一代删除；指针失效时回落上一代 |
| D2 | 一般 | 关闭曲间休息的段位，换曲期间没有遮罩也没法放弃 | **同意**（“没法放弃”只在换曲瞬间与“休息关闭 + 禁止暂停”组合下成立） | 换曲阶段无论是否显示休息都保留遮罩与放弃入口 |
| D3 | 一般 | 确认导入并已换代后金币对账抛 IO，界面却说「本机档案保持原样」 | **同意**：`ConfirmImport` 先 `ActivateHistory` 再 `ReadCoins` | 先 `ReadCoins` 再换代；失败提示按实际状态（已换代/未换代）区分 |
| D4 | 一般 | 段位编辑器选一首没算过哈希的歌时，主线程对整首音频做 SHA-256 | **同意** | 哈希移到后台并给进度；或选曲时只登记待算、开局前再算 |

### E. 成就、个人页、商店、主题

| # | 级 | 条目 | 复核 | 修改意见 |
| --- | --- | --- | --- | --- |
| E1 | 重要 | 存档主题 id 不在当前主题表里时，打开商店会无限重建首页 | **同意**，且更严重：重建循环里 `PrepareHomePage` 抛异常后 `Update` 后半段（含返回键）整段跳过，`_navigating` 卡死形成软锁；“恢复备份触发”不成立（备份不含设置） | 读取主题时未知 id 回落默认并写回；比较用 `Find(id)?.Id`；重建守卫改为跨实例的静态/单次标志 |
| E2 | 一般 | 商店保存背景或主题时没检查 `LiveSettingsStore.Save` 的返回值 | **同意**，且更强：`Save` 内部吞掉全部异常且先写内存缓存，`STAGE_NOT_SAVED` 是死代码，重启才静默回退 | `Save` 返回真实结果或抛出；调用方处理失败且不要先写缓存 |
| E3 | 一般 | 动画打开商店时，同一帧先同步绑定全部商品，分步绑定失效 | **同意**：`SetPresented` 先 `Reload()` 再 `PlayEnter()` | `SetPresented` 不要先全量 `Reload`；把首次绑定留给分步路径 |
| E4 | 一般 | `BindAhead` 的异常过滤漏掉 JSON 解析异常 | **同意**，范围收窄：只有 `coin-spending.json` 的 `CoinSpending.Decode` 裸抛，`achievements.json` 已包成 `InvalidDataException`；后果是每帧抛进 `HomeScreen.Update`、返回键失效 | `CoinSpending.Decode` 把 `JsonException` 包成 `InvalidDataException`；`Update` 外层再兜一层 |
| E5 | 一般 | 兑换之后，所有兑换记录行的预览都在点按那一帧销毁并重画 | **同意**（R3 第 3 轮撤回证伪）：`BindHistory` 按下标绑定（`ShopView.cs:480-487`），`LatestFirst` 把新记录插到首位，既有行整体位移、换成上一行的商品，`ReferenceEquals` 短路不成立，全部行走重画 | 只重绘受影响的既有行：按购买 id 给行做键控复用，或把列表更新限定为插入一条 |
| E6 | 一般 | 在兑换卡片上切换背景的「使用」状态，后面的商品网格会滚回顶部 | **同意** | 切换使用状态时保留 `VirtualListView` 滚动位置，不要重绑整屏 |

### F. 奖牌

| # | 级 | 条目 | 复核 | 修改意见 |
| --- | --- | --- | --- | --- |
| F1 | 重要 | 奖牌选择器关上以后，里面的动效奖牌仍在每帧重建网格 | **同意**：`MedalPicker` 用 `stayAwake: true`，关闭只关嵌套 canvas；`VectorGraphic`/`MedalGradeTicker` 只看最外层 canvas | 这两处改用仓库已有的 `LibraryUi.IsOnShownCanvas`，并在 `OnCanvasHierarchyChanged` 刷新缓存 |
| F2 | 一般 | 旧存档同家族戴了两块时，第二块隐藏、换掉另一槽后重现且摘不下来 | **部分认同**：重现路径成立；“摘不下来”只在隐藏态成立（`ProfileScreen` 拿显示值 `null==null` 早退），重现后可正常卸下 | 读取时规范化同家族佩戴；`不佩戴` 不要在显示值相等时早退 |
| F3 | 一般 | 选择器被 Dispose 后，分步打开的异步循环不会停，下一帧抛 `MissingReferenceException` | **部分认同**：循环无取消令牌属实；Dispose 不销毁对象，异常需外部销毁宿主才触发，正常玩家路径未找到 | 分步循环加取消令牌与 `IsOpen`/对象存活检查 |
| F4 | 一般 | 选择器里的「刷新」会把整张卡重新弹出：淡入、音效重来、列表滚回顶部 | **同意**：`RefreshRewards → MedalPicker.Open` 无条件重播 | 刷新走静默重绑，不重播淡入/音效、不重置 `anchoredPosition` |
| F5 | 一般 | 段位页「你的第一块段位牌」欢迎牌一直是灰色锁定状态，`glow: true` 看不到光晕 | **同意**：根因是 `MedalPlate.SetLook` 不清构造时 `SetEmpty` 留下的 `_locked`，全仓 18 处 `SetLook` 只有 `DanView.cs:195` 没配 `SetLocked` | `SetLook` 内清 `_locked`（或构造不再 `SetEmpty`）；`DanView` 补 `SetLocked(false)` |
| F6 | 一般 | 分步打开、滚动抑制和预热都没有测试覆盖；长按用例绕开真正要防的点击路径 | **同意** | 补分步打开、滚动抑制、预热用例；长按用例改走 `eligibleForClick` 的真实点击路径 |

### G. 首页、曲库、服务器、剪辑、Android 插件

| # | 级 | 条目 | 复核 | 修改意见 |
| --- | --- | --- | --- | --- |
| G1 | 重要 | 字形缓存文件里出现负数码位后，每次启动都会失败 | **同意**（第 2 轮修正）：机制与每启动必现成立；默认开场动画也会卡在 HANDOFF（`HomeSplash.cs:194`），关动画时首页不显示，两种配置首页都不可用 | `ParseLine` 拒绝负值并丢弃坏行；`Read` 捕获 `Format/ArgumentOutOfRange`；预热失败时把 `_homeJacketsReady` 置回 true 并降级，而不是中断首页 |
| G2 | 一般 | 从打歌返回时，曲库整页同步构建，`BuildInitialListing` 同帧预热另一布局 | **部分认同**：`FinishBuild` 同帧排空与预热确认；“点进曲库也同帧”证伪（那条是 2 ms 预算分帧） | `FinishBuild` 也走分帧预算或限制单帧格数；预热拆到空闲帧 |
| G3 | 一般 | 首页空闲预建全部完成后仍然每帧执行，每帧分配 3 个字符串 | **部分认同**：每帧空转确认；“每帧分配 3 个字符串”证伪（拼接在 `Active` 之后短路），实际是 3 次 `GetType().Name` | 预建完成设标志并停掉 `Measure/PrepareIdle`；`GetType().Name` 缓存一次 |
| G4 | 一般 | 导出到系统文档时改用 `"wt"` 模式，有的 DocumentsProvider 不支持 | **部分认同**：改动与透传确认；AOSP 把 `wt` 当 `w`，只有硬编码 `"w"` 的第三方 Provider 会拒，失败会正常报错 | 改回 `openOutputStream(uri, "w")`；与 G 线 P1（worker 线程 `UnitySendMessage`）同段一起修 |

### H. 编辑器、截图驱动、工具脚本

| # | 级 | 条目 | 复核 | 修改意见 |
| --- | --- | --- | --- | --- |
| H1 | 重要 | issue bot 在批准时重新读取 issue 并重新抓取服务器，写进名单的不一定是审过的版本 | **同意**：`rank_add` 直接再调 `inspect_rank`，评论里的审核结论没被读取 | `check` 时把 hash/等级/链接写进 bot 评论（机器可读标记）；`rank_add` 只读评论值并校验正文未变，对不上拒绝 |
| H2 | 重要 | issue bot 只按前缀认「自己的」评论，任何人都能让它改写别人的评论 | **同意**：`mine[-1]` 只按 `startswith(MARKER)` 筛，没有作者校验 | 增加 `c["user"]["login"] == "github-actions[bot]"` 或 `performed_via_github_app` 校验 |
| H3 | 一般 | issue bot 不校验服务器返回字段的类型，坏数据会让 `CommunityRanks.Parse` 整体失效 | **同意**（`rating` 已有 `isinstance`，只缺量纲/上界） | 白名单校验 `dataHash`（字符串、定长 hex）与 `rating` 范围；游戏侧 `CommunityRanks.Parse` 逐条 try 跳过坏行 |
| H4 | 一般 | `one_line` 的清洗会被 `or name` 回退绕过，带换行的谱面名可写进 `GITHUB_OUTPUT` 和评论 | **同意** | 去掉 `or name` 回退或对 `name` 也做同样清洗；`GITHUB_OUTPUT` 用多行 heredoc 语法 |
| H5 | 一般 | bot 用 `GITHUB_TOKEN` 开的 PR 不会触发 structure/EditMode CI；两个申请同时获批时第二个 PR 必冲突 | **同意**（“必冲突”需两份 PR 同时打开；H-R3 只对这一句保留） | 用 PAT/`workflow_run` 触发 CI；workflow 加 `concurrency` 串行化同一名单文件 |
| H6 | 一般 | `capture-screens.ps1 -StyleGuide` 在主项目里运行时会改写真实曲库的分组与视图偏好 | **同意**，且关键在写盘发生在镜头失败之前 | 先校验 workspace/临时 profile 再写；任何 `PlayerPrefs.Save` 放到镜头成功之后 |
| H7 | 一般 | sample workspace 与主仓库共享 worktree，误提交 `ProjectSettings.asset` 会让发行包名变成「OpenSekai Sample」 | **部分认同**：机制成立，但包名不会变（`applicationIdentifier` 是显式值）；真实危害是 `SampleLibrary.IsWorkspace` 恒真、`RequireWorkspace()` 守卫失效 | 用标记文件/启动参数判定 workspace，不要改 `ProjectSettings.asset`；补一条守卫用例 |

## 三之二、对方对我方 41 条复核的回应（第 2 轮）

对方逐条回应了第三节里被判「部分认同/分歧」的 13 条。**最终口径以本表为准**；第三节对应行的原始判定保留作过程记录。

| 编号 | 对方回应 | 我方最终口径 |
| --- | --- | --- |
| A1 | 部分接受 | 接受：触发点限定为在 `OnUpdate` 走谱里结算的最后一个判定点（长条内部点 Miss、超时尾判）；靠输入判出的最后一键能正常重开 |
| B2 | 接受修正 | 净增量不成立；改为「每帧回调与每次判定都有委托分配，非本轮新增」 |
| B3 | 坚持原结论 | 维持部分认同：读整段 PCM + 重采样成立，「解码」不成立；双方无实质冲突 |
| C2 | 接受修正 | 量级改为「百 MB 量级」；检查时机与 OOM 捕获缺口不变 |
| D1 | 接受修正 | 增加一条：指针指向缺 `PlayHistory.jsonl` 的目录时，要回落到上一代 |
| E5 | 坚持原结论 | 我方撤回证伪，同意（已改第三节 E5） |
| F2 | 接受修正 | 「摘不下来」限定为隐藏态；重现后可正常卸下 |
| F3 | 接受修正 | 循环缺取消令牌属实；异常需外部销毁宿主才触发 |
| G1（字形） | 坚持且更严重 | 接受：默认开场动画也会卡在 HANDOFF，两种配置首页都不可用；修复补 `_homeJacketsReady` 复位 |
| G2 | 接受修正 | 删去「点进曲库也同帧」；只保留 `FinishBuild` 路径 |
| G3 | 部分接受 | 字符串拼接被 `Active` 短路；`GetType().Name` 可能每次分配，待 Profiler |
| G4 | 部分接受 | 保留 `"wt"`；对不支持的 Provider 捕获后退回 `"w"`，不要直接改回 |
| H7 | 部分接受 | 包名不变；会改 `productName`（显示名）与 `runInBackground`，并让 `IsWorkspace` 恒真 |

## 四、仅我方查出（对方已复核，第 2 轮）

> 按主题合并后的清单，级别是我方报告中的级别；完整证据与行号在 `.review/findings/<模块>-r*.md`。每条只列一次，不再按审查员重复。

### A（12）

| 级 | 发现 | 位置 |
| --- | --- | --- |
| P3 | 被 `_held` 停住的旧 demo 永不恢复，资源包页/商店 demo 冻结 | `LiveDemoController.cs:213/122/395` |
| P3 | 呈现队列离开 `Playing` 后不再排空，`Reset()` 丢弃带画面延迟的判定特效/打击音 | `LivePresentationBridge.cs:103/188`、`SoloLiveController.cs:275/296` |
| P2 | 练习拖动进度条每帧整局重建判定状态并全谱预览 | `PracticeLiveControls.cs:441`、`LiveLogic.cs:318` |
| P2 | 改速全量重绑全部音符委托，音符池不按新窗口重算 | `SoloLiveController.PracticeTransport.cs:19-42` |
| P2 | 减法计分下零判定音符的谱面 HUD 回落 `1,000,000/S`，与 PlayResult 的 0/D 矛盾 | `ScoreLogic.cs:35-37` |
| P3 | 接触类音符 `TimingSample` 取帧时间而非触摸采样时间 | `ConnectionNote.cs:164` |
| P3 | 练习 `Restart` 在 Resting 相位只跳位置不改相位；seek 后 HUD 分数条重置；`SetRate` 截断且两处校验耦合 | `PracticePlayback.cs:105/157/164`、`LiveLogic.cs:232` |
| P3 | `BuildTimelineSpan` 只把 `musicEnd` 换算时钟域，`first/last` 没换算 | `BaseLiveController.cs:511-515` |
| P3 | `PracticeWindowScale/ScrollScale` 静态量 `Setup` 不重置，只靠 `OnDestroy` | `LiveConfig.cs:426-428` |
| P3 | `SingleTimeSourceTests` 把 `Time.frameCount` 逐字删掉再检查，守卫整份失效；运输用例手搓音符；`FrameProbe` 反射且跳过 `Session.Bind` | `SingleTimeSourceTests.cs:87-95`、`PracticeTransportTests.cs:16` |
| P3 | 完成的练习截断 `state == Finish` 的每帧处理；HUD 时间戳单调 Max；练习标记无上限；`ContainsControl` 忽略坐标 | `SoloLiveController.cs:275` 等 |
| P3 | `LiveDemoController` 每轮重建 LiveLogic/Session，旧对象只等 GC | `LiveDemoController.StartRound` |

### B（8）

| 级 | 发现 | 位置 |
| --- | --- | --- |
| P2 | 拍档音符 SE 去重被删，同帧两份命中音叠成约 +6dB | `TapEffectView.cs:488/516/407` |
| P2 | 暂停/切后台后 2DMV 只继续播放，不按音乐时间重定位 | `Background2DView.cs:371/343` |
| P2 | `NoteSampleMixer` 的 `[BurstCompile]` 完全不生效 | `NoteSampleMixer.cs:11/94` |
| P2 | 暂停只停「材质包皮肤已登记」的命中粒子，默认皮肤下特效继续播完 | `LiveFrontView.cs:494`、`LiveHitEffectSkin.cs:50` |
| P2 | 音符皮肤下每帧对每个渲染器写两次 Transform | `BaseNoteView.cs:40`、`LiveNoteSkin.cs:106/117` |
| P2 | AccuracyBar 每次判定触发 TMP 自动字号重排 + 独立 Overlay Canvas 重建 | `AccuracyBarView.cs:65/110/30` |
| P3 | 练习音频库启动段预生成全部降采样代理（96 MB），超长曲目直接抛异常 | `PracticeAudioBank.cs:52/63/139` |
| P3 | 重复槽位/cue 绑定抛 `ArgumentException` 未兜底；舞台 Sprite 每局不释放；`PracticeAudioBank` 1 帧分支 stride 错位；`LiveHitEffectSkin` 控制器表只增不清；特效池构造期 LINQ/GetComponents；长条 mesh bounds 依赖 raw-vertex 回填；复制相机可能带第二 AudioListener | 见 `.review/findings/B-r*.md` |

### C（10）

| 级 | 发现 | 位置 |
| --- | --- | --- |
| P2 | 演示 RT 在旧 demo 仍渲染时被销毁重建（旋转/分屏可触发） | `PackDemo.cs:158` |
| P2 | 演示 `CreateAsync` 返回后不再查 token，`Stop()` 后仍挂演示并残留 `LiveDemoController.Current` | `PackDemo.cs:163-166` |
| P2 | 隐藏页仍执行后台导入 | `PackScreen.cs` |
| P2 | 解码预算只按类别，九类合计理论可达 288 MB 纹理 | `MaterialPackResolver.cs:105` |
| P2 | 混搭里编辑任一类别会静默清空该类逐槽指定，界面无处查看/重建 | `PackCategoryPage.cs:308-315` |
| P2 | 循环槽只播 `loopFrames` 区间、WAV 前段永不播，试听却播整段 | `MaterialAudioPreparation.cs:113-116`、`PackMedia.cs:203-207` |
| P3 | `CheckPath` 用 `string.IsNormalized()`（NFC）当路径检查，NFD 文件名的包整包被拒 | `MaterialPackManifest.cs:414` |
| P3 | 只有 `layout` 的 combo 组被拒；清单字符串字段无长度上限 | `MaterialPackManifest.cs:143/436` |
| P3 | Ranked 冷却误用于本地读失败；来源解析吞异常；演示 `catch (NullReferenceException)` | `ChartRankCache.cs`、`SongPackageSource.Read` |
| P3 | `_picking` 卡死、`HashSet` 槽位顺序、`PopToRoot` 死代码；`SafeZipDestinationSpaceTests` 名不副实；索引/临时目录无测试 | 见 `.review/findings/C-r*.md` |

### D（10）

| 级 | 发现 | 位置 |
| --- | --- | --- |
| P2 | 失败/中途退出的记录被游玩摘要整体丢弃，首页「次游玩/上次游玩」不更新 | `CustomMusicScorePlayHistoryStorage.cs:145` |
| P2 | 段位最后一首保存失败时整局通过被静默丢弃，理由却写「后续曲目没能开始」 | `DanChallengeService.cs:159-166`、`DanResultPage.cs:404` |
| P2 | 备份确认只校验历史字节数，预览后改动的段位/成就/购买会被旧快照覆盖 | `PlayerProfileStore.Backup.cs:171-176` |
| P2 | 段位开局逐首全量复制曲包并在主线程完整解码音频，全部做完才开第一首 | `DanSongPreparation.cs:84` |
| P2 | 结算页首次打开整页同步构建（含 CPU 阴影纹理），未分帧 | `ResultPage.cs:85` |
| P2 | 成就索引按「历史条数 × 154 目标」在主线程全量重算，`Preload` 再算一遍却帮不到主 store | `RankingHistory.cs:34` |
| P2 | `RankingHistory.Preload` 在主线程 `GetAwaiter().GetResult()` 阻塞读档 | `RankingHistory.cs:196` |
| P2 | 禁止暂停的段位在失去焦点时不暂停，谱面继续跑 | `DanDefinition.cs:68`、`SoloLiveController.cs:386` |
| P3 | 段位页返回箭头与硬件返回键行为分叉；休息页每帧重设倒计时 TMP；`DanCourseOverlay` 结束后仍常驻并持有纹理 | `DanScreen.cs:317`、`DanCourseOverlay.cs:403/86` |
| P3 | 段位流程与结算交接无自动化测试；crest 纹理缓存无上限；测试实例化 `PlayerProfileStore.Local` 并依赖本机 debug-profile | 见 `.review/findings/D-r*.md` |

### E（8）

| 级 | 发现 | 位置 |
| --- | --- | --- |
| P2 | 换主题后商店由 `FinishBuild()` 单帧整页构建，绕开分帧与形状预生成 | `HomeScreen.cs:1261`、`ShopScreen.cs:88` |
| P2 | 成就页每次重开都丢弃已准备状态，重读进度并重建可见行 | `AchievementScreen.cs:126` |
| P2 | 金币读取把「回写默认主题/背景」当致命失败且先写档案后写兑换记录，一次写盘失败可致金币永久为负、头像重置 | `PlayerProfileStore.Coins.cs:163-201` |
| P2 | 主题重建后 `Filter ≠ All` 时 `PrepareContent` 永早退，点「全部」同帧构造 20+ 瓷砖（含矢量预览） | `ShopView.cs:228`、`ShopScreen.cs:496` |
| P3 | 写入已成功、随后重读失败被报成「没有保存」；合并备份处再点确认是空操作 | `ShopScreen.cs:405-430` 等 |
| P3 | 主题三表并行维护、商店静态构造无保护解引用；解锁提示谎称获得头像；`Reload` catch-all 把主题异常伪装成金币读取失败 | `ShopCatalog.cs:125-144`、`AchievementCopy.cs:174-180` |
| P3 | `SpecialPlateArt.Create` 每次绑定新建几何，成就行滚动产生 GC | `AchievementMedal.cs:179` |
| P3 | 新页面卡片描边写死 `1f`，`OutlineWidth` 不生效；成就页重开/商店预览/换主题宿主重建全无断言 | `AchievementView.cs:662` 等 |

### F（7）

| 级 | 发现 | 位置 |
| --- | --- | --- |
| P2 | 紧凑（picker/chip）为每块稀有奖牌建 2 个独立 Canvas 的 motion 图层，逐帧重绘、compact 下多数空转 | `SpecialMedalView.cs:62/78` |
| P3 | medal-lab 的 `profile` 场景 488×62 ≠ 真实 400×80，版式会与游戏分叉 | `MedalLab.cs:175`、`ProfileView.cs:40` |
| P3 | `MedalStep.Level` 由目标表声明顺序推导，与 id 的 `Number` 无断言绑定，插一档会静默错位 | `SpecialPlateArt.cs:72` |
| P3 | 槽位数 2 在 UI 硬编码，`MedalCopy.Slot` 无边界检查，改 `SLOTS` 会越界崩 | `MedalLook.cs:79` |
| P3 | `MedalEmblemView` 复用缓存键漏 `disc` | `SpecialMedalView.cs:131` |
| P3 | 「特殊档」只存在于运行时 look，share text 写不出 tier 5，渲染色与文案不符且无测试 | `MedalLook.cs:65` |
| P3 | 空槽点「不佩戴」无反馈；特殊牌表为空时其守卫测试空转；分步/预热测试缺口 | `ProfileScreen.cs:371`、`DanSpecialPlatesTests.cs:92` |

### G（10）

| 级 | 发现 | 位置 |
| --- | --- | --- |
| P2（待真机） | Android 文档导入/备份恢复的回调从 worker 线程发 `UnitySendMessage`；对方认为可跨线程，我方无法静态证伪。保留可静态证实的脆弱点：回调是唯一完成信号，`PickAsync` 无超时，任何丢失都会永久锁死 | `ShareExportHelper.java:52/93`、`AndroidDocumentPicker.cs:36-40` |
| P2 | 索引残留但文件缺失的曲包：服务器页既不能下载也不能修好 | `SonolusLevelPage.cs:576/613` |
| P2 | 剪辑起止不校验/不夹取，保存区间与回放不一致且无提示 | `ClipsScreen.cs:450`、`PracticePlayback.cs:94` |
| P2 | 首页可见期间每帧改 chrome 的 RectTransform/CanvasGroup，整张根 canvas 每帧重批 | `HomePager.cs:168`、`HomeView.cs:444` |
| P2 | 曲库每次 Render（搜索每个键入）同步释放并重绑整屏，分帧只在首次构建生效 | `LibraryPresenter.cs:124` |
| P2 | 首页首刷把整库文本一次塞进两张 2048² 动态 SDF 图集，成本随曲库无上限 | `HomeScreen.cs:1622`、`LibraryUi.cs:297` |
| P3 | 服务器详情每次打开都重写 rank 缓存并触发曲库重绘；首页两个「次游玩」口径不同 | `SonolusLevelInstaller.cs:248`、`HomeScreen.cs:1629-1651` |
| P3 | 剪辑页 `SetPresented` 主线程同步等后台读盘；每次展示重读三个文件 | `ClipsScreen.cs:197/157-175` |
| P3 | 坏剪辑记录会 brick；剪贴板 pending 被丢弃；导出/日志全量重写；刷新 Ranked 未观察异常 | 见 `.review/findings/G-r*.md` |
| P3 | 剪辑/练习序列 531 行零测试；`ScoringHoldChains` 无测试且与 `HoldPoints >= HoldChains` 未对齐 | `PracticeSequence.cs`、`NextRushChartLoader.cs:301` |

### H（9）

| 级 | 发现 | 位置 |
| --- | --- | --- |
| P2 | `capture-screens.ps1` 超时不结束自己启动的 Unity、不清请求文件 | `capture-screens.ps1:325-359` |
| P3 | `Interrupt()` 不还原序列静态（`CaptureScheduler`/`MedalClock`），`SaveReport` 可能抛 | `Sequence.cs:203-215` |
| P3 | 单帧写盘不原子、无完整性校验 | `ScreenshotDriver.cs:1182-1185` |
| P3 | `push-device-test-chart` 不清旧 fixture，`chmod -R 777` 范围过大 | `:33/52/74` |
| P3 | `run-tests-in-editor` 把 `no_tests` 当非终态，空筛选干等 12 分钟 | `:185-196` |
| P3 | `PackEditorTimeline` 瞬态 IO 即断连且不写状态文件 | `PackEditorTimeline.cs` |
| P3 | `AwardClip/UnlockClip` 的 finally 删临时目录无 catch，会盖掉原始失败 | 见 `.review/findings/H-r*.md` |
| P3 | 4K 序列只预估帧数、`-TimeoutSec` 不随帧数放大 | `capture-screens.ps1` |
| P3 | `issue_bot.py` 评论只读第一页、`title` 未转义 | `issue_bot.py` |

## 四之二、对方对我方 78 条的复核（第 2 轮）

对方在 `code-review-2026-12-02-recheck.md` 第三节逐条复核了第四节当时列出的 78 条，结论：**同意 44、部分认同 32、不认同 2**（`B5` 与 `G1(P1)`）。第 3 轮后：`B5` 关闭、`G1(P1)` 降为 P2（待真机）；`B6`、`F7`、`H1` 并入共有或同源条目。本节保留 78 条原始编号，第四节现列 74 条。

### A

| 编号 | 对方结论 | 对方级别意见 |
| --- | --- | --- |
| A1 | 部分认同 | P3，潜在问题 |
| A2 | 部分认同 | P3 |
| A3 | 同意 |  |
| A4 | 部分认同 | P3 |
| A5 | 同意 | P3，只影响没有可判定音符的谱 |
| A6 | 同意 |  |
| A7 | 部分认同 | P3 |
| A8 | 部分认同 | P3 |
| A9 | 部分认同 | P3 |
| A10 | 部分认同 |  |
| A11 | 部分认同 | P3 |
| A12 | 同意 |  |

### B

| 编号 | 对方结论 | 对方级别意见 |
| --- | --- | --- |
| B1 | 同意 |  |
| B2 | 同意 | P3：暂停时视频同步暂停，偏差来自暂停延迟累积 |
| B3 | 同意 |  |
| B4 | 同意 | P3，粒子不到 1 秒 |
| B5 | 不认同 | 第 3 轮关闭：`NativeConnectorDisplayEnd` 默认 `-inf`、`PrepareMesh` 同帧清理，我方 P2 的两处事实前提不成立，同意对方 |
| B6 | 同意 |  |
| B7 | 同意 | P3 |
| B8 | 同意 |  |
| B9 | 部分认同 | P3 |
| B10 | 部分认同 | P3 |

### C

| 编号 | 对方结论 | 对方级别意见 |
| --- | --- | --- |
| C1 | 同意 | P3：横屏锁定，只有分屏或自由窗口能触发 |
| C2 | 同意 |  |
| C3 | 部分认同 | P3 |
| C4 | 同意 |  |
| C5 | 部分认同 | P3 |
| C6 | 同意 | P3 |
| C7 | 部分认同 | P3 |
| C8 | 部分认同 | P3 |
| C9 | 部分认同 | P3 |
| C10 | 部分认同 | P3 |

### D

| 编号 | 对方结论 | 对方级别意见 |
| --- | --- | --- |
| D1 | 同意 |  |
| D2 | 同意 |  |
| D3 | 同意 |  |
| D4 | 部分认同 |  |
| D5 | 同意 | P3 |
| D6 | 同意 |  |
| D7 | 部分认同 | P3 |
| D8 | 同意 |  |
| D9 | 部分认同 | P3 |
| D10 | 部分认同 | P3 |

### E

| 编号 | 对方结论 | 对方级别意见 |
| --- | --- | --- |
| E1 | 同意 | P3：换主题是低频操作，前面有遮罩 |
| E2 | 部分认同 | P3 |
| E3 | 部分认同 |  |
| E4 | 同意 | P3 |
| E5 | 部分认同 | P3 |
| E6 | 部分认同 | P3 |
| E7 | 同意 |  |
| E8 | 同意 | P3 |

### F

| 编号 | 对方结论 | 对方级别意见 |
| --- | --- | --- |
| F1 | 同意 | P3 |
| F2 | 同意 |  |
| F3 | 同意 |  |
| F4 | 同意 |  |
| F5 | 同意 | P3 |
| F6 | 部分认同 | P3 |
| F7 | 同意 |  |
| F8 | 同意 |  |

### G

| 编号 | 对方结论 | 对方级别意见 |
| --- | --- | --- |
| G1 | 不认同 | 第 3 轮降为 P2（待真机）：不维持「必挂起」，保留「无超时/唯一完成信号」加固；真机看 `OnDocument` 的线程与到达到否 |
| G2 | 同意 |  |
| G3 | 同意 | P3 |
| G4 | 部分认同 | P3 |
| G5 | 同意 | P3 |
| G6 | 部分认同 | P3 |
| G7 | 部分认同 | P3 |
| G8 | 同意 |  |
| G9 | 部分认同 | P3 |
| G10 | 部分认同 | P3 |

### H

| 编号 | 对方结论 | 对方级别意见 |
| --- | --- | --- |
| H1 | 同意 |  |
| H2 | 同意 | P3 |
| H3 | 部分认同 | P3 |
| H4 | 同意 | P3 |
| H5 | 同意 | P3 |
| H6 | 部分认同 | P3 |
| H7 | 同意 |  |
| H8 | 同意 | P3 |
| H9 | 同意 | P3 |
| H10 | 同意 | P3 |


## 五、双方共有

同一条问题被两边都查出，取我方报告编号与对方编号对应（不重复展开）：

| 模块 | 对方编号 | 我方对应 |
| --- | --- | --- |
| A | S1 | A-r2 长条尾部/连接点窗口不随倍速缩放 |
| A | S2 | A-r1 P1 画面延迟进入判定路径 |
| A | `RULES_VERSION` 停 3 | A-r2 `RulesVersion` 只写不读 |
| A | A-3b `MemberwiseClone` | A-r3 P3 延迟反馈克隆整条 bar |
| B | 舞台每帧渲染 | B-r3 #1 动态舞台每帧重渲 RT |
| C | I7 | C-r3 #3 组预览无解码预算 |
| C | 导入主线程解码 | C-r1 #5 / C-r3 #2 |
| C | 保存/切模式/卸载主线程 | C-r3 #5/#8 合并 |
| C | 内置预览 Sprite 泄漏（一半） | C-r1 #2 |
| C | `PlayHistoryPath` | C-r1 #8 |
| C | v3→v4 主线程解析 | C-r3 #10 |
| C | `CommunityRanks` 白名单 | C-r1 #1 |
| D | I2 坏行阻断导出/清空 | D-r2 #1 |
| D | I3 dan/achievements 解析失败卡结算 | D-r1 #3 |
| D | N1 0 首空记录 | D-r1 #2 |
| E | E3 解锁切分类 | E-r1 #1 |
| E | E5 撤销主题仍生效 | E-r1 #5 |
| E | E9 RT 不释放 | E-r3 #3 |
| F | F-p2 边框纹理缓存 | F-r1/r2/r3 #1 |
| F | medal-lab 留 DLL（一半） | F-r3 #9 |
| G | I11 缺元数据→Unranked | G-r3 #4 |
| G | 翻页无上限 | G-r2 P3 |
| G | 字形预热第二帧 | G-r3 #1 |
| H | `-Theme` 白等 900 s | H-r1 P2 截图收尾无保护 |

## 六、监控对方复核结果文件

第 2 轮由对方复核第四节列出的 78 条。监控约定：

- **监控路径**：`docs/` 全目录（递归）与仓库根目录，新增或最后修改的文件都视为候选；本文件、`INDEX.md`、`plans/README.md`、`recheck.md` 不计为对方新文件；
- **日志**：`.review/peer-watch.log`（docs 内）与 `.review/repo-watch.log`（docs 之外），只记录首次出现；
- **判定**：文件名含 `verify`/`recheck`/`复核`/`交叉`，或内容以本文件第四节编号（A1…H10）为索引的，视为对方复核结果；出现后按编号合并进本文件；
- **已发生**：对方第 3 轮文件 `code-review-2026-12-02-recheck-round3.md` 于 11:00 出现，已并入第三节、三之二、四之二；对方 11:05 又更新了 `recheck.md` 与 `recheck-round3.md`，确认除 `G1(P1)` 外全部结案
- **当前状态**：对方 11:05 的 round3 更新确认「除 `G1(P1)` 待真机外全部结案」。`B5`、`E5` 已结案；监控保持运行，等待对方对收尾文字或真机结论的后续反馈。
- **唤醒方式**：后台监视器只负责写日志；会话由每 10 分钟的定时提醒唤醒检查日志并处理新文件（后台任务本身不能唤醒模型）。

## 七、修复顺序建议

1. **先修双方都确认的阻塞项**：A1（完美模式结算）、B1（自动播放长条无声）、D1（换代删旧代）、E1（未知主题 id 软锁）、G1（负码位启动失败）、H1/H2（issue bot 审核失真）。
2. **再修「仅对方查出」里影响玩家主路径的**：C2/C3（导入 OOM、卸载卡死）、D3（导入提示与事实相反）、E2（保存失败不可见）、F1（选择器关着仍耗 CPU）。
3. **最后按模块排期**性能与测试项：B2–B7、C1、D2/D4、E3/E4/E6、F2–F6、G2–G4、H3–H7。
4. **第 2、3 轮并回后的调整**：G1（字形缓存）上调到与 E1 同级；第四节 G2、D2 提到第 2 档；G1(P1) 降为 P2（待真机）；B6、F7、H1 并入共有项、B5 关闭；A1、A2、A9、B9 接受对方建议降为 P3（A9 原就是 P3），第四节级别列已同步。
5. **需要真机确认的**：G1(P1) 的 `OnDocument` 线程与到达；C 组导入的内存峰值；B 组各性能项的实际帧成本。





