# 模块 B（Live 视图 / 音频 / 特效）——独立审查员 B-R1

审查范围：`c8a4891b..af6b4f73` 的模块 B（55 文件 / 生产 49 文件 / +4157 行），主视角为运行时正确性与状态机（视图-判定解耦、音频与画面延迟通道、暂停/恢复/切后台、对象池配对、OnDestroy 与场景卸载、Android 生命周期、CriAtomShim 语义）。
全部结论均回到源码核对过行号；未运行 Unity、未构建、未改仓库。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
|---|---|---|---|---|
| 1 | P2 | 拍档音符 SE 去重被移除，同帧两次命中音叠成 +6dB | `TapEffectView.cs:488-506`、`:516-520`、`:407-424` | 中 |
| 2 | P2 | 暂停/切后台后 2DMV 只「继续播放」，不按音乐时间重定位，恢复后画面与音乐错位且不会自愈 | `Background2DView.cs:371-387`、`:343-360` | 中 |
| 3 | P2 | `NoteSampleMixer` 的 `[BurstCompile]` 完全不生效，混音热循环仍是非向量化 IL | `NoteSampleMixer.cs:11`、`:94-98` | 高 |
| 4 | P2 | 暂停时命中粒子只在「有材质包皮肤且该预设有贴图绑定」时才会停；默认皮肤下特效继续播完 | `LiveFrontView.cs:494-505`、`LiveHitEffectSkin.cs:50-56`、`ParticleSystemController.cs:88-97` | 中 |
| 5 | P2 | native connector 长条永远不会从描边列表移除，`PrepareMesh` 每帧重扫全表，长号段图表上是每帧固定开销 | `NoteLineView.cs:159-169`、`:202-255`、`:261-272` | 中 |
| 6 | P2 | 后台恢复时音频会按「OS 停声点」回退最多 0.9s，但 `LiveFrontView`/`Background2DView` 的视图时钟与视频都不做同样回退 | `CriAtomShim.cs:1411-1458`、`Background2DView.cs:371-387` | 中 |
| 7 | P3 | `LiveBackgroundComposition` 整台复制参考相机；若参考相机带 AudioListener，会产生隐藏的第二 listener 并让 fallback listener 逻辑误判 | `LiveBackgroundSkin.cs:74-83`、`CriAtomShim.cs:1511-1534` | 低 |
| 8 | P3 | 商店舞台的地板在加载时一次性复制内置背景的变换，分辨率变化后舞台不再覆盖屏幕，而其余视图会重排 | `LiveBackgroundSkin.cs:124-136`、`LiveFrontView.cs:587-597` | 中 |
| 9 | P3 | `TapEffectView.Clear()/Dispose()` 只清 `_lastFrame`，重开一局时上一局仍在播放的命中特效不会被停 | `TapEffectView.cs:165-170`、`LiveFrontView.cs:509-522` | 中 |
| 10 | P3 | `AccuracyBarView` 被 `Remove()` 后 `LiveFrontView._accuracyBar` 未置空，后续 `Retry()/FadeOut()` 会访问已销毁对象 | `LiveFrontView.cs:243`、`:527`、`:751` | 中 |
| 11 | P3 | `NumberView.SetHudSkin` 第二次调用被静默忽略，换皮肤后仍用旧 key 前缀绘制 | `NumberView.cs:83-92` | 中 |
| 12 | P3 | `ComboView`/`HitEffectSequence` 用 `Time.deltaTime` 推进，而暂停不改 `timeScale`，暂停面板下动画继续走 | `ComboView.cs:271-313`、`ParticleSystemController.cs:155-163` | 中 |

**结论：未发现 P0/P1。** 本模块的暂停/后台主链路（`StopNotes` → `NoteBus.StopAll` → AudioSource 播放表、`OnSystemSuspend` 冻结并回 seek、`LiveViewExt.Pause/Resume` 逐视图派发）我逐条走通过，没有找到「暂停后音频不停」「恢复后判定漂移」「视图回写判定」这类阻塞项。下面 1、2、4、6 是真实玩家可见的缺陷，但都限于音画表现，不影响判定与计分。

---

### [P2] 拍档音符 SE 去重被移除，同帧两次命中音叠成 +6dB

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/TapEffectView.cs:488`（`PlaySe`）、`:516`（`SubmitSe`）、`:407`（`SetNoteInfo` 不再记录 `pairNote`）
- **证据**：
  ```csharp
  // TapEffectView.cs:505
  if (mapped != null) SubmitSe(mapped, _noteInfo.noteId, _noteInfo.dspTime);

  // TapEffectView.cs:516
  internal virtual void SubmitSe(string cue, int noteId, double dspTime)
  {
      int requestSequence = LatencyCapture.RecordNoteSe(noteId, cue);
      SoundManager.Instance.PlayIngameSEOneShot(cue, requestSequence, dspTime);
  }
  ```
  diff 中被整段删除的旧实现（`_pairNoteSeMap`，见 `module-B.diff:6406-6443`）会把「同一 `PairNote` 对里的第二次同类别提交」吞掉；新 `SetNoteInfo` 也不再读 `note.PairNote`。
- **触发**：任何带 `PairNote` 的同时押（双击/双手同位）判定同一帧出结果，两颗音符各调一次 `SubmitSe`。
- **影响**：同一条 SE 在同一 DSP 帧被混两遍（约 +6dB、相位重合），同时 `LatencyCapture.RecordNoteSe` 为同一对音符记两条序列。不影响判定与计分，但双击段落的打击音明显偏响。
- **置信度**：中（`PairNote` 仍在 `INote.cs:54`、`NoteBase.cs:420`、`PairNoteLineView` 上使用，说明拍档概念仍在；但我没有逐首统计带 `PairNote` 的谱面占比，所以无法判断影响面）。
- **建议**：把「同 `PairNote` 对只提交一次」的判据加回 `SubmitSe` 的调用点，而不是恢复整个 `_pairNoteSeMap` 状态机。
- **需实测**：是——找一张有同时押的谱面，对比改动前后的打击音响度。

### [P2] 暂停/切后台后 2DMV 只「继续播放」，不按音乐时间重定位

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/Background2DView.cs:371`（`Resume`）、`:343`（`MusicSeek`）、`:741`（`PlayMovieAt`）
- **证据**：
  ```csharp
  public override void Resume(float musicTime)
  {
      _stagePaused = false;
      if (!_movieModeActive || !_movieStarted) return;
      if (_videoPlayer == null || !_videoPlayer.isPrepared) { PlayMovieAt(Mathf.Max(GetInitialMovieStartTime(), musicTime)); return; }
      _videoPlayer.Play();   // 只恢复，不用 musicTime 校正
  }
  ```
  而 `Pause()` 只是 `_videoPlayer.Pause()`；`MusicSeek` 才会 `time = musicTime`。恢复路径从不调用 `MusicSeek`。
- **触发**：2DMV 曲目（`MusicCategory.mv_2d` + 自定义视频）播放中按暂停→继续，或 home 键切后台再回来。
- **影响**：`VideoPlayer.timeReference = Freerun`，暂停期间视频自己的时钟与音频时钟各走各的；恢复后 `Resume` 只让它从「暂停位置」继续，而音乐由 `CriAtomAudioRuntime.Resume` 回 seek 到 `PausedTimeSeconds`。任一侧漂移都会一直保留到曲末，玩家看到画面与鼓点错开（通常几十毫秒到数百毫秒，后台路径可达 0.9s，见第 6 条）。
- **置信度**：中（漂移量取决于 VideoPlayer 在 Android 上的 Freerun 行为，静态无法给出确定毫秒数；但「恢复路径从不重定位」这一点是确定的）。
- **建议**：`Resume` 里像 `MusicSeek` 一样在 `canSetTime` 时把 `_videoPlayer.time` 设到当前的音乐时间。
- **需实测**：是——真机 2DMV 曲目按暂停 3 秒再继续，慢动作录制比对。

### [P2] `NoteSampleMixer` 的 `[BurstCompile]` 完全不生效

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Audio/NoteSampleMixer.cs:11`、`:94-98`；调用点 `Assets/Game/Runtime/OpenSekai.Game/Audio/NoteAudioBus.cs:99`
- **证据**：
  ```csharp
  [BurstCompile]                                    // :11 加在一个普通 sealed class 上
  internal sealed class NoteSampleMixer
  ...
  // Contiguous, disjoint buffers let Burst vectorize the hot loop on ARM and x86.
  [BurstCompile]
  private static unsafe void Accumulate([NoAlias] float* destination, [NoAlias] float* source, int count, float gain)
  ```
  `Accumulate` 只被 `AddSamples` 直接调用，`AddSamples` 只被 `Render` 调用，`Render` 由 `OnAudioFilterRead`（托管回调）调用。
- **触发**：每次音频块渲染。
- **影响**：Burst 只编译 Job / 函数指针入口，普通托管直接调用不会被编译，`Accumulate` 仍是普通 IL，注释宣称的「ARM 上向量化」不会发生。低端机上每块混音开销按最坏情况估计，注释给出的性能理由会误导后续维护者（例如据此放宽每帧音符数上限）。
- **置信度**：高（Burst 语义；无需实测即可确认属性无效。真正影响多少 CPU 需 profiling）。
- **建议**：要么把混音改成 `IJobParallelFor`/函数指针入口真走 Burst，要么删掉属性与那句注释。
- **需实测**：否（若要量化收益则需在真机 profile）。

### [P2] 暂停时命中粒子只在「有材质包皮肤」时才会停

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveFrontView.cs:494`、`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveHitEffectSkin.cs:50`、`Assets/Game/Runtime/OpenSekai.Game/Animation/ParticleSystemController.cs:88`
- **证据**：
  ```csharp
  // LiveFrontView.Pause()
  CriWare.CriAtomAudioRuntime.StopNotes();
  _hitFxSkin?.SetPaused(true);
  _longTapEffectView?.Silence();
  countdownView?.StopCountdown();
  ```
  ```csharp
  // LiveHitEffectSkin.SetPaused —— 只遍历 Apply() 里登记过的控制器
  foreach (var controller in _controllers)
      if (controller != null) controller.SetPackPaused(paused);
  ```
  `Apply` 在 `MaterialHitFxSlots.TryGetTemplate` 失败、或主/尾贴图都没绑定时会直接 `return`，不登记控制器（`LiveHitEffectSkin.cs:67`、`:84`）。
- **触发**：默认（无材质包）皮肤下命中一颗音符后立刻按暂停；或材质包只改了部分命中特效预设。
- **影响**：暂停面板背后已生成的命中粒子继续播完（通常 < 1s），暂停不会让它冻结。纯表现问题，不影响判定。
- **置信度**：中（`_hitFxSkin == null` 的默认路径是确定的；材质包部分绑定的路径需读 `MaterialPackBindings` 数据才完全确定）。
- **建议**：暂停时对所有 Activity 中的 `ParticleSystemController` 生效，而不是依赖皮肤登记表；或把未登记的控制器也加入 `_controllers`。
- **需实测**：否（默认皮肤路径可直接复现）。

### [P2] native connector 长条永远不从描边列表移除，`PrepareMesh` 每帧重扫全表

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/NoteLineView.cs:159`、`:202-255`、`:261-272`
- **证据**：
  ```csharp
  public void Remove(LongNote note)
  {
      if (note != null && note.NativeConnectorDisplayEnd > double.NegativeInfinity) return;  // native 条目直接拒绝移除
      if (note != null && _longNotes != null && _longNotes.Remove(note)) { ... }
  }
  ```
  之后只能靠 `PrepareMesh` 的清理条件 `note.State != NoteState.Done || time < bar.NativeConnectorDisplayEnd || bar.KeepsBarVisual(time)` 掉出。
- **触发**：谱面使用 native connector（NextRUSH/NextRush 转换的谱面）且长条已被 `UnspawnNote`。
- **影响**：这些条目在 `_longNotes` 里停留到时间越过 `NativeConnectorDisplayEnd`；`PrepareMesh` 每个活动层都要整表扫一遍（`foreach (var note in _longNotes)`），`DetailForLayer` 还会再扫一遍。长号段谱面（几千个 connector）上是每帧的固定开销，属于性能悬崖方向的问题。
- **置信度**：中（`NativeConnectorDisplayEnd` 的赋值位置不在本模块，我未逐条确认它是否一定被写入有限值）。
- **建议**：`UnspawnNote` 时对 native 条目也执行移除（保留视觉可用 `KeepsBarVisual` 判断），或让 `Remove` 走一个「延后一帧」队列。
- **需实测**：是——native 谱面 + Profiler 看 `NoteLine.PrepareMesh`。

### [P2] 后台恢复时音频回退到 OS 停声点，但视图与视频不回退

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Platform/CriWare/CriAtomShim.cs:1429-1435`（`OnSystemSuspend`）、`Background2DView.cs:371`
- **证据**：
  ```csharp
  // Losing focus can stop the audio output a good while before the app pause
  // arrives (0.9 s on a test device). Freezing at the clock would then skip that
  // much music on return; freeze where the audio actually stopped instead.
  float clock = GetMonotonicPlaybackTimeSeconds(state);
  float audio = state.PrimarySource.time * state.SourceStride;
  state.SuspendedTimeSeconds = clock - audio > SUSPEND_FREEZE_THRESHOLD_SECONDS && audio > 0f ? audio : clock;
  ```
  而 `SoloLiveController` 只在 `OnApplicationPause(true)`/焦点丢失时调用 `OnPause()`，视图侧由 `LiveViewExt.Pause` → `Background2DView.Pause()` 冻结视频，恢复时（第 2 条）不按该回退后时间重定位。
- **触发**：Android 上切后台（尤其长时间停留）、来电浮层。
- **影响**：音乐与 2DMV 的相对位置在恢复后最多差一个「焦点丢失到 app pause」的间隔（同文件注释实测 0.9s），且不会自愈；纯背景舞台因为用的是自己的 unscaled 时钟（`Background2DView.cs:307-318`）不受影响。
- **置信度**：中（回退逻辑本身是有意设计且注释清楚；问题在于视频侧没有对应的回退/重定位）。
- **建议**：`Background2DView.Resume` 拿 `musicTime`（已经是回退后的视图时间）重定位视频，即可与音频侧对齐。
- **需实测**：是——真机切后台 10 秒回来，用 `LiveTrace` 的 `audio` 通道确认 `clock`/`audio` 差值。

### [P3] `LiveBackgroundComposition` 整台复制参考相机，可能产生隐藏的第二 AudioListener

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveBackgroundSkin.cs:78`；相关判定 `CriAtomShim.cs:1522-1534`
- **证据**：
  ```csharp
  _camera = Object.Instantiate(reference, _root.transform, false);
  _camera.enabled = false;
  _camera.tag = "Untagged";
  ```
  只关掉了 `Camera` 组件，GameObject 仍 active，挂在相机上的其他组件（含 AudioListener）会随实例化一起启用。
- **触发**：`Live/View/FrontUIView` 里的 `jacketCamera` 若带 AudioListener，则使用材质包背景/商店舞台的每一局都会多出一个 listener。
- **影响**：Unity 会打印「There are 2 audio listeners」；`CriAtomAudioRuntime.UpdateAudioListener` 会把这类 listener 当成「外部 listener」，从而禁用 fallback listener，一旦该相机被停用就可能出现整体无声。另外 `_camera` 上的 AudioListener 若存在，会在 `RefreshSceneListeners` 里被计入。
- **置信度**：低——我没有读到 `FrontUIView.prefab` 的相机组件构成，无法确认上面是否挂了 AudioListener。缺这块信息。
- **建议**：实例化后显式销毁/禁用复制出来的 AudioListener（或只复制 Camera 组件所需的配置而非整台相机）。
- **需实测**：是——打开 Live 场景看 Console 是否出现双 listener 警告。

### [P3] 商店舞台地板在加载时一次性复制内置背景的缩放，分辨率变化后不再覆盖屏幕

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveBackgroundSkin.cs:124-136`、`LiveFrontView.cs:587-597`
- **证据**：
  ```csharp
  Transform placement = floor.Placement;
  group.transform.localPosition = placement.localPosition;
  group.transform.localRotation = placement.localRotation;
  group.transform.localScale   = placement.localScale;   // 一次性拷贝
  ```
  而 `LiveFrontView.UpdateBackgroundScale()` 在每次屏幕尺寸变化时改写的是内置背景 renderer 的 `localScale`，地板不会跟着更新。
- **触发**：Windows 编辑器/桌面运行中改变窗口大小，或 Android 分屏/折叠屏改变可视区域后再 `RefreshScreenDependentLayout(force:true)`。
- **影响**：舞台地板保持旧尺寸，出现黑边或超出屏幕；纯表现，不影响判定。
- **置信度**：中（Android 唯一发行平台下桌面 resize 不在主路径，因此定为 P3）。
- **建议**：地板的缩放改为每帧跟随 `floor.Placement.localScale`（或在重排时刷新）。
- **需实测**：是——编辑器里播放带商店舞台的曲目并拖动窗口大小。

### [P3] `TapEffectView.Clear()/Dispose()` 不停正在播放的命中特效

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/TapEffectView.cs:165-170`、`LiveFrontView.cs:509-522`
- **证据**：
  ```csharp
  public void Clear() { _lastFrame = 0; }
  public void Dispose() => Clear();
  ```
  `ClearPracticeFrame()` 依赖 `_hitFxSkin?.ResetPlayback()` 去停，但该皮肤为 null（默认皮肤）时不生效。
- **触发**：无材质包皮肤时，一局结束/重开的那一刻还有命中特效在播。
- **影响**：新一局开头的旧特效残留（< 1s）；`EffectPool` 的控制器不会被 `Stop`，`IsPlaying` 仍为真，重开时 `Play` 会先自清，因此不会累积。
- **置信度**：中。
- **建议**：`Clear()` 遍历所有 pool/单例控制器调用 `Stop()`。
- **需实测**：否。

### [P3] `AccuracyBarView` 被移除后 `LiveFrontView._accuracyBar` 未置空

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveFrontView.cs:243`（`OnUnload`）、`:527`（`Retry`）、`:751`（`FadeOut`）
- **证据**：
  ```csharp
  public override void OnUnload()
  {
      if (_accuracyBar != null) _accuracyBar.Remove();   // Remove() => Destroy(_canvasRoot)
      ...
  }
  public override void Retry()
  {
      if (_accuracyBar != null) _accuracyBar.gameObject.SetActive(false);   // 已销毁对象
  ```
- **触发**：卸载后再次调用 `Retry()`/`FadeOut()`（例如退出流程里先 `OnUnload` 再走到 `Retry`，或复用视图实例）。
- **影响**：访问已销毁 MonoBehaviour 的 `gameObject` 会抛 `MissingReferenceException`，中断该帧后续的视图复位。
- **置信度**：中（取决于控制器的调用顺序；正常「先 Retry 再 Unload」不会触发）。
- **建议**：`Remove()` 后把字段置 null，或让 `Remove` 自己幂等并保留可用的空壳。
- **需实测**：否。

### [P3] `NumberView.SetHudSkin` 第二次调用被静默忽略

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/UI/NumberView.cs:83-92`
- **证据**：
  ```csharp
  internal void SetHudSkin(LiveHudSkin skin, string prefix)
  {
      _hudSkin = skin;
      if (_digitsAtNormalScale > 0) _normalScale = transform.localScale;
      if (skin == null || _hudKeys != null) return;   // 前缀只按第一次调用生成
      _hudKeys = new string[12];
      for (int i = 0; i < 10; i++) _hudKeys[i] = prefix + "." + i;
  ```
- **触发**：同一个 `NumberView` 实例在同一进程内被两套皮肤/两个前缀复用（演示视图复用、皮肤切换预览）。
- **影响**：第二套皮肤的数字 glyph 用旧 key 查找，取不到就回落模板，表现为「换了皮肤但分数数字还是旧的」。
- **置信度**：中（当前 Live 流程每局新建实例，所以只在复用路径上出现）。
- **建议**：prefix 变化时重建 `_hudKeys`。
- **需实测**：否。

### [P3] 暂停不冻结基于 `Time.deltaTime` 的特效/连击动画

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/ComboView.cs:271-313`、`ParticleSystemController.cs:155-163`
- **证据**：`ComboView.Update()` 用 `_time += Time.deltaTime` 推进弹出/闪光；`ParticleSystemController.Update()` 用 `Sequence.Advance(Time.deltaTime)`。整个仓库的暂停不改 `timeScale`（在 `Assets/Game/Runtime/OpenSekai.Game/Live` 下检索 `timeScale` 无命中），只靠 `LiveFrontView.Pause` 逐个点名停。
- **触发**：命中后 0.1-0.3s 内按暂停。
- **影响**：暂停面板下连击数字的弹出/脉冲动画继续走完；纯表现。
- **置信度**：中（行为确定，是否算缺陷取决于设计意图）。
- **建议**：暂停时把视图时钟来源切到「暂停时冻结的值」，或统一在 `LiveFrontView.Pause/Resume` 里给这些视图一个 `SetPaused`。
- **需实测**：否。

---

## 覆盖与未读

**逐行读过（完整源码）**：
`CriAtomShim.cs`（1607 行全文）、`SoundManager.cs`（全文）、`AudioCatalog.cs`（裁剪段落 + 全部改动点）、`NoteAudioBus.cs`、`NoteSampleMixer.cs`、`PracticeAudioBank.cs`、`LiveMaterialAudio.cs`、`VolumeService.cs`、`ParticleSystemController.cs`、`EffectPool.cs`、`LiveFrontView.cs`（1135 行全文）、`Background2DView.cs`（982 行全文）、`LiveBackgroundSkin.cs`、`LiveHitEffectSkin.cs`、`LiveEffectSkin.cs`、`TapEffectView.cs`、`LongTapEffectView.cs`、`HitEffectSequence.cs`、`NoteLineView.cs`、`NotesViewManager.cs`、`NotePool.cs`、`AccuracyBarView.cs`、`ComboView.cs`、`ScoreView.cs`、`NumberView.cs`、`LiveViewBase.cs`、`LiveViewExt.cs`、`LiveViewFactory.cs`、`LiveStages.cs`；并抽查了 `BaseLiveController.NoteDspTime`、`SoloLiveController` 的暂停/焦点路径（仅作为背景确认，非本模块文件）。

**只读 diff / 只略读**：
`MusicInfoView.cs`(+130/-89)、`LiveSpriteSkin.cs`(+126)、`LiveNoteSkin.cs`(+143)、`LiveHudSkin.cs`(+110)、`LiveResultEffectSkin.cs`(+77)、`LiveResultView.cs`(+62)、`LiveComboSkin.cs`、`LiveViewFactory` 之外的各 `Live*Skin`；`JudgmentDescriptionView/JudgmentView/LaneView/LifeView/CountdownView/BaseNoteView/FlickNoteView/LongNoteView/PairNoteLineView/ScreenEffectView/LiveViewExt` 的改动只看了 diff 片段；`NoteLineMeshJob.cs` **未逐行读**（只依赖 `NoteLineView` 侧的容量/句柄约定判断，因此未对 mesh job 的索引与顶点布局下任何结论）；`PackageAudio.cs`(+4/-2) 未读；6 个测试文件按指南只用于交叉核对（`MaterialPackBackgroundTests` / `HoldLoopPlaybackTests` / `PlayMode/PracticeAudio*` 读到断言意图）。

**未读 / 无法静态判断**：
- 所有 prefab / 材质 / shader（`Live/View/FrontUIView`、`LiveStage.shader`、命中特效预设的 ParticleSystem 层数与随机种子配置），因此第 7 条只能给低置信度；第 3 条的实际 CPU 占比、第 2/6 条的实际漂移毫秒数都需要真机。
- `MaterialPackBindings` 的运行时数据（只按接口语义推断「部分绑定」路径）。
- Android 真机行为：`VideoPlayer` Freerun 时钟、`AudioSettings.outputSampleRate` 变更、`AudioSource` 在后台被系统停声的时刻。`CriAtomShim.OnSystemSuspend` 的 0.9s 数值来自代码注释，我无法实测复核。

**剩余风险评估**：模块 B 本轮新增代码集中在「材质包皮肤管线 + 音频总线替换（NoteAudioBus/NoteSampleMixer/PracticeAudioBank）」。皮肤管线（各 `Live*Skin` + `HitEffectSequence` + `MaterialGlyph`）覆盖面大而我读得较浅，风险主要集中在：素材数据异常（空帧数组、层数不匹配）时的越界，以及皮肤 `Dispose` 与 `_controllers/_frames` 生命周期的配对——这两块我给了 `HitEffectSequence.Advance` 的空 `Ends` 越界一个结论但因为没有数据校验证据没有写进正式条目，如果后续要深挖，建议从这里入手。
