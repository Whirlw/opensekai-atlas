# 模块 B 交叉复核（B-R1 复核对方条目）

被判对象：`.review/peer/B.md`（摘自 `docs/plans/code-review-2026-12-02.md` 的模块 B 部分）。
复核基线：HEAD `af6b4f73` 源码；只做静态核对，未运行 Unity、未改仓库。
我方报告：`.review/findings/B-r1.md`（12 条：P0 0 / P1 0 / P2 6 / P3 6）。

> 编号说明：peer 原文只有第 1 条带标题（`I9`），后 7 条是无标题的要点。原文件没有条目 id，为便于复核我按出现顺序临时编为 `PB-2`…`PB-8`，并在详情里附原文首句，便于对方回指。

## 汇总表

| peer id | 判定 | 对应我方条目 / 复核结论 |
|---|---|---|
| `I9` 普通谱自动播放长条持续音不响 | 未覆盖 | **确认**（`LongTapEffectView.cs:236`，`PlayHoldLoop` 全仓只有两个调用方） |
| `PB-2` `LiveViewExt.OnUpdate` 每帧闭包 + `Func<bool>` | 未覆盖 | **确认**（`LiveViewExt.cs:94-97`；`LiveFrontView.cs:404`、`:428`） |
| `PB-3` 每种打击音首次同步读整段 PCM；`NoteAudioBus` 懒创建 | 未覆盖 | **确认**（`NoteAudioBus.cs:575-580`、`:611-634`；`CriAtomShim.cs:772-781`） |
| `PB-4` 准度条按 Normal 窗口分档；trace/connection 计入输入偏差 | 未覆盖 | **部分确认**（分档与练习变速两条确认；「颜色与实际判定不符」的幅度取决于 judge data，无法静态确认） |
| `PB-5` 炫光舞台每帧完整渲染相机、重复 `DisableMovieMode`/`VideoPlayer.Stop` | 未覆盖 | **部分确认**（每帧相机渲染与 `DisableMovieMode` 确认；该路径下 `VideoPlayer.Stop` 不可达） |
| `PB-6` 视频失败退回静态背景，跳过商店舞台 | 未覆盖 | **确认**（`Background2DView.cs:567`；`LiveStages.Find` 只在 `OnLoad` 出现） |
| `PB-7` 局中换音频设备后按住的长条循环音一直无声 | 未覆盖 | **确认**（`NoteAudioBus.cs:546-555` + `LongTapEffectView.cs:236` 的 `SoundRequested` 一次性） |
| `PB-8` `LocalLogs` 每次 Flush 重写整个文件 | 未覆盖 | **确认**（`LocalLogs.cs:78-96`、`:197`；超出模块 B 文件清单，见末节） |

**计数：覆盖 0 条；未覆盖 8 条（确认 6 / 部分确认 2 / 证伪 0 / 无法静态确认 0）。**

覆盖 0 条是实质性的 0，不是漏判：对方这 8 条集中在「自动播放的持续音」「每帧/每判定分配」「首次命中的 PCM」「准度条分档」「舞台与视频渲染」「换设备」「系统日志」，与我方 12 条（拍档 SE 重复、2DMV 恢复不重定位、Burst 无效、暂停不停粒子、native 长条列表、后台回退不同步、复制相机、舞台地板缩放、TapEffectView.Clear、准度条字段、NumberView 前缀、Time.deltaTime 暂停）没有同一根因。唯一同文件的交叉点是 `AccuracyBarView`（PB-4）与我方第 10 条，但两者说的是不同缺陷（分档口径 vs 生命周期），详见末节。

---

## 逐条复核详情（8 条全部为未覆盖）

### I9 — 普通谱自动播放时，长条持续音完全不响：**确认**

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LongTapEffectView.cs:236`（peer 指到 236，与源码一致）
- **证据**：
  ```csharp
  // LongTapEffectView.cs:236-240
  if (!_autoplay && note.State != NoteState.Done && !pair.SoundRequested)
  {
      pair.SoundRequested = true;
      string cue = HoldCueName(note);
      if (cue != null) pair.PlaybackId = SoundManager.Instance.PlayHoldLoop(cue);
  ```
  全仓 `PlayHoldLoop` 只有两个调用方：上面这处，以及 `NextRushConnectorAudio.cs:30`（该类的接触逻辑只处理 native connector / 手动长按流，普通谱没有 connector）。
- **触发**：普通 JSON/SUS 谱 → 自动播放（`boot.IsAuto == true` → `LiveFrontView.cs:203` `_isAuto` → `:926` `_longTapEffectView.Setup(_hitFxSkin, _isAuto)` → `BuildEffects(..., autoplay, ...)` 落到 `_autoplay`），长条过判定线。
- **影响**：自动播放全程没有长条持续音；手动打、以及 NextRUSH 谱（走 `NextRushConnectorAudio`）都正常。自动播放的打击音（`TapEffectView.PlaySe`）照常有，所以是「只有持续音缺」——和 `00e611d3` 的提交信息「fix long hold visuals」对得上：修视觉时把声音一起关了。
- **置信度**：高。
- **补充**：条件应只跳过「由 `NativeConnector` 负责发声」的条（`note is LongNote { NativeConnector: not null }`），而不是跳过全部自动播放。

### PB-2 — `LiveViewExt.OnUpdate(views, musicTime, chartTime)` 每帧分配闭包 + 委托；`LiveFrontView` 每次判定新建 `Func<bool>`：**确认**

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveViewExt.cs:94`、`:248`；`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveFrontView.cs:404`、`:428`
- **证据**：
  ```csharp
  // LiveViewExt.cs:94-97
  internal static void OnUpdate(LiveViewBase[] views, float musicTime, float chartTime)
  {
      ForEach(views, view => view.OnUpdateFrame(musicTime, chartTime));   // 捕获两个 float → 每帧新建闭包 + Action
  }
  ```
  ```csharp
  // LiveFrontView.cs:404 / :428（peer 写的 427 实际是 _accuracyBar?.Record(note)，判定反馈在 428）
  internal override void JudgmentInputFeedback(NoteBase note) => _tapEffect?.JudgmentInputFeedback(note, CheckPlayedHaptic);
  _tapEffect?.Excute(note, CheckPlayedHaptic, playInputFeedback);
  ```
  `CheckPlayedHaptic` 是实例方法组，转成 `Func<bool>` 每次都要新建委托（Roslyn 只缓存静态方法组）。
- **触发**：每帧（`SoloLiveController.cs:360`、`LiveDemoController.cs:416`）＋每颗被判定的音符（`PresentJudgment` → `JudgmentInputFeedback`/`Excute`）。
- **影响**：60fps 下每帧至少 2 个分配（闭包 + 委托），加上每音符 1 个委托。属于常驻的每帧 GC 压力；与项目「动画/每帧路径零分配」的取向不符（`FrameSpans`、`NoteLineMeshJob` 都在刻意避分配）。
- **置信度**：高。
- **建议**：`ForEach` 改成非捕获重载（传 `musicTime`/`chartTime` 进去，或把两个 float 打包进一个可复用的 struct 参数）；`CheckPlayedHaptic` 缓存成字段级 `Func<bool>`。

### PB-3 — 每种打击音第一次响时在判定那一帧同步读整段 PCM 并重采样；`NoteAudioBus` 等到第一个音符才创建：**确认**

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Audio/NoteAudioBus.cs:575`、`:611`；`Assets/Game/Runtime/OpenSekai.Game/Platform/CriWare/CriAtomShim.cs:772`
- **证据**：
  ```csharp
  // NoteAudioBus.cs:575-580（在主线程 Play 里）
  if (!_pcm.TryGetValue(layer.Clip, out var pcm)) { pcm = ReadStereo(layer.Clip); _pcm.Add(layer.Clip, pcm); }
  // NoteAudioBus.cs:616-621
  var raw = new float[frames * channels];
  if (!clip.GetData(raw, 0)) return null;
  ```
  ```csharp
  // CriAtomShim.cs:772-781（首次 NotePriority 播放时创建总线与载体 AudioSource）
  if (NoteBus == null) { var host = new GameObject("Note audio"); ... NoteBus = host.AddComponent<NoteAudioBus>(); NoteBus.Initialize(); }
  ```
- **触发**：一局里每个 cue 的**第一次**命中（长条循环音 clip 最长，重采样开销最大）；以及一局的第一个打击音（建 GameObject + `AudioClip.Create` + `AudioSource.Play`）。
- **影响**：首次命中可能出现单帧尖峰（整段 PCM 读盘/解码拷贝 + 重采样循环，全在主线程判定帧里）；`AudioCatalog.PredecodeSoundBundle` 只预热 ACB 解码，不预热这份 PCM。低端机上首个音符/首条长条触发时更明显。
- **置信度**：高（代码路径确定；尖峰毫秒数需真机 profiling）。
- **建议**：把 `ReadStereo` 提前到 note bundle 加载后的加载步骤里（那里已有 `CreateNotePoolSteps` 之类的分帧机制），总线在开局初始化时创建而不是首个命中时。

### PB-4 — 准度条一律按 Normal 窗口分档；trace/connection 的接触时刻被当成输入偏差：**部分确认**

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/AccuracyBarView.cs:41`、`:101-112`
- **证据**：
  ```csharp
  // AccuracyBarView.cs:41-46（只在 Create 时取一次 Normal 窗口）
  var window = LiveConfig.GetJudgeWindow(JudgeFrameType.Normal);
  bar._edges[0] = window.PerfectAfterJudgeTime * 1000f;
  ...
  bar._edges[4] = bar._edges[3] + 1000f / 60f;
  ```
  ```csharp
  // LiveConfig.cs:430-439：每种判型有独立窗口，且乘 PracticeWindowScale
  var window = noteTypeJudgeData.JudgeTimes.TryGetValue(type, out var judgeTimeData) ? judgeTimeData : noteTypeJudgeData.JudgeTimes[JudgeFrameType.Normal];
  float scale = PracticeWindowScale;
  ```
  `JudgeFrameType` 共 19 种（`Normal_Critical`、`Flick`、`Long_End`、`Friction*`…，见 `JudgeFrameType.cs:3-24`），而 `Record` 对所有判型都用同一组 Normal 边界：
  ```csharp
  // AccuracyBarView.cs:106-110
  float ms = (sample - note.MusicScoreInfo.time) * 1000f;
  int bin = 4 + Math.Sign(ms) * Band(ms);
  ```
- **确认部分**：
  1. 分档与配色只认 Normal 窗口，Critical/Flick/长条尾一律按 Normal 计——代码确定。
  2. **练习/段位变速下必然过时**：`PracticeWindowScale` 在每次变速时被改写（`SoloLiveController.PracticeTransport.cs:24`、`SoloLiveController.cs:597`），`GetJudgeWindow` 会乘它；而 `AccuracyBarView` 的 `_edges` 只在 `Create` 时快照一次，变速后不再刷新。这条比 peer 原文更强。
  3. trace/connection 被计入：`ConnectionNote.cs:164` `TimingSample ??= MusicScoreInfo.time + OffsetJudgeTime;`、`FrictionLongNote.cs:98` `TimingSample ??= now`，而 `Record` 只排除 `None/Auto/Pass/Miss`，因此接触型音符的偏移也进入分布。
- **无法静态确认的部分**：「颜色与实际判定不符」的幅度取决于 master judge data（`noteTypeJudgeData.JudgeTimes` 是按曲包资源加载的，我读不到该数据）；如果各判型窗口实测相同，则只是「口径不对」而非「颜色错」。
- **触发**：判定一颗 Critical/Flick/长条尾；或练习模式把速度从 1x 调到 0.5–2x 之后再看准度条。
- **置信度**：中高（代码路径高；视觉差异幅度中）。
- **建议**：`Record` 里用 `LiveUtility.GetINoteToJudgeFrameType(note)` 取真实判型窗口；`_edges` 在 `PracticeWindowScale` 变化或 `Record` 时按需重算。

### PB-5 — 炫光舞台动态模式每帧额外完整渲染一次相机，并重复调用 `DisableMovieMode` 和 `VideoPlayer.Stop`：**部分确认**

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/Background2DView.cs:307-318`、`:422-459`
- **证据**：
  ```csharp
  // :307-318 Update()
  if (!_stageMoving || _stagePaused || _stageMaterial == null) return;
  _stageClock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
  _stageMaterial.SetFloat(_stageTimeId, _stageClock);
  RenderStage();                       // → _composition == null 时走 RenderJacketBackground()
  ```
  ```csharp
  // :437-451 RenderJacketBackground()
  DisableMovieMode();
  _baseController?.EnsureBackgroundTextureSizeForCurrentScreen();
  jacketCamera.targetTexture = _baseController?.BackgroundTexture;
  jacketCamera.enabled = true;
  jacketCamera.Render();
  jacketCamera.enabled = false;
  ```
- **确认部分**：动态舞台在「商店舞台 + 无材质包场景」路径（`TrySetupStage` → `TrySetupComposition` 返回 false → `SetupJacket()`）下，每帧执行一次完整相机 `Render()` 到 `BackgroundTexture`，并每帧调用 `DisableMovieMode()`（其中含 `SetActive(false)` 若干次）。
- **不成立部分**：同路径下 `VideoPlayer.Stop` **不可达**——`StopMovie()` 有 `if (_videoPlayer != null)` 保护（`:779-782`），而该路径的 `_videoPlayer` 恒为 null（`TrySetupMovie` 在创建 `VideoPlayer` 之前的 `:464`/`:469` 就已返回 false）。只有「同一实例先成功进过 mv_2d 再退回舞台」时才可能，而 `OnMovieError` 走的是 `SetupStaticBackground`（不经过这里）。
- **触发**：设置里开启背景动态 + 购买并使用商店舞台 + 未安装材质包背景。
- **影响**：每帧多一次全屏相机渲染（含排序、精灵遮罩、`SortingGroup.UpdateAllSortingGroups`），是移动端可观的 GPU/CPU 固定开销；纯表现，不影响判定。
- **置信度**：高（代码路径确定；开销占比需真机 profiling）。
- **建议**：把舞台渲染收进一个常驻相机（只在尺寸变化时重建 RT 之外不做一次性 `Render()`），或改用每帧直接写材质参数让主相机画（现在舞台本就是 shader 动画，多这一次烘焙只为得到静态底图）。

### PB-6 — 谱面视频播放失败时直接退回静态背景，跳过了玩家选的商店舞台：**确认**

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/Background2DView.cs:567`；对照 `:102`、`:108`
- **证据**：
  ```csharp
  // :559-568 OnMovieError
  Debug.LogWarningFormat("2DMV playback failed. url:{0} error:{1}", ...);
  SetupStaticBackground();          // ← 只建内置/材质包静态背景 + SetupJacket，完全不看 LiveStages
  ```
  ```csharp
  // :102-113 OnLoad —— LiveStages.Find 全文件只有这一处使用
  LiveStage stage = LiveStages.Find(_baseController?.Settings?.LiveBackgroundId);
  if ((_skin == null || _skin.PreferVideo) && TrySetupMovie()) return;
  if (stage != null && TrySetupStage(stage)) return;
  SetupStaticBackground();
  ```
- **触发**：2DMV 谱面视频在设备上解码失败（编码不支持、文件损坏、`File.Exists` 通过但 `Prepare` 报错）。
- **影响**：玩家花钱买的商店舞台在该局直接不出现，退回默认背景；且失败回退不可逆（不会重试）。表现问题，但有付费可见性维度。
- **置信度**：高。
- **建议**：`OnMovieError` 里复用 `OnLoad` 的舞台分支（`LiveStages.Find` + `TrySetupStage`），再退回静态背景。

### PB-7 — 局中切换音频设备后，正在按住的长条循环音一直无声，直到松手：**确认**

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Audio/NoteAudioBus.cs:546-555`（`AudioChanged`）；`Assets/Game/Runtime/OpenSekai.Game/Live/View/LongTapEffectView.cs:236`、`:255-258`
- **证据**：
  ```csharp
  // NoteAudioBus.cs:549-555
  private void AudioChanged(bool deviceChanged)
  {
      StopAll();                 // ← 把所有正在播放的 note playback 标 Stopped（含 loop 的持续音）
      _pcm = new();
      _rate = AudioSettings.outputSampleRate;
      if (_source != null && !_source.isPlaying) _source.Play();
  }
  ```
  ```csharp
  // LongTapEffectView.cs:236 / :255-258 —— 重新起音只在 SoundRequested 被清掉后
  if (!_autoplay && note.State != NoteState.Done && !pair.SoundRequested) { ... PlayHoldLoop(cue); }
  if (note.State == NoteState.Release || ...) { pair.StopSound(); }   // 只有这里会清 SoundRequested
  ```
- **触发**：插/拔耳机、蓝牙音频连接或断开、系统切换输出设备（Android 上频繁），此刻有长条正被按住。
- **影响**：持续音被 `StopAll` 打断后不会重建（`SoundRequested` 仍为 true），要等这条长条松手再按才恢复；中途换设备的长条整段静音。手动按下后 `LiveConfig.HasVisualLatency` 等路径不补发。
- **置信度**：高（两个条件都在代码里，无需实测即可确定；只有「设备切换回调在真机上确实触发」需真机确认）。
- **建议**：`AudioChanged` 里停一次之后让 `LongTapEffectView` 重新起音（例如暴露一个「音频管道已重建」事件并清 `SoundRequested`），或循环音不在设备切换时 Stop 而只重建 PCM。

### PB-8 — `LocalLogs` 每次 Flush 都把整个文件重写一遍，开销随保留行数（上限 10 万行）增长：**确认**

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Diagnostics/LocalLogs.cs:78-96`（`SystemLogFile.Flush`）、`:197`（500ms 定时器）
- **证据**：
  ```csharp
  // LocalLogs.cs:82-89
  snapshot = _lines.ToArray();
  _dirty = false;
  try { AtomicFile.Write(_path, temp => File.WriteAllLines(temp, snapshot)); }
  ```
  ```csharp
  // LocalLogs.cs:197
  _timer = new Timer(_ => TryFlush(file), null, 500, 500);
  ```
  每次新行入队、以及队列满后每行都会 `_dirty = true`（`:54-62`），所以达到上限后**每 500ms 必定整文件重写**一次。
- **触发**：日志行数达到 `LineLimit`（默认 2000，面板可调到 100000）且持续有新日志（Live 里有 `LiveTrace`、`FrameSpans` 等输出）。
- **影响**：每次 flush 是 O(保留行数) 的全量 `ToArray()` + 临时文件写入 + 原子替换；10 万行级别是每半秒几 MB 的写放大，与「开销随保留行数增长」一致。
- **补充**：这条比原文更精确的地方是——`Flush()` 主要在 **Timer 线程**上跑（`TryFlush`），所以不是直接的帧内卡顿；但 `Size()`/`Read()`/`SetLimit()` 会在主线程（日志面板刷新）同步触发同一次全量重写，那一侧才是主线程风险。
- **置信度**：高。
- **建议**：改成追加写 + 截断/滚动（保留行数上限用「超过时整体压缩一次」而不是每次全写）；或把 `Size()` 换成缓存字节数以免主线程触发重写。

---

## 我方独有（peer/B.md 未覆盖）的 12 条

以下条目会交给对方复核；级别与位置照 `.review/findings/B-r1.md`。

| # | 级别 | 标题 | 位置 |
|---|---|---|---|
| 1 | P2 | 拍档音符 SE 去重被移除，同帧两次命中音叠成 +6dB | `Live/View/TapEffectView.cs:488`、`:516`、`:407` |
| 2 | P2 | 暂停/切后台后 2DMV 只「继续播放」，不按音乐时间重定位 | `Live/View/Background2DView.cs:371`、`:343` |
| 3 | P2 | `NoteSampleMixer` 的 `[BurstCompile]` 完全不生效，混音热循环仍是非向量化 IL | `Audio/NoteSampleMixer.cs:11`、`:94` |
| 4 | P2 | 暂停时命中粒子只在「有材质包皮肤且绑定过贴图」时才会停 | `Live/View/LiveFrontView.cs:494`、`Live/View/LiveHitEffectSkin.cs:50` |
| 5 | P2 | native connector 长条永不从描边列表移除，`PrepareMesh` 每帧重扫全表 | `Live/View/NoteLineView.cs:159`、`:202`、`:261` |
| 6 | P2 | 后台恢复时音频回退到 OS 停声点，但视图与视频不回退 | `Platform/CriWare/CriAtomShim.cs:1429`、`Live/View/Background2DView.cs:371` |
| 7 | P3 | `LiveBackgroundComposition` 整台复制参考相机，可能产生隐藏的第二 AudioListener | `Live/View/LiveBackgroundSkin.cs:78` |
| 8 | P3 | 商店舞台地板一次性复制内置背景缩放，分辨率变化后不再覆盖屏幕 | `Live/View/LiveBackgroundSkin.cs:124`、`Live/View/LiveFrontView.cs:587` |
| 9 | P3 | `TapEffectView.Clear()/Dispose()` 不停正在播放的命中特效 | `Live/View/TapEffectView.cs:165`、`Live/View/LiveFrontView.cs:509` |
| 10 | P3 | `AccuracyBarView` 被 `Remove()` 后 `_accuracyBar` 未置空 | `Live/View/LiveFrontView.cs:243`、`:527`、`:751` |
| 11 | P3 | `NumberView.SetHudSkin` 第二次调用被静默忽略（prefix 不更新） | `UI/NumberView.cs:83` |
| 12 | P3 | 暂停不冻结基于 `Time.deltaTime` 的特效/连击动画 | `Live/View/ComboView.cs:271`、`Animation/ParticleSystemController.cs:155` |

**同文件不同缺陷的说明（防重复记账）**：peer `PB-4` 与我方第 10 条都在 `AccuracyBarView`/`LiveFrontView`，但 `PB-4` 是「分档口径用错窗口」，我方第 10 条是「`Remove()` 后字段未置空、后续 `Retry/FadeOut` 访问已销毁对象」，两者根因与修法都不同，不应合并。peer `PB-5` 与我方第 8 条都在舞台，但一个是每帧相机渲染开销，一个是地板缩放不跟随分辨率。

---

## 限制与未读

- 判据只用 HEAD 源码；master judge data（`noteTypeJudgeData.JudgeTimes`）与材质包数据读不到，因此 `PB-4` 的「颜色与实际判定不符」幅度只能给到「口径确定不对、幅度未知」。
- prefab 不可见（`Live/View/FrontUIView`、`Live/View/Background2DView`），因此我无法确认 `jacketCamera` 上是否真挂了 AudioListener（我方第 7 条仍为低置信度）。
- `VideoPlayer` 在 Android 上的 Freerun 时钟行为、`AudioSettings.OnAudioConfigurationChanged` 在真机上的触发时机，均只能按代码语义判定，未实测。
- peer 原文后 7 条无标题、无位置，我按语义回到源码定位（`LiveViewExt`、`NoteAudioBus`、`AccuracyBarView`、`Background2DView`、`LocalLogs`），若对方的原意指向别处，请以对方的位置为准并回指。
- `LocalLogs.cs` 不在本轮模块 B 的文件清单内（清单只到 `Shared/Audio/PackageAudio.cs`），我按「未覆盖条目一律回源码复核」的要求照做了，但请转给模块 B 之外的负责人处置。
