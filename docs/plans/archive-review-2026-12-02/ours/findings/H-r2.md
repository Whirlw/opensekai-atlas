# 模块 H（编辑器、截图驱动、工具脚本）— 独立审查员 H-R2

审查范围：`c8a4891b..af6b4f73`（2026-11-20 → 2026-12-02），模块 H 的 92 个文件（生产 91 / 测试 1，新增 10,041 行）。
主视角：数据与契约——截图样例数据是否与真实内容同源、美术清单/尺寸表与产物是否一致、`verify.ps1` 与 CI 的关系、路径可移植性、生成资产的提交约定、脚本的幂等与可重入。

**结论**：模块 H 基本是编辑器与工具代码，不进发行包，没有发现 P0/P1。数据契约的整体设计（`hud-sizes.tsv` 当单一清单、`SampleLibrary.Songs` 当样例内容的唯一源、`export-style-guide-images.ps1` 从报告哈希反查帧）是自洽的，我逐个核对了其中最容易漂移的三条链，都干净：
- `ArtSource/Tools/data/hud-sizes.tsv` 的 116 条（117 行含表头）↔ `ArtSource/HUD` 的 116 个 PNG（`verify.ps1:194-207` 用渲染器的 `Group()` 反查，无多余/缺失）；
- `export-style-guide-images.ps1` 的 81 个键 ↔ `docs/images/ui-style/*.jpg` 81 个文件（键与文件一一对应，无多无少）；81 个源帧名都能由 `ScreenshotDriver.*` 的 `stem + "-…"` 推出（如 `library-dropdown`、`medals-special120`、`ranking-upgrade-0.30`、`dan_000.750s-award`）；
- `import-audio-pack.ps1` 的两个音效组 ↔ `Assets/StreamingAssets/sound/manifest.csv` ↔ 磁盘目录 ↔ 运行时的 `LiveConfig.BUILTIN_HIT_SOUND_BUNDLE` / `LIVE_COMMON_SOUND_BUNDLE`，以及 `OpenSekaiAssetBundleBuildPipeline.cs` 删掉的三个旧 bundle 在运行时代码里已无引用——这四处一致。

真正的问题集中在「校验没有执行入口」和「同一份规则/几何被抄成第二、第三份」上。

## 汇总

| 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- |
| P2 | 美术与工具链的三套校验没有执行入口，其中一个在 Windows 上必然跳过 | `Tools/tests/verify-editor-script-paths.ps1:16`、`ArtSource/Tools/verify.ps1:1-3`、`.github/workflows/structure.yml:26-32` | 高 |
| P3 | 样例库的成绩是游戏规则的平行实现：等级阈值、键数、分数上限都对不上 | `SampleLibrary.cs:238-269`、`ShotRequest.cs:194-204` | 高 |
| P3 | `verify.ps1` 的音符图集几何与明度下限是 `Notes.cs` / 主题色的手抄副本 | `verify.ps1:213-231` ↔ `Notes.cs:13,95,106` | 高 |
| P3 | 示例谱面站声明了 `/data/<slug>` 与空 hash，但不处理 `/data/` 请求 | `SampleServer.cs:74,178-181` | 高 |
| P3 | `capture-screens.ps1` 记录的 info 页淡出时间已过期（2.35 / 2.9 s vs 代码 2.2 s） | `capture-screens.ps1:63-64` ↔ `MusicInfoPageBuilder.cs:438` | 高 |
| P3 | `-Result` 预设名在三个地方各写一遍，新增一个结算样例要改三处 | `capture-screens.ps1:241-254`、`ShotRequest.cs:186,211-229` | 高 |
| P3 | 字体烘焙的目录白名单只覆盖 5/11 个 UI 子目录、3/49 个根文件 | `FontAssetRebuilder.cs:99-104` | 高 |
| P3 | `apply-atlas-art.ps1` 的 pinned sprite 已全部失效，`Test-Path` 守卫让失配静默通过 | `apply-atlas-art.ps1:67-74` | 高 |
| P3 | `sortingFudge +=` 每个镜头重算一次：同一轮里后拍的帧粒子排序与前拍不同 | `ScreenshotDriver.cs:835-837,887,217` | 中 |
| P3 | `verify-structure.ps1` 新增的行锚点白名单不校验行号是否存在 | `verify-structure.ps1:113` | 高 |

---

### [P2] 美术与工具链的三套校验没有执行入口，其中一个在 Windows 上必然跳过

- **位置**：
  - `Tools/tests/verify-editor-script-paths.ps1:16`（无入口，且在本项目唯一的工作平台上必定跳过）
  - `Tools/tests/verify-android-adb-parsing.ps1:1-4`（无入口）
  - `ArtSource/Tools/verify.ps1:1-3`（无入口，只在文档里被要求「手动跑」）
  - `.github/workflows/structure.yml:26-32`（CI 只跑 `verify-structure.ps1` + `verify-coding-standards.ps1`）
- **证据**：
  ```powershell
  # Tools/tests/verify-editor-script-paths.ps1:13-16
  $original = Join-Path $sourceDir 'Note.cs'
  $renamed  = Join-Path $sourceDir 'note.cs'
  Set-Content $original 'public class Note {}'
  if ([IO.File]::Exists($renamed)) { Write-Host 'Skipped on a case-insensitive filesystem.'; return }
  ```
  ```powershell
  # ArtSource/Tools/verify.ps1:1-3 —— 唯一的调用方是 ArtSource/README.md:28 的手写命令
  # Checks the V2 art against what the game cuts out of it. Run in Windows PowerShell (5.1):
  #   powershell -NoProfile -ExecutionPolicy Bypass -File ArtSource/Tools/verify.ps1
  ```
- **触发**：`verify-editor-script-paths.ps1` 在 Windows（或任何大小写不敏感的卷）上运行：`Set-Content Note.cs` 之后 `File.Exists("note.cs")` 返回真，脚本打印 Skipped 并以 0 退出。该脚本注释本身写着「Run with PowerShell and the Unity Editor's .NET 8 SDK on a case-sensitive filesystem」——即它只能在 Linux 上有效，而 Linux 上没有任何 job 调它。全仓库对这两个文件名的引用只有 `docs/changelog/code-review-0.7.0-to-0.8.0.md:54` 一处说明文字。
- **影响**：模块 H 里三条「产物 vs 清单」的保证目前全靠人记：
  1. `ArtSource/{Notes,NotesV2,HUD,Effects,Backgrounds}` 下已提交的 218 张 PNG（35+35+116+28+4）与 `hud-sizes.tsv` / 各绘图代码是否一致，没有自动门禁；
  2. `verify-editor-scripts.ps1` 的核心回归（大小写改名必须被检出）在任何环境下都不会被验证，改坏了没人知道；
  3. `AndroidAdb.psm1` 的 `adb devices -l` / `adb mdns services` / `ip -o` 解析回归也不会跑，下一次改解析正则时只有真机才能发现。
- **置信度**：高（三处都无调用方，`File.Exists` 的大小写语义可直接推断；Windows 是本项目唯一编辑器宿主）
- **建议**：把 `Tools/tests/*.ps1` 接进 `structure.yml`（`verify-android-adb-parsing.ps1` 无外部依赖，ubuntu 上直接可跑）；`verify-editor-script-paths.ps1` 的跳过分支改成 `exit 1`（或在 Linux job 里跑），别用 0 退出伪装成功；`ArtSource/Tools/verify.ps1` 依赖 `System.Drawing`，至少加一条「改了 `ArtSource/Tools/**` 就得在 PR 里贴 `verify.ps1` 输出」的检查单，或把它重写成能在 CI 跑的 .NET 脚本。
- **需实测**：否

---

### [P3] 样例库的成绩是游戏规则的平行实现：等级阈值、键数、分数上限都对不上

- **位置**：`Assets/Game/Editor/OpenSekai/Screenshots/SampleLibrary.cs:236-269`（`Run`）、`SampleLibrary.cs:238`（`notes`）、`SampleLibrary.cs:257`（`Rank`）；`Assets/Game/Editor/OpenSekai/Screenshots/ShotRequest.cs:194-204`（`ResultSample` 的默认值）
- **证据**：
  ```csharp
  // SampleLibrary.cs:238-242, 257
  int notes = 640 + song.Level * 24;
  int score = allPerfect ? 1000000 : fullCombo ? 991000 + random.Next(8000) : 936000 + random.Next(50000);
  ...
  Rank = score >= 950000 ? "S" : "A",
  ```
  游戏自己的阈值在 `Assets/Game/Runtime/OpenSekai.Core/Scoring/ScoreGauge.cs:20-23`：
  ```csharp
  public const int SCORE_C = 900_000;  public const int SCORE_B = 950_000;
  public const int SCORE_A = 975_000;  public const int SCORE_S = 990_000;
  ```
- **触发**：在 sample workspace 里跑 `capture-screens.ps1 -StyleGuide`（或 `-Sample`）。`SampleShot` 调 `SampleLibrary.SeedRecords()`，把 22 首样例曲的运行记录写进样例档案，其中 936,000–974,999 分的那些被写成 `Rank = "A"`，而游戏自己的 `ScoreGauge.RankOf` 会给出 C 或 B（低于 950,000 是 C）。同时每首样例曲装的都是 `Tools/fixtures/baseline_tap` 的谱面（实测 `score.json` 的 `NoteList` 有 173 条记录，`CLAUDE.md` 记为 209 判定点），而记录里的 `TotalComboCount` 是 640 + Level×24 = 1360–1504。
- **影响**：`docs/reference/ui-style-guide.md` 里个人资料 / Best 30 / 游玩记录那几张图展示的是游戏不可能产生的数据：等级字母与该分数的评级不符、总键数约为实际谱面的 7–8 倍。任何对照截图核对 UI 的人（包括以后接手的开发者）都会拿错误数据当基准；如果有人在样例曲库里真打一局，记录页与结算页的键数会互相矛盾。另外 `ResultSample` 的默认 `score = 1084217` 超过了 `ScoreGauge.MAXIMUM_SCORE = 1_000_000`，`rank = "S"` 同时带 4 个 bad / 3 个 miss——这组默认值只有手写 request JSON 才会命中，但说明这批数字从未与规则对过一遍。
- **置信度**：高（阈值与代码双向核对过；键数直接数了 fixture）
- **建议**：`Run` 用 `ScoreGauge.Standard.RankOf(score)` 取等级、用 fixture 谱面的真实判定点数量取 `TotalComboCount`；`ResultSample` 的默认值改成合法组合（分数 ≤ 1,000,000，rank 与分数一致，连击数 ≤ 总键数），或者干脆删掉默认值、强制走 `Preset`。
- **需实测**：是——只看 `-StyleGuide` 跑出来的 `profile-history` / `profile-best30` 截图就能确认

---

### [P3] `verify.ps1` 的音符图集几何与明度下限是 `Notes.cs` / 主题色的手抄副本

- **位置**：`ArtSource/Tools/verify.ps1:212-233`（格高 188、格宽 354、边界 55/298、上沿 50/72、面高 83/44、明度下限 7 个常数）↔ `ArtSource/Tools/Notes.cs:13,95,106`（`Left = 55f, Right = 299f, Width = 354f`；`canvas.View(0f, row * 188f, 354f, 188f)`；`(n.Slim ? 44f : 83f)`）
- **证据**：
  ```powershell
  # verify.ps1:213-219
  $y = $k * 188
  $slim = $k -ge 4; $top = if ($slim) { 72 } else { 50 }; $bottom = if ($slim) { 116 } else { 133 }
  $b = $p.Bounds(250, 0, $y, 354, 188)
  Check "$skin/notes.png cell $k" ($b[0] -eq 55 -and $b[2] -eq 298 -and $b[1] -eq $y + $top -and $b[3] -eq $y + $bottom - 1 ...)
  ```
  ```powershell
  # verify.ps1:225  —— 7 个量出来的明度下限，没有任何地方记录它们是怎么来的
  $minimumLuminance = 0.70169285440119777, 0.6983611267703137, ...
  ```
- **触发**：改 `Notes.cs` 的格高、格宽、左右留白或 slim 格的面高（例如把 `188f` 改成 192f，或把 `Right` 从 299 挪到 300）。`verify.ps1` 不会跟着变。
- **影响**：`verify.ps1` 是这 218 张已提交 PNG 唯一的几何正确性检查（见上一条）。几何一改，它会对错误的行采样并报 FAIL，但报告只给出「body x … rows …」，看不出是渲染器变了还是断言过期；7 个明度下限则会在任何主题色调整后变成一串无来源的失败数字。这套脚本的存在意义是「产物与代码一致」，而它自己与代码不是同源。
- **置信度**：高
- **建议**：把格几何（cell 宽高、左右边界、两种面的上下沿）与明度下限作为常量从 `ArtV2.Notes` 暴露出去，`verify.ps1` 从 `[ArtV2.Notes]::…` 读；下限随 `Theme` 一起算出来，而不是钉 17 位小数。
- **需实测**：否

---

### [P3] 示例谱面站声明了 `/data/<slug>` 与空 hash，但不处理 `/data/` 请求

- **位置**：`Assets/Game/Editor/OpenSekai/Screenshots/SampleServer.cs:74`（`Answer` 没有 `/data/` 分支）、`SampleServer.cs:178-181`（`bgm` / `data` 的 `hash` 为空串、`data.url` 为 `/data/<slug>`）；运行时短路点：`Assets/Game/Runtime/OpenSekai/Infrastructure/Sonolus/SonolusLevelInstaller.cs:172-202`
- **证据**：
  ```csharp
  // SampleServer.cs:52-75 —— 只认 /covers/、/audio/ 和 /sonolus/ 前缀，其余一律返回不存在的路径
  if (path.StartsWith(COVERS, StringComparison.Ordinal)) { ... }
  if (path.StartsWith(AUDIO,  StringComparison.Ordinal)) { ... }
  return path.StartsWith(API + "/", StringComparison.Ordinal) ? WriteJson(path, url) : FileUrl(null);
  ```
  ```csharp
  // SampleServer.cs:178-181
  ["cover"] = new JObject { ["hash"] = Sha1(song.CoverPath), ["url"] = "/covers/" + song.Slug + ".png" },
  ["bgm"]   = new JObject { ["hash"] = string.Empty, ["url"] = "/audio/" + song.Slug + ".wav" },
  ["data"]  = new JObject { ["hash"] = string.Empty, ["url"] = "/data/" + song.Slug }
  ```
- **触发**：在 sample workspace 里打开示例谱面站，点开一首 **非** 服务器来源的样例曲（`SampleLibrary.Songs` 里 `Publication.Local` 的 10 首，以及 2 首 `Server` 中没写 `source` 文件的）并选「下载」。`SonolusLevelInstaller.InstallAsync` 先查本地是否已有，`Local` 曲目没有 `SOURCE_FILE_NAME`，于是走到 `client.DownloadAsync(level.Data, …)` → 请求 `https://charts.example.com/data/<slug>` → `Answer` 落到 `FileUrl(null)`（一个不存在的绝对路径）→ 下载失败。
- **影响**：示例服务器只做到「可浏览」——12 首「示例（Local）」曲目在服务器上看起来可下载，但下载必然失败，在样例工作区里试这条正常玩家路径会得到一个莫名其妙的错误页。`-StyleGuide` 的 `server` 镜头只浏览不下载，所以发布出来的图不受影响，但这条契约（「示例服务器能顶替真实服务器」）是不完整的。
- **置信度**：高（`Answer` 的路径分支与 `InstallAsync` 的下载分支都读过了）
- **建议**：要么给 `Answer` 加 `/data/<slug>` 分支（返回该包目录里的 `score.json`，与 `/audio/` 的做法一致），要么让 `Level()` 对 `Publication.Local` 的曲目不输出 `data`/`bgm`（`IsSupported` 会把它们判为不可下载并给出理由）。
- **需实测**：是——在样例工作区点一次下载即可

---

### [P3] `capture-screens.ps1` 记录的 info 页淡出时间已过期（2.35 / 2.9 s vs 代码 2.2 s）

- **位置**：`Tools/capture-screens.ps1:63-64` ↔ `Assets/Game/Editor/OpenSekai/MusicInfoPageBuilder.cs:438`
- **证据**：
  ```powershell
  # capture-screens.ps1:63-64
  #   -Info         Seconds since the info page starts; it fades out at about 2.9 s
  #                 (0.1 + 0.01 + JacketFadeOutDelaySec 2.35 + 0.45).
  ```
  ```csharp
  // MusicInfoPageBuilder.cs:438（本次改动把 2.35f 改成 2.2f）
  SetField(view, "jacketFadeOutDelaySec", 2.2f);
  ```
  `MusicInfoView.cs:139` 的字段默认值同样是 `2.2f`。
- **触发**：读 `capture-screens.ps1` 的 `-Info` 说明，按「2.9 s 时淡出」挑时间点去拍 info 页（例如 `-Info 2.85` 想拍淡出前最后一帧）。
- **影响**：文档里的数字与代码里的常量不一致，脚本自己给的算式（0.1 + 0.01 + 2.35 + 0.45）也不再成立；实际淡出约在 2.76 s。这是操作者用来决定采样时刻的唯一提示，错了就白跑一轮截图（每轮含 Unity 启动可能十几分钟）。
- **置信度**：高
- **建议**：把注释里的 2.35/2.9 改成 2.2/2.76，并写成「见 `MusicInfoView.PlayDurationSeconds`」而不复述算式。
- **需实测**：否

---

### [P3] `-Result` 预设名在三个地方各写一遍，新增一个结算样例要改三处

- **位置**：`Tools/capture-screens.ps1:239-257`（`$presets` 哈希表）、`Assets/Game/Editor/OpenSekai/Screenshots/ShotRequest.cs:211-229`（`ResultSample.Preset`）、`ShotRequest.cs:186`（`settlement` 字段的 XML 注释里的枚举名单）
- **证据**：
  ```powershell
  # capture-screens.ps1:241-251
  $presets = @{
      default = @{ settlement = 'FirstClear' }
      fc      = @{ settlement = 'SameChartFullCombo' }
      ...
      loaderror = @{ kind = 'LoadError' }
  }
  ```
  ```csharp
  // ShotRequest.cs:214-226 —— 同一张名字表，换成 C# 再写一遍
  switch ((preset ?? string.Empty).ToLowerInvariant())
  {
      case "": case "default": sample.settlement = "FirstClear"; break;
      case "fc": sample.settlement = "SameChartFullCombo"; break;
      ...
  }
  ```
  注意 ps1 里的 `$presets` 是**直接**往 JSON 里写 `settlement` 的，`ResultSample.Preset` 在 `-Result` 这条路径上完全没被用到（只有 `ScreenshotSession.cs:203` 的菜单入口和 `ScreenshotDriver.cs:257` 的兜底用它）。
- **触发**：有人给 `SettlementExample` 加一个样例（或改名），只在 C# 侧（或只在 ps1 侧）更新。
- **影响**：`capture-screens.ps1 -Result <新名>` 会在 `$presets.ContainsKey` 处以「Unknown -Result preset」直接抛错，而 C# 侧能接受；反过来，C# 侧改名后 ps1 仍把旧 settlement 名写进请求，`ToResult` 里 `Enum.TryParse` 失败会**静默**退回 `ResultSample` 的手写默认值（见上一条，那个默认值本身不合法），于是拍出来的是另一个页面状态，而报告里 `detail` 显示的还是原本要的样例名。这是「配置与实现的第二份拷贝」，与本模块其他地方的清单化做法（`hud-sizes.tsv`、`Songs`）不一致。
- **置信度**：高
- **建议**：ps1 只传预设名（`result = @{ preset = $name }`），由 `ResultSample.Preset` 单点解析；或者 ps1 支持 `-Result` 直接填 settlement 名，去掉 `$presets` 表。
- **需实测**：否

---

### [P3] 字体烘焙的目录白名单只覆盖 5/11 个 UI 子目录、3/52 个根文件

- **位置**：`Assets/Game/Editor/FontAssetRebuilder.cs:99-104`
- **证据**：
  ```csharp
  private static string HomeMenuCharacters()
  {
      const string UI = "Assets/Game/Runtime/OpenSekai/App/UI";
      var files = new List<string>();
      foreach (string folder in new[] { "Packs", "Server", "Shop", "Clips", "Dan" })
          files.AddRange(Directory.GetFiles(Path.Combine(UI, folder), "*.cs", SearchOption.AllDirectories));
      foreach (string file in new[] { "LibrarySettingsPanel.cs", "LibrarySettingRows.cs", "LocalLogPanel.cs" })
          files.Add(Path.Combine(UI, file));
  ```
  `Assets/Game/Runtime/OpenSekai/App/UI` 实际有 11 个子目录（`Achievements` 13 个 .cs、`Clips` 4、`Dan` 14、`Home` 18、`Medals` 42、`Packs` 11、`Profile` 10、`Result` 8、`Server` 10、`Shop` 8、`Themes` 2）和 49 个根级 .cs。
- **触发**：在 `Profile/`、`Result/`、`Home/`、`Medals/`、`Achievements/` 或 `App/UI` 根目录里新增一条固定中文文案，然后跑 `OpenSekai/Dev/Fonts/Bake Library Glyphs`。
- **影响**：新字不在烘焙集合里，`TryAddCharacters` 不会把它加进 SDF 图集；`m_ClearDynamicDataOnBuild=false` 意味着运行时 TMP 才会动态加字形——第一次出现这条文案时会就地生成 SDF（真机上表现为一次卡顿），图集塞满后表现为方块。而这个菜单项存在的理由，它的注释写得很清楚：「so a new setting, shop item or translated caption does not trigger SDF generation on tap」。`LABELS` 那段手写字库是兜底，但覆盖范围同样靠人维护。
- **置信度**：高（目录与文件数已实测；「新文案一定没被覆盖」需要具体文案，但白名单是封闭的这一事实确定）
- **建议**：改成扫 `App/UI` 下的全部 `*.cs`（正则已经排掉了注释行），只把确实不想烘焙的文件放进排除表；或者用一次编译期的 `[TextLiteral]`/常量扫描替代目录白名单。
- **需实测**：是——真机上首次打开含新文案的页面，看是否有一次性卡顿、图集是否增长

---

### [P3] `apply-atlas-art.ps1` 的 pinned sprite 已全部失效，`Test-Path` 守卫让失配静默通过

- **位置**：`Tools/apply-atlas-art.ps1:67-74`
- **证据**：
  ```powershell
  # Two sprite assets are both named gauge_base_h16_dbl, so the name alone picks whichever is listed last and the
  # other trough never got painted. Pin each kit file to the sprite with the matching rectangle:
  # gauge_base_h16_dbl.png is the score trough (1363,828), gauge_base_h16_dbl_2.png the life trough (204,1800).
  $pinnedSprites = @{ 'gauge_base_h16_dbl' = 'gauge_base_h16_dbl_0.asset'; 'gauge_base_h16_dbl_2' = 'gauge_base_h16_dbl.asset' }
  foreach ($kitName in $pinnedSprites.Keys) {
      $path = Join-Path $SpriteFolder $pinnedSprites[$kitName]
      if (Test-Path $path) { $spriteByName[$kitName] = (Get-Item $path).FullName }
  }
  ```
  实测：`Assets/Graphics/Sprites` 只剩 14 个 sprite asset，没有任何 `gauge_base_h16_dbl*`；两个槽位的图已经迁到 `Assets/Graphics/AtlasSprites/LiveAtlas/{gauge_base_h16_dbl,gauge_base_h16_dbl_2}.png`（整图，不再有 rect）。另外 `ArtSource/Tools/manifest.csv`（注释里「matching the rects in …」的来源）也已删除。
- **触发**：任何人读这段注释，都会以为「两个同名的槽位 sprite 靠 rect 钉住」仍然有效；或者以后有人把这两个槽位重新打进图集（回到 `Graphics/Sprites` 带 rect 的形态）。
- **影响**：`Test-Path` 守卫让「找不到被钉的 asset」变成静默跳过，于是回到上面那种形态时，两个槽位又会被同名规则随便选一个——这正是当初加 pin 要修的那个 bug（「the other trough never got painted」），而且不会有任何提示；注释里 `(1363,828)` / `(204,1800)` 这两个矩形在当前图集里已不存在，会把下一个人引到错误坐标。同时第 50 行已按 `$migrated` 把这两个 kit 文件从图集粘贴路径里排除，等于 pin 整段是死代码。
- **置信度**：高（文件名与目录已实测确认不存在）
- **建议**：删掉 `$pinnedSprites` 整段与那条注释；如果还要保留「同名 sprite 必须钉住」的机制，就把「钉住的 asset 不存在」改成报错而不是跳过，并把 rect 从 sprite asset 里读出来做断言而不是写在注释里。
- **需实测**：否

---

### [P3] `sortingFudge +=` 每个镜头重算一次：同一轮里后拍的帧粒子排序与前拍不同

- **位置**：`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.cs:835-837`（`+=`）、`ScreenshotDriver.cs:887`（`_seededParticles.Clear()`）、`ScreenshotDriver.cs:217`（`Guard` 每个镜头结束都调 `StopMotionClock()`）
- **证据**：
  ```csharp
  // ScreenshotDriver.cs:831-837
  if (system == null || !_seededParticles.Add(system)) continue;
  uint hash = StableHash(system.transform);
  if (system.TryGetComponent<ParticleSystemRenderer>(out var renderer)
      && system.GetComponentInParent<ParticleSystemController>(true) != null)
      renderer.sortingFudge += (hash / (float)uint.MaxValue - 0.5f) * 0.001f;
  ```
  ```csharp
  // ScreenshotDriver.cs:886-887（StopMotionClock 里只清集合，不还原 sortingFudge）
  _motionClock.Reset();
  _seededParticles.Clear();
  ```
- **触发**：一轮里有两个以上 `live` / `finish` / `clip` 镜头（`StartMotionClock` 只在它们里调用）。第 k 个镜头看到的是同一个 ParticleSystemRenderer 被加了 k 次 `sortingFudge`。
- **影响**：这段代码的目的写在注释里：「Coplanar transparent emitters otherwise tie on depth and are ordered by transient renderer IDs」——即为了让共面的半透明粒子有稳定顺序，从而让同一时刻的帧可复现。但偏置量在镜头之间累加，于是「第 3 个镜头拍到的 30 s」和「单独跑一次只拍 30 s」得到的粒子排序不同；用 `-Clip`/`-Live` 分批补拍时，同一时刻的帧与原批次的帧不能逐像素对比。这正是这套工具宣称的「Frames are reproducible」（`capture-screens.ps1:14`）被削弱的地方。
- **置信度**：中（累加是确定的；是否真的翻到不同的排序档位取决于实际偏置量级与渲染器数量，需要真跑对比才能确认可见差异）
- **建议**：把偏置改成赋值而不是累加（`renderer.sortingFudge = 基线偏移 + 计算值`），或第一次写入时记下原值、在 `StopMotionClock` 里还原。
- **需实测**：是——同一时刻分别在一轮的第 1 个和最后一个 live 镜头里拍，比较两张 PNG 的哈希

---

### [P3] `verify-structure.ps1` 新增的行锚点白名单不校验行号是否存在

- **位置**：`Tools/verify-structure.ps1:113`
- **证据**：
  ```powershell
  elseif ($parts.Count -eq 2 -and $parts[1] -and $target.EndsWith('.md', [StringComparison]::OrdinalIgnoreCase)) {
      $id = [uri]::UnescapeDataString($parts[1])
      if ($id -notmatch '^L[1-9][0-9]*(?:-L[1-9][0-9]*)?$' -and !(Get-HeadingAnchors $target).Contains($id)) {
          $issues.Add("${relative}:${lineNumber}: missing heading $destination")
      }
  }
  ```
- **触发**：文档里写 `[某段](other.md#L9000)`，而 `other.md` 只有 200 行。
- **影响**：只要锚点长得像 `L<数字>` 或 `L<数字>-L<数字>`，就跳过标题锚点校验，也不检查该文件是否存在这一行。CI 的文档门禁从「锚点必须存在」变成「长得像行号就行」，而这类链接正是这次新引入的引用方式（提交说明、审查文档里大量使用）。写错行号不会有人发现，点击后跳不到位置。
- **置信度**：高
- **建议**：在白名单分支里补一条：`[IO.File]::ReadAllLines($target).Length` ≥ 解析出的最大行号，否则照样报 issue。
- **需实测**：否

---

## 其余核过、未单列的项（与主视角有关，结论是「没问题」）

- **路径可移植性**：模块 H 新增/改写的工具全部是按「Windows 是唯一编辑器宿主」写的——`ArtSource/Tools/*.ps1` 头部明写 Windows PowerShell 5.1（`System.Drawing` 在 pwsh 7 上要另装），`Tools/lib/AndroidAdb.psm1` 的三个 SDK 候选都写死 `adb.exe`（找不到时回落到 `Get-Command adb`，在非 Windows 上只剩这条路），`capture-screens.ps1` 的 `-UnityExe` 默认 `C:\Program Files\...`。这是既定前提，不是缺陷。真正跑在 ubuntu CI 上的两个脚本是安全的：`verify-coding-standards.ps1` 的新规则用 `[IO.Path]::GetRelativePath($repoRoot, …).Replace('\','/')` 后比较 `Assets/…`，`run-tests-in-editor.ps1:205` 的 `$rootPattern` 把 `\\` 换成 `[\\/]` 的正则也正确。没发现大小写、空格或中文路径问题：输出目录都在仓库内（`TestResults/screenshots/<stamp>`、`Library/OpenSekaiShots`、`Library/OpenSekaiShots/sample-server`），后者由 Unity 忽略，`new-sample-workspace.ps1` 还按 260 字符上限把路径长度限到 90。
- **生成资产的提交约定**：`Tools/generated-assets.txt` 只登记会被 Unity/TMP 就地改写的 SDF 资产，ArtSource 的 PNG 属于源而不是生成物，两条链分得清；`FontAssetRebuilder.BakeLibraryGlyphs` 与 `BuildAssets` 都在 `GeneratedAssetSaveGuard.AllowSaves()` 内保存，符合 manifest 顶部注释里的约定；`CreateFontAsset` 把 `AssetDatabase.SaveAssets()`（会顺手保存别的字体的待生成字形）换成 `SaveAssetIfDirty(asset)` 是这次改动里做对了的一点。
- **幂等/可重入**：`run-tests-in-editor.ps1:166-193` 只认本轮写入的状态文件（`LastWriteTimeUtc < $startedAt` 就跳过），不会把上一轮结果当本轮；`import-audio-pack.ps1` 只在 `-Apply` 时写 `manifest.csv`，验证模式只读；`push-device-test-chart.ps1` 用 GUID 建 `/data/local/tmp` 暂存目录并在 `finally` 删掉；`new-sample-workspace.ps1` 在目标已存在时直接抛错。一个不足（不单列）：`ScreenshotDriver.BeginSequence`（`.Sequence.cs:93-97`）遇到同名目录会追加 `-2`/`-3`，同一 outDir 重跑会累积旧序列目录，导出脚本不消费序列所以无害。
- **`--UpdateGeneratedAssets`**：它按磁盘现状重写清单，等于「把漂移当新真值」。这是文档里写明的「有意重烘」入口，CLAUDE.md 有约束，不单列。

## 覆盖与未读

**完整读过**（逐行，含判断上下文）：
- `ArtSource/Tools/verify.ps1`、`render.ps1`、`load-renderer.ps1`、`Core/Render.cs`、`Core/Canvas.cs`、`Notes.cs` 相关行、`Hud.cs`（前 420 行 + 分发逻辑）、`data/hud-sizes.tsv` 全文；
- `Assets/Game/Editor/OpenSekai/Screenshots/`：`ShotRequest.cs`、`ScreenshotSession.cs`、`ScreenshotDriver.cs`（全文 1264 行）、`.Sequence.cs`、`.Sample.cs`、`.Shop.cs`、`.Clips.cs`、`.AchievementMedals.cs`、`PackEditorTimeline.cs`、`SampleLibrary.cs`、`SampleServer.cs`；
- `FontAssetRebuilder.cs`、`MaterialPackSampleCommands.cs`、`LitMotionEditorShutdown.cs`；
- `Tools/`：`capture-screens.ps1`、`screenshot-time-ranges.ps1`、`style-guide-frames.ps1`、`export-style-guide-images.ps1`、`verify-style-guide-source.ps1`、`verify-editor-scripts.ps1`、`tools/tests/*`、`run-tests-in-editor.ps1`、`lib/AndroidAdb.psm1`（全）、`connect-android-wifi.ps1`、`measure-android-fps.ps1`、`apply-atlas-art.ps1`、`new-sample-workspace.ps1` 的 diff、`verify-structure.ps1` 第 1-80/190-260 行与本次改动行。

**只读 diff、未回源码全文**：`ArtSource/Tools/{Backgrounds,Core/Type,Core/Shape,Core/Theme,Effects,ResultEffects}.cs`（绘图代码，非数据契约；只通过 `verify.ps1` 的常量与 `hud-sizes.tsv` 交叉核对过尺寸）、`ScreenshotDriver.{Profile,Dan,Achievements,More,Medals,Ranking}.cs`（只做了帧名与硬编码 id 的核对：`FCLVL-14`/`APLVL-14`/`PRISM-01`/`CODA-01`/`ENCORE-01`/`SET-06`/`B30-06` 与 `AchievementGoals.cs` 一致，`halo/wave/sparkle/orbit` 与 `ProfileAvatars.cs` 一致，`ShopSamples` 的 avatar/stage id 与 `ProfileAvatars`/`LiveStages` 一致）。

**没读**：`Tools/issues/issue_bot.py` 全文（只读了 `inspect_dan`/`dan_approved`/`reply` 与模块骨架，并与 `DanSpecialPlates.cs` 的行格式、`DanCopy.Fingerprint` 对过——格式一致；安全与批准时序部分上轮 `docs/plans/archive-review-2026-12-02/H-1.md`、`H-2.md`、`H-3.md` 已覆盖，本轮不重复）、`Tools/{import-audio-pack,read-android-logs,push-device-test-chart,fit-*,import-all-art,apply-paint-kit,audit-asset-provenance}.ps1` 只读了 diff、`MusicInfoPageBuilder.cs` 与 `LibrarySceneSetup.cs` 只读了 diff、`Assets/Tests/EditMode/Resources/ScreenshotSequenceTests.cs` 只确认它断言了三段 range/still 的 from/to/fps。

**剩余风险**：
1. `ArtSource/Tools` 的绘图代码（10 个 .cs，约 3,300 行）没有逐行审，它决定 218 张已提交 PNG 的内容；我只能确认「清单↔文件↔尺寸」自洽，不能确认画面是否符合设计。这部分风险由 `verify.ps1` 的像素断言承担，而它不在 CI 里（本报告第 1 条）。
2. `-StyleGuide` 的一次完整运行要 30 分钟以上，无法静态验证帧是否都能拍到；我只能证明「导出脚本要求的 81 个源帧名都由驱动代码构造得出」。
3. 已知仍未修、本轮不重复计分的项：截图会话在 `Guard` 之外抛异常时 `_active`/`KEY_RUNNING` 残留、脚本白等 `-TimeoutSec`（`ScreenshotDriver.cs:74-89` 的 `WaitForLibrary` 与 theme 校验都在 `Guard` 之外；`-Theme` 写错即命中）。这与 `REVIEW_GUIDE.md` 第 7 节列出的「截图会话 busy 残留」是同一根因，本次改动新增了 `-Theme` 这条触发路径但没有修。
