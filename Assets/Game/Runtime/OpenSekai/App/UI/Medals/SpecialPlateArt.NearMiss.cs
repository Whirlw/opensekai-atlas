using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>毫厘之间 (GREAT): a plate in two pieces a hair apart.</summary>
        private static SpecialPlateArt NearMiss(in MedalStep step) => new HairlineArt(step.Rise);

        /// <summary>
        /// 毫厘之间: ONE NOTE AWAY as a plate in two pieces that do not quite meet. Before the grade the
        /// plate is cut through; each piece ends in a point, as the emblem's two do, and the points stop
        /// a hair apart, a rose hairline above and below them. I is just the split plate with one line
        /// and a small diamond at each end, the line a flat violet on a lifted violet face and the hair
        /// soft; each level after keeps the colours and widens their range. II adds an outer line
        /// that stops short of the cut, so the cut opens like a notch, and a faint scale along the face.
        /// III adds notes on the top edge up to the gap and, across it, the one that got away; its line
        /// pales toward the points. IV adds a wedge of light on the face closing in on the gap, a third
        /// note and a second diamond at each end, in full violet with white points and a bright hair.
        /// On IV a light runs round the outline and flashes rose each time it jumps the gap.
        /// </summary>
        private sealed class HairlineArt : SpecialPlateArt
        {
            private const float LAP = 4.8f;
            private const int STEPS = 7;

            /// <summary>How long the points of a whole plate's frame are.</summary>
            private const float TIP = 0.17f;

            private static readonly Ink _white = Ink.Of(255, 250, 255);
            private static readonly Ink _pale = Ink.Of(240, 224, 255);
            private static readonly Ink _violet = Ink.Of(214, 150, 255);
            private static readonly Ink _deep = Ink.Of(140, 86, 214);
            private static readonly Ink _rose = Ink.Of(255, 156, 206);

            // The foot of I's line: the series violet itself, a hair deeper, so the line is flat.
            private static readonly Ink _flatDeep = Ink.Of(204, 142, 252);

            // The face, the same violet on every level: deep with a steep fall on IV, lifted and flatter on I.
            private static readonly Ink _groundTopFull = Ink.Of(80, 50, 117);
            private static readonly Ink _groundBottomFull = Ink.Of(42, 31, 65);
            private static readonly Ink _groundTopFlat = Ink.Of(102, 63, 150);
            private static readonly Ink _groundBottomFlat = Ink.Of(77, 49, 117);

            private readonly float _rise;
            private readonly Ink _inkDeep;
            private readonly Ink _inkTop;
            private readonly Ink _inkNear;
            private readonly Ink _hair;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Ink _textTop;
            private readonly Ink _textBottom;

            private float _jumpTop;
            private float _jumpBottom;
            private Point _sparkTop;
            private Point _sparkBottom;

            internal HairlineArt(float rise)
            {
                _rise = rise;
                // Highlights come late: a touch of pale on III, white only on IV.
                float shine = rise * rise * rise;
                // Every level keeps the same violet and rose; only the range widens. I's line is a flat
                // violet on a lifted face; each level deepens its foot, lightens its head and darkens the face.
                _inkDeep = Ink.Lerp(_flatDeep, _deep, rise);
                _inkTop = Ink.Lerp(_violet, _pale, 0.3f * rise);
                _inkNear = Ink.Lerp(_inkTop, _white, shine);
                _hair = _rose.With(VectorMesh.Mix(0.55f, 0.95f, rise));
                _groundTop = Ink.Lerp(_groundTopFlat, _groundTopFull, rise);
                _groundBottom = Ink.Lerp(_groundBottomFlat, _groundBottomFull, rise);
                _textTop = Ink.Lerp(Ink.Of(246, 234, 255), Ink.Of(252, 244, 255), rise);
                _textBottom = Ink.Lerp(Ink.Of(226, 200, 255), Ink.Of(222, 192, 255), rise);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            /// <summary>The cut stands in for the grade's divider.</summary>
            internal override bool DividesGrade => true;

            private int Level => Step.Level;

            /// <summary>
            /// A thumbnail has no grade and its emblem in the middle: it stays whole, and only its frame
            /// stops a hair short above and below the emblem's own gap.
            /// </summary>
            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>Where the two pieces almost meet.</summary>
            private float Seam => HasGrade ? Space.Grade - (Space.Compact ? 0.02f : 0.06f) : 0f;

            /// <summary>How far each point stops from the seam.</summary>
            private float Hair => Space.Compact ? 0.05f : 0.03f;

            /// <summary>How far the pieces' ends stand from the seam, above and below the points.</summary>
            private float Mouth => !HasGrade ? Hair : Space.Compact ? 0.19f : 0.15f;

            /// <summary>Half the height of a point where it leaves its piece.</summary>
            private float Nose => Space.Compact ? 0.2f : 0.17f;

            /// <summary>The corners either side of the cut.</summary>
            private float Bend => Space.Compact ? 0.08f : 0.05f;

            private float Outer => Space.Compact ? 0.09f : 0.062f;

            private float MainGrow => Space.Compact ? -0.02f : -0.016f;

            /// <summary>How far from the cut the main line starts to pale.</summary>
            private float Reach => Space.Compact ? 1.1f : 0.9f;

            protected override void Outline(Path path, float grow)
            {
                if (!HasGrade)
                {
                    PlateOutline(path, grow, Corner.Round, 0f);
                    return;
                }

                // Over the top of the left piece to its point, across the gap and round the right
                // piece back to its point, across again and under the left piece home.
                var left = new Path();
                var right = new Path();
                int leftPoint = Piece(left, grow, -1f);
                int rightPoint = Piece(right, grow, 1f);
                for (int i = 0; i <= leftPoint; i++) path.Add(left[i]);
                for (int i = 0; i <= right.Count; i++) path.Add(right[(rightPoint - i + right.Count) % right.Count]);
                for (int i = leftPoint; i < left.Count; i++) path.Add(left[i]);
            }

            protected override void Arrange()
            {
                // Where the light crosses the gap, going right over the top and left under the bottom.
                Path outline = OutlinePath;
                float total = outline.Length(true);
                float along = 0f;
                int crossings = 0;
                for (int i = 0; i < outline.Count; i++)
                {
                    Point a = outline[i];
                    Point b = outline[(i + 1) % outline.Count];
                    float step = (b - a).Length;
                    if ((a.X - Seam) * (b.X - Seam) < 0f)
                    {
                        float t = (Seam - a.X) / (b.X - a.X);
                        float at = (along + step * t) / total;
                        Point middle = Point.Lerp(a, b, t);
                        if (crossings++ == 0)
                        {
                            _jumpTop = at;
                            _sparkTop = middle;
                        }
                        else
                        {
                            _jumpBottom = at;
                            _sparkBottom = middle;
                        }
                    }

                    along += step;
                }
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                var face = new VectorMesh.Rise(_groundBottom, _groundTop, -h, h);
                Path path;
                if (HasGrade)
                {
                    path = m.NewPath();
                    Piece(path, 0f, -1f);
                    m.Fill(path, new Point((Seam - Mouth - w) * 0.5f, 0f), face);
                    // The grade's piece, a shade lighter than the rest.
                    path = m.NewPath();
                    Piece(path, 0f, 1f);
                    m.Fill(path, new Point((Seam + Mouth + w) * 0.5f, 0f),
                        new VectorMesh.Rise(Ink.Lerp(_groundBottom, _violet, 0.04f), Ink.Lerp(_groundTop, _violet, 0.14f), -h, h));
                }
                else
                {
                    m.Box(0f, 0f, w, h, Space.Radius, face);
                }

                if (Space.Compact) return;

                // The band, tinted and edged in the level's violet.
                path = m.NewPath();
                LeftPart(path, Space.Band, Corner.Round, 0f);
                m.Fill(path, new Point((Space.Band - w) * 0.5f, 0f),
                    new VectorMesh.Rise(_inkDeep.With(0.1f), _violet.With(VectorMesh.Mix(0.16f, 0.3f, _rise)), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.02f, _inkTop.With(VectorMesh.Mix(0.75f, 0.85f, _rise)), _inkDeep.With(0.8f));

                float right = Seam - Mouth - 0.1f;
                if (Level >= 2) Ruler(m, Space.Band + 0.08f, right, -h + 0.085f);
                if (Level >= 4) Wedge(m);
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float outer = Outer;

                // From II, a line outside that stops short of the cut, so the cut opens like a notch.
                if (Level >= 2)
                {
                    var rim = new VectorMesh.Solid(_violet.With(VectorMesh.Mix(0.65f, 0.75f, _rise)));
                    Pieces(m, outer, Mouth + 0.06f, compact ? 0.03f : 0.016f, rim);
                }

                // The line itself, paler toward the points from III, white at them on IV.
                var line = new Near(_inkDeep, _inkTop, _inkNear, h, Seam, Reach);
                if (HasGrade)
                {
                    Pieces(m, MainGrow, 0f, compact ? 0.062f : 0.042f, line);
                }
                else
                {
                    // A whole plate's line stops short of the middle, above and below, in two points.
                    Pieces(m, MainGrow, Hair + TIP * 0.6f, 0.062f, line);
                    for (int side = -1; side <= 1; side += 2) Points(m, side * (h + MainGrow));
                }

                // The hair, above and below the points: thin and dim below, brighter and a little bolder by IV.
                float reach = h + (Level >= 2 ? outer : 0f) + (compact ? 0.07f : 0.1f);
                float from = HasGrade ? Math.Max(Nose * 0.45f, 0.06f) : h - 0.1f;
                float hair = (compact ? 0.02f : 0.012f) * VectorMesh.Mix(0.85f, 1.3f, _rise);
                for (int side = -1; side <= 1; side += 2)
                {
                    m.Line(Seam, side * from, Seam, side * reach, hair, _hair, _hair.With(0f));
                }

                if (Level >= 3) Notes(m, h + outer);
                if (Level >= 4)
                {
                    // IV: a pair of diamonds with white hearts at each end.
                    EndDiamonds(m, -w - outer, -1f, _violet, _white, 2);
                    EndDiamonds(m, w + outer, 1f, _violet, _white, 2);
                    return;
                }

                // Below IV: one small plain diamond on each end.
                float size = compact ? 0.075f : 0.05f;
                m.Diamond(-w - outer, 0f, size, _violet, default);
                m.Diamond(w + outer, 0f, size, _violet, default);
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                float at = Along(time);
                float top = Passed(at, _jumpTop, 0.08f);
                float bottom = Passed(at, _jumpBottom, 0.08f);
                // The light flushes rose as it jumps the gap, and a sliver of rose lights the gap.
                Ink head = Ink.Lerp(_white, _rose, Math.Max(top, bottom));
                RunAround(m, head, _pale, Space.Compact ? 0.07f : 0.045f, at, 0.14f);
                Flash(m, _sparkTop, top);
                Flash(m, _sparkBottom, bottom);
            }

            /// <summary>The series' two points a hair apart, the hair in the level's rose.</summary>
            internal override void Emblem(VectorMesh m)
            {
                Ink ink = TextTop;
                m.Place(0f, 0f, 0f, 0.92f);
                m.Triangle(new Point(-0.45f, 0.25f), new Point(-0.07f, 0f), new Point(-0.45f, -0.25f), ink);
                m.Triangle(new Point(0.45f, 0.25f), new Point(0.45f, -0.25f), new Point(0.07f, 0f), ink.Fade(0.72f));
                m.Line(0f, 0.46f, 0f, 0.1f, 0.045f, _hair.With(0.2f), _hair);
                m.Line(0f, -0.1f, 0f, -0.46f, 0.045f, _hair, _hair.With(0.2f));
                m.Place(0f, 0f);
            }

            /// <summary>Where the light is on its way round, 0 to 1 from the middle of the left end.</summary>
            private static float Along(float time) => VectorMesh.Cycle(time, LAP);

            /// <summary>A thin upright sliver of rose where the light jumps the gap.</summary>
            private void Flash(VectorMesh m, Point at, float flash)
            {
                if (flash <= 0f) return;
                float size = Space.Compact ? 1.3f : 1f;
                float reach = 0.16f * size * flash;
                m.Kite(at.X, at.Y, 0.022f * size, reach, reach, _rose.With(flash));
            }

            /// <summary>The two ends of a whole plate's line, pointing at each other across the gap at <paramref name="y"/>.</summary>
            private void Points(VectorMesh m, float y)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float point = Seam + side * Hair;
                    float back = point + side * TIP;
                    m.Triangle(new Point(back, y + 0.07f), new Point(point, y), new Point(back, y - 0.07f), _inkNear);
                }
            }

            /// <summary>The notes on the top edge: two up to the gap on III, three on IV, and across it the one that got away.</summary>
            private void Notes(VectorMesh m, float y)
            {
                bool compact = Space.Compact;
                float size = !HasGrade ? 0.055f : compact ? 0.06f : 0.042f;
                float gap = !HasGrade ? 0.13f : compact ? 0.17f : 0.12f;
                // A thumbnail's half is short: its notes start nearer the middle.
                float first = !HasGrade ? 0.3f : Mouth + (compact ? 0.24f : 0.2f);
                Ink ink = Ink.Lerp(_violet, _pale, 0.5f);
                Ink heart = Level >= 4 ? _white : default;
                for (int i = 0; i < Level - 1; i++) m.Diamond(Seam - first - i * gap, y, i == 0 ? size * 1.15f : size, ink, heart);
                m.Diamond(Seam + first, y, size * 1.15f, _rose, heart);
            }

            /// <summary>A light wedge on the face that closes in on the left point.</summary>
            private void Wedge(VectorMesh m)
            {
                float tip = Seam - Hair - 0.05f;
                float length = Math.Min(1.4f, tip - Space.TextEnd - 0.3f);
                if (length < 0.3f) return;
                float back = tip - length;
                const float HALF = 0.16f;
                Path path = m.NewPath();
                path.Add(back, HALF);
                path.Add(tip, 0f);
                path.Add(back, -HALF);
                m.Fill(path, new Point(back + length * 0.3f, 0f), new VectorMesh.Across(_violet.With(0f), _violet.With(0.4f), back, tip));
                m.Line(back, HALF, tip, 0f, 0.014f, _pale.With(0f), _pale.With(0.85f));
                m.Line(back, -HALF, tip, 0f, 0.014f, _pale.With(0f), _pale.With(0.85f));
            }

            /// <summary>A coarse scale's ticks standing on the bottom edge at <paramref name="y"/>, counted from the cut; brighter past the text.</summary>
            private void Ruler(VectorMesh m, float left, float right, float y)
            {
                const float STEP = 0.2f;
                const float TALL = 0.05f;
                float strength = VectorMesh.Mix(0.8f, 1f, _rise);
                for (int i = 0; right - i * STEP >= left; i++)
                {
                    float x = right - i * STEP;
                    float shown = strength * VectorMesh.Mix(0.15f, 0.6f, VectorMesh.Smooth(Space.TextEnd - 0.1f, Space.TextEnd + 0.4f, x));
                    float length = i % 5 == 0 ? TALL * 1.8f : TALL;
                    m.Line(x, y, x, y + length, 0.01f, _violet.With(shown), _violet.With(shown * 0.2f));
                }
            }

            /// <summary>
            /// A line round both pieces grown by <paramref name="grow"/>; with an <paramref name="open"/> distance
            /// it leaves the cut's end out, stopping that far from the seam.
            /// </summary>
            private void Pieces<T>(VectorMesh m, float grow, float open, float width, in T shade) where T : struct, VectorMesh.IShade
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Path path = m.NewPath();
                    if (open > 0f) OpenPiece(path, grow, side, open);
                    else Piece(path, grow, side);
                    m.Stroke(path, open <= 0f, width, shade);
                }
            }

            /// <summary>
            /// One piece of the plate grown by <paramref name="grow"/>, closed: from the middle of its far end over
            /// the top, down the end at the cut and round its point, and back under the bottom.
            /// </summary>
            /// <returns>The index of the point.</returns>
            private int Piece(Path path, float grow, float side)
            {
                float far = side < 0f ? Seam + Space.HalfWidth : Space.HalfWidth - Seam;
                float h = Space.HalfHeight;
                float round = Space.Radius;
                float bend = Bend;
                float mouth = Mouth;
                float nose = Nose;
                Add(path, side, far + grow, 0f);
                Turn(path, side, far - round, h - round, round + grow, 0f, PI * 0.5f);
                // A point where the main line starts to pale, so its shade changes along the straight edge.
                bool wide = far - round > Reach + 0.1f;
                if (wide) Add(path, side, Reach, h + grow);
                Turn(path, side, mouth + bend, h - bend, bend + grow, PI * 0.5f, PI);
                // The point: its slanting sides grown as far as the rest, so they meet further out or in.
                float run = mouth - Hair;
                float slant = (float)Math.Sqrt(run * run + nose * nose);
                float root = nose + grow * (slant - nose) / run;
                Add(path, side, mouth - grow, root);
                int point = path.Count;
                Add(path, side, Hair - grow * slant / nose, 0f);
                Add(path, side, mouth - grow, -root);
                Turn(path, side, mouth + bend, -h + bend, bend + grow, PI, PI * 1.5f);
                if (wide) Add(path, side, Reach, -h - grow);
                Turn(path, side, far - round, -h + round, round + grow, PI * 1.5f, PI * 2f);
                return point;
            }

            /// <summary>One piece's line without its end at the cut: from the top edge round the far end to the bottom edge.</summary>
            private void OpenPiece(Path path, float grow, float side, float stop)
            {
                float far = side < 0f ? Seam + Space.HalfWidth : Space.HalfWidth - Seam;
                float h = Space.HalfHeight;
                float round = Space.Radius;
                Add(path, side, stop, h + grow);
                Turn(path, side, far - round, h - round, round + grow, PI * 0.5f, 0f);
                Turn(path, side, far - round, -h + round, round + grow, 0f, -PI * 0.5f);
                Add(path, side, stop, -h - grow);
            }

            /// <summary>A point <paramref name="u"/> from the seam on a piece's side of it.</summary>
            private void Add(Path path, float side, float u, float y) => path.Add(Seam + side * u, y);

            /// <summary>A round corner, angles measured away from the seam; sharp once grown smaller than nothing.</summary>
            private void Turn(Path path, float side, float u, float y, float radius, float from, float to)
            {
                if (radius <= 0.002f)
                {
                    float middle = (from + to) * 0.5f;
                    Add(path, side, u + radius * Math.Sign(Math.Cos(middle)), y + radius * Math.Sign(Math.Sin(middle)));
                    return;
                }

                for (int i = 0; i <= STEPS; i++)
                {
                    float angle = from + (to - from) * i / STEPS;
                    Add(path, side, u + (float)Math.Cos(angle) * radius, y + (float)Math.Sin(angle) * radius);
                }
            }

            /// <summary>Deep at the bottom and lighter at the top, and nearer <c>near</c> the closer to the cut.</summary>
            private readonly struct Near : VectorMesh.IShade
            {
                private readonly Ink _bottom;
                private readonly Ink _top;
                private readonly Ink _near;
                private readonly float _halfHeight;
                private readonly float _seam;
                private readonly float _reach;

                internal Near(Ink bottom, Ink top, Ink near, float halfHeight, float seam, float reach)
                {
                    _bottom = bottom;
                    _top = top;
                    _near = near;
                    _halfHeight = halfHeight;
                    _seam = seam;
                    _reach = reach;
                }

                public Ink At(Point point, float along)
                {
                    Ink ink = Ink.Lerp(_bottom, _top, VectorMesh.Clamp01((point.Y / _halfHeight + 1f) * 0.5f));
                    return Ink.Lerp(ink, _near, VectorMesh.Clamp01(1f - Math.Abs(point.X - _seam) / _reach));
                }
            }
        }
    }
}
