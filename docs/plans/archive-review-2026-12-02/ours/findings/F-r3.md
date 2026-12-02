# 模块 F（奖牌 / medals）独立审查 — 审查员 F-R3

- 提交范围：`c8a4891b` → `af6b4f73`（HEAD）
- 范围：`App/UI/Medals`（44 个生产文件，16.2k 新增行）+ `Tools/medal-lab`（2 文件）
- 主视角：性能与资源（缓存复用、逐帧成本、泄漏、O(n²)/无上界参数、同屏 draw call、每帧分配、离线工具成本、测试覆盖）
- 只做静态审查：未运行 Unity、未构建、未改仓库

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | --- |
| 1 | P2 | 奖牌框纹理按 (等级,像素尺寸) 永久缓存、RGBA32 未压缩、无淘汰：单个尺寸单等级 2.6–3.7 MB | `MedalFrames.cs:19`、`:122` | 高 |
| 2 | P3 | 成就圆盘给每块牌预建一个「独立 Canvas」的动画层，即使它永不移动；`MedalPlate` 却是按需创建 | `AchievementMedal.cs:150` | 高 |
| 3 | P3 | `Backwards()` 只按点数判缓存失效：同一 art 换尺寸后仍沿用旧的反向轮廓 | `SpecialPlateArt.MasteryLimit.cs:481`、`:979`、`SpecialPlateArt.MasteryStar.cs:788` | 中 |
| 4 | P3 | 逐帧分配：圆盘的 `DiscCrystals()` 每帧新建数组 | `SpecialPlateArt.MasteryLimit.cs:965`、`:1009` | 高 |
| 5 | P3 | `SpecialPlateArt.Has()` 用「构造整幅 art」回答存在性，且 `AchievementCopy.For` 每次调用都走一遍（含 145 项目标扫描） | `SpecialPlateArt.cs:165`、`AchievementSeriesCopy.cs:143` | 高 |
| 6 | P3 | 27 个 `SpecialPlateArt.*` 系统性复制同一套绘制脚手架，同一文件内都有两份 | `MasteryLimit.cs:438`/`:972` 等 | 高 |
| 7 | P3 | 「不佩戴 / 锁定」切到奖牌时整幅重绘两次并跑两次 TMP 文本测量（注释称只画一次） | `MedalPlate.cs:202-260`、`MedalPicker.cs:355` | 高 |
| 8 | P3 | 每块牌 ≈19 个 Graphic，其中 frame/lights 各占一张 size×tier 专属纹理，无图集：同屏 8 块 ≈150 Graphic | `MedalPlate.cs:79-143`、`MedalFrames.cs:50` | 中 |
| 9 | P3 | medal-lab：整幅画布是一块 `float[]` 像素缓冲（14 级×9 视图估算 ≈200 MB）；成功后不删临时 DLL，`AssemblyResolve` 不注销 | `MedalLab.cs:453`、`medal-lab.ps1:86`/`:140` | 中 |
| 10 | P3 | 新测试钉住了顶点数与包围盒，但没钉住缓存复用与「不该存在的 Canvas」 | `AchievementMedalArtTests.cs:107`、`:241` | 高 |

计数：P0 0 / P1 0 / P2 1 / P3 9。

**模块结论：就「性能与资源」这一视角，没有 P0/P1。** 缓存、虚拟化、逐帧预算三件事做得比预期好（见文末「正面结论」）；风险集中在 ①纹理缓存无上限（唯一 P2）②系统性复制导致同类缺陷改一处漏三处。修完 #1（或至少给缓存加上限/按页释放）后可发布。

---

### [P2] 奖牌框纹理按 (等级,像素尺寸) 永久缓存、RGBA32 未压缩、无淘汰：单个尺寸单等级 2.6–3.7 MB

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalFrames.cs:19`、`:26`、`:50`、`:122-135`；尺寸来源 `AchievementRewardPanel.cs:24`、`DanRewardPanel.cs:21`（640×136）、`DanAwardCeremony.cs:124`（760×160）、`MedalPicker.cs:292` 与 `ProfileView.cs:494`（400×80），另有 `DanView.cs:138`/`:193`/`:528`、`DanCourseOverlay.cs:538`、`DanEditorPanel.cs:152`、`DanPreparePanel.cs:57`、`DanResultPage.cs:163`、`DanSharePanel.cs:86` 共约 11 个不同尺寸。
- **证据**：
  ```csharp
  // MedalFrames.cs:19 —— 只增不删，键里带像素尺寸
  private static readonly Dictionary<(int Tier, int Width, int Height), Task<Frame>> _frames = new();
  //  :51-53 每帧纹理是两张（线条 + 灯心）
  return new Frame(CreateSprite(CreateTexture(name, …, pixels.strokes, TextureWrapMode.Clamp), 100f),
                   CreateSprite(CreateTexture(name + "Lights", …, pixels.lights, TextureWrapMode.Clamp), 100f));
  //  :125-131 未压缩 + HideAndDontSave，静态字典持有 → UnloadUnusedAssets 也收不走
  var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { …, hideFlags = HideFlags.HideAndDontSave };
  ```
  尺寸按 `MedalArt.Render`（`MedalArt.cs:70-75`）算：`density = size.y * 1.5`，`width = 2*ceil((aspect/2 + 0.28)*density)`、`height = 2*ceil(0.75*density)`。
  - 640×136：1076×306 → 1.32 MB/张 × 2 = **2.63 MB / 等级**，5 个等级 13.2 MB；
  - 760×160：1276×360 → 1.84 MB/张 × 2 = **3.67 MB / 等级**；
  - 400×80：668×180 → 0.48 MB/张 × 2 = 0.96 MB / 等级。
- **触发**：依次打开奖牌选择器（400×80，玩家会翻到 初阶～虹阶 各等级）、成就/段位奖励面板（640×136）、段位页与结算页（760×160 等），每出现一个新 (等级,尺寸) 组合就新增两张纹理且此后再不释放。
- **影响**：Android（唯一发行平台）常驻显存/内存按「访问过的页面 × 等级」累加，量级可达 30–60 MB 未压缩纹理；低内存机型在 段位/成就/选择器 来回切换后更容易触发 GC 或 OOM。缓存本身是正确设计（同一 (等级,尺寸) 的牌确实共享），缺的是上限或按页回收。
- **置信度**：高（机制与单张体积可精确复算；总量取决于玩家访问了哪些页面，属区间估计）
- **建议**：给 `_frames`/`_compact` 设上限（如按最近使用 LRU，淘汰时 `Destroy(sprite.texture)` 与 `Destroy(sprite)`），或按页面生命周期 scoped 释放；也可把 `lights` 纹理只在含灯心装饰的等级（≥1）上分配、或与 `strokes` 合并进一张图的两通道。
- **需实测**：是。真机（中低端 Android）连续浏览 奖牌选择器 → 成就奖励 → 段位奖励 后用 Memory Profiler 看 Texture2D 总量与峰值。

---

### [P3] 成就圆盘给每块牌预建一个「独立 Canvas」的动画层，即使它永不移动

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementMedal.cs:150`（另见同文件 `:85`、`:148`）；对照组 `Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialMedalView.cs:61-67`
- **证据**：
  ```csharp
  // AchievementMedal.cs:150 —— 在构造函数里就建，不看这块牌是不是特殊奖牌
  _specialMotion = VectorGraphic.Create("MedalSpecialMotion", _body, ownCanvas: true);
  // SpecialMedalView.cs:62-67 —— 模块自己的正确做法：只有真会动的牌才建，且各占一张 canvas
  bool moving = art.Animated && !muted;
  if (moving && _groundMotion == null) { _groundMotion = VectorGraphic.Create(…, ownCanvas: true); … }
  ```
- **触发**：打开成就页（`AchievementView` 列表行内圆盘 + 「最近解锁」格子，各含一个 `AchievementMedal`），或解锁弹窗 `AchievementUnlockPopup.cs:107`；全库 145 个目标中只有 23 个 tier≥4 稀有 + 4 个 VII/VIII（`SpecialPlateArt.Animated` 覆写），即绝大多数圆盘这一层永远是 `Hide()` 状态。
- **影响**：每块成就圆盘固定多出 `Canvas` + `CanvasRenderer` + `VectorGraphic` 三个组件，同屏 10–20 块圆盘就是 10–20 个多余的批处理根/空 canvas；与 `MedalPlate` 的设计（单测 `AchievementMedalArtTests.cs:241` 明确断言静止奖牌 `GetComponentsInChildren<Canvas>()` 为空）不一致，属同一模块内两套策略。
- **置信度**：高（构造路径无「是否稀有」判断）
- **建议**：仿 `SpecialMedalView.Draw`，在 `BindSpecial` 里第一次遇到 `special.Animated` 时才创建 `_specialMotion`。
- **需实测**：否（结构性问题）；如要量化，Frame Debugger 看成就页的 canvas 数量。

---

### [P3] `Backwards()` 只按点数判缓存失效：同一 art 换尺寸后仍沿用旧的反向轮廓

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.MasteryLimit.cs:481-489` 与 `:979-987`；`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.MasteryStar.cs:788`
- **证据**：
  ```csharp
  private Path Backwards()
  {
      Path outline = OutlinePath;                 // SetSpace() 会重算并重新 Subdivide
      if (_back.Count == outline.Count) return _back;   // ← 只比点数
      _back.Clear(); …                            // 点数相同 → 保留上一尺寸的轮廓
  }
  ```
- **触发**：同一个 art 实例被第二次 `SetSpace`（同一等级/尺寸之外的新空间）。实际路径：`MedalChip.SetWidth`（`MedalChip.cs:134-144`，宽度按文本变化，间隔 8px，滚动中会变）复用同一个 `_special.Art`；`SetWidth` → `SpecialMedalView.Draw` → `art.SetSpace(space)`。α 的轮廓在 8px 级宽度变化下点数**通常**会变但并非必然（`Subdivide(0.12f)` 的取整可能落在相同点数）。
- **影响**：命中时那道反向巡游的光（`m.Stroke(Backwards(), …)`）会沿上一尺寸的轮廓跑，与当前牌面错位/露到牌外；属视觉瑕疵，不影响数值。
- **置信度**：中（缓存判据明显不足；是否真能撞上相同点数取决于 Subdivide 实现，我未逐行验证 `Path.Subdivide` 的点数公式）
- **建议**：缓存失效改由 `SetSpace` 显式置脏（`_back.Clear()`），不要用点数比较。
- **需实测**：是（在奖牌选择器里让一块 α 宽度变化的牌持续滚动，慢放看巡游光是否脱离边框）。

---

### [P3] 逐帧分配：圆盘的 `DiscCrystals()` 每帧新建数组

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.MasteryLimit.cs:965-969`、`:1009-1032`
- **证据**：
  ```csharp
  // :965  DiscMotion 每帧执行
  foreach (Crystal crystal in DiscCrystals())          // :1009 每次 new[] { … } 一个 5–10 元素的数组
  {
      float place = Wrap((-PI * 0.5f - (crystal.Tilt + PI * 0.5f)) / TAU);
      Glint(m, crystal, Math.Max(Passed(head, place, 0.22f), Passed(head, Wrap(1f - place), 0.22f)), 0.6f);
  }
  ```
- **触发**：α / ω / 星 / 银河 / 撕裂 这几种稀有牌的圆盘在成就页「最近解锁」或奖励面板上显示时，每帧一次。
- **影响**：每帧每块稀有圆盘一次短命数组（≈10 个 `Crystal`，几十字节到 200 B），60 fps 下每块 ≈12 KB/s 垃圾；叠上同屏多块稀有圆盘会稳定推高 GC 频率。`VectorMesh` 本身（顶点/索引 list）是复用的，这是这套绘制里少数没复用的地方。
- **置信度**：高
- **建议**：把圆盘的 `Crystal[]` 在 `Arrange()` 里建好并缓存（与 `_crown`/`_cluster` 一致），`DiscMotion` 只读。
- **需实测**：否（代码路径确定；量级很小，属「每帧分配」类整理项）。

---

### [P3] `SpecialPlateArt.Has()` 用「构造整幅 art」回答存在性，`AchievementCopy.For` 每次调用都走一遍

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.cs:165`（`Has`）、`:171-188`（`Create`）、`:72-89`（`MedalStep.TryOf` 遍历 145 项）；调用点 `Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalLook.cs:64`、`Assets/Game/Runtime/OpenSekai/App/UI/Achievements/AchievementSeriesCopy.cs:143`
- **证据**：
  ```csharp
  internal static bool Has(string faceId) => Create(faceId) != null;   // 只判空，却造了整个绘制对象
  …
  foreach (AchievementGoal other in AchievementGoals.All) { … }        // 每次 Create 线性扫 145 条
  // AchievementSeriesCopy.cs:143 —— AchievementCopy.For 未走缓存，每次绑定都会到这里
  if (SpecialPlateArt.Has(goal.MedalFaceId)) emblem = goal.MedalFaceId;
  ```
- **触发**：成就页每次行/圆盘 `Bind`、段位牌的 `MedalLook.Of(DanDefinition)`（`MedalLook.cs:61-69`）、奖励箱、`MedalCopy.Name` 等，均调用 `AchievementCopy.For` → `Has` → `Create`（含 `new Path()`、`DiscPeaks()` 等数组）。
- **影响**：每次绑定多一次 145 项线性扫描 + 一次注定被丢弃的 art 构造；滚动成就页时是持续的小额 GC 压力，且把「纯谓词」变成了分配点（`MedalEmblemArt.Has` 就正确用了 `Draw(null, id, default)` 的判空写法，两处不一致）。
- **置信度**：高
- **建议**：`Has` 走缓存字典（`Dictionary<string,bool>`）或给 `SpecialPlateArt` 加一个不分配实例的 series 判定；`AchievementCopy.For` 对 goal id 结果做记忆化。
- **需实测**：否。

---

### [P3] 27 个 `SpecialPlateArt.*` 系统性复制同一套绘制脚手架，同一文件内都有两份

- **位置**（代表位置，共 27 个 art 文件）：
  - `Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.MasteryLimit.cs:438` 与 `:972`（同一个文件里 `Wrap` 两份）
  - 同文件 `:477` 与 `:975`（`Met` 两份）、`:481` 与 `:979`（`Backwards` 两份）
  - `Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.MasteryStar.cs:788`（`Backwards` 第三份）；`MasteryLimit.cs:454` 的 `Thinned` 与 `:441` 的 `Ridge` 在 `SpecialPlateArt.Mastery.cs` 亦各有一份
  - 与基类重复：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.cs:467` `Passed` 与各处 `Wrap` 是同一段环形取模
- **证据**：
  ```csharp
  // MasteryLimit.cs:438 与 :972 —— 逐字相同
  private static float Wrap(float value) => value - (float)Math.Floor(value);
  // MasteryLimit.cs:481 与 :979 —— 逐字相同（含注释）
  private Path Backwards() { Path outline = OutlinePath; if (_back.Count == outline.Count) return _back; … }
  ```
- **触发**：不触发运行时故障，是维护成本。
- **影响**：上面第 3 条（`Backwards` 缓存失效）就是「同一段代码三份」的直接后果——修一处漏两处；`Wrap` 与基类 `Passed` 的取模语义也各写一遍。9k 行绘制代码里这类重复是后续改动的放大器。
- **置信度**：高
- **建议**：把 `Wrap`/`Met`/`Passed`/`Backwards`/`Thinned`/`Ridge` 提到 `SpecialPlateArt` 基类（现在分散 3 份 + 基类 1 份），`_back` 由基类在 `SetSpace` 里一并置脏。
- **需实测**：否。

---

### [P3] 「不佩戴 / 锁定」切到奖牌时整幅重绘两次并跑两次 TMP 文本测量

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPlate.cs:194-247`（`SetLocked`/`SetLook`/`Apply`）、`:250-260`（`Space()` 里的 `GetPreferredValues`）；调用点 `Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPicker.cs:353-358`
- **证据**：
  ```csharp
  // MedalPicker.cs:353-358 —— 注释称「先解锁再设 look，所以只画一次」
  MedalLook look = MedalLook.Of(medal);
  _plate.SetLocked(false);   // ← 此刻 _locked 由 SetEmpty 的 true 变 false，立即 Apply() 一次（画的还是旧 look）
  _plate.SetLook(look);      // ← 再 Apply() 一次 → SetSpace()：Outline + Subdivide + Arrange 全重算
  ```
  `Apply()` 每次都会跑 `_special.Draw`（`SetSpace` = `Outline` + `Subdivide(0.12f)` + `Arrange`）与 `Space()` 里的 `_label.GetPreferredValues(_look.Label)`（TMP 排版测量）。
- **触发**：选择器里某一行从「不佩戴」（`SetEmpty` 把 `_locked = true`）滚动换成真奖牌，或任何「锁定 → 解锁」的状态切换。
- **影响**：一次切换两倍的可视化重绘成本（特殊奖牌的 `Arrange` 里有 60–150 点路径与数组分配），以及两次 TMP 文本测量。单次不致命，但它是「绑定预算 4 块牌/帧」（`MedalPicker.cs:115`）里的浪费，且注释与实现相反会误导后续维护者。
- **置信度**：高
- **建议**：`SetLocked` 增加「延迟 Apply」或让 `SetLook` 接收 locked 参数，一次落地；或 `Apply` 里对 `(Art, Tier, Label, locked)` 做脏检查。
- **需实测**：否。

---

### [P3] 每块牌 ≈19 个 Graphic，其中 frame/lights 各占一张 size×tier 专属纹理，无图集

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalPlate.cs:79-143`（13 个 Image + 4 个 TMP + 1 个 VectorGraphic 徽记 + 2 个特殊层）；`Assets/Game/Runtime/OpenSekai/App/UI/Medals/MedalFrames.cs:50-53`、`:119-120`
- **证据**：
  ```csharp
  // MedalPlate.cs:96-136 —— Pattern/PatternFade/Light/Band/Divider/GradeGround/GradeLine/Shine/Rim/Frame/FrameLights/Glow/Face
  _frame = Picture("Frame", Root, null);
  _frameLights = Picture("FrameLights", Root, null);   // 第二张专属纹理
  ```
- **触发**：同一屏出现多块牌（选择器 8 块、个人信息 2 块、段位页 3–4 块）且等级不同。
- **影响**：每块牌 13 张 Image 中有 2 张是「本尺寸 + 本等级」独一无二的纹理（`Frame`/`FrameLights`），等级一混排就无法合批；`Pattern` 走 `Image.Type.Tiled`、`Mask` 组件又各自打断批次。同屏 8 块牌 ≈150 个 Graphic，其中约 16 次必须的纹理切换 + `Mask` 产生的 stencil 切换。这是「奖牌同屏」真正的 draw call 成本来源，比每帧网格重建更贵。
- **置信度**：中（Graphic/纹理数可数；实际 SetPass 数需 Frame Debugger 确认，`Mask` 与 Tiled 的合批行为依赖 URP/uGUI 版本）
- **建议**：把同一尺寸的 `Frame`+`FrameLights` 合成一张图（R/G/B 与 A 分开用两个 Image 引用同一纹理的不同 UV 区域），或把 5 个等级的各尺寸框打进一张图集；`Glow`/`Pattern`/`Rim` 这类 `LibraryShapes` 生成的图已在别处共享，可优先处理 frame 两张。
- **需实测**：是（Frame Debugger / 真机 SetPass calls，成就页与奖牌选择器各测一次）。

---

### [P3] medal-lab：整幅画布是一块 `float[]` 像素缓冲；临时 DLL 与 `AssemblyResolve` 未清理

- **位置**：`Tools/medal-lab/MedalLab.cs:453-467`（`Canvas` 构造）、`:281`（一次性按总布局建画布）；`Tools/medal-lab.ps1:86-87`、`:140-145`、`:125`
- **证据**：
  ```csharp
  // MedalLab.cs:461
  _pixels = new float[width * height * 3];     // 一整张图一个数组；14 级 × 9 种视图
  // :281
  var canvas = new Canvas((int)Math.Ceiling(Math.Max(width, 200f) * scale), (int)Math.Ceiling(Math.Max(y, 60f) * scale), _sheet);
  // medal-lab.ps1:86-87 —— dll 只在失败/CompileOnly 分支 Remove-Item
  $dll = Join-Path $work ("OpenSekai.App.{0}.dll" -f [Guid]::NewGuid().ToString('N'));
  // :140 —— 处理器加了不摘
  [AppDomain]::CurrentDomain.add_AssemblyResolve({ … })
  ```
- **触发**：`pwsh -File Tools/medal-lab.ps1 -Series FCLVL -Out …`（14 级 × 9 视图，默认 `-Scale 1.25`）。
- **影响**：按行高 ≈900 单位、宽 ≈900 单位 ×1.25 估算，画布 ≈1125×15750 px，`float[]` ≈212 MB 单次连续分配（LOH），叠加 `Tone()` 每次两块额外画布；工具会明显抖动甚至 OOM。成功路径不删 `%TEMP%\medal-lab\OpenSekai.App.<guid>.dll`，反复跑会一直堆；同一 pwsh 进程里多次执行脚本会叠加 `AssemblyResolve` 处理器（`-File` 每次新进程，影响有限）。
- **置信度**：中（量级是按 `-Only all` 与 14 级估算，默认参数/单系列会小很多；DLL 与处理器问题确定）
- **建议**：画布改成按行流式渲染并直接写 PNG 的 scanline（或分块出图），至少给 `-Only` 之外的组合加尺寸上限；`finally` 里删 `$dll` 并摘除处理器。
- **需实测**：是（跑一次 `-Series FCLVL`，看峰值工作集与耗时）。

---

### [P3] 新测试钉住了顶点数与包围盒，但没钉住缓存复用与「不该存在的 Canvas」

- **位置**：`Assets/Tests/EditMode/App/AchievementMedalArtTests.cs:107-148`（顶点/包围盒/透明度）、`:234-248`（静止奖牌不建 canvas —— 只测了 `MedalPlate`）、`:241`；`Assets/Tests/EditMode/App/MedalPickerTests.cs:58-68`（虚拟化池上限）
- **证据**：
  ```csharp
  // AchievementMedalArtTests.cs:125 / :133 —— 只约束数量
  Assert.That(vertices, Is.LessThan(AchievementGoals.Find(id).MedalRare ? 6000 : 3000), …);
  Assert.That(mesh.Vertices.Count, Is.LessThan(5000), id + " " + name + " is drawn every frame");
  // :241 —— 这条断言只对 MedalPlate 生效；AchievementMedal 的同类断言不存在
  Assert.That(plate.Root.GetComponentsInChildren<Canvas>(true), Is.Empty, "no canvas of its own");
  ```
- **触发**：不触发故障；是覆盖缺口。
- **影响**：第 2 条（成就圆盘预建独立 Canvas）本可以被一条对称断言挡住；`MedalFrames` 的复用/淘汰、每帧分配都没有任何回归保护——顶点数达标但每帧新建数组、或缓存永不清，测试全绿。
- **置信度**：高
- **建议**：补三条：①`AchievementMedal` 在绑定非特殊目标后 `GetComponentsInChildren<Canvas>()` 为空；②`MedalFrames.GetAsync(tier,size)` 两次返回同一个 `Task`（同一 sprite）；③给 `DiscMotion`/`FrameMotion` 一次「连续 60 帧的分配字节数」上限（可用 `GC.GetAllocatedBytesForCurrentThread`）。
- **需实测**：否。

---

## 覆盖与未读

**逐行读完**（13 个文件）：`SpecialPlateArt.cs`、`SpecialPlateArt.MasteryLimit.cs`（1140 行全）、`SpecialPlateArt.Omega.cs`、`MedalArt.cs`、`MedalPlate.cs`、`MedalChip.cs`、`MedalFrames.cs`、`SpecialMedalView.cs`、`MedalPicker.cs`、`MedalLook.cs`、`MedalGradePicker.cs`、`MedalGradeTicker.cs`、`DanSpecialPlates.cs`；工具与测试：`Tools/medal-lab.ps1`、`Tools/medal-lab/MedalLab.cs`、`AchievementMedalArtTests.cs`。为判断调用方/预算，另读了 `VectorGraphic.cs`、`VectorMesh.cs`（前 120 行）、`AchievementMedal.cs`、`AchievementCopy.cs`（节选）、`AchievementGoals.cs`（全 145 条数据）、`AchievementView.cs`（节选）、`AchievementSeriesCopy.cs`（节选）、`ProfileView.cs`（节选）、`LibraryModal.cs`（节选）。

**只做定向扫描，未逐行读**（24 个 art 文件，约 7k 行）：`SpecialPlateArt.{AnotherSong, ChartMap, Chromatic, ComboRelay, DanClears, Flawless, Fletching, FullComboCount, Halo, Keystrokes, LongJourney, Mastery, MasteryCorrupt, MasteryEarly, MasteryGalaxy, MasteryOverlimit, MasteryStar, Mended, NearMiss, OneMoreTry, PracticeDiary, RankingStars, Review, Setlist, Silk, Stamina, Tendon, Tuner}`。对这些文件我查的是：循环是否依赖参数（`for (float …; … += …)` 共 5 处，全部按牌宽/牌高分段，有界）、`Emblem`/`Disc` 是否用到 `Space`（结论：**都没有**，所以 `MedalEmblemView`/`AchievementMedal` 在未 `SetSpace` 的情况下调用是安全的，不算缺陷）、逐帧路径里的数组分配。`MasteryStar.cs` 只读了 60–389 行、`MasteryCorrupt.cs` 只读了 60–199 行。

**未读**：`Assets/Tests/EditMode/App/MedalPickerTests.cs` 全文（只提取了测试名与断言要点）；`.review/diffs/module-F.diff` 未逐块读（本模块 46 个文件全部是「+」新增，直接读源码等价且行号就是源码行号）。

**剩余风险**：
1. `SpecialPlateArt.*` 的 24 个未逐行读的文件里可能存在「某个参数的取值域没被测试覆盖」的绘制越界/除零（`Check` 测试只用了 aspect 5 / 4 / 2 三个空间，而实际还有 640×136≈4.7、760×160≈4.75、258×60≈4.3、84×42=2 等；这些都在测试附近，风险不高）。
2. 三条 `P3` 的量化（纹理总量、medal-lab 峰值、SetPass 数）都只给了估算，需要真机/工具实测才能定级；若实测显示中低端机常驻纹理已过百 MB，第 1 条应升 P1。
3. 我这条线没有覆盖「奖牌规则算错」（等级/稀有/进度/解锁），只覆盖绘制与资源；规则侧请以规则审查员为准。
