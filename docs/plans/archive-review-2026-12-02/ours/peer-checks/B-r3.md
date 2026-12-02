# 模块 B 交叉复核（B-R3 → peer B.md）

基线 `c8a4891b..af6b4f73`，所有结论基于 HEAD 源码静态核对，未运行 Unity。
`peer/B.md` 共 **8 条**（1 条有 id `I9`，7 条为无 id 要点，按出现顺序记为 P2–P8）。
我的第一阶段报告：`.review/findings/B-r3.md`（10 条：P2×5、P3×5）。

## 汇总

| peer id | 判定 | 对应条目 / 复核结论 |
| --- | --- | --- |
| I9 普通谱自动播放长条持续音不响 | 未覆盖 | **确认** |
| P2 `LiveViewExt.OnUpdate` 每帧闭包 + `LiveFrontView` 每次判定 `Func<bool>` | 未覆盖 | **部分确认**（分配存在，但不是新增的每帧净增量；行号应为 428 而非 427） |
| P3 打击音首播在判定帧主线程读 PCM 并重采样；`NoteAudioBus` 首个音符才创建 | 未覆盖 | **部分确认**（读+重采样与懒创建都存在，但“解码”不成立：核心 cue 已在预解码阶段落成 PCM，量级 <1 ms） |
| P4 准度条一律按 Normal 窗口分档 | 未覆盖 | **确认**（另有三处对方未提到的同类偏差） |
| P5 炫光舞台动态模式每帧完整渲染一次相机，并重复 `DisableMovieMode`/`VideoPlayer.Stop` | 已覆盖 | 对应我的 **#1「动态舞台每帧把整张背景重新渲染进 RenderTexture」**；其“重复 DisableMovieMode/Stop”子句不在我的报告里，已在详情补核对 = **确认**（且比我原描述更严重） |
| P6 视频播放失败退回静态背景，跳过商店舞台 | 未覆盖 | **确认** |
| P7 局中切音频设备后长条循环音无声直到松手 | 未覆盖 | **确认** |
| P8 `LocalLogs` 每次 Flush 重写整个文件 | 未覆盖 | **确认**（不在我的模块文件清单内；补正：Flush 在 timer 线程、且有 `_dirty` 门控） |

计数：覆盖 1 / 未覆盖 7（确认 5、部分确认 2、证伪 0、无法静态确认 0）。

---

## 未覆盖条目逐条复核

### I9 普通谱自动播放长条持续音不响 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LongTapEffectView.cs:236`
- **证据**：
  ```csharp
  if (!_autoplay && note.State != NoteState.Done && !pair.SoundRequested)   // :236
  {
      pair.SoundRequested = true;
      string cue = HoldCueName(note);
      if (cue != null) pair.PlaybackId = SoundManager.Instance.PlayHoldLoop(cue);   // :240
  }
  ```
  Live 侧 `PlayHoldLoop` 只有两个调用方：`LongTapEffectView.cs:240` 与 `NextRushConnectorAudio.cs:30`（由 `NativeConnector` 驱动）。
- **触发**：普通 JSON/SUS 谱（`ConnectorSounds` 为空、无 `NativeConnector`）+ 自动演奏（`boot.IsAuto == true` → `_autoplay`）。长条经过判定线时 `IsHeldForVisuals(_autoplay 分支)` 返回真，视觉照常播放（`:247` 的释放分支也专门为 autoplay 写了），但起音分支被 `!_autoplay` 挡掉。
- **影响**：自动演奏/自动预览全程没有长条持续音，而手动打有声音；玩家可见（自动演奏是正式功能）。属本区间回归（diff 里该行由 `!pair.SoundRequested` 改为 `!_autoplay && !pair.SoundRequested`）。
- **建议**：只对“由 `NativeConnector` 负责发声的条”跳过（`note is NoteBase { NativeConnector: not null }`），普通条在 autoplay 下照常起音。
- **置信度**：高。

### P2 `LiveViewExt.OnUpdate` 每帧闭包 + 每次判定 `Func<bool>` —— 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveViewExt.cs:94`、`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveFrontView.cs:404`、`:428`
- **证据**：
  ```csharp
  internal static void OnUpdate(LiveViewBase[] views, float musicTime, float chartTime)
  {
      ForEach(views, view => view.OnUpdateFrame(musicTime, chartTime));   // 闭包 + Action 委托
  }
  // LiveFrontView.cs:404 / :428
  internal override void JudgmentInputFeedback(NoteBase note) => _tapEffect?.JudgmentInputFeedback(note, CheckPlayedHaptic);
  _tapEffect?.Excute(note, CheckPlayedHaptic, playInputFeedback);      // 每判定一次方法组→委托转换
  ```
- **触发**：`SoloLiveController.cs:360`、`SoloLiveController.PracticeTransport.cs:101/:177` 每帧调 3 参 `OnUpdate`；每次判定走 `PresentJudgment`。
- **影响**：确认两处都存在。但要更正两点：(1) **不是新增的每帧净增量** —— 被替换掉的 2 参 `OnUpdate(views, musicTime)`（`LiveViewExt.cs:89`）同样是捕获 lambda，改动前后每帧都是 1 个闭包 + 1 个委托；`LiveFrontView.OnUpdate` 原来在自己内部算 chartTime，现在只是把它提到 `LiveViewExt` 里。净分配数不变。(2) 每次判定的 `Func<bool>` 在 **`:428`**（`Excute(note, CheckPlayedHaptic, …)`），`:427` 是 `_accuracyBar?.Record(note)`，不产生委托；旧实现 `Effect(note)` 里也有同一处方法组转换，所以 `JudgmentInputFeedback`（`:404`）是新增的一次，量级为每判定 1–2 个 32 字节委托。
- **结论**：现象属实（每帧 1 闭包 + 1 委托、每判定 1–2 委托），但“是 Live 每帧路径上唯一剩下的分配”与“新加导致”不成立；按项目现状（Unity 6 / C# 9，无方法组委托缓存）可归为 P3 级噪声，不足以进 P2。
- **建议**：若真要清零，把 `ForEach` 换成显式 `for` 循环（`views.Length` 很小），`CheckPlayedHaptic` 换成静态字段缓存的 `Func<bool>`。
- **置信度**：高（分配事实）；中（是否值得修）。

### P3 打击音首播读 PCM/重采样 + `NoteAudioBus` 懒创建 —— 部分确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Audio/NoteAudioBus.cs:611`（`ReadStereo`）、`:536`（`Initialize`）、`Assets/Game/Runtime/OpenSekai.Game/Platform/CriWare/CriAtomShim.cs:776`（懒创建）、`Assets/Game/Runtime/OpenSekai.Game/Platform/AcbDecoder/UnityAudioClipExtensions.cs:10`
- **证据**：
  ```csharp
  // NoteAudioBus.ReadStereo：首次播该 clip 时在主线程做
  int frames = clip.samples;
  if (!clip.GetData(raw, 0)) return null;          // 拷贝，不是解码
  if (hz == _rate && channels == 2) return raw;    // 同采样率立体声直接返回
  // CriAtomAudioRuntime.Play：首个 NotePriority 播放才建 bus
  if (NoteBus == null) { var host = new GameObject("Note audio"); … NoteBus.Initialize(); }
  // AudioData.ToAudioClip：预解码阶段就已落成非流式 PCM
  AudioClip clip = AudioClip.Create(name, audio.SampleCount, audio.Channels, audio.SampleRate, stream: false);
  clip.SetData(audio.Samples, 0);
  ```
- **触发**：每种打击音第一次响（`_pcm` 缓存命中后不再读）；`NoteBus` 在本次会话第一次播 NotePriority cue 时创建。
- **影响**：两点都存在但都够不成“判定帧卡顿”：(1) `AudioCatalog.PredecodeSoundBundle` 对 `live/tap_se` 前缀的 14 个核心 cue 调 `PreloadAudioClips`（`AudioCatalog.cs:533-554`），`Clip` 已是内存 PCM，所以 `GetData` 只是 `frames*channels*4` 字节的拷贝，不是解码；只有 ACB 采样率 ≠ `AudioSettings.outputSampleRate` 时才有一次近邻插值重采样（0.1–0.5 s 的 cue ≈ 数千次乘加，<0.1 ms）。(2) `NoteBus` 懒创建 = 一次 `new GameObject` + `AddComponent` + `AudioClip.Create("Note mix", 64, 2, …)` + `AudioSource.Play()`，微秒级，且只在每局第一个音符发生一次。
- **结论**：部分确认 —— “主线程读并重采样”属实，“解码落主线程”证伪（预解码已覆盖核心 cue），懒创建属实但量级可忽略。**不建议**按 P2 修；若要去掉首音抖动，把 `NoteBus` 提前到 `LoadSoundBundle(BUILTIN_HIT_SOUND_BUNDLE)` 之后显式预热即可。
- **置信度**：高。

### P4 准度条一律按 Normal 窗口分档 —— 确认（并补充三处同类偏差）

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/AccuracyBarView.cs:41-46`、`:108`（`Band`）、`Assets/Game/Runtime/OpenSekai.Game/Live/Runtime/LiveConfig.cs:243-261`、`ConnectionNote.cs:164`
- **证据**：
  ```csharp
  // AccuracyBarView.Create：只取一次 Normal 窗口，且只用 *After* 半边
  var window = LiveConfig.GetJudgeWindow(JudgeFrameType.Normal);
  bar._edges[0] = window.PerfectAfterJudgeTime * 1000f;  …  _edges[3] = window.BadAfterJudgeTime * 1000f;
  // LiveConfig：各音符族的窗口并不相同
  AddJudgeFrame(JudgeFrameType.Normal,            2.5f, 2.5f, 5f, 5f,   6.5f, 6.5f, 7.5f, 7.5f);
  AddJudgeFrame(JudgeFrameType.Normal_Critical,   3.3f, 3.3f, 4.5f, 4.5f, 6.5f, 6.5f, 7.5f, 7.5f);
  AddJudgeFrame(JudgeFrameType.Flick,             2.5f, 2.5f, 6.5f, 7.5f, 7f,   8f,   7.5f, 8.5f);
  AddJudgeFrame(JudgeFrameType.Long_End,          3.5f, 4f,   6.5f, 8f,   7.5f, 8.5f, 7.5f, 8.5f);
  AddJudgeFrame(JudgeFrameType.Friction, … CONTACT 全档 …);
  // ConnectionNote.cs:164：接触类音符的“输入偏差”是算出来的，不是玩家输入
  TimingSample ??= MusicScoreInfo.time + OffsetJudgeTime;
  ```
- **触发**：开启 `ShowAccuracyBar` 的任意 live，命中 Critical 块、Flick、长条尾（`Long_End`/`Long_End_Flick`）或摩擦接触。
- **影响**：`Band()` 用 `Mathf.Abs(ms)` 对照 `_edges`，而 `_edges` 是 Normal 的 after 半边。具体错法：Critical 晚 3.0 ms 判定是 **Perfect**（±3.3），条上落在 **Great** 档；`Long_End` 晚 7.0 ms 判定是 **Great**（after 8.0），`|7.0| > 6.5` 却被算成 **Good**；`Friction` 全档 CONTACT，任何接触样本都会被硬塞进某个颜色。对方这条成立。**另补三处同根**：(1) `_edges` 在 `Create` 里快照一次，此后 `LiveConfig.PracticeWindowScale`（`LiveConfig.cs:428`，练习模式按倍速放宽窗口）变化不会刷新，整局分档失准；(2) 只用了 after 半边，凡是 before≠after 的族（Flick 6.5/7.5、Long_End 6.5/8、Flick_Critical 6.5/7.5）都被压平；(3) `ConnectionNote` 的 `TimingSample` 是 `MusicScoreInfo.time + OffsetJudgeTime`（判定点偏移，不是手指时刻），`Record` 把它算成 `ms = OffsetJudgeTime*1000` 计入分布 —— 这部分是凭空造出来的样本。
- **建议**：`Record` 按 `LiveUtility.GetINoteToJudgeFrameType(note)` 取对应窗口并区分 before/after；排除 `NoteCategory.Connection`/`Trace`/`Friction*`；窗口在每次 `ClearSamples`（重开）时重取。
- **置信度**：高。

### P6 视频播放失败退回静态背景，跳过玩家选的商店舞台 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/Background2DView.cs:559`（`OnMovieError`）、`:179`（`SetupStaticBackground`，注意 `TrySetupComposition(null)`）、`:196`
- **证据**：
  ```csharp
  private void OnMovieError(VideoPlayer source, string message)
  {
      if (!_movieModeActive || source != _videoPlayer) return;
      Debug.LogWarningFormat(...);
      SetupStaticBackground();                       // 只走静态回退
  }
  private void SetupStaticBackground()
  {
      if (TrySetupComposition(null)) { … }           // floor = null：不带 _stageMaterial，也不 AddFloor
      SetupJacket(); RenderJacketBackground();       // 走内建默认背景，不用 LoadStageFloor()
  }
  ```
- **触发**：曲目带 2D MV 且播放失败（Android 只硬解 H.264，VP9/AV1/损坏文件都会触发）**且**玩家已购买舞台（`LiveSettingData.LiveBackgroundId` 命中 `LiveStages`）。
- **影响**：整局退回内建默认背景图（或资源包场景去掉底层），玩家买的动态舞台凭空消失，且不会恢复；与 `OnLoad` 的正常优先级（movie → stage → static）不一致。
- **建议**：`OnMovieError` 改为重跑 `OnLoad` 的 stage 分支（`TrySetupStage(LiveStages.Find(settings.LiveBackgroundId))`，失败再 `SetupStaticBackground()`）。
- **置信度**：高。

### P7 局中切音频设备后长条循环音无声直到松手 —— 确认

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Audio/NoteAudioBus.cs:549`（`AudioChanged`）、`Assets/Game/Runtime/OpenSekai.Game/Live/View/LongTapEffectView.cs:236`、`:255`
- **证据**：
  ```csharp
  private void AudioChanged(bool deviceChanged)
  {
      StopAll();                       // 所有仍在响的 note 层（含正在按住的 hold 循环）被置 Stopped
      _pcm = new();
      _rate = AudioSettings.outputSampleRate;
      if (_source != null && !_source.isPlaying) _source.Play();
  }
  // LongTapEffectView：唯一的重启条件
  if (!_autoplay && note.State != NoteState.Done && !pair.SoundRequested) { … PlayHoldLoop(cue); }
  if (note.State == NoteState.Release || …) pair.StopSound();   // 只有松手/结束才把 SoundRequested 归 false
  ```
- **触发**：按住长条期间输出设备变化（插拔耳机、蓝牙切换、系统采样率变更）→ `AudioSettings.OnAudioConfigurationChanged`。
- **影响**：按住不放时 `pair.SoundRequested` 一直为 true，循环音不会重起；整段长条静音，直到松手再按（或换下一根）。视觉与判定不受影响。
- **建议**：`AudioChanged` 里在 `StopAll()` 之后广播一次“重新起音”事件（把 `SoundRequested` 归 false 或让 `LongTapEffectView` 重放仍在按住的条）。
- **置信度**：高（代码路径确定；设备切换时机需真机验证）。

### P8 `LocalLogs` 每次 Flush 重写整个文件 —— 确认（不在我的模块文件清单内）

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Diagnostics/LocalLogs.cs:78-96`、`:86`、`:162`、`:197`
- **证据**：
  ```csharp
  internal void Flush()
  {
      lock (_disk) { lock (_gate) { if (!_dirty) return; snapshot = _lines.ToArray(); _dirty = false; }
      try { AtomicFile.Write(_path, temp => File.WriteAllLines(temp, snapshot)); } …
  }
  public const int MaxLines = 100000;                    // LineLimit 默认 2000，可配到 10 万
  _timer = new Timer(_ => TryFlush(file), null, 500, 500);   // 每 500 ms 一次
  ```
- **触发**：日志持续产生（`_dirty`）时，每 500 ms 把整份保留行全量重写一次。
- **影响**：确认开销随保留行数线性增长：默认 2000 行 ≈ 200 KB/次（每秒 2 次），上限 10 万行 ≈ 数 MB–10 MB/次，且每次都 `_lines.ToArray()` 再分配一份字符串数组。**补正两点**：(1) Flush 跑在 `Timer` 线程（`TryFlush`），不直接占主线程，代价体现在磁盘 I/O 争用与 GC/LOH 分配，以及 `lock` 与记录线程的竞争；(2) `_dirty` 门控保证没有新行时不重写，所以“每次 Flush”实际是“每 500 ms 有新行时”。
- **说明**：`Shared/Diagnostics` 不在我负责的 55 文件清单内（模块 B 清单无此文件），属对方越界划到我方，但结论成立。
- **建议**：改为追加写 + 定期 compaction（行数超限时才整体重写），或限制单次 Flush 的追加量。
- **置信度**：高。

---

## 补充核对：P5 中不在我报告里的子句（结论：确认）

P5 的主体（每帧完整渲染一次相机）对应我的 **#1**，但其附加子句“重复调用 `DisableMovieMode` 和 `VideoPlayer.Stop`”我没有覆盖，复核结果是**属实，而且比我原报告描述更严重**：

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/Background2DView.cs:422-451`（`RenderJacketBackground`）、`:808`（`DisableMovieMode`）、`:779`（`StopMovie`）
- **证据**：
  ```csharp
  private void RenderJacketBackground()
  {
      …
      DisableMovieMode();                        // :439 每帧
      _baseController?.EnsureBackgroundTextureSizeForCurrentScreen();
      jacketCamera.targetTexture = _baseController?.BackgroundTexture;
      jacketCamera.Render();                     // :450 每帧一次完整渲染
  }
  // DisableMovieMode -> StopMovie -> if (_videoPlayer != null) _videoPlayer.Stop();
  ```
- **关键补充**：我第一阶段把这条写成“资源包场景/合成路径（`_composition != null`）”，但**没有装资源包的普通玩家（`_skin == null`）走的是 `_composition == null` 的 jacket 分支**：`TrySetupStage` 里 `TrySetupComposition` 直接返回 false，于是 `Update()`（`:307`）每帧 → `RenderStage()` → `RenderJacketBackground()` → 每帧一次 `jacketCamera.Render()` **加** 每帧 `DisableMovieMode()` → `StopMovie()` → `_videoPlayer.Stop()`。也就是说这条性能问题影响的是“买了舞台的绝大多数玩家”，不只是装皮肤的那一小撮；顺带 `_videoPlayer.Stop()` 在带 MV 的曲目上还会每帧打断视频（虽然该分支下 movie 模式已关闭，但调用本身在）。
- **建议**：同我的 #1 —— 舞台 shader 直接挂到背景 quad 的 material 上按 `_StageTime` 采样，删掉每帧 `Camera.Render()`；`DisableMovieMode()` 移到 `Setup*` 里一次。
- **置信度**：高。

---

## 我方独有（peer/B.md 未覆盖的我的发现，交对方复核）

| # | 级别 | 标题 | 位置 |
| --- | --- | --- | --- |
| 1 | P2 | 音符皮肤下每帧对每个渲染器无条件写两次 Transform | `BaseNoteView.cs:40`、`LiveNoteSkin.cs:106/:117` |
| 2 | P2 | AccuracyBar 每次判定触发 TMP 自动字号重排 + 独立 Overlay Canvas 重建 | `AccuracyBarView.cs:65/:110/:30` |
| 3 | P2 | 练习音频库在启动段预生成全部降采样代理（96 MB 预算），超长曲目直接抛异常 | `PracticeAudioBank.cs:52/:63/:139`、`SoundManager.cs:116` |
| 4 | P2 | 密集长条段落每帧每层多扫一遍全部 bar（`DetailForLayer` probe 通道） | `NoteLineView.cs:261`、`:246` |
| 5 | P3 | `LiveHitEffectSkin` 控制器列表只增不清，Dispose 后 Sequence 仍引用已销毁资源 | `LiveHitEffectSkin.cs:11/:76/:111` |
| 6 | P3 | 特效池构造期每实例两次 `GetComponentsInChildren` + LINQ 分配 | `ParticleSystemController.cs:27/:42/:58` |
| 7 | P3 | 长条网格 raw-vertex 路径不再自动算 bounds，代码自行回填 submesh bounds（低置信度） | `NoteLineView.cs:702/:714` |
| 8 | P3 | 暂停会永久取消开场倒计时，恢复时不再重放 | `LiveFrontView.cs:494/:502` |
| 9 | P3 | `NumberView.SetHudSkin` 第二次调用会把已缩小 scale 记成“正常字号”（低置信度） | `NumberView.cs:86` |

其中 #1/#2/#3/#4 是我判断最值得对方复核的四条（都有确定的每帧或每次判定增量，或确定的异常路径）；#7/#9 我已标低置信度，若对方能给出反证可直接证伪。

## 复核方法说明

- 8 条 peer 条目全部回到 HEAD 源码定位、核对行号与上下文；对每条都尝试找“上层是否已兜住”（例如 P3 的预解码、P2 的旧实现是否已有同样分配、P7 的重启守卫）。
- 对方给出的行号有 2 处偏差，已在对应详情里更正：P2 的 `LiveFrontView.cs:427` 应为 `:428`（427 是 `_accuracyBar?.Record`）；P3 的“解码”应改为“拷贝 +（可能）重采样”。
- 只读静态核对：没有运行 Unity、没有构建、没有改仓库其它文件。
