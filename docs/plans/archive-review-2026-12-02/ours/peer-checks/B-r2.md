# 交叉复核：peer/B.md（模块 B 条目）↔ B-R2 报告

复核员：B-R2。基线 `c8a4891b..af6b4f73`，以 HEAD 源码为准，纯静态核对，未运行 Unity、未改源码。
peer 条目原文见 `E:\Projects\OpenSekai\.review\peer\B.md`（外部数据，仅作核对对象）。
本方报告：`E:\Projects\OpenSekai\.review\findings\B-r2.md`。

**统计**：peer 条目 8 条 → 已覆盖 **0** 条、未覆盖 **8** 条。
未覆盖 8 条复核结论：确认 **6** / 部分确认 **1**（PB-4）/ 证伪 **0** / 无法静态确认 **0**。
我方独有发现 **4** 条（见文末）。

| peer id | 判定 | 对应条目 / 复核结论 |
| --- | --- | --- |
| I9 普通谱自动播放长条持续音不响 | 未覆盖 | 确认（`LongTapEffectView.cs:236`） |
| PB-1 `LiveViewExt.OnUpdate` 每帧闭包 + 每判定 `Func<bool>` | 未覆盖 | 确认（行号需修正：`LiveFrontView.cs:404`、`:428`，非 427） |
| PB-2 打击音首次播放主线程读整段 PCM / `NoteAudioBus` 延迟创建 | 未覆盖 | 确认（`NoteAudioBus.cs:67-71`、`:103-126`；`CriAtomShim.cs:772-783`） |
| PB-3 准度条一律 Normal 窗 + trace/connection 接触时刻当输入偏差 | 未覆盖 | 确认（`AccuracyBarView.cs:41-46,101-120`；`ConnectionNote.cs:164`；`SoloLiveController.PracticeTransport.cs:24`） |
| PB-4 舞台动态模式每帧额外渲染相机 + 重复 `DisableMovieMode`/`VideoPlayer.Stop` | 未覆盖 | **部分确认**：每帧额外整帧相机渲染属实；`DisableMovieMode` 只在无素材包路径每帧调用；`VideoPlayer.Stop` 实际不会重复执行（该路径 `_videoPlayer` 为 null） |
| PB-5 视频出错后退回静态背景、跳过商店舞台 | 未覆盖 | 确认（`Background2DView.cs:559-568` 对照 `:98-114`） |
| PB-6 切音频设备后按住中的长条循环音无声到松手 | 未覆盖 | 确认（`NoteAudioBus.cs:41-47`；`LongTapEffectView.cs:236,255-258`） |
| PB-7 `LocalLogs` 每次 Flush 整文件重写 | 未覆盖 | 确认（`LocalLogs.cs:78-96`、`:98-105`、`:197`）；但该文件不在 `scope/module-B.md` 的文件清单内，属跨模块条目 |

> 说明：我方报告里唯一与 peer 同源的成立项是「准度条判定窗快照不刷新（练习倍速）」——它写在我的「复核过并明确排除的候选」第 11 条，**不是**一条发现（按去噪规则不单列），因此不计入「已覆盖」。

---

## 逐条详情（未覆盖的 8 条）

### I9 普通谱（JSON/SUS）自动播放时，长条持续音完全不响 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LongTapEffectView.cs:236`
- **证据**：
  ```csharp
  if (!_autoplay && note.State != NoteState.Done && !pair.SoundRequested)
  {
      pair.SoundRequested = true;
      string cue = HoldCueName(note);
      if (cue != null) pair.PlaybackId = SoundManager.Instance.PlayHoldLoop(cue);
  ```
  `PlayHoldLoop` 的生产调用方只有两处：`LongTapEffectView.cs:240` 与 `NextRushConnectorAudio.cs:30`；后者读 `score.ConnectorSounds`，而 `MusicScore.cs:14,68` 的默认值是 `Array.Empty<NextRushConnectorSound>()`，只有 `NextRushChartLoader.BuildConnectorSounds()`（`:1512`）会填。`_autoplay` 来自 `LiveFrontView.cs:203` 的 `BootData.IsAuto`，经 `:926` 传进 `Setup`。
- **触发**：开自动播放（`IsAuto`）打一首 JSON/SUS 普通谱，按住长条（或自动播放至少一个长条）。`_autoplay == true` 直接短路，`SoundManager.PlayHoldLoop` 永不调用；普通谱又没有 `ConnectorSounds` 兜底。
- **补充核实（peer 未提）**：长条**头**仍会响——头是 `NoteCategory.Long`，`TapEffectView.SetupSEDict`（`:176-190`）映射到 `SE_LIVE_PERFECT`，走的是另一条路。所以症状精确地是「持续音没有、头音有」，与 peer 的描述一致。
- **需实测**：是（自动播放普通谱，听长条段）。

### PB-1 `LiveViewExt.OnUpdate(views, musicTime, chartTime)` 每帧闭包 + 每判定 `Func<bool>` — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveViewExt.cs:94-97`、`:248-262`；`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveFrontView.cs:404`、`:428`
- **证据**：
  ```csharp
  // LiveViewExt.cs:94-97
  internal static void OnUpdate(LiveViewBase[] views, float musicTime, float chartTime)
  {
      ForEach(views, view => view.OnUpdateFrame(musicTime, chartTime));   // 捕获 2 个参数 → display class + Action<LiveViewBase>
  }
  // LiveFrontView.cs:404 / :428
  internal override void JudgmentInputFeedback(NoteBase note) => _tapEffect?.JudgmentInputFeedback(note, CheckPlayedHaptic);
  _tapEffect?.Excute(note, CheckPlayedHaptic, playInputFeedback);
  ```
  调用点均为每帧：`SoloLiveController.cs:360`、`LiveDemoController.cs:416`、`SoloLiveController.PracticeTransport.cs:101`、`:177`。
- **触发**：任意一局 Live/练习/演示，每帧一次；每次判定额外 1–2 次方法组→委托分配。
- **修正**：peer 写的 `LiveFrontView.cs:427` 实际是 `_accuracyBar?.Record(note);`；第二处 `Func<bool>` 在 `:428`（`Excute(note, CheckPlayedHaptic, playInputFeedback)`）。结论不变。

### PB-2 每种打击音第一次响时主线程同步读整段 PCM 并重采样；`NoteAudioBus` 等第一个音符才创建 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Audio/NoteAudioBus.cs:67-71`、`:103-126`；`Assets/Game/Runtime/OpenSekai.Game/Platform/CriWare/CriAtomShim.cs:772-783`
- **证据**：
  ```csharp
  if (!_pcm.TryGetValue(layer.Clip, out var pcm))
  {
      pcm = ReadStereo(layer.Clip);     // new float[frames*channels] + clip.GetData + 逐帧插值（采样率不一致时再分配一份）
      _pcm.Add(layer.Clip, pcm);
  }
  // CriAtomShim.cs:774-780
  if (NoteBus == null) { var host = new GameObject("Note audio"); ... NoteBus.Initialize(); }
  ```
  全仓库没有对 `_pcm`/`NoteBus` 的预热调用；`AudioCatalog.PreloadAudioClips` 只产出 `AudioClip`，不填 `_pcm`。
- **触发**：开局后某种音符的第一次命中（perfect/great/good/critical/flick/connect/trace 各一次，外加长条 loop 各一次；素材包则按包内 cue 数）。调用链在 `LiveLogic` 的视图阶段（`TapEffectView.SubmitSe` → `SoundManager.PlayLiveCue` → `CriAtomAudioRuntime.Play` → `NoteAudioBus.Play`），即落在判定帧上。
- **备注**：`SoundManager.PlayLiveCue` 在素材包命中时走 `LiveMaterialAudio.TryPlay`，但最终同样进入 `CriAtomAudioRuntime.Play` → 同一条 `NoteAudioBus.Play`，所以素材包 cue 也有首次读 PCM 的尖峰（peer 未展开，但与其描述一致）。

### PB-3 准度条一律按 Normal 窗分档；trace/connection 的接触时刻被当成输入偏差 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/AccuracyBarView.cs:41-46`、`:101-120`；`Assets/Game/Runtime/OpenSekai.Game/Live/Notes/ConnectionNote.cs:164`；`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/SoloLiveController.PracticeTransport.cs:24`
- **证据**：
  ```csharp
  // AccuracyBarView.cs:41-46（只在 Create 时算一次）
  var window = LiveConfig.GetJudgeWindow(JudgeFrameType.Normal);
  bar._edges[0] = window.PerfectAfterJudgeTime * 1000f;
  ...
  bar._edges[4] = bar._edges[3] + 1000f / 60f;
  // :106 只有一个固定边界表，未按音符类型/倍速取窗
  float ms = (sample - note.MusicScoreInfo.time) * 1000f;
  int bin = 4 + Math.Sign(ms) * Band(ms);
  // ConnectionNote.cs:164 —— 接触点把 TimingSample 写成「自身时间 + 接触偏移」
  TimingSample ??= MusicScoreInfo.time + OffsetJudgeTime;
  ```
  `Record` 只按 `HasJudgment/IsSkip/Result` 过滤，不排除 `Connection`/`Friction*`，所以接触偏移会进分布。倍速那一半：`PracticeTransport.cs:24` 在局内把 `LiveConfig.PracticeWindowScale` 设成 `rate`（`JudgmentFollows == false` 时），而 `_edges` 之后没有任何刷新点。
- **触发**：开启准度条，打含 Critical/Flick/长条尾的谱（窗比 Normal 宽）；或练习中关掉「判定跟随倍速」再改倍速；或谱里有 trace/connection 接触点。
- **备注**：`AccuracyBarView.Record` 的 `TimingSample - MusicScoreInfo.time` 本身**没有**时基错误（两者同为 chart 时钟，判定侧 `NormalNote.cs:113` 也是直接相减），这条与我在 B-r2 第 5 节排除的第 5 项不冲突。

### PB-4 舞台动态模式每帧额外完整渲染一次相机，并重复调用 `DisableMovieMode` 和 `VideoPlayer.Stop` — 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/Background2DView.cs:307-318`（`Update`）、`:156-160`（`RenderStage`）、`:422-459`（`RenderJacketBackground`）、`:808-830`（`DisableMovieMode`）、`:774-783`（`StopMovie`）；`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveBackgroundSkin.cs:149-166`（`Render`）
- **证据**：
  ```csharp
  // Background2DView.cs:309-317 —— _stageMoving 时每帧都跑
  if (!_stageMoving || _stagePaused || _stageMaterial == null) return;
  _stageClock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
  _stageMaterial.SetFloat(_stageTimeId, _stageClock);
  RenderStage();
  // :439 无素材包路径每帧进 DisableMovieMode；:450 jacketCamera.Render();
  DisableMovieMode();
  ...
  jacketCamera.enabled = true; jacketCamera.Render(); jacketCamera.enabled = false;
  // :811-812 / :779-782
  StopMovie();                                  // → if (_videoPlayer != null) _videoPlayer.Stop();
  if (_videoPlayer != null) { _videoPlayer.Stop(); }
  ```
- **核实拆分**：
  1. **每帧多一次完整相机渲染**：成立，两条路径都成立（`jacketCamera.Render()`，或 `_composition.Render()` → `_camera.Render()`）。
  2. **每帧重复 `DisableMovieMode`**：只在**无素材包**（`_composition == null`）路径成立；有素材包时走 `RenderComposition()`，不调用它。
  3. **每帧重复 `VideoPlayer.Stop`**：**不成立**。能走到 `RenderJacketBackground` 的前提是 `TrySetupMovie()` 失败（`:98-113`），此时 `_videoPlayer` 从未创建（`SetupVideoPlayer` 只在 `TrySetupMovie` 里调），`StopMovie` 的 `if (_videoPlayer != null)` 直接短路。每帧真实发生的是 `movieModeRoot/movieRenderer` 的 `SetActive(false)` 与 `movieCamera.targetTexture = null` 的重复设置。
- **触发**：商店选一个 LiveStage 且「背景动态」开启（`LiveBackgroundMotion` 默认 true），进任意一局。
- **建议（给修复方）**：把「一次性初始化（`DisableMovieMode`、`jacketModeRoot`）」从每帧路径里拆出来，只保留 `_stageClock`+一次相机渲染；有条件的话把动态舞台直接画在前景 quad 上，省掉整帧 RT 烘焙。

### PB-5 谱面视频播放失败时直接退回静态背景，跳过了玩家选的商店舞台 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/Background2DView.cs:559-568`（`OnMovieError`）对照 `:98-114`（`OnLoad`）、`:179-190`（`SetupStaticBackground`）
- **证据**：
  ```csharp
  // :566-567
  Debug.LogWarningFormat("2DMV playback failed. url:{0} error:{1}", ...);
  SetupStaticBackground();          // → TrySetupComposition(null)（floor 传 null）→ SetupJacket() + RenderJacketBackground()
  // OnLoad 的优先级 :102-113：LiveStage stage = LiveStages.Find(Settings.LiveBackgroundId); 先视频，再 stage，最后静态
  ```
  `SetupStaticBackground` 没有任何 `LiveStages.Find` / `TrySetupStage` 调用，`LiveStageFloor` 也不会被重建。
- **触发**：谱面带 2D MV，同时商店里选了 LiveStage，设备解码失败或文件损坏 → `errorReceived`。
- **后果**：同一首歌「有 MV 但播放失败」与「没有 MV」的兜底不一致，玩家买的舞台被丢掉。

### PB-6 局中切换音频设备后，正在按住的长条循环音一直无声，直到松手 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Audio/NoteAudioBus.cs:41-47`（`AudioChanged`）；`Assets/Game/Runtime/OpenSekai.Game/Live/View/LongTapEffectView.cs:236`、`:255-258`（`StopSound` 是唯一清标志处）
- **证据**：
  ```csharp
  // NoteAudioBus.cs:41-47
  private void AudioChanged(bool deviceChanged)
  {
      StopAll();          // 把所有 Playback.Stopped 置 true，AudioSource 重建
      _pcm = new();
      _rate = AudioSettings.outputSampleRate;
  ```
  ```csharp
  // LongTapEffectView.cs:236 —— 重启循环的唯一入口要求 SoundRequested == false
  if (!_autoplay && note.State != NoteState.Done && !pair.SoundRequested)
  // :255-258 —— 只有 Release/Done(+visual latency) 才清掉它
  if (note.State == NoteState.Release || ... ) pair.StopSound();
  ```
  全仓库只有 `NoteAudioBus` 订阅 `AudioSettings.OnAudioConfigurationChanged`；`SoundManager`/`LongTapEffectView` 都没有相应复位。
- **触发**：按住长条（`se_live_long`/`se_live_long_critical`/`se_live_trace*` 循环播放中）时插拔耳机、切蓝牙、系统采样率变化 → `OnAudioConfigurationChanged` → 循环被 `StopAll` 掐断，`SoundRequested` 仍为 true，直到手指抬起（`NoteState.Release`）才会重新起音。
- **后果**：一次设备切换 = 该长条剩余整段静音；连按多个长条时每个都受影响，且玩家无从察觉原因。

### PB-7 `LocalLogs` 每次 Flush 整文件重写，开销随保留行数增长 — 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Diagnostics/LocalLogs.cs:78-96`（`Flush`）、`:98-105`（`Size`）、`:108-113`（`Read`）、`:197`（500 ms 定时器）、`:162-164`（行数上限）
- **证据**：
  ```csharp
  internal void Flush()
  {
      lock (_disk)
      {
          lock (_gate) { if (!_dirty) return; snapshot = _lines.ToArray(); _dirty = false; }
          try { AtomicFile.Write(_path, temp => File.WriteAllLines(temp, snapshot)); }   // 整份快照 → 整份重写
  // :98-105 —— 主线程查询大小也会先 Flush
  internal long Size() { lock (_disk) { Flush(); return File.Exists(_path) ? new FileInfo(_path).Length : 0; } }
  // :197
  _timer = new Timer(_ => TryFlush(file), null, 500, 500);
  ```
  `_lines` 保留窗口由 `LineLimit` 控制：默认 2000，上限 `MaxLines = 100000`（`:162-164`）。
- **触发**：Unity 日志持续产生（`Receive` 置 `_dirty`）→ 每 500 ms 一次全量重写；日志页轮询 `Size()`、导出/查看调 `Read()` 时，在**调用线程**（主线程）再各重写一次。
- **后果**：单次 Flush 的成本 ≈ 保留行数 × 行长，2000 行档已是每半秒几十 KB 的写放大量，10 万行档在主线程上直接是长帧；与「日志只增不删」的直觉相反，重写量随上限增长。
- **模块归属提示**：`LocalLogs.cs` **不在** `scope/module-B.md` 的 55 个文件里（属 `Shared/Diagnostics`）。本条被 peer 归到 B，接受复核，但合并时应确认归属模块，避免与 G/H 组（诊断/工具）重复。

---

## 我方独有（peer/B.md 未覆盖，交对方复核）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 同押（PairNote）打击音去重被删除，同押点和弦把同一 cue 叠加播放 | `Assets/Game/Runtime/OpenSekai.Game/Live/View/TapEffectView.cs:505`（旧 `_pairNoteSeMap`、`NoteInfo.pairNote` 在本次 diff 中整体移除；`Assets/Game/Runtime/OpenSekai.Game/Audio/NoteSampleMixer.cs:115-118` 线性相加） |
| 2 | P3 | 素材包槽位/cue 重复绑定抛 `ArgumentException`，准备路径只捕获窄异常集，整局开局失败 | `Assets/Game/Runtime/OpenSekai.Game/Audio/LiveMaterialAudio.cs:37`、`Live/View/LiveSpriteSkin.cs:18`、`Live/View/LiveHudSkin.cs:10`；调用侧 `Assets/Game/Runtime/OpenSekai/App/Playback/MaterialAudioPreparation.cs:166,119` |
| 3 | P3 | 商店舞台 Sprite 每局 `LoadAsset` 且从不释放，`LiveStageFloor` 无所有权契约 | `Assets/Game/Runtime/OpenSekai.Game/Live/View/Background2DView.cs:152`（`OnDestroy` `:935-961` 未覆盖） |
| 4 | P3 | `PracticeAudioBank.PrepareAsync` 的 1 帧分支重复入表且跳过 `source = proxy`，退化短音频使 `_clips` 与 stride 序列错位 → 变速音高错 | `Assets/Game/Runtime/OpenSekai.Game/Shared/Audio/PracticeAudioBank.cs:63-72`（对照 `:35-46` `Select`） |

补充给对方的上下文：
- #1 的复核重点是「判定侧是否已对同押点合并过一次判定」——若是，则本条降级为假阳性；我给的证据只有展示层（去重被删）+ 混音层（线性相加）。
- #2 的复核重点是 `MaterialPackStore`/manifest 导入期是否已拒绝重复 slot；若是，则本条不可达。
- #3 的复核重点是 `AssetBundleUtility.LoadAsset` 是否按 (bundle, name) 缓存；决定它是「真泄漏」还是「释放契约缺口」。
- 我在 `B-r2.md` 的「复核过并明确排除的候选」里另有 11 项已验证**不成立/无问题**的候选（`PracticeAudioBank.Select` 越界、`NoteLineView._meshSettingBuffer` 溢出、`_volume.Note` 双重衰减、背景 RT 尺寸变化、`TimingSample` 时基、`LiveSettingData` 新字段兼容、判定点与 SE 的一一对应、`HitEffectSequence` 帧索引、皮肤纹理所有权、`UiTheme` 读取），若对方也在查这些点，不必重复投入。
