# 模块 F（奖牌 / medals）— 独立审查员 F-R2

范围：`App/UI/Medals`（44 个生产文件，全部新增）+ `Tools/medal-lab`（工具 2 个文件）。
视角：数据与契约（定义表 ↔ 解锁条件、佩戴槽位持久化与「一家族一枚」、成就奖牌排序、段位/皆传档位判定、未知 id 回退、序列化兼容、medal-lab 与运行时同源）。
只读静态审查，未运行 Unity / 未构建 / 未改仓库。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | P2 | 帧纹理静态缓存按「档位 × 精确尺寸」无上限累积且永不释放 | `App/UI/Medals/MedalFrames.cs:19` | 中（需真机内存实测） |
| 2 | P3 | medal-lab 逐字复制 `MedalPlate`/`MedalChip` 的布局常量与文字宽度估算，图与结论可能与游戏不一致 | `Tools/medal-lab/MedalLab.cs:18` | 高 |
| 3 | P3 | `MedalStep.Level` 由目标表声明顺序推导，与 id 里的 `Number` 无任何绑定断言 | `App/UI/Medals/SpecialPlateArt.cs:72` | 高 |
| 4 | P3 | 槽位数 2 在 UI 里硬编码，且 `MedalCopy.Slot` 无边界检查 | `App/UI/Medals/MedalLook.cs:79` | 高 |
| 5 | P3 | `MedalEmblemView` 的复用缓存键漏了 `disc` | `App/UI/Medals/SpecialMedalView.cs:131` | 高（隐患，当前不发作） |
| 6 | P3 | 「特殊档」只存在于运行时构造的 look 里，share text 写不出 tier 5，该帧渲染色与文案不符且无测试 | `App/UI/Medals/MedalLook.cs:65` | 中（当前 `_granted` 为空，不可达） |

模块结论：**修完 P1 可发布**——本模块没有 P0/P1。数据契约的主体（103 个奖牌目标的家族/档位/等级/成就 id 一一对应、佩戴槽位「一家族一枚」在写入与读取两处都落到实处、成就奖牌按 id 排序、皆传/真·皆传 11–14 的四段绘制与 γ/δ 的特殊显示、未知 id 静默降级）我逐条核过，是对的。风险集中在**纹理内存**（#1）与**工具同源性的假象**（#2）。

---

### [P2] 帧纹理静态缓存按「档位 × 精确尺寸」无上限累积且永不释放

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalFrames.cs:19`、`:26`、`:38`、`:50`、`:122`；尺寸来源分散在 `MedalPicker.cs:292`（400×80）、`ProfileView.cs:494`（488×62）、`AchievementRewardPanel.cs:62`（640×136）、`DanAwardCeremony.cs:124`（760×160）、`DanView.cs:138`/`:193`/`:528`、`DanResultPage.cs:163`、`DanSharePanel.cs:86`、`DanEditorPanel.cs:152`、`DanPreparePanel.cs:57`、`DanCourseOverlay.cs:538`
- **证据**：
  ```csharp
  // MedalFrames.cs:19
  private static readonly Dictionary<(int Tier, int Width, int Height), Task<Frame>> _frames = new();
  // MedalFrames.cs:42 —— 每档每尺寸都按 1.5 px/单位重新光栅化两份 RGBA32
  MedalArt.RenderFrame(tier, size.x / size.y, size.y * DEVICE_SCALE, out var strokes, out var lights, ...);
  // MedalFrames.cs:130 —— HideAndDontSave，无 Evict / Destroy
  hideFlags = HideFlags.HideAndDontSave
  ```
  文档注释自己写着 "they are kept for the app's life"（`MedalFrames.cs:11`）。
- **触发**：一次会话里把这些页面都走一遍（段位页 → 成就奖励 → 个人信息 → 选择奖牌），并且让 1–4/5 档的奖牌都显示过一次。按 `Render()` 的公式实算：760×160 的帧为 1276×360 px，单张 RGBA32 = 1.75 MiB，`strokes` 与 `lights` 各一张 = 3.5 MiB，×5 档 ≈ 17.5 MiB；640×136 每档 2.5 MiB、×5 ≈ 12.6 MiB；488×62 与 400×80 各约 4.5 MiB；其余尺寸 2–8 MiB 不等。全部组合约 40–70 MiB 常住显存，且不会因为离开页面而归还。
- **影响**：低端 Android（项目唯一发行平台）上这层常驻纹理叠加页面其它资产，存在被系统回收/OOM 的现实余量不足；另外每张首次显示时 `CreateTexture` + `SetPixelData` + `Apply` 都在主线程上传 1–4 MiB，形成一次性掉帧尖峰（`ShowFrameAsync` 的 await 续体就在主线程）。
- **置信度**：中。尺寸集合由各调用方字面量固定（约 12 种），最坏值取决于玩家实际把哪些档位/页面组合打开过；需要真机 Memory Profiler 确认。
- **建议**：帧是纯矢量，按 `(tier, aspect)` 在固定密度下只光栅化一次、用 Sprite 尺寸缩放（同 `MedalArt.RenderCompactFrame` 的思路），或给小尺寸/少用档位加 LRU 上限并在页面退出时释放；顺带把各调用方的尺寸字面量收进一个共享常量表，避免尺寸种类继续增长。
- **需实测**：是。真机 Memory Profiler，按「段位页 → 成就奖励 → 个人信息 → 选择奖牌」顺序全档位浏览。

### [P3] medal-lab 逐字复制 `MedalPlate`/`MedalChip` 的布局常量与文字宽度估算，图与结论可能与游戏不一致

- **位置**：`Tools/medal-lab/MedalLab.cs:18`（常量区）、`:306`（重算 TextEnd）、`:400`（`TextWidth`/`ChipWidth`）；对应 `App/UI/Medals/MedalPlate.cs:24`、`:258`、`App/UI/Medals/MedalChip.cs:18`、`:162`；`Tools/medal-lab.ps1:69`（编译源）
- **证据**：
  ```csharp
  // MedalLab.cs:19-23 —— 与 MedalPlate.cs:24-37 / MedalChip.cs:18-28 逐字相同
  private const float BAND = 1.04f;
  private const float GRADE = 1.16f;
  private const float SPECIAL_ART = 0.7f;
  private const float LABEL = 0.38f;
  // MedalLab.cs:306 —— 用字符宽度估算
  float text = TextWidth(row.Medal.Label, faceHeight * LABEL) / h;
  // MedalPlate.cs:258 —— 游戏里用 TMP 实测
  float text = _label.GetPreferredValues(_look.Label).x / _size.y;
  ```
- **触发**：改动 `MedalPlate`/`MedalChip` 的任一布局常量或字号策略后，按文档用法跑 `pwsh -NoProfile -File Tools/medal-lab.ps1 -Series <S> -Out <png>`。
- **影响**：**定义表是同源的**（脚本编译 `Assets/Game/Runtime/OpenSekai` 的真实源码，`AchievementGoals`/`MedalStep`/`SpecialPlateArt` 都取自运行时，清单不可能与游戏内定义表分叉），但**版式不同源**：工具会按旧几何出图并给出「顶点数/越界/明暗」结论，评审据此判断「版式没问题」时游戏内可能已经错位。尤其 `PlateSpace.TextEnd` 是 20 多个绘制文件里右侧装饰的起点边界（如 `SpecialPlateArt.Mastery.cs:77`、`SpecialPlateArt.ChartMap.cs:118`、`SpecialPlateArt.NearMiss.cs:321`），它随文字宽度变化，工具用估算值、游戏用 TMP 实测值，两者天然不可能严格一致。
- **置信度**：高（常量重复与两种测量方式都是代码事实）。
- **建议**：把 `BAND`/`GRADE`/`GRADE_END`/`LABEL`/`CHIP_*` 提成 `MedalPlate`/`MedalChip` 的 `internal const`（或一个共享的几何结构），让 lab 直接引用；文字宽度用固定占位并把「工具不测量真实排版」写进报告抬头。
- **需实测**：否。

### [P3] `MedalStep.Level` 由目标表声明顺序推导，与 id 里的 `Number` 无任何绑定断言

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.cs:72`（`TryOf`）；表在 `App/Library/Storage/AchievementGoals.cs:114`
- **证据**：
  ```csharp
  // SpecialPlateArt.cs:77-87
  int level = 0;
  int levels = 0;
  foreach (AchievementGoal other in AchievementGoals.All)          // 顺序 = 声明顺序
  {
      if (other.Series != goal.Series || other.MedalName == null) continue;
      levels++;
      if (ReferenceEquals(other, goal)) level = levels;
  }
  MedalEmblemArt.SeriesOf(faceId, out int number);                 // number = id 里的数字
  step = new MedalStep(goal.Series, number, level, levels, goal.MedalRare);
  ```
- **触发**：往某个系列的中间插入一个新目标（例如给 HOLD 加一档放在 HOLD-03 之后），或把某系列的声明块挪到文件别处。
- **影响**：`Level` 静默改变，而 `Number`/id/解锁条件不变。`Level` 驱动 `Rise`、`IsTop` 和每个绘制文件的档位步进（`SpecialPlateArt.Mastery.cs:77` 的 `_traceRight - 0.42f - 0.46f * _rank`、`SpecialPlateArt.Chromatic.cs:104`、`SpecialPlateArt.DanClears.cs:94` 等），结果是整套「低阶更朴素、高阶更繁复」的画法整体错位一格，但没有任何测试会失败——现有测试都是按 id 断言画面（`AchievementMedalArtTests.cs:182` 只验证 1–6、7–10 每级递增），没有任何断言约束「声明顺序 == id 升序」。
  注意 `Level ≠ Number` 是有意的：我核过全部 103 个奖牌目标，21 个系列两者不同（`SET-03..06` → Level 1..4，`GREAT-02..05` → 1..4，`MAP-04..06` → 1..3 等），所以不能简单改成「用 id 数字当 Level」。
- **置信度**：高。
- **建议**：加一个 EditMode 断言（或在 `AchievementGoals` 静态构造时校验）「每个系列的声明顺序等于 id 数字升序」；更稳的做法是按 id 数字 `<=` 当前目标来计级，与表序解耦。
- **需实测**：否。

### [P3] 槽位数 2 在 UI 里硬编码，且 `MedalCopy.Slot` 无边界检查

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalLook.cs:79`、`:83`；`App/UI/Medals/MedalPicker.cs:67`、`:68`、`:201`、`:327`
- **证据**：
  ```csharp
  // MedalLook.cs:78-83 —— 只有两块，且不夹取
  private static readonly string[] _slots = { "第一块", "第二块" };
  internal static string Slot(int slot) => _slots[slot];
  // MedalPicker.cs:67-68
  _modal.Subtitle.text = "…可佩戴两块奖牌，在个人信息和首页展示。";
  _tabs = new HomePageTabs(_modal.Body, new[] { MedalCopy.Slot(0), MedalCopy.Slot(1) }, …);
  ```
- **触发**：把 `Medal.SLOTS`（`App/Library/Storage/Medal.cs:51`）改成 3 或 1。`ProfileView.cs:191` 与 `HomePlayerCards.cs:82` 都按 `Medal.SLOTS` 循环所以没事，但选择奖牌卡片的标签数组恒为 2 项，`slot == 2` 时 `MedalCopy.Slot(2)` 直接 `IndexOutOfRangeException`（打开卡片或渲染槽位状态时崩），`_worn[_slot]` 也会越界。
- **影响**：`Medal.SLOTS` 名义上是单一来源，实际被 UI 的二项数组、文案和 `Slot()` 的无检查索引架空了；扩槽位时以崩溃而不是编译错误的形式暴露。
- **置信度**：高。
- **建议**：`_slots` 由 `Medal.SLOTS` 生成（或在 `Slot()` 里 `Mathf.Clamp` + 断言），标签数组与副标题也从 `SLOTS` 拼出来。
- **需实测**：否。

### [P3] `MedalEmblemView` 的复用缓存键漏了 `disc`

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialMedalView.cs:131`、`:143`、`:156`
- **证据**：
  ```csharp
  private (string Id, Color Ink, float Size, bool Muted) _drawn;   // :131 —— 没有 disc
  internal void Show(string id, Color ink, float size, bool muted = false, bool disc = false)
  {
      var wanted = (id, ink, size, muted);                          // :145
      if (wanted.Equals(_drawn)) return;                            // :146 —— 先返回
      SpecialPlateArt special = SpecialPlateArt.Create(id);
      if (disc && special != null && !special.HasDisc) special = null;  // :156 —— 影响绘制，却不在键里
  ```
- **触发**：同一个 `MedalEmblemView` 先以 `disc:false` 显示某 id/颜色/尺寸，再以 `disc:true` 显示完全相同的参数（或反向）。
- **影响**：第二次直接返回第一次的画：该画「圆盘」的地方画了系列徽记的整体版本，或者反过来。目前每个实例只服务一种上下文（`MedalPlate.cs:108` 只用默认 false，`AchievementMedal.cs:208` 只用 true），所以今天不发作，但这是一个隐藏契约——以后把某个 view 复用到两种位置就会静默画错。
- **置信度**：高（代码事实；影响是潜在的）。
- **建议**：把 `disc` 纳入缓存元组，或去掉该参数、用两个实例区分两种画法。
- **需实测**：否。

### [P3] 「特殊档」只存在于运行时构造的 look 里，share text 写不出 tier 5，该帧渲染色与文案不符且无测试

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalLook.cs:61`；`App/Library/Storage/Medal.cs:16`（`IsKnown` 只接受 0–4）；`App/Playback/DanDefinition.cs:82`（用 `IsKnown` 校验 share text 的 `style.tier`）；`App/UI/Medals/MedalArt.cs:161`（`Clamp` 接受 5）；`App/UI/Medals/DanSpecialPlates.cs:54`（`_granted` 为空）
- **证据**：
  ```csharp
  // MedalLook.cs:63-66 —— 特殊段位牌在运行时被抬到 SPECIAL
  if (special != null && SpecialPlateArt.Has(special))
      return new MedalLook(definition.Label, definition.Emblem, null, DanStyles.ParseColor(definition.Color),
          MedalTiers.SPECIAL, definition.Grade, false, special);
  // Medal.cs:16 —— 但数据校验只认 0..4，所以任何 share text 都写不出 5
  public static bool IsKnown(int tier) => tier >= LOWEST && tier <= TOP;
  // MedalArt.cs:42 —— tier 5 不是棱镜；Frame 走 tier>=4 分支
  internal static bool IsPrismatic(int tier) => Clamp(tier) == MedalTiers.TOP;
  ```
- **触发**：在 `DanSpecialPlates._granted` 里补第一行（该功能目前没有任何条目，整条路径不可达），并且该绘制没有覆盖 `KeepsTierFrame`（默认 `false`）。
- **影响**：`MedalArt.RenderFrame(5, …)` 会画出「有星阶/虹阶的全部装饰但不是 ALL PERFECT 棱镜色」的一版帧、用奖牌色描边，而 `MedalCopy.Tier(5)` 文案是「特殊」；同时这条渲染路径完全没有测试（`AchievementMedalArtTests` 只覆盖成就奖牌，`DanSpecialPlates` 的空表使 `MedalLook` 的 SPECIAL 分支从未被执行），没有 `KeepsTierFrame` 的 art 会得到一版无人设计过的边框。
- **置信度**：中。当前不可达（`_granted = { }`），属「功能已就位但契约未闭合」；需要产品确认「特殊段位牌到底要不要 tier 5 的帧」。
- **建议**：让 `MedalTiers.IsKnown` 明确表达「段位牌只有 0–4、SPECIAL 是运行时合成值」，并在 EditMode 测试里 `RegisterForTests` 注册一个 `DanSpecialPlates.Entry` 覆盖这条渲染路径（顺带断言 `KeepsTierFrame` 的两种取值）。
- **需实测**：否。

---

## 覆盖与未读

**逐行读过（模块 F 内核，12 个文件）**：`MedalLook.cs`、`MedalChip.cs`、`MedalPlate.cs`、`MedalPicker.cs`、`SpecialMedalView.cs`、`SpecialPlateArt.cs`、`MedalArt.cs`、`MedalFrames.cs`、`MedalGradePicker.cs`、`MedalGradeTicker.cs`、`DanSpecialPlates.cs`、这两个文件对应的两个测试（`MedalPickerTests.cs`、`AchievementMedalArtTests.cs`），以及 `Tools/medal-lab/MedalLab.cs`（660 行全读）和 `Tools/medal-lab.ps1`。

**为判断契约而读的模块外文件**：`App/Library/Storage/Medal.cs`、`AchievementGoals.cs`、`PlayerProfileStore.Medals.cs`、`PlayerProfileStore.Dan.cs`、`App/Playback/DanDefinition.cs`（相关段）、`AchievementCopy.cs`、`AchievementSeriesCopy.cs`、`ProfileScreen.cs`（佩戴/刷新/返回段）、`ProfileView.cs`（槽位段）、`HomePlayerCards.cs`（徽章段）、`AchievementMedal.cs`（绑定段）、`VectorGraphic.cs`、`VirtualListLayout.cs`。

**只做模式级扫描（未逐行读正文，约 30 个绘制文件）**：全部 `SpecialPlateArt.*.cs`。对这些文件我只用 grep 核了四类契约点：`step.Number/Level/Rise/IsTop/Rare` 的使用（绝大多数正确地用 `Level`，`MasteryEarly`/`MasteryLimit` 用 `Number` 且因为 FCLVL/APLVL 的 Number==Level 而等价）、`Animated`/`KeepsTierFrame`/`DrawsGrade`/`DividesGrade`/`HasDisc` 的覆盖（都是常量，不依赖尚未设置的 `PlateSpace`，符合基类注释的约定）、`Emblem` 覆盖（抽样确认用 -0.5..0.5 的绝对坐标，不读 `Space`）、`Space.TextEnd` 的用途。绘制本身的几何正确性只由现有测试（顶点数/越界/互异/逐级递增）兜底，我没有逐条验算。

**未读**：`MedalEmblemArt.cs` 的后 350 行（各系列徽记的具体画法）、`SpecialPlateArt.Mastery*.cs` 与 `Omega.cs` 的主体（合计数千行纯绘制）、`MedalGradeTicker` 之外的 `MedalClock` 使用方。

**已核实为「没问题」、不作为发现**（避免父会话重复怀疑）：
- 家族/档位/等级/成就 id 的一一对应：103 个奖牌目标，id 唯一、每系列无重复等级字母、档位都在 0–5、`MedalFrameTier` 只对 `CODA-01` 特判为 4（让「终乐章」保留虹阶棱镜边框），与 `MedalLook.Of` 取 `MedalFrameTier` 一致，测试 `AchievementMedalArtTests.cs:61` 也钉住了这一点。
- 「一家族一枚」：写入在 `PlayerProfileStore.Medals.cs:17`（同家族换位/清空另一槽），读取在 `:83`（同家族只留靠前一块）两处都落地；`MedalPicker` 只是展示，不承担约束，与文档一致。
- 成就奖牌排序：`PlayerProfileStore.Medals.cs:113` 按 achievement id 序数排序；所有 id 都是两位零填充、同一系列连续声明，序数与「系列 + 等级」同构（`FCLVL-12/13/14` 的等级字母是 ω/γ/δ 这种刻意错序，但按 id 排序时仍与关卡序一致）。
- 未知/缺失 id 回退：佩戴键找不到对应奖牌 → `WornMedals` 映射为 null（该槽显示空），`WearMedal` 拒绝未拥有的键（`InvalidOperationException`），未知成就 id → `AchievementCopy.For` 走 `FromMetric`，未知系列 → 保留 tint + 档位边框并把系列名交给 `MedalEmblemArt`（绘制为空白，但新系列若缺徽记会被 `AchievementMedalArtTests.cs:57` 断言挡住）。没有发现崩溃路径。
- 序列化兼容：`dan.json` 的 `Worn` 是字符串数组，长度必须等于 `Medal.SLOTS`，旧档的 `Equipped`（按段位 id）在反序列化时迁到第 0 槽；成就键不做「必须已拥有」校验（注释明说是为了不与成就档案耦合），丢失时只是不显示。
- `MedalPicker` 的虚拟池：我按 `BindRows` 的 `row = first + ((place/COLUMNS - first) mod poolRows + poolRows) mod poolRows` 逐行推演了 `first→first+1`、`first→first+2` 的情况，每次只有「新进入视口的那一行」所在的道具被换绑重绘，其余保留；`MedalPickerTests.cs:90`-`:94` 也用 `Is.SameAs` 钉住了这条性质。类注释里「row r 总取 pool 的 (r mod pool rows) 那对」这句描述与实现（相对 `first` 取模）不符，但行为正确，不算缺陷。

**剩余风险**：三处我明确知道没有验证、也无法在静态审查里验证的：(a) 绘制在真机小尺寸/低 DPI 下的可读性，只能靠截图会话；(b) 极长奖牌名（如「不落幕的安可 ω」）在 400×80 的拾取器 plate 与 36 高的 chip 上的截断行为——`MedalChip.SetText` 用 `GetPreferredValues` 在可能已被自动缩放过的 `fontSize` 下测宽，理论上会偏小（未实测，故未列为发现）；(c) 纹理内存的真实水位（#1 的置信度只到「中」）。
