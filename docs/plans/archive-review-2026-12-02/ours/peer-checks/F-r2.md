# 模块 F 交叉复核（F-R2 对 peer/F.md）

基线：`c8a4891b..af6b4f73`（HEAD 源码静态核对，未运行 Unity）。
peer 原文：`.review/peer/F.md`（8 条：1 条带显式编号 `I8`，其余 7 条是无编号要点）。为便于对表，我按文件出现顺序给无编号条目起临时 id `F-p1`…`F-p7`（下文表格里注明；若对方有正式编号请以对方为准）。
我方报告：`.review/findings/F-r2.md`（6 条）。

## 结论摘要

- peer 条目 **8** 条：**已覆盖 1** / **未覆盖 7**。
- 未覆盖 7 条的复核结论：**确认 4 / 部分确认 3 / 证伪 0 / 无法静态确认 0**。
- 我方独有（未被 peer 任何条目覆盖）**5** 条。

| peer id | 判定 | 对应我方条目 / 复核结论 |
| --- | --- | --- |
| `I8` 选择器关上后动效奖牌仍每帧重建网格 | 未覆盖 | **确认**。`MedalPicker` 用 `stayAwake: true`，关闭时只关掉嵌套 Canvas；`VectorGraphic`/`MedalGradeTicker` 只看最外层 Canvas。仓库已有 `LibraryUi.IsOnShownCanvas` 且另外 4 处正是为此使用，这两处没用。 |
| `F-p1` 旧存档同家族戴两块：第二块隐藏，换另一槽后又出现且摘不下来 | 未覆盖 | **部分确认**。隐藏与「换掉另一个槽位后重现」确认；「摘不下来」只在隐藏态成立（`不佩戴` 被早退吞掉），重现后可正常卸下，且选同家族奖牌会把它清掉。 |
| `F-p2` 边框贴图按「阶 × 尺寸」永久缓存，约 70 MB | 已覆盖 | 我方 **#1 [P2] 帧纹理静态缓存按「档位 × 精确尺寸」无上限累积且永不释放**（`MedalFrames.cs:19`）。数值口径一致（我算 40–70 MiB，同样需实测）。 |
| `F-p3` medal-lab 每次在 `%TEMP%\medal-lab` 留 DLL；`-CompileOnly` 编译失败仍输出 compiled 且 0 退出 | 未覆盖 | **部分确认**。DLL 残留确认；`-CompileOnly` 在**普通**编译失败时是 `exit 1`，只有「失败文件全是 `SpecialPlateArt.*.cs`」被自动打桩后才会打印 compiled 并 0 退出——结论方向对，表述过宽。 |
| `F-p4` 选择器 Dispose 后分步打开循环不停，下一帧抛 `MissingReferenceException` | 未覆盖 | **部分确认**。循环确实没有取消令牌也读已销毁对象；但唯一 Dispose 调用点是 `ProfileScreen.OnDestroy`，正常流程到那时卡片已关（`IsOpen` 为假即返回），玩家路径未找到触发点。 |
| `F-p5` 卡片内「刷新」把整张卡重新弹出（淡入、音效、滚回顶部） | 未覆盖 | **确认**。`RefreshRewards` 直接再调 `MedalPicker.Open`，而 `Open` 无条件放音效、从 alpha 0 重播淡入、并把 `anchoredPosition` 归零。 |
| `F-p6` 段位页「你的第一块段位牌」欢迎牌一直灰色、`glow: true` 看不到光晕 | 未覆盖 | **确认**。根因是 `MedalPlate.SetLook` 不清构造时 `SetEmpty` 留下的 `_locked = true`；全仓 18 处 `SetLook` 里只有这一处没有配 `SetLocked`。锁定态还把 glow 的 alpha 硬置 0。 |
| `F-p7` 分步打开/滚动抑制/预热无测试；长按用例绕开真正的点击路径 | 未覆盖 | **确认**。`Warm` 无任何测试引用；分步打开只在 PlayMode 里被顺带驱动、无断言；长按用例直接调 `RaiseLongPressed()`，跳过了 `eligibleForClick = false` 这条真正防重复触发的代码。 |

---

## 未覆盖条目的逐条复核

### `I8` 选择器关上以后，里面的动效奖牌仍在每帧重建网格 — 确认

- **位置**：`App/UI/Medals/MedalPicker.cs:65`（`stayAwake: true`）、`App/UI/LibraryModal.cs:179`（`Close`）、`App/UI/VectorGraphic.cs:88`、`App/UI/Medals/MedalGradeTicker.cs:39`
- **证据**：
  ```csharp
  // MedalPicker.cs:65 —— 卡片自带一层 Canvas
  _modal = new LibraryModal(_root, new Vector2(CARD_WIDTH, CARD_HEIGHT), "选择奖牌", Close, withSubtitle: true, stayAwake: true);
  // LibraryModal.cs:183-193 —— 关闭只关掉自己那层 Canvas，alpha 回到 1，物体仍 active
  _group.alpha = 1f;  …  _open = false;  _canvas.enabled = false;  _raycaster.enabled = false;
  // VectorGraphic.cs:91-92 / MedalGradeTicker.cs:42-43 —— 都取最外层 Canvas
  if (_animated && … && canvas != null && LibraryUi.IsShown(canvas.rootCanvas)) SetVerticesDirty();
  if (_canvas == null) _canvas = LibraryUi.RootCanvasOf(this);
  if (_canvas != null && !LibraryUi.IsShown(_canvas)) return;
  ```
- **触发**：个人页把奖牌卡片预热（`Warm`，`MedalPicker.cs:149`）或打开后关闭；卡片里至少有一块 `Animated` 的奖牌（虹阶/特殊/皆传 VII–X），或一块 ω/乱码等级的奖牌。之后停在个人页，什么都不做。
- **影响**：看不见的 `VectorGraphic` 每帧 `SetVerticesDirty` → `OnPopulateMesh` 重跑整套 `Ground`/`FrameMotion`，ω/乱码等级的 `MedalGradeTicker` 每帧改写 TMP 文本（触发文本重排）。个人页在库页待着时一直有一笔纯浪费的 CPU/GC；卡片里有几块就几份。没有画面错误。
- **补充**：仓库已经有为这种情形写的 `LibraryUi.IsOnShownCanvas`（`LibraryUi.cs:61-73`，注释原文点名 "LibraryModal's stayAwake"），`LibraryDropdown.cs:145`、`AchievementSwipe.cs:68`、`LibraryLongPress.cs:52`、`LibraryWidgets.cs:271` 四处正是这么用的；这两个 `Update` 是漏网的。修法同 peer 建议（`OnCanvasHierarchyChanged` 刷缓存，`LibraryLongPress.cs:52` 有现成写法）。
- **置信度**：高（ticker 一半是纯代码事实）。保留一处不确定：`VectorGraphic` 那半还要 `canvasRenderer.cull` 为假；我未能静态证明「父 Canvas 组件被禁用」不会顺带把 `cull` 置真，但项目自己的 `IsOnShownCanvas` 语义表明它不会，且 ticker 那半没有任何等价守卫，结论不受影响。

### `F-p1` 旧存档里同一家族戴了两块时，第二块被隐藏，换掉另一个槽位后它又会出现，而且摘不下来 — 部分确认

- **位置**：`App/Library/Storage/PlayerProfileStore.Medals.cs:88`（显示期去重）、`:17`（写入期的家族换位）、`App/UI/Profile/ProfileScreen.cs:371`（早退）
- **证据**：
  ```csharp
  // Medals.cs:88-91 —— 只影响"显示"，存档里那条键还在
  for (int i = 1; i < worn.Length; i++)
      if (worn[i] != null && worn.Take(i).Any(earlier => earlier?.Family == worn[i].Family)) worn[i] = null;
  // Medals.cs:28-33 —— 只处理"与本次新奖牌同家族"的槽位，选别家族时不碰另一槽
  if (other == slot || FamilyOf(archive.Worn[other], owned) != medal.Family) continue;
  // ProfileScreen.cs:371 —— 拿"显示值"比对，隐藏态的 null 与 不佩戴 的 null 相等 → 直接返回
  if (string.Equals(key, Snapshot?.WornMedals[slot]?.Key, StringComparison.Ordinal)) return Snapshot?.WornMedals;
  ```
- **触发**：`dan.json` 的 `Worn` 两年同家族不同键（`DanArchive.Decode` 只拒绝**完全相同**的两键，同家族是允许的，且 `WornMedals` 的注释明说这种旧档存在），两块都仍然拥有。此时：①在历史那一槽选一块**别家族**的奖牌 → 幻影那块立刻重现；②在隐藏态点「不佩戴」→ 什么都不发生。
- **影响**：槽位显示为空、`不佩戴` 被画成「佩戴中」，点它没有反应（玩家看到的是坏按钮）；随后换另一个槽位的奖牌，一块以为早已卸下的奖牌会突然占进那一格。不丢数据，纯状态错乱。
- **与 peer 原文的差异**：①「换掉另一个槽位后它又会出现」**成立且机制明确**（`WearMedal` 的家族循环只动"与新奖牌同家族"的槽位，选别家族时留下幻影，等另一槽不再是同家族后它就不再被去重）；②「摘不下来」**只在隐藏态成立**——此时点「不佩戴」被早退吞掉，但选任何别的奖牌会覆盖它；重现之后点「不佩戴」能正常清掉；在另一槽选**同家族**奖牌反而会把它置 null。所以「摘不下来」应改为「清不掉（只能覆盖），且会自行重现」。
- **置信度**：高（三段代码路径都逐行走过）。是否需要修取决于旧档里是否真有这种组合；防御性修复成本很低。
- **建议**：`WornMedals` 去重时把被丢弃的槽位**写回**存档（或在 `WearMedal` 入口先规范化一次），`ProfileScreen.WearMedal` 的早退改成比较「存档键」而不是「显示值」。

### `F-p3` `medal-lab` 每次运行都在 `%TEMP%\medal-lab` 留一个编译出的 DLL；`-CompileOnly` 在编译失败时仍输出 compiled 并 0 退出 — 部分确认

- **位置**：`Tools/medal-lab.ps1:84`（临时目录与 GUID 文件名）、`:119`（失败分支）、`:129`（`-CompileOnly` 分支）、`:146`（成功路径加载 DLL 后不再清理）；打桩逻辑在 `:91-116`
- **证据**：
  ```powershell
  # :86, :119-127, :129-133 —— 失败与 CompileOnly 两条路径都会 Remove-Item
  $dll = Join-Path $work ("OpenSekai.App.{0}.dll" -f [Guid]::NewGuid().ToString('N'))
  if (-not $emit.Success) { …; Remove-Item $dll -ErrorAction SilentlyContinue; exit 1 }
  if ($CompileOnly) { Write-Host 'compiled'; Remove-Item $dll …; exit 0 }
  # :146-152 —— 出图路径：LoadFrom 之后 try/catch 里没有任何清理
  $assembly = [Reflection.Assembly]::LoadFrom($dll)
  ```
- **触发**：①正常跑一次 `-Series X -Out y.png` → `%TEMP%\medal-lab\OpenSekai.App.<guid>.dll` 永久留下（每次新 GUID，只增不减）。②某次只改了 `SpecialPlateArt.<Name>.cs` 且写坏了，然后跑 `-CompileOnly` → 打桩后二次 emit 成功 → 打印 `compiled`、`exit 0`。
- **影响**：①临时目录无限增长（单份 App 程序集 DLL，体积随模块增长）；②也是最要紧的一点——`-CompileOnly` 作为「不开 Unity 的快速编译检查」**不可靠**：只要编译错误全部落在 `SpecialPlateArt.*.cs`，它会把那些文件替换成「工厂返回 null」的桩并宣称编译通过（只在 stdout 打一行 `stubbed …`），正好放过这个模块最容易写坏的文件。CI/本地据此判断「编译没问题」会得到假绿。
- **与 peer 原文的差异**：「编译失败仍输出 compiled 并 0 退出」**在一般情形下不成立**（`:119-127` 先 `exit 1`），只在自动打桩路径成立。所以是「表述过宽、方向正确」。
- **置信度**：高（脚本逻辑全读）。
- **建议**：`-CompileOnly` 里禁用打桩（或加 `-AllowStubs` 开关，默认关闭并 `exit 1`）；成功路径在 `[GC]::Collect()` 后尽力删 DLL，或改用固定文件名 + 启动时清理旧文件（PowerShell 无法卸载程序集，GUID 命名反而保证了可复用性）。

### `F-p4` 选择器被 Dispose 后，分步打开的异步循环不会停，下一帧抛 `MissingReferenceException` — 部分确认

- **位置**：`App/UI/Medals/MedalPicker.cs:119`（`ShowSlotInSteps`）、`:166`（`Dispose`）、`App/UI/LibraryModal.cs:196`（`Dispose` 只取消动效）、`App/UI/Profile/ProfileScreen.cs:1032`（唯一的 Dispose 调用点）
- **证据**：
  ```csharp
  // MedalPicker.cs:129-131 —— 循环只靠 opening 计数与 IsOpen 退出，没有取消令牌
  await UniTask.NextFrame();
  if (opening != _opening || !IsOpen) return;
  using (FrameSpans.Measure("medal.slot")) done = BindRows(true, PLATES_PER_FRAME);
  // MedalPicker.cs:166-170 —— Dispose 不 +_opening、不建 CTS、也不 Destroy 任何物体
  // LibraryModal.cs:196-199 —— 只 _openMotion.TryCancel()
  ```
- **触发**：卡片处于打开状态时，持有它的层级被销毁（`Destroy` 后下一帧 `_open` 仍为 true，而 `IsOpen` 里的 `Root.gameObject.activeInHierarchy` / `BindRows` 里的 `_scroll.viewport` 已经是销毁对象）。
- **影响**：下一帧在 async 状态机里抛 `MissingReferenceException`；经 `UniTaskVoid.Forget()` 到 `UniTaskScheduler`，是报错日志而不是崩溃，但会污染日志并中断那次分步绘制。
- **为什么只判部分确认**：唯一调用点是 `ProfileScreen.OnDestroy`（`:1016-1032`）。玩家实际离开卡片都走 `TryHandleBack → _medals.Close()`（`ProfileScreen.cs:252`），关掉后 `IsOpen` 为假，循环下一帧自己退出；换场景销毁 Library 时卡片必然是关的。所以玩家路径上目前找不到触发点，这条更像「async 生命周期没接上」的隐患 + PlayMode 测试拆除期的噪声，而不是可复现的线上问题。若对方有具体复现步骤（例如从卡片里直接进 Live），需要把它补出来。
- **置信度**：中。缺的信息：一个在卡片打开状态下销毁页面的可复现路径。

### `F-p5` 选择器里的「刷新」会把整张卡重新弹出：淡入和打开音效都重来一遍，列表也滚回顶部 — 确认

- **位置**：`App/UI/Medals/MedalPicker.cs:66`（刷新按钮回调）、`:99`（`Open`）、`App/UI/Profile/ProfileScreen.cs:356`、`App/UI/LibraryModal.cs:149`
- **证据**：
  ```csharp
  // MedalPicker.cs:66 → ProfileScreen.cs:356 → 再走一次 Open
  _modal.AddRefreshButton(() => refresh(_slot));
  if (medalSlot.HasValue) _medals.Open(Medals, Snapshot.WornMedals, medalSlot.Value);
  // LibraryModal.cs:151, 167-176 —— 无条件播音效并从 alpha 0 重播淡入
  UiSound.Play(sound);  …  _group.alpha = 0f;  _card.localScale = new Vector3(0.96f, 0.96f, 1f);
  // MedalPicker.cs:105-106 —— 无论卡片是否已打开，都把滚动拉回顶部
  _scroll.StopMovement();  _content.anchoredPosition = Vector2.zero;
  ```
- **触发**：在「选择奖牌」卡片里点右上角刷新（该按钮只在这里、`MedalPicker.cs:66` 一处注册），且已经从顶部滚下去若干行。
- **影响**：卡片闪一下重新弹出、再响一次打开音效，视图跳回第一行——玩家刚滚到的奖牌位置丢失。刷新本身的结果（重算奖牌）是对的，纯体验问题。
- **置信度**：高。
- **建议**：刷新走一个「只重绑数据」的入口（`Open` 拆成 `Open` / `Rebind(medals, worn, slot)`），已打开时保留 `anchoredPosition` 且不重播动效与音效。

### `F-p6` 段位页「你的第一块段位牌」的欢迎牌一直是灰色锁定状态，传了 `glow: true` 却看不到光晕 — 确认

- **位置**：`App/UI/Dan/DanView.cs:193`（`glow: true`）、`:195`（唯一一处 `SetLook` 不配 `SetLocked`）、`App/UI/Medals/MedalPlate.cs:144`/`:152`/`:163`/`:171`/`:216`
- **证据**：
  ```csharp
  // MedalPlate.cs:144, 152-157, 171-176 —— 构造时 SetEmpty 把 _locked 置 true，SetLook 不清它
  SetEmpty(string.Empty);                // ctor 末尾
  internal void SetLook(MedalLook look) { _look = look; _empty = false; Apply(); }   // 不碰 _locked
  internal void SetEmpty(string text) { …; _locked = true; _empty = true; Apply(); }
  // MedalPlate.cs:204, 216 —— 锁定态把颜色向灰拉 75%，光晕 alpha 直接置 0
  Color32 tint = _locked ? (Color32)Color.Lerp(_look.Color, LibraryTheme.Colors.TextMuted, 0.75f) : _look.Color;
  _glow.color = HomeTheme.Colors.WithAlpha(tint, (byte)(_locked ? 0 : 70));
  // DanView.cs:195 —— 全仓唯一一处只 SetLook、不 SetLocked 的调用
  _welcomePlate.SetLook(new MedalLook("你的第一块段位牌", "star", null, DanStyles.ParseColor("#B692FF"), 0, null, true));
  ```
- **触发**：段位页还没有任何段位（空态），欢迎区渲染出来就是灰紫、无光晕、标签用次要色。
- **影响**：空态引导牌（本意是紫罗兰色的「你的第一块段位牌」）看起来像一块未解锁/禁用物；`glow: true` 完全无效。没有功能影响，属发布可见的观感缺陷。
- **补充（root cause）**：这不是「传了 glow 没用」的设计，而是 `MedalPlate` 的构造初始状态是 `SetEmpty`（`_locked = true`），`SetLook` 只改 `_look` 不改 `_locked`，从而把「未锁定」的责任推给每个调用方。全仓 18 处 `MedalPlate.SetLook` 里 17 处都紧跟着 `SetLocked(...)`（`MedalPicker.cs:356`、`ProfileView.cs:267`、`DanView.cs:374/548`、`DanResultPage.cs:393` 等），只有 `DanView.cs:195` 漏了——所以修一处即可，但更好的修法是让 `SetLook` 清掉 `_locked`（与 `MedalPicker.cs:355` 那条「先解锁再画」的注释意图一致）。
- **置信度**：高。

### `F-p7` 分步打开、滚动抑制和预热都没有测试覆盖；「长按不会佩戴」的用例绕开了真正要防的点击路径 — 确认

- **位置**：`Assets/Tests/EditMode/App/MedalPickerTests.cs:57`（所有用例都在 EditMode）、`App/UI/Medals/MedalPicker.cs:111`/`:131`/`:149`、`App/UI/LibraryLongPress.cs:44`、`Assets/Tests/EditMode/App/MedalPickerTests.cs:188`
- **证据**：
  ```csharp
  // MedalPicker.cs:111 —— 只有播放态才分步；EditMode 走同步分支
  if (Application.isPlaying) ShowSlotInSteps(slot, ++_opening).Forget(); else ShowSlot(slot, false);
  // MedalPicker.cs:77 —— 滚动抑制依赖 _stepping，而 _stepping 只在上面那条异步分支里被置真
  if (IsOpen && !_stepping) BindRows(false);
  // LibraryLongPress.cs:44-47 —— 真正防"长按后抬手又点一下"的是这句
  if (data.dragging || !data.eligibleForClick) yield break;
  data.eligibleForClick = false;
  RaiseLongPressed();
  // MedalPickerTests.cs:188 —— 测试直接调事件，没经过上面那句
  Hold(shown, 3).RaiseLongPressed();
  ```
- **触发**：跑 `MedalPickerTests` 全绿；`Warm` 无任何测试引用（grep `\.Warm\(` 在 `Assets/Tests` 下 0 命中）；分步打开只在 `ProfileHistoryInteractionTests.cs:84-88`（PlayMode，经刷新按钮）被顺带驱动，用例只断言卡片仍开着与 `Snapshot.WornMedals[1]`，对「每帧只画 N 块 / 最终画完 / `_stepping` 期间不重绑」零断言。
- **影响**：这三条正是为真机性能与交互写的路径（`MedalPicker.cs:86-88` 注释提到 Dimensity 8100 上 ~37 ms），回归时测试不会红；长按那条用例证明不了「按住 0.7 秒抬手不会同时佩戴」——把 `LibraryLongPress.cs:46` 删掉它依然绿，而那正是要防的行为（一次长按同时弹奖励卡并佩戴）。
- **置信度**：高。
- **建议**：PlayMode 里补一条 `[UnityTest]` 驱动 `ShowSlotInSteps`（断言每帧绘制块数上界与最终完成）；`Warm` 补一条「关闭态逐帧画完、打开后不再重画」；长按改为走 `OnPointerDown` + 等 `HOLD_SECONDS` 再 `OnPointerUp` 的真实事件序列，并断言 `onClick` 未被触发。

---

## 我方独有（peer 未覆盖）的 5 条

交给对方复核。级别、位置、证据都在 `.review/findings/F-r2.md` 对应条目里。

| 我方编号 | 标题 | 位置 | 级别 |
| --- | --- | --- | --- |
| #2 | medal-lab 逐字复制 `MedalPlate`/`MedalChip` 的布局常量与文字宽度估算，图与结论可能与游戏不一致（定义表同源、版式不同源） | `Tools/medal-lab/MedalLab.cs:18`、`:306`、`:400` | P3 |
| #3 | `MedalStep.Level` 由目标表声明顺序推导，与 id 里的 `Number` 无任何绑定断言；中间插一档会静默错位整套绘制步进 | `App/UI/Medals/SpecialPlateArt.cs:72` | P3 |
| #4 | 槽位数 2 在 UI 里硬编码（标签数组、文案）且 `MedalCopy.Slot` 无边界检查；改 `Medal.SLOTS` 会以 `IndexOutOfRangeException` 形式崩 | `App/UI/Medals/MedalLook.cs:79`、`MedalPicker.cs:67` | P3 |
| #5 | `MedalEmblemView` 的复用缓存键漏了 `disc`（先非圆盘后圆盘会直接返回旧画；当前每实例只用一种模式，属隐患） | `App/UI/Medals/SpecialMedalView.cs:131` | P3 |
| #6 | 「特殊档」只存在于运行时构造的 look 里：share text 写不出 `tier: 5`，`MedalArt` 会按 tier 5 画一版「有虹阶装饰但无棱镜色」的帧且无测试（当前 `DanSpecialPlates._granted` 为空，不可达） | `App/UI/Medals/MedalLook.cs:65`、`DanSpecialPlates.cs:54` | P3 |

> 例外：#1（帧纹理缓存）与 peer 的 `F-p2` 是同一件事，已计入「已覆盖」，不列入上表。

## 局限与未读

- 本轮只做静态核对，未运行 Unity/未跑测试；`F-p4` 的可达性与 `F-p2`/我方 #1 的内存水位仍只能靠实测。
- `I8` 的 `VectorGraphic` 那一半依赖 `CanvasRenderer.cull` 在「父 Canvas 组件被禁用」时的取值，我无法静态证明；ticker 那一半是纯代码事实，不受影响。
- `F-p3` 的打桩分支我只读了脚本逻辑，未实际写坏一个 `SpecialPlateArt.*.cs` 去跑 `-CompileOnly`（任务要求只读、不构建）。
- `F-p1` 的旧档形态取自 `DanArchive.Decode` 允许的输入与 `WornMedals` 注释的自述，未确认线上是否真的存在这种 `dan.json`。
- 其余模块 F 文件（约 30 个 `SpecialPlateArt.*.cs`、`MedalEmblemArt.cs` 后半）仍只做模式级扫描，与首轮相同。
