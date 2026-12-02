# 模块 H 审查报告 — 编辑器 / 截图驱动 / 工具脚本（独立审查员 H-R1）

审查区间 `c8a4891b..af6b4f73`，范围见 `.review/scope/module-H.md`（92 文件，新增 10.0k 行）。
主视角：截图会话状态机、编辑器脚本的域重载与资源释放、菜单/构建步骤的失败回滚、PowerShell 的路径引号/破坏性操作/adb/退出码。
**只做静态审查**，未运行 Unity、未构建、未改仓库。所有位置均为源码行号。

## 汇总

| 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- |
| P2 | 截图驱动只在逐镜头内部兜异常，收尾段抛异常时报告缺失且会话永久 busy | `ScreenshotDriver.cs:69-89,143,146-152,209`；`ScreenshotSession.cs:60` | 高 |
| P2 | `capture-screens.ps1` 超时/异常后不结束自己启动的 Unity，请求与状态文件也不清理 | `capture-screens.ps1:325-359` | 高 |
| P3 | `ScreenshotDriver.Interrupt()` 收尾不完整：序列静态未还原，`SaveReport()` 可能抛异常打断退出回调 | `ScreenshotDriver.Sequence.cs:203-215`；`ScreenshotDriver.cs:169` | 高 |
| P3 | 非序列截图写盘不原子，与序列帧的 `.part`+`Move` 不一致 | `ScreenshotDriver.cs:1182-1185` | 高 |
| P3 | `push-device-test-chart.ps1` 不清理设备上的旧 fixture 文件，且 `chmod -R 777` 作用于整个 `CustomMusicScores` | `push-device-test-chart.ps1:33,52,74` | 高 |
| P3 | `import-audio-pack.ps1 -AllowRemove` 实际不删除已移除的 cue 文件 | `import-audio-pack.ps1:89-95,117-126` | 高 |
| P3 | `SampleLibrary.WritePackages` 只覆盖不清理，"故意缺音频/缺封面"的场景在名单变化后失效 | `SampleLibrary.cs:143-183` | 中 |
| P3 | `read-android-logs.ps1` 采集失败路径先 Dispose 流再 Kill 进程，会丢掉尾部日志 | `read-android-logs.ps1:87-118` | 中 |
| P3 | `issue_bot.py` 对 issue 中给出的任意主机发请求（无 allowlist、跟随重定向） | `Tools/issues/issue_bot.py:96-137` | 中 |
| P3 | `verify-editor-scripts.ps1` 只覆盖 `OpenSekai.*.asmdef` 程序集，`-Repair` 对已删除源文件无效 | `verify-editor-scripts.ps1:10,54-58,72-74` | 中 |
| P3 | 唯一的"命令行 → 请求 JSON"契约测试用 `powershell.exe` 子进程且无超时 | `ScreenshotSequenceTests.cs:13-26` | 高 |

计数：P0 0 / P1 0 / P2 2 / P3 9。

---

### [P2] 截图驱动只在逐镜头内部兜异常，收尾段抛异常时报告缺失且会话永久 busy

- **位置**：
  - `Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.cs:69`（`Directory.CreateDirectory`）、`:74`（首个 `WaitForLibrary()`）、`:75-89`（theme 分支）都不在任何 try 内；
  - `Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.cs:143`（`yield return Guard(...)`）外层无 try；
  - `Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.cs:209`（`yield return LeaveLive()` 在 Guard 的 while 之后、try 之外）；
  - `Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.cs:146-152`（`_onDone` 只在走到末尾时调用）；
  - `Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotSession.cs:60`（`IsBusy`）、`:316-322`（`Tick` 只 `QueuePlayerLoopUpdate`，没有任何看门狗）。
- **证据**：
  ```csharp
  // ScreenshotDriver.cs:143 —— 每镜头之外没有保护
  yield return Guard(WithSequence(shot, body), shot);

  // ScreenshotDriver.cs:207-209 —— 异常发生在 try/while 之外
  }
  yield return LeaveLive();          // 内部再走一次 WaitForLibrary()，会 TimeoutException

  // ScreenshotDriver.cs:146-152 —— 只有走完全部 yield 才会执行
  _active = null;
  ...
  _onDone?.Invoke(report);
  ```
  `WaitUntil` 的超时是 120 s（`ScreenshotDriver.cs:38` `REAL_TIMEOUT`，`:1157-1163` 抛出）。
- **触发**：Library 场景初始化失败/被阻塞（`PlayService.Instance.IsStarting` 长时间为真、`LibraryScreen.IsReady` 不成立），或某个 live 镜头结束后 `LeaveLive()` 里的 `WaitForLibrary()` 超时；也可由 `Directory.CreateDirectory`/`SaveReport()` 的 IO 异常触发。Unity 对 `StartCoroutine` 的协程只记录异常并终止协程。
- **影响**：`report.json` 不写、`status.json` 也不写；`Tools/capture-screens.ps1` 一直空转到 `-TimeoutSec`（默认 900 s）才报"Timed out"。编辑器停在 Play Mode；由于 `SessionState` 里的 `KEY_REQUEST` 仍在，之后每次 `Start` 都抛 `A screenshot run is already in progress.`，出图/录制流程只能靠手动退出 Play Mode 恢复。`ScreenshotSession` 里的两处自救（`:39-58` 域重载后、`:116-124` Play Mode 被拒）都只在"已经离开 Play Mode"时才跑，覆盖不到本路径。
- **置信度**：高（协程无 try/finally，`_onDone` 是唯一收尾入口）。
- **建议**：把 `Run()` 整个函数体包一层 try/catch，catch 里 `Fail()` + `Finish`/`_onDone`；或让 `ScreenshotSession.Tick` 在 `IsBusy && !ScreenshotDriver.Alive` 时判失败并 `Cleanup()`。
- **需实测**：是。在 Library 页初始化被人为拖延（或临时让 `WaitForLibrary` 必然超时）时跑一次 `-Library`，确认 120 s 后是否留下 busy 残留。

---

### [P2] `capture-screens.ps1` 超时/异常后不结束自己启动的 Unity，请求与状态文件也不清理

- **位置**：`Tools/capture-screens.ps1:325-347`（记录 `$started`、`Start-Process`）、`:349-358`（轮询与 `throw`）。
- **证据**：
  ```powershell
  $process = Start-Process -FilePath $UnityExe -PassThru -ArgumentList @(...)   # :342
  ...
  if (((Get-Date) - $started).TotalSeconds -gt $TimeoutSec) { throw "Timed out after $TimeoutSec s. ..." }   # :357
  ```
- **触发**：任何一次超时（长序列 `-Clip ... -TimeoutSec` 不够、编辑器卡在导入、上一个问题里的 busy 残留）。
- **影响**：脚本以非零码退出，但它启动的 Unity 仍在前台跑、仍在 `TestResults/screenshots/<stamp>` 里继续写帧，下一次运行会和它争 GPU 与输出目录；`Library/OpenSekaiShots/` 下的 `request-*.json`、`start-*.cs`、`*.status.json` 永不清理（编辑器关闭驱动的那条路径同样会留下）。脱离脚本的 `-executeMethod` 运行时 `quitWhenDone` 才会自己退出。
- **置信度**：高。
- **建议**：`throw` 前对 `$process`（若非空且未退出）`Stop-Process`，并在 `finally` 里删除本次的 `request/start/status` 三个文件。
- **需实测**：否（读代码即可确认）。

---

### [P3] `ScreenshotDriver.Interrupt()` 收尾不完整：序列静态未还原，`SaveReport()` 可能抛异常打断退出回调

- **位置**：`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.Sequence.cs:203-215`；`ScreenshotDriver.cs:169`（`SaveReport` 的 `File.WriteAllText`）；`ScreenshotDriver.Sequence.cs:66-86`（`WithSequence` 才是这些静态的还原点）。
- **证据**：
  ```csharp
  internal static void Interrupt()
  {
      if (_active == null) return;
      ...
      StopMotionClock();
      Time.captureDeltaTime = driver._previousDelta;
      AudioListener.volume = driver._previousVolume;
      driver.RestoreLiveSettings();
      driver.SaveReport();          // outDir 不存在时抛 DirectoryNotFoundException
  }
  ```
  `WithSequence` 里还原的 `HomeMotion.CaptureScheduler`、`MedalClock.Held`、`BaseLiveController.CaptureIntroClock`（`:81-84`）在 `Interrupt` 里一个都没还原。
- **触发**：`-Clip`/任意 `from..to` 序列跑到一半时手动停止 Play Mode（文档里"导出中断"的常规操作）；或在 `Run()` 的 `Directory.CreateDirectory(_request.outDir)`（`:69`）之前就停止 Play Mode。
- **影响**：前者靠退出 Play Mode 时的域重载兜住（本项目未开启 Enter Play Mode Options，域重载默认开启），所以只是"靠运气"；后者会让 `ExitingPlayMode` 回调抛异常（Unity 记录并吞掉），最终没有 `report.json`，与上一条的 busy 残留叠加。序列帧目录里只留下已写完的帧，`SequenceReport` 的 `ok=false`/note 也不会落到任何文件里。
- **置信度**：高（代码路径清楚）；"靠域重载兜住"这一点依赖项目设置，若将来开启 Enter Play Mode Options 会立刻变成真实的静态泄漏。
- **建议**：`Interrupt` 里用与 `WithSequence` 相同的还原逻辑（抽一个 `RestoreSequenceStatics()`），并让 `SaveReport` 在目录不存在时先 `CreateDirectory`。
- **需实测**：是。跑到一半停止 Play Mode，检查 `HomeMotion.CaptureScheduler` 是否仍指向已失效的 `ManualMotionDispatcher`。
- **需实测（补充）**：是——半途停止 Play Mode 后先不重启编辑器，再开一局 Play，看首页/结算的动画是否卡住。

---

### [P3] 非序列截图写盘不原子，与序列帧的 `.part`+`Move` 约定不一致

- **位置**：`Assets/Game/Editor/OpenSekai/Screenshots/ScreenshotDriver.cs:1182-1185`；对比 `ScreenshotDriver.Sequence.cs:183-186`。
- **证据**：
  ```csharp
  // 序列帧：先写 .part 再原子改名
  File.WriteAllBytes(path + ".part", png);
  File.Move(path + ".part", path);

  // 单帧：直接覆盖目标文件
  byte[] png = texture.EncodeToPNG();
  File.WriteAllBytes(path, png);
  ```
- **触发**：写盘过程中进程被杀/磁盘满/编辑器崩溃（长序列与 4K 输出时最可能）。
- **影响**：留下截断的 PNG，且无法与正常输出区分。完整性校验只覆盖 sample 运行（`sha256` 仅在 `_sampleLibraryReady` 为真时记录，`:1197-1201`），`Tools/style-guide-frames.ps1:23` 的哈希校验因此只保护 `-StyleGuide` 一条路径；普通出图（例如手工 `-Request`）拿到坏图也不会有任何提示。
- **置信度**：高。
- **建议**：单帧也走 `.part`+`Move`；或让 `CaptureFrame` 无条件记录 sha256，由消费方校验。
- **需实测**：否。

---

### [P3] `push-device-test-chart.ps1` 不清理设备上的旧 fixture 文件，且 `chmod -R 777` 作用于整个 `CustomMusicScores`

- **位置**：`Tools/push-device-test-chart.ps1:33`（目标目录）、`:52`（`cp` 到目标）、`:74`（`chmod`）。
- **证据**：
  ```powershell
  $destination = "/sdcard/Android/data/$Package/files/CustomMusicScores/$PackageDirectoryName"
  ...
  $copy = Invoke-Adb ($target + @('shell', "cp '$stage'/* '$destination/'")) -TimeoutSeconds 60
  ...
  $null = Invoke-Adb ($target + @('shell', 'chmod', '-R', '777', "/sdcard/Android/data/$Package/files/CustomMusicScores"))
  ```
- **触发**：仓库里的 fixture 删掉或改名了一个文件（例如 `score.json` 旁边的旧 `video.mp4`、旧 `jacket.png`）后再次运行；或同一台设备上已经有别的测试谱面。
- **影响**：设备上的包目录里同时存在新推送的文件与上一轮的残留，`:61-69` 的尺寸校验只核对本次推送的文件，残留不会被发现。玩家侧看到的是"测试谱面比仓库里多一份旧文件"，可能读错旧 `score.json`/旧音频。`chmod -R` 会把整棵 `CustomMusicScores`（含玩家自己的曲包）一起改成 777，而不是只改刚推的目录。
- **置信度**：高。
- **建议**：推送前先 `rm -rf` 目标目录，`chmod` 只针对 `$destination`。
- **需实测**：是。真机上先推旧 fixture 再推新 fixture，检查是否残留。

---

### [P3] `import-audio-pack.ps1 -AllowRemove` 实际不删除已移除的 cue 文件

- **位置**：`Tools/import-audio-pack.ps1:89-95`（校验分支）、`:117-126`（`-Apply` 只做 `Copy-Item` 与重写 `manifest.csv`）。
- **证据**：
  ```powershell
  if ((Test-Path -LiteralPath $manifest) -and -not $AllowRemove) {
      ... $problems += "existing cue missing from pack: ...（use -AllowRemove to remove intentionally）"
  }
  ...
  if ($Apply) {
      foreach ($row in $rows) { Copy-Item -LiteralPath $row.Source -Destination (Join-Path $targetDir $row.Name) -Force }
      ...  # 只重写 manifest.csv
  }
  ```
- **触发**：从 `AudioSource/live_se_key` 里删掉一个 cue，然后 `-AllowRemove -Apply`。
- **影响**：`manifest.csv` 不再登记该 cue，但 `Assets/StreamingAssets/sound/live/tap_se/live_se_key/*.wav` 里的旧文件仍在，会被打进 StreamingAssets / 对应 bundle，成为随包发布的死数据（体量与署名清单都对不上）；`docs/reference/audio-credits.md` 也不会被同步。
- **置信度**：高（switch 名与提示语都在承诺"删除"，实现没有删除动作）。
- **建议**：`-Apply` 时按新 `$rows` 计算目标目录的差集并删除，或把开关改名为 `-AllowMissingCue` 并说明只跳过校验。
- **需实测**：否。

---

### [P3] `SampleLibrary.WritePackages` 只覆盖不清理，"故意缺音频/缺封面"的场景在名单变化后失效

- **位置**：`Assets/Game/Editor/OpenSekai/Screenshots/SampleLibrary.cs:145-172`（`Directory.CreateDirectory` + 按需写 `audio.wav`/`jacket.png`）。
- **证据**：
  ```csharp
  string directory = Path.Combine(SongPackageStorage.RootDirectory, song.Folder);
  Directory.CreateDirectory(directory);         // 不删除旧内容
  ...
  if (song.Title != WITHOUT_AUDIO) { File.WriteAllBytes(Path.Combine(directory, "audio.wav"), Pad(...)); }
  if (song.Title != WITHOUT_COVER) { File.Copy(song.CoverPath, Path.Combine(directory, "jacket.png"), true); }
  ```
- **触发**：把 `WITHOUT_AUDIO`/`WITHOUT_COVER`（`:41,44`）换成另一首歌，或歌曲列表改名/改序使得同一个 `Folder`（`:77`）对应到不同的"缺文件"状态，然后在一个已经装过示例库的 workspace 里再跑 `-Sample`。
- **影响**：上一轮写下的 `audio.wav`/`jacket.png` 残留，示例库不再呈现"缺少音乐文件 / 封面占位"两种状态；`-StyleGuide` 导出的 `library-missing` 图与文档描述不符，而 `Tools/verify-style-guide-source.ps1` 只看源目录，发现不了。当前提交下不触发（名单是新的），属于下一次改动会踩的坑。
- **置信度**：中（触发条件需要名单发生变化；`ScreenshotDriver.Sample.cs:25` 的 workspace 守卫保证不会污染玩家数据）。
- **建议**：写包前 `Directory.Delete(directory, true)` 再重建，或显式删除本次不写的 `audio.wav`/`jacket.png`。
- **需实测**：否。

---

### [P3] `read-android-logs.ps1` 采集失败路径先 Dispose 流再 Kill 进程，会丢掉尾部日志

- **位置**：`Tools/read-android-logs.ps1:87-118`。
- **证据**：
  ```powershell
  try {
      $process = Start-AdbProcess $logArguments
      $copy = $process.StandardOutput.BaseStream.CopyToAsync($stream)
      ...
      $null = $copy.GetAwaiter().GetResult()      // :98 正常路径会等复制完成
  }
  finally {
      $stream.Dispose()                           // :113 先关目标文件
      if ($process) {
          if (-not $process.HasExited) { $process.Kill() }
          ...
  ```
- **触发**：`:88-97` 之间抛异常（`Start-AdbProcess` 之后的 `WaitForExit` 失败、`Write-Host` 管道断开等），此时 `CopyToAsync` 仍在往 `$stream` 写。
- **影响**：`$stream` 已被释放，复制任务以未观察到的 `ObjectDisposedException` 结束，`logcat.log` 尾部（正是出问题的那几百毫秒）丢失；脚本随后照常生成 `report.json`/`summary.md`，`status` 仍可能是 `complete`（`:100` 的判定只看进程是否退出），一份"完整"但缺尾的日志被当作证据。
- **置信度**：中（只在异常路径上，正常路径顺序是对的）。
- **建议**：finally 里先 Kill/等退出，再 `$copy.GetAwaiter().GetResult()`，最后 Dispose 流；并把该情况记为 `incomplete`。
- **需实测**：否。

---

### [P3] `issue_bot.py` 对 issue 中给出的任意主机发请求（无 allowlist、跟随重定向）

- **位置**：`Tools/issues/issue_bot.py:96-122`（`parse_link` 只校验字符集）、`:129-137`（`read_level` 直接 `urlopen`）。
- **证据**：
  ```python
  if not re.fullmatch(r"[a-z0-9.-]+(:[0-9]{1,5})?", host) or "." not in host:
      raise ValueError("服务器地址无效")
  ...
  url = f"https://{host}{prefix}/sonolus/levels/{urllib.parse.quote(name, safe='')}"
  with urllib.request.urlopen(request, timeout=30) as response:
  ```
- **触发**：带有 `rank-request` 标签的 issue 被**作者本人**编辑（`issue-requests.yml:14-25` 的 `edited` 事件即触发 `check`），把「谱面链接」改成指向自己的服务器；该服务器 302 到任意地址（`urllib` 默认跟随 https→http 重定向）。端口不受限。
- **影响**：GitHub Actions runner 会被当作内网探针（`169.254.169.254`、局域网地址、任意端口的 TLS 服务均可探测），且失败文本会回显到公开 issue 上（`:187`），可用来区分"端口开着"和"连接被拒"。`rank-add` 作业带 `contents: write` + `pull-requests: write`（`issue-requests.yml:49-52`），虽需维护者加 `approved` 标签才触发，但请求目标同样不受限。响应体不会外泄（只用 `rating`/`data.hash`/`title`，`one_line` 还截断并去掉控制字符），所以影响限于探测与信息回显。
- **置信度**：中（影响面取决于 runner 所处网络；无 allowlist 与重定向策略是确定的）。
- **建议**：给主机加域名 allowlist（或至少禁止私网/环回地址与重定向），并在 `urllib` 里关闭重定向。
- **需实测**：否。

---

### [P3] `verify-editor-scripts.ps1` 只覆盖 `OpenSekai.*.asmdef` 程序集，`-Repair` 对已删除源文件无效

- **位置**：`Tools/verify-editor-scripts.ps1:10`（`$definitions` 的过滤）、`:54-58`（输入比对）、`:72-74`（Repair 的 `Test-Path` 过滤）。
- **证据**：
  ```powershell
  $definitions = Get-ChildItem (Join-Path $assets Game), (Join-Path $assets Tests) -Recurse -Filter 'OpenSekai.*.asmdef'
  ...
  foreach ($source in Get-ChildItem -LiteralPath $definition.DirectoryName -Recurse -File -Filter '*.cs') { ... }
  ...
  $imports = foreach ($file in $stale) {
      if (Test-Path -LiteralPath $file -PathType Leaf) { [IO.Path]::GetRelativePath($root, $file).Replace('\','/') }
  }
  ```
- **触发**：`Assembly-CSharp`/`Assembly-CSharp-Editor`（`Runtime/` 根下或未纳入 asmdef 的脚本）出现"编辑器 DLL 与源码不一致"时脚本报"已验证"；或某个 `.cs` 被移动/删除后 `-Repair`。
- **影响**：这类"编辑器跑的是旧程序集"的故障（CLAUDE.md 里"编译请求已提交但没重载"的一类）会给出虚假的通过结论；对已删除的源文件，`$imports` 被 `Test-Path` 过滤掉，`AssetDatabase.Refresh()` 并不会清掉旧文档记录，修复循环只能靠 `RequestScriptCompilation` 收敛，最坏情况在 2 分钟后仍报 stale。
- **置信度**：中（asmdef 覆盖范围是确定的；"Assembly-CSharp 里有没有代码"取决于当前布局，本轮未见新文件落在 `Runtime/` 根）。
- **建议**：把过滤条件放宽到 `*.asmdef` 并对 `Assembly-CSharp*` 用 `CompilationPipeline.GetAssemblies()` 取源文件；Repair 里对不存在的路径也走一次 `AssetDatabase.ImportAsset`/删除流程。
- **需实测**：否。

---

### [P3] 唯一的"命令行 → 请求 JSON"契约测试用 `powershell.exe` 子进程且无超时

- **位置**：`Assets/Tests/EditMode/Resources/ScreenshotSequenceTests.cs:13-26`。
- **证据**：
  ```csharp
  using var process = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + COMMAND + "\"") { ... });
  string output = process.StandardOutput.ReadToEnd();
  process.WaitForExit();
  ```
- **触发**：CI 或不带 Windows PowerShell 的环境（仓库其它脚本都 `#Requires -Version 7.0`，只用 `pwsh`）；或子进程因 ExecutionPolicy/杀软/加载慢而卡住。
- **影响**：`[Platform("Win")]` 只在非 Windows 上跳过，Windows CI 上仍会真的起 `powershell.exe`；`ReadToEnd()`/`WaitForExit()` 都没有超时，一次卡住会拖死整个 EditMode 批次（CI 超时失败，看不出原因）。此外它只验证了 PowerShell 侧产出的 JSON 形状，C# 侧 `Shot.PrepareSequence` 的默认区间（`ShotRequest.cs:121-151`）与脚本的 `$estimate` 分支（`capture-screens.ps1:294-302`）是两份独立实现，没有任何用例断言两者一致。
- **置信度**：高。
- **建议**：给子进程加超时并在超时后 `Kill`；用 `pwsh`；或把区间默认值抽成一份数据（脚本读取 C# 侧导出的 JSON）后用纯 C# 用例断言。
- **需实测**：否。

---

## 覆盖与未读

**完整读过（逐行）**
- `Assets/Game/Editor/OpenSekai/Screenshots/`：`ScreenshotSession.cs`、`ScreenshotDriver.cs`（1264 行，含 diff 逐 hunk 对照）、`ScreenshotDriver.Sequence.cs`、`ScreenshotDriver.Sample.cs`、`ScreenshotDriver.Clips.cs`、`ScreenshotDriver.Shop.cs`、`ScreenshotDriver.More.cs`、`ScreenshotDriver.Profile.cs`（前 135 行）、`SampleLibrary.cs`、`SampleServer.cs`、`PackEditorTimeline.cs`。
- `Assets/Game/Editor/`：`LitMotionEditorShutdown.cs`、`MaterialPackSampleCommands.cs`、`LibrarySceneSetup.cs`、`FontAssetRebuilder.cs`（diff hunks）、`OpenSekaiAssetBundleBuildPipeline.cs`（diff hunk，并把移除的三个 bundle 名回查了 `LiveConfig`/`AudioCatalog`/`manifest.csv`——是有意的迁移，不是回归）。
- `Tools/`：`capture-screens.ps1`、`screenshot-time-ranges.ps1`、`style-guide-frames.ps1`、`export-style-guide-images.ps1`、`new-sample-workspace.ps1`、`run-tests-in-editor.ps1`、`verify-editor-scripts.ps1`、`import-audio-pack.ps1`、`push-device-test-chart.ps1`、`measure-android-fps.ps1`、`read-android-logs.ps1`、`lib/AndroidAdb.psm1`、`connect-android-wifi.ps1`、`issues/issue_bot.py`、`fit-countdown-sprite-meshes.ps1`、`fit-lane-sprite-meshes.ps1`、`ArtSource/Tools/verify.ps1`。
- `Assets/Tests/EditMode/Resources/ScreenshotSequenceTests.cs`（全部 102 行）。
- `.github/workflows/issue-requests.yml`（判断 `issue_bot.py` 的权限与触发面）。

**阅读了 diff 但未回读全文（新增文件，diff 即全文）**：`ArtSource/Tools/Backgrounds.cs`、`Core/Canvas.cs`、`Core/Render.cs`、`Core/Shape.cs`、`Core/Theme.cs`、`Core/Type.cs`、`Effects.cs`、`Hud.cs`、`Notes.cs`、`ResultEffects.cs`、`Tools/render.ps1`、`load-renderer.ps1`。

**只看了头部/关键函数（未逐行）**：`ScreenshotDriver.AchievementMedals.cs`、`ScreenshotDriver.Achievements.cs`、`ScreenshotDriver.Dan.cs`、`ScreenshotDriver.Medals.cs`、`ScreenshotDriver.Ranking.cs`（这几个只核查了 `ProfileStore`/临时目录的 `finally` 还原与删除——六处都已正确还原，未发现问题）；`Tools/verify-coding-standards.ps1`、`verify-resource-paths.ps1`、`verify-structure.ps1`（只看了 diff hunk：锚点 `#L24` 白名单与新增扩展名，未发现门禁被放宽到有害程度）；`Tools/apply-atlas-art.ps1`、`apply-paint-kit.ps1`、`audit-asset-provenance.ps1`、`import-all-art.ps1`、`tests/verify-android-adb-parsing.ps1`、`tests/verify-editor-script-paths.ps1`、`verify-style-guide-source.ps1`（只读 diff）。

**未读**：`Assets/Game/Editor/AtlasSpriteMigration.cs`、`PrefabFieldAudit.cs`、`MissingScriptAudit.cs`、`GeneratedAssetSaveGuard.cs`、`PaintKit.cs`、`BrandIconExporter.cs`、`RecordingBuildRules.cs`、`CliBuild.cs`、`TestRunnerBridge.cs`、`OpenSekai/BrandLayerImporter.cs`、`OpenSekai/LibraryPlayCheck.cs`、`OpenSekai/DirectPlayValidation.cs`、`OpenSekai/MusicInfoPageBuilder.cs`（这几个在范围内但未被本轮的改动实质触及或体量大且是构建/审计类，时间盒内放弃）。

**已知问题的回归检查**：`REVIEW_GUIDE.md:81` 列出的"截图会话 busy 残留"在本轮仍是已知项；上文的 P2 第一条是它在"Play Mode 继续运行"这一分支上的具体成因（`:39-58` 与 `:116-124` 只修了"离开 Play Mode"和"拒绝进入 Play Mode"两条路径），标注 `known-regression`（未修复的分支被新代码扩大了触发面：新增的 12 种 shot 类型都会走 `LeaveLive`）。

**剩余风险**
1. 本模块几乎全是编辑器/工具代码，玩家路径的 P0/P1 在我读到的范围内不存在；真正的风险集中在"出图/录制流水线静默失败"和"工具脚本对设备与仓库文件的越界写"。
2. `ScreenshotDriver.*.cs` 里 12 种 shot 的分支共约 1.8k 行，我只完整读了其中 5 个 + 另外 6 个的还原逻辑；`AchievementMedals`/`Dan`/`Achievements`/`Ranking` 的具体交互顺序（点击、back 栈）没有逐条核对，可能存在"页面栈状态不还原"的问题。
3. `ArtSource/Tools/*.cs`（约 3.3k 行新增的绘图代码）只读了 diff，未与 `verify.ps1` 的几何期望逐项对照；这些代码只在人工重烘美术时运行，风险落在"重烘后 verify.ps1 是否真能拦住回归"。
4. `Tools/lib/AndroidAdb.psm1` 的设备选择规则我只做了静态推演，没有用真实的 `adb devices -l` 输出（含 mDNS、`no permissions`）逐例验证；`Tools/tests/verify-android-adb-parsing.ps1` 未逐行审，可能覆盖不到上面那条 `chmod`/清理问题之外的边界。
