# 模块 C（素材包 / material packs）独立审查报告 — C-R2

- **范围**：`c8a4891b..af6b4f73`，`Assets/Game/Runtime/OpenSekai.Core/Packaging/`（13 文件）、`App/UI/Packs/`（11 文件）、`Infrastructure/Packages/`（12 文件）、`App/Playback/MaterialAudioPreparation.cs`、`Game/Assets/AssetBundle*`、`Game/Shared/Packages/SongPackageStorage.cs`。共 60 文件（生产 39 / 测试 21），14337 行 diff。
- **主视角**：数据与契约（manifest schema/版本/必填项、pack 与内置资源优先级与缺失回退、各 slot catalog 键一致性、资源 id 冲突、逐槽音频覆盖的单位、老 preset/旧索引迁移、校验错误是否被吞、culture/大小写/路径规范化）。
- **方法**：静态阅读 diff 与源码全文，逐条回到源码确认行号；未运行 Unity、未构建、未改仓库。**未读**上一轮归档的 3 份模块 C 原始报告（`docs/plans/archive-review-2026-12-02/C-*.md`）以保持独立性，只在收尾时读了已合并版 `docs/plans/code-review-2026-12-02.md` 的「C 素材包」一节做去重。

## 汇总

| # | 级别 | 标题 | 位置 | 置信度 |
| --- | --- | --- | --- | ---: |
| 1 | P2 | 混搭里编辑任一类别会静默清空该类的逐槽指定，且界面无处查看/重建 | `PackCategoryPage.cs:308-315` | 高 |
| 2 | P2 | 循环类音频槽只播 `loopFrames` 区间，WAV 前段永不播放；试听却播整段 | `MaterialAudioPreparation.cs:113-116`、`PackMedia.cs:203-207` | 高 |
| 3 | P3 | `CheckPath` 用 `string.IsNormalized()`（Unicode NFC）当路径合法性检查 | `MaterialPackManifest.cs:412-420` | 中 |
| 4 | P3 | 只写 `layout` 的 combo 组被拒，与自身错误文案矛盾 | `MaterialPackManifest.cs:143` | 高 |
| 5 | P3 | 清单字符串字段无长度上限，二进制却有（不可信输入） | `MaterialPackManifest.cs:429-437` | 中 |
| 6 | P3 | 谱面 Ranking 查询的 10 分钟冷却也作用于「本地文件读不出」，提示文案与实际原因不符 | `ChartRankLookup.cs:79-106` | 高 |
| 7 | P3 | `SongPackageSource.Read` 吞掉全部解析异常，来源损坏时 Ranked 状态静默变 Unranked | `SongPackageSource.cs:75-89` | 中 |
| 8 | P3 | 演示启动用 `catch (NullReferenceException)` 兜底，真 bug 被降级成一句提示 | `PackDemo.cs:174-180` | 高 |

严重度合计：P0 0 / P1 0 / P2 2 / P3 6。

> 说明：另有 10 条我在本轮同样看到、但已列在上一轮合并报告「C 素材包」一节的问题（导入时主线程解码 PNG、图标主线程解码、保存/卸载主线程同步、ZIP 项数上限晚于物化、卸载时预算复核导致卸载被拒、卸载后目录延迟回收、双索引不可读无恢复入口、内置音符预览 Sprite 泄漏、`PlayHistoryPath` 抛异常逃出 `LoadSummaries`、`CommunityRanks` 直连 `Resources.Load`）。按要求**不重复报告**，见文末「已知未修」。

---

### [P2] 1. 混搭里编辑任一类别会静默清空该类的逐槽指定，且界面无处查看/重建

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackCategoryPage.cs:308-315`
- **证据**：
  ```csharp
  private void Edit(Action<MaterialGroupSelection> change, string success)
  {
      MaterialPackConfiguration next = Screen.BeginEdit();
      MaterialGroupSelection selection = next.Get(_category);
      change(selection);
      selection.Overrides.Clear();          // 该类别所有逐槽指定被清掉
      Screen.Save(next, success + "，下一次开局生效");
  }
  ```
- **触发**：导入一个带 `extensions["opensekai.preset"].categories.audio.overrides` 的包（例如样包把 `audio.tap` 固定成 `null`=内置、把 `audio.perfect` 固定到某个补充组）→ 在详情页点「使用整合包」→ 点模式卡切到混搭（`MaterialPackStore.cs:639-643` 此时才把预设里的 `Overrides` 拷进混搭）→ 在「音效」类别里只是把某个组上移/下移、启用或停用一个组 → 保存。
- **影响**：这次「调整顺序」会把该类别里所有逐槽指定一起丢掉，被固定为「强制内置」的 `audio.tap` 改回播放该组的 WAV，被固定到别的组的 `audio.perfect` 改回优先级查找；成功提示只说「已调整顺序」。界面上既看不到这些逐槽指定，也无法重建（`PackPanels.cs:169` 的 `OpenBuiltin(..., onlySlot)` 从未被传入非 null 的槽位，全仓库无任何 `Overrides[...] =` 写入点）；卸载确认框却会列举「将移除 N 项单独指定」（`PackPanels.cs:555-559`），玩家从没机会制造它们。文档与实现相反：`docs/operations/material-pack-audio.md:53` 写「把该预设载入混搭后，可以独立编辑复制过来的逐槽选择」。
- **置信度**：高（代码路径唯一，无其它 `Overrides` 写点）。
- **建议**：编辑时保留未被本次改动涉及的槽位（或至少保留 `Groups` 里仍启用组的 scope），并在被清空时明确提示；或者补上逐槽选择界面，让文档成立。
- **需实测**：否（代码级），但建议真机走一遍「预设→混搭→拖动顺序→听空敲」。

### [P2] 2. 循环类音频槽只播 `loopFrames` 区间，WAV 前段永不播放；试听却播整段

- **位置**：`Assets/Game/Runtime/OpenSekai/App/Playback/MaterialAudioPreparation.cs:113-116`；`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackMedia.cs:203-207`
- **证据**：
  ```csharp
  // MaterialAudioPreparation：循环槽只解码 [Start,End) 并整段 loop
  var clip = await GetClipAsync(media, media.Start, media.End);
  Audio.Bind(cue, MaterialPackAudio.UsesLoop(binding.Slot), clip);
  ```
  ```csharp
  // PackMedia（试听）：从第 0 帧播到 Frames，忽略 Start/End
  MaterialPackWave read = MaterialPackWave.Read(bytes);
  return (read, read.Decode(bytes, 0, read.Frames));
  ```
- **触发**：按文档的样包方式制包——`audio.long` 的 WAV 共 5760 帧、`loopFrames: [480, 5280]`（`docs/operations/material-pack-audio.md:7`）。`UsesLoop` 只包含 `audio.long`/`longCritical`/`trace`/`traceCritical`，其中只有 `trace*` 还有 `AlsoUsesOneShot` 分支；`long`/`longCritical` 没有单次分支。
- **影响**：长按音的前 480 帧（作者通常写成 attack/起音）在游戏里**永远不会播出**，按住长条时是从循环点中间开始，听感是「没有起音、直接进循环」；而资源包页的「试听」播的是整段（含起音），作者按试听调出来的声音和实机不是同一个，且清单里没有任何字段能表达「先播一遍再循环」。`audio.trace` 的按住段同样如此（单次触发正常）。
- **置信度**：高（`UsesLoop`/`AlsoUsesOneShot` 与两处解码区间都是硬编码）。缺的信息：上游 CRI 原版长音 cue 是否本来就设计成纯循环（若是，则影响降为「试听与实机不一致」）。
- **建议**：给 `UsesLoop` 槽增加「intro 帧数」或「先单次再循环」的语义，或让试听只播 `[Start,End)` 以与实机一致；至少在制包文档里写明前段不播。
- **需实测**：是（用样包长音听按住时的起音；对比试听与实机）。

### [P3] 3. `CheckPath` 用 `string.IsNormalized()`（Unicode NFC）当路径合法性检查

- **位置**：`Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialPackManifest.cs:412-420`
- **证据**：
  ```csharp
  if (string.IsNullOrEmpty(path) || path.Length > 512 || !path.IsNormalized() ||
      path.Any(c => c < 32 || "\\:\"*?<>|".Contains(c)))
      throw new InvalidDataException("无效的资源包路径 " + path);
  ```
- **触发**：`MaterialPackArchive.Unpack` 对**每个 ZIP 条目**调用 `CheckPath`（`MaterialPackArchive.cs:35`）。在 macOS 上打包时，APFS/HFS+ 返回的文件名是 NFD 分解形式（例如日文「ジャケット」或带浊点的假名、韩文），`"…".IsNormalized()` 默认按 `NormalizationForm.FormC` 判定，NFD 一律返回 false。
- **影响**：这类 ZIP 一个文件都装不进去，报「无效的资源包路径 <名字>」，而路径本身完全合法——非拉丁语作者（尤其中文/日文歌名素材）会在 macOS 上遇到无法解释的拒绝。这个检查想防的（`..`、结尾点/空格、DOS 设备名）后面的代码已经单独做了。
- **置信度**：中。缺的信息：没有 macOS 产出的真实 NFD zip 可验证 Unity/IL2CPP 下 `IsNormalized` 的行为；也无法确认作者实际用什么工具打包。
- **建议**：删掉 `!path.IsNormalized()`（或改成对 `NormalizationForm.FormD` 的检查以提示而非拒绝）。
- **需实测**：是（macOS 打包一个含日文文件名的素材包导入）。

### [P3] 4. 只写 `layout` 的 combo 组被拒，与自身错误文案矛盾

- **位置**：`Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialPackManifest.cs:143`（`layout` 解析在 `:135-142`）
- **证据**：
  ```csharp
  if (group["slots"] is not JObject slots || !slots.HasValues && result.Layout == null)
      throw Error(group, "需要槽位或 连击布局");
  ```
- **触发**：combo 组只想调整内置连击数字的位置与缩放、不提供任何美术：`{"id":"g","category":"combo","layout":{...}}`（不写 `slots` 键）。`group["slots"]` 为 null ⇒ `is not JObject` 为真 ⇒ 直接抛「需要槽位或 连击布局」。补一个空的 `"slots": {}` 就能通过（`MaterialPackStore.cs:384` 只要求 combo 组的音频槽数为 0）。
- **影响**：错误文案明确说「槽位**或**连击布局」二者其一即可，照做却仍被拒；作者只能靠试错发现要写空对象。解析器/解析器后续代码（`MaterialPackResolver.ComboLayoutSource`、`MaterialPackStore.Bind` 的 layout 查找）都支持「只有 layout 的组」。
- **置信度**：高（纯代码路径，无上层补偿）。
- **建议**：把条件改成 `group["slots"] is not JObject slots` 单独判定，`HasValues`/`Layout` 作为「二者都空才报错」。
- **需实测**：否。

### [P3] 5. 清单字符串字段无长度上限，二进制却有（不可信输入）

- **位置**：`Assets/Game/Runtime/OpenSekai.Core/Packaging/MaterialPackManifest.cs:429-437`（`Id`/`Required`），使用点 `:191`、`:204`、`:112`
- **证据**：
  ```csharp
  private static string Id(JObject obj, string key)
  {
      string value = Required(obj, key);
      if (!_id.IsMatch(value)) throw Error(obj[key], "无效 ID");   // 正则无长度上限
      return value;
  }
  private static string Required(JObject obj, string key) => obj[key]?.Type == JTokenType.String
      && !string.IsNullOrWhiteSpace((string)obj[key]) ? (string)obj[key] : throw Error(obj, "需要字符串 " + key);
  ```
- **触发**：媒体文件（8 MiB/个、合计 32 MiB）与清单（256 KiB）都有上限，但 `packId` 只受 `CheckPath` 的 512 字符限制，`displayName`、`version`、`extensions["opensekai.metadata"].icon` 之外的元数据、预设 `name`、组 `id` 完全无上限。构造一个 `displayName` 为 200 KB 的包（清单仍在 256 KiB 内）即可导入成功。
- **影响**：这个字符串会被资源包页每行、每个标签渲染（`PackDetailPage` 的 `_name` 还开了 `enableAutoSizing`），并原样写进 `state.json`（每次 `List()`/`Commit` 都整体 JSON 往返）；TMP 对超长文本会报字符数上限并停止排版，列表重建变慢甚至卡住。导入阶段对此没有任何提示。
- **置信度**：中。缺的信息：没实测 TMP 在 200 KB 文本下的具体表现（卡顿还是仅报错），也没实测 `state.json` 膨胀后的保存耗时。
- **建议**：在 `Required`/`Id` 上加统一长度上限（例如 id ≤64、displayName/version/预设名 ≤128），超限按「无效资源包」拒绝。
- **需实测**：是（构造超长 displayName 的包导入并打开资源包页）。

### [P3] 6. 谱面 Ranking 查询的 10 分钟冷却也作用于「本地文件读不出」，提示文案与实际原因不符

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/ChartRankLookup.cs:79-106`
- **证据**：
  ```csharp
  catch (Exception e) when (e is IOException or UnauthorizedAccessException)
  {
      return new RankCheck(RankCheckOutcome.Unreadable, "无法读取本地谱面文件");
  }
  finally
  {
      if (!networkFailed) _refreshAfter[key] = DateTime.UtcNow.AddMinutes(10);
      _active.Remove(key);
  }
  ```
- **触发**：曲包缺少/损坏谱面文件（`ScoreKey` 为空或读文件抛 `IOException`），玩家点一次「检查 Ranked 状态」拿到「无法读取本地谱面文件」；10 分钟内再点，`_refreshAfter` 命中 → 返回「刚收到服务器响应，请 N 分钟后再试」。
- **影响**：本地文件问题被伪装成服务器限流，玩家会以为要等服务器；同时这条错误也拿不到重试入口（修好文件后仍要等 10 分钟）。附带：`_refreshAfter` 是静态字典，只增不减（每个 key 一条记录）。
- **置信度**：高（`networkFailed` 只在 `SonolusException` 分支被置位）。
- **建议**：只在网络成功/失败后设置冷却；`Unreadable` 分支跳过冷却，并把文案分开。
- **需实测**：否。

### [P3] 7. `SongPackageSource.Read` 吞掉全部解析异常，来源损坏时 Ranked 状态静默变 Unranked

- **位置**：`Assets/Game/Runtime/OpenSekai/Infrastructure/Packages/SongPackageSource.cs:75-89`（`ReadRecord`），调用点 `:55-64`、`SongLibraryCache.cs:229`
- **证据**：
  ```csharp
  catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
  {
      return null;   // 没有日志、没有诊断
  }
  ```
- **触发**：曲包目录里的 `web-source.json`（`WriteWeb` 用 `AtomicFile` 写，但用户/工具可能改坏）或 `sonolus-source.json` 被改成非法 JSON（或超过 16 MiB）→ `SongPackageSource.Read` 返回 null → `SongPackageItem.RankKey = ChartRankCache.Key(null) = null` → `ChartRankLookup.CachedLabel` 直接返回 `UNRANKED`（`:149-150`），另外缓存快照里 `sourcePageUrl` 等字段也按 null 写回，损坏被固化。
- **影响**：一个明明是 Ranked 的谱面在曲库里显示 Unranked，玩家无法判断原因；`ChartRankCache` 里按旧 key 存的判定文件变成孤儿但继续占空间。全流程没有任何日志。
- **置信度**：中（需要文件被外部损坏；`AtomicFile` 正常路径不会产生坏文件）。
- **建议**：`ReadRecord` 至少 `Debug.LogWarning` 一次，并让 `SongPackageItem` 记录「来源不可读」以便界面显示。
- **需实测**：否。

### [P3] 8. 演示启动用 `catch (NullReferenceException)` 兜底，真 bug 被降级成一句提示

- **位置**：`Assets/Game/Runtime/OpenSekai/App/UI/Packs/PackDemo.cs:174-180`
- **证据**：
  ```csharp
  catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or InvalidOperationException
      or UnityException or ArgumentException or NullReferenceException)
  {
      Debug.LogWarning("[PackDemo] " + e);
      Error = e is InvalidDataException or IOException ? e.Message : "演示暂时无法播放。";
  }
  ```
- **触发**：`PackDemo.StartAsync` 里跑的是完整的一局（`RuntimeChartConverter`、`MaterialAudioPreparation`、`LiveDemoController.CreateAsync`）；任何一处空引用/参数异常都被当成「演示暂时无法播放」。
- **影响**：这是资源包页唯一的实机验证入口（也是判定特效/结算演出唯一能就地看到的地方）；真 bug 只会留一条 `Debug.LogWarning`，页面照常可用，因此发布版里可以长期不被发现。同时 `ArgumentException` 覆盖了 `LiveSpriteSkin.Bind` 的 `Dictionary.Add` 重复键——那正是「同一槽被绑定两次」的信号，被吞掉后表现为「演示不播」。
- **置信度**：高（代码）。影响大小取决于演示路径本身有多少 bug，故列 P3 而非 P2。
- **建议**：只捕获预期内的读文件/数据错误；把意外异常上报（`Debug.LogException` + 页面显示「演示出错」并带类型），或至少在 `Error` 里区分。
- **需实测**：否。

---

## 已核对、未发现问题的点（覆盖我的主视角）

- **slot catalog 键一致性**：`MaterialPackAudio._cues`（22 槽）与 `MaterialSlotCatalog._audio` 键集合完全一致；cue 字符串与 `LiveSoundDefine`/`Game` 侧实际播放的常量逐一对应（`se_live_*` 13 个打击 cue 加 `SE_LIVE_COUNT_DOWN`、`se_live_clear/full_combo/all_perfect`、`se_live_start`、`se_live_end_finish/clear/perfect/all_perfect` 全部命中，大小写一致）。`MaterialNoteSlots`（16 非箭头槽 + 箭头族）与 `MaterialSlotCatalog._noteHeads` 一致。
- **优先级与缺失回退**：`MaterialPackResolver.ResolveSlots` 逐槽取「启用列表里第一个提供该槽的组」，逐槽指定优先、`null` 表示强制内置（`Reason="override"`），与文档一致；未绑定的槽在渲染端按槽回退到 prefab 内置 sprite（`LiveSpriteSkin.SpriteRendererBaseline.Draw` 的 fallback 分支），部分覆盖的皮肤不会整片消失。
- **内置套装（built-in set）传播**：`MaterialPackStore.Capture` → `MaterialAudioPreparation.Builtin` → `PlayService.cs:140-141` `WithBuiltinSets(...)` 与 `PackDemo.cs:153-155` 同一路径，0/1 基换算在 `FromLegacy`/`WithBuiltinSets` 两侧一致；`SaveBuiltinBundle` 同时同步 `Preset.BuiltinSets` 与 `Builtin`，两处不会分叉。
- **旧索引迁移**：`Builtin` 缺失时读旧设置并只存内存、`Mode` 缺失时按「已启用外部组 或 两套内置不同 → 混搭，否则内置预设那一套」推断（`MaterialPackStore.cs:315-337`），迁移幂等；`MetadataVersion` 0→1 的 `BackfillMetadataAsync` 会重读 pack.json 并校验摘要，且替换前检查 `_sessions`。
- **id 冲突/覆盖**：`packId` 受 `[a-z][a-z0-9.-]*` 与 `CheckPath` 约束、组 id 唯一性检查、`GroupReference = packId/digest/groupId` 三段可解析且 digest 必为 64 hex、同类别 `Dictionary` 用 `StringComparer.Ordinal`；zip 内路径做大小写冲突检测（`MaterialPackArchive.cs:37-44`），manifest 内的 PNG/WAV 引用按 Ordinal 精确匹配（大小写不符即报「找不到」）。
- **culture**：层/遮罩键用 `InvariantCulture`（`MaterialBackgroundScene.cs:14-15`），判定等级用 `NumberStyles.None` + `InvariantCulture`（`ChartRankCache.cs:131`），JSON 读取关掉了 `DateParseHandling` 并且重复键报错。
- **音频单位**：manifest 没有逐槽增益字段；两条播放路径都把线性音量交给 `AudioSource.volume = _volume * VolumeScale`（`CriAtomShim.cs:824`），采样率限制 44.1/48 kHz、位深 16、声道 1-2 并在 `MaterialPackWave.Read` 校验（byteRate/blockAlign 也核对）；`AlsoUsesOneShot` 让 `trace*` 同时绑定循环与单次两个 key，`LiveMaterialAudio.Bind` 的 `Dictionary.Add` 不会撞键。
- **预算**：音频按 `(hash,start,end)` 去重累计 `frames*channels*4`，纹理按 hash 去重累计 `w*h*4`，上限各 32 MiB，超限抛 `InvalidDataException` 并在保存/开局时被捕获成提示。
- **写盘原子性**：`Commit` 先写 `.bak`（旧状态）再写主索引，`CollectOrphans(上一代 ∪ 当前)`，两次提交之内都不会删掉仍被引用的媒体；`CheckWritable` 以 `_sessions` 挡住局内写入，`PlayService` 在未交接时 `finally` 里释放全部皮肤与音频（`_sessions` 归零）。

## 覆盖与未读

- **逐行读**：`Core/Packaging` 全部 13 个文件；`MaterialPackStore.cs`、`MaterialPackArchive.cs`、`MaterialPackTexture.cs`、`SafeZipExtractor.cs`、`SongLibraryCache.cs`（改动段与上下文）、`SongPackageSource.cs`、`SongPackageItem.cs`、`SongPackageManager.cs`（diff）、`SongPackageStorage.cs`（diff）、`ChartRankCache.cs`、`ChartRankLookup.cs`、`CommunityRanks.cs`；`MaterialAudioPreparation.cs`；`App/UI/Packs` 的 `PackScreen`、`PackOverviewPage`、`PackDetailPage`、`PackCategoryPage`、`PackPanels`、`PackMedia`、`PackDemo`、`PackDemoView`、`PackImport`、`MaterialSlotCatalog`；`AssetBundleLoader.cs`/`AssetBundleUtility.cs` 的新增段。
- **略读**：`PackWidgets.cs`（只读前 120 行，Layout/Shape 辅助）、`AssetBundleUtility.cs` 的编辑器分支（`UNITY_EDITOR`，不上包）、`PackDemoChart`（只确认制谱约束）、`SongPackageManager.ExportZip` 的目录遍历（只确认排除了 `web-source.json` 且空目录会写条目）。
- **未读**：21 个测试文件只作为佐证抽查（`MaterialPackConfigurationTests` 的断言清单、`MaterialPackPlaybackTests` 的存在），没有逐行审；`PackDemo.cs` 之后的实机渲染链（`LiveNoteSkin`/`LiveHudSkin`/`LiveEffectSkin` 等）属于模块 B，只读了 `LiveSpriteSkin`/`LiveMaterialAudio`/`SoundManager.PlayLiveCue`/`CriAtomShim.Play` 以核对回退与单位。
- **剩余风险**：(1) 模块 B 的各类 skin 是否真的按槽回退（我只看了一条通用路径），若某类 skin 里写死了「没绑到就用 prefab」，部分覆盖的包会在该类出现「一半新一半旧」的观感问题，需要模块 B 复核。(2) 我没有真机数据，`loopFrames` 起音丢失与试听/实机差异的实际听感、以及导入时主线程解码的耗时都需实测（后者已列在上一轮报告）。(3) `SongPackageStorage`/`PlayerProfileStore` 的 `PlayerArchives/active` 指针链（`ActivePlayerDirectory` 在指针存在但历史文件缺失时抛异常）我只核对了写入顺序（先建 `PlayHistory.jsonl` 再写指针），外部删文件后的行为归模块 D。

## 已知未修（上一轮报告已列，本轮不重复）

导入时主线程逐张解码 PNG；包图标主线程全尺寸解码且常驻；保存/切模式/卸载主线程同步（JSON 往返 + 两次原子写 + `CollectOrphans` 递归删目录）；ZIP 256 项上限晚于中央目录物化；卸载时 `Validate` 复核预算可能拒绝卸载且确认框未预告；卸载后旧版本目录延迟到下一次写入才删；主索引与 `.bak` 都坏时无恢复入口且导入被封死；内置音符预览遇到 `Texture2D` 时每次新建 `Sprite` 不销毁；`SongPackageStorage.PlayHistoryPath` 可抛异常并逃出 `LoadSummaries`；`CommunityRanks.cs:84` 的 `Resources.Load` 不在白名单（CI structure 红）。
