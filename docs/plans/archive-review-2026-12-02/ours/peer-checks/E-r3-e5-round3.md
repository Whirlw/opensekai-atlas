# E5（兑换后记录行预览重画）第三轮复核 — 我方撤回证伪

基线：HEAD `af6b4f73`。只读静态核对，未运行 Unity。
回应：`docs/plans/code-review-2026-12-02-recheck.md:57-58`。
编号说明：本条按对方回复的称呼记作 **E5**；在我方前一份复核 `.review/peer-checks/E-r3.md` 的编号里它是 **E7**
（E5 在那里指「`BindAhead` 漏 `JsonException`」）。

## 结论：**撤回证伪，同意对方**

我上一轮的反证只证明了「`ShopPreview.Bind` 有 `ReferenceEquals` 短路」，没有核到
**`BindHistory` 是按数组下标、而不是按兑换 id 绑定行**——加上「最新在前」的排序，新记录插到第 0 位，
既有行整体后移一位，每行拿到的都是别人原来的商品，短路因此不成立。

## 1. 既有行的绑定对象是否整体位移？——是

```csharp
// PlayerProfileStore.Coins.cs:57-58   最新在前
internal IReadOnlyList<CoinPurchase> LatestFirst() => _transactions.Values.OrderByDescending(row => row.Time)
    .ThenBy(row => row.Id, StringComparer.Ordinal).ToArray();

// ShopView.cs:480-487   行按下标绑定，没有任何按 purchase.Id / item.Id 的复用或键控
for (int i = 0; i < _historyRows.Count; i++)
{
    bool used = i < purchases.Count;
    _historyRows[i].Root.gameObject.SetActive(used);
    if (!used) continue;
    string title = _screen.Describe(purchases[i], out ShopItem item);   // 用下标取记录
    _historyRows[i].Bind(purchases[i], title, item);
}
```

`_historyRows` 只是 `List<PurchaseRow>`，`while (_historyRows.Count < purchases.Count)` 只在末尾补行
（`ShopView.cs:472-478`），行本身不带记录身份。`ShopScreen.ReadWallet` 每次把
`Store.ReadPurchases()`（= `Spending.LatestFirst()`）整体灌进 `_purchases`（`ShopScreen.cs:467-476`），
新兑换的 `Time = UtcNow` 排在最前，于是：第 i 行这一轮拿到的是上一轮第 i−1 行的商品。

## 2. 「只有新增行画一次」是否还成立？——不成立

`PurchaseRow.Bind` → `ShopPreview.Bind` 的比较对象是这一行上一次画过的 `ShopItem`
（`ShopArt.cs:319` `if (ReferenceEquals(_drawn, item)) return;`）。位移后第 i 行（i ≥ 1）的商品必然换成
原来的第 i−1 个，`ReferenceEquals` 为 false → 走 `Draw()`，即
`ShopArt.cs:334-340` 的「逐个 `SetActive(false)` + `Destroy` 全部子物体」再重建（头像 / 主题小页 / 舞台灯带 + 光斑，
每行十几个 GameObject）。第 0 行换成新商品、第 N 行是新建行，同样要画。**因此一次兑换会让当前所有记录行的预览
在点按那一帧全部销毁重建**，与对方描述一致。

短路只在「行位移不发生」的时候有意义，例如没有新兑换的 `Reload`/`RefreshCoins`（同一行同一商品）——那才是
我上一轮误把整类场景当成的常态。

## 剩余判断（不影响结论）

- 「每件商品只能兑换一次」在 UI 上是成立的（`ShopScreen.Buy` 对已拥有直接返回 true 不花钱），所以位移一定换商品；
  只有「合并备份后同一商品出现两条记录」这种异常台账才可能让相邻两行同商品，属边界情况，不改变结论。
- 成本量级仍为静态推断：行数 = 兑换记录数（上限约目录商品数），点按帧内 N × 约十几个 GameObject 的销毁 + 重建，
  `Destroy` 延迟到帧末，所以该帧会同时存在新旧两套预览。

## 对我方报告的影响

`.review/findings/E-r3.md` 的「覆盖与未读 → 复核后认为干净的点」未涉及此条，无需改动；
本次撤回只撤销我在 `.review/peer-checks/E-r3.md` 里对该条（编号 E7）的**证伪判定**，其余判定不变：
覆盖 1 条（E9）、未覆盖 8 条**全部确认**、无证伪、无部分确认。
