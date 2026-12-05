# 音效创作与交付说明

> 用途：为 OpenSekai 制作不同风格的音效。本文描述现有素材接口和代码中的播放行为；音色、节奏、调性和风格由创作者决定。最后更新：2026-12-02。

## 创作范围

内置打击音 `live_se_key` 有 13 个 cue，另有 5 个共享演出音。外部资源包可按槽位替换。

各套风格可以自由选择音源、旋律、音高、声像、时长、响度和效果处理，无需遵循固定题材、音色家族或数值。请在实际游戏中试听，留意密集连打的清晰度、与音乐的平衡、循环接缝和松手时的听感；这些是创作参考，不是固定的时长或响度门槛。

## 交付格式

- 每个 cue 交付一个 WAV（RIFF、未压缩 PCM），16 位，单声道或立体声。`live_se_key` 原件也接受 32 位浮点 WAV，导入时按同名 cue 的参考响度转换为 PCM16。当前导入工具接受 48000 Hz 和 44100 Hz；新素材推荐 48000 Hz。
- 设备输出采样率并非固定值：项目会尝试使用设备原生采样率，具体设备可能是 48000 Hz 或其他值。素材与输出采样率不同时可能发生重采样。
- 文件名必须与下表 cue 一致，包括大小写，扩展名为 `.wav`。同一套中的不同音效可以采用不同的声道或时长。
- 提供每个交付文件的来源和授权信息，以便项目维护署名和确认可分发；使用第三方素材时记录作者、作品、授权版本、链接和修改情况。

目录名与项目源素材一致：

```text
音效包/
  live_se_key/        13 个音符音效
  live_se_common/      5 个共享演出音效
```

## 音符音效

`live_se_key` 使用以下 13 个名称。下表说明当前代码的用途，并非指定音色设计。

| cue 文件名（不含 .wav） | 资源包槽位 | 代码中的用途 |
| --- | --- | --- |
| `se_live_tap` | `audio.tap` | 点到没有可判定音符的位置时的点击反馈，不是普通音符 PERFECT 的默认音效。 |
| `se_live_perfect` | `audio.perfect` | 普通单点 PERFECT / AUTO；也映射到长条端点的判定反馈。 |
| `se_live_great` | `audio.great` | 普通单点 GREAT。 |
| `se_live_good` | `audio.good` | 普通单点 GOOD。 |
| `se_live_critical` | `audio.critical` | critical 普通单点的判定反馈。 |
| `se_live_long` | `audio.long` | 普通长条被按住时启动的持续音，摩擦起点和隐藏起点的长条也用它。 |
| `se_live_long_critical` | `audio.longCritical` | critical 长条被按住时启动的持续音，摩擦起点和隐藏起点的长条也用它。 |
| `se_live_connect` | `audio.connect` | 普通连接点的判定反馈。 |
| `se_live_connect_critical` | `audio.connectCritical` | critical 连接点的判定反馈。 |
| `se_live_flick` | `audio.flick` | 普通划键及普通摩擦划键的判定反馈。 |
| `se_live_flick_critical` | `audio.flickCritical` | critical 划键及 critical 摩擦划键的判定反馈。 |
| `se_live_trace` | `audio.trace` | 普通摩擦音符的判定反馈（含摩擦长条的起手）。 |
| `se_live_trace_critical` | `audio.traceCritical` | critical 摩擦音符的判定反馈（含摩擦长条的起手）。 |

普通单点按判定等级选择 `perfect` / `great` / `good`；其他类型主要按音符类别和 critical 类型选音，不应假设所有音符都根据等级使用这三个 cue。`Bad`、`Miss`、`Pass` 和未产生判定的事件不播放命中音；隐藏摩擦没有命中音，但它起头的长条按住时照样放长条持续音。配对音符的声音还可能被去重。

### 长条和摩擦持续音：当前实现限制

`se_live_long`、`se_live_long_critical` 在长条保持时由 `LongTapEffectView` 启动（不论条的起点类别），并在实际松开、音符移除或清理时停止；短暂离开后仍在宽限期内时不会重新启动。它们的用途是持续伴随按住的声音，可以设计为首尾自然衔接的循环素材。长条端点判定音是另一条反馈，不应把 `se_live_long` 当成只在起始播放的短音。

**长按音以循环方式播放**：`SoundManager.PlayHoldLoop` 以 `loop: true` 请求播放，按住期间重新请求时会续上循环。WAV 文件内的循环点是否被读取没有核实，代码发出停止时也没有专门的淡出，所以素材要做成整段无缝循环，并在实际游戏版本里试听按住和松手的听感。

摩擦 cue 还会用于摩擦音符的单次判定反馈，因此设计时可兼顾一次触发和持续播放两种用法。普通/critical 变体之间的关系由创作者决定。

## 共享演出音效

| cue 文件名（不含 .wav） | 资源包槽位 | 当前用途 |
| --- | --- | --- |
| `SE_LIVE_COUNT_DOWN` | `audio.countdown` | 开局倒计时提示，代码会在倒计时过程中触发。 |
| `se_live_clear` | `audio.clear` | CLEAR 结算演出。 |
| `se_live_full_combo` | `audio.fullCombo` | FULL COMBO 结算演出。 |
| `se_live_all_perfect` | `audio.allPerfect` | ALL PERFECT 结算演出。 |
| `SE_AREA_TRANSITION_SEKAI` | 无 | 加载及画面过渡音效。 |

结算音由对应结果演出分别触发，不要求三段依次播放。可以按画面和音乐自由设计；请在实际演出中核对听感。

## 导入与试听

导入、署名登记和试听清单见 [音频外部音源包](audio-replacement.md#导入)。资源包按槽位替换的做法见 [音效样包](material-pack-audio.md)。

代码参考：`Assets/Game/Runtime/OpenSekai.Game/Live/View/TapEffectView.cs`、`LongTapEffectView.cs`、`LiveResultView.cs`、`CountdownView.cs`、`LiveTransitioner.cs`，以及 `Assets/Game/Runtime/OpenSekai.Game/Platform/CriWare/CriAtomShim.cs`。
