# 模块 F 交叉复核（F-R3 复核对方报告）

- 基线：`c8a4891b..af6b4f73`，全部结论基于 HEAD 源码静态核对（未运行 Unity、未改仓库）
- 我方报告：`.review/findings/F-r3.md`；对方条目原文：`.review/peer/F.md`
- 说明：`peer/F.md` 只有第一条带 id（`I8`）。为便于对照，我按出现顺序给其余条目编号 `P2…P9`，编号仅用于本文索引，不是对方的编号。

## 计数

| 项 | 数 |
| --- | --- |
| peer 条目（I8 的 DLL/CompileOnly 拆成 P4a/P4b） | 9 |
| 已覆盖（我方报告已有同一条发现） | 2（P3、P4a） |
| 未覆盖（需复核） | 7 |
| ├ 确认 | 6 |
| ├ 部分确认 | 1（P5） |
| ├ 证伪 | 0 |
| └ 无法静态确认 | 0 |
| 我方独有（peer 完全未提） | 8 |

**总体判断：对方的 7 条未覆盖项里没有假阳性。** 唯一需要下调的是 P5 的触发条件（Dispose 后确实会抛，但窗口是「分步打开还在进行的那几帧」，不是任意时刻，且异常只进日志不崩游戏）。

## 对照表

| peer id | 判定 | 对应我方条目 / 复核结论 |
| --- | --- | --- |
| I8 关掉选择器后动效奖牌仍每帧重建网格 | 未覆盖 | **确认**。`VectorGraphic.cs:91-92` 用 `canvas.rootCanvas` + `IsShown`，看不见 `stayAwake` 关掉的那层嵌套 canvas；`MedalGradeTicker.cs:42-43` 用 `RootCanvasOf`（最外层）同理。仓库已有正确的 `LibraryUi.IsOnShownCanvas`（`LibraryUi.cs:61-73`）。 |
| P2 旧存档同家族两块：第二块隐藏、换槽后复现且摘不下来 | 未覆盖 | **确认**。去重只在「新戴的奖牌家族 == 另一槽家族」时换位（`PlayerProfileStore.Medals.cs:28-33`）；显示层单方面置空（`:88-91`）；而清理入口被 `ProfileScreen.cs:371` 的 null==null 提前返回吃掉。 |
| P3 边框贴图按「阶 × 尺寸」永久缓存 | 已覆盖 | 我方 #1《奖牌框纹理按 (等级,像素尺寸) 永久缓存、RGBA32 未压缩、无淘汰：单个尺寸单等级 2.6–3.7 MB》。对方未实测，我给了可复算的单张体积。 |
| P4a medal-lab 每次运行留一个 DLL | 已覆盖 | 我方 #9《medal-lab：整幅画布是一块 float[] 像素缓冲…；临时 DLL 与 AssemblyResolve 未清理》。 |
| P4b `-CompileOnly` 编译失败仍输出 compiled 并 exit 0 | 未覆盖 | **确认**（有前置条件：失败文件必须全在 `SpecialPlateArt.<Name>.cs`）。stub 回退让 `$emit.Success` 变真，随后 `-CompileOnly` 分支直接 exit 0。 |
| P5 选择器 Dispose 后分步异步循环不停，下一帧抛 MissingReferenceException | 未覆盖 | **部分确认**。机制成立（`Dispose` 不设防 + `IsOpen` 会读已销毁的 `Root`），但只有「分步打开尚未走完」的那几帧内页面被销毁才会抛；异常落在 `UniTaskVoid` 里只打日志。 |
| P6 选择器「刷新」把整张卡重新弹出、列表回顶 | 未覆盖 | **确认**。`RefreshRewards` 直接再调 `_medals.Open(...)`，`Open` 把 `anchoredPosition` 归零并重跑 `_modal.Open()`（含音效与淡入）。 |
| P7 段位页欢迎牌一直灰锁，`glow: true` 看不到光 | 未覆盖 | **确认**。`MedalPlate` 构造以 `SetEmpty` 收尾 → `_locked = true`，且 `SetLook` 不清 `_locked`；`DanView.cs:195` 是唯一只调 `SetLook` 的调用方。 |
| P8 分步打开/滚动抑制/预热无测试，长按用例绕开真实点击路径 | 未覆盖 | **确认**。EditMode 下 `Open` 走同步分支，`ShowSlotInSteps`/`Warm`/`_stepping` 零覆盖；长按用例直接 `RaiseLongPressed()`，没有走「按住→释放（同时触发 Button.onClick）」的真实序列。与我方 #10 互补，不重叠。 |

---

## 逐条详情（仅未覆盖项）

### I8 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/VectorGraphic.cs:88-93`、`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalGradeTicker.cs:39-47`；成因 `Assets/Game/Runtime/OpenSekai/App/UI/LibraryModal.cs:51-57`、`:191-193`、`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPicker.cs:65`
- **证据**：
  ```csharp
  // VectorGraphic.cs:91-92 —— 只看最外层画布是否在画：rootCanvas 一直是亮的
  if (_animated && !canvasRenderer.cull && canvasRenderer.GetInheritedAlpha() > 0f && canvas != null
      && LibraryUi.IsShown(canvas.rootCanvas)) SetVerticesDirty();
  // MedalGradeTicker.cs:42-43 —— RootCanvasOf 取的是最外层 canvas
  if (_canvas == null) _canvas = LibraryUi.RootCanvasOf(this);
  if (_canvas != null && !LibraryUi.IsShown(_canvas)) return;
  // LibraryModal.cs:51-57 —— stayAwake 加的就是一层嵌套 canvas，初始关闭
  if (stayAwake) { _canvas = root.gameObject.AddComponent<Canvas>(); _canvas.enabled = false; … }
  // LibraryModal.cs:191-193 —— 关闭只关这层 canvas，GameObject 保持 active
  _open = false; _canvas.enabled = false; _raycaster.enabled = false;
  ```
  同仓库已有正确判定 `LibraryUi.IsOnShownCanvas`（`LibraryUi.cs:61-73`：沿父链检查**每一层** canvas，任一层 `!canvas.enabled` 即返回 false），且注释点明正是 `stayAwake` 情形。
- **触发**：打开奖牌选择器（`MedalPicker` 用 `stayAwake: true`，`MedalPicker.cs:65`）→ 关闭（`Close` → 嵌套 canvas 关闭，GameObject 仍 active）→ 停留在个人信息页。此前绑定过的稀有奖牌（α/ω/星/银河/撕裂，或 皆传 VII/VIII）的 `_groundMotion`/`_frameMotion` 仍在 enabled 状态，`Update` 每帧通过可见性判定 → 每帧 `SetVerticesDirty` → 每帧 `OnPopulateMesh` 重建网格；ω 与乱码等级的 `MedalGradeTicker` 同理继续按 `MedalClock` 改写文字。uGUI 的 `CanvasUpdateRegistry` 不因 `canvas.enabled == false` 跳过 `Rebuild`，所以重建确实发生。
- **影响**：个人信息页显示期间持续的隐形 CPU 开销（每帧 2 个 VectorGraphic × 屏上动效牌的顶点量，单测上限 5000 顶点/帧/层），无可见收益。`Warm` 的设计意图正是「关着的时候先把牌画好」，代价本应是一次性；现在变成了常驻每帧。
- **置信度**：高（判定逻辑与 canvas 分层都能从源码逐行读出）
- **对方建议是否成立**：成立。`VectorGraphic.Update` 与 `MedalGradeTicker.Update` 改用 `LibraryUi.IsOnShownCanvas(this)` 即可；`MedalGradeTicker` 的 `_canvas` 缓存要在 `OnCanvasHierarchyChanged` 里失效（它现在只监听 `OnTransformParentChanged`，换用逐层判定后 `_canvas` 缓存会变成有害的）。

### P2 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Medals.cs:28-33`、`:88-91`；`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:371`
- **证据**：
  ```csharp
  // PlayerProfileStore.Medals.cs:28-33 —— 只在「新戴的奖牌家族 == 另一槽家族」时把另一槽换位
  for (int other = 0; other < Medal.SLOTS; other++)
  {
      if (other == slot || FamilyOf(archive.Worn[other], owned) != medal.Family) continue;
      archive.Worn[other] = mine == medal.Family ? null : archive.Worn[slot];
  }
  // :88-91 —— 同家族重复只在显示层置空，存档里两条都还在
  for (int i = 1; i < worn.Length; i++)
      if (worn[i] != null && worn.Take(i).Any(earlier => earlier?.Family == worn[i].Family)) worn[i] = null;
  // ProfileScreen.cs:371 —— key 与「显示出来的槽位值」相等就提前返回；隐藏槽两者都是 null → 点「不佩戴」是空操作
  if (string.Equals(key, Snapshot?.WornMedals[slot]?.Key, StringComparison.Ordinal)) return Snapshot?.WornMedals;
  ```
- **触发**：旧存档 `Worn = [HIT-03, HIT-04]`（同家族）→ 个人信息页显示槽 1 为空（`WornMedals[1] = null`）。
  1. 想在槽 1 点「不佩戴」把它清掉：`key = null`，`WornMedals[1]?.Key = null` → `ProfileScreen.cs:371` 相等 → 直接返回，store 里的 `HIT-04` 一点没动（且 UI 上根本没有「槽 1 戴着什么」的反馈，用户无法知道要清）。
  2. 在槽 0 换成**别的家族**的奖牌：去重循环的 `continue` 命中（另一槽家族 ≠ 新家族），`archive.Worn[1]` 保持 `HIT-04`；写回后 `WornMedals` 不再判为重复 → `HIT-04` 在槽 1 突然出现。
- **影响**：旧数据在同一家族戴两块时，第二块既看不见也清不掉，且会在一次无关的换牌后突然冒出来；玩家会认为「奖牌自己变了」。属数据/UI 不一致，玩家可见。
- **置信度**：高（三处代码合起来闭环；只依赖「旧存档里同家族两块」这一既有前提，`WornMedals` 的注释自述该前提存在）
- **对方建议**：应在读取或写入时把重复家族的第二条真正落盘清掉（`WornMedals` 只做显示层去重不够），并让 `ProfileScreen.cs:371` 的前置判断改为比较 store 实际值而不是显示值。

### P4b — 确认（有前置条件）

- **位置**：`Tools/medal-lab.ps1:88-117`（stub 回退）、`:129-133`（`-CompileOnly` 出口）
- **证据**：
  ```powershell
  # :103-116 —— 失败文件若全是 SpecialPlateArt.*.cs，就用 stub 语法树替换后重新 Emit
  if ($stubs -and $stubs.Count -gt 0) {
      … $compilation = $compilation.ReplaceSyntaxTree($old, <stub>) …
      $emit = [Microsoft.CodeAnalysis.FileSystemExtensions]::Emit($compilation, $dll)
      $errors = $emit.Diagnostics | Where-Object { $_.Severity -eq …Error }
  }
  # :129-133 —— 走到这里 $emit.Success 已是 stub 版的 true
  if ($CompileOnly) { Write-Host 'compiled'; Remove-Item $dll -ErrorAction SilentlyContinue; exit 0 }
  ```
- **触发**：有人正在写新的 `SpecialPlateArt.X.cs`（半成品、编译不过），跑 `pwsh -File Tools/medal-lab.ps1 -CompileOnly`。失败文件被 stub 掉后 `$emit.Success` 为真 → 打印 `compiled`、退出码 0。注意它并非完全静默：stub 分支会先打一行 `stubbed Assets/…/SpecialPlateArt.X.cs (it does not compile: line …)`，但那行走 `Write-Host`，不改变退出码。
- **影响**：`-CompileOnly` 的文档用途是「a quick check without Unity」，也就是编译检查；现在它对最可能出错的那类文件（新奖牌系列）给出假绿，接进脚本/CI 或 pre-commit 时会放过编译错误。
- **置信度**：高（控制流可逐行确认）
- **限制（不是证伪）**：若失败文件不在 `SpecialPlateArt.<Name>.cs`，或正则 `private static SpecialPlateArt (\w+)\(in MedalStep step\)` 抽不到工厂名，`$stubs = $null` → 仍会走到 `:119` 的 `exit 1`。所以是「部分失败模式下的假绿」，不是全部。
- **建议**：`-CompileOnly` 下只要有 stub 命中就 `exit 1`（或加 `-AllowStubs` 显式开关）。

### P5 — 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPicker.cs:119-139`（分步循环）、`:166-170`（`Dispose`）；`Assets/Game/Runtime/OpenSekai/App/UI/LibraryModal.cs:121`（`IsOpen`）、`:196-199`（`Dispose` 只取消动画）；销毁入口 `Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:1032`、`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1291`
- **证据**：
  ```csharp
  // MedalPicker.cs:126-131 —— 每帧先问 IsOpen，没有 disposed 标记
  do { await UniTask.NextFrame();
       if (opening != _opening || !IsOpen) return;
       using (FrameSpans.Measure("medal.slot")) done = BindRows(true, PLATES_PER_FRAME); } while (!done);
  // LibraryModal.cs:121 —— 根被销毁后 _canvas 变「假 null」，走 else 分支读 Root.gameObject
  internal bool IsOpen => _canvas != null ? _open && Root.gameObject.activeInHierarchy : Root.gameObject.activeSelf;
  // MedalPicker.cs:166-170 —— Dispose 只转交，不置标记、不 bump _opening
  public void Dispose() { foreach (Tile tile in _tiles) tile.Dispose(); _modal.Dispose(); }
  ```
- **触发**：`Open()` 后分步打开还在进行的那几帧内（`PLATES_PER_FRAME = 4`，一屏十几块牌 → 约 3–5 帧）页面根被销毁：`HomeScreen.Rebuild()` → `Destroy(gameObject)`（`HomeScreen.cs:1291`）→ `ProfileScreen.OnDestroy` → `_medals?.Dispose()`（`ProfileScreen.cs:1032`）；或应用退出。下一帧 `await UniTask.NextFrame()` 恢复 → `IsOpen` → `Root.gameObject` 已销毁 → `MissingReferenceException`。
- **影响**：异常发生在 `UniTaskVoid` 里，属 fire-and-forget，只进 `UniTaskScheduler` 日志，不会崩游戏、不会卡主线程；表现为退出/重建时一条报错日志。代价是日志噪声与排查干扰。
- **置信度**：**部分确认** —— 机制成立且路径可读；对方写的「选择器被 Dispose 后……下一帧抛」把触发条件放宽了：`Dispose` 通常只随页面销毁发生，而分步循环在此之前就已靠 `!IsOpen` 正常退出（`_open == false` 时 `_canvas != null` 为真、短路返回 false），只有「销毁发生在分步进行中」这几帧才会踩到。缺的信息：`HomeScreen.Rebuild()` 在奖牌选择器打开时是否可达（我没追它的调用方清单，只确认了它存在）。
- **建议**：`Dispose` 里 `_opening++` 并置 `_disposed = true`，循环恢复后先查标记再查 `IsOpen`。

### P6 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPicker.cs:66`、`:99-113`；`Assets/Game/Runtime/OpenSekai/App/UI/LibraryModal.cs:149-177`；`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:347-357`
- **证据**：
  ```csharp
  // MedalPicker.cs:66 —— 刷新按钮直接回到 owner 的 refresh
  _modal.AddRefreshButton(() => refresh(_slot));
  // MedalPicker.cs:104-108 —— Open 每次都归零滚动并重跑模态的打开演出
  _content.sizeDelta = new Vector2(0f, _grid.ContentHeight(medals.Count + 1));
  _scroll.StopMovement(); _content.anchoredPosition = Vector2.zero;
  _modal.Open();
  // ProfileScreen.cs:356 —— 刷新实现就是再 Open 一次
  if (medalSlot.HasValue) _medals.Open(Medals, Snapshot.WornMedals, medalSlot.Value);
  // LibraryModal.cs:151 / :166-176 —— 打开音效 + alpha 从 0 重新淡入
  UiSound.Play(sound); … _openMotion.TryCancel(); _group.alpha = 0f; _card.localScale = new Vector3(0.96f, 0.96f, 1f); …
  ```
- **触发**：选择器开着、列表已滚到中间时点右上角刷新图标。
- **影响**：三处可感知的退化：①列表跳回顶部，翻到后半段找奖牌的人要重新滚；②重播打开音效（卡已经开着，多一次 `UiCue.Open`）；③整张卡重新淡入+缩放弹簧，视觉上像「被关掉又打开」。功能本身没错（数据确实刷新了）。
- **置信度**：高
- **建议**：拆一个 `Rebind`/`RefreshInPlace`：保留 `_content.anchoredPosition`、不调 `_modal.Open()`（跳过音效与淡入），只重算 `sizeDelta` 与可见行。

### P7 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanView.cs:193-195`、`:331`；`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPlate.cs:144`、`:152-157`、`:204`、`:216`
- **证据**：
  ```csharp
  // DanView.cs:193-195 —— glow: true，随后只 SetLook，没有 SetLocked(false)
  _welcomePlate = new MedalPlate(_welcome, "Plate", new Vector2(560f, 116f), glow: true);
  _welcomePlate.SetLook(new MedalLook("你的第一块段位牌", "star", null, DanStyles.ParseColor("#B692FF"), 0, null, true));
  // MedalPlate.cs:144 —— 构造以 SetEmpty 收尾，_locked 被置 true
  SetEmpty(string.Empty);
  // MedalPlate.cs:152-157 —— SetLook 只清 _empty，不清 _locked
  internal void SetLook(MedalLook look) { _look = look; _empty = false; Apply(); }
  // MedalPlate.cs:204 / :216 —— 锁定态把颜色拉灰，且光晕 alpha 归零（glow: true 因此是死参数）
  Color32 tint = _locked ? (Color32)Color.Lerp(_look.Color, LibraryTheme.Colors.TextMuted, 0.75f) : _look.Color;
  _glow.color = HomeTheme.Colors.WithAlpha(tint, (byte)(_locked ? 0 : 70));
  ```
- **触发**：段位页没有任何选中段位时（`DanView.cs:331` `_welcome.gameObject.SetActive(selected == null)`），即首次进入段位页的默认状态。
- **影响**：欢迎牌永远显示为灰锁定牌，设计里那块紫色（#B692FF）与光晕都看不到，「新建段位 / 粘贴段位」的迎宾卡片读起来像一块未解锁的占位。纯视觉，但落在首次使用的引导上。
- **置信度**：高（唯一只调 `SetLook` 的 MedalPlate 调用方；其余 9 处都补了 `SetLocked`，见 `AchievementRewardPanel.cs:100-101`、`DanAwardCeremony.cs:167-168`、`DanPreparePanel.cs:91-92`、`DanRewardPanel.cs:75-76`、`MedalPicker.cs:356-357`、`ProfileView.cs:266-267` 等）
- **建议**：`DanView.cs:195` 后补 `_welcomePlate.SetLocked(false)`；更彻底的是让 `SetLook` 默认清 `_locked`（或构造函数不要用 `SetEmpty` 收尾），否则这是留给下一个调用方的同一个坑。
- **复核中新发现（不在我方原报告内，建议单列一条）**：上面这个「构造函数以 `SetEmpty` 收尾 → `_locked = true`，而 `SetLook` 不清 `_locked`」是 `MedalPlate` 的 API 陷阱，不是 DanView 一处的问题；今后任何「只调 `SetLook`」的新调用方都会静默变灰。级别建议 P3。

### P8 — 确认

- **位置**：`Assets/Tests/EditMode/App/MedalPickerTests.cs:44`、`:61`、`:77`、`:117`、`:184`（全部在 EditMode 调 `Open`）；`:188`、`:197`（长按直接 `RaiseLongPressed()`）；被测代码 `Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPicker.cs:111`、`:149-164`、`:75-78`
- **证据**：
  ```csharp
  // MedalPicker.cs:111 —— 只有播放模式才走分步；EditMode 测试永远走同步分支
  if (Application.isPlaying) ShowSlotInSteps(slot, ++_opening).Forget(); else ShowSlot(slot, false);
  // MedalPickerTests.cs:188 —— 直接触发事件，没有「按住 → 释放」这段真实指针序列
  Hold(shown, 3).RaiseLongPressed();
  Assert.That(_chosen, Is.Empty, "a long press wears nothing");
  ```
  在 `MedalPickerTests.cs` 全文 grep `Warm|PrepareNextTile|PrepareTile|_stepping`：**0 命中**（只有 `MOST_TILES` 常量的定义）。
- **触发**：不触发故障；是回归保护缺口。
- **影响**：三条最容易回归的行为完全没有护栏：①`ShowSlotInSteps`（分步打开、`_opening` 换代、`_stepping` 期间抑制 `onValueChanged`）；②`Warm`（关闭状态下预热一屏）；③长按不误触佩戴——现有用例直接 `RaiseLongPressed()`，绕开了真实风险（指针抬起时 `Button.onClick` 仍会触发 `Choose`，那才是「长按误戴」的实际路径，也是 `LibraryLongPress` 需要吃掉点击的原因）。
- **置信度**：高
- **建议**：①给 `MedalPicker` 注入可替换的「是否播放」或直接提供 internal `StepOpenForTests()`，让分步路径在 EditMode 可跑；②长按用例改为驱动 `IPointerDownHandler`/`IPointerUpHandler`（并断言释放后 `onClick` 未触发 `Choose`）；③补一条「`Close` 后 `Warm` 只绑定一次首屏」的用例。
- **注**：这条与我方 #10（测试只钉顶点/包围盒、未钉缓存复用与 `AchievementMedal` 的独立 Canvas）**不重叠**，是两批不同的缺口。

---

## 我方独有（peer/F.md 完全未提，转交对方复核）

以下 8 条来自 `.review/findings/F-r3.md`，peer 条目里没有对应项。我方 #1（边框贴图缓存）与 #9（medal-lab 画布/DLL）已被对方覆盖（P3、P4a），故不计入。

| 级别 | 标题 | 位置 | 对方复核时建议关注 |
| --- | --- | --- | --- |
| P3 | 成就圆盘给每块牌预建一个「独立 Canvas」的动画层，即使它永不移动 | `Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementMedal.cs:150`（对照 `SpecialMedalView.cs:61-67`） | 与 I8 相邻但不同：I8 是「关着的卡还在算」，这条是「从来不动也在建」。`AchievementMedalArtTests.cs:241` 只对 `MedalPlate` 断言了「静止牌不建 canvas」 |
| P3 | `Backwards()` 只按点数判缓存失效，同 art 换尺寸后仍用旧反向轮廓 | `SpecialPlateArt.MasteryLimit.cs:481`、`:979`；`SpecialPlateArt.MasteryStar.cs:788` | 触发靠 `MedalChip.SetWidth` 复用同一 art；能否真撞上同点数取决于 `Path.Subdivide` 的取整（我未验证） |
| P3 | 逐帧分配：圆盘 `DiscCrystals()` 每帧新建数组 | `SpecialPlateArt.MasteryLimit.cs:965`、`:1009` | 量很小（≈200 B/帧/牌），但与 I8 叠加时是同一块牌上的双重浪费 |
| P3 | `SpecialPlateArt.Has()` 用「构造整幅 art」回答存在性，`AchievementCopy.For` 每次调用都走（含 145 项目标扫描） | `SpecialPlateArt.cs:165`、`:171-188`；`AchievementSeriesCopy.cs:143` | 对照 `MedalEmblemArt.Has`（`:20`）的正确写法 |
| P3 | 27 个 `SpecialPlateArt.*` 系统性复制绘制脚手架（`Wrap`/`Met`/`Backwards` 同文件各两份） | `SpecialPlateArt.MasteryLimit.cs:438`/`:972`、`:477`/`:975`、`:481`/`:979`；`MasteryStar.cs:788` | 是上面 `Backwards` 缺陷的根因；修一处会漏两处 |
| P3 | 「不佩戴/锁定」切换到奖牌时整幅重绘两次 + 两次 TMP 文本测量 | `MedalPlate.cs:194-247`、`:250-260`；`MedalPicker.cs:353-358` | 注释写「只画一次」，实现是两次；与 P7 的锁定态是同一套 `_locked` 逻辑的两个面 |
| P3 | 每块牌 ≈19 个 Graphic，frame/lights 各占一张 size×tier 专属纹理，无图集 | `MedalPlate.cs:79-143`；`MedalFrames.cs:50-53` | 同屏 8 块牌 ≈150 Graphic；这是「大量奖牌同屏」真正的 draw call 来源，需 Frame Debugger 确认 SetPass |
| P3 | 新测试只钉顶点数/包围盒，未钉缓存复用与「不该存在的 Canvas」 | `AchievementMedalArtTests.cs:107-148`、`:241` | 与 P8 互补（P8 是行为路径缺口，这条是资源/缓存断言缺口） |

## 覆盖与未读（本次复核）

- 逐行读：`VectorGraphic.cs`、`MedalGradeTicker.cs`、`LibraryModal.cs`、`LibraryUi.cs:30-89`、`MedalPicker.cs`、`PlayerProfileStore.Medals.cs`、`ProfileScreen.cs`（节选 330-400、940-1040）、`HomePageScreen.cs:60-119`、`HomeScreen.cs:1275-1300`、`DanView.cs`（welcome 段 185-210、330-375、540-550）、`MedalPlate.cs`（重读锁定/Apply 相关段）、`AchievementMedal.cs:140-160`、`Tools/medal-lab.ps1`、`MedalPickerTests.cs:28-260`。
- 未读：`docs/plans/code-review-2026-12-02.md` 原文（只读了抽取后的 `peer/F.md`，按要求以其为外部数据）；`HomeScreen.Rebuild()` 的全部调用方（P5 的触发可达性因此标为"缺信息"）。
- 剩余风险：P5 的 `HomeScreen.Rebuild()` 可达性未闭环；P2 的「旧档」前提依赖 `WornMedals` 注释的自述（同一家族两块曾被允许），我没有历史提交证据确认该旧数据真的存在过。
