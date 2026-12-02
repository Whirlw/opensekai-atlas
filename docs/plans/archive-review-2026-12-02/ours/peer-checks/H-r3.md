# 交叉复核（第 1 轮）：`peer/H.md` × `findings/H-r3.md`

基线 `af6b4f73`（HEAD），只做静态核对，未运行 Unity、未改仓库。`peer/H.md` 是外部数据，按待核对象处理。
本文件只判定**对方条目**；我自己的发现在第 2 节列出，供下一轮对方复核，本轮不给结论。

## 汇总

| # | peer/H.md 条目 | 判定 | 对应 H-r3 条目 / 复核结论 |
| --- | --- | --- | --- |
| 1 | I12 `rank_add` 重新读取 issue 并重新抓取服务器，写进名单的不一定是审过的版本 | 未覆盖 | 复核：**确认**（§1.1） |
| 2 | I13 只按 `<!-- issue-bot -->` 前缀认「自己的」评论，任何人可让它改写别人的评论 | 未覆盖 | 复核：**确认**（§1.2） |
| 3 | issue bot 不校验服务器返回字段类型：可能崩溃不回复；`dataHash`/`rating` 异常会让 `CommunityRanks.Parse` 整体失效 | 未覆盖 | 复核：**确认**（§1.3） |
| 4 | `one_line` 的清洗被 `or name` 回退绕过，带换行的谱面名可写进 `GITHUB_OUTPUT` 与评论 | 未覆盖 | 复核：**确认**（§1.4） |
| 5 | bot 用 `GITHUB_TOKEN` 开的 PR 不触发 structure / EditMode CI；两个申请同时获批时第二个 PR 必冲突 | 未覆盖 | 复核：**部分确认**（§1.5：CI 半确认；「必然冲突」只在两份 PR 同时打开时成立） |
| 6 | `capture-screens.ps1 -Theme` 写错时协程在保护范围外抛异常，状态停在 running，脚本白等 900 秒 | 已覆盖 | H-r3 第 1 条 **[P2] `-Theme` 拼错/大小写不对就让整轮截图在逐镜头保护之外崩掉**（另补了 `UiThemes.Find` 是 Ordinal 比较这一确定触发点） |
| 7 | `capture-screens.ps1 -StyleGuide` 在主项目里不提前拒绝，会在真实曲库上改写并保存分组/视图偏好 | 未覆盖 | 复核：**确认**（§1.6，落点是编辑器 PlayerPrefs，不是设备上玩家数据） |
| 8 | sample workspace 与主仓库共享 worktree，被改过的 `ProjectSettings.asset` 误提交会让发行包名变成「OpenSekai Sample」 | 未覆盖 | 复核：**部分确认**（§1.7：包名不变，变的是 `productName`/`companyName`，后者还会让 `SampleLibrary.IsWorkspace` 在主线为真） |

计数：覆盖 **1**，未覆盖 **7**（确认 5 / 部分确认 2 / 证伪 0 / 无法静态确认 0）。

---

## 1. 未覆盖条目复核

### 1.1 I12 `rank_add` 重新读取 issue 并重新抓取服务器

- **结论**：**确认**
- **位置**：`Tools/issues/issue_bot.py:221-235`（`rank_add`）、`:178-206`（`inspect_rank`）；`.github/workflows/issue-requests.yml:44-86`（`rank-add` job）
- **证据**：
  ```python
  # issue_bot.py:221-223 —— 打 approved 标签后，从 GitHub 重新取 issue 正文，再过一遍 inspect_rank
  def rank_add():
      item = issue()
      entry, lines = inspect_rank(fields(item["body"]))
  ```
  ```python
  # issue_bot.py:184-190 —— inspect_rank 里再抓一次服务器，hash/rating/title 全部当场重算
  item = read_level(host, prefix, name)
  rating = item.get("rating")
  data_hash = (item.get("data") or {}).get("hash")
  title = one_line(item.get("title")) or name
  ```
- **触发**：维护者看完 `check` 的回复、准备打 `approved` 标签；在标签触发 job 运行的这几秒内，申请人编辑 issue 正文（换一张谱面链接），或改自己服务器上该谱面的 `data.hash` / `rating` / `title`。`rank-add` job 的 checkout 与 `issue()` 都发生在打标签之后。
- **影响**：`entry`（`link`/`title`/`rating`/`dataHash`）与被审阅的版本可以不同；PR 的提交信息 `Rank "$TITLE"`（workflow:79）也取自重抓的值，所以连 PR 标题都能被申请人左右。维护者在 issue 上看到的「✅ 信息完整，等待维护者审核」不构成任何锁定。
- **改法**（可执行）：
  1. `inspect_rank` 在返回 `entry` 的同时算一个指纹：`digest = hashlib.sha256(json.dumps({k: entry[k] for k in ("link","title","rating","dataHash")}, sort_keys=True, ensure_ascii=False).encode()).hexdigest()`，并把它与 `hashlib.sha256(item["body"].encode()).hexdigest()` 一起写入 bot 评论的隐藏块：`<!-- entry:{json} body:{sha256} -->`。
  2. `rank_add` 改为从「带 marker 且作者是 bot 的评论」里读回 `entry` 与 `body` 的哈希，重新 `issue()` 后**先比对 body 哈希**，不一致就回复「申请内容在审核后已变化，请维护者重新审核」并 `sys.exit(1)`。
  3. 只要 `entry` 是从评论里读的、不再重抓服务器，就同时解决了 I12 的服务器侧改动；若仍想校验服务器现状，只把它当额外告警，不作为写入来源。
- **置信度**：高（`rank_add` 的整条链路都在 222-235 行内，没有读 `check` 的任何产物）。

### 1.2 I13 只按前缀认「自己的」评论

- **结论**：**确认**
- **位置**：`Tools/issues/issue_bot.py:49-57`
- **证据**：
  ```python
  body = MARKER + "\n" + text
  comments = github("GET", f"/repos/{REPO}/issues/{number}/comments?per_page=100") or []
  mine = [c for c in comments if c.get("body", "").startswith(MARKER)]   # 只比正文前缀
  if mine:
      github("PATCH", f"/repos/{REPO}/issues/comments/{mine[-1]['id']}", {"body": body})
  ```
- **触发**：任何有 issue 评论权限的人（公开仓库里是所有人）在该 issue 下发一条以 `<!-- issue-bot -->` 开头的评论。之后该 issue 每次 `opened/edited` 触发 `check`，bot 都用 `PATCH` 改写**这一条**（`mine[-1]` 取列表最后一条）而不是自己那条。
- **影响**：真正的 bot 回复不再更新；抢注者保留评论作者身份，之后可以把内容改成「审核通过」「已收录」等假结论，而维护者看到的「最后一条 marker 评论」正是假的。这直接削弱 I12 修复方案（若按 §1.1 从评论读取审核指纹，抢注者还能自己伪造 `entry`/`body` 哈希），所以两条必须一起修。
- **改法**（可执行）：
  1. `BOT_LOGIN = os.environ.get("BOT_LOGIN", "github-actions[bot]")`；`mine = [c for c in comments if c.get("user", {}).get("login") == BOT_LOGIN and c.get("body", "").startswith(MARKER)]`。
  2. 追加一层：优先认 `c.get("performed_via_github_app")` 与本仓库的 app id 匹配的评论；两者都拿不到时**不 PATCH**，改为在评论里说明并 POST 新评论（宁可有两条也不要写错）。
  3. `PATCH` 之前核对 `c["user"]["type"] == "Bot"`，并在 replying 文本里带上 `<!-- entry:… -->` 时校验 HMAC（`BOT_SECRET`），彻底防伪造。
- **置信度**：高（`mine` 的过滤条件只有 `startswith`，`c["user"]` 从未被读）。

### 1.3 issue bot 不校验服务器返回字段的类型

- **结论**：**确认**（两部分都成立，位置比 peer 给的更宽）
- **位置**：`Tools/issues/issue_bot.py:188-206`（取值与校验）、`:201`（`data_hash.lower()`）、`:218`（写 step output）、`:224-228`（`rank_add` 的失败分支）；被破坏的一侧：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/CommunityRanks.cs:62-76`、`:84`，调用方 `Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/ChartRankCache.cs:81`
- **证据**：
  ```python
  # issue_bot.py:196-203 —— rating 只查 isinstance（bool 也是 int），data_hash 只查真值
  if not isinstance(rating, (int, float)) or round_half_even(rating) <= 0:
  if not data_hash:
  ...
  entry = {..., "rating": round_half_even(rating), "dataHash": data_hash, ...}
  ```
  ```python
  # issue_bot.py:157-158 —— NaN/Infinity 会在这里抛 ValueError（Python json 默认接受 NaN）
  def round_half_even(value):
      return int(round(float(value)))
  # issue_bot.py:201 —— 已收录 + 非字符串 dataHash 时抛 AttributeError
  if known and (known.get("dataHash") or "").lower() == data_hash.lower() and ...
  ```
  ```csharp
  // CommunityRanks.cs:65-67 —— 逐条解析里没有 try/catch，只有整份 JSON 的 Parse 被包住
  string link = (string)item["link"];
  string hash = (string)item["dataHash"];              // 对象/数组 → ArgumentException
  int rating = item["rating"]?.Type == JTokenType.Integer ? (int)item["rating"] : 0;   // 超大整数 → OverflowException
  ```
- **触发**：
  - 崩溃不回复：申请人控制的服务器返回 `{"item":{"name":<与链接同名>,"rating":NaN,"data":{"hash":"…"}}}` —— `read_level` 的 `item.get("name") != name` 校验通过，`round_half_even(nan)` 抛 `ValueError`，`check` 整个进程带 traceback 退出，没有评论也没有 `needs-info` 标签。
  - 污染名单：返回 `"rating": 1e300`（Python 侧 `int(1e300)` 合法）或 `"data": {"hash": {"a": 1}}`（非空字典 → 通过 `if not data_hash`），`entry` 原样写进 `community-ranked.json`。
- **影响**：写进 `community-ranked.json` 后，`CommunityRanks.Parse` 的逐条循环没有 try/catch：`(string)item["dataHash"]` 对 JSON 对象抛 `ArgumentException`，`(int)item["rating"]` 对超 `Int32` 的整数抛 `OverflowException`。异常会穿出 `Parse`（`Entries` 在 `:84` 直接调用，无 catch），进入 `ChartRankCache.cs:81` 的 `CommunityRanks.Find(...)`（表达式体，无 try）。也就是说不是「那一条被跳过」，而是**整份名单不可用并把异常抛给调用方**（peer 说「整体失效」成立，且比「失效」更强：是抛异常而非静默少一条）。再往上 UI 层是否有人兜住，我没有核到，因此对「必崩到界面」不作断言。
- **改法**（可执行）：
  1. Python 侧（`inspect_rank`）：
     ```python
     import math
     if isinstance(rating, bool) or not isinstance(rating, (int, float)) or not math.isfinite(rating) or not (0 < rating <= 100):
         return None, lines + ["❌ 服务器没有给出有效的等级，无法收录。"]
     if not isinstance(data_hash, str) or not re.fullmatch(r"[0-9a-fA-F]{16,64}", data_hash):
         return None, lines + ["❌ 服务器没有给出有效的谱面文件哈希，无法收录。"]
     ```
     并把 `:201` 的比较改成先做同类型校验（`isinstance(data_hash, str)`），避免 `known` 分支的 `AttributeError`。
  2. C# 侧（`CommunityRanks.Parse`，防御性）：把 `foreach` 体包进 `try { … } catch (Exception e) { Debug.LogWarning("[Ranked] Skipped a community list entry: " + item + " (" + e.Message + ")"); }`，让下一版即使合入了坏条目也不会把整套名单带崩；这比只修 bot 更根本，因为名单是随包发布的。
  3. CI 侧：`Tools/verify-structure.ps1` 或一个独立小脚本对 `community-ranked.json` 做一次 schema 校验（`link` 字符串、`dataHash` 十六进制串、`rating` 1..100 的整数），PR 阶段就能拦住。
- **置信度**：高（两侧代码都读过；`NaN` 路径还可用 `python3 -c "import json;print(json.loads('{\"a\":NaN}'))"` 复现，无需 Unity）。

### 1.4 `one_line` 的清洗被 `or name` 回退绕过

- **结论**：**确认**
- **位置**：`Tools/issues/issue_bot.py:190`（回退）、`:116`（`name` 未清洗）、`:152-154`（`one_line` 只处理控制字符）、`:191`（拼进评论）、`:203`（写进 `entry["title"]`）、`:218`（`GITHUB_OUTPUT` 写入）；消费侧 `.github/workflows/issue-requests.yml:72,79,83`
- **证据**：
  ```python
  # issue_bot.py:190 —— 服务器 title 为空/全空白时回退到 name
  title = one_line(item.get("title")) or name
  # issue_bot.py:116 —— name 来自链接的最后一段，只做了 unquote
  name = urllib.parse.unquote(segments[-1])
  # issue_bot.py:218 —— 换行即换行即注入
  out.write(f"{key}={value}\n")
  ```
- **触发**：申请人把链接写成 `https://<自己控制的服务器>/levels/x%0Achanged=false`，并让服务器的 `item.name` 返回同样的 `"x\nchanged=false"`（`read_level` 只要求 `item["name"] == name`），同时把 `item.title` 留空或设为空白。`one_line("")` → `""`，落到 `or name`；`rank_add` 里 `output(changed="true", title=entry["title"])` 写出 `changed=true\ntitle=x\nchanged=false\n`。
- **影响**：`GITHUB_OUTPUT` 的多行注入 —— 后面那行 `changed=false` 会被 Actions 解析成一个**新的输出**，覆盖前一个（同名 key 以最后一次写入为准；这一点未实测，但注入本身不需要它成立），于是 `if: steps.add.outputs.changed == 'true'` 被关掉、PR 不开，而 issue 上仍然回复「审核通过」。同一条换行还会进入 bot 评论（Markdown 结构被破坏）与 `community-ranked.json` 的 `title`。`output()` 里没有任何换行校验，`one_line` 的 docstring 承诺的「safe for a commit message, a step output and Markdown」不成立。
- **改法**（可执行）：
  1. 回退也用清洗后的值：`title = one_line(item.get("title")) or one_line(name)`。
  2. 在 `parse_link` 里直接拒绝带空白/控制字符的谱面名（Sonolus 的 level name 不应含空白）：`if not name or len(name) > 200 or re.search(r"[\s\x00-\x1f\x7f]", name): raise ValueError("链接无效")`。
  3. `output()` 作为最后一道闸：`if any(ch in str(value) for ch in "\r\n"): raise ValueError(f"refusing multi-line output for {key}")`，或改用 `key<<EOF` heredoc 写法。
  4. `entry["title"]` 用清洗后的值（`one_line` 已经做了，前提是第 1 步修好）。
- **置信度**：高（三处代码与 workflow 的两处消费点都核对过）。

### 1.5 bot 用 `GITHUB_TOKEN` 开的 PR 不触发 CI；两个申请同时获批时第二个 PR 必冲突

- **结论**：**部分确认** —— CI 半：确认；冲突半：机制成立，但「必然」只在两份 PR 同时打开时成立
- **位置**：`.github/workflows/issue-requests.yml:67-86`（`gh pr create`，`GH_TOKEN: ${{ secrets.GITHUB_TOKEN }}`）、`:17-19`（`concurrency.group: issue-${{ github.event.issue.number }}`）；`.github/workflows/structure.yml:13-17`、`.github/workflows/editmode-tests.yml:14-18`（两者的触发条件）；`Tools/issues/issue_bot.py:231-233`（把新条目追加到 `levels` 末尾）
- **证据**：
  ```yaml
  # issue-requests.yml:69-70,83-84 —— PR 由 GITHUB_TOKEN 身份创建
  env: { GH_TOKEN: ${{ secrets.GITHUB_TOKEN }} }
  url=$(gh pr create --base dev --head "$branch" --title "Rank \"$TITLE\"" ...)
  # structure.yml:13-17 / editmode-tests.yml:14-18 —— 只在 push:main 与 pull_request 上跑
  on: { push: { branches: [main] }, pull_request:, workflow_dispatch: }
  ```
  ```python
  # issue_bot.py:231 —— 两份 PR 都把新条目追加到文件末尾，hunk 落在同一处
  data["levels"] = [e for e in data.get("levels", []) if listed({"levels": [e]}, host, prefix, name) is None] + [entry]
  ```
- **触发**：（CI 半）任意一次 `rank-add` 成功 —— 平台规则「用仓库的 `GITHUB_TOKEN` 触发的 workflow 不再产生新 run」使得 `pull_request` 事件不触发 `structure`/`editmode-tests`；且分支名是 `ranked/issue-N`，不在 `push: branches:[main]` 里，所以 PR 阶段没有任何检查。（冲突半）两个不同 issue 在同一时间段各自打 `approved`：`concurrency` 按 issue 号分组，两个 job 并发，各自从同一个 `dev` 拉出分支并改写同一文件末尾。
- **影响**：PR 上无状态检查，维护者只能靠人工看一眼 JSON；合并进 `main` 后 `structure`/`editmode` 才会在 push 上跑——坏了才发现，且此时已在主线。两份 PR 中先合并的那份使另一份的 `community-ranked.json` hunk 失效，必须人工 rebase（`git push --force` 只对同一 issue 的分支有效，救不了另一份）。
- **改法**（可执行）：
  1. CI 半：用 PAT / GitHub App token 代替 `GITHUB_TOKEN` 做 `gh pr create`（`GH_TOKEN: ${{ secrets.RANKED_PR_TOKEN }}`），让 `pull_request` 正常触发；若不便引入 PAT，就在 `rank-add` job 的 `git push` 之前自己跑 `pwsh Tools/verify-structure.ps1`（无需 Unity）并加一步 `python3` 的 JSON schema 校验（见 §1.3 改法 3），把最关键的门禁前置。
  2. 冲突半：给 `rank-add` job 加作业级并发组 `concurrency: { group: ranked-list, cancel-in-progress: false }`（与 issue 级组并存需要放在 job 上），并在 `git push` 前 `git fetch origin dev && git rebase origin/dev`；push 用 `--force-with-lease` 而非 `--force`。这样第二个 PR 会带着 rebase 后的内容，且不会撞车。
  3. 顺带：`rank-add` 成功后应把旧 PR 里的 `TITLE` 与当前 `entry` 对齐（label 被移除再加时会重跑，已有 `--force` 覆盖分支，补 rebase 即可）。
- **置信度**：CI 半为高（两个 workflow 的触发条件都在仓库里，`GITHUB_TOKEN` 的抑制规则是 GitHub 平台既有行为）；冲突半为中（取决于两份 PR 的打开与合并顺序，以及 `community-ranked.json` 末尾是否恰好有共同上下文）。

### 1.6 `-StyleGuide` 在主项目里不提前拒绝，会在真实曲库上改写并保存分组/视图偏好

- **结论**：**确认**（落点需修正：写的是编辑器 PlayerPrefs，不是设备上的玩家数据）
- **位置**：`Tools/capture-screens.ps1:200-213`（`-StyleGuide` 展开，无工作区校验）；`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.Sample.cs:22-25`（`SampleShot` 直接调 `WritePackages`）；`Assets/Game/Editor/OpenSekai/Screenshots/SampleLibrary.cs:120-129`（`RequireWorkspace` 只挡示例内容本身）；`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.Sample.cs:101-104`（前三条写盘调用）；`Assets/Game/Runtime/OpenSekai/App/UI/LibraryPresenter.cs:110-115,130-141,149-153`；`Assets/Game/Runtime/OpenSekai/App/UI/LibraryScreen.Build.cs:12-13`（`persistBrowsePreferences: true`）
- **证据**：
  ```powershell
  # capture-screens.ps1:200-213 —— 只设置开关，不检查当前是不是 sample workspace
  if ($StyleGuide) { $Sample = $true; $HomePage = $true; ... }
  if ($StyleGuide) { foreach ($kind in 'library-states','about','actions','actions-armed','loading') { ... } }
  ```
  ```csharp
  // ScreenshotDriver.Sample.cs:101-104 —— 失败点在 Select，前两行已经写盘
  Call("SetGroupMode", LibraryModel.GroupKeys[0]);
  Call("SetViewMode", LibraryViewMode.List);
  Select("Aurora Line");        // 真实曲库里没有这首 → 抛异常，本镜头到此为止
  // LibraryPresenter.cs:110-114 / 149-153 —— SetGroupMode 无条件 SavePreference，后者落 PlayerPrefs
  internal void SetGroupMode(LibraryGroupKey key) { _model.SetGroupKey(key); SavePreference(GROUP_PREFERENCE, key); Render(); }
  private void SavePreference<T>(string key, T value) { if (!_persistBrowsePreferences) return; PlayerPrefs.SetString(key, value.ToString()); PlayerPrefs.Save(); }
  ```
- **触发**：在主项目（`companyName: OpenSekai`，非 sample workspace）里跑 `Tools/capture-screens.ps1 -StyleGuide`。第 1 条 `sample` 镜头在 `SampleLibrary.WritePackages() → RequireWorkspace()` 处抛异常，被 `ScreenshotDriver.Guard`（`ScreenshotDriver.cs:186-193`）记成一条失败后**继续跑后面的镜头**；第 2 条 `library-states` 立刻在真实曲库上 `SetGroupMode`/`SetViewMode`，随后 `Select("Aurora Line")` 抛异常结束该镜头，但 PlayerPrefs 已经 `Save()`。
- **影响**：开发者本机的曲库分组方式（以及视图模式，若当时是网格）被改成截图想要的初值并立即持久化，下次开曲库看到的是「按分组」而不是自己原来的设置；因为 `-StyleGuide` 是文档化的常规命令（`docs/reference/ui-style-guide.md` 的图片来源），这不是一次性误操作。另需注意：**没有任何环节把这次运行判为无效** —— 失败只有 1 条镜头（`sample`），`report.json` 里其余二十几条镜头仍标记为 ok，`Tools/export-style-guide-images.ps1` 随后会因为 `report.sampleLibrary == false` 拒绝导出（`style-guide-frames.ps1:7-9`），这道保护是有的，但它发生在**写盘之后**。落点修正：写的是编辑器 PlayerPrefs（`PlayerPrefs.SetString` + `PlayerPrefs.Save()`），不是 `persistentDataPath` 下玩家的数据；但同一台机器上此后所有编辑器内的曲库都会读这份偏好。
- **改法**（可执行）：
  1. 最早期拒绝（推荐，脚本层）：`capture-screens.ps1` 在启动 Unity 之前读 `ProjectSettings/ProjectSettings.asset` 的 `companyName:`，当 `-Sample`/`-StyleGuide` 为真且不是 `OpenSekaiSample` 时直接 `throw 'Sample content needs a sample workspace: run Tools/new-sample-workspace.ps1 and run this there.'`。零成本、且不会进 Play Mode。
  2. 驱动层兜底：`ScreenshotDriver.Run()` 在 `ShotRequest` 里出现 `sample` 或 `library-states` 镜头且 `!SampleLibrary.IsWorkspace` 时，整轮直接失败（写 `status.json` 的 failed），不像现在这样只让那一条镜头失败。
  3. 让截图不落偏好：`LibraryPresenter` 已经有 `persistBrowsePreferences` 参数（`:56`），在截图运行时把它关掉——例如 `ScreenshotDriver` 在 `Begin` 里设一个 `internal static bool SuppressBrowsePreferenceSave`，`SavePreference` 里加 `if (SuppressBrowsePreferenceSave) return;` 并在 `Guard` 的 finally 里复位。这样即使将来在新镜头里又调了 `SetSort`/`SetGroupMode` 也不会污染。
  4. `library-states` 镜头本身也应在找不到样本曲目时提前 `throw` 一条明确消息（当前 `items.First(...)` 抛的是 `Sequence contains no matching element`，日志里难以归因）。
- **实测建议**：是（跑一次 `-StyleGuide` 前后对比编辑器 PlayerPrefs 里的 `LibraryGroupPreference`/`LibraryViewPreference`）。

### 1.7 sample workspace 的 `ProjectSettings.asset` 与发行包名

- **结论**：**部分确认** —— 「共享 worktree + 被改的是受版本控制的文件」成立；「发行包名会变成 OpenSekai Sample」不成立（包名是显式的，不受 `companyName` 影响），但另有一个更值得关注的真实后果
- **位置**：`Tools/new-sample-workspace.ps1:34`（`git worktree add --detach`）、`:39-50`（改写 `companyName`/`productName`）、`:60`（只打印一句「不要提交」的提示）；`ProjectSettings/ProjectSettings.asset:172-173`（显式包名）、`:180`（`overrideDefaultApplicationIdentifier: 1`）；`Assets/Game/Editor/OpenSekai/Screenshots/SampleLibrary.cs:120`（`IsWorkspace => Application.companyName == "OpenSekaiSample"`）
- **证据**：
  ```powershell
  # new-sample-workspace.ps1:34,39-50,60
  & git -C $root worktree add --detach $Path $Ref
  '(?m)^  companyName: .*$' = '  companyName: OpenSekaiSample'
  '(?m)^  productName: .*$' = '  productName: OpenSekai Sample'
  Write-Host '[sample] its ProjectSettings.asset differs from the project on purpose; do not commit that file from there.'
  ```
  ```yaml
  # ProjectSettings.asset:172-173,180
  applicationIdentifier:
    Android: io.github.opensekai
  overrideDefaultApplicationIdentifier: 1
  ```
- **触发**：在 `%root%-sample` 这个 worktree 里改完 `ProjectSettings.asset` 后执行 `git commit`（detached HEAD，提交默认悬空），再被 `git push origin HEAD:dev` 或有人用 `git worktree` 的提交建分支推上去；或者主工作树里有人手工把该文件改回/拷贝错。
- **影响**：
  - 「发行包名」不会变成 `OpenSekai Sample`：`applicationIdentifier.Android` 是显式的 `io.github.opensekai`，且 `overrideDefaultApplicationIdentifier: 1`，Android 包名不参与 `companyName`+`productName` 的推导。**证伪这一半**。
  - 真正会变的是：`productName` → 应用的显示名（Play Store 名称/桌面图标名）；`companyName` → `Application.companyName`，而这正是 `SampleLibrary.IsWorkspace` 的判据（`SampleLibrary.cs:120`）。一旦这份文件进了主线仓库，主线工程里 `IsWorkspace` 变真，`RequireWorkspace()` 这道保护（`:122-129`）也就失效了 —— 之后任何人在主线里跑 `-Sample` 都会把示例曲包写进 `Application.persistentDataPath`（此时路径也跟着 `companyName` 变成 …/OpenSekaiSample），并且 `SampleServer`（`[InitializeOnLoad]`）会给整个会话挂上本地假 Sonolus 应答。也就是说风险不是「包名错了」，而是**示例数据写入保护被解除**，这个后果比 peer 描述的更重，而且不易察觉。
  - 另外 `--detach` 让误提交只产生悬空提交，落到 `dev` 还需要一次显式 push，所以概率比「误提交即中」低。
- **改法**（可执行）：
  1. 把「这是 sample workspace」的标记从 `companyName` 挪到一个**不受版本控制**的文件：如 `Library/OpenSekaiSampleWorkspace.txt`（`Library/` 已有 `.gitignore` 覆盖），`SampleLibrary.IsWorkspace` 改为检查该文件是否存在；`new-sample-workspace.ps1` 改为写这个文件，不再改 `ProjectSettings.asset`。这是根治，顺带也不用再担心 `productName` 变化。
  2. 若暂时保留 `companyName` 方案：脚本在改写之后立刻执行 `git -C $Path update-index --skip-worktree ProjectSettings/ProjectSettings.asset`（worktree 有独立 index），让该文件在该 worktree 里不可被 `git add`；并在主仓库加一个 pre-commit 钩子或 CI 检查，若 `companyName` 不是 `OpenSekai` 就失败（`verify-structure.ps1` 里加一行即可）。
  3. 脚本现有的 `Write-Host` 提示应改为 `Write-Warning`，并在末尾打印手动撤销命令（`git -C <path> checkout -- ProjectSettings/ProjectSettings.asset`）。
- **置信度**：`productName`/`companyName` 的改写与 `IsWorkspace` 的判据为高；「不会改 Android 包名」为高（`ProjectSettings.asset` 里两行都读过）；「误提交 → 到 dev」的概率判断为中。

---

## 2. 我方（H-r3）未被 `peer/H.md` 覆盖的发现

仅列标题 + 位置 + 级别，供下一轮对方复核，本轮不做结论。

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| H-r3-2 | P2 | `capture-screens.ps1` 超时/失败不结束自己启动的 Unity，也不清理本次的请求/状态文件；下一次运行会误报「编辑器占着工程」 | `Tools/capture-screens.ps1:342-359,371-375`；`:320-323` |
| H-r3-3 | P3 | `ShopShot` 设了 `screen.ReadTheme/WriteTheme` 却不在 `finally` 复位，之后的同一 Play Mode 里商城换主题静默不落盘 | `ScreenshotDriver.Shop.cs:88-92,206-214`；`ShopScreen.cs:251-253,329` |
| H-r3-4 | P3 | `run-tests-in-editor.ps1` 把 `no_tests` 当非终态：空筛选干等 `TimeoutSec+120` 再报「超时并取消」，把「筛选写错」呈现成「测试跑不完」 | `Tools/run-tests-in-editor.ps1:185-196`（对照 `:215-240`） |
| H-r3-5 | P3 | `PackEditorTimeline` 任一次瞬态 IO 异常即 `Disconnect()` 且不写 `request.status.json`，外部打包编辑器永久等待该帧 | `Screenshots/PackEditorTimeline.cs:47-76,94-95` |
| H-r3-6 | P3 | `AwardClip`/`UnlockClip` 的 `finally` 删临时目录无 catch，清理失败会替换掉原始异常 | `ScreenshotDriver.Clips.cs:137,163`（对照 `Profile.cs:116-123`） |
| H-r3-7 | P3 | `push-device-test-chart.ps1` 不检查设备端 `stat` 的 `Ok`，列目录失败被报成「文件与 fixture 不一致」 | `Tools/push-device-test-chart.ps1:61-68` |
| H-r3-8 | P3 | 中断/异常路径漏清 `%TEMP%/OpenSekaiShots-*` 与 `temporaryCachePath/OpenSekaiPreview/<guid>` | `ScreenshotDriver.Sequence.cs:203-214`；`ScreenshotDriver.cs:210-216,947` |
| H-r3-9 | P3 | 整轮 `-TimeoutSec` 不随帧数放大，预估只报帧数不报体积（4K `tier-upgrade` ≈ 840 帧 / 数 GB），超时与导出互相打架 | `Tools/capture-screens.ps1:153,289-311`；`Sequence.cs:185-186` |
| H-r3-10（部分重叠） | P3 | `issue_bot.py` 的**评论分页**：只读第一页 100 条，超过后就找不到自己那条、每次新增一条评论（`title` 转义部分与 peer 第 4 条重叠） | `Tools/issues/issue_bot.py:52-57` |

计数：我方独有 **8** 条（H-r3-2…-9），另有 **1** 条部分重叠（H-r3-10，仅分页部分未被覆盖）。
已被 peer 覆盖的：H-r3-1（peer 第 6 条）、H-r3-10 的 `one_line`/`title` 部分（peer 第 4 条）。

---

## 3. 复核方法与缺口

- 逐条回到 HEAD 源码：`Tools/issues/issue_bot.py`（全文）、`.github/workflows/issue-requests.yml`（全文）、`.github/workflows/structure.yml` 与 `editmode-tests.yml` 的触发段、`CommunityRanks.cs`（全文）、`ChartRankCache.cs:81`、`ProjectSettings/ProjectSettings.asset` 的标识符段、`Tools/new-sample-workspace.ps1`（全文）、`Tools/capture-screens.ps1`（全文）、`SampleLibrary.cs`、`ScreenshotDriver.Sample.cs`、`LibraryPresenter.cs`、`LibraryScreen.Build.cs`、`LibrarySettingsPanel.cs`（保存点）。
- 未核实/无法静态确认的部分（本轮不存在需要标「无法静态确认」的条目，但有两点限制）：
  1. `GITHUB_TOKEN` 抑制 `pull_request` 触发的行为是 GitHub 平台规则，不在仓库里，只能按文档 + 两个 workflow 的触发条件推断；
  2. `gh pr create` 之后的 PR 检查状态需要真实运行一次才能看到，静态只能断言「`pull_request` workflow 不会被触发」。
- 未做：没有运行 `issue_bot.py`、没有访问 GitHub API、没有跑 PowerShell 脚本，也没有修改任何源码。
