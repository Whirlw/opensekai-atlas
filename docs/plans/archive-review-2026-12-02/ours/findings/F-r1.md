# 模块 F（奖牌 / medals）— 独立审查员 F-R1

- 提交范围：`c8a4891b` → `af6b4f73`（HEAD）
- 范围：`Assets/Game/Runtime/OpenSekai/App/UI/Medals`（44 个生产文件，16.2k 新增行）+ `Tools/medal-lab`（2 文件）
- 主视角：**运行时正确性与状态机**（选牌 / 佩戴 / 长按奖励 / 关闭时机、一家族一枚、成就牌与段位牌映射、四个页面的状态源是否同源、picker 重入与列表刷新、`SpecialPlateArt.*` 共享基类的生命周期）
- 只做静态审查：未运行 Unity、未构建、未改仓库

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | P2 | 紧凑绘制（picker / chip）仍为每块稀有奖牌建 2 张独立 Canvas 的 motion 图层，逐帧重绘、多数在 compact 下画不出东西 | `SpecialMedalView.cs:62`、`:78`；`VectorGraphic.cs:88` | 中（需真机） |
| 2 | P3 | medal-lab 的 `profile` 场景按 488×62 绘制，真实个人信息牌是 400×80——已漂移，而它是 Unity 外唯一的验证手段 | `MedalLab.cs:175`、`:253` vs `ProfileView.cs:40`、`:494` | 高 |
| 3 | P3 | `MedalPlate` 的灰显状态由调用方「按顺序补齐」维护，且两处调用方顺序相反；漏一步就永久灰显 | `MedalPlate.cs:152`、`:163`、`:171`；`MedalPicker.cs:356`；`ProfileView.cs:266` | 高 |
| 4 | P3 | 空槽点「不佩戴」无音效、无 toast、无任何视觉变化（被相等判断提前返回） | `ProfileScreen.cs:371`；`MedalPicker.cs:246` | 高 |
| 5 | P3 | 「段位特殊奖牌」表为空时，它的唯一守卫测试 `EveryGrantedPlateNamesACourseAndIsDrawn` 是空转；解析失败只 `LogError` 后静默降级 | `DanSpecialPlates.cs:97`；`DanSpecialPlatesTests.cs:92` | 高 |
| 6 | P3 | `MedalPicker` 的「每步 4 块」预算只约束绘图、不约束 Tile 的 UI 构建；纯非 play 模式（编辑器/截图）走另一条路径完全没有预算 | `MedalPicker.cs:111`、`:215`、`:219` | 中 |
| 7 | P3 | `MedalGradeTicker` 用 `GetComponent` + `AddComponent` 懒挂，`Run` 的「停表」分支只在 `letters == null` 时生效；`enabled=false` 的 ticker 留着旧委托 | `MedalGradeTicker.cs:23-37`；`SpecialMedalView.cs:108` | 中（隐患） |

计数：**P0 0 / P1 0 / P2 1 / P3 6**。

**模块结论：无阻塞，可发布。** 我的主视角（状态机与共用状态源）逐条核过，是对的，没有 P1：选牌/佩戴/交换、一家族一枚、长按不误触、picker 重入与关闭时机、四个页面的奖牌 look 都收敛到 `MedalLook` 一个入口（见文末「正面结论」）。剩余风险是紧凑绘制的逐帧成本（#1）与工具/状态维护的三处陷阱。

---

## 与其他审查员重叠的部分（我核实过，不重复展开）

这三条已由 F-R2 / F-R3 报出，我复核后**确认成立**，不另开条目：

1. **`MedalFrames` 纹理按 (tier, 宽, 高) 永久缓存、RGBA32、无淘汰**（`MedalFrames.cs:19`/`:26`/`:122`）。我独立按 `Render()` 公式复算：760×160 的牌 → 1276×360 px，单张 1.75 MiB，`strokes`+`lights` = 3.5 MiB/档，五档 ≈17.5 MiB；400×80 → 0.92 MiB/档。**确认是 P2**，需真机 Memory Profiler。
2. **`MedalStep.Level`（序数）与 id 后缀 `Number` 无绑定断言**（`SpecialPlateArt.cs:72`、`:217`、`:237`）。我另补一个细节：`Rank(number) => (number - 7) % 4 + 1` 隐含「7..10 连续」与「11 起换序列」，`MasteryLimit.cs:18-37` 又用 `step.Number switch { 12,13,14 }`；`AchievementMedalArtTests.cs:182-200` 只断言「相邻等级顶点递增」，编号错位不会被任何测试发现。**确认**。
3. **`Backwards()` 只按点数判缓存失效，同一 art 换尺寸后沿用旧反向轮廓**（`MasteryLimit.cs:481`/`:979`、`MasteryStar.cs:788`）。我确认可达路径：`MedalChip.SetText → SetWidth → _special.Draw` 会对**同一个** art 实例用新的 aspect 再 `SetSpace`（`MedalChip.cs:137-142`、`MedalChip.cs:164`），所以不是纯理论。

**一处需要更正 F-R2 的证据**：F-R2 的 P2 与 #2 把个人信息牌写成 `ProfileView.cs:494（488×62）`，实际 `ProfileView.cs:40-41` 是 `MEDAL_WIDTH = 400f` / `MEDAL_HEIGHT = 80f`。488×62 这个数字来自 `MedalLab.cs:175`（lab 自己的 `profile` 场景），也就是说 **F-R2 把 lab 的尺寸当成了页面的尺寸**——这恰好就是下面 #2 那条漂移。合并时请以 400×80 为准。

---

### [P2] 紧凑绘制仍为每块稀有奖牌建 2 张独立 Canvas 的 motion 图层，逐帧重绘且多数在 compact 下画不出东西

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialMedalView.cs:62`（创建）、`:78-79`（无条件按 animated 提交）；`Assets/Game/Runtime/OpenSekai/App/UI/VectorGraphic.cs:88-93`（每帧 `SetVerticesDirty`）；代表性的空转：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.Mastery.cs:161`
- **证据**：
  ```csharp
  // SpecialMedalView.cs:62 —— moving 只看 Animated && !muted，不看 Space.Compact
  bool moving = art.Animated && !muted;
  if (moving && _groundMotion == null) {
      _groundMotion = VectorGraphic.Create("SpecialGroundMotion", _back, ownCanvas: true);
      _frameMotion  = VectorGraphic.Create("SpecialFrameMotion",  _front, ownCanvas: true);
  }
  // :78 —— 之后每帧都走一遍（VectorGraphic.Update 只判「动画中且可见」）
  _groundMotion.Show(moving ? art.GroundMotion : null, size.y, true);
  // SpecialPlateArt.Mastery.cs:161 —— compact 下这次绘制其实什么都不画
  internal override void GroundMotion(VectorMesh m, float time) { if (Space.Compact || !Step.Rare) return; ... }
  ```
- **触发**：玩家拥有多块稀有（虹阶/特殊，`MedalTier >= TOP`）奖牌时打开「选择奖牌」。picker 的池是 `poolRows * COLUMNS`，1080 高屏实测为 16 块（`MedalPickerTests.cs:20` 的 `MOST_TILES = 16`），其中每块稀有牌都在 80 高的小牌上建 2 个带 `Canvas` 的 `VectorGraphic` 并常驻逐帧重绘；而 `MedalPlate` 的 `_groundMotion` 只在该系列 compact 下确实有动作时才有意义。首页的两块 chip 同理，永久持有 4 个独立 Canvas（`MedalChip.cs:137-142` → `SpecialMedalView.Draw`）。
- **影响**：一屏最多 32 个独立 Canvas（= 32 次额外批处理/绘制调用）+ 32 次每帧 `OnPopulateMesh`，其中相当一部分产出 0 顶点；低端 Android 上是可测的 UI 开销与持续的 GC 压力来源（`VectorMesh.Begin` 虽然复用缓冲，但 `SetVerticesDirty` → `Graphic.Rebuild` 的固定成本省不掉）。
- **置信度**：中。机制确定；实际帧耗比例取决于玩家稀有牌数量与各系列 compact 分支的分布，需 profiler 确认。
- **建议**：`moving` 加上 `&& !space.Compact`（或在 compact 下只允许本就画东西的系列），并把 motion 图层的创建收进「该 art 在 compact 下真的有动作」的判断；至少不要让 picker 里的 tile 常驻 2 个独立 Canvas。
- **需实测**：是。真机（Dimensity 8 系及以下）打开奖牌选择卡片，看 Canvas.BuildBatch / UI draw call 与帧时间；对比稀有牌数量为 0 和 14 两种存档。

---

### [P3] medal-lab 的 `profile` 场景按 488×62 绘制，真实个人信息牌是 400×80——已漂移，而它是 Unity 外唯一的验证手段

- **位置**：`Tools/medal-lab/MedalLab.cs:63`、`:151-152`、`:175`、`:253`、`:272` 对照 `Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileView.cs:40-41`、`:494`
- **证据**：
  ```csharp
  // MedalLab.cs:63-64 —— 报告里自称「profile (488x62)」
  "Top line: large (reward panel 640x136), profile (488x62), picker (400x80). "
  // MedalLab.cs:175
  yield return ("profile", TestPlate(488f / 62f, 1.4f));
  // ProfileView.cs:40-41 —— 页面实际用的
  private const float MEDAL_WIDTH = 400f;
  private const float MEDAL_HEIGHT = 80f;
  ```
- **触发**：任何一次用 `pwsh -File Tools/medal-lab.ps1 -Series X -Only profile` 判断「个人信息尺寸下这块牌好不好看 / 文字挤不挤 / 顶点够不够」。
- **影响**：`PlateSpace` 的横向空间直接由 aspect 决定（`SpecialPlateArt.cs:16-26`：`HalfWidth = aspect*0.5 - INSET`）。lab 的 aspect = 7.87，页面是 5.0：分段位（`grade = half - face*1.16`）从 2.91 掉到 1.47，文字可用宽度几乎减半，峰值/菱形/徽记的避让完全不同。lab 里「看起来还有余量」的牌，在真机上可能压到文字或越过边框。`MedalLab.cs:113` 的「profile 静止层顶点上限」也是按这块不存在的牌算的，所以那条检查结论不可迁移。
- **置信度**：高（两侧都是字面量常量，可直接对照）。
- **建议**：把各页面的牌尺寸连同 `MedalPlate.Space()` / `MedalChip.SetWidth` 的空间计算一起收进一个模块内可见的常量/工厂（或让 lab 直接调用同一函数），并在 lab 里加一条「context 名 ↔ 常量」的断言。
- **需实测**：否（静态可判）。但修好后建议重跑一次 `-Only profile,picker` 目视核对。

---

### [P3] `MedalPlate` 的灰显状态由调用方「按顺序补齐」维护，且两处调用方顺序相反；漏一步就永久灰显

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPlate.cs:152-177`；`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPicker.cs:356-357`；`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileView.cs:262-267`
- **证据**：
  ```csharp
  // MedalPlate.cs:171 —— SetEmpty 把锁死钉死；SetLook（:152）只清 _empty，不清 _locked
  internal void SetEmpty(string text) { _look = new MedalLook(...); _locked = true; _empty = true; Apply(); }
  internal void SetLook(MedalLook look) { _look = look; _empty = false; Apply(); }   // _locked 原样保留
  // MedalPicker.cs:355-357 —— 先解锁再看 look（注释说明是为了只画一次）
  _plate.SetLocked(false);
  _plate.SetLook(look);
  // ProfileView.cs:266-267 —— 反过来
  _medals[i].SetLook(MedalLook.Of(worn));
  _medals[i].SetLocked(false);
  ```
- **触发**：任何新增调用方在「这块牌之前显示过 `SetEmpty`」之后只调 `SetLook` 而不补 `SetLocked(false)`（例如以后把奖励缩略图从 `MedalThumb` 换成 `MedalPlate`）。当前 12 个 `SetLocked` 调用点我都核过，**都补齐了**，所以现在是隐患而不是现网 bug；但两处顺序相反这一事实本身就说明不变式是靠记忆维持的：`Apply()` 内部先是 `_locked ? 灰 : 不清`，`_special.Draw` 又只看 `muted`，两条灰显通道各记一份状态。
- **影响**：漏一步 → 该牌永久灰显且无任何日志；另外两种顺序都必然 `Apply()` 两次（`SetEmpty → SetLocked → SetLook` 是三次），每次包含一次 TMP 文本测量（`MedalPlate.cs:258` `GetLabelPreferredValues`）、一次 art 轮廓重建（`SpecialPlateArt.SetSpace → Outline → Arrange`，`SpecialPlateArt.cs:280-287`）与一次 `_frameRequest++` 帧请求（`MedalPlate.cs:267`），picker 首次打开时这条路径正好落在 37 ms 的尖峰上。
- **置信度**：高。
- **建议**：让 `SetLook` 接收 `locked` 参数（或在 `SetLook` 里把 `_locked` 复位为 false），把「一块牌长什么样」收敛为一次赋值一次 `Apply`。
- **需实测**：否。

---

### [P3] 空槽点「不佩戴」无音效、无 toast、无任何视觉变化

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:371`；`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPicker.cs:246-252`
- **证据**：
  ```csharp
  // ProfileScreen.cs:369-371 —— 相等就提前返回，UiCue.ToggleOff（:391）与 toast 都被跳过
  private IReadOnlyList<Medal> WearMedal(int slot, string key) {
      if (string.Equals(key, Snapshot?.WornMedals[slot]?.Key, StringComparison.Ordinal)) return Snapshot?.WornMedals;
  // MedalPicker.cs:246-252 —— 返回非 null 就只 rebind，视觉本来就一样
  private void Choose(string key) { IReadOnlyList<Medal> worn = _onChoose(_slot, key);
      if (worn == null || !IsOpen) return; _worn = worn; BindRows(true); }
  ```
- **触发**：该槽当前为空（首次进入、或刚摘下）时，点第一格「不佩戴」。
- **影响**：玩家看到的是「点了没反应」。相邻的对照是：点一块奖牌会响 `Success`，摘下一块会响 `ToggleOff` 并弹 toast；唯独这一个格子是静默的。空槽时这一格还带着高亮环（`MedalPicker.cs:324` `here = empty`），视觉上明确可点。
- **置信度**：高。
- **建议**：相等时也播一次 `UiCue.ToggleOff`（或把「不佩戴」在空槽时置灰不可点），与其他三种结果保持一致的反馈。
- **需实测**：否。

---

### [P3] 「段位特殊奖牌」表为空时，它的唯一守卫测试是空转；解析失败只 `LogError` 后静默降级

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/DanSpecialPlates.cs:54-56`（空表）、`:97-108`（解析失败路径）；`Assets/Tests/EditMode/App/DanSpecialPlatesTests.cs:92-105`
- **证据**：
  ```csharp
  // DanSpecialPlates.cs:54 —— 表是空的
  private static readonly Entry[] _granted = { };
  // :97-108 —— 解析失败：只记日志，条目被丢掉，段位牌静默退回普通外观
  try { byDefinition[DanDefinition.Parse(entry.ShareText).Id] = entry; byFace[entry.Face] = entry; }
  catch (FormatException e) { Debug.LogError("[Dan] The special plate " + entry.Face + " names a 段位 that does not parse: " + e.Message); }
  ```
- **触发**：以后往 `_granted` 里加第一条（当前 0 条）。届时 `DanDefinition.Parse` 收紧、或 share text 的格式随段位编辑器改动而变，条目会被静默丢弃。
- **影响**：`EveryGrantedPlateNamesACourseAndIsDrawn`（`DanSpecialPlatesTests.cs:92`）正是为这条设计的守卫——但它 `foreach (var entry in granted)` 遍历空表，**当前 0 次断言**，所以「加一条坏条目」在 CI 上是绿的；玩家侧的表现是该段位的特殊牌在所有页面（个人信息、段位页、结算、分享）一起退回普通外观，只有一条会被淹没的 LogError。这与本模块其他「未取到 art 就退回 tint + 框」的降级一致，但那条降级有 `MedalLook.Of` 的测试覆盖，这条没有。
- **置信度**：高（代码事实；触发条件是未来加条目，故 P3 不 P2）。
- **建议**：给 `_granted` 加一条「非空才算通过」的显式守卫（或让 `Load()` 把失败条目收集起来，由测试/启动检查断言为空），别让唯一的守卫依赖表里恰好有条目。
- **需实测**：否。

---

### [P3] `MedalPicker` 的「每帧 4 块」预算只约束绘图、不约束 Tile 的 UI 构建；非 play 路径完全没有预算

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPicker.cs:111`、`:215`、`:219-227`
- **证据**：
  ```csharp
  // :111 —— 编辑器/截图（Application.isPlaying == false）直接一次画完，不走进度预算
  if (Application.isPlaying) ShowSlotInSteps(slot, ++_opening).Forget(); else ShowSlot(slot, false);
  // :215 —— Tile 的构建（每个约 20 个 GameObject + 1 块 MedalPlate）在预算之外
  using (FrameSpans.Measure("medal.newTile")) while (_tiles.Count <= place) PrepareTile();
  // :219 —— plates 只决定「画」不画，前面 PrepareTile 已经建完了
  if (plates <= 0) { _tiles[place].Hide(); complete = false; continue; }
  ```
- **触发**：`ProfileScreen` 的预热没跑够时（`ProfileScreen.cs:959` 的 `while (_medals.PrepareNextTile())` 用的是构建当时的 `viewport.rect.height`，屏小/构建早于布局就只建 3 行 = 6 块），首次 `Open` 在第一帧把剩下的 10 块一次性 `PrepareTile`；以及所有非 play 路径（编辑器内查看、截图工具、`ProfileHistoryInteractionTests`）。
- **影响**：`MedalPicker.cs:110` 的注释自己给出过这个数：一次性画满一屏 ~30–37 ms（Dimensity 8100）。预算是为了让这 30 ms 分摊到帧上，但分摊的只有「绘图」，Tile 的构建仍可在一帧内集中发生；达到条件的存档会看到打开卡片时的一次明显卡顿。非 play 路径则是「本来就没有预算」，若截图/测试工具批量打开，这个数会翻倍。
- **置信度**：中（依赖预热是否算准 viewport；`PackWidgets.Scroll` 的 rect 在构建期是否已定，我没有进一步确认）。
- **建议**：把 `PrepareTile` 也纳入每帧预算（例如每帧最多新建 2 个 Tile），或让 `Open` 在 play 模式下先补齐池再开始绘图。
- **需实测**：是。小屏（如 720×1280 → 卡片更矮）或冷启动直接进个人信息，测打开卡片的帧时间。

---

### [P3] `MedalGradeTicker` 的懒挂与「停表」不对称：停表只清委托不停委托残留

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalGradeTicker.cs:23-37`；`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialMedalView.cs:100-110`
- **证据**：
  ```csharp
  // MedalGradeTicker.cs:26-37 —— null 时只 enabled=false，_letters 留着上一次的委托
  if (letters == null) { if (ticker != null) ticker.enabled = false; return; }
  if (ticker == null) ticker = label.gameObject.AddComponent<MedalGradeTicker>();
  ticker._letters = letters; ticker._shown = label.text; ticker.enabled = true;
  // SpecialMedalView.cs:108 —— 每次 Apply 都调一次；字母不变时 _shown 相等，提前返回，正确
  MedalGradeTicker.Run(greek, changing != null && !muted && art.Animated ? art.GradeAt : null);
  ```
- **触发**：一块牌先在 γ/ω/garble（`GradeAt` 非 null）上显示，再换成普通等级的奖牌（`Art` 变 null 或 `DrawsGrade`）。
- **影响**：`_letters` 仍指向**上一块牌**的 art 实例（`art.GradeAt` 的闭包持有那个 art），ticker 虽 `enabled=false` 不再写文本，但只要以后有别的路径把它 `enabled=true` 而不重设委托（例如同一 label 换回一块 `changing` 非 null 的牌——这条路径会重设，所以当前不发作），就会把旧牌的字母写进新牌。真正的代价是**闭包持有整块 art（含 Path 数组）**，一块已被替换的牌无法被回收，直到该 label 下一次 Run 或销毁。这块牌的组合很少（只有 γ/δ/ω 三种），所以后果有限。
- **置信度**：中（当前唯一入口 `ShowGrade` 每次都会重设或置 null，故属于隐患）。
- **建议**：`letters == null` 时也把 `_letters = null`（`Update` 里已有 `enabled` 守卫，不影响行为）。
- **需实测**：否。

---

## 正面结论（主视角逐条核对结果）

以下是本模块我最担心的状态机部分，核过之后**没有发现 P0/P1**，记录在此以便后续审查不必重复：

1. **一家族一枚**：写入侧 `PlayerProfileStore.Medals.cs:17-38` 的交换逻辑我按 5 种组合手推（正常交换、遗留双同族、空槽、已失牌、同族但不同牌），结果都符合「两槽不出现同一 family」；读取侧 `:83-94` 再兜一次底（两槽同族时只留前者）。`Medal.Family` 对段位是 `Key`（各自一家族）、对成就是 `"achievement:" + Series`（皆传 14 级同族），与注释一致。
2. **picker 重入与关闭时机**：`_opening` 令牌 + `_stepping` 的 finally 守卫我穷举了「打开→立刻关闭」「打开→再打开」「打开→关闭→再打开」「刷新按钮在打开状态下重开」四种交错，`_stepping` 不存在永久卡 true 的路径（滚动驱动 rebind 因此不会被永久关掉）。`Choose` 在 `_onChoose` 返回 null（拒绝）时不 rebind、卡片保持打开，与测试 `TheSlotsMedalIsRingedAndTheOtherSlotsIsMarked` 一致。
3. **长按奖励**：`LibraryLongPress` 在触发前把 `data.eligibleForClick` 置 false（`LibraryLongPress.cs:44-47`），所以「长按」不会同时佩戴；`Inspect` 里再判一次 `IsOpen`；返回键在 `ProfileScreen.TryHandleBack` 里先关奖励面板（`:244`）再关 picker（`:252`），顺序正确；`SetPresented(false)` 三者都关。
4. **四个页面同源**：个人页/首页 chip（`ProfileView.cs:266`、`HomeScreen.cs:1682`）、成就页（`AchievementSeriesCopy.cs:145` → `AchievementLook` → `MedalLook.Of(AchievementLook)`）、段位页/结算/颁奖/分享（`MedalLook.Of(DanDefinition)`）全部收敛到 `MedalLook` 的两个工厂，没有第二套颜色/档位/等级来源；成就牌的段位（`MedalFrameTier` 特判 CODA-01）与 grade 也在同一处产生。
5. **art 生命周期**：`SpecialPlateArt` 是纯数学、不持有 Unity 对象；`VectorGraphic` 是 `MaskableGraphic`（走 UI 合批，不自建 mesh/texture），所以「纹理/材质/网格的释放」这条在本模块**不成立**——没有需要释放的东西。`SpecialMedalView` 的 4 个图层按需创建、`Set(null)` 时 `Hide()`、`Dispose` 时靠父对象销毁。我另外用脚本扫过 30 个 `SpecialPlateArt.*` 的 `GroundMotion/FrameMotion/DiscMotion` 方法体：**逐帧路径上没有 `new Path/new float[]/new List` 之类的分配**（所有 `new` 都在 `Ground/Frame/Arrange`，即只在重绘时发生）。这条是正面的。
6. **`DividesGrade`/`DrawsGrade`/`Animated`/`HasDisc` 的空间无关性**：基类注释要求它们在 `SetSpace` 之前读取且不得依赖 space；30 个实现里除 `Animated => _step.Rare` 外全是常量 `true`，确认成立。

## 覆盖与未读

- **精读**（整文件 + 交叉核对调用方）：`SpecialPlateArt.cs`、`SpecialMedalView.cs`、`MedalPlate.cs`、`MedalPicker.cs`、`MedalLook.cs`、`MedalChip.cs`、`MedalFrames.cs`、`MedalArt.cs`、`MedalGradePicker.cs`、`MedalGradeTicker.cs`、`DanSpecialPlates.cs`、`Tools/medal-lab.ps1`、`AchievementMedalArtTests.cs`（只读断言清单）、`MedalPickerTests.cs`（全读）、`DanSpecialPlatesTests.cs`。
- **略读**（按代表样本 + 程序化扫描，未逐行）：30 个 `SpecialPlateArt.*` 绘制文件。抽样精读 `Mastery.cs`、`MasteryLimit.cs`、`MasteryOverlimit.cs`、`Omega.cs`、`MasteryStar.cs` 的关键段落（`Of` 分派、`Arrange`、`Disc/DiscMotion`、`Emblem`）；其余用脚本统一检查了「motion 方法体内分配」「`Space` 在 `Arrange` 之外的读取」「`Animated/KeepsTierFrame/DividesGrade/DrawsGrade/HasDisc` 的返回值」。**未逐条核对每个系列的绘制几何是否美观/是否越界**——这部分由 `AchievementMedalArtTests`（全 11 块特殊牌 × 多个 plate space × 9 秒 motion 的包围盒与顶点数断言）兜底，我信任它；`MedalEmblemArt.cs`（487 行纯字形）只读了 `Draw`/`SeriesOf` 入口。
- **未读**：`Tools/medal-lab/MedalLab.cs` 只读了 1–130 行与 `TestSpaces/布局` 段（660 行的像素合成部分未看）。
- **跨模块未读**（不属本模块，但被我当作状态源核对过调用点）：`AchievementRewardPanel/Box`、`DanRewardPanel`、`DanView/ResultPage/AwardCeremony/SharePanel/CourseOverlay` 只看了它们如何调用 `MedalPlate`/`MedalLook`，未审其内部。
- **剩余风险**：① 纹理内存的真实总量（P2，需真机）；② 30 个绘制文件里若存在「只在特定 compact/特定等级组合下」的越界或空绘制，我的样本扫描可能漏掉——现有测试覆盖的是顶点数与包围盒，不覆盖「看起来对不对」；③ `MedalPicker` 的预热高度依赖构建期 `viewport.rect`，若在 `deferBuild` 路径下更晚才布局，首次打开的开销会比我估的更大。
