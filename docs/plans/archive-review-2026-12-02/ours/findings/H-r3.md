# 模块 H 审查报告 — 编辑器 / 截图驱动 / 工具脚本（独立审查员 H-R3）

审查区间 `c8a4891b..af6b4f73`，范围 `.review/scope/module-H.md`（92 文件，新增 10.0k 行；`Assets/Game/Editor` 含 `Screenshots`、`Tools/**`、`ArtSource/Tools/**`）。
**主视角：健壮性与性能** —— 批量截图/渲染的内存与句柄、临时文件与半成品清理、失败重试与部分成功、并发/重入、大图与序列导出的峰值、纹理/资源释放、PowerShell 的静默失败、CI 超时与日志可读性。
只做静态审查：未运行 Unity、未构建、未改仓库。位置一律为源码行号。

与同模块 H-R1 的关系：第 1、2 条与 H-R1 的第 1、2 条**同根因**（我独立确认，并补上确定的触发方式与放大点）；第 8 条是对 H-R1「`Interrupt()` 收尾不完整」的另一半（他报静态还原，我报磁盘残留）；其余 7 条为 H-R1 未列出的问题。

## 汇总

| 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- |
| P2 | `-Theme` 拼错/大小写不对就让整轮截图在逐镜头保护之外崩掉（同 H-R1 #1 根因，本条给确定触发） | `ScreenshotDriver.cs:75-89`；`UiThemes.cs:74`；`capture-screens.ps1:281` | 高 |
| P2 | `capture-screens.ps1` 超时/失败不结束自己启动的 Unity，且把失败与"编辑器正占着工程"混在一起（同 H-R1 #2，独立确认） | `capture-screens.ps1:342-359,371-375`；`:320-323` | 高 |
| P3 | `ShopShot` 设了 `ReadTheme/WriteTheme` 却不在 `finally` 复位，之后的 Play Mode 里商城换主题静默不落盘 | `ScreenshotDriver.Shop.cs:88-92,206-214`；`ShopScreen.cs:251-253,329` | 高 |
| P3 | `run-tests-in-editor.ps1` 把 `no_tests` 当非终态：空筛选会干等 12 分钟再报"超时并取消" | `Tools/run-tests-in-editor.ps1:185-196` | 中 |
| P3 | 打包编辑器桥接：任何一次瞬态 IO 异常都会断连且不写状态文件，对方永远等这一帧 | `Screenshots/PackEditorTimeline.cs:47-76,94-95` | 中 |
| P3 | `AwardClip`/`UnlockClip` 的 `finally` 里删临时目录没有 catch，清理失败会盖掉原始错误 | `ScreenshotDriver.Clips.cs:137,163` | 高 |
| P3 | `push-device-test-chart.ps1` 不检查设备端 `stat` 的 `Ok`，列目录失败被报成"文件不一致" | `Tools/push-device-test-chart.ps1:61-68` | 高 |
| P3 | 中断/异常路径漏清临时目录与预览包提取物（H-R1 报的是静态还原，这里补磁盘） | `ScreenshotDriver.Sequence.cs:203-214`；`ScreenshotDriver.cs:210-216,947` | 高 |
| P3 | 整轮 `-TimeoutSec` 不随帧数放大，预估只报帧数不报体积：4K 序列一份 ≈ 数 GB / 十几分钟 | `Tools/capture-screens.ps1:153,289-311` | 中 |
| P3 | `issue_bot.py`：机器人评论只读第一页 100 条；服务器给的 `title` 未经转义进 Markdown 与 step output | `Tools/issues/issue_bot.py:49-57,152-154,191,226` | 高 |

计数：P0 0 / P1 0 / P2 2 / P3 8。模块为纯编辑器与工具链代码，无玩家路径。

---

### [P2] `-Theme` 拼错/大小写不对就让整轮截图在逐镜头保护之外崩掉

- **位置**：
  - `Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.cs:75-89`（`Run()` 里 theme 分支整体不在任何 try 内，`:79` 主动抛 `InvalidOperationException`，`:84` 直接解引用 `HomeScreen.Current`）；
  - `Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.cs:146-152`（`_active`、`AudioListener.volume`、`Time.captureDeltaTime`、`SaveReport()`、`_onDone` 全部只在函数末尾执行）；
  - `Assets/Game/Runtime/OpenSekai.Core/Settings/UiThemes.cs:74`（`Find` 用 `StringComparison.Ordinal`，大小写敏感）；
  - `Tools/capture-screens.ps1:281`（`-Theme` 原样写进请求，脚本不做任何校验）。
- **证据**：
  ```csharp
  // ScreenshotDriver.cs:74-84 —— 第一个 yield 之后、任何 Guard 之前
  yield return WaitForLibrary();
  if (!string.IsNullOrEmpty(_request.theme))
  {
      if (Sekai.UiThemes.Find(_request.theme) == null)
          throw new InvalidOperationException("No theme is called " + _request.theme + ".");
      UiThemeCatalog.Pin(_request.theme);
      HomeScreen.Current.Rebuild();
  ```
  ```powershell
  # capture-screens.ps1:281 —— -Theme 是自由字符串
  if ($Theme) { $body.theme = $Theme }
  ```
  theme 合法值只出现在脚本注释里（`Tools/capture-screens.ps1:57` 的 `-Theme … sakura|mint|…|leaf`），拼写与大小写无人校验。
- **触发**：`powershell -File Tools/capture-screens.ps1 -StyleGuide -Theme Sakura`（首字母大写）或 `-Theme sakuraa`。`UiThemes.Find` 是 Ordinal 比较，首字母大写即返回 null，`:79` 抛出。
- **影响**：与 H-R1 第 1 条同一失败面 —— 协程异常终止，`report.json` 与 `status.json` 都不写，`AudioListener.volume` 停在 0（Play Mode 静音）、`Time.captureDeltaTime` 停在采集步长、`_active` 非空；`SessionState` 的 `KEY_REQUEST` 仍在，之后每次 `Start` 都抛 `A screenshot run is already in progress.`。CLI 侧要等满 `-TimeoutSec`（默认 900 s）才报一句"Timed out"。区别在于：H-R1 举的触发条件是"Library 初始化慢/被阻塞"，属于环境问题；本条的触发条件是**一个文档化的命令行开关打错一个字母**，属于日常误操作，概率高得多。
- **置信度**：高（三处代码都读过：Ordinal 比较、无校验的写请求、无 try 的 theme 分支）。
- **建议**：`capture-screens.ps1` 用 `Sekai.UiThemes` 的名单做 `ValidateSet`/白名单校验（脚本对 `-Clip` 已有同类校验：`capture-screens.ps1:301` 对未知 clip 名直接 throw）；驱动侧把 theme 校验挪到 `Run()` 的 try 内，或至少先 `Directory.CreateDirectory(outDir)` + 在 catch 里 `SaveReport()`。根因修法同 H-R1 第 1 条：给整个 `Run()` 包 try/catch 并在 catch 里走 `Fail`+`_onDone`。
- **需实测**：是。在示例工作区跑一次 `-Theme Sakura`，确认是不是 15 分钟后才报超时、且编辑器仍停在 Play Mode 静音。

---

### [P2] `capture-screens.ps1` 超时/失败不结束自己启动的 Unity，且把失败与"编辑器正占着工程"混在一起

- **位置**：`Tools/capture-screens.ps1:342-347`（`Start-Process`）、`:350-359`（轮询与 `throw`）、`:371-375`（收尾 `exit 1`）；对照 `:320-323`（下一次运行开头的 Win32_Process 探测）。
- **证据**：
  ```powershell
  $process = Start-Process -FilePath $UnityExe -PassThru -ArgumentList @( ... )   # :342
  ...
  if (((Get-Date) - $started).TotalSeconds -gt $TimeoutSec) {
      throw "Timed out after $TimeoutSec s. The editor may still be exporting. ..."   # :357
  }
  if ($process) { $process.WaitForExit(60000) | Out-Null }                            # :359，超时路径到不了这里
  ```
- **触发**：任何一次超时（4K 序列、`-StyleGuide` 全量、或上一条的 busy 残留）；`throw` 之后脚本立即结束，没有 `finally`。
- **影响**：脚本以非零码退出，但它启动的 Unity 继续在前台跑、继续往 `TestResults/screenshots/<stamp>` 写帧（同一输出目录可能与下一次运行交错）。下一次运行会在 `:320-323` 撞上 `'Unity has this project open but the Unity CLI cannot reach it … Close it, or wait until it is ready.'` —— 这条消息把"上一轮留下的孤儿进程"描述成"你自己开着编辑器"，是最难自查的一类提示。只能手工结束进程。
- **置信度**：高（`Start-Process` 之后没有 try/finally，`throw` 直接越过 `WaitForExit`/`exit`）。
- **建议**：把 `:350-359` 的等待包进 `try/finally`，`finally` 里若 `$process -and -not $process.HasExited` 则先尝试正常收尾（写一个 `-quit` 请求或 `Stop-Process -Id`），并在失败信息里注明"已结束本轮编辑器；未结束请手动关闭"。
- **需实测**：否（读代码即可确认）。与 H-R1 第 2 条重复，此处独立确认其成立。

---

### [P3] `ShopShot` 设了 `ReadTheme/WriteTheme` 却不在 `finally` 复位，之后的 Play Mode 里商城换主题静默不落盘

- **位置**：`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.Shop.cs:88-92`（安装钩子）、`:206-214`（`finally` 只复位了 `Catalog`/`ReadStage`/`WriteStage`）；`Assets/Game/Runtime/OpenSekai/App/UI/Shop/ShopScreen.cs:251-253,329`（钩子语义：`(WriteTheme ?? SaveTheme)(next)`）。
- **证据**：
  ```csharp
  // Shop.cs:90-92 —— 把主题读写接到局部变量
  string theme = UiThemeCatalog.CurrentId;
  screen.ReadTheme = () => theme;
  screen.WriteTheme = id => theme = id;
  ...
  // Shop.cs:206-214 —— finally 里漏了这两行
  screen.Catalog = null;
  screen.ReadStage = null;
  screen.WriteStage = null;
  // 没有 screen.ReadTheme = null; screen.WriteTheme = null;
  ```
- **触发**：用 `capture-screens.ps1` 驱动**已经开着的编辑器**（`:327-337` 那条路径，`KEY_STARTED_PLAY=false`，跑完不会退出 Play Mode），随后在同一个 Play Mode 会话里进商城买/换主题。
- **影响**：`SaveTheme`（`ShopScreen.cs:329`）永远不被调用，改动只写进驱动方法里那个已经被遗弃的闭包局部变量；重新 `Reload()` 时 `ThemeInUse` 又读回示例主题。表现是"商城换主题没反应"，而没有任何日志。若改成两次截图连跑（同一 Play Mode），第二次的商城也会带着上一轮的主题初值。仅影响编辑器内的人工复核，不涉及玩家包。
- **置信度**：高（钩子是普通 `{ get; set; }`，`finally` 里确实只有三个复位）。
- **建议**：在 `finally` 里补 `screen.ReadTheme = null; screen.WriteTheme = null;`；更好的做法是把"临时钩子"集中成一个 `using` 作用域，别靠手写复位清单（`ProfileStore`、`UsePracticeStores`、`Catalog`、四个 `Read*/Write*` 已经是 7 个需要配对的位置）。
- **需实测**：是。驱动开着编辑器的截图（含 `-ShopPage`），跑完不重启编辑器，手动进商城换主题，看 `settings.json` 是否变化。

---

### [P3] `run-tests-in-editor.ps1` 把 `no_tests` 当非终态：空筛选会干等 12 分钟再报"超时并取消"

- **位置**：`Tools/run-tests-in-editor.ps1:185-196`（状态文件判定，`:196` 的"超时并取消"）、`:139`（`--timeout`）、`:58`（`$TimeoutSec` 默认 600）；对照 `:215-240`（`Write-RunReport` 已经会处理 `summary.total == 0`，`:236` 打印"no tests matched"）。
- **证据**：
  ```powershell
  if ($status.status -eq 'completed') { return ... }                      # :187
  if ($status.status -notin @('running', 'no_tests')) { throw ... }       # :190  no_tests 被当作"还要等"
  ...
  $null = & unity command test cancel @GlobalArgs 2>$null                 # :195
  throw "The $modeName run did not finish within $($TimeoutSec + 120) s and was cancelled."
  ```
- **触发**：`-Filter` 拼错（`-Filter PressOwershipTests`）、`-FilterType` 选错（把类名当 category）、或过滤后 0 个用例。Unity 侧以"没有用例"结束，状态文件里 `status` 不是 `completed`。
- **影响**：脚本不会立刻报"没有匹配的用例"，而是等到 `TimeoutSec+120`（默认 720 s）后主动 `test cancel` 并抛"did not finish … and was cancelled"——把"筛选写错了"呈现成"测试跑不完"，这是 CI/本地排查里最耗时的一类误导（每次 12 分钟）。上面 `Write-RunReport` 里那句 `no tests matched; check -Filter and -FilterType` 因此永远走不到。
- **置信度**：中。缺的信息：`unity` CLI 写出的状态词表不在仓库内（`no_tests` 在仓库里只出现在这一行），我无法确认它是终态还是瞬时态。若它只是"已启动、尚未发现用例"的瞬时态，本条降为无问题。
- **建议**：把 `no_tests` 当终态处理——跳出轮询、去读状态文件里的 counts 并走 `Write-RunReport` 的 0 用例分支（退出码 1，消息"没有匹配的用例"）；同时把 `test status` 里的原始 `status` 词打进日志，便于下次核对词表。
- **需实测**：是。`-Filter 不存在的名字` 跑一次，看它是 12 分钟后报超时，还是立刻报无用例。

---

### [P3] 打包编辑器桥接：任何一次瞬态 IO 异常都会断连且不写状态文件，对方永远等这一帧

- **位置**：`Assets/Game/Editor/OpenSekai/Screenshots/PackEditorTimeline.cs:47-76`（`Poll`）、`:64`（`File.Delete(ready)`）、`:70-75`（异常处理）、`:92-96`（只有 `Start` 内异常才写 `request.status.json`）。
- **证据**：
  ```csharp
  foreach (string ready in Directory.EnumerateFiles(dir, "shot-*.ready"))
  {
      ...
      File.Delete(ready);          // 打包编辑器若还开着这个文件 → IOException
      Start(dir, id);
      return;
  }
  ...
  catch (Exception error)
  {
      Disconnect();                // 擦掉 SessionState 目录键 + 删 marker
      Debug.LogWarning("[Screenshots] Pack editor disconnected: " + error.Message);
  }
  ```
- **触发**：外部打包编辑器在 `.ready` 落盘后短暂持有该文件（写入未 flush、杀毒/索引占用），或某个 `atlas-session-*` 目录在两行 `EnumerateDirectories`/`EnumerateFiles` 之间被对方删掉（`catch (DirectoryNotFoundException)` 在 `:70` 只处理"根目录消失"这一种）。
- **影响**：一次瞬态异常就把整条会话断开（`SessionState` 键被擦、marker 被删），而且**不写任何状态文件**：外部编辑器等的那一帧永远没有 `request.status.json`，只会看到"连接消失"。要恢复必须人工点 `OpenSekai/Screenshots/Connect Pack Editor`。
- **置信度**：中（异常到 `Disconnect()` 的路径清楚；是否真会出现瞬态占用取决于外部编辑器实现，不在本仓库内）。
- **建议**：把 `File.Delete`/枚举的瞬时失败与"目录确实没了"区分开——前者记 warning 并下个 tick 重试（同一 id 重试 2~3 次），后者才 `Disconnect()`；在 `Disconnect()` 之前，若手上有正在等的 `id`，补写一条 `{"status":"failed","message":…}`。
- **需实测**：是。抓一个 `.ready` 文件占住几秒，看桥接是否直接断连。

---

### [P3] `AwardClip`/`UnlockClip` 的 `finally` 里删临时目录没有 catch，清理失败会盖掉原始错误

- **位置**：`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.Clips.cs:137`（dan-award）、`:163`（achievement-unlock）；对照同目录其它 driver 的写法，如 `ScreenshotDriver.Profile.cs:116-123`、`ScreenshotDriver.Shop.cs:218-225`。
- **证据**：
  ```csharp
  finally
  {
      ceremony?.Dispose();
      page?.Dispose();
      Object.Destroy(host);
      if (Directory.Exists(temp)) Directory.Delete(temp, true);   // 无 try/catch
  }
  ```
  ```csharp
  // 同目录其它 driver 的标准写法（Profile.cs:116-123）
  try { Directory.Delete(root, true); }
  catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Log("could not delete " + root + ": " + e.Message); }
  ```
- **触发**：`%TEMP%/OpenSekaiShots-Dan-*` 或 `-Achievement-*` 里有文件被别的进程短暂占用（这两处会写出 `DanSamples`/`AchievementSamples` 的 profile 与音频），或路径长度/权限问题。
- **影响**：`finally` 抛出的 `IOException` 会替换掉原本的异常——`Guard`（`ScreenshotDriver.cs:186-193`）看到的是"目录删不掉"，`Debug.LogException` 与 `report.json` 的 `note` 都记这一句，真正的失败原因（例如某个 `WaitUntil` 超时、`FC-01 could not be unlocked`）丢失；本镜头已经拍好的序列帧也不会进入 `SequenceReport`（`EndSequence` 走的是 error 分支，`frames/M` 信息还在，但原因是错的）。两处的临时目录同时残留。
- **置信度**：高（两处 `finally` 里都直接调用 `Directory.Delete`）。
- **建议**：与其它 driver 统一——`try/catch` 包住删除并 `Log`，绝不从 `finally` 里抛；顺手抽成一个 `static void TryDelete(string root)` 供全部 driver 使用。
- **需实测**：否。

---

### [P3] `push-device-test-chart.ps1` 不检查设备端 `stat` 的 `Ok`，列目录失败被报成"文件不一致"

- **位置**：`Tools/push-device-test-chart.ps1:61-68`；对照同脚本 `:39-42`（`mkdir` 检查了 `$mkdir.Ok`）、`:47-50`（`push`）、`:52-55`（`cp`）。
- **证据**：
  ```powershell
  $listing = Invoke-Adb ($target + @('shell', "stat -c '%s %n' '$destination'/*"))
  $remoteSizes = @{}
  foreach ($line in ($listing.Output -split '\r?\n')) { ... }        # 不看 $listing.Ok
  $mismatched = @($files | Where-Object { $remoteSizes[$_.Name] -ne $_.Length })
  if ($mismatched.Count) { throw "Files on the device do not match the fixture: $($mismatched.Name -join ', ')" }
  ```
- **触发**：`stat` 超时（`Invoke-Adb` 默认 15 s，Wi-Fi 下大文件刚 `cp` 完可能更慢）、`adb shell` 非零退出、设备上 `stat -c` 不受支持（部分 toybox 版本），或路径通配未展开。
- **影响**：任何一次 `stat` 失败都会让 `$remoteSizes` 为空，于是**全部** fixture 文件被判为不一致并抛出"Files on the device do not match the fixture"，而真实原因（超时/stat 不支持）连同 `$listing.ErrorText` 一起被丢掉。开发者会去排查推送，实际是校验那一步失败。
- **置信度**：高。
- **建议**：先 `if (-not $listing.Ok) { throw "Could not list $destination. $($listing.ErrorText)" }`；再把"设备上有 N 个文件、本次推了 M 个"打进成功日志，方便区分"没推到"和"没列出来"。
- **需实测**：否。

---

### [P3] 中断/异常路径漏清临时目录与预览包提取物

- **位置**：`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.Sequence.cs:203-214`（`Interrupt`）；`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.cs:210-216`（只有 `Guard` 正常跑到尾部才清 `_previewStoreRoot`）、`:947`（预览包提取到 `temporaryCachePath/OpenSekaiPreview/<guid>`）；各 driver 的 `%TEMP%/OpenSekaiShots-*`（如 `Profile.cs:36`、`Shop.cs:47`、`Dan.cs:35`）。
- **证据**：
  ```csharp
  internal static void Interrupt()          // Sequence.cs:203
  {
      if (_active == null) return;
      ...
      StopMotionClock();
      Time.captureDeltaTime = driver._previousDelta;
      AudioListener.volume = driver._previousVolume;
      driver.RestoreLiveSettings();
      driver.SaveReport();
      // 没有 driver._previewStoreRoot 的删除，也没有各 driver 的 root 目录（它们只在自己的 finally 里删）
  }
  ```
- **触发**：跑到一半手动停止 Play Mode / 脚本重编译打断 Play Mode（`ScreenshotSession.cs:47-56` 会走 `Finish` 但没有清理钩子）；此时协程的 `finally` 不会执行。
- **影响**：每中断一次留下 `%TEMP%/OpenSekaiShots-{Profile,Shop,Dan,Achievements,Medals,Ranking,Clips}-<guid>/`（含示例 profile、音频、备份）与 `temporaryCachePath/OpenSekaiPreview/<guid>/`（整个解包后的资源包）；`-StyleGuide` 的 `-editorPreview` 路径同理。长期跑宣传录制的机器上这些会一直堆着，而 `Temp` 与 `temporaryCachePath` 都不在仓库的清理脚本覆盖范围内。H-R1 第 3 条报的是同一个方法漏还原静态；这里报的是它漏清磁盘。
- **置信度**：高（`Interrupt` 里没有删除动作，各 driver 的删除只在 `finally`）。
- **建议**：在 `ScreenshotDriver` 里维护一个 `List<string> _tempRoots`，各 driver 建目录时登记、`finally` 里删并注销；`Interrupt` 里遍历 `_tempRoots` 与 `_previewStoreRoot` 做一次 best-effort 清理（`try/catch` + `Log`）。另外在启动时清一次超出一天的同前缀目录，兜住崩溃场景。
- **需实测**：否。

---

### [P3] 整轮 `-TimeoutSec` 不随帧数放大，预估只报帧数不报体积：4K 序列一份 ≈ 数 GB / 十几分钟

- **位置**：`Tools/capture-screens.ps1:153`（`[int]$TimeoutSec = 900`）、`:289-311`（只累加 `$estimate` 帧数）、`:357`（整轮共用同一个超时）；`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.Sequence.cs:185-186`（每帧 `EncodeToPNG` 后落盘）。
- **证据**：
  ```powershell
  # :304-311 —— 只统计帧数
  $frames = [Math]::Round(([double]$end - $start) * $rate, [Math]::AwayFromZero)
  $estimate += $frames * $count
  ...
  if ($estimate) { Write-Host "[shots] expecting $estimate sequence frames" }
  ```
  脚本自己的帮助示例就是 4K：`capture-screens.ps1:21` 的 `-Clip tier-upgrade,dan-award,achievement-unlock -Width 3840 -Height 2160 -Fps 60 -TimeoutSec 3600`。
- **触发**：照文档跑一次 4K `-Clip tier-upgrade`：`tier-upgrade` 会展开成 7 个徽章等级（`ScreenshotDriver.Clips.cs:20` 的 `count`），每个 `-0.5..1.5` 共 2 s × 60 fps = 120 帧，合计 840 帧 3840×2160 PNG。
- **影响**：一份这样的序列 ≈ 数 GB 磁盘、十几分钟渲染；脚本只打印"expecting 840 sequence frames"，不提示体积或预计时长，默认 `-TimeoutSec 900` 又按**整轮**计算（一个 `-StyleGuide` 就有十几条 kind），很容易在导出中途超时——随后踩上前面的 P2（脚本退出、编辑器继续写、输出目录与下一次运行交错）。磁盘写满时 `WriteSequenceFrame` 抛 `IOException`，留下一个 `.part` 半成品帧（`Sequence.cs:185` 之后 `File.Move` 未执行），`SequenceReport` 记 `N/M frames written`。
- **置信度**：中（帧数与体积量级是算出来的，实际 PNG 大小依赖画面；超时是按代码推的）。
- **建议**：`$estimate` 顺带按 `宽×高×4×帧数` 打印一个 GB 量级与"按 4K/帧约 1 s 渲染"估的分钟数，并在 `-TimeoutSec` 未显式给出时按预计帧数自动抬高（例如 `max(900, 帧数 × 2)`）；`WriteSequenceFrame` 失败时删掉自己的 `path + ".part"`。
- **需实测**：否。

---

### [P3] `issue_bot.py`：机器人评论只读第一页 100 条；服务器给的 `title` 未经转义进 Markdown 与 step output

- **位置**：`Tools/issues/issue_bot.py:49-57`（`reply`）、`:152-154`（`one_line`）、`:191`（把 `title` 拼进回复）、`:226`（`output(title=…)`）。
- **证据**：
  ```python
  comments = github("GET", f"/repos/{REPO}/issues/{number}/comments?per_page=100") or []   # 只取第一页
  mine = [c for c in comments if c.get("body", "").startswith(MARKER)]
  if mine: ... PATCH 最后一条
  else:    ... POST 新评论                                                     # 100 条之后必然新增
  ...
  def one_line(text):
      return re.sub(r"[\x00-\x1f\x7f]+", " ", str(text or "")).strip()[:80]     # 只去控制字符
  title = one_line(item.get("title")) or name
  lines = [f"**{title}**（作者：{item.get('author') or '未知'}）", "", ...]        # 直接进 Markdown
  ```
- **触发**：（a）一个热门申请 issue 讨论超过 100 条后，机器人每次 `check` 都找不到自己那条（它不在第一页），于是**每跑一次加一条新评论**，原来"一个 issue 一条机器人评论"的设计失效；（b）申请里贴的是别人控制的服务器链接，该服务器返回 `title` 为 `` `x` ``、`**s**`、`@maintainer` 或 `[点我](https://…)` 之类的文本。
- **影响**：（a）评论刷屏，夹带过期结论；（b）服务器控制的字符串原样进入 bot 评论的 Markdown 与被 workflow 消费的 step output（`title=$title`），可以伪造强调/链接、触发 `@` 通知；若 workflow 把它用作提交信息或 PR 标题，还会进仓库历史。`one_line` 的 docstring 声称"safe for a commit message, a step output and Markdown"，但实际只做了截断和控制字符清理。
- **置信度**：高（代码里既没有分页也没有转义）；workflow 侧如何消费 `title` 不在本模块文件内，未核实。
- **建议**：`reply` 用 `Link` 头翻页直到找到 marker（或用 issue 的 timeline/search）；`one_line` 再套一层 Markdown 转义（反引号、`*_[]()<>`）并打断 `@`；step output 用 `key<<EOF` 多行写法或 base64。
- **需实测**：否。

---

## 覆盖与未读

**逐行读过的文件（生产代码）**
- `Assets/Game/Editor/OpenSekai/Screenshots/`：`ScreenshotDriver.cs`（全文）、`ScreenshotDriver.Sequence.cs`（全文）、`ScreenshotDriver.Clips.cs`、`ScreenshotDriver.Sample.cs`、`ScreenshotDriver.Profile.cs`、`ScreenshotDriver.Shop.cs`、`ShotRequest.cs`、`ScreenshotSession.cs`（全文）、`PackEditorTimeline.cs`（全文）、`SampleServer.cs`（全文）、`SampleLibrary.cs`（前 200 行）、`GameViewResolution.cs`（未改，仅参照）。
- `Tools/`：`capture-screens.ps1`（全文）、`run-tests-in-editor.ps1`（全文）、`lib/AndroidAdb.psm1`（全文）、`measure-android-fps.ps1`（全文）、`read-android-logs.ps1`（关键段）、`push-device-test-chart.ps1`（全文）、`import-audio-pack.ps1`（全文）、`new-sample-workspace.ps1`、`screenshot-time-ranges.ps1`、`style-guide-frames.ps1`、`export-style-guide-images.ps1`、`verify-editor-scripts.ps1`、`verify-style-guide-source.ps1`、`verify-android-adb-parsing.ps1`、`apply-atlas-art.ps1`、`apply-paint-kit.ps1`、`audit-asset-provenance.ps1`、`fit-countdown-sprite-meshes.ps1`、`issues/issue_bot.py`。
- `Assets/Game/Editor/`：`FontAssetRebuilder.cs`（新增菜单）、`LitMotionEditorShutdown.cs`、`MaterialPackSampleCommands.cs`、`BrandLayerImporter.cs`、`LibrarySceneSetup.cs`、`MusicInfoPageBuilder.cs`（改动段）、`OpenSekaiAssetBundleBuildPipeline.cs`。
- `ArtSource/Tools/`：`Core/Canvas.cs`（全文）、`Core/Render.cs`（全文）、`Core/Type.cs`（关键段）、`Backgrounds.cs`、`Hud.cs`（资源表与生成入口）、`Effects.cs`/`Notes.cs`/`ResultEffects.cs`（Asset 清单）、`verify.ps1`（前半）、`render.ps1`、`load-renderer.ps1`。

**略读/只按 grep 抽查**
- `ScreenshotDriver.{Dan,Achievements,AchievementMedals,Medals,More,Ranking,PackEditorTimeline}.cs`：只读了临时目录的 try/finally 结构、静态钩子的赋值与复位、`Capture` 调用点，没有逐帧核对每个 UI 调用是否与页面状态机一致（那属于 H-R1 的主视角）。
- `ArtSource/Tools/{Effects,Notes,ResultEffects}.cs` 的绘制实现、`Core/Shape.cs`、`Core/Theme.cs`：只看了尺寸/scale/资源生命周期，没有审美学与几何正确性。
- `Tools/{apply-*,audit-*,verify-structure,verify-coding-standards,verify-resource-paths,verify-hud-art,...}` 中未改动的部分。
- `Assets/Tests/EditMode/Resources/ScreenshotSequenceTests.cs`：只确认它断言的是 JSON 契约与帧数，没有跑。

**读了并判定为"无问题"的点（供交叉核对）**
- 纹理与流生命周期：`CaptureFrame`/`WriteSequenceFrame`/`DrawSequence` 每条路径都有 `Object.Destroy(texture)` 或 `using`（`ScreenshotDriver.cs:1207`、`Sequence.cs:189`、`:153`）；`style-guide-frames.ps1` 的 `FileStream`、`export-style-guide-images.ps1` 的 `Image/Graphics/Bitmap` 都在 `finally` 里释放。我没有找到可复现的句柄/纹理泄漏。
- 内存峰值：最大单帧是 4K 的 `Texture2D`（约 33 MB）+ alpha 路径的两个 `Color32[]`，逐帧释放；序列没有"整段缓存到内存"的设计。`Canvas.Save` 的 `float[]` 峰值出现在 `Hud` 的 840×840×scale4（约 180 MB）与 `notes.png`（约 119 MB），一次只画一个资产，属可接受的离线制图开销，不构成性能悬崖。
- `_reports`、`_stack`、`_seededParticles`、`UiThemeCatalog._looks` 都有界或被清空。
- `Interrupt` 与 `Run` 的 `_active`/`Time.captureDeltaTime`/`AudioListener.volume` 还原，除第 1 条描述的"抛异常"路径外是配对的。
- `measure-android-fps.ps1` 改成 `Sort-Object` 后仍是 `[double]`（`:39`），不会退化成字符串排序；`AndroidAdb.psm1` 的 `Invoke-Adb` 在超时后先 Kill 再读流，没有 stdout/stderr 死锁。
- `OpenSekaiAssetBundleBuildPipeline.cs` 删掉的三个 bundle 名（`live/sound/live_se/default`、`live/tap_se/custom01/02`）在运行时代码里已无引用，`LiveConfig.cs:90-91` 用的是新名字，`import-audio-pack.ps1` 的映射一致——不是回归。

**剩余风险（我没能排除的）**
1. `no_tests` 是否是 `unity` CLI 的终态无法从仓库确认（第 4 条因此标中置信度）。若它是终态，这条会在每次筛选写错时吃掉 12 分钟。
2. 截图驱动与各页面状态机的逐帧时序（谁先 `yield return null`、动画时长是否够）只在少数路径上抽看过，属 H-R1 的主视角，可能仍有"等待条件恒真导致画面未就绪"的问题。
3. `ArtSource/Tools/verify.ps1` 的 373 行校验逻辑只读了前半段（图像统计与网格反算），后半段的阈值表没有逐项核对；它属离线美术门禁，不影响发布路径。
4. `Tools/issues/issue_bot.py` 的 workflow 消费方（`.github/workflows/issue-requests.yml`）不在本模块范围，`title` 到底被写进提交信息还是仅 step output，未核实。
