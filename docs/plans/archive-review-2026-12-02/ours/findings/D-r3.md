# 模块 D 独立审查报告 — D-R3（性能 / 资源 / 测试视角）

- 审查对象：`c8a4891b` → `af6b4f73`（HEAD）模块 D：`App/UI/Dan`、`App/UI/Result`、`App/Library/Storage`、`App/Playback`、`FreeLiveBootData`、`LiveMusicData`、`PlaybackSettingsSnapshot`。
- 方法：只读静态审查。diff（18,461 行）按需定位，结论一律回到源码逐行核对，行号均为**源码行号**。未运行 Unity、未构建、未改仓库。
- 视角：开局同步段与主线程 IO、存储读写、大档案 JSON、结算/段位页分帧、纹理生成、每帧分配，以及新增测试的真实性与静态清理。**同时覆盖整个模块**。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
|---|---|---|---|---|
| 1 | P2 | 段位开局为每首歌全量复制曲包并在主线程完整解码音频，全部做完才开第一首 | `DanSongPreparation.cs:84`、`PackageAudio.cs:88`、`DanChallengeService.cs:104` | 高 |
| 2 | P2 | 结算页首次打开是整页同步构建（含 CPU 生成阴影纹理），未像段位结算页那样分帧 | `ResultPage.cs:85`、`ResultPage.Build.cs:104`、`LibraryView.cs:346` | 高 |
| 3 | P2 | 成就索引首次构建是「历史条数 × 约 154 个目标」的主线程全量重算；`Preload` 再算一遍却帮不到主 store | `RankingHistory.cs:34`、`AchievementIndex.cs:85`、`PlayerProfileStore.cs:127` | 中 |
| 4 | P2 | `RankingHistory.Preload` 的“读前加速”在主线程 `GetAwaiter().GetResult()` 上阻塞等待，大历史时首屏照样卡 | `RankingHistory.cs:189` | 高 |
| 5 | P2 | 历史日志含一个被截断的多字节字符时，严格 UTF-8 解码抛 `DecoderFallbackException`，导出/清空/删除单条记录永久失败且无提示 | `ProfileBackupArchive.cs:25`、`PlayerProfileStore.Deletion.cs:48`、`ProfileScreen.cs:485` | 中 |
| 6 | P3 | `RankingCrests` 的 crest 纹理缓存无上限、跨页面永不释放；260 尺寸徽章单 tier 最多约 3.4 MB | `RankingCrests.cs:21`、`RankingCrests.cs:143` | 中 |
| 7 | P3 | 测试经 `Ranking` 静态槽恢复 `null` 会实例化 `PlayerProfileStore.Local`；`PreviewMatchesProductionRules` 的结果依赖开发者本机的 `debug-profile.json` | `RankingHistoryTests.cs:24`、`CustomMusicScorePlayHistoryStorage.cs:54`、`ResultPageTests.cs:42` | 高 |
| 8 | P3 | 段位休息页每次进入时对全部曲目重新 `Resolve`（含 `LoadItems` 扫描与 manifest 读盘） | `DanCourseOverlay.cs:156`、`DanCopy.cs:87` | 中 |
| 9 | P3 | 休息页倒计时每帧新建字符串并写 TMP 文本（休息最长 50 s） | `DanCourseOverlay.cs:223`、`DanCourseOverlay.cs:403` | 中 |

模块结论：**无 P0/P1**；结算/段位/档案三条主链路的功能不变量看起来是成立的（见「已核实无问题」）。发布前建议先修 1–5（都是长帧或坏档恢复），6–9 可排到后续。

---

### [P2] 段位开局为每首歌全量复制曲包并在主线程完整解码音频，全部做完才开第一首

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Playback/DanSongPreparation.cs:84`、`:99`、`Assets/Game/Runtime/OpenSekai.Game/Shared/Audio/PackageAudio.cs:88`、`:112`、`Assets/Game/Runtime/OpenSekai/App/Playback/DanChallengeService.cs:104`
- **证据**：
  ```csharp
  // DanSongPreparation.cs:84-91
  string pinned = Path.Combine(_directory, _prepared.Count.ToString(CultureInfo.InvariantCulture));
  var (copy, hash) = await Task.Run(() => Pin(local, pinned, librarySong, token), token);
  var clip = await PackageAudio.LoadClipAsync(copy, token);   // 默认 stream: false
  if (clip == null) throw new InvalidDataException("无法读取曲目的音乐文件。");
  UnityEngine.Object.Destroy(clip);
  ```
  ```csharp
  // PackageAudio.cs:112/130（stream 默认 false）
  using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(ToFileUri(path), audioType))
  ...
  using (FrameSpans.Measure(stream ? "audio.streamClip" : "audio.decodeClip")) clip = DownloadHandlerAudioClip.GetContent(request);
  ```
  同类注释自己写明了代价（`PackageAudio.cs:88-93`）：“Without it, `GetContent` builds the whole FMOD sound on the main thread (~265 ms for a 3 MB ogg)”。`DanChallengeService.StartAsync` 在 `for` 里先 `PrepareAsync` **每一首**，成功后才 `BeginAttempt()` / `StartSong`。
- **触发**：在段位页点「开始挑战」（任何一首歌都会走；课目歌数越多越重）。
- **影响**：开打前一次性付出 N×（整份音频+视频 `File.Copy` 到 temporaryCachePath + 主线程完整解码 + `RuntimeChartLoader.Load` + `SongPackageHash.Compute`）。5 首歌的段位在真机上常见是 500 ms–2 s 的主线程停顿与数百 MB 临时写入（有视频的曲包更甚），而这份解码结果立刻被 `Destroy`，只用于“确认音频能读”。真正播放时 `PlayService` 又解一遍。低端机上是可见的长帧/等待，且临时目录空间不足会让整个段位直接开不了。
- **置信度**：高（`LoadClipAsync` 的 `stream` 参数默认 false，`GetContent` 在主线程，注释已给出量化）。
- **建议**：校验只用 `stream: true`（不必解码全部 PCM），或直接省略解码、只校验文件可读+ `SongPackageHash`；`Pin` 里也不该在“检查全部曲目”阶段复制 `VideoPath`（按需在要播放该曲时再 pin）。
- **需实测**：是。低端 Android 上量一段 4–6 首课程的“开始挑战 → 第一首出画面”耗时与 temporaryCachePath 峰值占用；对比 `stream: true`。

---

### [P2] 结算页首次打开是整页同步构建（含 CPU 生成阴影纹理），未像段位结算页那样分帧

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Result/ResultPage.cs:85`、`Assets/Game/Runtime/OpenSekai/App/UI/Result/ResultPage.Build.cs:104`、`:125`、`:160`、`Assets/Game/Runtime/OpenSekai/App/UI/LibraryView.cs:346`
- **证据**：
  ```csharp
  // ResultPage.cs:89-92
  ResultPage page = root.gameObject.AddComponent<ResultPage>();
  page._onRetry = onRetry;
  page.Build(backLabel);          // 一次性建完整页，没有 yield / 预算
  root.gameObject.SetActive(false);
  ```
  ```csharp
  // ResultPage.Build.cs:104-126（节选）
  BuildTopBar(root, backLabel);
  BuildChartColumn(root);
  BuildHero(results);
  BuildJudgements(results);
  BuildContribution(results);
  BuildActions(results);
  _unlock = new AchievementUnlockPopup(root, 18f, MARGIN);   // stepwise 默认 false，内部 RunSteps 立即跑完
  ```
  对比：段位侧是分帧的 —— `DanScreen.cs:822-829`（`new DanResultPage(..., stepwise: true)` + `while (Steps.MoveNext()) yield return null;`），`DanResultPage.cs:106-121` 与 `DanAwardCeremony.cs:60-71` 都带 `Steps`。`ResultPage` 没有 `Steps`，`LibraryUi.RunSteps` 也只被 AchievementUnlockPopup 内部用到（等价同步）。
- **触发**：一次应用运行里的**第一次**结算回到曲库/服务器详情页（`LibraryView.ShowResult` 或 `ServerScreen.ShowResult` 里 `ResultPage.Create`）。之后复用同一实例。
- **影响**：在“打完一局、回到曲库”的那一帧，同步新建约 200 个 GameObject / 40+ 个 TMP 文本 / 5 个 Chip，并调用 `LibraryWidgets.Shadow`（`ResultPage.Build.cs:160`）在主线程用双重循环生成 `Color32[]` 再 `Texture2D` 上传。这是玩家最敏感的时刻（刚结算完），低端机上是一次几十毫秒的长帧；`FrameSpans` 只标了 `library.showResult`，会把这一整块算进去。
- **置信度**：高（构建路径无分帧）；具体毫秒数未实测。
- **建议**：给 `ResultPage` 与其它页一致的 `Steps` + `stepwise`，在曲库页准备（`LibraryView`/`HomeScreen` 的空闲 prepare）阶段分帧预建；至少把 `AchievementUnlockPopup` 传 `stepwise: true` 并把 `Shadow` 纹理改走 `LibraryShapes` 的 worker 预生成。
- **需实测**：是。真机上第一次结算回曲库那一帧的耗时（`FrameSpans` / LongFrameLog 的 `library.showResult`）。

---

### [P2] 成就索引首次构建是「历史条数 × 约 154 个目标」的主线程全量重算；`Preload` 再算一遍却帮不到主 store

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/RankingHistory.cs:34`、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/AchievementIndex.cs:85`、`:126`、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/AchievementClaims.cs:75`、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.cs:127`、`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomeScreen.cs:1691`
- **证据**：
  ```csharp
  // RankingHistory.cs:34
  private AchievementIndex Achievements => _achievements ??= AchievementIndex.Build(_timeline, DanSource?.Invoke(), ClaimsSource?.Invoke()?.RetryEvents);
  // AchievementIndex.cs:85-96 / 126-131
  var events = plays.Select(AchievementEvent.FromPlay).Where(e => e != null).ToList();
  ... events.Sort(); foreach (var contribution in events) index.TryAppend(contribution);
  for (int i = 0; i < _goals.Length; i++) { var progress = _goals[i]; long value = Value(progress, e, clear, fc, chain, prism, aureole, coda); Update(i, value, e); }
  ```
  `_goals` = `AchievementGoals.All`（145 条）+ `Legacy`（9 条），每首歌再走一次 `Value`（内部还有 `Distinct`/`Set` 的字典操作）。首次触发点：`PlayerProfileStore.ReadAchievements()` → `claims.Apply(history)` → `history.ReadAchievements()`（`PlayerProfileStore.Achievements.cs:29`，首页 `HomeScreen.cs:1691` 的 `profile.achievements`）；结算路径 `RankingHistory.Submit:124` 的 `_ = Achievements;` 也是首次触发。
- **触发**：一次应用运行里第一次读成就/读个人信息（首页刷新）或第一次结算。历史 5,000 局时 ≈ 77 万次 `Value` 调用。
- **影响**：主线程一次性几十到几百毫秒（低端机、长历史），正落在首屏或“打完一局进结算”的帧上。`Preload`（`PlayerProfileStore.cs:127-142`）用的是一台**临时 spare store**，它在自己的 `RankingHistory` 上把同一套索引算完就丢弃，因此没有替主 store 省下这次构建，只是白烧一次 CPU/电量（好处只剩文件缓存与 Json.NET 元数据预热）。
- **置信度**：中（结构确定，绝对耗时依赖历史长度与设备）。
- **建议**：让 `Preload` 的预热结果能被主 store 复用（例如按 record 数/文件长度缓存一份成就索引，或把 `AchievementIndex.Build` 单独作为 `RankingHistory` 的可注入预计算结果）；或按页面需要分帧构建并先显示可用状态。
- **需实测**：是。造 5,000 条历史的 `PlayHistory.jsonl`，量 `profile.achievements` 与首局结算的耗时。

---

### [P2] `RankingHistory.Preload` 的“读前加速”在主线程 `GetAwaiter().GetResult()` 上阻塞等待，大历史时首屏照样卡

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/RankingHistory.cs:165`、`:172`、`:189`（`TakePreload`）、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.cs:120`、`Assets/Game/Runtime/OpenSekai/App/Bootstrap/LibraryEntryPoint.cs:36`
- **证据**：
  ```csharp
  // RankingHistory.cs:165-170, 189-198
  internal void Preload() { if (_bytes >= 0 || _preload != null) return; string path = _path; _preload = Task.Run(() => Load(path)); }
  private Loaded TakePreload(long bytes) {
      Task<Loaded> preload = _preload; _preload = null;
      if (preload == null) return null;
      try { Loaded loaded = preload.GetAwaiter().GetResult(); return loaded.Bytes == bytes ? loaded : null; }
  ```
  `EnsureLoaded`（`:172-186`）在任何一次读取（`Read`/`ReadPage`/`PlayCoins`/成就）时调用 `TakePreload`，也就是首页首帧读 profile 时；此时后台任务若还没跑完，主线程就**同步等它跑完**（无超时、不可取消）。
- **触发**：应用启动后很快进首页（`LibraryEntryPoint` 启动 `Preload`，首页 `HomeScreen.RefreshProfileSummary` 紧接着 `store.Read()`），且历史文件较大/设备较慢，`Task.Run` 的整文件解析没能在这一两帧内完成。
- **影响**：所谓“离线程读前”在最坏情况下退化成“主线程阻塞等同一个解析”，冷启动首屏卡顿与该解析耗时等长（还多一次线程调度与全文件二次读）。历史越大越容易出现，正是最该避免的场景。
- **置信度**：高（阻塞等待是确定的；触发概率取决于时序与文件大小）。
- **建议**：去掉 `GetResult()`：主线程只接受**已完成**的 preload（`IsCompletedSuccessfully` 时取结果），否则同步读或先把页面置为加载态；并给 `Preload` 加可取消的 token，在 store 复位/切场景时取消。
- **需实测**：是。大历史 + 冷启动，量进首页首帧与 `profile.read` 的耗时，对比“只取已完成结果”的版本。

---

### [P2] 历史日志含一个被截断的多字节字符时，严格 UTF-8 解码抛 `DecoderFallbackException`，导出/清空/删除单条记录永久失败且无提示

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Library/Storage/ProfileBackupArchive.cs:25`、`:39`、`:43`、`:136`、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Deletion.cs:48`、`:86`、`Assets/Game/Runtime/OpenSekai/App/UI/Profile/ProfileScreen.cs:485`
- **证据**：
  ```csharp
  // ProfileBackupArchive.cs:25 / 139-142
  internal static readonly UTF8Encoding Utf8 = new(false, true);   // throwOnInvalidBytes: true
  using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
  using var reader = new StreamReader(stream, Utf8);
  while ((line = reader.ReadLine()) != null) yield return line;
  ```
  `Write`（`:43-52`）与 `CopyExcept`（`PlayerProfileStore.Deletion.cs:86`）都经 `LocalLines`；`ReadHistoryRow` 只把 `JsonException/FormatException/OverflowException/InvalidCastException` 包成 `InvalidDataException`（`:187-190`），解码异常不在其中。`ApplyDeletion` 的 catch 过滤是 `IOException || UnauthorizedAccessException || InvalidOperationException || InvalidDataException`（`ProfileScreen.cs:485`），也不含它。
- **触发**：进程在 `PlayHistorySummaryCache.Append` 的 `StreamWriter.WriteLine` 中途被杀/断电，导致最后一条记录在某个 CJK 字符中间截断（文件尾留下不完整的多字节序列）。之后：① 导出备份 → `LocalLines` 抛 `DecoderFallbackException` → UI 泛化 catch 显示“导出失败”；② 因 `HasCurrentBackup`（`PlayerProfileStore.Deletion.cs:20-27`）永远拿不到 marker，`DeleteAllHistory` 永远抛“Export the current history first”；③ 删除单条记录 → `CopyExcept` 同一异常逃出按钮回调（无 toast、只在 Console 里）。
- **影响**：坏档恢复路径被堵死：玩家既导不出也清不掉历史（而 `RankingHistory.Records`/`Summarize` 用宽松解码完全能读这个文件、只是跳过坏行，两者不一致）。这是本项目明确在防的“写一半”场景里唯一处理不了的一类。
- **置信度**：中（代码路径确定；“写一半且落在多字节字符中间”的概率未实测；需在 `HistoryLength` 之外确认 marker 语义）。
- **建议**：把 `LocalLines` 改为宽松解码（`new UTF8Encoding(false, false)`）或以字节行读取，让坏行以 U+FFFD 进入 `ReadHistoryRow` 从而被包成 `InvalidDataException`；`ApplyDeletion` 的 catch 至少补上 `ArgumentException`。
- **需实测**：否（静态可证）；若要坐实，可在临时目录造一条尾部截断的 CJK 记录再走导出/删除。

---

### [P3] `RankingCrests` 的 crest 纹理缓存无上限、跨页面永不释放；260 尺寸徽章单 tier 最多约 3.4 MB

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Result/RankingCrests.cs:21`、`:26`、`:58`、`:143`、`Assets/Game/Runtime/OpenSekai/App/UI/Home/HomePlayerCards.cs:62`
- **证据**：
  ```csharp
  private const float DEVICE_SCALE = 1.5f;
  private static readonly Dictionary<int, Sprites> _sets = new Dictionary<int, Sprites>();   // 永不清空
  int density = Mathf.Max(DENSITY_STEP, Mathf.CeilToInt(badgeSize * DEVICE_SCALE / DENSITY_STEP) * DENSITY_STEP);
  int key = tier * 100000 + density;
  ...
  var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
  ```
  层尺寸（`RankingCrestArt.Bounds`）：Rays 1.32d、Orbit×2 各 1.12d、Side 0.26d、Core 1.08d，合计约 20·d² 字节（RGBA32）。首页徽章 `BADGE_SIZE = 260` → density 416 → 单 tier ≈ 3.4 MB；6 个 tier ≈ 20 MB，且含 100% 透明像素也不压缩（注释解释是为了避免块压缩毁掉 alpha 渐变）。
- **触发**：玩家在多个页面看到不同 tier/尺寸的徽章（首页当前 tier、个人信息 118、结果页 148、画廊 148、段位牌面 260），跨应用生命周期累积；`RankingCrests` 注释写的是“a few small textures each”，与 416 密度下的实际量不符。另外 `_jobs` 里已完成但没人来取的 job 会一直持有该 tier 的 `byte[]` 像素缓冲。
- **影响**：中低端 Android 上 10–20 MB 的常驻未压缩纹理（外加绘制时的 worker 缓冲），对内存预算紧张、且本设备还会被系统回收重建的 App 是纯负担；每次 app 生命周期内无法回收。
- **置信度**：中（尺寸/公式确定；实际触发多少 tile 取决于玩家浏览路径）。
- **建议**：给 `_sets` 设上限或按“页面可见”做引用计数释放；或按 density 归档到一张图集并允许压缩（仅对 Core 层保留 RGBA32）。
- **需实测**：是。Memory Profiler 里看 `Ranking*` 纹理常驻总量，走一遍 首页→个人信息→结果→段位画廊。

---

### [P3] 测试经 `Ranking` 静态槽恢复 `null` 会实例化 `PlayerProfileStore.Local`；`PreviewMatchesProductionRules` 的结果依赖开发者本机的 `debug-profile.json`

- **位置**：`Assets/Tests/EditMode/Packages/RankingHistoryTests.cs:24`、`:29`、`:224`、`:256`、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/CustomMusicScorePlayHistoryStorage.cs:26`、`:54`、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.cs:86`、`Assets/Game/Runtime/OpenSekai/App/Library/Storage/PlayerProfileStore.Debug.cs:27`、`Assets/Tests/EditMode/App/ResultPageTests.cs:42`
- **证据**：
  ```csharp
  // CustomMusicScorePlayHistoryStorage.cs:28-29
  get => _ranking ?? PlayerProfileStore.Local.History;
  set => _ranking = ReferenceEquals(value, PlayerProfileStore.Local.History) ? null : value;
  // RankingHistoryTests.cs:31（首个用例）→ ForDisplay → WithDisplayRanking
  if (receipt == null || _ranking != null || !(PlayerProfileStore.Local.DebugRankingScore is long total)) return receipt;
  ```
  `DebugRankingScore` 读 `Path.Combine(SongPackageStorage.RootDirectory= persistentDataPath, "debug-profile.json")`（`PlayerProfileStore.Debug.cs:27-32`）。`RankingHistoryTests.PracticeLikeAnAutoplay...` 在 `finally` 里 `Ranking = previous`（通常是 null），setter 右侧会求值 `PlayerProfileStore.Local` → 在 EditMode 里把静态 `Local` 指向真实 persistentDataPath，并保留给后续用例。`ResultPageTests.cs:42` 同样。
- **触发**：开发者本机曾用调试码设置过 Ranking tier（`ProfileDebugCodes.Ranking`，设置面板里有入口），或同一个 EditMode 会话里先跑了别的用例；`RankingHistoryTests.PreviewMatchesProductionRules` 的 `Before.Total/After.Total` 断言会被改写成调试值而失败。
- **影响**：测试结果依赖机器状态（假红/假绿），并且 EditMode 用例在真实用户目录上读档（CLAUDE.md 要求测试用临时目录）。这属于“测试断言不只看真实不变量，还额外依赖环境”的缺口。
- **置信度**：高（`Ranking` setter 与 `WithDisplayRanking` 的求值路径确定）。
- **建议**：`Ranking` setter 不要为了判等去解引用 `Local`（例如只在 `_ranking` 非空时比较）；测试里显式保存/恢复 `PlayerProfileStore.Local`（或提供测试用的注入点），并让 `WithDisplayRanking` 走可注入的 debug 来源。
- **需实测**：否（静态可证；在本机写一个 `debug-profile.json` 即可复现）。

---

### [P3] 段位休息页每次进入时对全部曲目重新 `Resolve`（含 `LoadItems` 扫描与 manifest 读盘）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCourseOverlay.cs:156`、`:145`、`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCopy.cs:87`、`:49`
- **证据**：
  ```csharp
  // DanCourseOverlay.cs:153-160（每次 phase 变为 BetweenSongs 都走）
  var songs = new List<DanSongInfo>();
  for (int i = 0; i < service.Definition.Songs.Count; i++)
      songs.Add(DanSongInfo.FromDirectory(service.SongDirectory(i + 1), service.Definition.Songs[i]));
  ```
  ```csharp
  // DanCopy.cs:87-94 → Resolve(link)（FindInstalled → manager.LoadItems() + MatchesAudio）再 LoadEntry(directory)（读+解析 manifest.json）
  DanSongInfo info = Resolve(link);
  ... SongPackage package = SongPackageStorage.LoadEntry(directory);
  ```
  `DanScreen.SongsOf` 有 `_songs` 缓存（`DanScreen.cs:420-437`），但 overlay 自己不带缓存；休息界面每两首之间都重建一次，且 overlay 的 `_lifetime` 仍在 Core 场景里持有。
- **触发**：段位曲目 ≥ 3 时，每次进入休息页（每首之间）。
- **影响**：每首歌一次 `SongPackageManager.LoadItems()`（缓存命中时仍有 `Directory.CreateDirectory` + `RejectReparsePoint` 的系统调用）、一次 `FileInfo`（音频哈希缓存校验）、一次 pinned 副本的 `manifest.json` 读取与 JSON 解析。5 首课目 ≈ 10+ 次文件系统调用 + 5 次 JSON 解析，落在“刚打完一首、正在过场”的帧上；不是悬崖但与 `DanScreen` 的缓存策略不一致。
- **置信度**：中（`LoadItems` 有缓存，绝对耗时不长；主要是重复 IO）。
- **建议**：把 `DanScreen` 已解析的 `DanSongInfo` 列表传给 overlay（或让 overlay 按 definition.Id + 曲目数缓存），只在 `OnWebChartImported` 时失效。
- **需实测**：是。真机打一个 5 首段位，看每首歌之间过场那一帧的耗时。

---

### [P3] 休息页倒计时每帧新建字符串并写 TMP 文本（休息最长 50 s）

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Dan/DanCourseOverlay.cs:223`、`:403`
- **证据**：
  ```csharp
  // Update():223-233
  if (service.Phase == DanPhase.BetweenSongs) { SetCountdown(service.RestRemaining); ... }
  // SetCountdown():403-408
  float seconds = Mathf.Max(0f, remaining);
  _countdown.text = Math.Ceiling(seconds).ToString(CultureInfo.InvariantCulture) + " 秒后自动开始";
  _countdownFill.rectTransform.anchorMax = new Vector2(_restDuration > 0 ? Mathf.Clamp01(seconds / _restDuration) : 0f, 1f);
  ```
- **触发**：段位曲目之间的休息（`REST_SECONDS = 50`）全程。
- **影响**：每帧 1–2 次字符串分配 + 一次 TMP 文本赋值（即使 TMP 相同文本会早退，GC 也已产生）；50 s 约 3,000 帧的小对象垃圾，在低端机上会带来额外 minor GC，且与本模块其它页面“只在数值变化时写文本”的做法不一致（`ResultPage.ShowNumber` 就是先比较）。
- **置信度**：中（字符串分配确定；TMP 早退与否取决于版本，量级小）。
- **建议**：缓存上一次的整秒数，只在整秒变化时重建字符串。
- **需实测**：否（优化项）；如要量化，Profiler 的 GC Alloc 看休息期。

---

## 已核实、判定为“非问题”的点（避免下一位审查员重复劳动）

- `PlayerProfileStore.Backup.Prepare` 里 `LoadDanArchive()/LoadClaims()/LoadSpending()` 用的是 **fresh loader**（不是 `ReadDanArchive()/ReadClaims()/Spending` 的缓存 getter），所以预览失败/取消**不会**把合并结果漏进 live 缓存——我最初怀疑的“取消导入污染 dan/claims/spending”经核对是假阳性（`PlayerProfileStore.Backup.cs:126-140` 对比 `PlayerProfileStore.Dan.cs:103`、`Achievements.cs:16`、`Coins.cs:119`）。
- `PlayService.StartAsync` 首个 `await`（`UniTask.DelayFrame(1)`，`:117`）之前的同步段只有参数校验和 `IsRequestSceneReady`（读几个静态引用），没有 IO/解析/哈希；`Capture snapshot`（读设置文件）在其后，且 `LiveSettingsStore.Load` 有内存缓存。
- 结算 `CustomMusicScorePlayHistoryStorage.Finish` 的 `RecordId = sessionId` 在生产路径非空（`PlayService` 先 `BeginSession` → `PlaySessionContext.Begin` 生成 12 位 id，`:157`），不会写出 `recordId:null` 的“不可计入且阻碍备份导入”的记录。
- `RankingHistory.Records`/`Summarize` 对坏行、截断行、无时间戳的旧行都有单独处理（`RankingHistory.cs:249-263`、`CustomMusicScorePlayHistoryStorage.cs:110-135`）；`EnsureLoaded` 以文件长度判新旧在“只有 `Local` 写、替换档案时换 `RankingHistory` 实例”的前提下成立，`RecalculateCoins` 走 force 重载。
- 结算/段位页的 `_celebrated`/`_announced` 静态集合都有 `RuntimeInitializeOnLoadMethod(SubsystemRegistration)` 清理（`ResultPage.cs:233`、`DanResultPage.cs:367`）。
- `RankingCrestArt` 是纯 C# 数学、放 worker 渲染；`RankingCrests.TryGet` 把上传按 1/60 s 间隔摊到多帧，`RankingBadgeClock` 在隐藏画布上早退——crest 的**主线程**成本控制是对的（问题只在缓存上限，见 #6）。

## 覆盖与未读

- **完整读过**（逐行）：`PlayerProfileStore.cs` 及 `.Achievements/.Backup/.Coins/.Dan/.Debug/.Deletion/.Medals`、`RankingHistory.cs`、`AchievementIndex.cs`、`AchievementClaims.cs`、`Best30Index.cs`、`CustomMusicScorePlayHistoryStorage.cs`、`PlayHistorySummaryCache.cs`、`ProfileBackupArchive.cs`、`ProfileBackupPicker.cs`、`AndroidDocumentPicker.cs`、`DanHistory.cs`、`Medal.cs`、`ShopAvatars.cs`、`ProfileDebugCodes.cs`、`DanChallengeService.cs`、`DanSongPreparation.cs`、`PlayService.cs`、`PlaySession.cs`、`SettlementSamples.cs`、`LegacyPlayPorts.cs`、`LegacyLiveBootAdapter`（diff）、`PlayRequest`（diff）、`FreeLiveBootData.cs`、`LiveMusicData.cs`（新增段）、`PlaybackSettingsSnapshot.cs`、`RankingBadge.cs`、`RankingBadgeClock.cs`、`RankingCrests.cs`、`RankingTiers.cs`、`ResultPage.cs`、`ResultPage.Build.cs`、`ResultCopy.cs`（前 60 行）、`DanResultPage.cs`、`DanView.cs`、`DanScreen.cs`、`DanCourseOverlay.cs`、`DanAwardCeremony.cs`、`DanWidgets.cs`、`DanCopy.cs`（前 120 行）。
- **略读 / 局部读**：`DanEditorPanel.cs`（读 1–120、640–820，其余 UI 布局未逐行）、`DanSharePanel.cs`、`DanPreparePanel.cs`、`DanLibraryPicker.cs`、`DanDeletePanel.cs`、`DanRewardPanel.cs`（仅经测试与调用点）、`DanStyles.cs`、`AchievementGoals.cs`（读 1–120，仅核对数量与 `Find`）、`ProfileBackupArchive` 的 zip/manifest 细节（已读全文）、`RankingCrestArt.cs`（811 行绘图数学只读前 140 行 + `Bounds/Glints` 关键段，未逐层核对绘制正确性）。
- **没读**：`App/UI/Medals/*`（`MedalPlate`、`SpecialPlateArt.*`、`MedalFrames`）、`AchievementMedal/Pane/View`、`HomePlayerCards`（只取 `BADGE_SIZE`）、`JacketThumbnails`（只确认 `DanCourseOverlay` 的用法）、`MaterialAudioPreparation`、`ProfileScreen` 全文（只读备份/删除相关段）、18k 行 diff 中未触及的测试文件（`AchievementInteractionTests`、`LibrarySmokeTests` 等属其它模块视角）。
- **剩余风险**：
  1. `DanEditorPanel` 的输入/保存交互（字段校验、复制粘贴分享串）只做了结构确认，没有逐字段核对其错误定位（`MarkField`）与 `songRates` 索引的边界对齐，可能出现“提示错行”级问题。
  2. `RankingCrestArt` 各层绘制/`Bounds` 的像素级正确性（有无 1px 偏移、旋转中心）未验证，只能依赖 `RankingCrestTests`。
  3. `AchievementIndex.Value` 里约 30 个 `AchievementMetric` 分支的**语义**（阈值比较方向、`MinimumLevel/MinimumKeys` 门槛）只抽查了 `IsClear`/`Best30`/`DanPass`/`Repaired`，其余分支可能有算错的成就进度（属“结果错误”级别，建议再派一人专审 `AchievementIndex` + `AchievementGoals` 的 145 条目标）。
  4. 未实测性能：本报告所有性能结论都基于源码与既有注释里的量化（265 ms/3 MB ogg），需真机复测。
  