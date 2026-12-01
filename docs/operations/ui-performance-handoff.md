# 界面首次打开卡顿 · 性能优化交接

更新于 2026-11-30。项目位于 `E:\Projects\OpenSekai`，工作分支为 `dev`。Unity 版本为 6000.6.7f1，目标平台为 Android ARM64 / IL2CPP。首页按页预加载的起点是提交 `ca1abcb5`。在原工作区还可读根目录的 `CLAUDE.md`；其他检出可从 [Android 构建](android-build.md) 和 [测试](testing.md) 入手。

## 接手时的状态

**最终版已在真机复测，之后又做了一轮资源包进场优化。** 手机 PLQ110 现在装的是进场版 `Builds/ui-pack-entry/OpenSekai.apk`（SHA-256 `1A67A7F4…46D88CD9`，工作区未提交改动的构建），原存档保留（27 个曲包、43 次游玩）。最终版比第一版多两处改动，资源包演示分帧准备打击特效，剪辑在练习首页预建列表和步骤控件。两处在手机上都有改善，数据见下一节的「最终版复测」；进场版的数据见「资源包进场版」。

| 构建 | 本机 APK（相对于仓库根目录） | 验证范围 |
| --- | --- | --- |
| 本轮基线 | `Builds/ui-verified/OpenSekai.apk` | 上一轮弹窗优化已上机验收。本轮用它测五个入口和设置标签 |
| 第一版 | `Builds/ui-pages/OpenSekai.apk` | 已保留存档安装，测了全部入口、设置、首页空闲和资源包演示中断 |
| 最终版 | `Builds/ui-pages-final/OpenSekai.apk` | 编辑器确认演示载入中退出、重进播放、声音开关、打击与长按特效，以及剪辑进出。已保留存档安装，测了资源包、演示中断、剪辑、首页空闲和自动演奏 |

最终版 Android 构建成功，0 个错误。三个 APK 均已核对 SHA-256。

```text
基线     110EE8695CCD342755CF02DC4095090483DFCD6684F51D73C6547914E2BCED1F
第一版   3C8A775CA45C52AA15C366FA44B5DB34C6A59EACF4303DE2819069539153FBF8
最终版   A73432DB9C016CE8A6E259D9A7D0F1DB1E698B9E6AEA44305D5D534D89CF8065
```

原工作区的 `ProjectSettings/ProjectSettings.asset` 在本轮开始前已有 `runInBackground: 0 → 1` 的本地差异；构建上述验证包时使用了该工作区设置。

玩家已反馈模式、奖牌、评级徽章、头像、成就奖励预览和谱面详情没有明显卡顿，暂缓后续优化。那一轮遗留的个人页翻页、快速进入成就和奖牌选择器也已留档。[逐轮真机数据](android-performance.md)

## 手机上实际改善了什么

以下是相同 PLQ110、相同存档，点击入口后约 1.3–2.3 秒内**相邻实际呈现帧的最大间隔**。区间表示两次测量的范围。较小的数值代表画面停顿较短。设置标签是在弹窗已经打开后逐个点击。

| 路径 | 基线首次（ms） | 第一版首次（ms） | 接手判断 |
| --- | ---: | ---: | --- |
| 资源包，含演示启动 | 326–507 | 332–368 | 约 0.60 秒已显示返回、列表、模式选择及「正在准备演示…」。此时可返回，重进能播放。演示开始前后仍有长帧，最终版针对这一段 |
| 服务器列表 | 175–181 | 66 | 四个已保存的服务器条目。复开 12 ms；未测远程服务器响应 |
| 商店 | 约 242 | 48 | 首次明显改善；第一版复开两次均为 36 ms，基线为 24–30 ms |
| 剪辑 | 145 | 121、181 | 首次改善不稳定，复开两轮都是 18 ms。手机存档有两段剪辑，最终版进一步预建控件 |
| 段位 | 193 | 97 | 复开从 85 降至 73 ms，仍高于首页正常帧间隔 |
| 设置弹窗 | 127–133 | 73–91 | 复开约 12 ms。入口和标签应分别采样 |
| 设置 · 判定 / 声音 | 236–562 / 115–187 | 12–18 / 12–18 | 两个标签的冷切换都明显改善 |
| 设置 · 画面 / 开发 | 18 / 223–495 | 18 / 24–30 | 玩法是默认页，再次切回约 6 ms |

首页也做了对照。冷启动后约 6.5 秒无人点击时，对应的三个长帧从 127、66、121 ms 变为 127、48、109 ms。翻到个人页并停留，最长帧从 42–66 ms 降到 12–18 ms。SurfaceFlinger 能说明长帧在什么时候发生，具体是哪段代码耗时还需要分段计时。[采样方式与完整数据](android-performance.md)

### 最终版复测

安装最终版之前，先在同一场次重测了手机上的第一版。括号内是该帧在点击后多少毫秒结束。

| 路径 | 第一版同场（ms） | 最终版（ms，两次） | 判断 |
| --- | ---: | ---: | --- |
| 资源包首次 · 界面出现 | 145（706） | 145（700）、145（700） | 没有变化，是资源包剩下的固定长帧 |
| 资源包首次 · 演示开始 | 320（1280） | 205（1262）、284（1346） | 有改善但两次相差大，仍是全部入口里最长的一帧 |
| 资源包再次 | 91（929） | 54（580）、54（592） | 演示开始处的长帧消失 |
| 剪辑首次 | 139（670） | 85（622）、85（622） | 翻页后约 0.65 秒立刻点击也是 85 |
| 剪辑再次 | 12 | 12、12 | 没有变化 |

准备中返回可回到首页，重进后 7 秒内只有一个 54 ms 长帧，演示正常显示判定和连击。冷启动不点击时，长帧从第一版的 121、115 ms 变为 103、109 和 121、103 ms；翻到练习页最长 18–24 ms。预建控件没有把停顿挪到首页。本地谱面自动演奏的打击与长按特效正常。

还剩两个长帧，都在资源包首次进入：约 0.70 秒处的 145 ms 和约 1.3 秒处的 205–284 ms。下一节是针对它们的分段计时和修改。

### 资源包进场版

同日用临时计时日志把这两帧拆开，改完后出 `Builds/ui-pack-entry/OpenSekai.apk`（未提交的工作区构建），手机现在装的是这一版。

| 长帧 | 分段计时（首次，ms） | 改法 |
| --- | --- | --- |
| 界面出现，145 | 打开并读取资源包索引 70–86；首次排版 47–65，其中一个文字独占 54–74 | 索引改在首页卡片展开期间由工作线程打开和读取。排版没有动 |
| 演示开始，205–284 | 激活视图 37–40；曲目信息页初始化 38；背景载入 105–139，其中内置背景图所在的包 36–52，其余是曲目信息页文字的首次生成；开局 25–35 | 准备好的视图分三帧执行设置、背景载入和开局。内置背景图的包提前一帧读取。演示不显示曲目信息页，在视图首次激活前就关掉它，不做初始化 |

| 路径 | 最终版（ms） | 进场版（ms，两次） |
| --- | ---: | ---: |
| 资源包首次 · 界面出现 | 145 | 103、85 |
| 资源包首次 · 演示开始 | 205–284 | 最长 42、42，分成三到四帧，每帧 24–42 |
| 资源包再次 | 54 | 18、18 |
| 首次离开资源包 | 30 | 30 |
| 准备中返回后重进，7 秒 | 54 | 36 |
| 剪辑首次 / 再次 | 85 / 12 | 73 / 12 |
| 冷启动不点击 | 103–121、103–109 | 127、109 |

剩下的最长帧是界面出现的 85–103 ms，几乎全在一个文字上：整合包名称用到固定字形表以外的字，TextMeshPro 要为它载入字体文件并补字形。把这一步提前到卡片展开期间试过，最长帧相近，所以没有保留。要继续压，方向是减少动态补字，或者把补字放到看不见的时候做。

### 字形预热版

之后在第二台手机（Redmi `22041216C`，天玑 8100）上建基线，用的是从 PLQ110 搬过去的同一份存档。这台手机上同样的路径普遍慢 1.5–3 倍，首页出现约一秒后还有一个肉眼可见的 207 ms 长帧。

临时日志给每一帧记下三套字库的字符数，结论很整齐：剩下的每个长帧都对应一次启动后的补字。曲库后台刷新补 53 个曲名用字，个人页补 `×`，商店和段位补 `−`，剪辑补 `→` 和 `–`，资源包补两个资源包名用字。启动后每补一次要 75–190 ms，与字数关系不大；启动时一次补齐，三套字库合计约 130 ms。

改法是 `LibraryUi.WarmGlyphs`：首页第一次读曲库时（首页画出来之前），把曲包清单文字、窄体字库的 ASCII 和一组固定符号一次加进中黑、粗体、窄体三套字库。出 `Builds/ui-glyph-warm/OpenSekai.apk`（SHA-256 `5B9808DF…71831B0E`）。天玑手机上首页出现后不再有超过 25 ms 的帧，剪辑首次 124–132 → 25 ms，服务器首次 91 → 17 ms，段位首次 223 → 91–99 ms，资源包界面出现 256–281 → 132 ms，设置弹窗首次 157 → 17 ms；启动时不可见的那一帧从 207–265 变成 356 ms。完整表格见[真机性能](android-performance.md)。

不在曲包清单里的文字（资源包名、剪辑名、服务器条目、玩家名）由字形缓存接住：`LibraryUi.SaveGlyphCache` 在应用切到后台和首页销毁时，把三套字库在运行中补进来的字符写到存档目录的 `glyph-cache.txt`，`WarmGlyphs` 下次启动时一起加回去。文件格式和裁剪规则在 `GlyphWarmCache`，每套字库最多留最新的 512 个字符，`GlyphWarmCacheTests` 覆盖。缓存在编辑器里默认关闭，测试可以用 `LibraryUi.GlyphCachePath` 指到临时目录。出 `Builds/ui-glyph-cache/OpenSekai.apk`（SHA-256 `91BBE074…131CEA09`），天玑手机上第二次会话起资源包界面出现不再有超过 25 ms 的帧。

缓存只对见过的字有效：新装、清数据后的第一次会话，以及第一次见到的文字，仍然会当场补字。新增固定符号时加进 `LibraryUi` 的预热常量，或者直接烘进图集。段位首次（91–99 ms）和商店首次（50–58 ms）的长帧期间字库没有变化，下一节用长帧日志拆开。

### 长帧归因日志

以前每次查长帧都要加临时日志、出包、再删掉。现在测试模式加「性能 HUD」打开后，`LongFrameLog` 给每个不短于 25 ms 的帧写一行，菜单里和局内都写，正式包也能用，格式见 [Android 日志采集](android-logs.md#长帧日志)。引擎各阶段的耗时来自插在主循环里的时间戳，页面步骤来自 `FrameSpans.Measure`。`HomePageScreen.AdvanceBuild` 已经给每个分步构建报「页面:stepN」，`HomeScreen.PrepareHomePage` 报创建、准备和呈现；怀疑哪段代码时再包一层 `using (FrameSpans.Measure("名字"))`，开关关着时不计时也不分配。`LongFrameLogTests` 覆盖。

`TestResults/ui-long-frame-tour.ps1` 冷启动后把六个入口各进出两次并列出日志，`TestResults/enable-long-frame-log.sh` 用 root 打开两个开关。天玑 8100、同一份存档、`Builds/ui-long-frame-log/OpenSekai.apk`（SHA-256 `16A97A6C…0D4A9F27`，比提交的代码多三个段位细分计时）跑出来的结论：

| 现象 | 那一帧（ms） | 日志指到哪里 |
| --- | ---: | --- |
| 段位首次 | 102–112 | `dan.songs` 51–53：每首曲库曲目都对音频文件算一次 SHA-256 |
| 段位再次 | 73–80 | 同上，每次进入都重算 |
| 商店首次 / 再次 | 66–70 / 49–57 | `present:ShopScreen` 30–34 / 17–23，另有 `preLate` 12–16，还没拆 |
| 任何页面返回首页 | 41–74 | `update` 21–31 加 `canvases` 16–39；读曲库和档案只占 2–3，其余是整棵首页界面重新激活和重建 |
| 翻到练习页后 | 26–56 三帧 | `DanScreen:step2`–`step4` 各 20–50：后台分步构建单步过大 |
| 进首页后约 5 秒 | 83 | `render` 74，脚本和界面重建都不在里面，原因未查 |
| 启动第二帧 | 320–345 | `home.profile` 127–152，其余是字形预热；这一帧在启动画面后面 |

段位已修：`DanLibrarySong.AudioHashOf` 按文件大小和修改时间记住音频哈希，首页预建段位页时 `DanScreen.WarmSongLookups` 在后台线程先算好。同一台手机上段位首次降到 69 ms，再次进入降到 31 ms，`dan.songs` 首次还剩 10 ms。`DanChallengeTests` 覆盖哈希跟随文件变化。

返回首页已改：`HomeScreen.SetCanvasShown` 隐藏首页时只关画布和射线检测，不再停用整棵对象，回来时不用重新启用每个组件、重建整张画布。同一台手机上的返回帧：

| 从哪里返回 | 改前（ms） | 改后（ms） | 改后还剩什么 |
| --- | ---: | ---: | --- |
| 资源包、服务器、剪辑、段位 | 41–49 | 26–32，资源包两次里有一次低于 25 | `canvases` 8–11（画布重新打开后的重建），`hidePage` 2–8，`home.show` 4–5 |
| 商店 | 55–74 | 46–47 | `hidePage` 13–18，`canvases` 17–23 |

进入页面的那一帧总长没有变（段位首次 69 → 72，再次 31 → 31，商店 70 → 72），但内部挪了位置：原来停用首页的开销在 `update`，现在首页隐藏时被弄脏的元素由页面滚动列表的 LateUpdate 一并重建，记在 `lateUpdate` 里，9–12 ms，商店和段位首次 20–26 ms。首页隐藏后对象仍然激活，所以靠每帧 Update 重绘的 `VectorGraphic` 加了画布是否开着的判断；以后在首页里新加带 Update 的组件要自己做同样的判断。往返前后的首页截图一致，`HomeOpensShopWithRecordedBalanceAndDanBelowClips` 断言隐藏时对象仍激活、画布关闭。

商店随后也改成了关画布。拆开看它的开销和首页是同一种：进入时激活整棵对象 16–21 ms，滚动列表随后重建画布约 20 ms，返回时停用 10–17 ms。`ShopScreen` 现在从构建起就保持对象激活、画布关闭，每个货架格在创建它的那一步付清第一次布局；预建完成后 `BindAhead` 先把钱包和货架画一遍，但不动主题（收回金币连带换主题仍然留到打开页面时）。同一台手机上：

| 商店 | 改前（ms） | 改后（ms） |
| --- | ---: | ---: |
| 首次进入 | 64–72 | 48 |
| 再次进入 | 47–57 | 四次里两次低于 25，另两次 25–36 |
| 返回首页 | 46–47（首页改完后） | 27–36（原先误记为低于 25，见下文） |

商店首次剩下的 48 ms 里 `canvases` 占 31；之后每次重新开画布 `canvases` 是 13–15，首页重新开画布是 8–11。TextMeshPro 的源码确认开关画布不会重新生成文字，这部分更像是画布重新合批，没有再往下拆。

随后资源包、服务器、剪辑、段位、个人、成就六页也改成同样做法，首页的入口页面里只剩曲库没改（曲库本来就是画布开着、只关相机和射线检测）。几点要知道的：

- **画布要在不激活时配好再打开**。`AddComponent<CanvasScaler>()` 加在已激活的对象上时，它的 `OnEnable` 在设置之前运行，按默认的 1 倍缩放算尺寸；运行时下一帧的 `Update` 才改正，编辑模式里一直不改。画布在改正之前就关掉，会停在屏幕像素尺寸（测试窗口里是 930×475，应为 2015×1029），隐藏时排好的版面全部作废。现在七个页面都先在不激活的对象上加好画布、缩放器和射线检测，再激活、立刻关画布。商店上一版是先关画布再加缩放器，正好踩中，隐藏时按错的尺寸排版，打开时重排；这次一并改了。`HomeWarmsOnlyItsSettledPageAndPrioritizesATappedCard` 断言隐藏着建好的段位页画布尺寸和首页一致。
- **以前靠 `OnDisable` 收尾的组件**，现在页面隐藏时对象还激活着，收不到。按压缩放 `LibraryPressFeedback`、下拉框 `LibraryDropdown`、成就行横滑 `AchievementSwipe`、历史长按 `ProfileHistoryHold` 改为在 `OnCanvasHierarchyChanged`（画布开关时 Unity 会发给下面所有组件）里用 `LibraryUi.IsOnShownCanvas` 判断，画布关了就照停用处理。每帧跑的段位徽章 `RankingBadgeClock` 和勋章跳字 `MedalGradeTicker` 缓存最外层画布，关着就跳过。服务器的试听 `SonolusPreviewPlayer` 和段位课程浮层不在页面画布下，不受影响。以后往页面里加依赖 `OnDisable` 或带 `Update` 的组件，要同样处理。`HiddenCanvasTests` 覆盖按压和跳字。
- 成就页以前为了让隐藏时也能排版，预备阶段就激活整棵对象，再用透明度 0 的 `CanvasGroup` 藏起来；现在画布关着就够了，这个 `CanvasGroup` 删掉了。

同一台手机、同一份存档，`TestResults/ui-long-frame-tour.ps1` 改前一轮、改后两轮（低于 25 ms 不会写日志，记作「<25」）：

| 页面 | 首次进入：改前 → 改后（ms） | 再次进入：改前 → 改后（ms） |
| --- | --- | --- |
| 资源包 | 40 → 30–34 | 29 → 26–31 |
| 服务器 | <25 → <25 | 26 → <25 |
| 剪辑 | 30 → <25 | 31 → <25 |
| 段位 | 72 → 56–75 | 31 → <25–30 |
| 商店 | 48–72 → 37–41 | 33–53 → 30–34 |

- 资源包和段位首次少掉的是激活整棵对象的 `update` 和滚动列表重建的 `lateUpdate`；段位首次波动大，是 `dan.detail` 本身在 15–27 ms 之间波动，没有变好。
- 商店首次从 48 ms 降到 37–41 ms，靠的是上面的尺寸修正：`canvases` 从 31 降到 20。
- 返回首页没有变化，仍然是 26–36 ms，主要是首页重新开画布的 `canvases` 10–15 加 `home.show` 3–6。上一版记的「商店返回低于 25」是看错了日志，商店改完后两轮的商店返回其实是 27–36。
- 代价挪到了后台预建：每块界面在创建它的那一步就付清第一次布局，所以分步构建的单步变重了。段位 `step2`–`step4` 从 21/39/47 变成 27–29/49–50/57–60，剪辑 `step2` 多了一个 31 ms 的帧，商店 `step4` 和 `shop.bindAhead` 各让一帧超过 25 ms。这些帧在首页静止时出现，不在点击的那一帧，但用户在翻页时也能感觉到，所以分步构建的单步大小需要统一约束，下一步就该做这个。

隐藏页面的常驻开销用 `[FrameWork]` 比过：两个版本都跑完一轮进出（所有页面都已建好），停在首页静止 30 秒，各取六个 5 秒窗口。改后 `lateUpdate` 0.06 → 0.09 ms，`canvases` 4.2–4.5 → 4.5–4.7 ms，`render` 2.9–3.1 → 2.7–2.9 ms，`update` 不变（0.45–0.49），合计每帧多大约 0.1 ms。顺带看到的是：首页静止时每帧 `canvases` 就要 4.5 ms 左右，是主线程最大的常驻开销，首页上一直在动的元素每帧都让画布重建，值得单独查。

### 分步构建的单步大小

页面改成关画布后，每块界面在创建它的那一步就付清激活和第一次布局，单步跟着变重。这一轮把超过一帧预算的步骤逐个拆开，并定下统一的拆法：

- **能分步的部件**：构造函数加 `stepwise` 参数，把原来的构建写成迭代器，通过 `Steps` 交给主人。主人在自己的构建步骤里写 `while (part.Steps.MoveNext()) yield return null;`，一块一帧。不传 `stepwise` 时构造函数用 `LibraryUi.RunSteps` 一次建完，测试和别的调用方不受影响。目前这样做的有段位页的 `DanView`、`DanResultPage`、`DanEditorPanel`、`DanAwardCeremony`，`MedalGradePicker`（8 格一步），剪辑的 `ClipsView`，曲库的 `LibraryDetailPanel`、`LibraryChartInfoPanel`，商店的 `ShopCoin`（边缘纹路 16 道一步），以及 `AchievementUnlockPopup`。
- **只在少数时刻打开的部件**：段位结算页只在一局段位结束、从局内场景回来时打开，所以它从一开始就建在关掉的根节点下。预建时不再启用每个组件、最后再停用一遍，第一次显示时才启用。按钮点开的弹窗（编辑段位、选等级）不这样做，否则代价会落到点击那一帧。
- **数据绑定也算一步**：成就列表预备时新建一行和填这一行分成两步（`achievement.newRow` / `achievement.bindRow`）。商店预先绘制拆成钱包（`shop.bindWallet`）和货架（`shop.bindGoods`），最后一个货架格和它们也不在同一帧。
- **日志**：步骤名从 `step48+` 扩到 `step160+`。后台准备每个页面都报 `prepare:页面`，形状预生成报 `页面:shapes`。没有具体步骤名、却有 `prepare:` 的长帧，就是绑定或形状这类没细分的工作。

预算按冷机天玑 8100 算：一步不超过 10 ms 左右，加上首页每帧的固定开销后，这一帧不到 25 ms。超了就在部件里加一个 `yield return null`，或者把它做成上面那样的分步部件。

同一台手机，改前是上一节改完关画布后的数据，改后是两次完整往返（电池 35–36 °C）：

| 后台预建 | 改前（ms） | 改后 |
| --- | --- | --- |
| 段位 `step2`–`step4` | 27–29 / 49–50 / 57–60 | 拆成约 20 步，没有长帧 |
| 剪辑 `step2` | 帧 31 | 没有长帧 |
| 商店 `step4`（金币）/ 预先绘制 | 帧 27 / 帧 28–30 | 没有长帧 |
| 成就预备绑定 | 每步 18–31，连续三四帧 | 没有长帧 |
| 曲库（启动后） | `step1`/`step5` 17–33 | 没有长帧 |
| 个人页最后一步（成就弹窗） | 18 | 没有长帧 |

测量时要注意温度。这次连续出包测量把电池温度推到 42 °C，同一个步骤比 36 °C 时慢一倍左右（段位编辑器那一步 116 ms 对 57 ms）。首页静止时每帧仍在画，手机不会自己凉下来，所以每轮跑完要 `am force-stop` 关掉游戏，测量前用 `dumpsys battery` 记下温度，两轮温度差太多就不比。

### 启动时读档案

启动第二帧里的 `home.profile` 拆开看，几乎全在第一次 `PlayerProfileStore.Read()`（121 ms），之后每次回到首页同样的读取只要 1–4 ms。冷的那一次里，解析游玩记录约 35 ms，其余是第一次读金币、成就领取、段位存档这些小文件，以及第一次反序列化各个类型。现在 `LibraryEntryPoint.Awake` 调用 `PlayerProfileStore.Local.Preload()`，在资源包和启动画面准备期间用后台线程做两件事：

- `RankingHistory.Preload` 先把游玩记录读好、排好。第一次需要时如果文件长度没变就直接接过来，变了就照常同步读。`PlayerProfileStoreTests.AHistoryReadAheadIsUsedOnlyWhileTheFileIsAsItWas` 覆盖。
- 另一份备用的 `PlayerProfileStore` 把头像、金币、成就领取、段位存档和成就进度读一遍再丢掉。它只读不写，也不碰主线程的缓存，作用是把 JSON 读取器的初始化和文件缓存先做掉。

同一台手机上，启动第二帧的 `profile.read` 从 121 ms 降到 16 ms，`home.profile` 从 130 ms 降到 24 ms，这一帧从 325 ms 降到 226 ms。剩下的主要是首页曲库文字的字形预热（这一帧 +195 个字形），以及曲包索引的第一次读取（`home.readPackages` 10–17 ms）。曲包索引在没有快照时会扫描目录并写快照，不能照搬只读的做法，留着没动。规则整理在 [界面的帧预算](../coding-standards/12-ui-frame-budget.md)。

同一轮修了设置标签首次进入时整行闪白：开关行和链接行的按钮在弹窗已显示时创建，颜色过渡会从不透明白色渐隐 0.15 秒。`LibrarySettingRows.MakeRowButton` 和 `PackWidgets.RowButton` 现在创建后立即落到常态颜色，`SettingsPanelTests` 覆盖。真机上还没有肉眼确认。

## 代码从哪里读

| 入口 | 实现与维护要点 |
| --- | --- |
| 首页调度 | `HomeScreen.PrepareHomePage`、`HomePageScreen.PrepareEntry`。首页滑动停稳后只轮转当前页的卡片。选中入口后，数据准备与入场动画并行，主线程每帧约 2 ms 的预算在步骤之间检查。单个过大的构建步骤仍然会超时 |
| 字体与形状 | `FontAssetRebuilder.BakeLibraryGlyphs` 从固定 UI 文案收集中文字形。中黑、粗体各新增 360 个，分别在原 2048² 图集上持久化到 1,094 个，无需新图集页。更新生成资产时同步 `Tools/generated-assets.txt`。玩家自定义文案仍走动态字库。`LibraryShapes.RoundPreload` 提供工作线程绘制、主线程上传的现成范例 |
| 资源包界面 | `PackScreen.Build`、`PackOverviewPage.Build` 提前分步构建总览。`PackScreen.PrepareSelectedEntry` 在卡片展开期间用工作线程打开共享存储（`MaterialPackStore.OpenSharedAsync`）并读取索引，`SetPresented` 直接使用读到的结果；其他入口仍同步读取。入场淡入允许点击，返回、导入、模式选择和列表具有优先级。保留自动演示和存档中选择的资源包 |
| 资源包演示 | `PackDemo.StartAsync` 在后台解析配置绑定。`LiveViewFactory.CreateDemoViewsAsync` 异步载入并实例化视图，摄像机在准备期间停用。`LiveFrontView.PrepareDemoEffectsAsync` 在开始播放前分帧建立相同的打击与长按特效池，并关掉曲目信息页。`LiveDemoController.BeginAsync` 把视图设置、背景载入和开局各放一帧，期间摄像机画进一张备用纹理，正在播放的旧演示暂停。静音预览在开启声音时才加载音效包。正式打歌和商店舞台预览继续使用原同步入口 |
| 服务器 / 商店 | `ServerListPage.Build` 分步建列表，服务注册表变更时刷新。`ShopScreen.PrepareContent`、`ShopView.PrepareNextTile` 分步准备商品卡和静态文字；余额、拥有和使用状态在进入时更新 |
| 剪辑 / 段位 | `ClipsScreen.PrepareSelectedEntry` 在工作线程读取并排序已保存的剪辑、模板。最终版的 `ClipsView.PrepareEntryWidgets` 按实际存档数量预建控件，点击时仍读取最新数据。`DanScreen.Reload` 只读段位相关奖牌数据，避免打开段位时读取完整玩家档案 |
| 设置标签 | `LibrarySettingsPanel.SelectTab` 按标签延迟构建，每个标签独立持有 `LibrarySettingRows`，切换时只刷新当前控件。开发页的 `LocalLogPanel.Refresh` 仍会读取日志文件；如果重现明显停顿，记录当时日志数量和耗时 |

这些首页入口和弹窗在 Library 场景内创建。已有曲库预加载可以继续复用。可移到工作线程的有文件读取、解析、排序和像素计算；UI 对象创建、TMP 绑定、纹理上传则通过分步执行或 Unity 的异步 API 准备。首次比再次慢时，先确认首次承担了哪些工作，再选预加载时机。

## 两个容易重新引入的回归

- **演示取消。** Unity 正在把异步实例接入层级时，直接取消原生实例化曾触发 103 条相同的 `AssetChangedNotifier: Cannot unsubscribe an invalid EntityId.` 断言。当前实现立即撤销展示请求，让已发起的实例化完成，再检查请求是否仍有效并清理隐藏对象。复现必须等到 `LiveDemo/PreparingViews` 已创建再退出。只在 280 ms 防抖窗口内返回会漏测。
- **演示里的曲目信息页。** 它必须在视图首次激活之前关掉。先激活再关时，演示启动确实变快，但首次回到首页那一帧从约 30 ms 变成约 100 ms：首页第一个文字多花了约 73 ms。每次改演示启动顺序后，都要另测首次离开资源包的那一帧，进场采样窗口覆盖不到它。
- **隐藏页面的文字。** 上一轮提前创建控件时曾出现按钮标签宽度为零。核对个人页和实际按钮文字的截图，保留 `LibraryUi.CreateText` 的文本初始化顺序，以及 `ProfileHistoryInteractionTests` 的相关断言。

## 下次恢复真机验证

1. 先确认要测的包。用 `Get-FileHash -Algorithm SHA256` 核对本地 APK。保留原存档覆盖安装，手机解锁后记录刷新率、首页页码和当前资源包预设。旧版与新版均用同一路径、同一存档，重启进程测首次，同进程返回再进入测复开。
2. 优先测资源包。分别记录点击至界面可操作、演示准备期间提前返回是否生效，以及演示首帧前后的最长间隔。重进保留至少 7 秒采样，并截图确认判定与连击在播放。另走一遍本地谱面自动演奏，观察普通打击及长按特效。
3. 然后测剪辑。翻到练习首页后，一轮尽快点击，一轮停留到预加载完成再点。记录翻页及停留期间的峰值、剪辑首开和复开，核对列表、第一段剪辑的步骤与时长。这样可以发现卡顿有没有被挪到首页。
4. 如仍有长帧，再分别给数据读取、UI 绑定、TMP 首次绘制、特效池建立和演示第一帧加计时。资源包第一版曾在点击后约 0.54–0.68 秒和 0.91–1.24 秒分别出现长帧，分段采样比只取总耗时更容易确定下一步。

本工作区保留了下列 PowerShell 脚本。在独占已解锁的 PLQ110、覆盖安装完成后，从仓库根目录运行，传入新的标签可保留历史样本。脚本内有本机设备标识和横屏触点，换手机前需核对。构建、脚本、原始帧、截图和 XML 均在 Git 忽略目录；换机器时可复制 `TestResults` 和所需 APK。

```powershell
./TestResults/ui-entry-extra.ps1 -Version NextA -Section Resources
./TestResults/ui-entry-extra-resources-interrupt.ps1 -Version NextA
./TestResults/ui-entry-extra.ps1 -Version NextA -Section Clips
./TestResults/ui-entry-extra-home-idle.ps1 -Version NextA
```

只有干净检出时也可手工重建同一指标。用 `adb shell dumpsys SurfaceFlinger --list` 找到游戏的 `SurfaceView[io.github.opensekai/…](BLAST)#…` 层。点击前后每约 0.28 秒读取该层的 `--latency` 环形缓冲，取每行第二列实际呈现时间，剔除 0 和最大整数哨兵，汇总去重排序，相邻差值除以 1,000,000 得到毫秒。同一次呈现可能出现在多次读取中。截图放在帧时间窗口之外，结束时核实点击到达了预期页面。稳态打歌另有 [FPS 采集工具](../../Tools/measure-android-fps.ps1)。

## 验证证据

| 本机文件（均在 `TestResults/`） | 内容 |
| --- | --- |
| `ui-entry-extra-pages-baseline.txt`、`ui-entry-extra-hotspots-baseline-repeat.txt` | 基线页面与热点复测。设置初测另见 `ui-entry-extra-settings-baseline.txt` |
| `ui-entry-extra-pages-pagesv1.txt`、`ui-entry-extra-hotspots-pagesv1-repeat.txt`、`ui-entry-extra-practice-pagesv1-repeat.txt` | 第一版页面、热点、剪辑与段位复测。设置详见 `ui-entry-extra-settings-pagesv1.txt` |
| `ui-entry-extra-resources-interrupt-pagesv1.txt`、`ui-entry-device-extraPagesV1ResourcesInterrupt*` | 第一版准备中返回、回到首页、重进播放的 7 秒窗口和截图 |
| `ui-first-display-extraV1b*.txt`、`ui-first-display-extraFinalA*.txt`、`ui-first-display-extraFinalB*.txt`、`ui-entry-extra-extra*HomeIdle.txt`、`ui-entry-device-extraFinalA*` | 最终版复测与同场第一版对照的原始帧和截图，含演示中断、立刻点击剪辑和自动演奏 |
| `ui-timing-Timing*.txt`、`ui-timing-Fix*.txt` | 分段计时日志。Timing 是改动前，Fix1–Fix9 是各轮尝试；Fix1–Fix6 记录了首次回首页的回归，Fix9 是定稿做法 |
| `ui-first-display-extraEntry*.txt`、`ui-entry-extra-extraEntryAHomeIdle.txt`、`ui-entry-device-extraEntryA*` | 进场版的原始帧和截图，含首次与再次离开、演示中断、剪辑、首页空闲和自动演奏 |
| `ui-entry-home-menu-Edit.xml`、`ui-entry-home-menu-Play.xml` | 62 项 EditMode 和 10 项 PlayMode 专项回归通过。涉及字体、设置、商店、演示谱面、首页、服务器、剪辑和段位 |
| `ui-entry-pack-demo-cancellation-red.xml`、`ui-entry-pack-demo-regression.xml` | 精确取消时机的失败记录与修复后的 12/12 通过记录，包含演示播放、退出、重进、声音开关和共用特效 |
| `ui-entry-clips-regression.xml` | 最终版追加剪辑预建后，首页进入剪辑并打开选谱、剪辑播放与从暂停退出两项通过 |
