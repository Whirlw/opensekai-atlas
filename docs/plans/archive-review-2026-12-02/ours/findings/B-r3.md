# 模块 B 审查报告（B-R3：性能与资源视角）

范围：`c8a4891b..af6b4f73` 的模块 B（Live/View、Game/Audio、Game/Animation、Shared/Audio、Platform/CriWare、UI/NumberView、Core/Settings/LiveStages），55 文件（生产 49 / 测试 6），diff 7723 行。
主视角：每帧分配与重建、池化是否真复用、音频源数量与解码时机、纹理/RT/AB 释放、测试对视图与音频不变量的覆盖；其余部分仍做了通读。
只读静态审查，未运行 Unity、未改仓库。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | P2 | 动态舞台每帧把整张背景重新渲染进 RenderTexture（额外一次全屏离屏渲染） | `Background2DView.cs:307`、`:217`、`LiveBackgroundSkin.cs:149` | 高 |
| 2 | P2 | 音符皮肤下每帧对每个渲染器无条件写两次 Transform（在场音符 × 渲染器数） | `BaseNoteView.cs:40`、`LiveNoteSkin.cs:106` | 中 |
| 3 | P2 | AccuracyBar 每次判定触发 TMP 自动字号重排 + 独立 Overlay Canvas 重建 | `AccuracyBarView.cs:65`、`:110`、`:30` | 中 |
| 4 | P2 | 练习音频库在启动同步段预生成全部降采样代理，预算 96 MB，超长曲目直接抛异常 | `PracticeAudioBank.cs:63`、`:139`、`:52` | 中 |
| 5 | P2 | 密集长条段落每帧每层多扫一遍全部 bar（`DetailForLayer` probe 通道） | `NoteLineView.cs:261`、`:246` | 中 |
| 6 | P3 | `LiveHitEffectSkin` 的控制器列表只增不清，Dispose 后序列仍留在对象上 | `LiveHitEffectSkin.cs:11`、`:76`、`:111` | 中 |
| 7 | P3 | 特效池构造期每个实例做两次 `GetComponentsInChildren` + 一次 LINQ 数组分配 | `ParticleSystemController.cs:27`、`:42`、`:58` | 高 |
| 8 | P3 | 长条网格 raw-vertex 路径不再自动计算 bounds，代码自行回填 submesh bounds | `NoteLineView.cs:702`、`:714` | 低 |
| 9 | P3 | 暂停会永久取消开场倒计时，恢复时不再重放（行为删除） | `LiveFrontView.cs:494`、`:502` | 中 |
| 10 | P3 | `NumberView.SetHudSkin` 第二次调用会把已缩小的 scale 记成“正常字号” | `NumberView.cs:86` | 低 |

结论：**未发现 P0/P1**。本模块改动以“加载期分摊 + 皮肤/特效接入”为主，音频侧（NoteAudioBus/NoteSampleMixer/PracticeAudioBank/CriAtomAudioRuntime）设计扎实且被三个新增 PlayMode 用例断言了真实不变量；风险集中在 3 条每帧开销（1、2、3）与 1 条内存预算（4），都只在特定配置下显现（买了动态舞台 / 装了资源包皮肤 / 练习模式）。

---

### [P2] 动态舞台每帧把整张背景重新渲染进 RenderTexture

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/Background2DView.cs:307`（`Update`）、`:217`（`RenderComposition`）、`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveBackgroundSkin.cs:149`（`LiveBackgroundComposition.Render`）
- **证据**：
  ```csharp
  // Background2DView.cs:307
  private void Update()
  {
      if (!_stageMoving || _stagePaused || _stageMaterial == null) return;
      _stageClock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
      _stageMaterial.SetFloat(_stageTimeId, _stageClock);
      RenderStage();                       // -> RenderComposition() -> _composition.Render(BackgroundTexture)
  }
  // LiveBackgroundSkin.cs:158-165
  _camera.targetTexture = target;
  ...
  if (_needsMaskWarmup) { _camera.Render(); _needsMaskWarmup = false; }
  _camera.Render();
  ```
- **触发**：商店购买任一舞台（`LiveSettingData.LiveBackgroundId` 命中 `LiveStages`）+ 背景动效开启。`TrySetupStage` 里 `gameObject.SetActive(_stageMoving)`，因此动效开着时 `Update` 每帧都跑。
- **影响**：每帧多一次 1080p 级离屏 `Camera.Render()`（背景合成场景有 1–10 层四边面 + SortingGroup + 可能的 SpriteMask），随后主画面还要全屏采样这张 RT。相当于每帧多渲一遍背景，填充率翻倍；中低端 Android 上是最容易看见的掉帧点。首帧还会因 `_needsMaskWarmup` 渲染两次。而舞台 shader 实际只需要 `_StageMode` / `_StageTime` 两个 uniform，本身是一张程序化全屏图，完全可以挂到现有背景 quad 的 material 上。
- **置信度**：高（代码路径确定；掉帧幅度需实测）
- **建议**：把 `_stageMaterial` 直接用于现有背景渲染器（`backgroundRenderer.sharedMaterial = _stageMaterial`）并只每帧改 `_StageTime`，删除舞台路径上的 `Camera.Render()`/RT 重渲染；若必须走 RT，则降到 15–30 Hz 或半分辨率重建。
- **需实测**：是。中低端 Android、购买舞台、连续长条 + 大量粒子的曲目，对比 Studio 帧时间与 GPU 填充。

### [P2] 音符皮肤下每帧对每个渲染器无条件写两次 Transform

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/BaseNoteView.cs:40`（`MoveWithSkin`）、`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveNoteSkin.cs:106`（`Place`）、`:117`（`RestorePose`）
- **证据**：
  ```csharp
  internal void MoveWithSkin(float time)
  {
      if (_skinRenderers != null) foreach (var renderer in _skinRenderers) renderer.RestorePose();
      Move(time);
      if (_skinRenderers != null) foreach (var renderer in _skinRenderers) renderer.Place();
  }
  // LiveNoteSkin.cs:106
  internal void Place()
  {
      if (_part == null || (_part.Offset == Vector2.zero && _scale == Vector2.one)) return;
      ... t.localScale = ...; t.localPosition = ...; _placed = true;
  }
  ```
- **触发**：资源包提供了音符皮肤（`NoteSkin != null`，`NotePool.Setup` 才调 `PrepareSkin`），且皮肤槽带了非零 `position` 或非 1 的 `scale`（`MaterialSpriteSlot.Position/Scale`）。这类皮肤是商店主推内容之一。
- **影响**：每个在场音符每帧额外 2×渲染器数 的数组遍历与虚调用；一旦 `Place` 未早退，每帧每渲染器两次 `Transform` 写入（`localPosition`+`localScale`），会把 Transform 变更标记推给渲染/物理层级。典型 live 同时在场 60–120 个音符、每音符 3–5 个 `SpriteRenderer`，即每帧 400–1200 次多余的 Transform 写。整段开场到结束持续存在，是纯增量 CPU 成本（旧路径只有一次 `Move`）。
- **置信度**：中（代码确定；量级依赖皮肤配置与实际在场数量，未实测）
- **建议**：在 `Bind` 时记下“本渲染器是否需要偏移/缩放”，`MoveWithSkin` 只遍历需要的那部分；或者把皮肤的 offset/scale 烘进网格/材质，使 `Move` 保持唯一写入点。
- **需实测**：是。装带 position/scale 的音符皮肤，用 Profiler 对比 `MoveWithSkin` 的自定义 Marker 与 `Transform.SetLocalPositionAndRotation` 调用数。

### [P2] AccuracyBar 每次判定触发 TMP 自动字号重排 + 独立 Overlay Canvas 重建

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/AccuracyBarView.cs:65`（`enableAutoSizing`）、`:110-111`（`SetText` + `SetVerticesDirty`）、`:30-32`（自建 `ScreenSpaceOverlay` Canvas）
- **证据**：
  ```csharp
  text.enableAutoSizing = true;          // :65
  ...
  _labels[bin].SetText("{0}", ++_counts[bin]);   // :110
  SetVerticesDirty();                            // :111
  // :30
  var root = new GameObject("Accuracy HUD", typeof(RectTransform), typeof(Canvas));
  root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
  ```
- **触发**：设置里开启 `ShowAccuracyBar`、非自动演奏；密集段落（多押、连打、同时 12 键）每秒 20–40 次判定。
- **影响**：每次判定 = 一次格式化字符串分配 + 一次 TMP 文本重建（`enableAutoSizing` 会走自动字号二分/迭代，代价明显高于固定字号）+ 一次 Canvas 网格重建（24 条历史条 + 9 个分段条 + 1 个三角）。密集段每秒数十次，低端机上会形成周期性 CPU 峰值；且这是第二个 Overlay Canvas，等于多一个渲染批次层级。当前实现每次判定都读 `_counts[bin]` 再格式化成字符串，完全没有必要（值域 0..999）。
- **置信度**：中（路径确定；峰值幅度未实测）
- **建议**：关掉 `enableAutoSizing`（用 `fontSize` 固定值，Prefab 里量好），数字改成预建 `string[1000]` 或 `SetText(int)` 的位数直写；`SetVerticesDirty` 只在直方图真的变化时调用（本来就是），并把 9 个计数并进主 Canvas 以减少 canvas 数。
- **需实测**：是。低端 Android + 高速多押谱面，Profiler 看 `TMP_UpdateManager`/`Canvas.SendWillRenderCanvases`。

### [P2] 练习音频库在启动同步段预生成全部降采样代理，预算 96 MB

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Shared/Audio/PracticeAudioBank.cs:52`（`MAX_PROXY_BYTES`）、`:63`（`PrepareAsync`）、`:139`（`FirstStrideForBudget`）、`Assets/Game/Runtime/OpenSekai.Game/Audio/SoundManager.cs:116`（`PreparePracticeAudioAsync`）
- **证据**：
  ```csharp
  private const int BLOCK_FRAMES = 8192;
  private const long MAX_PROXY_BYTES = 96L * 1024 * 1024;
  ...
  for (int stride = 1; PracticeStep.MAX_SPEED > MAX_PITCH * stride;)
  {
      int reduction = stride == 1 ? firstStride : REDUCTION;
      stride *= reduction;
      ...
      var proxy = AudioClip.Create(original.name + "-practice-" + stride, ReducedFrames(frames, reduction), channels, original.frequency, false);
      if (proxy == null) throw new InvalidDataException("设备无法分配练习音频缓存。");
  ```
- **触发**：进入练习模式（任意变速练习），尤其 3–5 分钟的 44.1/48 kHz 立体声曲目；`FirstStrideForBudget` 首档为 4 时，代理数据量约为原 PCM 的 1/3。
- **影响**：一次练习开始前，在主线程上（每 4 ms 让一帧）通过 `AudioClip.Create + SetData` 写入最多 96 MB 的 float PCM，并同时保留原始 PCM。Android 上这既是几十 MB 的常驻内存增长（与曲库/AB 竞争），也是几秒级的加载等待；`MAX_PROXY_BYTES` 对 2 GB 设备偏高。副作用：把 `MAX_SPEED` 提到需要 1024 档的极长曲目会走到 `FirstStrideForBudget` 的 `throw new InvalidDataException("设备无法分配这首歌曲所需的最小练习音频缓存。")`，练习模式直接不可用，且没有降级路径（例如只生成当前档位、变速时再补）。
- **置信度**：中（数值确定；真实内存与耗时需实测）
- **建议**：只在首次变速时按需生成档位（`Select` 里同步生成或异步预取下一档），把预算降到 24–32 MB；`FirstStrideForBudget` 失败时退化为“限制最高倍速”而不是抛异常。
- **需实测**：是。低端 Android、长曲目（>4 min）、练习模式首次进入的耗时与 `Profiler.GetTotalAllocatedMemoryLong`。

### [P2] 密集长条段落每帧每层多扫一遍全部 bar

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/NoteLineView.cs:261`（`DetailForLayer`，probe 通道）、`:246-251`（每层调用点）
- **证据**：
  ```csharp
  _strips.Clear();
  _splitMeshCount = DetailForLayer(time, (NextRushConnectorLayer)layer);   // :247
  foreach (var note in _longNotes)
      if ((LayerMaskFor(note) & layerBit) != 0) NextExecute(note, time, (NextRushConnectorLayer)layer);
  ```
  其中 `DetailForLayer` 对同一批 note 再调一次 `NextExecute(note, time, layer, probe: true)`（`:268`），probe 会走 `NativeViewProgress`/`TryClip` 等真实数学（`NoteLineView.cs:565-577`）。
- **触发**：`_longNotes.Count > 96` —— 长条密集谱面，或预加载窗口里堆了大量长条（预告/变速段）。
- **影响**：在本来最贵的帧（长条多、both note line 与 guide line 各 1–3 层）上，把每层的扫描成本抬高约 1.5–2×；`NativeViewProgress` 是每帧每 bar 的主要开销之一。另有一处隐患：`DetailForLayer` 在设置 `_splitMeshCount` **之前**执行 probe，用的仍是上一层/上一帧的细分值，因此“可见条数”的判定与随后真正使用的细分不一致（对画质影响小，但两趟的语义不对齐）。
- **置信度**：中（代码确定；是否构成实际掉帧取决于谱面，未实测）
- **建议**：可见条数用上一帧结果或每 N 帧（如 6–10 帧）重算一次；或让 probe 复用一次 `NativeViewProgress` 结果缓存，避免同一帧对同一 bar 调两遍。
- **需实测**：是。长条密集曲目（尤其 NextRUSH 连接件），对比 `NoteLineView` 帧内耗时。

### [P3] `LiveHitEffectSkin` 的控制器列表只增不清，Dispose 后序列仍留在对象上

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveHitEffectSkin.cs:11`（`_controllers`）、`:76`/`:86`（无条件 `Add`）、`:111-115`（`Dispose` 只 `Clear`）
- **证据**：
  ```csharp
  private readonly List<ParticleSystemController> _controllers = new();
  ...
  _controllers.Add(controller);      // Apply 里两处，没有去重/上限
  ...
  public override void Dispose()
  {
      _controllers.Clear();
      base.Dispose();                // 销毁 _frames 的 Sprite 与 _materials 的 Material
  }
  ```
- **触发**：同一个 `LiveHitEffectSkin` 被多个视图/池复用（资源包页 demo 复用同一份 preparation；`TapEffectView` + `LongTapEffectView` + `ScreenEffectView` + `EffectPool` 都会 `Apply`）。
- **影响**：列表长度 = 所有池实例数 + 屏幕特效（几十到上百），`SetPaused`/`ResetPlayback` 每次暂停/重开都线性遍历（可接受）；真正的问题是 `Dispose` 只清列表、不清 controller 上的 `Sequence`，而 `base.Dispose()` 已经销毁了这些 `Sequence` 正在引用的 `Sprite`/`Material` —— 若同一 skin 之后又被用到一个新池（demo 反复进入、或包预览切换），新池会拿到已被清空的 `_sequences` 而走进内建纹理分支，旧 controller 上的 `Sequence` 则引用已销毁资源。当前调用顺序（`SoloLiveController.OnDestroy` → `ReleaseMaterialAudio`）掩盖了这一点，但它把销毁顺序变成了隐式契约。
- **置信度**：中（结构确定；触发需要“同一 skin 复用”的具体路径，未找到会崩溃的现网调用）
- **建议**：`Dispose` 里遍历 `_controllers` 把 `controller.Sequence = null` 并 `controller.ResetPackPlayback()`；`Apply` 对同一 controller 去重（池重建时不要重复入列）。
- **需实测**：否（可用 EditMode 断言）。

### [P3] 特效池构造期每个实例做两次 `GetComponentsInChildren` + 一次 LINQ 数组分配

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Animation/ParticleSystemController.cs:27`（`Create`）、`:42`、`:58`
- **证据**：
  ```csharp
  if (controller.Sequence == null)
  {
      var layers = controller._particleSystems ?? controller.GetComponentsInChildren<ParticleSystem>(true);
      if (varyBurst)
          controller._fixedSeedLayers = layers.Where(p => !p.useAutoRandomSeed)
              .Select(p => (p, p.randomSeed)).ToArray();
  ```
  以及 `AlignBuiltInHoldBeams` 的 `_renderers ?? GetComponentsInChildren<ParticleSystemRenderer>(true)`。
- **触发**：live 开局建池：`TapEffectView` 5 个池 × 10 条轨道 + `EffectPool` 每个 5 实例 + `LongTapEffectView` 20 个 `EffectPair`，每个实例都跑一次 `Create`。
- **影响**：只在加载期，但实例数多（数百个），每次 `GetComponentsInChildren(true)` 会产生一次数组分配 + 层级遍历，LINQ 再分配两次迭代器；属于加载时长与 GC 峰的一部分（本项目已用 `FrameSpans` 专门度量这一段，说明这是敏感路径）。
- **置信度**：高（代码确定；是否显著需看 `fx.create` span）
- **建议**：在 `Awake` 里统一缓存一次 `ParticleSystem[]`/`ParticleSystemRenderer[]` 并复用；`_fixedSeedLayers` 用一次循环填充，去掉 LINQ。
- **需实测**：是（看 `fx.create` / `fx.pool` FrameSpan 与加载期 GC）。

### [P3] 长条网格 raw-vertex 路径不再自动计算 bounds，代码自行回填 submesh bounds

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/NoteLineView.cs:702`（`Mesh` 与 submesh）、`:714`（`mesh.bounds = mesh.GetSubMesh(0).bounds`）
- **证据**：
  ```csharp
  bool resized = mesh.vertexCount != vertices;
  if (resized) mesh.SetVertexBufferParams(vertices, NoteLineMeshJob.Layout);
  var data = _output.Reinterpret<NoteLineMeshJob.Vertex>(UnsafeUtility.SizeOf<NoteLineMeshJob.Vertices>());
  mesh.SetVertexBufferData(data, 0, 0, vertices);
  if (resized) mesh.SetIndices(_triangles, 0, count * TRAPEZOID_INDEX_COUNT, MeshTopology.Triangles, 0);
  else mesh.SetSubMesh(0, mesh.GetSubMesh(0), MeshUpdateFlags.DontValidateIndices);
  // Raw vertex uploads leave the overall mesh bounds stale. Each layer has one submesh.
  mesh.bounds = mesh.GetSubMesh(0).bounds;
  ```
- **触发**：每帧构建长条网格（所有 live，只要有长条）。
- **影响**：旧路径用 `mesh.SetVertices/SetUVs` 由 Unity 自己算 bounds；新路径改为手工填 VertexBuffer，Unity 不再重算 submesh bounds，代码只能回读 `GetSubMesh(0).bounds` 再赋给 `mesh.bounds`。若该字段在 `SetVertexBufferParams`/`SetIndices` 之后是默认值（size 0），渲染器会被视锥剔除误判 —— 表现是长条在屏幕边缘或某些分辨率下整段消失。这一条无法静态确认（依赖 Unity 6 的 SubMeshDescriptor 语义），故置信度低，但它是本模块新引入的路径且旧路径没有这个风险。
- **置信度**：低（缺少 Unity 6 运行时行为验证；无法在不运行 Unity 的前提下确认 `GetSubMesh(0).bounds` 是否已被填充）
- **建议**：显式 `mesh.SetSubMesh(0, new SubMeshDescriptor { ..., bounds = 手动计算的整体 AABB })`，或用 `mesh.RecalculateBounds()`（有 CPU 代价，可在顶点数变化时才做）。
- **需实测**：是。在真机/编辑器里把镜头拉到使长条大部分出屏，观察是否整段消失。

### [P3] 暂停会永久取消开场倒计时，恢复时不再重放

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/Live/View/LiveFrontView.cs:494`（`Pause` 里 `countdownView?.StopCountdown()`）、`:502`（`Resume` 只恢复特效暂停状态）
- **证据**：
  ```csharp
  public override void Pause()
  {
      CriWare.CriAtomAudioRuntime.StopNotes();
      _hitFxSkin?.SetPaused(true);
      _longTapEffectView?.Silence();
      countdownView?.StopCountdown();      // 停掉协程，Reset() 关掉所有数字
  }

  public override void Resume()
  {
      _hitFxSkin?.SetPaused(false);        // 旧实现在这里 StartCountdown()
  }
  ```
  `CountdownView.StartCountdown` 只由 `LiveFrontView.Countdown()`（`:546`，开局路径）调用。
- **触发**：开局倒计时（`Countdown()` 之后、音乐开始前）期间按暂停，随后恢复。
- **影响**：倒计时数字不再出现，且本局不会再有倒计时；如果“恢复后重放 3-2-1”是设计意图，这里就是回归。反过来，如果删除是有意的（恢复时不该再放倒计时），那 `Countdown()` 之外就没有任何路径能重启被暂停打断的倒计时 —— 需要一次确认。
- **置信度**：中（改动明确；意图需产品/设计确认，未找到替代调用点）
- **建议**：若保留旧行为，在 `Resume` 里按“剩余倒计时时间”重启而不是从头开始（或让 `Pause` 记住协程进度）；若确认新行为，请在文档/注释里写明“倒计时被打断后不再恢复”。
- **需实测**：是。开局倒计时期间暂停 → 恢复。

### [P3] `NumberView.SetHudSkin` 第二次调用会把已缩小的 scale 记成“正常字号”

- **位置**：`Assets/Game/Runtime/OpenSekai.Game/UI/NumberView.cs:86`、对照 `:122-123`、`:163-164`
- **证据**：
  ```csharp
  internal void SetHudSkin(LiveHudSkin skin, string prefix)
  {
      _hudSkin = skin;
      if (_digitsAtNormalScale > 0) _normalScale = transform.localScale;   // :86
      ...
  }
  // :163
  if (_digitsAtNormalScale > 0)
      transform.localScale = _normalScale * Mathf.Min(1f, (float)_digitsAtNormalScale / digitCount);
  ```
- **触发**：同一个 `NumberView` 实例上 `SetHudSkin` 被调用第二次（HUD 皮肤重挂/视图复用），且此时 `UpdateNumber` 已经按位数把 scale 缩小过。
- **影响**：`_normalScale` 被永久写成缩小后的值，此后每次 `UpdateNumber` 都在这个错误基准上再乘一次比例，数字越来越小直至不可读。`Setup`（`:123`）才是采集正确基准的位置。
- **置信度**：低（需要“同一实例二次 SetHudSkin”的路径；目前 `SetupHud` 每次 `BeginSetup` 走一次，若视图整体重建则不触发）
- **建议**：把 `_normalScale` 的采集收敛到 `NumberView.Setup` 一处，`SetHudSkin` 不要碰它。
- **需实测**：否（可写 EditMode 断言）。

---

## 覆盖与未读

**逐行审读（diff 全文 7723 行，全部读过）**：`LiveStages.cs`、`EffectPool.cs`、`ParticleSystemController.cs`、`AudioCatalog.cs`、`LiveMaterialAudio.cs`、`NoteAudioBus.cs`、`NoteSampleMixer.cs`、`SoundManager.cs`、`VolumeService.cs`、`Live/View` 全部 40 个文件、`CriAtomShim.cs`、`PackageAudio.cs`、`PracticeAudioBank.cs`、`NumberView.cs`。

**回到源码复核过的判定**（用于去噪，均已排除，不报）：
- `NoteLineView` 的 `_meshSettingBuffer` 尺寸固定为 `DEFAULT_SPLIT_MESH_COUNT + 10`，而 `DetailForLayer` 只会把它降到 16–100，`detail = max(32, _splitMeshCount)` 后 `sampleCount ≤ 33 < 110`，不会越界/截断（`NoteLineView.cs:115-142`、`:512-530`）。
- `EnsureMeshCapacity` 在扩容前先 `CompleteMesh()`（`NoteLineView.cs:245`），`_output` 的 `Dispose` 不会与在飞的 job 竞争；`_triangles` 的索引填充在 `EnsureMeshCapacity` 内完成，新容量区域不会留零。
- `MaterialAudioPreparation` 的 `Audio.Bind(cue, loop, clip)` 不会撞键：`AlsoUsesOneShot` 只对 `trace/traceCritical` 为真，而这两个槽的 `UsesLoop` 也为真，键 `(cue, true)` 与 `(cue, false)` 不同（`MaterialPackAudio.cs:40-42`、`MaterialAudioPreparation.cs:114-117`）。
- `SoundManager.PreparePracticeAudioAsync` 的早退分支 `_practiceAudio != null` 不会拿到过期 bank：`RegisterPackageAudioClip` 会先 `ReleasePackageAudio()`（`SoundManager.cs:94-114`）。
- `AudioCatalog.PredecodeSoundBundle` 虽删掉了默认 live SE 的预解码表，但 `BUILTIN_HIT_SOUND_BUNDLE = "live/tap_se/live_se_key"` 落在 `live/tap_se` 前缀下，tap/long/trace 等 14 个核心 cue 仍被预解码，`NoteAudioBus.ReadStereo` 的 `clip.GetData` 只是拷贝（`AudioCatalog.cs:533-554`、`LiveConfig.cs:90`）；仅有 `se_live_clear/full_combo/end_*` 变成结果页首播时解码，影响一次性。
- 每音符音频热路径不分配：单层 cue 时 `additional = null`，`Play` 只入队一个 `(Voice, null)`；`_free`/`_active` 复用 `Playback`（`NoteAudioBus.cs:568-609`）。
- `Background2DView.OnMovieError` 走 `SetupStaticBackground → SetupJacket → DisableMovieMode`，`_movieModeActive` 会被清掉，不会卡在 movie 模式（`Background2DView.cs:179-215`、`:249-263`）；未报。
- `ComboView.Excute` 的数字居中算法：`x = (n-1-2k)·a/2`，n=3 时得到 `+a, 0, −a`，与旧实现的 `0.95/0/−0.95` 一致（`ComboView.cs` 的 `right` 累加循环）；不是回归。
- 皮肤纹理所有权：`PrepareSpritesAsync` 的 `textures` 缓存是每次调用（每个 skin）局部的，跨 skin 不共享 `Texture2D`，因此 `LiveSpriteSkin.Dispose` 逐个销毁不会双重释放（`MaterialAudioPreparation.cs:147-171`）；`PackDemo`/`FreeLiveBootData`/`SoloLiveController.OnDestroy` 三处释放路径都会遍历全部 skin。
- 测试覆盖比预期好：`Assets/Tests/PlayMode/AccuracyBarTests.cs` 断言了分档、去重发布、`PlaceBelowLine` 边界；`MaterialPackBackgroundTests` 断言了 `_StageTime` 静止/推进；`NextRushChartLoaderTests` / `NoteLineDrawListTests` / `MaterialPackNoteTests` 覆盖了 `NoteLineView.PrepareMesh/CompleteMesh` 与皮肤连线几何。因此**没有**把它们列为测试缺口。

**只略读**：`MusicInfoView.cs`（+130/−89 的纯动效时序重写，只核了 `_bandFeather`/`SetBandOpen` 与 `PlayDurationSeconds` 的一致性）、`JudgmentView.cs`/`JudgmentDescriptionView.cs` 的皮肤绑定样板、`LiveResultView.cs`/`LiveResultEffectSkin.cs` 的结果特效路径（只核了 `StopPresentation`/`ClearInstance` 的释放）、`LongNoteView.cs`、`FlickNoteView.cs`、`LaneView.cs`、`TapEffectView.cs` 的判定视觉改动（非性能视角）、`ScreenEffectView.cs`。

**未读/无法静态确认**：
- `Assets/Game/Runtime/OpenSekai.Game/Platform/CriWare/CriAtomShim.cs` 剩余约 900 行（只读了 `Play`/`Start`/`StopNotes`/`StopUsingClips`/`SetPitch`/`SetPracticePitch`/`ScheduleEnd`/`ReconcileWithAudio`/`OnSystemSuspend` 及 ACB 缓存段），未覆盖 `CriAtomAudioListenerGuard`、fallback listener 归属、`AudioSyncedUnityTimer` 内部。
- Unity 6 的 `Mesh.GetSubMesh(0).bounds` 在 raw vertex buffer 路径下的真实语义（发现 8 的低置信度来源）。
- 所有真机性能结论（1、2、3、4、5）只做了静态推断，没有 Profiler 数据。

**剩余风险**：最大的是发现 1（动态舞台每帧离屏重渲染）——它只在“买了舞台”的玩家身上出现，商店/运营视角会把它推到主路径；其次是发现 4 的内存预算在低端 Android 上是硬风险（OOM 被包装成 `InvalidDataException`，玩家只看到“练习不可用”）。判定/计分不变量未受影响（本模块改动没有触及判定发布路径，`LiveFrontView.JudgmentNote`/`JudgmentVisualFeedback` 的分叉保留了“每点只发布一次”）。测试侧相对健康：音频新增 3 个真实断言用例，视图侧靠既有 PlayMode 用例兜底。
