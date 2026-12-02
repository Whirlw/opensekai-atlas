# 模块 F — 交叉复核（F-R1 视角：运行时正确性与状态机）

- 基线：`c8a4891b` → `af6b4f73`（HEAD），全部结论基于 HEAD 源码静态核对
- 我方报告：`.review/findings/F-r1.md`（P0 0 / P1 0 / P2 1 / P3 6）
- 对方条目：`.review/peer/F.md`（原文摘自 `docs/plans/code-review-2026-12-02.md`）
- 只读、未运行 Unity、未改仓库源码

**编号说明**：对方抽取件里只有第一条带 id（`I8`），其余无编号。为了引用，我按出现顺序给了稳定 id `F-P1`…`F-P7`（下文每条都附原文首句），不代表对方原始编号。

## 汇总

| peer id | 原文首句（截断） | 判定 | 对应我方条目 / 复核结论 |
| --- | --- | --- | --- |
| `I8` | 奖牌选择器关上以后，里面的动效奖牌仍在每帧重建网格 | **未覆盖** | **确认**（`MedalPicker.cs:65` 的 `stayAwake` + `VectorGraphic.cs:91` / `MedalGradeTicker.cs:42` 取的是根 canvas） |
| `F-P1` | 旧存档里同一家族戴了两块时，第二块被隐藏，但换掉另一个槽位后它又会出现，而且摘不下来 | **未覆盖** | **部分确认**：重现已确认；「摘不下来」证伪（`不佩戴` 可清） |
| `F-P2` | 奖牌边框贴图按「阶 × 尺寸」永久缓存，每份是两张不压缩的 RGBA32 | **已覆盖** | 我方报告「与其他审查员重叠的部分」#1《MedalFrames 纹理按 (tier, 宽, 高) 永久缓存、RGBA32、无淘汰》（我独立复算过字节数，确认成立） |
| `F-P3` | `medal-lab` 每次运行都在 `%TEMP%\medal-lab` 留下一个编译出的 DLL；`-CompileOnly` 在编译失败时仍输出 compiled 并以 0 退出 | **未覆盖** | **部分确认**：DLL 残留确认；`-CompileOnly` 假绿只在失败的源文件全是 `SpecialPlateArt.*.cs` 时成立，且会打印 `stubbed` |
| `F-P4` | 选择器被 Dispose 后，分步打开的异步循环不会停，下一帧抛 `MissingReferenceException` | **未覆盖** | **部分确认**：循环不停确认；「Dispose 后抛异常」证伪——Dispose 不销毁任何对象，抛异常需要外部销毁 GameObject |
| `F-P5` | 选择器里的「刷新」会把整张卡重新弹出：淡入和打开音效都重来一遍，列表也滚回顶部 | **未覆盖** | **确认**（`RefreshRewards` → `MedalPicker.Open` → `LibraryModal.Open` 重播淡入/音效 + `anchoredPosition = zero`） |
| `F-P6` | 段位页「你的第一块段位牌」的欢迎牌一直是灰色锁定状态，调用时传了 `glow: true` 却看不到光晕 | **未覆盖** | **确认**（根因即我方 #3：`SetLook` 不清 `_locked`，`DanView.cs:195` 是第一个真实触发点） |
| `F-P7` | 分步打开、滚动抑制和预热都没有测试覆盖；「长按不会佩戴」的用例绕开了真正要防的点击路径 | **未覆盖** | **确认**（四条子claim 全部成立） |

计数：**覆盖 1 条 / 未覆盖 7 条**（确认 4 / 部分确认 3 / 证伪 0 / 无法静态确认 0）。我方独有 **7** 条。

---

## 逐条详情（未覆盖的 7 条）

### `I8` — 确认

- **原文**：奖牌选择器关上以后，里面的动效奖牌仍在每帧重建网格；位置 `VectorGraphic.cs:88-93`、`MedalGradeTicker.cs:39-47`，起因 `MedalPicker.cs:65`、`:149-164`。
- **证据 1（关闭只关 canvas，对象仍活着）**：
  ```csharp
  // LibraryModal.cs:51-57（stayAwake 分支）—— 自己加一层 Canvas，隐藏改为关它
  _canvas = root.gameObject.AddComponent<Canvas>(); _canvas.enabled = false;
  // LibraryModal.cs:191-193（Close）—— 只关 canvas 与 raycaster，不 SetActive(false)
  _open = false; _canvas.enabled = false; _raycaster.enabled = false;
  ```
- **证据 2（两处可见性判断都取到根 canvas）**：
  ```csharp
  // VectorGraphic.cs:91-92 —— 可见性看的是最外层 canvas
  if (_animated && !canvasRenderer.cull && canvasRenderer.GetInheritedAlpha() > 0f && canvas != null
      && LibraryUi.IsShown(canvas.rootCanvas)) SetVerticesDirty();
  // MedalGradeTicker.cs:42-43 —— RootCanvasOf 返回的是**最外层** canvas（LibraryUi.cs:40-49 一路覆盖 root）
  if (_canvas == null) _canvas = LibraryUi.RootCanvasOf(this);
  if (_canvas != null && !LibraryUi.IsShown(_canvas)) return;
  // LibraryUi.cs:79-80 —— 根 canvas 在个人页显示期间一直是 enabled
  internal static bool IsShown(Canvas root) => root.enabled && (...);
  ```
- **证据 3（仓库里已有的正确写法，正是为这个场景写的）**：
  ```csharp
  // LibraryUi.cs:61-68 —— 沿父链逐层检查，任一层 canvas 关闭即视为未显示
  for (Transform parent = component.transform; parent != null; parent = parent.parent) {
      if (!parent.TryGetComponent(out Canvas canvas)) continue;
      if (!canvas.enabled) return false;
  ```
  同一套 `IsOnShownCanvas` 已被 `LibraryLongPress.cs:52`、`AchievementSwipe.cs:68`、`ProfileHistoryHold.cs:57`、`LibraryDropdown.cs:145` 使用，**只有这两个 `Update` 还在用 `IsShown`**。
- **触发**：个人页已呈现（根 canvas enabled、相机 enabled），选择奖牌卡片关闭中/已关闭；池内可见行里存在稀有（`Animated`）奖牌 → 每帧 2 个 `VectorGraphic` 各重建一次网格（`OnPopulateMesh`），即使中间那层 canvas 是关的。若其中有 皆传 ω / 皆传 δ / 真·皆传 ωδ（`GradeAt` 非 null），`MedalGradeTicker` 每帧还会改写 TMP 文本（`MedalGradeTicker.cs:44-47`），这是更贵的一条。`Close()` 把 `_group.alpha` 复位为 1（`LibraryModal.cs:183`）、`_canvas.enabled=false` 不影响 `GetInheritedAlpha()`，所以 `VectorGraphic.Update` 的三个前置条件全部通过。
- **影响**：个人页停留期间持续一笔看不见的每帧开销（最多 32 个 VectorGraphic + 1 个 TMP 文本重建），与卡片是否打开无关。
- **我方判定**：**确认**。两处调用点都该改用 `IsOnShownCanvas`，并在 `OnCanvasHierarchyChanged` 里清缓存（`MedalGradeTicker` 已有 `OnTransformParentChanged` 清 `_canvas` 的先例，`MedalGradeTicker.cs:20`）。
- **两点修正建议**（不影响结论）：
  1. 起因里列出的 `MedalPicker.cs:149-164`（`Warm`）不是这条的原因：`Warm` 是**有界**的预绘（每帧 1 块、画完即 `yield break`，`MedalPicker.cs:161-162`），最多十几帧就结束；真正的持续开销只来自可见性判断。合并时建议把 `Warm` 从起因里去掉，否则读者会以为预热也在关着的时候一直跑。
  2. 严重度我倾向 **P2 而非 P1**：它不改变任何玩家可见结果，是「看不见的 CPU 开销」；按指南「明显性能悬崖 / 条件受限的真实问题」更像 P2。若 ω 那枚奖牌确实每帧重建 TMP 文本，则更接近 P2 的上限。
- **置信度**：高（机制与调用点全部落到源码行）；精确帧耗需实测。

---

### `F-P1` — 部分确认

- **原文**：旧存档里同一家族戴了两块时，第二块被隐藏，但换掉另一个槽位后它又会出现，而且摘不下来。
- **证据 1（隐藏确实只是「显示时」过滤，存档里键还在）**：
  ```csharp
  // PlayerProfileStore.Medals.cs:87-91 —— 只在返回数组里把后来的同族槽位置 null，archive.Worn 没动
  var worn = archive.Worn.Select(key => key == null ? null : owned.FirstOrDefault(...)).ToArray();
  for (int i = 1; i < worn.Length; i++)
      if (worn[i] != null && worn.Take(i).Any(earlier => earlier?.Family == worn[i].Family)) worn[i] = null;
  ```
- **证据 2（换掉另一槽且不同族时，这个键不会被清掉 → 重新出现）**：
  ```csharp
  // PlayerProfileStore.Medals.cs:25-34 —— 只有「另一槽与新手牌同族」时才动另一槽
  string mine = FamilyOf(archive.Worn[slot], owned);
  for (int other = 0; other < Medal.SLOTS; other++) {
      if (other == slot || FamilyOf(archive.Worn[other], owned) != medal.Family) continue;
      archive.Worn[other] = mine == medal.Family ? null : archive.Worn[slot];
  }
  ```
  `archive = [A(X), B(X)]` → 界面 `[A, null]`；把 0 号槽换成 C(Y)：`mine = X`、`medal.Family = Y`，末槽 `FamilyOf(B)=X != Y` → `continue`，`Worn[1]` 仍是 `B` → 下一帧 `WornMedals` 返回 `[C, B]`，B 复现。
- **证据 3（「摘不下来」不成立）**：
  ```csharp
  // PlayerProfileStore.Medals.cs:22-36 —— key 为 null 时整段交换逻辑跳过，直接清槽
  Medal medal = key == null ? null : owned.FirstOrDefault(... );
  if (medal != null) { ...交换... }
  archive.Worn[slot] = key;   // key == null → 清空该槽
  ```
  加上 `ProfileScreen.cs:369-395` 在 `key != null` 时才走相等提前返回（null 与当前键不等，必然进 store），以及 `MedalPicker.cs:246-252` 的「不佩戴」格永远可点（`Tile.Show` 只对长按做 `_hold.enabled = medal != null` 的开关，按钮本身不禁用，`MedalPicker.cs:323`）。所以 B 在 1 号槽显示「佩戴中」后，打开 1 号槽点「不佩戴」即可清掉。
- **触发**：只有存档里存在「两槽同族不同键」的历史数据（`DanArchive.Decode` 只拒绝 `Worn[0] == Worn[1]` 这种同键，`PlayerProfileStore.Dan.cs:67`），且玩家之后把另一槽换成别族奖牌。
- **影响**：B 意外复现并占掉一个槽位——数据上它本来就还在，所以更像「隐藏状态突然自愈成显式状态」，玩家会困惑但不丢数据。
- **我方判定**：**部分确认**（前半确认，后半证伪）。若要在报告里保留，建议改写成「隐藏的同族第二块会在另一槽换族后重新出现」，删掉「摘不下来」。
- **置信度**：高（三条路径都可静态走完）。

---

### `F-P3` — 部分确认

- **原文**：`medal-lab` 每次运行都在 `%TEMP%\medal-lab` 留下一个编译出的 DLL；`-CompileOnly` 在编译失败时仍输出 compiled 并以 0 退出。
- **证据 1（DLL 残留：成功路径没有清理）**：
  ```powershell
  # medal-lab.ps1:86 —— 每次一个 GUID 名
  $dll = Join-Path $work ("OpenSekai.App.{0}.dll" -f [Guid]::NewGuid().ToString('N'))
  # :125 失败路径删；:131 CompileOnly 删；:147-153 成功路径加载后直接结束，没有 Remove-Item
  ```
  → 每次成功运行（画图的主要用法）都会留下一个。**确认**。
- **证据 2（`-CompileOnly` 假绿：stub 回退在 CompileOnly 判断之前）**：
  ```powershell
  # :89-117 首次 emit 失败、且失败文件全是 SpecialPlateArt.<Name>.cs 时，替换成工厂返回 null 的桩再 emit
  if ($stubs -and $stubs.Count -gt 0) { ... $emit = Emit($compilation, $dll) ... }
  # :119 只有**第二次** emit 仍失败才 exit 1
  # :129-133 于是被 stub 掉的那个文件其实编译不过，这里仍打印 compiled 并 exit 0
  if ($CompileOnly) { Write-Host 'compiled'; Remove-Item $dll -ErrorAction SilentlyContinue; exit 0 }
  ```
- **触发**：某个 `SpecialPlateArt.<Name>.cs` 半写坏（语法错/类型错），且其中至少有一个 `private static SpecialPlateArt <Name>(in MedalStep step)` 工厂方法名能被正则匹配到；然后运行 `pwsh -File Tools/medal-lab.ps1 -CompileOnly`。
- **影响**：`-CompileOnly` 的文档定位是「quick check without Unity」，但此时它对着**编译不过的受版本控制文件**打印 `compiled` + 退出码 0。它会先打印 `stubbed ... (it does not compile: line N: ...)`（`:110-111`），所以不是完全静默，但任何按退出码判定的用法（脚本、CI、agent）会被骗过。
- **修正边界**：若失败文件不在 `SpecialPlateArt.*.cs` 里，`:95` 把 `$stubs` 置空 → `:119` → `exit 1`。所以原文「编译失败时仍输出 compiled」**只对这一个文件模式成立**，笼统表述过宽。
- **我方判定**：**部分确认**。建议合并时写成「`-CompileOnly` 在只有 SpecialPlateArt 系列文件编译失败时会假绿（stub 回退先于 CompileOnly 分支）」，并另起一句 DLL 残留。两条都值 P3（各自有具体代价），也可合成一条「medal-lab 的退出码与临时文件卫生」。
- **置信度**：高（脚本控制流已逐行核对）。

---

### `F-P4` — 部分确认

- **原文**：选择器被 Dispose 后，分步打开的异步循环不会停，下一帧抛 `MissingReferenceException`（F-1）。
- **证据 1（Dispose 不停循环，也不销毁任何东西）**：
  ```csharp
  // MedalPicker.cs:166-170 —— 只处置 tile 和 modal，不碰 _opening / _stepping
  public void Dispose() { foreach (Tile tile in _tiles) tile.Dispose(); _modal.Dispose(); }
  // LibraryModal.cs:196-199 —— 只取消开启动画，既不销毁 Root 也不复位 _open
  public void Dispose() { _openMotion.TryCancel(); }
  ```
  于是 Dispose 之后 `IsOpen` 仍为 true（`LibraryModal.cs:121` 的 `_open && Root.gameObject.activeInHierarchy`），循环的 `if (opening != _opening || !IsOpen) return;`（`MedalPicker.cs:130`）不会命中 → **「循环不会停」确认**；但它会在**活着的**对象上继续画到画完，不会抛异常。
- **证据 2（抛异常需要外部销毁，而不是 Dispose）**：
  ```csharp
  // LibraryModal.cs:121 —— 一旦 GameObject 被销毁，_canvas 变成 Unity-null，走 else 分支碰 Root
  internal bool IsOpen => _canvas != null ? _open && Root.gameObject.activeInHierarchy : Root.gameObject.activeSelf;
  ```
  销毁后 `_canvas != null` 为 false（Unity 伪 null），于是求值 `Root.gameObject.activeSelf`，而 `Root` 是已销毁的 `RectTransform` → `MissingReferenceException`。这条路径在当前树里**有真实入口**：PlayMode 用例 `ProfileHistoryInteractionTests.cs:84-92` 在 play 模式下 `OpenMedals(1)` 起了分步循环，同一帧结束时 `finally { Destroy(screen.gameObject); }`，循环在下一帧恢复就走到上面这一行。
- **触发**：play 模式下打开选择奖牌卡片（`ShowSlotInSteps` 已启动、通常还没画完）后，宿主 GameObject 在同一帧或随后几帧内被销毁（PlayMode 用例 teardown、将来若给 `ProfileScreen` 加 `OnDestroy` 释放子面板）。
- **影响**：一条 `MissingReferenceException` 打到日志（PlayMode 用例里可能被算作失败）；不会有玩家可见的崩溃。
- **修正边界**：`MedalPicker.Dispose` 在当前树里**只有一个调用者**：`Assets/Tests/EditMode/App/MedalPickerTests.cs:51`（EditMode，`Application.isPlaying == false` → 走同步 `ShowSlot`，压根没有异步循环）。所以原文把现象归因于「被 Dispose 后」不准确：Dispose 既不销毁也不停循环，是「宿主销毁 + Dispose 没停循环」两件事的组合。
- **我方判定**：**部分确认**。建议改写为「`MedalPicker.Dispose` 不停 `ShowSlotInSteps` 循环，宿主销毁后循环会在下一帧经 `_modal.IsOpen` 抛 `MissingReferenceException`」，修法一行：`Dispose` 里 `_opening++`（或复用现有令牌）。
- **置信度**：高（控制流与 Unity 伪 null 语义都已落到行）。

---

### `F-P5` — 确认

- **原文**：选择器里的「刷新」会把整张卡重新弹出：淡入和打开音效都重来一遍，列表也滚回顶部（F-2）。
- **证据**：
  ```csharp
  // ProfileScreen.cs:347-357 —— 刷新最终又把整张卡打开一次
  if (medalSlot.HasValue) Store.RefreshMedals(); ... Reload(true); ...
  if (medalSlot.HasValue) _medals.Open(Medals, Snapshot.WornMedals, medalSlot.Value);
  // MedalPicker.cs:105-108 —— 每次 Open 都把滚动位置清零，再调 modal.Open()
  _scroll.StopMovement(); _content.anchoredPosition = Vector2.zero; _modal.Open();
  // LibraryModal.cs:149-176 —— Open 无条件播音效、alpha 归零重淡入、卡片从 0.96 弹回 1
  internal void Open(UiCue sound = UiCue.Open) { UiSound.Play(sound); ... _group.alpha = 0f; _card.localScale = new Vector3(0.96f, 0.96f, 1f); ...
  ```
  另外 `_modal.Open()` 里的 `_fit.Fit()`（`:161`）与 `Root.SetAsLastSibling()`（`:164`）也会再跑一次。
- **触发**：打开「选择奖牌」→ 滚到列表中部 → 点右上角刷新。
- **影响**：卡片闪一下重新淡入（`_group.alpha` 0→1、缩放进动）并重播打开音效；列表跳回顶部，玩家刚看的奖牌位置丢失。刷新本来只该换数据。
- **我方判定**：**确认**。修法：`Open` 拆成「首次打开」与「重填数据」，重填只做 `_medals/_worn/sizeDelta/BindRows`，不动 `anchoredPosition` 也不调 `_modal.Open()`；或在 `Open` 里判断 `IsOpen` 后跳过 modal 开启动画与音效。
- **置信度**：高。

---

### `F-P6` — 确认

- **原文**：段位页「你的第一块段位牌」的欢迎牌一直是灰色锁定状态，调用时传了 `glow: true` 却看不到光晕（F-3）。
- **证据 1（构造时先被置为空/锁定，之后再 SetLook 也解不开锁定）**：
  ```csharp
  // MedalPlate.cs:144（构造函数末尾）→ :171-177（SetEmpty 把 _locked 钉成 true）
  SetEmpty(string.Empty);
  internal void SetEmpty(string text) { _look = new MedalLook(...); _locked = true; _empty = true; Apply(); }
  // MedalPlate.cs:152-157（SetLook 只清 _empty，不动 _locked）
  internal void SetLook(MedalLook look) { _look = look; _empty = false; Apply(); }
  ```
- **证据 2（DanView 只调 SetLook，没有补 SetLocked(false)）**：
  ```csharp
  // DanView.cs:193-195 —— 传了 glow: true 与紫色 tint，但没解锁
  _welcomePlate = new MedalPlate(_welcome, "Plate", new Vector2(560f, 116f), glow: true);
  _welcomePlate.SetLook(new MedalLook("你的第一块段位牌", "star", null, DanStyles.ParseColor("#B692FF"), 0, null, true));
  ```
- **证据 3（锁定态把光晕 alpha 打成 0，所以 `glow: true` 也白传）**：
  ```csharp
  // MedalPlate.cs:216 —— 锁定 → alpha 0；:80 构造时 _glow.enabled = glow 仍为 true
  _glow.color = HomeTheme.Colors.WithAlpha(tint, (byte)(_locked ? 0 : 70));
  ```
  `_welcome` 在「还没有段位」时显示（`DanView.cs:331` `_welcome.gameObject.SetActive(selected == null)`），所以这是新玩家进段位页第一眼看到的牌。
- **触发**：段位页无任何段位（或未选中），欢迎牌显示。无需特殊操作。
- **影响**：一张本该是紫色（#B692FF）+ 光晕 + 星形徽记的牌，实际按「未取得」的灰显画出，且光晕不可见；与旁边文案/按钮强调的「新建段位」气质相反。玩家可见。
- **我方判定**：**确认**，且这正是我方 #3（`MedalPlate` 灰显状态由调用方顺序维护）的**第一个真实触发点**（见文末「我方报告更正」）。修法两选一：`DanView.cs:195` 后补 `_welcomePlate.SetLocked(false)`；或按我方建议让 `SetLook` 清 `_locked`（更彻底，一次修掉这一类）。
- **置信度**：高。

---

### `F-P7` — 确认

- **原文**：分步打开、滚动抑制和预热都没有测试覆盖；「长按不会佩戴」的用例绕开了真正要防的点击路径（F-1、F-2）。
- **证据 1（分步打开只在 play 模式走，EditMode 用例走不到）**：
  ```csharp
  // MedalPicker.cs:111-112 —— 只有 play 模式才走 ShowSlotInSteps
  if (Application.isPlaying) ShowSlotInSteps(slot, ++_opening).Forget(); else ShowSlot(slot, false);
  ```
  `MedalPickerTests` 是 EditMode（`MedalPickerTests.cs:15`），`Open` 全走 `ShowSlot`；PlayMode 里唯一碰选择器的用例 `ProfileHistoryInteractionTests.cs:84-86` 只断言 `IsMedalPickerOpen`，从未等分步画完，也没看牌面。→ 无覆盖。
- **证据 2（滚动抑制分支）**：
  ```csharp
  // MedalPicker.cs:75-78 —— onValueChanged 在 _stepping 期间被吞掉
  _scroll.onValueChanged.AddListener(_ => { if (IsOpen && !_stepping) BindRows(false); });
  ```
  用例里 `_stepping` 恒为 false（EditMode 不走分步），`MedalPickerTests.cs:228` 直接 `onValueChanged.Invoke` 验证的是 `BindRows(false)` 那一支。→ `!_stepping` 这一支无覆盖。
- **证据 3（预热）**：`Warm`（`MedalPicker.cs:149-164`）唯一调用点是 `ProfileScreen.cs:165`（`Application.isPlaying` 为真时 `StartCoroutine`）；没有任何用例构造它，也没有 `StopCoroutine` 路径的用例。→ 无覆盖。
- **证据 4（长按用例绕开点击路径）**：
  ```csharp
  // MedalPickerTests.cs:188 —— 直接调事件，根本没进 coroutine
  Hold(shown, 3).RaiseLongPressed();
  // 真正防误触的是 LibraryLongPress.cs:44-47 里那一刻的 eligibleForClick = false
  if (data.dragging || !data.eligibleForClick) yield break;
  data.eligibleForClick = false; RaiseLongPressed();
  ```
  → 用例证明了「长按回调不会调 Choose」，没证明「一次真实长按不会顺带点中并佩戴」。这正是它想防的那条路径。
- **影响**：三处最容易被将来改动弄坏的时序（分步令牌、滚动抑制、预热）没有任何回归网；长按的防误触只有人肉验证。属于指南里「测试只断言不抛异常/断言点错位」的 P3。
- **我方判定**：**确认**（四条子claim 全对）。补充一条对方没列的：**「刷新会重弹卡片」（F-P5）也没有覆盖**——`ProfileHistoryInteractionTests.cs:85` 调了刷新，但只断言 `IsMedalPickerOpen` 与存档，没看滚动位置/音效，所以 F-P5 修掉后同样没有回归网。
- **置信度**：高。

---

## 我方独有（未被 peer/F.md 任何条目覆盖）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 紧凑绘制（picker / chip）仍为每块稀有奖牌建 2 张独立 Canvas 的 motion 图层，逐帧重绘、多数在 compact 下画不出东西 | `SpecialMedalView.cs:62`、`:78`；`VectorGraphic.cs:88` |
| 2 | P3 | medal-lab 的 `profile` 场景按 488×62 绘制，真实个人信息牌是 400×80——已漂移 | `MedalLab.cs:175`、`:253` vs `ProfileView.cs:40`、`:494` |
| 3 | P3 | `MedalPlate` 的灰显状态由调用方「按顺序补齐」维护，两处调用方顺序相反；漏一步永久灰显 | `MedalPlate.cs:152`、`:163`、`:171` |
| 4 | P3 | 空槽点「不佩戴」无音效、无 toast、无视觉变化 | `ProfileScreen.cs:371`；`MedalPicker.cs:246` |
| 5 | P3 | 「段位特殊奖牌」表为空时其唯一守卫测试空转；解析失败只 `LogError` 后静默降级 | `DanSpecialPlates.cs:97`；`DanSpecialPlatesTests.cs:92` |
| 6 | P3 | `MedalPicker` 的「每步 4 块」预算只约束绘图、不约束 Tile 的 UI 构建；非 play 路径完全没有预算 | `MedalPicker.cs:111`、`:215`、`:219` |
| 7 | P3 | `MedalGradeTicker` 停表时不清委托，闭包继续持有旧 art | `MedalGradeTicker.cs:23-37` |

与本轮 peer 条目的关系（合并时用）：

- 独有 #1 与 `I8` **相邻但不同**：`I8` 是「卡片关着还在画」，我是「卡片开着时每块 compact 牌都建 2 个独立 Canvas 且逐帧重绘」。只按 `I8` 改成 `IsOnShownCanvas` **不会**减少这里的开销（开着的时候本来就该可见）；两条都要修只剩一句 `if (moving && !space.Compact)` 的差别，可放在同一次改动里。
- 独有 #3 是 `F-P6` 的**根因**。建议合并成一条：现象 = 欢迎牌灰锁（`DanView.cs:195`），根因 = `SetLook` 不清 `_locked`（`MedalPlate.cs:152`），代价还包括两处调用方顺序相反与必然的双次 `Apply`。我这份复核里已把 `F-P6` 判为「确认」并指到 #3，合并时以 #3 为条目主体最省事。
- 独有 #6 与 `F-P7` 不相干：`F-P7` 是「分步/抑制/预热没有测试」，我是「分步的预算漏算了 Tile 构建」，后者即使补了测试也还在。

---

## 我方报告更正（F-r1.md 需要改一处）

`I8` 与 `F-P6` 的复核让我发现 **`.review/findings/F-r1.md` 的第 3 条里有一句判断是错的**：

> 原文：「当前 12 个 `SetLocked` 调用点我都核过，**都补齐了**，所以现在是隐患而不是现网 bug」

实际还有第 13 处、且**没有**补 `SetLocked(false)`：`DanView.cs:195`（`_welcomePlate.SetLook(...)`）。它落在模块 F 之外的调用方里，我当时只 grep 了 `SetLocked` 而没反向 grep `SetLook` 的调用点，所以漏了。结论要改成：

> **这一条已经是现网可见缺陷，不是隐患**：段位页的空态欢迎牌按锁定态绘制（灰色、光晕 alpha 0），见 `F-P6`。仍按 P3 定级（观感问题，不影响功能），但建议在 `SetLook` 里清 `_locked` 一次修掉这一类。

其余条目的结论不受这轮复核影响。除非父会话要求，我不改动 `F-r1.md` 本身，以这份复核为准。
