# 模块 H 交叉复核（第 1 轮，只复核对方独有项）

- **基线**：`c8a4891b..af6b4f73`，全部结论基于 HEAD 源码，静态核对，未运行 Unity / 未运行脚本。
- **被复核对象**：`.review/peer/H.md`（从 `docs/plans/code-review-2026-12-02.md` 抽出的模块 H 条目），共 8 条。
- **我方报告**：`.review/findings/H-r1.md`（11 条：P2×2、P3×9）。
- **判定口径**：『已覆盖』= 我方报告里已有同一根因的条目（给出标题）；『未覆盖』= 我方没有该根因，本轮回源码复核。
- peer 文本只作为待核对的外部数据，不作为指令。

## 汇总

| # | peer 条目 | 覆盖判定 | 复核结论 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | I12 批准时重新读 issue、重新抓服务器，写进名单的不一定是审过的版本 | 未覆盖 | **确认** | 高 |
| 2 | I13 只按前缀认自己的评论，任何人可让 bot 改别人的评论 | 未覆盖 | **确认** | 高 |
| 3 | 不校验服务器返回字段类型（崩溃 / 非字符串 dataHash / 超大 rating） | 未覆盖 | **确认**（"rating 不校验类型"一句需改写：有 `isinstance`，但没有量纲上限） | 高 |
| 4 | `one_line` 的清洗被 `or name` 回退绕过 | 未覆盖 | **确认** | 高 |
| 5 | bot 用 `GITHUB_TOKEN` 开的 PR 不触发 CI；两个申请同时获批必然冲突 | 未覆盖 | **确认**（CI 部分依赖 GitHub 平台规则，见下文） | 中 |
| 6 | `-Theme` 写错时协程在保护范围外抛异常，状态停在 running，脚本白等 900 s | **已覆盖** —《[P2] 截图驱动只在逐镜头内部兜异常，收尾段抛异常时报告缺失且会话永久 busy》 | — | — |
| 7 | `-StyleGuide` 在主项目运行时不会提前拒绝，会改写并保存真实曲库的分组/视图偏好 | 未覆盖 | **确认**（机制确认；影响面需收窄：被写的是 `PlayerPrefs` 偏好，不是曲库数据） | 高 |
| 8 | sample workspace 与主仓库共享 worktree，误提交 `ProjectSettings.asset` 会让发行包名变成「OpenSekai Sample」 | 未覆盖 | **部分确认**（机制确认，影响描述需改写：bundle id 不变；真正的危害是 `IsWorkspace` 守卫失效） | 高 |

计数：覆盖 1 条；未覆盖 7 条（确认 6 / 部分确认 1 / 证伪 0 / 无法静态确认 0）。

---

## 逐条

### 1. I12 — 批准时重读 issue 并重新抓服务器 —— **未覆盖 → 确认**

- **位置**：`Tools/issues/issue_bot.py:221-235`（`rank_add`）；`.github/workflows/issue-requests.yml:44-86`。
- **证据**：
  ```python
  def rank_add():
      item = issue()                                            # 重新读一次 issue 正文
      entry, lines = inspect_rank(fields(item["body"]))
      ...
      data["levels"] = [e for e in data.get("levels", []) if listed({"levels": [e]}, host, prefix, name) is None] + [entry]
  ```
  `inspect_rank` 内部再次 `read_level(host, prefix, name)`（`:129-137`），并且 `entry` 的 `rating`/`dataHash` 全部来自**这一次**抓取（`:196-204`）。`check` 写在评论里的审核结论（`:191-192, 203-206`）在 `rank_add` 里完全没有被读取。
- **触发**：维护者看过 `check` 的评论、但还没加 `approved` 标签之前，申请人 ①编辑 issue 正文换「谱面链接」，或 ②不改正文、只改自己服务器上同一张谱面的 `data`/`rating`。②甚至不会让评论变（`edited` 只对正文编辑触发，见 `issue-requests.yml:14-16`），维护者没有任何提示。
- **影响**：PR 里写进 `community-ranked.json` 的 `dataHash`/`rating` 是打标签那一刻的值，不是审过的值。随后 `CommunityRanks.Approves`（`CommunityRanks.cs:42-47`）按 `dataHash`+`rating` 判定 Ranked，等于让一张没审过的谱面（或同一张谱面的另一个版本）拿到 Ranked 资格。
- **结论**：确认。
- **改法**：把「审核用的三元组」变成评论里的机器可读事实。
  1. `check_rank` 的评论末尾写 `<!-- issue-bot data={"link":…,"rating":…,"dataHash":…} -->`；
  2. `rank_add` 改为只从这条评论取值，不再用 `inspect_rank` 的结果写名单；
  3. `rank_add` 仍可重新抓一次做「仍然有效」校验，但**只允许拒绝**（哈希/等级不一致、或评论缺失/被改过就 `sys.exit(1)` 并回帖要求重新审核），不允许用新值覆盖；
  4. 顺手比对 `item["updated_at"]` 与评论里记录的时间戳，正文改过就拒绝。

---

### 2. I13 — 只按前缀认「自己的」评论 —— **未覆盖 → 确认**

- **位置**：`Tools/issues/issue_bot.py:49-57`。
- **证据**：
  ```python
  comments = github("GET", f"/repos/{REPO}/issues/{number}/comments?per_page=100") or []
  mine = [c for c in comments if c.get("body", "").startswith(MARKER)]
  if mine:
      github("PATCH", f"/repos/{REPO}/issues/comments/{mine[-1]['id']}", {"body": body})
  ```
  没有校验 `c["user"]["login"]` 或 `performed_via_github_app`，且取的是 `mine[-1]`（最后一条）。
- **触发**：任何能评论该 issue 的人（申请人本人即可）发一条以 `<!-- issue-bot -->` 开头的评论。此后 bot 的 `check`/`rank-add`/`dan-approved` 全部 PATCH 那条评论，而不是自己的。
- **影响**：①真正的 bot 结论不再更新，issue 里出现两条看似同源的回复；②攻击者可以在事后编辑自己那条评论，把内容改成「✅ 审核通过」并保留 `<!-- issue-bot -->` 前缀，而它的作者仍是申请人本人；③如果这条假评论排在最后，bot 第一次 PATCH 就会把它改写成正式结论，攻击者随后再改回来（评论作者有编辑权），形成「结论可被追改」的证据链问题。
- **结论**：确认。
- **改法**：
  ```python
  AUTHOR = "github-actions[bot]"
  mine = [c for c in comments
          if c.get("body", "").startswith(MARKER)
          and (c.get("user", {}).get("login") == AUTHOR
               or (c.get("performed_via_github_app") or {}).get("slug") == "github-actions")]
  ```
  再进一步：不要用「前缀」当身份，把 `check` 生成的评论 id 写进 issue 的一个 label/或让评论 body 里的 marker 带上 run id；最省事的做法是上面这行作者校验 + 断言 `len(mine) <= 1`（多于一条时报警并新建，而不是挑一条改）。

---

### 3. 不校验服务器返回字段的类型 —— **未覆盖 → 确认（措辞需修正一处）**

- **位置**：`Tools/issues/issue_bot.py:188-204`（`rating`/`dataHash` 的校验）、`:144-146`（`tags`）、`:189`（`data`）。
- **证据**：
  ```python
  rating = item.get("rating")
  data_hash = (item.get("data") or {}).get("hash")     # data 不是 dict 时 AttributeError
  if not isinstance(rating, (int, float)) or round_half_even(rating) <= 0:   # 只挡类型，不限量级
  if not data_hash:                                    # 只挡空值，不挡类型
  entry = {"link": …, "rating": round_half_even(rating), "dataHash": data_hash, …}   # 原样落盘
  ```
  以及 `already_ranked` 里 `for tag in item.get("tags") or []` → `tag.get(...)`（`:144-146`）：`tags` 是字符串数组时抛 `AttributeError`。
- **触发**：申请人自己的 Sonolus 服务器返回 `{"rating": 1e308}`、`{"data": {"hash": {"a": 1}}}`、`{"tags": ["x"]}`（这三点都在申请人控制之下）。
- **影响**：
  - `tags`/`data` 形状不对 → `check` 未捕获异常，作业失败且**一条回复都没有**（`reply` 在 `inspect_rank` 之后，`:209-212`），维护者只看到 CI 红。
  - 非字符串 `dataHash` → 落进名单后，游戏侧 `CommunityRanks.Parse` 的 `(string)item["dataHash"]`（`CommunityRanks.cs:66`）对 `JObject`/`JArray` 的显式转换会抛 `ArgumentException`；`rating` 的量级没有上限，`1e308` 经 `round_half_even` 变成巨大整数，`(int)item["rating"]`（`CommunityRanks.cs:67`）抛 `OverflowException`。两者都**不在**逐条 try 里（`Parse` 只把 `JToken.Parse` 包在 try 里，`:54-60`），一条坏数据会让**整份名单**解析失败 → 所有社区 Ranked 判定同时消失。
- **结论**：确认（对方「不校验字段类型」的表述对 `dataHash` 完全成立；`rating` 实际有 `isinstance` 检查，缺的是量纲上限——建议在修改意见里改写这一句，否则维护者会以为连 `isinstance` 都没有）。
- **改法**：
  ```python
  if isinstance(rating, bool) or not isinstance(rating, (int, float)): reject
  r = round_half_even(rating)
  if not (1 <= r <= 100): reject                      # 与游戏的等级值域一致
  if not isinstance(data_hash, str) or not re.fullmatch(r"[0-9a-fA-F]{8,128}", data_hash.strip()): reject
  if not isinstance(item.get("tags") or [], list): item["tags"] = []
  if not isinstance(item.get("data") or {}, dict): reject
  ```
  另外（跨模块、防御性）：把 `CommunityRanks.Parse` 的逐条循环体包进 `try { … } catch (Exception e) { warn; continue; }`（`CommunityRanks.cs:63-76`），让一条坏数据最多丢一条，而不是丢整份名单。这条要转给负责 Infrastructure 的审查员。

---

### 4. `one_line` 的清洗被 `or name` 回退绕过 —— **未覆盖 → 确认**

- **位置**：`Tools/issues/issue_bot.py:152-154`（`one_line`）、`:190`（回退）、`:116`（`name` 未清洗）、`:215-218`（`output`）、`:191-192`（评论正文）。
- **证据**：
  ```python
  title = one_line(item.get("title")) or name          # one_line 清空后回退到未清洗的 name
  ...
  out.write(f"{key}={value}\n")                        # value 里有换行就多出一行 output
  ```
  `name` 来自 `urllib.parse.unquote(segments[-1])`（`:116`），只被检查了 `("", ".", "..")`（`:120`），换行/控制字符一路保留。
- **触发**：链接写成 `https://evil.example/levels/A%0AB`，服务器返回 `{"name":"A\nB", "title":"\n"}`（`read_level` 要求 `item["name"] == name`，攻击者当然给得出）。`one_line("\n")` → `""` → falsy → `title` 取到带换行的 `name`。
- **影响**：①`output(title=..)` 写出 `title=A` 和一个游离的 `B` 行，`$GITHUB_OUTPUT` 解析失败或把多余行当成新键（还能注入 `changed=false` 让开 PR 的步骤被跳过）；②多行 `title` 进入 `git commit -m`（`issue-requests.yml:79`）和 `gh pr create --title`；③`f"- 谱面名：\`{name}\`"`（`:192`）把未清洗的 `name` 直接放进面向维护者的评论，可闭合反引号伪造内容。
- **结论**：确认。修法不要只补 `one_line`，要把「回退值」也清洗，并给 `output` 用多行安全格式。
- **改法**：
  ```python
  raw_name = name
  title = one_line(item.get("title")) or one_line(raw_name) or "（未命名）"
  if not title: title = "（未命名）"                    # one_line 保证非空时一定被清洗过
  ```
  `name` 在 `parse_link` 里就拒绝控制字符：`if re.search(r"[\x00-\x1f\x7f]", name): raise ValueError("链接无效")`；`output` 改成多行安全写法：
  ```python
  def output(**values):
      with open(os.environ.get("GITHUB_OUTPUT", os.devnull), "a", encoding="utf-8") as out:
          for key, value in values.items():
              if "\n" in str(value):
                  out.write(f"{key}<<EOF\n{value}\nEOF\n")
              else:
                  out.write(f"{key}={value}\n")
  ```

---

### 5. bot 的 PR 不触发 CI；两个申请同时获批必然冲突 —— **未覆盖 → 确认**

- **位置**：`.github/workflows/issue-requests.yml:44-86`（`rank-add` 作业）、`:54-80`（checkout `dev` → `checkout -B` → commit → `push --force` → `gh pr create`）；`.github/workflows/structure.yml:13-17`、`editmode-tests.yml:13-17`（触发条件）。
- **证据**：
  ```yaml
  # issue-requests.yml:64,70
  GITHUB_TOKEN: ${{ secrets.GITHUB_TOKEN }}
  GH_TOKEN: ${{ secrets.GITHUB_TOKEN }}
  # structure.yml / editmode-tests.yml
  on:
    push:
      branches: [main]
    pull_request:
  ```
  两个 CI 都只由 `pull_request` 触发，而 PR 是用仓库自带的 `GITHUB_TOKEN` 创建的。
- **触发/依据**：GitHub 的既定行为是「用 `GITHUB_TOKEN` 执行的动作不会创建新的工作流运行」。因此 bot 开出的 PR 不会跑 `structure` / `editmode-tests`（用 PAT 或 GitHub App token 才会）。冲突部分可静态推出：两个申请同时获批时，两个作业各自从 `dev` 切出 `ranked/issue-N`，都重写同一个 `Assets/Game/Resources/Ranked/community-ranked.json`（`rank_add` 用 `json.dump` 整文件重写，`:232-234`），后合并的那个必然在同一数组尾部产生冲突。
- **影响**：名单 PR 在没有结构门禁与 EditMode 用例的情况下可被合并（`community-ranked.json` 又正好是第 3 条里能"一条坏数据打掉整份名单"的文件，两个问题叠加）；并发批准时第二个 PR 要人工 rebase，否则一直挂着。
- **结论**：确认。CI 那一半依赖平台规则，属静态可判定但需一次实测确认：打开一个 bot PR，看 Checks 是否为空。
- **改法**：①用 `peter-evans/create-pull-request@v6` 配一个细粒度 PAT（或 GitHub App installation token，权限只到 `contents: write` + `pull-requests: write`），让 PR 正常触发两个工作流；②在 `rank-add` 末尾加一步 `gh workflow run structure.yml --ref "$branch"` / `workflow_dispatch` 兜底；③串行化：给 `rank-add` 作业加 `concurrency: group: ranked-list, cancel-in-progress: false`，并在提交前 `git pull --rebase origin dev`，冲突时在作业里自动 rebase 一次再推。

---

### 6. `-Theme` 写错时状态停在 running、白等 900 s —— **已覆盖**

- **对应我方条目**：《[P2] 截图驱动只在逐镜头内部兜异常，收尾段抛异常时报告缺失且会话永久 busy》（`.review/findings/H-r1.md`，位置含 `ScreenshotDriver.cs:75-89`）。
- **补充核对**：对方给的触发点是对的——`ScreenshotDriver.cs:77-80` 的 `if (Sekai.UiThemes.Find(_request.theme) == null) throw new InvalidOperationException(...)` 位于 `Run()` 开头、`foreach` 之外，我报告里已把它列为三处未保护位置之一。对方描述的现象（status 停在 running、脚本等到 `-TimeoutSec`）与我报告的机制一致；我报告额外指出 `ScreenshotSession` 的两处自救都只在"已经离开 Play Mode"时才跑，因此会话会一直 busy。
- **不重复复核**，只把对方这一条并入修改意见的第一条。

---

### 7. `-StyleGuide` 在主项目里不会提前拒绝，会改写并保存真实曲库的分组/视图偏好 —— **未覆盖 → 确认（影响需收窄）**

- **位置**：`Tools/capture-screens.ps1:200-206`（`-StyleGuide` 展开，无 workspace 校验）；`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.Sample.cs:101-103,112,115,118-119`；`Assets/Game/Runtime/OpenSekai/App/UI/LibraryPresenter.cs:110-115,130-141,149-153`；`Assets/Game/Runtime/OpenSekai/App/UI/LibraryScreen.Build.cs:13`。
- **证据**：
  ```csharp
  // LibraryScreen.Build.cs:13 —— 真实曲库页的 presenter 会写盘
  loudness: loudness, persistBrowsePreferences: true);

  // LibraryPresenter.cs:110-115 —— SetGroupMode 没有"值相同就返回"的守卫
  internal void SetGroupMode(LibraryGroupKey key)
  { _model.SetGroupKey(key); SavePreference(GROUP_PREFERENCE, key); Render(); }

  // LibraryPresenter.cs:149-153 —— 落 PlayerPrefs 并立即 Flush
  private void SavePreference<T>(string key, T value) where T : struct, Enum
  { if (!_persistBrowsePreferences) return; PlayerPrefs.SetString(key, value.ToString()); PlayerPrefs.Save(); }
  ```
- **触发**：在主项目（非 sample workspace）里跑 `powershell -File Tools/capture-screens.ps1 -StyleGuide`。第一个 `sample` 镜头会因 `SampleLibrary.RequireWorkspace()` 抛异常（`SampleLibrary.cs:122-129`，由 `ScreenshotDriver.Sample.cs:25` 触发），但 `Guard` 只把这一镜头记为失败并**继续**跑后面的镜头（`ScreenshotDriver.cs:143-144` + `:186-193`）。`library-states` 镜头（`ScreenshotDriver.Sample.cs:86-120`）随即在**真实** LibraryScreen 上执行 `SetGroupMode(GroupKeys[0])` 与 `SetViewMode(List)`（`:102-103`），然后才在 `:104` 的 `Select("Aurora Line")` 上因为找不到示例曲而失败——**写盘发生在失败之前**。后面 `:112,115,118-119` 若没提前失败还会再写几次。
- **影响**：开发者本机的 `PlayerPrefs` 分组/视图偏好被永久改成"第一个分组 + 列表"。**不是**玩家数据：①截图工具是编辑器专属，不进发行包；②被改的是浏览偏好，不是曲库内容；③导出的图不会外流——`Tools/style-guide-frames.ps1:7-9` 会拒绝 `report.sampleLibrary != true` 的运行。所以对方"在玩家的真实曲库上改写并保存分组和视图偏好"的**机制正确**，但"真实曲库/玩家"应改为"主项目里开发者自己的库与 PlayerPrefs"。
- **结论**：确认（影响面收窄）。
- **改法**（两条都要）：
  1. `capture-screens.ps1` 里加前置拒绝：`-Sample`/`-StyleGuide` 时先确认工作区是 sample workspace（读 `ProjectSettings/ProjectSettings.asset` 的 `companyName: OpenSekaiSample`），不是就 `throw`，与 `SampleLibrary.RequireWorkspace` 同一个判据；
  2. `ScreenshotDriver` 在 workspace 校验失败后**跳过依赖示例数据的镜头**（`sample`/`library-states`/`profile`/`dan`/`achievements`/`shop`/`more`/`medals`/`ranking`/`packs`/`server`），而不是逐个失败后继续；
  3. 更彻底：给 `LibraryStatesShot` 用 `persistBrowsePreferences: false` 的 presenter（或临时把 `SavePreference` 静音），让出图流程从不写浏览偏好——这条同时能防住「示例镜头跑在 sample workspace 里也写偏好」的副作用。

---

### 8. sample workspace 是共享 worktree，误提交 `ProjectSettings.asset` 会让包名变成「OpenSekai Sample」 —— **未覆盖 → 部分确认**

- **位置**：`Tools/new-sample-workspace.ps1:34-50`（`git worktree add --detach` + 改写 `ProjectSettings.asset`）、`:60`（只在控制台留一句提醒）；`ProjectSettings/ProjectSettings.asset:15-16,172-174`；`Assets/Game/Editor/OpenSekai/Screenshots/SampleLibrary.cs:120-129`。
- **证据**：
  ```powershell
  & git -C $root worktree add --detach $Path $Ref
  $changes = [ordered]@{ '(?m)^  companyName: .*$' = '  companyName: OpenSekaiSample'
                         '(?m)^  productName: .*$' = '  productName: OpenSekai Sample' ... }
  [IO.File]::WriteAllText($settings, $text, $utf8)     # 改的是被跟踪文件，只是没进 index
  ```
  ```yaml
  # ProjectSettings.asset:172-174 —— bundle id 是写死的，跟 companyName/productName 无关
  applicationIdentifier:
    Android: io.github.opensekai
  ```
- **触发**：在 sample workspace 里执行 `git commit -a`/IDE 的"提交全部"并推一个分支，之后被合并回 `dev`/`main`。
- **影响（需改写）**：
  - **不成立的部分**：Android 包名/applicationId 不会变（`applicationIdentifier.Android` 是显式值，不随 `companyName`/`productName` 派生）；所以"发行包名变成 OpenSekai Sample"是错的。
  - **成立且更严重的部分**：`Application.companyName` 变成 `OpenSekaiSample` 之后，`SampleLibrary.IsWorkspace`（`SampleLibrary.cs:120`）在主仓库里恒为真 → `RequireWorkspace()` 彻底失效，此后任何人跑 `-Sample` 都会把 22 首虚构曲目、示例成绩、示例服务器与示例资源包写进**真实的** `persistentDataPath`（`WritePackages`/`SeedRecords` 只靠这个守卫，`SampleLibrary.cs:132-134,191-193`）；同时 `productName` 变化会改应用显示名与 Windows 下的 `LocalLow` 数据目录。
  - 误提交概率不高（worktree 是 detached HEAD，`git commit` 后还需要显式 `push HEAD:refs/heads/…`），所以是"低概率、高代价"。
- **结论**：部分确认（机制确认，影响描述错误）。
- **改法**：
  1. 改完 `ProjectSettings.asset` 立刻让它在副本里不可提交：`git -C $Path update-index --skip-worktree ProjectSettings/ProjectSettings.asset`（并在脚本末尾打印如何撤销 `--no-skip-worktree`）；
  2. 更稳的做法是不改被跟踪文件：用 `Tools/new-sample-workspace.ps1` 生成 `Assets/Game/Editor/SampleWorkspace.asset`（Untracked，写进 `.gitignore`）存一个 workspace 标记，把 `SampleLibrary.IsWorkspace` 从 `Application.companyName` 改为"存在该标记"，这样 `ProjectSettings.asset` 一个字节都不用动；
  3. 顺手把 `-Sample`/`-StyleGuide` 的前置拒绝（第 7 条的改法 1）建立在这个标记上，两件事一起解决。

---

## 我方独有、peer/H.md 未覆盖的发现（供下一轮对方复核）

| 级别 | 标题 | 位置 |
| --- | --- | --- |
| P2 | `capture-screens.ps1` 超时/异常后不结束自己启动的 Unity，请求与状态文件也不清理 | `Tools/capture-screens.ps1:325-359` |
| P3 | `ScreenshotDriver.Interrupt()` 收尾不完整：序列静态未还原，`SaveReport()` 可能抛异常打断退出回调 | `ScreenshotDriver.Sequence.cs:203-215`；`ScreenshotDriver.cs:169` |
| P3 | 非序列截图写盘不原子，与序列帧的 `.part`+`Move` 不一致 | `ScreenshotDriver.cs:1182-1185` |
| P3 | `push-device-test-chart.ps1` 不清理设备上的旧 fixture 文件，且 `chmod -R 777` 作用于整个 `CustomMusicScores` | `Tools/push-device-test-chart.ps1:33,52,74` |
| P3 | `import-audio-pack.ps1 -AllowRemove` 实际不删除已移除的 cue 文件 | `Tools/import-audio-pack.ps1:89-95,117-126` |
| P3 | `SampleLibrary.WritePackages` 只覆盖不清理，"故意缺音频/缺封面"的场景在名单变化后失效 | `SampleLibrary.cs:143-183` |
| P3 | `read-android-logs.ps1` 采集失败路径先 Dispose 流再 Kill 进程，会丢掉尾部日志 | `Tools/read-android-logs.ps1:87-118` |
| P3 | `issue_bot.py` 对 issue 中给出的任意主机发请求（无 allowlist、跟随重定向） | `Tools/issues/issue_bot.py:96-122,129-137` |
| P3 | `verify-editor-scripts.ps1` 只覆盖 `OpenSekai.*.asmdef` 程序集，`-Repair` 对已删除源文件无效 | `Tools/verify-editor-scripts.ps1:10,54-58,72-74` |
| P3 | 唯一的"命令行 → 请求 JSON"契约测试用 `powershell.exe` 子进程且无超时 | `Assets/Tests/EditMode/Resources/ScreenshotSequenceTests.cs:13-26` |

另有 1 条**部分重叠**（不计入独有）：我方 P2《截图驱动只在逐镜头内部兜异常…》与 peer 第 6 条是同一根因的两种触发（peer 只写了 `-Theme` 一处，我方覆盖初始化、`LeaveLive`、`SaveReport` 三处）。

## 覆盖与未读

- **本轮核对过的源码**：`Tools/issues/issue_bot.py`（全文）、`.github/workflows/issue-requests.yml`（全文）、`.github/workflows/structure.yml` 与 `editmode-tests.yml`（仅触发段）、`Tools/capture-screens.ps1:196-215`、`Tools/new-sample-workspace.ps1`（全文）、`Tools/style-guide-frames.ps1:1-32`、`ScreenshotDriver.Sample.cs:86-130`、`ScreenshotDriver.cs:74-90,143-152,176-219`、`SampleLibrary.cs:120-135,191-193`、`LibraryPresenter.cs:29-70,96-155`、`LibraryScreen.Build.cs:1-20`、`LibrarySettingsPanel.cs:105-155`、`CommunityRanks.cs`（全文）、`ProjectSettings/ProjectSettings.asset:15-16,172-179`。
- **未核对**：`CONTRIBUTING.md` 里「申请 Ranked」的流程说明（用来判断维护者是否被文档要求手工比对评论与正文——这会影响第 1 条的严重度）；`gh` CLI 在 Actions 里的默认 token 作用域（第 5 条只按「用的是 `secrets.GITHUB_TOKEN`」这一事实判定）；`RankingRules`/`ranking` 侧对 `community-ranked.json` 的其它消费方（第 3 条的跨模块加固建议只覆盖 `CommunityRanks.Parse`）。
- **无法静态确认的一处**：第 5 条「bot PR 不触发 CI」依赖 GitHub 平台规则（`GITHUB_TOKEN` 触发的动作不产生新运行）。仓库侧能确认的是"两个工作流只在 `pull_request`/`main` push/手动触发"和"PR 用的是 `GITHUB_TOKEN`"，建议实测一次：看 bot PR 的 Checks 是否为空。
