using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>新星 to 寰宇 (B30): a constellation drawn across a night plate, I to VI.</summary>
        private static SpecialPlateArt RankingStars(in MedalStep step) => new RankingStarsArt(step.Level);

        /// <summary>
        /// 新星 to 寰宇: the Ranking Score climbing into the sky. The plate is a night sky in its ranking tier's
        /// colour; past the text a constellation of stars joined by fine lines runs toward a pole star by the grade,
        /// with star trails circling the pole. On the small plates the stars sit on the frame instead.
        /// Each level takes its tier's colour, and the light and dark range widens level by level.
        /// I is flat: three plain stars and one frame line, all in one mid-tone, the face lifted and evenly lit.
        /// II adds a star, a sparkle on the pole star and its first trail. III adds a star and a fine inner line.
        /// IV adds a star, a second trail and a stone at each end. V adds a star and closes a triangle in the
        /// constellation, and a twinkle runs along it. VI adds a star and a third trail and turns the frame into
        /// the ALL PERFECT prism; its twinkle runs the same way.
        /// </summary>
        private sealed class RankingStarsArt : SpecialPlateArt
        {
            private const int LEVELS = 6;
            private const int MAX_STARS = LEVELS + 2;

            /// <summary>The widest gap between two stars, in plate heights.</summary>
            private const float MAX_GAP = 0.62f;

            /// <summary>How far the pole star stands in from the grade's divider.</summary>
            private const float POLE_INSET = 0.44f;

            private const float TWINKLE_PERIOD = 4f;

            /// <summary>The share of the period the twinkle spends travelling; the rest it fades.</summary>
            private const float TWINKLE_TRAVEL = 0.75f;

            /// <summary>How much of the lines the twinkle lights behind it.</summary>
            private const float TWINKLE_TAIL = 0.07f;

            // Each level's ranking tier colour; VI is the ALL PERFECT prism, starting from its pale violet.
            private static readonly Ink[] _tiers =
            {
                Ink.Of(110, 214, 192),
                Ink.Of(122, 182, 255),
                Ink.Of(182, 146, 255),
                Ink.Of(255, 132, 200),
                Ink.Of(255, 198, 112),
                Ink.Of(236, 226, 255),
            };

            private static readonly Ink _black = Ink.Of(0, 0, 0);

            /// <summary>The night under the prism: a violet deep enough to carry its pale colours.</summary>
            private static readonly Ink _prismNight = Ink.Of(150, 120, 255);

            /// <summary>
            /// Each level's night, darkened and lifted below: its tier colour made purer (新星) or taken deeper where
            /// the hue holds more colour (流星, 银河), as the plain tier colour turns grey when darkened; 天穹's an amber
            /// a little warmer than its gold, which turns olive; VI the prism's.
            /// </summary>
            private static readonly Ink[] _nights =
            {
                Ink.Of(63, 220, 192),
                Ink.Of(85, 155, 237),
                Ink.Of(160, 119, 236),
                Ink.Of(255, 132, 200),
                Ink.Of(255, 166, 40),
                _prismNight,
            };

            /// <summary>How far each level's night is lifted, so none sinks into black; VI stays deep.</summary>
            private static readonly float[] _nightLift = { 1.36f, 1.66f, 1.72f, 1.65f, 2.1f, 1f };

            // The stars going left from the pole: their height (a share of the face's half height), the gap before them and their size.
            private static readonly float[] _starRise = { 0f, 0.6f, -0.4f, 0.48f, -0.66f, 0.12f, -0.3f, 0.66f };
            private static readonly float[] _starGap = { 0f, 1f, 0.9f, 1.05f, 0.9f, 1.05f, 0.92f, 1f };
            private static readonly float[] _starSize = { 1f, 0.62f, 0.78f, 0.56f, 0.72f, 0.5f, 0.66f, 0.54f };

            private readonly int _level;
            private readonly bool _prism;
            private readonly Ink _mid;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only near the top.</summary>
            private readonly Ink _light;

            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Ink _textTop;
            private readonly Ink _textBottom;
            private readonly Path _frame = new Path();
            private readonly Path _inner = new Path();
            private readonly Point[] _stars = new Point[MAX_STARS];
            private readonly float[] _starSizes = new float[MAX_STARS];
            private readonly float[] _starAt = new float[MAX_STARS];
            private int _starCount;
            private bool _onFrame;

            public RankingStarsArt(int level)
            {
                _level = Math.Max(1, Math.Min(LEVELS, level));
                _prism = _level == LEVELS;
                // How far the tier colour's range is spread: flat at I, the full ramp at VI.
                float tone = (_level - 1f) / (LEVELS - 1f);
                // The highlights lag behind, so white only comes in near the top.
                float glint = tone * tone;
                _mid = _tiers[_level - 1];
                _deep = Ink.Lerp(_mid, Ink.Lerp(_black, _mid, 0.78f), tone);
                _pale = Ink.Lerp(_mid, Ink.Lerp(_mid, Ink.White(1f), 0.55f), tone);
                _light = Ink.Lerp(_mid, Ink.Lerp(_mid, Ink.White(1f), 0.92f), glint);
                // The night is darkened, lifted and flattened at the low levels.
                Ink night = _nights[_level - 1];
                float lift = _nightLift[_level - 1];
                _groundTop = Ink.Lerp(_black, night, VectorMesh.Mix(0.4f, 0.25f, tone) * lift);
                _groundBottom = Ink.Lerp(_black, night, VectorMesh.Mix(0.27f, 0.09f, tone) * lift);
                _textTop = Ink.Lerp(_mid, Ink.White(1f), 0.86f);
                _textBottom = Ink.Lerp(_mid, Ink.White(1f), 0.4f);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            private float FrameWidth => Space.Compact ? 0.05f : 0.032f;

            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Round, 0f);

            protected override void Arrange()
            {
                _frame.Clear();
                _inner.Clear();
                PlateOutline(_frame, 0f, Corner.Round, 0f);
                if (_level >= 3) PlateOutline(_inner, Space.Compact ? -0.07f : -0.05f, Corner.Round, 0f);
                _starCount = 0;
                _onFrame = Space.Compact;
                if (_onFrame) ArrangeOnFrame();
                else ArrangeSky();
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                PlateOutline(face, 0f, Corner.Round, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact) return;

                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Round, 0f);
                Ink tint = _prism ? _prismNight : _mid;
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.16f), tint.With(0.3f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.016f, _pale.With(0.55f), _deep.With(0.5f));
                if (_starCount > 0) Sky(m);
            }

            internal override void Frame(VectorMesh m)
            {
                float h = Space.HalfHeight;
                if (_prism) PrismStroke(m, _frame, FrameWidth);
                else if (_level == 1) m.Stroke(_frame, true, FrameWidth, _mid);
                else m.Stroke(_frame, true, FrameWidth, new VectorMesh.Rise(_deep, _pale, -h, h));

                if (_level >= 3) m.Stroke(_inner, true, Space.Compact ? 0.018f : 0.01f, _pale.With(0.5f));
                if (_onFrame) FrameStars(m);
                if (_level < 4) return;

                // A stone at each end, on the frame line.
                float size = Space.Compact ? 0.1f : 0.075f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Ink stone = _prism ? PrismInk(side < 0 ? 0f : 0.5f) : _pale;
                    m.Diamond(side * Space.HalfWidth, 0f, size, stone, _light);
                }
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                if (_starCount < 2) return;
                float phase = time / TWINKLE_PERIOD;
                phase -= (float)Math.Floor(phase);
                float at = phase / TWINKLE_TRAVEL;

                // The stars light up as the twinkle reaches them, then settle.
                for (int i = 0; i < _starCount; i++)
                {
                    float lit = Passed(at, _starAt[i], 0.3f);
                    if (lit < 0.02f) continue;
                    Point star = _stars[i];
                    float reach = StarReach(i) * 1.5f;
                    FourPoint(m, star.X, star.Y, reach, reach * 0.22f, _light.With(0.85f * lit));
                }

                if (_onFrame || at > 1f) return;
                // The twinkle itself, travelling along the lines between the stars and lighting the line behind it.
                Point last = PointAt(Math.Max(0f, at - TWINKLE_TAIL));
                for (int k = 1; k <= 4; k++)
                {
                    Point next = PointAt(Math.Max(0f, at - TWINKLE_TAIL * (1f - k / 4f)));
                    m.Line(last.X, last.Y, next.X, next.Y, 0.018f, _light.With(0.2f * (k - 1)), _light.With(0.2f * k));
                    last = next;
                }

                FourPoint(m, last.X, last.Y, 0.11f, 0.024f, _light.With(0.95f));
                m.Dot(last.X, last.Y, 0.018f, Ink.White(0.9f));
            }

            /// <summary>The constellation past the text, from its leftmost star to the pole star by the grade.</summary>
            private void ArrangeSky()
            {
                float right = (HasGrade ? Space.Grade : Space.HalfWidth) - POLE_INSET;
                float left = Space.TextEnd + 0.22f;
                int count = _level + 2;
                float gaps = 0f;
                for (int j = 1; j < count; j++) gaps += _starGap[j];
                float room = right - left;
                if (room < 0.5f) return;
                float gap = Math.Min(MAX_GAP, room / gaps);
                float rise = Space.HalfHeight * 0.7f;
                float x = right;
                for (int j = 0; j < count; j++)
                {
                    if (j > 0) x -= gap * _starGap[j];
                    int i = count - 1 - j;
                    _stars[i] = new Point(x, _starRise[j] * rise);
                    _starSizes[i] = _starSize[j];
                }

                _starCount = count;
                // Where each star is along the lines, 0 at the leftmost and 1 at the pole.
                float length = 0f;
                _starAt[0] = 0f;
                for (int i = 1; i < count; i++)
                {
                    length += Distance(_stars[i - 1], _stars[i]);
                    _starAt[i] = length;
                }

                for (int i = 1; i < count; i++) _starAt[i] /= length;
            }

            /// <summary>On the small plates: one more star than the level, set on the frame, top and bottom by turns.</summary>
            private void ArrangeOnFrame()
            {
                int count = _level + 1;
                float w = Space.HalfWidth - 0.32f;
                float h = Space.HalfHeight;
                for (int i = 0; i < count; i++)
                {
                    float t = count == 1 ? 0.5f : (float)i / (count - 1);
                    float y = i % 2 == 0 ? h : -h;
                    _stars[i] = new Point(VectorMesh.Mix(-w, w, t), y);
                    _starSizes[i] = i == count - 1 ? 1f : 0.7f;
                    _starAt[i] = t;
                }

                _starCount = count;
            }

            /// <summary>
            /// The constellation: the pole's trails (one from II, two from IV, three at VI), the fine lines between
            /// the stars (a triangle closed from V) and the stars, plain dots at I and sparkling as the level rises.
            /// </summary>
            private void Sky(VectorMesh m)
            {
                Point pole = _stars[_starCount - 1];
                int trails = _level >= 6 ? 3 : _level >= 4 ? 2 : _level >= 2 ? 1 : 0;
                for (int i = 0; i < trails; i++)
                {
                    float r = 0.15f + 0.065f * i;
                    float from = 0.6f + 2.1f * i;
                    float to = from + 3.4f;
                    Path trail = m.NewPath();
                    trail.Arc(pole.X, pole.Y, r, r, from, to, 22);
                    Ink ink = _prism ? PrismInk(i / 3f) : _pale;
                    m.Stroke(trail, false, 0.009f, new VectorMesh.Ramp(ink.With(0f), ink.With(0.55f)));
                    Point head = Point.Polar(to, r);
                    m.Dot(pole.X + head.X, pole.Y + head.Y, 0.016f, _light.With(0.9f));
                }

                float alpha = VectorMesh.Mix(0.5f, 0.65f, (_level - 1f) / (LEVELS - 1f));
                float width = 0.014f;
                for (int i = 1; i < _starCount; i++)
                {
                    Point a = _stars[i - 1];
                    Point b = _stars[i];
                    m.Line(a.X, a.Y, b.X, b.Y, width, StarInk(i - 1).With(alpha), StarInk(i).With(alpha));
                }

                if (_level >= 5)
                {
                    // The triangle the pole's neighbours close.
                    Point a = _stars[_starCount - 2];
                    Point b = _stars[_starCount - 4];
                    m.Line(a.X, a.Y, b.X, b.Y, width, StarInk(_starCount - 2).With(alpha), StarInk(_starCount - 4).With(alpha));
                }

                for (int i = 0; i < _starCount; i++) Star(m, i);
            }

            /// <summary>One star: a dot, a four-pointed star from II on the pole and from III on the brighter stars.</summary>
            private void Star(VectorMesh m, int i)
            {
                Point star = _stars[i];
                float size = _starSizes[i];
                bool pole = i == _starCount - 1;
                bool points = (pole && _level >= 2) || (size >= 0.7f && _level >= 3);
                if (points)
                {
                    float reach = StarReach(i);
                    FourPoint(m, star.X, star.Y, reach, reach * 0.24f, StarInk(i));
                    m.Dot(star.X, star.Y, 0.016f, _light);
                    return;
                }

                m.Dot(star.X, star.Y, 0.016f + 0.026f * size, StarInk(i));
            }

            /// <summary>The stars on the small plates' frame, the last one the pole star; white-hearted from III.</summary>
            private void FrameStars(VectorMesh m)
            {
                for (int i = 0; i < _starCount; i++)
                {
                    Point star = _stars[i];
                    float reach = StarReach(i);
                    FourPoint(m, star.X, star.Y, reach, reach * 0.4f, StarInk(i));
                    if (_level >= 3) m.Dot(star.X, star.Y, 0.026f, _light);
                }
            }

            private float StarReach(int i)
            {
                float size = _starSizes[i];
                return Space.Compact ? 0.1f + 0.06f * size : 0.05f + 0.06f * size;
            }

            /// <summary>A four-pointed star, its points <paramref name="reach"/> out and its waist <paramref name="waist"/>.</summary>
            private static void FourPoint(VectorMesh m, float x, float y, float reach, float waist, Ink ink)
            {
                Path path = m.NewPath();
                for (int k = 0; k < 8; k++)
                {
                    Point p = Point.Polar(k * PI * 0.25f, k % 2 == 0 ? reach : waist);
                    path.Add(x + p.X, y + p.Y);
                }

                m.Fill(path, new Point(x, y), ink);
            }

            /// <summary>A star's colour: the tier colour, its pale end as the level rises, a prism hue at VI.</summary>
            private Ink StarInk(int i)
            {
                if (_prism) return PrismInk(_starCount < 2 ? 0f : (float)i / (_starCount - 1) * 0.8f);
                return _level == 1 ? _mid : _pale;
            }

            /// <summary>The prism's colours, washed toward its pale violet start.</summary>
            private static Ink PrismInk(float t, float share = 0.6f) => Ink.Lerp(_tiers[LEVELS - 1], Ink.Prism(t), share);

            /// <summary>The ALL PERFECT prism along a closed path, each piece shading into the next.</summary>
            private static void PrismStroke(VectorMesh m, Path path, float width)
            {
                int count = path.Count;
                for (int i = 0; i < count; i++)
                {
                    Point a = path[i];
                    Point b = path[(i + 1) % count];
                    m.Line(a.X, a.Y, b.X, b.Y, width, PrismInk((float)i / count, 0.8f), PrismInk((i + 1f) / count, 0.8f));
                }
            }

            /// <summary>The point <paramref name="at"/> of the way along the lines from the leftmost star to the pole.</summary>
            private Point PointAt(float at)
            {
                for (int i = 1; i < _starCount; i++)
                {
                    if (at > _starAt[i]) continue;
                    float span = _starAt[i] - _starAt[i - 1];
                    float t = span <= 0f ? 0f : (at - _starAt[i - 1]) / span;
                    return Point.Lerp(_stars[i - 1], _stars[i], VectorMesh.Clamp01(t));
                }

                return _stars[_starCount - 1];
            }

            private static float Distance(Point a, Point b)
            {
                float dx = b.X - a.X;
                float dy = b.Y - a.Y;
                return (float)Math.Sqrt(dx * dx + dy * dy);
            }
        }
    }
}
