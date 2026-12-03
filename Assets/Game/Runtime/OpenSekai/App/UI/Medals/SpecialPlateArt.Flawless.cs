using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>完美无缺 (AP): a pair of wings over the plate with not a feather out of place, I to V.</summary>
        private static SpecialPlateArt Flawless(in MedalStep step) => new FlawlessArt(step.Level);

        /// <summary>
        /// 完美无缺: ALL PERFECT as a pair of wings without a feather out of place. The wings rise out of the
        /// middle of the plate's top edge and spread over it, and everything runs through ALL PERFECT's own
        /// gradient from left to right: the left wing and the plate's left end pink, the right ones sky blue.
        /// Every level uses that same gradient; only the range of light and dark widens with the level.
        /// I is flat: one frame line and three feathers a wing, on a lifted, evenly lit face.
        /// II has four feathers a wing and a fine inner line.
        /// III has five, a stone between the wings, an outer line and a diamond out of each end.
        /// IV has six under a row of short coverts, white hearts in its diamonds, a second diamond at each
        /// end and a loose feather lying on the face before the grade.
        /// V has eight feathers with a white quill each, a taller stone, a second outer line, diamonds in the
        /// corners and under the plate, and a second loose feather; as the rare level a light runs round the
        /// frame, and as it passes between the wings the feathers catch it one after another, outward.
        /// </summary>
        private sealed class FlawlessArt : SpecialPlateArt
        {
            private const float LAP = 4.5f;

            /// <summary>How far round the outline the middle of the top edge is.</summary>
            private const float TOP = 0.25f;

            private static readonly int[] _feathers = { 3, 4, 5, 6, 8 };
            private static readonly int[] _coverts = { 0, 0, 0, 3, 4 };
            private static readonly float[] _spans = { 0.6f, 0.74f, 0.88f, 1.02f, 1.2f };
            private static readonly float[] _heights = { 0.25f, 0.3f, 0.35f, 0.39f, 0.43f };

            private static readonly Ink _white = Ink.Of(255, 252, 255);

            // The face from pink dusk on the left to blue on the right: at V, and lifted at the same hues at I.
            private static readonly Ink _topLeftTop = Ink.Of(112, 58, 132);
            private static readonly Ink _topLeftBottom = Ink.Of(66, 34, 96);
            private static readonly Ink _topRightTop = Ink.Of(44, 84, 150);
            private static readonly Ink _topRightBottom = Ink.Of(24, 46, 102);
            private static readonly Ink _baseLeftTop = Ink.Of(142, 80, 162);
            private static readonly Ink _baseLeftBottom = Ink.Of(112, 62, 140);
            private static readonly Ink _baseRightTop = Ink.Of(64, 112, 182);
            private static readonly Ink _baseRightBottom = Ink.Of(48, 88, 156);

            private static readonly Ink _textTop = Ink.Of(255, 240, 249);
            private static readonly Ink _textBottom = Ink.Of(208, 236, 255);

            private readonly int _level;

            /// <summary>How far the range of light and dark is opened: 0 at I, 1 at V.</summary>
            private readonly float _tone;

            private readonly Path _upper = new Path();
            private readonly Path _lower = new Path();
            private readonly Path _quill = new Path();

            /// <summary>The wings' size against the plate's height, smaller where the plate is short or narrow.</summary>
            private float _zoom;

            public FlawlessArt(int level)
            {
                _level = Math.Max(1, Math.Min(5, level));
                _tone = (_level - 1) / 4f;
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            private int Feathers => _feathers[_level - 1];

            private int Coverts => _coverts[_level - 1];

            private float Span => _spans[_level - 1];

            private float Height => _heights[_level - 1];

            private float Outer => Space.Compact ? 0.09f : 0.062f;

            /// <summary>Where the wings stand: on the top edge.</summary>
            private float Perch => Space.HalfHeight + 0.012f;

            private Ink Heart => _level >= 4 ? _white : default;

            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Round, 0f);

            protected override void Arrange()
            {
                _zoom = Space.Compact ? 0.82f : 1f;
                _zoom = Math.Min(_zoom, Space.HalfWidth * 0.8f / Span);
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                Outline(face, 0f);
                face.Subdivide(0.6f, true);
                m.Fill(face, default, new Dusk(Ink.Lerp(_baseLeftBottom, _topLeftBottom, _tone), Ink.Lerp(_baseLeftTop, _topLeftTop, _tone),
                    Ink.Lerp(_baseRightBottom, _topRightBottom, _tone), Ink.Lerp(_baseRightTop, _topRightTop, _tone), w, h));
                if (Space.Compact) return;
                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Round, 0f);
                Ink pink = Ink.Prism(0f);
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f),
                    new VectorMesh.Rise(pink.With(0.2f - 0.06f * _tone), pink.With(0.2f + 0.16f * _tone), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.024f, Tint(0f, 0.6f * _tone).With(0.95f), Shade(0f, 0.4f * _tone).With(0.9f));
                if (_level >= 4) LooseFeathers(m);
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float outer = Outer;
                if (_level >= 2 && !compact) FrameLine(m, -0.085f, 0.011f, 0.5f);
                if (_level >= 3) FrameLine(m, outer, compact ? 0.032f : 0.018f, 0.85f);
                if (_level >= 5 && !compact) FrameLine(m, outer + 0.042f, 0.01f, 0.55f);
                FrameLine(m, compact ? -0.02f : -0.016f, compact ? 0.062f : 0.04f, 1f);

                Ink pink = Tint(0f, 0.25f * _tone);
                Ink blue = Tint(0.5f, 0.25f * _tone);
                Ink violet = Tint(0.25f, 0.25f * _tone);
                if (_level >= 3)
                {
                    int count = compact ? 1 : _level - 2;
                    EndDiamonds(m, -w - outer, -1f, pink, Heart, count);
                    EndDiamonds(m, w + outer, 1f, blue, Heart, count);
                }

                if (_level >= 5 && !compact)
                {
                    float turn = (Space.Radius + outer) * (1f - 0.7071f);
                    for (int i = 0; i < 4; i++)
                    {
                        bool right = i % 2 == 0;
                        m.Diamond((right ? 1f : -1f) * (w + outer - turn), (i < 2 ? 1f : -1f) * (h + outer - turn), 0.058f, right ? blue : pink, _white);
                    }

                    m.Diamond(0f, -h - outer, 0.08f, violet, _white);
                    SideDiamonds(m, 0.16f, -h - outer, violet, _white);
                    SideDiamonds(m, Span + 0.2f, h + outer, violet, _white);
                }

                m.Place(0f, Perch, 0f, _zoom);
                Wing(m, -1f, Span, Height, Feathers, Coverts, _level >= 5, compact ? 6 : 8);
                Wing(m, 1f, Span, Height, Feathers, Coverts, _level >= 5, compact ? 6 : 8);
                if (_level >= 3) Stone(m, violet);
                m.Place(0f, 0f);
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                bool compact = Space.Compact;
                float at = VectorMesh.Cycle(time, LAP);
                RunAround(m, _white, Tint(0.25f, 0.5f), compact ? 0.075f : 0.05f, at, 0.2f);
                // The feathers catch the light as it passes between the wings, the innermost first.
                int count = Feathers;
                m.Place(0f, Perch, 0f, _zoom);
                for (int k = 0; k < count; k++)
                {
                    float flash = Passed(at, TOP + 0.014f * (count - 1 - k), 0.17f);
                    if (flash <= 0f) continue;
                    Quill(count > 1 ? k / (count - 1f) : 0f, Span, Height, out Point root, out Point tip, out float sag, out float width);
                    Ink ink = _white.With(0.8f * flash);
                    Feather(m, -1f, root, tip, sag, width, ink, ink, compact ? 6 : 8);
                    Feather(m, 1f, root, tip, sag, width, ink, ink, compact ? 6 : 8);
                }

                m.Place(0f, 0f);
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: the same wings, raised higher to fill the square.
                float height = 0.36f + 0.05f * _level;
                m.Place(0f, -0.24f);
                Wing(m, -1f, 0.47f, height, Feathers, Coverts, _level >= 5, 8);
                Wing(m, 1f, 0.47f, height, Feathers, Coverts, _level >= 5, 8);
                if (_level >= 3) m.Diamond(0f, -0.02f, 0.06f, Tint(0.25f, 0.25f * _tone), Heart);
                m.Place(0f, 0f);
                m.Line(-0.3f, -0.34f, 0.3f, -0.34f, 0.04f, Ink.Prism(0f, 0.85f), Ink.Prism(0.5f, 0.85f));
            }

            /// <summary>The gradient at <paramref name="position"/>, lightened toward white.</summary>
            private static Ink Tint(float position, float light) => Ink.Lerp(Ink.Prism(position), _white, light);

            /// <summary>The gradient at <paramref name="position"/>, deepened toward its full strength.</summary>
            private static Ink Shade(float position, float deep) => Ink.Lerp(Ink.Prism(position), Ink.DeepPrism(position), deep);

            /// <summary>One line round the plate, pink at the left end and blue at the right.</summary>
            private void FrameLine(VectorMesh m, float grow, float width, float alpha)
            {
                Path path = m.NewPath();
                Outline(path, grow);
                path.Subdivide(0.45f, true);
                m.Stroke(path, true, width, new Sweep(Space.HalfWidth, Space.HalfHeight, _tone, alpha));
            }

            /// <summary>The stone between the wings' roots; taller at V.</summary>
            private void Stone(VectorMesh m, Ink ink)
            {
                if (_level < 5)
                {
                    m.Diamond(0f, 0.04f, 0.07f, ink, Heart);
                    return;
                }

                m.Kite(0f, 0.05f, 0.075f, 0.17f, 0.1f, ink);
                m.Kite(0f, 0.05f, 0.032f, 0.075f, 0.045f, _white);
            }

            /// <summary>
            /// One wing from the origin, the right one or (<paramref name="side"/> -1) the left: its long feathers
            /// from the lowest up, so that the highest and longest lies on top, then the short coverts at its root.
            /// </summary>
            private void Wing(VectorMesh m, float side, float span, float height, int count, int coverts, bool quills, int steps)
            {
                for (int k = count - 1; k >= 0; k--)
                {
                    float inward = count > 1 ? k / (count - 1f) : 0f;
                    float position = 0.25f + side * 0.25f * (1f - 0.55f * inward);
                    Quill(inward, span, height, out Point root, out Point tip, out float sag, out float width);
                    Feather(m, side, root, tip, sag, width, Tint(position, 0.5f * _tone), Shade(position, 0.75f * _tone), steps);
                    if (!quills) continue;
                    // A white quill down the middle of the feather.
                    _quill.Clear();
                    for (int i = 1; i < steps; i++)
                    {
                        Point p = Along(root, tip, sag, (float)i / steps, out _);
                        _quill.Add(side * p.X, p.Y);
                    }

                    m.Stroke(_quill, false, 0.012f, new VectorMesh.Ramp(_white.With(0f), _white.With(0.9f)));
                }

                // The coverts: a row of short pale feathers over the long ones' roots, leaning the same way.
                for (int j = coverts - 1; j >= 0; j--)
                {
                    float inward = (j + 0.5f) / coverts;
                    float position = 0.25f + side * 0.25f * (1f - 0.55f * inward);
                    Quill(inward, span, height, out Point root, out Point tip, out float sag, out float width);
                    Feather(m, side, root, Point.Lerp(root, tip, 0.4f), sag, width * 0.8f, Tint(position, 0.45f + 0.4f * _tone),
                        Tint(position, 0.15f + 0.2f * _tone), steps);
                }
            }

            /// <summary>
            /// Where a long feather of a right wing runs, from the outermost (<paramref name="inward"/> 0), which
            /// leans furthest out and ends highest, to the innermost (1), short and upright by the root.
            /// </summary>
            private static void Quill(float inward, float span, float height, out Point root, out Point tip, out float sag, out float width)
            {
                root = new Point(span * VectorMesh.Mix(0.3f, 0.03f, inward), 0f);
                tip = new Point(span * VectorMesh.Mix(1f, 0.2f, inward), height * VectorMesh.Mix(1f, 0.68f, inward));
                sag = VectorMesh.Mix(0.13f, 0.05f, inward);
                width = (tip - root).Length * 0.058f + 0.014f;
            }

            /// <summary>
            /// One feather of a right wing (mirrored for <paramref name="side"/> -1): a blade from its root to a
            /// pointed tip, sagging by <paramref name="sag"/> of its length so that the tip turns up, lit along its
            /// upper edge.
            /// </summary>
            private void Feather(VectorMesh m, float side, Point root, Point tip, float sag, float width, Ink up, Ink down, int steps)
            {
                _upper.Clear();
                _lower.Clear();
                for (int i = 0; i <= steps; i++)
                {
                    float u = (float)i / steps;
                    Point p = Along(root, tip, sag, u, out Point normal);
                    float half = width * (0.3f + 0.7f * (float)Math.Sin(PI * Math.Pow(u, 0.8d))) * (1f - u * u * u);
                    _upper.Add(side * (p.X + normal.X * half), p.Y + normal.Y * half);
                    _lower.Add(side * (p.X - normal.X * half), p.Y - normal.Y * half);
                }

                m.Strip(_upper, _lower, up, down);
            }

            /// <summary>The point <paramref name="u"/> along a feather's middle, and which way is up from it.</summary>
            private static Point Along(Point root, Point tip, float sag, float u, out Point normal)
            {
                Point chord = tip - root;
                Point bend = (root + tip) * 0.5f - new Point(-chord.Y, chord.X) * sag;
                float v = 1f - u;
                Point heading = (bend - root) * (2f * v) + (tip - bend) * (2f * u);
                float length = Math.Max(1e-5f, heading.Length);
                normal = new Point(-heading.Y / length, heading.X / length);
                return root * (v * v) + bend * (2f * v * u) + tip * (u * u);
            }

            /// <summary>A loose feather lying on the face before the grade; at V a second, smaller one across it.</summary>
            private void LooseFeathers(VectorMesh m)
            {
                float right = Space.Grade - 0.16f;
                float room = right - Space.TextEnd - 0.2f;
                if (room < 0.5f) return;
                float length = Math.Min(1.15f, room);
                float x = right - length * 0.5f;
                float position = 0.25f + 0.25f * VectorMesh.Clamp01(x / Space.HalfWidth);
                float strength = _level >= 5 ? 1f : 0.7f;
                var root = new Point(-length * 0.5f, 0f);
                var tip = new Point(length * 0.5f, 0f);
                if (_level >= 5)
                {
                    m.Place(x - length * 0.12f, -0.06f, -0.32f, 0.7f);
                    Feather(m, 1f, root, tip, 0.1f, 0.1f, Tint(position, 0.3f).With(0.3f), Shade(position, 0.5f).With(0.08f), 8);
                    m.Line(root.X, root.Y - 0.01f, tip.X * 0.7f, tip.Y - 0.03f, 0.012f, _white.With(0.1f), _white.With(0.45f));
                }

                m.Place(x, -0.02f, 0.14f);
                Feather(m, 1f, root, tip, 0.1f, 0.1f, Tint(position, 0.3f).With(0.5f * strength), Shade(position, 0.5f).With(0.12f * strength), 8);
                m.Line(root.X - 0.08f, root.Y + 0.01f, tip.X * 0.7f, tip.Y - 0.03f, 0.014f, _white.With(0.15f * strength), _white.With(0.6f * strength));
                m.Place(0f, 0f);
            }

            /// <summary>
            /// The frame's colour: ALL PERFECT's gradient from the left end to the right, and with the level lighter
            /// toward the top and deeper toward the bottom.
            /// </summary>
            private readonly struct Sweep : VectorMesh.IShade
            {
                private readonly float _halfWidth;
                private readonly float _halfHeight;
                private readonly float _tone;
                private readonly float _alpha;

                internal Sweep(float halfWidth, float halfHeight, float tone, float alpha)
                {
                    _halfWidth = halfWidth;
                    _halfHeight = halfHeight;
                    _tone = tone;
                    _alpha = alpha;
                }

                public Ink At(Point point, float along)
                {
                    float position = 0.5f * VectorMesh.Clamp01((point.X + _halfWidth) / (2f * _halfWidth));
                    float up = VectorMesh.Clamp01((point.Y + _halfHeight) / (2f * _halfHeight));
                    return Ink.Lerp(Shade(position, 0.7f * _tone), Tint(position, 0.55f * _tone), up).With(_alpha);
                }
            }

            /// <summary>The face's colour: one pair of colours up the left end, another up the right.</summary>
            private readonly struct Dusk : VectorMesh.IShade
            {
                private readonly Ink _leftBottom;
                private readonly Ink _leftTop;
                private readonly Ink _rightBottom;
                private readonly Ink _rightTop;
                private readonly float _halfWidth;
                private readonly float _halfHeight;

                internal Dusk(Ink leftBottom, Ink leftTop, Ink rightBottom, Ink rightTop, float halfWidth, float halfHeight)
                {
                    _leftBottom = leftBottom;
                    _leftTop = leftTop;
                    _rightBottom = rightBottom;
                    _rightTop = rightTop;
                    _halfWidth = halfWidth;
                    _halfHeight = halfHeight;
                }

                public Ink At(Point point, float along)
                {
                    float across = VectorMesh.Clamp01((point.X + _halfWidth) / (2f * _halfWidth));
                    float up = VectorMesh.Clamp01((point.Y + _halfHeight) / (2f * _halfHeight));
                    return Ink.Lerp(Ink.Lerp(_leftBottom, _rightBottom, across), Ink.Lerp(_leftTop, _rightTop, across), up);
                }
            }
        }
    }
}
