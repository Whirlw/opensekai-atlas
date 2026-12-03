# 模块 B（Live 视图、音频、特效）— 审查员 B-R2（数据与契约视角）

审查对象：`c8a4891b..af6b4f73`，模块 B 范围（55 文件，新增 4.2k）。
视角：音频总线/采样/音量/淡入淡出单位与范围、`NoteAudioBus`/`PracticeAudioBank` 与判定事件的一一对应、素材/皮肤/背景缺失回退、`LiveStages`/皮肤配置默认值与序列化兼容、shim 与真实平台 API 的返回值语义、资源释放契约、视图层对 `LiveConfig`/主题的读取边界。

只读静态审查，未运行 Unity、未构建、未改任何源码。

## 汇总

| 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- |
| P2 | 同押（PairNote）打击音去重被删除，同押点和弦把同一 cue 叠加播放 | `Live/View/TapEffectView.cs:505` | 中 |
| P3 | 素材包槽位/ cue 重复绑定抛 `ArgumentException`，两条准备路径都不捕获，整局开局失败 | `Audio/LiveMaterialAudio.cs:37`、`Live/View/LiveSpriteSkin.cs:18`、`Live/View/LiveHudSkin.cs:10` | 中 |
| P3 | 商店舞台的 Sprite 每局从 AB 载入且从不释放，`LiveStageFloor` 也没有所有权 | `Live/View/Background2DView.cs:152` | 中 |
| P3 | `PracticeAudioBank.PrepareAsync` 的 1 帧分支重复入表且跳过 `source = proxy`，退化音频会让 `_clips` 与 stride 序列错位 | `Shared/Audio/PracticeAudioBank.cs:63-72` | 中 |

> 说明：本轮范围内音频总线的**主要**问题（首次打击时主线程读整段 PCM、设备切换后长条循环音永久无声、`LiveViewExt.OnUpdate` 每帧闭包）已由上一轮 `docs/plans/archive-review-2026-12-02/B-1..B-3.md` 报出并汇总进 `docs/plans/code-review-2026-12-02.md`，本报告不重复；文末「复核过并明确排除的候选」列出我逐条验证过的高危候选（含一处与已知问题同源、按去噪规则不单列的成立项）。

---

### [P2] 同押（PairNote）打击音去重被删除，同押点和弦把同一 cue 叠加播放

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/TapEffectView.cs:488-506`（`PlaySe` → `SubmitSe`）、`:426-434`（`PlayInputFeedback`）、`:400-405`（`JudgmentInputFeedback`）；对照 `Assets/Game/Runtime/OpenSekai.Game/Audio/NoteSampleMixer.cs:115-118`
- **证据**：
  ```csharp
  // TapEffectView.cs:505 —— 现在每个被判定为「有反馈」的音符都无条件提交一次 SE
  if (mapped != null) SubmitSe(mapped, _noteInfo.noteId, _noteInfo.dspTime);

  // 旧实现（module-B.diff 删除段，原 TapEffectView.PlaySE(string, string category, int myNoteId, INote pairNote)）
  // 用 _pairNoteSeMap 记录「同押点另一侧已用同一 category 播过」，同 category 时 return、不再播；
  // 本次改动删除了 _pairNoteSeMap、NoteInfo.pairNote 和整段去重逻辑。
  ```
  `PairNote` 的语义见 `Assets/Game/Runtime/OpenSekai/Live/Conversion/RuntimeChartConverter.cs:420-492`：同一个「小节+进度」上的多个音符，最左与最右互相 `SetPairNote`，即同押点；`SusNoteConverter.cs:405-406`、`NextRushChartLoader.cs:1721-1722` 同样成对设置。`UseSimultaneousPushingLine` 默认 true（`LiveSettingsStore`/`NotesViewManager.cs:72`），但配对本身由转换期的 `_showPair` 决定。
- **触发**：一张含同押点的谱（普通和弦即满足 `SetPairNotes` 的分组条件），玩家在同一帧按下这两条轨道。两条音符各自走 `LivePresentationBridge.Judged` → `JudgmentInputFeedback` → `PlayInputFeedback` → `PlaySe`，同一 cue、同一 `dspTime` 提交两次。
- **影响**：`NoteSampleMixer` 对同一 cue 的两条 voice 做线性相加（`AddSamples` → `Accumulate`），同相位的两个相同 PCM 叠加后振幅约 +6 dB；`NoteSampleMixer` 的限幅器（`peak > .8f` 立即压到 0.8）会把整个 block 一起压下去，听感是「和弦那一击比单键明显更闷/更炸、且触发限幅泵动」。旧版本靠 `_pairNoteSeMap` 刻意只播一次，本次改动后同押点音效与单键不一致。
- **置信度**：中。缺的是「同押两侧是否真的在同一帧各判一次」的实测（若判定侧对同押点做了合并，本条不成立）；代码层看去重是唯一保证。
- **建议**：把「同押点只播一次 SE」的语义放回 `TapEffectView`（按 `note.PairNote` id 记一份「已播」集合，同一帧内去重），或在 `NoteAudioBus.Play` 层对 `(cue, 同一 dspTime 帧)` 去重。
- **需实测**：是。真机打一张和弦密集的谱，对比改前/改后同押和弦的音量与限幅表现（听感 + `LatencyCapture` 的 note_se 记录条数）。

---

### [P3] 素材包槽位/ cue 重复绑定抛 `ArgumentException`，两条准备路径都不捕获，整局开局失败

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Audio/LiveMaterialAudio.cs:35-38`；`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveSpriteSkin.cs:15-19`；`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveHudSkin.cs:10`；调用侧 `Assets/Game/Runtime/OpenSekai/App/Playback/MaterialAudioPreparation.cs:74-92,116,164`
- **证据**：
  ```csharp
  // LiveMaterialAudio.cs:37
  public void Bind(string cue, bool loop, AudioClip clip)
  {
      _bindings.Add((cue, loop), new[] { new CriAtomExAcb.CueAudioClip(clip, 1f) });
  }
  // LiveSpriteSkin.cs:18
  public void Bind(string key, Texture2D texture, MaterialSpriteSlot slot) { ...; _slots.Add(key, (texture, slot)); }
  ```
  `MaterialAudioPreparation.PrepareAsync` 只按文件分组、逐 binding 调 `Bind`；对异常只有两处窄捕获：
  `catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)`（`:166`）与 `catch (Exception e) when (e is InvalidDataException or UnityException)`（`:119`）。`ArgumentException`（字典重复键）与 `Hud.BindLayout` 的 `_layouts.Add` 都不在其中。
- **触发**：素材包 manifest 里同一个 slot key 出现两次（例如 `audio.perfect` 指向两个不同 wav 条目、或 `notes.NormalNote` 与另一条落到同一 `key`），或同一 `(cue, loop)` 组合被两个 slot 映射到（`MaterialPackAudio.Cue` 的映射本身允许多对一，见 `Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialPackAudio.cs:11-35`——`audio.long` 与另一 slot 都映射到 `se_live_long` 时就会撞键）。
- **影响**：异常从 `PrepareAsync` 冒到开局流程，玩家看到的是开局失败/卡在准备页，而不是「跳过这个坏槽位、用内置回退」。与同文件对坏 WAV、坏图片的降级策略（写 diagnostics 后 continue）不一致。
- **置信度**：中。缺的是 `MaterialPackStore`/manifest 校验是否已经在更早的导入阶段拒绝重复 slot（若已拒绝，本条降为不可达）。
- **建议**：把三处 `Add` 改成「重复即记 diagnostics 并覆盖/跳过」，或统一在 `MaterialAudioPreparation` 外再包一层 `catch (ArgumentException)`。
- **需实测**：否（构造一个重复 slot 的包即可复现）。

---

### [P3] 商店舞台的 Sprite 每局从 AB 载入且从不释放，`LiveStageFloor` 也没有所有权

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/Background2DView.cs:150-154`（`LoadStageFloor`）、`:123-147`（`TrySetupStage`）、`:935-961`（`OnDestroy`）
- **证据**：
  ```csharp
  private LiveStageFloor LoadStageFloor()
  {
      Sprite sprite = AssetBundleUtility.LoadAsset<Sprite>(DEFAULT_BACKGROUND_BUNDLE_NAME, DEFAULT_BACKGROUND_ASSET_NAME);
      return sprite == null ? null : new LiveStageFloor(sprite, _stageMaterial, backgroundRenderer.transform);
  }
  ```
  `LiveStageFloor`（`Live/View/LiveBackgroundSkin.cs:45-59`）只持有 `Sprite`/`Material`/`Placement`，没有 `Dispose`；`OnDestroy` 依次处理 `_composition`、`ClearStage`（只销毁 `_stageMaterial`）、VideoPlayer、`_externalJacket*`、`_movieTexture`/`_movieMaterial`/`_movieQuadMesh`，唯独没有销毁 `LoadStageFloor` 取回的 Sprite。
- **触发**：商店里选了任一 LiveStage，进局 → 退出 → 再进局（连续 auto-live、Dan 多曲、反复重试都算）。每局都会再 `LoadAsset` 一次并新建一个使用方。
- **影响**：若 `AssetBundleUtility.LoadAsset` 不按 (bundle, name) 缓存，则每局泄漏一个背景 Sprite（以及它引用的一份纹理）；若缓存，则重复取用本身无害，但 `LiveStageFloor` 与 `_composition` 对同一个 Sprite 的「谁销毁」没有契约，后续给 composition 加释放时容易双销毁或漏销毁。这条属于资源释放契约缺口，代价随「连续 auto-live」的曲数增长。
- **置信度**：中。缺的是 `AssetBundleUtility.LoadAsset` 是否缓存（未逐行读该文件），决定是「真泄漏」还是「契约缺口」。
- **建议**：给 `LiveStageFloor` 一个明确的 owner（由 `Background2DView` 在 `ClearStage`/`OnDestroy` 中销毁，或统一交给 `ResourceCatalog`/AB 生命周期），并在注释里写清 Sprite 归属。
- **需实测**：是。连续 auto-live 5+ 局后用 Memory Profiler 看 `Texture2D`/`Sprite` 计数是否线性增长。

---

### [P3] `PracticeAudioBank.PrepareAsync` 的 1 帧分支重复入表且跳过 `source = proxy`，退化音频会让 `_clips` 与 stride 序列错位

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Audio/PracticeAudioBank.cs:63-72`（准备循环）、`:35-46`（`Select`）
- **证据**：
  ```csharp
  for (int stride = 1; PracticeStep.MAX_SPEED > MAX_PITCH * stride;)
  {
      int reduction = stride == 1 ? firstStride : REDUCTION;
      stride *= reduction;
      int frames = source.samples;
      if (frames == 1)
      {
          bank._clips.Add(source);   // 把上一个 clip 又加一遍，且不推进 source
          continue;
      }
  ```
  `Select` 用「stride 序列 ↔ `_clips` 下标」的隐式对应（`stride = stride == 1 ? _firstStride : stride * REDUCTION`，`return _clips[index]`）。该分支里 `stride` 已经乘过 `reduction`，但没有新增对应 stride 的 clip，`_clips` 下标与 stride 从此错位；`Dispose`（`:162-171`）又按「相邻重复则跳过」处理，正好掩盖了重复入表。
- **触发**：练习/段位曲子极短、且 `firstStride` 较大时，某一级 proxy 的 `ReducedFrames` 结果为 1（`ReducedFrames(n, s) = 1 + (n-1)/s`，n ≤ s 时即为 1），例如 100 帧的音频在 `firstStride = 256` 下。此时 `Select(rate > 3)` 返回的是上一级 clip，调用方 `SoundManager.SetIngameBgmPitch` → `CriAtomAudioRuntime.SetPracticePitch` 用返回的 `stride` 算 `source.pitch = rate/stride`，实际播放的 clip 是另一级 → 播放速度/音高错误。
- **影响**：只影响退化的极短音频（不是正常歌曲），但属于「索引与 stride 靠位置隐式对应」这一契约的破口；一旦以后加入新的降级级数或 1 帧短路，会静默播错速度。
- **置信度**：中（触发条件极窄，正常曲目不可达；逻辑错误本身确定）。
- **建议**：1 帧分支要么 `throw new InvalidDataException`（说明该音频不支持变速），要么新增一个显式的 `(clip, stride)` 列表替代位置对应。
- **需实测**：否。

---

## 复核过并明确排除的候选（避免下一轮重复投入）

1. **`PracticeAudioBank.Select` 越界（`_clips[index]`）**：按 `MAX_SPEED=3072`、`MAX_PITCH=3`、`FirstStrideForBudget` 只接受 ≤256 的 firstStride 推演，`Select` 的下标序列与 `PrepareAsync` 产生的 clip 序列逐项对应，最大 rate 落在最后一级内，**不越界**。
2. **`NoteLineView` 的 `_meshSettingBuffer` 溢出**：`_meshSettingBuffer` 在 `Setup` 里按 `DEFAULT_SPLIT_MESH_COUNT(100)+10 = 110` 一次性分配，之后 `DetailForLayer` 把 `_splitMeshCount` 调到 16..100 但**不再重建缓冲**；`SampleNativeSegment` 的 `splits ≤ max(minSplits=32, _splitMeshCount) = 100`，最多写 103 行，**不溢出**（一度误判，已排除）。
3. **`SetupVolume` / `PlaySE` 的 `_volume.Note` 双重衰减**：素材包路径 `PlayLiveCue` 传 `_volume.Note` 给 `CriAtomAudioRuntime.Play` → 只作总线音量用一次；`PlaySEInternal` 路径把同一个值写进 `AudioSource.volume`，也是（在总线上加一次）。两条路径都只应用一次，**不双重**。
4. **`LiveFrontView` 背景材质与 RT 尺寸变化**：`EnsureBackgroundTextureSizeForCurrentScreen` 对同一张 RT 做 Release→改尺寸→Create（`BaseLiveController.cs:224-248`），不换对象，所以 `SetupBackgroundMaterial` 只设一次 `mainTexture` 不会指向已销毁纹理。
5. **`AccuracyBarView.Record` 的 `TimingSample - MusicScoreInfo.time` 单位/时基**：`TimingSample` 由 `touch.musicTime` 写入并被判定直接与 `MusicScoreInfo.time` 相减（`NormalNote.cs:113`），两者同为 chart 时钟；`LivePresentationBridge.FeedbackTime` 也把 `TimingSample` 与 `_logicTime` 直接比较。**没有音乐时间/chart 时间混用**。
6. **`LiveSettingData` 新字段的序列化兼容**：`LiveBackgroundMotion` 用属性初始化器默认 `true`，`LiveBackgroundId`/`UiThemeId` 默认 null，`LiveStages.Find(null)` 返回 null → 走内置背景；`MovieBrightness` 构造函数给 1f，读取侧用 `?? 1f` / `?? true`，旧存档缺字段时行为等于默认值。`LiveStages` 的 Id 是稳定字符串（注释明确不许改名/复用），与 `LiveSettingData.LiveBackgroundId` 一致。
7. **`NoteBus` 的判定点一一对应**：`LivePresentationBridge.Judged` 在「视觉时间未到」时立即调 `JudgmentInputFeedback`（播 SE）并把 `JudgmentVisualFeedback` 入队；`TapEffectView.Excute(..., playInputFeedback:false)` 只在 `HasTimedTraceFeedback` 时补播一次，两条路径互斥 → 每个判定点恰好一次 SE（除第 1 条的 PairNote 情形）。
8. **`HitEffectSequence.Advance` 的帧索引**：`Array.BinarySearch(Ends, t)` 在 `t < Ends[last]` 的前提下 `~idx ≤ last`，不会越界；零时长帧只会导致选到相邻帧。
9. **`LiveSpriteSkin.Dispose` 的纹理所有权**：纹理由 `MaterialAudioPreparation.PrepareSpritesAsync` 每个 skin 各自 `MaterialPackTexture.Decode` 一次并 `Bind`，随 skin 销毁；不同 skin 之间不共享，**不会误销毁别人的纹理**（自定义封面除外，见第 6 节外说明：该泄漏是上一轮已记录的既有问题，未在本窗口回归）。
10. **`UiTheme.Current` 的读取**：`MusicInfoView`/`LiveFrontView` 从硬编码色改为读 `UiTheme.Current`，`UiTheme` 在 Game 程序集（`OpenSekai.Shared.UI`）、默认值为 `UiPalette.Default` 且有 `SubsystemRegistration` 复位，视图只在构建/`Setup` 时读取，**不越过契约**。
11. **准度条的判定窗快照不刷新**（`AccuracyBarView.cs:41-46` 的 `_edges` 只在 `Create` 里按 `GetJudgeWindow(Normal)` 算一次，局内改 `LiveConfig.PracticeWindowScale` 后不重算；`SoloLiveController.PracticeTransport.cs:24` 确实会在局内改这个静态量）：成立，但**与 `docs/plans/code-review-2026-12-02.md` 已记录的「准度条一律按 Normal 窗分档／变速下颜色与实际判定不符」同一个修法**（改用 `note.Result` 或每次 `Record` 重算边界），按去噪规则不单列，仅在此备注确认「倍速快照」这一半也真实存在。

## 覆盖与未读

- **逐行读了**：`NoteAudioBus.cs`、`NoteSampleMixer.cs`、`LiveMaterialAudio.cs`、`PracticeAudioBank.cs`、`VolumeService.cs`、`SoundManager.cs`（全文）、`CriAtomShim.cs`（全文）、`LiveStages.cs`、`LiveSettingData.cs`、`LiveViewBase.cs`、`LiveViewExt.cs`、`LiveViewFactory.cs`、`LiveSpriteSkin.cs`、`LiveNoteSkin.cs`、`LiveHudSkin.cs`、`LiveEffectSkin.cs`、`LiveHitEffectSkin.cs`、`LiveBackgroundSkin.cs`、`HitEffectSequence.cs`、`Background2DView.cs`、`LiveFrontView.cs`、`TapEffectView.cs`、`LongTapEffectView.cs`、`NoteLineView.cs`、`NoteLineMeshJob.cs`、`NotesViewManager.cs`、`ComboView.cs`、`AccuracyBarView.cs`、`NumberView.cs`、`ParticleSystemController.cs`、`EffectPool.cs`、`MusicInfoView.cs`；本轮相关 diff 段（AudioCatalog/SoundManager/CriAtomShim/TapEffectView/MusicInfoView/ComboView/LaneView/LifeView/PackageAudio/PracticeAudioBank/NumberView）逐段读过。
- **只略读**：`ScoreView.cs`、`JudgmentView.cs`、`JudgmentDescriptionView.cs`、`LongNoteView.cs`、`FlickNoteView.cs`、`NotePool.cs`、`PairNoteLineView.cs`、`BaseNoteView.cs`、`LiveResultView.cs`、`LiveResultEffectSkin.cs`、`LiveComboSkin.cs`、`ScreenEffectView.cs`、`CountdownView.cs`、`FrictionLongNoteView.cs`、`LaneView.cs`/`LifeView.cs` 的 diff 之外的上下文；三个粒子 shader、`LiveStage.shader`、`UiPalette.cs` 的完整色表、`MaterialPackStore` 的校验逻辑未读。
- **没读**：`Assets/Tests/*` 六个测试文件（只按需查了 `PracticeAudioRateTests`/`PracticeAudioTransportTests` 的名字与覆盖面，未逐行读）；`MaterialPack*` 的导入/校验实现（第 2 条因此把置信度标为中）；`AssetBundleUtility.cs`（第 3 条因此保留中置信度）。
- **剩余风险**：
  1. 第 1 条（PairNote 去重）若判定侧其实已对同押点合并，则是假阳性——这是本轮最需要父会话复核的一条。
  2. 素材包体系的「坏包降级」路径整体缺少统一兜底（第 2 条），我只验证了异常类型与捕获列表，没验证 manifest 校验是否已经前置拒绝。
  3. 音频侧的时序正确性（`dspTime` 与 `AudioSettings.dspTime` 在 `OnAudioFilterRead` 内的对齐、块粒度偏差）没有静态可验证的依据，需要真机 `LatencyCapture` 数据；本轮未报。
  4. `LiveDemoController`/`MaterialAudioPreparation` 的释放顺序（skin Dispose 与 effect 池对象的销毁先后）只在 Game 侧看到了 `OnUnload` 的顺序，App 侧的生命周期未读，故没有就「销毁已销毁的 Sprite/纹理」出结论。
