# G-R1 第三阶段：P1 复核（worker 线程 `UnitySendMessage`）

对象：我方报告 #1「Android 文档导入/备份恢复的回调从后台线程发 `UnitySendMessage`，任务可永久挂起」（`ShareExportHelper.java:52`、`:93`）。
对方立场（`docs/plans/code-review-2026-12-02-recheck.md:21-23,199`）：`UnitySendMessage` 是排进 Unity 主线程消息队列的原生调用，任意 Java 线程可发，建议真机确认后降级/关闭。

## 1. 源码事实核对（已确认）

`Assets/Plugins/Android/com/opensekai/ShareExportHelper.java`：

- `:51-53` 唯一的发送点：`void finish(String result) { UnityPlayer.UnitySendMessage(object, method, result); }`
- 主线程调用点：`:61`（picker busy）、`:74`（startActivity 失败）、`:84`（取消）、`:89`（没返回 uri）——都在 `pick`/`OnActivityResult` 里。
- **worker 线程调用点**：`:93` `new Thread(..., "OpenSekaiDocumentCopy").start()`，`:102`（SAVE 成功）、`:109`（OPEN 成功）、`:113`（任何异常）都从这条线程 `request.finish(...)`。
- 接收端：`App/Library/Storage/AndroidDocumentPicker.cs:34` `return await _active._result.Task;`，`_active` 只在 `finally` 清（`:36-40`）；`OnDocument`（`:44-52`）把消息转成 `TrySetResult/TrySetException`。

即：**成功/失败路径跨线程发送，取消路径同线程发送**——这句话本身是确定的，与线程语义之争无关；它也是真机上最便宜的判别依据（取消能回调、选中文件不回调 = 跨线程那一条没送达）。

`OnActivityResult` 本身由 Unity 的 `UnityPlayerActivity.onActivityResult` 在主线程派发，所以改动前（旧实现整段复制在主线程完成）不存在这个问题；本次把复制挪到 `new Thread` 后才有。

## 2. 线程语义：查不到可作依据的一手文档

- 目标 Unity 版本的官方页面（"Calling C# code from Java and Kotlin plug-in code"）现在重定向到 docs.unity.com 的 JS 渲染页，抓取结果只有标题、正文被截断，拿不到关于线程的原句；`UnityPlayer` 的 javadoc 不在仓库里。
- 我确认到的只有"约定俗成"两侧的二手材料：社区普遍把原生回调 marshal 回主线程（[Unity 原生插件线程经验](https://dev.to/nabeelbaghoor/the-unity-native-plugin-bug-is-never-the-call-it-is-the-thread-m24)、[Appodeal：回调必须在主线程](https://0e7e302e.appodeal-sdk-docs-prod.pages.dev/ru/unity/next/advanced/main-thread-callbacks)），但也存在大量插件直接从回调线程 `UnitySendMessage` 而长期无事。
- 对方的机制描述（Android 侧 `UnitySendMessage` 转投主线程消息队列）与我的印象一致，**我无法证伪**；我原先的"会丢消息"同样没有一手依据，属于推断。

结论：**线程语义这一点，静态上两说都立不住**。按评审规则（假阳性比漏报更伤），我不应继续以 P1 主张"必然丢消息/必然挂起"。

## 3. 结论：无法静态判定，保留待真机（并建议降级）

- **不维持 P1**：P1 需要"必然异常"，而"跨线程必丢"我拿不出依据，对方给出的机制更符合 Android 侧实现。
- **不撤回为无问题**：同一段代码里有一个与线程语义无关、静态可证的脆弱点——回调是**唯一**的完成信号，`PickAsync` 没有超时，`_active` 只在 `finally` 清；任何原因（消息被丢、Activity 重建、进程被回收、provider 崩溃）都让导入/恢复永久不可用，直到重启游戏，且界面无任何提示。这一条即使按对方的语义成立，也只是"概率低"而非"不存在"。
- **建议**：把 #1 从 P1 降为 **P2（待真机确认）**，并保留低成本的加固（把发送投递回主线程 + 给 `PickAsync` 加超时/取消），这样无论线程语义如何都不再有"永久锁死"这一后果。

真机验证清单（验完即可关闭或改判）：

1. Android 真机，导入一个 ~100 MB `.oskp`，同时恢复一次存档备份（两条路径都走 worker 线程分支）。
2. 在 `AndroidDocumentPicker.OnDocument` 打点：`Time.frameCount`、`Thread.CurrentThread.ManagedThreadId`（与事先记录的 Unity 主线程 id 比对）、收到的 message。
   - 若消息到达且线程 id 等于主线程 → 对方的队列模型成立，**关闭线程问题**，只保留"缺超时"的加固项。
   - 若消息到达但线程 id 是 worker 线程 → 更危险（`TrySetResult` 会**内联**在该线程跑后续 `LibraryPresenter.StartImport`，那里碰 Unity API），需立即改成主线程投递。
   - 若消息不到达（取消能回调、选中文件不回调）→ 我方原判断成立，恢复为 P1。
3. 附带验一次极端时序：复制期间切后台再回前台（消息队列被延后/丢弃的最坏情况）。
4. 失败特征：导入界面无进度无报错；随后任何导入都抛「已有文件选择操作正在进行。」（`AndroidDocumentPicker.cs:26`）——出现即证明回调链断过。
