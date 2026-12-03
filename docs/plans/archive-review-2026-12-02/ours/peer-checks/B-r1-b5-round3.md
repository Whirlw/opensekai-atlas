# B5 第三轮：对方回应后的复核（结论：关闭）

复核对象：对方对 B5「native connector 长条永不从描边列表移除、`PrepareMesh` 每帧重扫全表」的反驳（`docs/plans/code-review-2026-12-02-recheck.md:132`）。
基线：HEAD `af6b4f73`。只读。

## 结论：**关闭**——同意对方，我原来的 P2 机制判断是错的

B5 的立论是「这些条目永不离开 `_longNotes`，于是每帧多扫一遍全表，是可见的固定开销」。回源码逐条核对后，这个链条的两个环节都不成立。

## 核对 1：这些条是否一直留到 `NativeConnectorDisplayEnd`？

**是，而且这正是设计意图，不是残留。**

- `Assets/Game/Runtime/OpenSekai.Game/Live/Notes/LongNote.Chart.cs:194` 把它重置为 `double.NegativeInfinity`，只有在「可显示到尾后 + 穿过判定线 + 非全屏」的段上才写成有限值：
  ```csharp
  // LongNote.Chart.cs:207-209
  if (canDisplayAfterTail && segment.ThroughJudgeLine && !segment.FullScreen && LineNoteList[i] is NoteBase end)
      NativeConnectorDisplayEnd = Math.Max(NativeConnectorDisplayEnd, end.NativeTarget.Time + NextRushConnectorSegment.THROUGH_JUDGE_LINE_DESPAWN_DELAY);
  ```
- 因此对绝大多数 native 条它是 `-inf`，**清理条件立刻生效**；只有「过线后还要继续显示」的那类才有有限窗口，窗口结束即到期。
- `KeepsBarVisual`（`LongNote.View.cs:43`）同样有界：`LiveConfig.HasVisualLatency && viewTime < VisualTailTime`。
- 关键旁证：会话层的退役规则用的是**同一个条件** ——`LiveNoteSession.cs:132-134`
  ```csharp
  if (note.State == NoteState.Done && !note.IsAwaitingJudgmentView(now)
      && !(note is LongNote bar && (now < bar.NativeConnectorDisplayEnd || bar.KeepsBarVisual(now))))
  ```
  即「这条什么时候该消失」由会话与视图共同定义，`Remove` 本来就不是它的 owner。`Remove` 的空操作（`NoteLineView.cs:161`）是这个分工的产物，不是漏删。

## 核对 2：是否造成可见的每帧成本（而非正常绘制遍历）？

**否。** `PrepareMesh` 的反向扫描（`:214-237`）在**同一次调用**里就把 `Done` 且已过上面两个期限的条删掉；`UnspawnNote` 之后最迟下一帧的 `PrepareMesh` 即清空。所以 `Remove` 空操作带来的额外滞留是「同帧/一帧的迭代」，不是持续增长。剩下的两次遍历（按层的 `NextExecute`、超过 96 条时的 `DetailForLayer`）遍历的都是**仍在绘制窗口内**的条，属于正常绘制遍历，与我原报告认定的「重扫全表」不是一回事。

我错在两处：把 `NativeConnectorDisplayEnd` 当成「可能永远不写的哨兵」（实则默认 `-inf`、清理立即生效），以及把「按层遍历可见条」算成额外的全表扫描。

## 残留（不构成发现）

`Remove` 的早退分支（`:161`）没有注释说明「native 条的生命周期由 `NativeConnectorDisplayEnd`/`KeepsBarVisual` 与会话共同持有」，读者容易读成「漏删」——我自己就被绊了一次。这属于可读性，无具体成本，按去噪规则不作为条目提出；建议对方在那一行补一句注释即可。

## 对交付物的影响

- `.review/findings/B-r1.md` 第 5 条 **撤销**（P2 → 关闭）。模块 B 计数变为：P0 0 / P1 0 / P2 5 / P3 6，共 11 条。
- `.review/peer-checks/B-r1.md`「我方独有」清单同步删除第 5 条，余 11 条。
