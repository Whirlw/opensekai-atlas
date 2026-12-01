# 成就奖牌绘制简报

给画一个成就奖牌系列的人（或子智能体）的全部所需。读这一份、自己系列的那一个文件，再加一个完整的范例 `Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.Silk.cs`（牵丝，一个按本简报画的寻常系列）就够了，不用再去翻别的代码和文档。总体规则见 [界面美术风格指南](ui-style-guide.md) 的「插画」一节。

## 分级规则

成就奖牌没有全局的阶：每个系列一套自己的牌面、边框和图案，同系列的各级共用这套设计。

- **这是寻常成就，不是特殊奖牌。** 最高一级的丰富程度只到「中档」：一条主框线加一条细的内线或外线、一个系列母题、两三处菱形点缀。不堆光晕、星芒、宝石、多重外框。
- **皆传、真·皆传的高段和白昼折光、不落幕的安可、终乐章是例外。** 它们是极高难度的成就，满屏的特效是有意为之。不要拿它们当丰富程度的参照，也不用去读它们的代码。皆传和真·皆传按难度分三段：
  - I–VI（Lv.26–31）：并不难，按本节寻常成就的规则画。
  - VII–X（Lv.32–35）：从 Lv.32 起才见难度，用现在的金线、水晶这一套。VII、VIII 不算稀有，但各有一个简单的动态（一道沿框的光，或框上流动的颜色）；IX、X 是稀有级，动态更多。
  - Lv.36–39（α、ω、太阳或银河、屏幕裂缝）：Lv.36 的门槛是人类极限，四级各是一幅画，比 VII–X 更隆重。
- **级与级之间差别要大，在首页小牌（36 px 高）上也一眼看得出。** 每升一级同时变两样：
  - 形：加一样东西，比如多一条框线、轮廓上多一处凸起或缺口、母题多一个单元。
  - 色：对比度向系列的完整配色走一步。明暗差拉开，渐变和高光（白、浅色）随级数才出现。
- **最低一级明显简化**：牌面、一条边框线和最简的母题。配色只降低对比度，显得素净。**不调暗，也不降饱和度**：各级用的是同一套系列色，色相和饱和度都不变。降低对比度的办法是**提亮暗部，不压亮部，把明暗压平**：
  - 线条和图案用系列色本身，是一个平的中间色调（大约最高级那条线渐变的中段），不带从深到亮的渐变，没有白色高光。
  - 牌面还是系列自己的底色（同一色相、同样的饱和度），明显提亮、渐变更平，让线和面靠近：最低一级牌面上端约比最高级亮 50%，下端更多；越往上提亮越少，最高级不提。牌面上的浅色文字仍要清楚。
  - 低级没有的是明暗的起伏、白色高光和装饰，不是亮度，也不是颜色。整块看上去比高级更平、更淡，绝不能更暗、更灰、发黑、发脏。
  - 用实验室出图时，把最低级和最高级并排看：如果最低级第一眼更暗或更灰，就是做错了。
  它仍要像一块做完的奖牌，不能像占位图。
- **最高一级**：系列的完整配色，加上面说的中档装饰量。牌面不能沉成一块黑，也不能发灰。实验室报告里每级有 `face L`、`C`（牌面的平均 OKLab 亮度和彩度）。最高一级的亮度：蓝、紫、靛不低于 0.34，青、绿不低于 0.39，红、粉不低于 0.41，橙、黄、金不低于 0.43；彩度一般不低于 0.06，橙、黄、金不低于 0.08。暖色暗下去会发棕、发橄榄、发酱红；青、绿、橙、黄在暗处根本鲜艳不起来（sRGB 给不出彩度），只能靠提亮。蓝紫在暗处也能很浓，所以过段（0.37→0.31）这样的深紫牌照样显得亮。主题本身是光的（后光），再亮一些。边框和线条要明显比牌面亮：实验室在 `frame L` 后的括号里给出边框比牌面亮多少，最低级约 +0.34，最高级约 +0.40（过段、真·皆传 I–VI 就是这样）。红、粉、橙提得太亮会变成粉彩色，这时宁可差一点，也不要丢掉饱和度。
- **稀有级**（`Step.Rare`）静止部分和最高级一样克制。会动的只做一件事：一道沿边框跑的光，或母题上的一次脉动，周期 3 至 5 秒。不另加闪光和光晕。
- **整个系列留在系列色里**：系列色由分派任务的人给出，各级都用它的色相和饱和度，按上面的规则只变对比度。
- 每个系列一个母题，别的系列的不要用：
  - 已画好的：皆传（一条起峰的金线）、真·皆传（切角与水晶）、白昼折光（五色分光）、不落幕的安可（票根与跑灯）、终乐章（五线谱与终止线）、毫厘之间（断成两截、尖端差一丝）、牵丝（玉色卷轴与长按缎带）、全连达人（环绕牌身的月桂枝）、完美无缺（粉蓝渐变的一对翅膀）。
  - 已分派的：万键之路（一排键帽铺成的路）、再来一曲（两端的反复记号）、谱面地图（折痕地图、虚线路线与图钉）、练习日记（线圈本的装订孔与书签带）、再试一次（卷回来的循环箭头）、腱鞘炎（缠在两端的绷带）、校音师（音叉形的两端与收拢成直线的波形）、长途旅行（远去的公路与里程碑）、耐力惊人（密集的竖向音符雨）、箭羽（左端箭羽、右端箭头的箭杆）、今日歌单（四角胶带贴住的歌单与勾选）、全连接力（沿边框相扣的链环）、复习（顶边伸出的索引标签）、半音阶（向右逐级升高的台阶）、把断点接上（横贯牌面的裂缝与缝线）、新星到寰宇（星座连线与星轨，不用六边形）、过段（错位叠放的段位牌）、后光（色带后放射的光环）。

## 预算

在个人信息页和选择奖牌页共用的牌（400×80）上，静止两层（`Ground` + `Frame`）的顶点数：最低一级 900 以内，最高一级 2000 以内，硬上限 3000（测试检查）。稀有级每帧动态 800 以内。`VectorMesh.Box` 一个圆角矩形就要 65 个顶点，小零件用 `Line`、`Diamond`、`Dot` 或自己的简化形状。

## 坐标与版面

- 单位是牌的高度：牌高 1，原点在中心，y 向上。画出牌的矩形最多 `MARGIN`（0.38）。
- `PlateSpace`（`Space`）：
  - `HalfWidth`、`HalfHeight`：牌面的半宽、半高，已扣掉四周留给边框的 `MedalArt.INSET`（0.1）。
  - `Radius`：牌面圆角。
  - `Band`：左侧色带的右缘，图案画在色带中间；小牌没有色带，这里是左缘。
  - `TextEnd`：文字的右端。文字从 `Band + 0.26` 左右开始。
  - `Grade`：等级（I、II、α…）的分隔线；没有等级时是右缘。等级写在 `Grade` 到右缘之间。
  - `Compact`：首页小牌（36 px 高）和奖励缩略图（84×42）。牌面铺满矩形、没有色带，要简化到这个尺寸也认得出。
- 文字是从 `TextTop` 到 `TextBottom` 的竖向渐变，浅色。文字和等级后面的牌面要安静（但不低于上面的亮度下限）；装饰放在色带、两端、边框上，或 `TextEnd` 之后、`Grade` 之前。

## 要写的东西

一个系列一个文件：`Assets/Game/Runtime/OpenSekai/App/UI/Medals/SpecialPlateArt.<名字>.cs`。文件已经在了，里面只有一个返回 `null` 的工厂方法（`private static SpecialPlateArt <名字>(in MedalStep step)`），总工厂已经接好它。把 `null` 换成你的 `new …Art(...)`，在同一个 `partial class SpecialPlateArt` 里放一个 `private sealed class …Art : SpecialPlateArt`。纯数学，不用 Unity 类型，C# 9。

很多系列同时在画，各改各的文件：

- 常量、辅助方法、辅助类型全放进自己的 `…Art` 类里面；`partial class SpecialPlateArt` 这一层除了工厂方法什么都不加，免得和别人重名。
- 只改自己的文件，别的文件（包括基类和别的系列）都不要动。

必须实现：

| 成员 | 作用 |
| --- | --- |
| `Ink TextTop`、`Ink TextBottom` | 文字和等级的渐变，上到下 |
| `void Outline(Path path, float grow)` | 轮廓，向外扩 `grow`；从左端中点开始、经过上边，闭合。跑光沿它走 |
| `void Ground(VectorMesh m)` | 牌面、色带和牌面上静止的东西（在文字下面） |
| `void Frame(VectorMesh m)` | 边框和边框上的东西（在文字上面） |

可选：

| 成员 | 作用 |
| --- | --- |
| `void Arrange()` | `SetSpace` 之后算好随尺寸变的东西 |
| `void GroundMotion(m, time)`、`void FrameMotion(m, time)` | 只有稀有级才会被调用（皆传、真·皆传的 VII、VIII 例外）；`time` 是秒 |
| `void Emblem(VectorMesh m)` | 色带里的图案，画在 -0.5 到 0.5 的正方形里；默认是系列现有的图案，用 `TextTop` 着色 |
| `bool DividesGrade` | 牌面自己画了等级前的分隔，就返回 true。它在 `SetSpace` 之前被读，必须是常量 |
| `bool DrawsGrade` | 等级由图案自己画在 `Grade` 到右缘之间（皆传的太阳、真·皆传的银河），牌上就不写等级字母，但留出位置。必须是常量 |
| `string GradeAt(float time)` | 不停变换的等级文字（ω 级心跳时变大写，第 14 级的乱码）：返回 `time` 秒时的字；动的时候每帧问一次，静止时用 0 秒的。返回 null 就用原本的等级 |

不要动 `HasDisc`、`Disc`、`DiscMotion`、`KeepsTierFrame`：寻常成就在成就列表里用普通圆盘（皆传、真·皆传的 VII–X 和 Lv.36–39 画自己的圆盘，是例外）。

`Step`（`MedalStep`）：

- `Level`：1 是本系列最低的那块奖牌。
- `Levels`：本系列一共几块奖牌。
- `Rise`：0 到 1，最低到最高。
- `Number`：id 里的编号（`FCLVL-03` 是 3）。皆传、真·皆传一个系列分三段，各段按它算自己的级（I–VI 是 1–6，Lv.36–39 是 11–14），不要用 `Level`、`Rise`。
- `IsTop`、`Rare`。

`Step` 在构造之后才赋值，构造函数要用的话由工厂方法传进去。

## 基类给的零件（`SpecialPlateArt`）

- `PlateOutline(path, grow, Corner.Round 或 Corner.Cut, cut, Peak[] top = null, Peak[] bottom = null, float notch = 0f)`：牌的轮廓，可加上下的尖峰和两端的缺口。
- `LeftPart(path, right, corner, cut)`：`right` 左边那一段牌面。
- `SideDiamonds(m, start, y, ink, heart)`、`EndDiamonds(m, x, side, ink, heart, count)`、`CornerDiamonds(m, grow, round, size, ink, heart)`：长边、两端、四角的菱形。
- `RunAround(m, head, tail, width, at, length)`：沿轮廓跑的一道光，`at` 从 0 到 1。
- `Passed(at, point, fade)`：跑光经过某点时为 1，随后淡去。
- `OutlinePath`：已细分好的轮廓路径。
- 常量 `PI`、`TAU`。

## `VectorMesh` 速查

- 线：`Stroke(path, closed, width, ink 或 shade)`、`Line(x0, y0, x1, y1, width, ink[, toInk])`、`Ring(x, y, r, width, ink)`、`ArcLine(x, y, r, from, to, width, ink)`、`BoxLine(x, y, hw, hh, r, width, ink)`、`HexagonLine(x, y, r, width, ink)`。
- 面：`Fill(path, center, ink 或 shade)`、`Strip(pathA, pathB, inkA, inkB)`、`Box(x, y, hw, hh, r, ink 或 shade)`、`Dot(x, y, r, ink)`、`Ellipse(x, y, rx, ry, angle, ink)`、`Triangle(a, b, c, ink)`、`Quad(a, b, c, d, ink)`、`Kite(x, y, hw, up, down, ink)`。
- 点缀：`Diamond(x, y, size, ink, heart)`（`heart` 传 `default` 就没有心）、`Sparkle(x, y, reachX, reachY, ink)`、`Glow(x, y, rx, ry, ink)`、`Beam(from, to, w0, w1, ink0, ink1)`。
- 变换：`Place(x, y, angle = 0, zoom = 1)` 对之后画的东西生效，画完 `Place(0, 0)` 复原。
- 路径：`m.NewPath()` 或 `new Path()`；`Add(x, y)`、`Arc(x, y, rx, ry, from, to, steps)`、`Curve(c0, c1, end, steps)`、`Box(x, y, hw, hh, r)`、`Subdivide(step, closed)`、`Clear()`。
- 渐变（shade）：`new Ramp(from, to)`（沿线）、`new Rise(bottom, top, y0, y1)`（竖向）、`new Across(left, right, x0, x1)`（横向）、`new Comet(head, tail, at, length, loops)`（跑光）。
- 颜色：`Ink.Of(r, g, b, a = 1)`、`Ink.White(a)`、`ink.With(a)`、`ink.Fade(share)`、`Ink.Lerp(a, b, t)`。
- 数：`VectorMesh.Mix(a, b, t)`、`Smooth(e0, e1, x)`、`Clamp01(x)`、`Cycle(value, period)`；`Point.Polar(angle, r)`、`Point.Lerp(a, b, t)`。

## 代码规范

私有字段 `_camelCase`，常量 `ALL_CAPS`，一个特性一行。注释用简短的英文，描述画的是什么。类上写 `<summary>`：设计是什么、每一级多了什么。

## 怎么看效果

```powershell
pwsh -NoProfile -File Tools/medal-lab.ps1 -Series <系列 id> -Out <png 路径>
```

不开 Unity，把这个系列每一级在奖励面板、个人信息、选择器（含未取得）、首页小牌、奖励缩略图和图案上的样子画进一张图，稀有级再按几个时刻画出动态。同时报告每层的顶点数、牌面的亮度和彩度（`face L … C …`）以及边框的亮度（`frame L … (+…)`），越界的地方用 `!` 标出。要放大看，加 `-Only large,profile -Scale 2` 或 `-Levels 1,3`。文字画成文字颜色的色条。

命令在仓库根目录 `E:\Projects\OpenSekai` 下跑。别人的系列文件正写到一半、编译不过时，实验室会把它换成返回 `null` 的替身照常出图，并打印一行 `stubbed <文件>`；那一行说的若是你自己的文件，就是你的代码编译不过，按它给的行号改。其他编译错误出在别人的文件里时，过一会儿重试，不要碰它。不要开 Unity、不要用 `unity` 命令、不要提交。最后跑一次：

```powershell
pwsh -NoProfile -File Tools/verify-coding-standards.ps1 -Path <你的文件>
```

## 段位特殊奖牌

段位通过 issue 获批的特殊段位牌（流程见 [CONTRIBUTING.md](../../CONTRIBUTING.md#段位特殊奖牌)）也照这份简报画，有几处不同：

- 写在 `SpecialPlateArt.Dan{Name}.cs`，类名 `{Name}DanArt`，在 `DanSpecialPlates.cs` 的 `_granted` 里登记一行；不进 `SpecialPlateArt.Of` 的 `switch`。
- 它是只有一级的系列（`Step.Level` 与 `Step.Levels` 都是 1），按稀有奖牌处理，动效会播放。
- 段位牌上的文字是段位名，等级是段位自己的等级（可能没有），按段位的配色去想，不必沿用成就的系列色。
- `medal-lab` 目前只认成就系列，画不了段位特殊奖牌。先跑 `DanSpecialPlatesTests` 确认能画出来，再在 Unity 里看个人页和段位页的效果。
