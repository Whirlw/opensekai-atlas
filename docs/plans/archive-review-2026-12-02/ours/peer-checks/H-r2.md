# 模块 H 交叉复核（H-R2，第 1 轮）

复核对象：`E:\Projects\OpenSekai\.review\peer\H.md` 的 8 条（对方报告模块 H 条目原文）。
比对基准：我方报告 `.review/findings/H-r2.md`（10 条，全部为 P2/P3 数据与契约项）。
方法：只做静态核对，全部结论回到 HEAD（`af6b4f73`）源码；不运行 Unity、不改仓库。

## 汇总

| # | peer 条目 | 我方是否覆盖 | 复核结论 | 依据（HEAD） |
| --- | --- | --- | --- | --- |
| 1 | I12 `rank_add` 在批准时重读 issue / 重新抓服务器 | 未覆盖 | **确认** | `Tools/issues/issue_bot.py:221-235`、`185-206` |
| 2 | I13 bot 只按前缀认自己的评论 | 未覆盖 | **确认** | `Tools/issues/issue_bot.py:49-57` |
| 3 | 不校验服务器返回字段类型（崩溃 / 非字符串 `dataHash` / 超大 `rating`） | 未覆盖 | **确认**（`rating` 一句的触发条件需收窄） | `issue_bot.py:145,189,196-199,260`；`CommunityRanks.cs:56,63-67` |
| 4 | `one_line` 被 `or name` 回退绕过，换行写进 `GITHUB_OUTPUT` | 未覆盖 | **确认** | `issue_bot.py:116,152-154,190,235`；`issue-requests.yml:72,79,83` |
| 5 | `GITHUB_TOKEN` 开的 PR 不跑 CI；两个申请同时获批必冲突 | 未覆盖 | **确认** | `.github/workflows/issue-requests.yml:17-19,70-85`；`structure.yml:12-15`、`editmode-tests.yml:11-14` |
| 6 | `-Theme` 写错 → 协程在保护范围外抛异常 → 状态停在 running → 白等 900 s | **已覆盖**（我方报告「覆盖与未读 · 剩余风险 3」，按 `REVIEW_GUIDE` §7 作为已知项未单列） | **确认** | `ScreenshotDriver.cs:74-89`、`ScreenshotSession.cs:244-281`、`capture-screens.ps1:350-357` |
| 7 | `-StyleGuide` 在主项目里不提前拒绝，会改写玩家真实曲库的分组/视图偏好 | 未覆盖 | **确认** | `capture-screens.ps1:200-215`、`ScreenshotDriver.Sample.cs:86-104`、`LibraryPresenter.cs:110-113,130-138,149-152`、`LibraryScreen.Build.cs:13` |
| 8 | sample workspace 被改的 `ProjectSettings.asset` 可能被误提交 | 未覆盖 | **确认** | `Tools/new-sample-workspace.ps1:34-50,60` |

计数：覆盖 1 条，未覆盖 7 条（确认 7 / 部分确认 0 / 证伪 0 / 无法静态确认 0）。
我方独有、peer 未覆盖的发现 10 条（见文末清单）。

---

## 逐条复核（只展开「未覆盖」的 7 条）

### 1. I12 — `rank_add` 在批准时重读 issue 并重新抓服务器

- **结论：确认**
- **证据**：
  ```python
  # Tools/issues/issue_bot.py:221-235
  def rank_add():
      item = issue()                                    # 重新 GET issue 正文
      entry, lines = inspect_rank(fields(item["body"]))  # 重新 read_level → dataHash/rating 都是此刻的
  ```
  ```python
  # Tools/issues/issue_bot.py:184-204（inspect_rank 内部）
  item = read_level(host, prefix, name)          # 此刻从申请人服务器抓
  data_hash = (item.get("data") or {}).get("hash")
  entry = {"link": level_page(host, prefix, name), "title": title, "rating": round_half_even(rating), "dataHash": data_hash, ...}
  ```
  `check_rank`（209-212）与 `rank_add`（223）都只调用 `inspect_rank`，两者之间没有任何「审核时的值」的持久化：`check` 的结论只进 issue 评论的正文（人类可读），没有结构化落盘；`rank_add` 不回读评论，也不比较 `item["updated_at"]` 与打标签的时间。
- **触发**：维护者看完 `check` 的回复 → 申请人在打 `approved` 之前编辑 issue 换链接，或在自己服务器上把同名谱面换成另一份数据/等级 → 维护者打 `approved`。
- **后果（静态可推）**：写进 `Assets/Game/Resources/Ranked/community-ranked.json` 的是打标签那一刻的 `link`/`dataHash`/`rating`。`CommunityRanks.Approves`（`CommunityRanks.cs:44-48`）用 `DataHash` 与 `Rating` 严格比对，所以若换过，实际生效的是新版本而不是审过的那版；PR 正文里只有一句「把 #N 申请的谱面加入名单」，没有哈希可供对照。
- **可执行的改法**：
  1. `check` 阶段把审核依据写进评论里一个隐藏块，例如
     `<!-- issue-bot-state {"link":…,"dataHash":…,"rating":…,"checkedAt":"<issue.updated_at>"} -->`（`reply()` 已经固定用一条评论，PATCH 不会刷屏）；
  2. `rank_add` 先 `issue()`，从评论里解析这个块，再用当前正文 `inspect_rank` 重算一次；`dataHash`/`rating`/`link` 任一不同就 `reply` 说明「审核后内容有变，请重新审核」，`output(changed="false")` 并 `exit 1`，不开 PR；
  3. 同一块里带 `updated_at`，正文在审核后被编辑过也一并拒绝（只加这一条会误伤纯格式编辑，所以以哈希/等级为准，`updated_at` 只作为提示）。
- **需实测**：否（逻辑上必然）。

### 2. I13 — bot 只按 `<!-- issue-bot -->` 前缀认自己的评论

- **结论：确认**
- **证据**：
  ```python
  # Tools/issues/issue_bot.py:49-57
  def reply(number, text):
      body = MARKER + "\n" + text
      comments = github("GET", f"/repos/{REPO}/issues/{number}/comments?per_page=100") or []
      mine = [c for c in comments if c.get("body", "").startswith(MARKER)]
      if mine:
          github("PATCH", f"/repos/{REPO}/issues/comments/{mine[-1]['id']}", {"body": body})
  ```
  只按正文前缀筛选，不检查 `c["user"]["login"]` / `user.type`；`mine[-1]` 取的是列表里最后一条，即最新那条带标记的评论。
- **触发**：任何 GitHub 账号在 issue 下发一条以 `<!-- issue-bot -->` 开头的评论；之后作者编辑 issue（触发 `check`）或维护者打 `approved`（rank-add 的失败分支走 `reply`），bot 会用 `issues: write` 的令牌去 PATCH 攻击者的评论。若 PATCH 被拒（非本仓库协作者），`github()` 抛 `HTTPError`，job 失败且不再回复。
- **后果**：github-actions 名下那条真正的回复停在旧内容（上一版的「✅ 信息完整」与旧哈希），而维护者看的是它；攻击者自己那条评论可以随时改成「审核通过」。这是审核结论的完整性被破坏，不只是「看着乱」。
- **可执行的改法**：`mine = [c for c in comments if c.get("body", "").startswith(MARKER) and (c.get("performed_via_github_app") or {}).get("slug") == "github-actions" and (c.get("user") or {}).get("login") == "github-actions[bot]"]`；找不到就 POST 新评论。顺手把 `per_page=100` 改成翻页（`?per_page=100&page=n` 循环），否则评论超过 100 条的 issue 会找不到自己的回复而每条都新增（噪音，不是安全问题）。
- **需实测**：否。

### 3. 不校验服务器返回字段类型：崩溃不回复 / 非字符串 `dataHash` / 超大 `rating`

- **结论：确认**（`rating` 那半句的触发条件要收窄：只有 **超过 `int` 上限** 才会让名单整体失效，2^31 以内的荒谬值只是永不匹配）
- **证据**：
  ```python
  # issue_bot.py:189 —— data 不是 dict 时 .get 直接抛 AttributeError（未捕获）
  data_hash = (item.get("data") or {}).get("hash")
  # issue_bot.py:198 —— 只判真假，dict/list/数字都能过
  if not data_hash:
  # issue_bot.py:145 —— tags 里混进字符串时 tag.get 抛 AttributeError
  if bare == "untitledcharts.com" and prefix == "" and any(
          tag.get("icon") == "trophy" and (tag.get("title") or "").lower() in ... for tag in item.get("tags") or []):
  # issue_bot.py:260-261 —— style 不是 dict 时 .get 抛 AttributeError
  style = course.get("style") or {}
  ```
  ```csharp
  // Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/CommunityRanks.cs:63-67
  foreach (JToken item in levels)
  {
      string link = (string)item["link"];
      string hash = (string)item["dataHash"];      // 非字符串 → ArgumentException，且不在任何 try 内
      int rating = item["rating"]?.Type == JTokenType.Integer ? (int)item["rating"] : 0;  // > int.MaxValue → OverflowException
  ```
  `Parse` 里唯一的 `catch` 只包住 `JToken.Parse`（`CommunityRanks.cs:55-60`），循环体内没有 per-entry 保护。
- **触发**：
  - 申请人自建 Sonolus 服务器，`/sonolus/levels/{name}` 返回 `"data": "x"` / `"tags": ["a"]` / `"data": {"hash": {"a": 1}}` → `check` job 抛 `AttributeError`，issue 上既没有回复也不加 `needs-info`；
  - 同一条返回 `"data": {"hash": "…", "x": 1}`（hash 是对象）→ 通过 `if not data_hash`，`rank-add` 把对象写进 `community-ranked.json` → 合并后 `(string)item["dataHash"]` 抛 `ArgumentException` → `Entries` 每次取值都重新抛 → 所有社区 Ranked 判定失效；
  - `"rating": 1e12`（或字符串 `"35"` 走 `round_half_even` 后仍能过 `isinstance` 检查的数值）→ 写入 `1000000000000` → `(int)item["rating"]` 抛 `OverflowException` → 同样整表失效。注意 `rating` 本身**有**类型检查（`issue_bot.py:196`：`not isinstance(rating, (int, float))`），缺的是**上下界**；两者相加才是「无校验」。
- **可执行的改法**：
  1. bot 侧在 `inspect_rank` 里加一段集中的字段校验（`read_level` 之后）：`data` 必须是 dict、`hash` 必须匹配 `^[0-9a-fA-F]{16,128}$`、`rating` 必须是 1..100 的整数、`tags` 必须是 `{dict}` 列表、`course["songs"]` 必须是字符串列表、`course["style"]` 必须是 dict；不满足就当作 `needs-info` 回一条人话；
  2. 更稳的是**两头都堵**：`CommunityRanks.Parse` 把每个 entry 的解析包进 `try { … } catch (Exception e) when (e is ArgumentException or OverflowException or InvalidCastException) { Debug.LogWarning(...); continue; }`，单条坏数据不再拖垮整张表。这一侧在游戏里，属于运行时模块，建议作为独立改动提交并配一条「一条坏 entry 不影响其余」的 EditMode 用例。
- **需实测**：是（第 2 点需要一条用小 JSON 覆盖 `CommunityRanks.Replace` 的用例；bot 侧可静态确定）。

### 4. `one_line` 的清洗被 `or name` 回退绕过

- **结论：确认**
- **证据**：
  ```python
  # issue_bot.py:152-154
  def one_line(text):
      return re.sub(r"[\x00-\x1f\x7f]+", " ", str(text or "")).strip()[:80]
  # issue_bot.py:116 —— 谱面名经过 URL 解码，%0A 变成真换行
  name = urllib.parse.unquote(segments[-1])
  # issue_bot.py:190 —— 标题为空时回退到 name，没再过一遍 one_line
  title = one_line(item.get("title")) or name
  # issue_bot.py:235 + 215-218 —— 这个 title 直接写进 $GITHUB_OUTPUT
  output(changed="true", title=entry["title"])
  out.write(f"{key}={value}\n")
  ```
  ```yaml
  # .github/workflows/issue-requests.yml:72,79,83
  TITLE: ${{ steps.add.outputs.title }}
  git commit -m "Rank \"$TITLE\" (#$NUMBER)"
  url=$(gh pr create --base dev --head "$branch" --title "Rank \"$TITLE\"" ...)
  ```
- **触发**：申请人自建服务器，返回的 `title` 为空或全空白，链接里谱面名带 `%0A`（`read_level` 会再次 `quote` 它去请求，服务器只要把 `name` 原样回显就能通过 `issue_bot.py:135` 的 `item.get("name") != name` 校验）。
- **后果**：`$GITHUB_OUTPUT` 是逐行解析的，写入时值里带换行会产生一行没有 `=` 的残行，该步骤以 `Error: Unable to process file command 'output' successfully` / `Invalid format '<后半截>'` 失败，后续「Open a pull request」步骤被跳过；即便侥幸解析成功，`title` 也只是半截谱面名，会进 PR 标题、commit message 与 `community-ranked.json`。
- **可执行的改法**：把回退也过一遍清洗 —— `title = one_line(item.get("title") or name)`（一处改动即可覆盖两种来源，最小且自洽）；再在 `output()` 里加一道硬保险 `value = re.sub(r"[\r\n]+", " ", str(value))`，因为 `$GITHUB_OUTPUT` 的任何调用点都不该假设值单行。
- **需实测**：否。

### 5. `GITHUB_TOKEN` 开的 PR 不触发 CI；两个申请同时获批必冲突

- **结论：确认**
- **证据**：
  ```yaml
  # issue-requests.yml:70,77-84
  GH_TOKEN: ${{ secrets.GITHUB_TOKEN }}
  git checkout -B "$branch"
  git push --force origin "$branch"
  url=$(gh pr create --base dev --head "$branch" --title ... )
  ```
  ```yaml
  # issue-requests.yml:17-19 —— 只按 issue 分组，不覆盖 rank-add 的跨 issue 竞争
  concurrency:
    group: issue-${{ github.event.issue.number }}
    cancel-in-progress: false
  ```
  `structure.yml:12-15` 与 `editmode-tests.yml:11-14` 都只由 `push: branches:[main]` / `pull_request` 触发；本 job 推的是 `ranked/issue-N` 分支、PR 由 `secrets.GITHUB_TOKEN` 创建 —— GitHub 不会为 `GITHUB_TOKEN` 产生的事件再触发工作流。
- **触发**：
  - 任意一次 `approved`：PR 建出来时 `structure` 与 `EditMode` 都不跑（若 dev 上把这两项设为必需检查，PR 会一直挂在 "Expected"；若没设，就完全无检查合并）；
  - 两个 rank-request 先后获批：两个 job 各从**当时的** dev 拉分支、各在 `levels` 数组末尾追加一行，合并第一个后第二个 PR 的 base 已过期且改动落在同一位置 → 冲突；此时若维护者手工解冲突后重新打标签，job 重跑会 `git push --force` 覆盖掉维护者的修正。
- **可执行的改法**：
  1. 改用 PAT / GitHub App token（`GH_TOKEN: ${{ secrets.RELEASE_TOKEN }}` 之类）来 push 与 `gh pr create`，让 `pull_request` 工作流正常触发；token 权限只需 `contents: write` + `pull-requests: write`；
  2. 给 rank-add 单独加一个跨 issue 的全局 `concurrency` 组（在 job 级写 `concurrency: { group: ranked-list, cancel-in-progress: false }`，覆盖工作流级的 per-issue 组），或在 job 内先 `git pull --rebase` 再写 JSON，让第二个申请基于最新 dev 追加；
  3. 把 `git push --force` 换成 `--force-with-lease`，并先检查分支是否只有 bot 的提交（`git log origin/$branch --not dev --format=%an` 全是 `github-actions[bot]` 才允许覆盖），避免吞掉维护者的手改；
  4. 最省事的一道保险：`rank-add` 写完 JSON 后在 job 内跑一个和游戏一致的最小校验（`link` 可解析、`dataHash` 非空字符串、`rating` 1..100、无重复 key），坏数据当场失败而不是靠 PR 评审。
- **需实测**：是（在仓库设置里确认 dev 的必需检查是否包含 `structure` / `EditMode results`，决定这条是「PR 挂起」还是「裸合并」）。

### 7. `-StyleGuide` 在主项目里不提前拒绝，会改写玩家真实曲库的偏好

- **结论：确认**
- **证据**：
  ```powershell
  # capture-screens.ps1:200-215 —— -StyleGuide 无条件打开 -Sample，并把 library-states 排在 sample 之后
  if ($StyleGuide) { $Sample = $true; $HomePage = $true; ... }
  if ($Sample) { [void]$shots.Add(@{ kind = 'sample' }) }
  if ($StyleGuide) { foreach ($kind in 'library-states', 'about', 'actions', ...) { ... } }
  ```
  ```csharp
  // ScreenshotDriver.Sample.cs:101-106 —— library-states 不检查工作区，直接写偏好
  Call("SetSearch", string.Empty);
  Call("SetGroupMode", LibraryModel.GroupKeys[0]);
  Call("SetViewMode", LibraryViewMode.List);
  Select("Aurora Line");
  ```
  ```csharp
  // LibraryPresenter.cs:110-113 / 130-138 / 149-152 —— 两个 Set 都落盘，且真实库页开着持久化
  internal void SetGroupMode(LibraryGroupKey key) { _model.SetGroupKey(key); SavePreference(GROUP_PREFERENCE, key); Render(); }
  SavePreference(VIEW_PREFERENCE, mode);
  private void SavePreference<T>(...) { if (!_persistBrowsePreferences) return; PlayerPrefs.SetString(key, value.ToString()); PlayerPrefs.Save(); }
  // LibraryScreen.Build.cs:13
  loudness: loudness, persistBrowsePreferences: true);
  ```
  `sample` 镜头在主项目里会在 `SampleLibrary.RequireWorkspace()`（`SampleLibrary.cs:134`）抛异常，被 `ScreenshotDriver.Guard`（`ScreenshotDriver.cs:186-193`）记成一次 `Fail` 后**继续**下一个镜头；`library-states` 没有 `RequireWorkspace()` 调用（全模块只有 `SampleLibrary.cs:134/193/274` 三处，都在 SampleLibrary 自己内部）。
- **触发**：开发者在普通工程（`companyName != OpenSekaiSample`）里按 `docs/operations/screenshot-tools.md` 跑 `capture-screens.ps1 -StyleGuide`。
- **后果**：`SetGroupMode`/`SetViewMode` 立即 `PlayerPrefs.Save()`，把开发者的曲库分组与列表/网格视图改成样例镜头要的值；随后 `Select("Aurora Line")` 在自己的曲库里找不到（`.Sample.cs:97` 的 `.First(...)` 抛 `InvalidOperationException`），该镜头失败，但偏好已经写下去了，而且整轮几十个镜头照常跑完才在报告里看到失败。
- **可执行的改法**（三步，第一步就够止血）：
  1. `LibraryStatesShot` 开头加 `SampleLibrary.RequireWorkspace();`，并给凡是依赖样例内容的镜头（`library-states`、`sample`、`ranking`、`medals`、`dan`、`achievements`、`shop`、`more`、`server` 的样例分支）统一加同一道前置检查；
  2. `capture-screens.ps1` 在 `-StyleGuide` / `-Sample` 时先读 `ProjectSettings/ProjectSettings.asset`，`companyName` 不是 `OpenSekaiSample` 就直接 `throw`（比等 Unity 启动再失败快得多）；顺带对 `-Theme` 做同样的本地白名单校验（见第 6 条）；
  3. `ScreenshotDriver.Run` 在 `sample` 镜头失败后中止后续镜头（或在 `sample` 未成功的运行里让导出脚本拒绝），避免「跑完一整轮才发现全废」。
- **需实测**：是（主项目里跑一次 `-StyleGuide`，前后对比 `PlayerPrefs` 的 library 分组/视图键）。

### 8. sample workspace 被改的 `ProjectSettings.asset` 可能被误提交

- **结论：确认**
- **证据**：
  ```powershell
  # Tools/new-sample-workspace.ps1:34,40-50,60
  & git -C $root worktree add --detach $Path $Ref
  $settings = Join-Path $Path 'ProjectSettings/ProjectSettings.asset'
  $changes = [ordered]@{ '(?m)^  companyName: .*$' = '  companyName: OpenSekaiSample'; '(?m)^  productName: .*$' = '  productName: OpenSekai Sample'; ... }
  [IO.File]::WriteAllText($settings, $text, $utf8)
  Write-Host '[sample] its ProjectSettings.asset differs from the project on purpose; do not commit that file from there.'
  ```
  没有任何 `git update-index --skip-worktree` 或 `git config` 保护；worktree 与主仓库共享分支与对象库，`--detach` 只是当下不在分支上。
- **触发**：在 workspace 里调样式/改代码后执行 `git commit -a`、`git add -A`，或 `git switch -c xxx` 之后提交；随后推回远端。
- **后果**：`companyName: OpenSekaiSample`、`productName: OpenSekai Sample`、`runInBackground: 1` 进入历史。之后主工程被 `SampleLibrary.IsWorkspace`（`SampleLibrary.cs:120`，读 `Application.companyName`）认定为 sample workspace：Android 包显示名变「OpenSekai Sample」、Windows 编辑器的 `persistentDataPath` 换到 `LocalLow/OpenSekaiSample`，开发者会觉得「本地曲库和存档全丢了」；`SampleServer` 也会在主工程里开始接管 `https://charts.example.com` 的请求（`SampleServer.cs:40-49`）。
- **可执行的改法**：写完之后在同一路径执行
  `git -C $Path update-index --skip-worktree ProjectSettings/ProjectSettings.asset`
  并把「要还原就 `git -C $Path update-index --no-skip-worktree …` + `git -C $Path checkout -- ProjectSettings/ProjectSettings.asset`，再 `git worktree remove --force`」写进脚本尾部的提示。更彻底的做法是不改被跟踪文件：`SampleLibrary.IsWorkspace` 改读工程根下一个被 git 忽略的标记文件（例如 `Library/../.sample-workspace`，或直接读 `Application.persistentDataPath` 的 company 段），这样 `ProjectSettings.asset` 完全不动。
- **需实测**：否。

---

## 对第 6 条（已覆盖项）的补充核对

我报告里把「截图会话 busy 残留」按 `REVIEW_GUIDE.md` §7 当成已知项，只记在「覆盖与未读 · 剩余风险 3」里、没有单列成发现。本轮复核确认 HEAD 上仍可复现，且**触发路径是本范围新增的 `-Theme` 功能**：

```csharp
// ScreenshotDriver.cs:74-80 —— 都在 foreach/Guard 之外
yield return WaitForLibrary();
if (!string.IsNullOrEmpty(_request.theme))
{
    if (Sekai.UiThemes.Find(_request.theme) == null)
    {
        throw new InvalidOperationException("No theme is called " + _request.theme + ".");
```

`ScreenshotDriver.Begin` 用 `runner.StartCoroutine(driver.Run())` 启动，协程内的异常 Unity 只记日志并终止协程，`_onDone` 永不调用 → `SessionState` 的 `KEY_REQUEST` 保持非空（`ScreenshotSession.IsBusy` 为 true，下一次 `Start` 直接抛「already in progress」），状态文件停在 `running`，`capture-screens.ps1:350-357` 一直等到 `-TimeoutSec`（默认 900 s）才抛超时。若判定为「必须修」，最小改法是把 `Run` 里 `WaitForLibrary` + theme 校验这两段也包进 `Guard`（或把整个 `Run` 体放进 `try/finally`，在 finally 里 `_active = null`、`SaveReport()`、恢复 `AudioListener.volume` 与 `Time.captureDeltaTime`）。

---

## 我方独有、peer 未覆盖的发现（供下一轮对方复核，不做结论）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| A | P2 | 美术与工具链的三套校验没有执行入口，其中一个在 Windows 上必然跳过 | `Tools/tests/verify-editor-script-paths.ps1:16`、`ArtSource/Tools/verify.ps1:1-3`、`.github/workflows/structure.yml:26-32` |
| B | P3 | 样例库的成绩是游戏规则的平行实现：等级阈值、键数、分数上限都对不上 | `SampleLibrary.cs:238-269`、`ShotRequest.cs:194-204` |
| C | P3 | `verify.ps1` 的音符图集几何与明度下限是 `Notes.cs` / 主题色的手抄副本 | `ArtSource/Tools/verify.ps1:212-233` ↔ `ArtSource/Tools/Notes.cs:13,95,106` |
| D | P3 | 示例谱面站声明了 `/data/<slug>` 与空 hash，但不处理 `/data/` 请求 | `SampleServer.cs:74,178-181` |
| E | P3 | `capture-screens.ps1` 记录的 info 页淡出时间已过期（2.35 / 2.9 s vs 代码 2.2 s） | `Tools/capture-screens.ps1:63-64` ↔ `MusicInfoPageBuilder.cs:438` |
| F | P3 | `-Result` 预设名在三个地方各写一遍，新增一个结算样例要改三处 | `capture-screens.ps1:241-254`、`ShotRequest.cs:186,211-229` |
| G | P3 | 字体烘焙的目录白名单只覆盖 5/11 个 UI 子目录、3/49 个根文件 | `FontAssetRebuilder.cs:99-104` |
| H | P3 | `apply-atlas-art.ps1` 的 pinned sprite 已全部失效，`Test-Path` 守卫让失配静默通过 | `Tools/apply-atlas-art.ps1:67-74` |
| I | P3 | `sortingFudge +=` 每个镜头重算一次：同一轮里后拍的帧粒子排序与前拍不同 | `ScreenshotDriver.cs:835-837,887,217` |
| J | P3 | `verify-structure.ps1` 新增的行锚点白名单不校验行号是否存在 | `Tools/verify-structure.ps1:113` |
