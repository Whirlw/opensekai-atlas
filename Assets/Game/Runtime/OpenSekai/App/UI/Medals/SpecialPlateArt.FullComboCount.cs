using System;
using System.Collections.Generic;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        private static SpecialPlateArt FullComboCount(in MedalStep step) => new LaurelArt(step.Rise);

        /// <summary>
        /// 全连达人: the laurels of a master. A branch of amber-gold laurel is tied at the middle of each
        /// end of the plate and grows both ways round the corners and inward along the long edges, its
        /// leaves standing out of the frame, so the plate lies in an opened wreath; the band and the face
        /// before the grade carry the same wreath closed round a diamond. The face is warm amber honey.
        /// Grade I has three flat leaves a branch, in one mid-tone of the series' gold on a lifted,
        /// flatter face, round a single frame line. II grows a leaf and runs the stem on as a thin line
        /// round the whole plate, with a thin inner line. III grows the branches past the corners, splits
        /// every leaf into a lit and a shaded half, ties the ends with a large diamond and sets a small
        /// wreath on the face. IV adds a leaflet between every two leaves, pale hearts, a diamond row at
        /// the middle of each long edge and a diamond in the wreath. V, the rare one, has the longest
        /// branches with a white vein on every leaf, a crest at the top where two sprays cradle a star, a
        /// white edge on the frame and a full wreath round a star on the face. On V a light climbs the
        /// branches leaf by leaf from the ties to the crest, where the star flashes once; nothing else
        /// moves.
        /// </summary>
        private sealed class LaurelArt : SpecialPlateArt
        {
            private const float MAIN = -0.016f;
            private const float INNER = -0.078f;
            private const float STEM = 0.1f;
            private const float COMPACT_STEM = 0.07f;
            private const float LEAF = 0.25f;
            private const float LEAN = 0.66f;
            private const float STEP = 0.17f;
            private const float FIRST = 0.12f;
            private const float LAP = 4.5f;
            private const float SWEEP = 1.7f;
            private const float AFTERGLOW = 0.3f;

            private static readonly Ink _white = Ink.Of(255, 251, 238);

            private readonly List<Leaf> _leaves = new List<Leaf>();
            private readonly Ink _light;
            private readonly Ink _metal;
            private readonly Ink _deep;
            private readonly Ink _faceTop;
            private readonly Ink _faceBottom;
            private readonly Ink _bandTop;
            private readonly Ink _bandBottom;
            private readonly Ink _textTop;
            private readonly Ink _textBottom;
            private float _stem;
            private float _reach;
            private float _wreathX;
            private bool _wreath;
            private bool _crest;

            /// <summary>
            /// Every grade uses the same amber gold. Grade I flattens it to the series' own mid-tone and lifts the
            /// face; each grade opens the deep-to-pale ramp a step, the pale end last, down to V's full contrast.
            /// </summary>
            internal LaurelArt(float rise)
            {
                float shine = rise * rise;
                _metal = Ink.Of(255, 198, 112);
                _light = Ink.Lerp(_metal, Ink.Of(255, 240, 204), shine);
                _deep = Ink.Lerp(_metal, Ink.Of(232, 158, 66), rise);
                _faceTop = Ink.Lerp(Ink.Of(195, 129, 48), Ink.Of(183, 116, 36), rise);
                _faceBottom = Ink.Lerp(Ink.Of(165, 102, 31), Ink.Of(136, 80, 21), rise);
                _bandTop = Ink.Lerp(Ink.Of(179, 115, 38), Ink.Of(161, 99, 27), rise);
                _bandBottom = Ink.Lerp(Ink.Of(150, 92, 25), Ink.Of(118, 67, 17), rise);
                _textTop = Ink.Of(255, 249, 230);
                _textBottom = Ink.Of(255, 220, 160);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            private int Level => Step.Level;

            /// <summary>Diamond hearts: none below IV, pale on IV, white on V.</summary>
            private Ink Heart => Level >= 5 ? _white : Level == 4 ? _light : default;

            /// <summary>A leaf's lit half and its shaded half; the same flat gold on the low grades.</summary>
            private Ink Lit => Ink.Lerp(_metal, _light, 0.75f);

            private VectorMesh.Rise Metal => new VectorMesh.Rise(_deep, _light, -Space.HalfHeight - 0.1f, Space.HalfHeight + 0.16f);

            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Round, 0f);

            protected override void Arrange()
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                _stem = compact ? COMPACT_STEM : STEM;
                _leaves.Clear();

                // The crest needs room at the top's middle; a small plate has it only when wide enough.
                _crest = Level >= 5 && (!compact || w > 1.5f);
                float gap = Space.Grade - Space.TextEnd;
                _wreath = !compact && Level >= 3 && gap > 0.75f;
                _wreathX = (Space.TextEnd + Space.Grade) * 0.5f;

                // Four branches, each from an end's middle round a corner and inward along a long edge.
                float zoom = compact ? 1.05f : 1f;
                float step = STEP * zoom;
                int wanted = compact ? (Level >= 5 ? 4 : Level >= 3 ? 3 : 2) : Level >= 5 ? 10 : Level == 4 ? 7 : Level + 2;
                float r = Space.Radius + _stem;
                float keep = _crest ? (compact ? 0.5f : 1f) : Level >= 3 ? 0.42f : 0.2f;
                float room = h + _stem - r + r * PI * 0.5f + w - Space.Radius - keep;
                int count = Math.Max(1, Math.Min(wanted, 1 + (int)((room - FIRST) / step)));
                _reach = FIRST + (count - 1) * step;
                for (int quarter = 0; quarter < 4; quarter++)
                {
                    float mx = quarter % 2 == 0 ? 1f : -1f;
                    float my = quarter < 2 ? 1f : -1f;
                    for (int i = 0; i < count; i++)
                    {
                        float s = FIRST + i * step;
                        float taper = count > 1 ? (float)i / (count - 1) : 0f;
                        float size = zoom * (1f - 0.34f * taper);
                        float order = 0.72f * s / Math.Max(_reach, 0.01f);
                        AddLeaf(s, LEAN, LEAF * size, order, mx, my);
                        // IV: a leaflet between two leaves, lying close along the stem on its inner side.
                        if (Level >= 4 && i < count - 1) AddLeaf(s + step * 0.5f, -0.3f, LEAF * 0.52f * size, order + 0.02f, mx, my);
                    }

                    // The branch ends in a leaf along the stem.
                    if (Level >= 3) AddLeaf(_reach + step * 0.55f, 0.12f, LEAF * 0.6f * zoom, 0.74f, mx, my);
                }

                if (!_crest) return;
                // V: two sprays on the top edge rise toward the star between them, the nearest leaf the largest.
                int sprays = compact ? 2 : 4;
                float edge = h + _stem;
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int k = 0; k < sprays; k++)
                    {
                        float x = 0.3f + k * 0.165f;
                        float size = 1.06f - 0.17f * k;
                        float lean = 0.82f - 0.07f * k;
                        var dir = new Point(-side * (float)Math.Cos(lean), (float)Math.Sin(lean));
                        _leaves.Add(new Leaf(new Point(side * x, edge), dir, LEAF * size, 0.96f - 0.05f * k));
                    }
                }
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                var face = new VectorMesh.Rise(_faceBottom, _faceTop, -h, h);
                m.Box(0f, 0f, w, h, Space.Radius, face);
                if (Space.Compact) return;

                // The band, a deeper amber, and its edge.
                Path path = m.NewPath();
                LeftPart(path, Space.Band, Corner.Round, 0f);
                m.Fill(path, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_bandBottom, _bandTop, -h, h));
                m.Line(Space.Band, -h, Space.Band, h, 0.014f, _deep.With(0.7f), _light.With(0.7f));
                if (!_wreath) return;

                // III: a small wreath before the grade; IV closes it further round a diamond, V round a star.
                int side = Level >= 5 ? 7 : Level == 4 ? 5 : 3;
                float show = Level >= 5 ? 0.9f : Level == 4 ? 0.72f : 0.55f;
                if (Level >= 5) m.Glow(_wreathX, 0f, 0.5f, 0.36f, _light.With(0.14f));
                Wreath(m, _wreathX, -0.01f, 0.2f, 0.115f, side, 0.36f, show, 0.012f);
                if (Level >= 5)
                {
                    m.Sparkle(_wreathX, 0f, 0.13f, 0.13f, _light.With(0.95f));
                    m.Diamond(_wreathX, 0f, 0.036f, _white, default);
                }
                else if (Level == 4)
                {
                    m.Diamond(_wreathX, 0f, 0.055f, _metal.With(0.85f), _light);
                }
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Ink heart = Heart;
                Path path;

                // II: a thin line inside, on the face.
                if (Level >= 2)
                {
                    path = m.NewPath();
                    Outline(path, compact ? -0.085f : INNER);
                    m.Stroke(path, true, compact ? 0.016f : 0.012f, _light.With(0.5f));
                }

                // The stems: I has only the branches' own; from II they run on round the whole plate.
                float stemWidth = compact ? 0.024f : 0.018f;
                if (Level >= 2)
                {
                    path = m.NewPath();
                    Outline(path, _stem);
                    m.Stroke(path, true, stemWidth, _metal.With(0.9f));
                }
                else
                {
                    for (int quarter = 0; quarter < 4; quarter++)
                    {
                        float mx = quarter % 2 == 0 ? 1f : -1f;
                        float my = quarter < 2 ? 1f : -1f;
                        path = m.NewPath();
                        float end = _reach + 0.06f;
                        for (int i = 0; i <= 10; i++)
                        {
                            Point at = StemAt(end * i / 10f, out _);
                            path.Add(at.X * mx, at.Y * my);
                        }

                        m.Stroke(path, false, stemWidth, _metal.With(0.9f));
                    }
                }

                // The frame's own line.
                path = m.NewPath();
                Outline(path, compact ? -0.03f : MAIN);
                m.Stroke(path, true, compact ? 0.06f : 0.04f, Metal);
                if (Level >= 5)
                {
                    // V: a white edge along the top of the line.
                    path = m.NewPath();
                    Outline(path, compact ? -0.018f : -0.006f);
                    m.Stroke(path, true, compact ? 0.016f : 0.011f, new VectorMesh.Rise(_white.With(0f), _white.With(0.85f), -h * 0.2f, h));
                }

                // The laurel.
                bool split = Level >= 3;
                Ink lit = split ? Lit : _metal;
                Ink shaded = split ? _deep : _metal;
                foreach (Leaf leaf in _leaves) DrawLeaf(m, leaf, lit, shaded, split, Level >= 5);

                // The ties: a small diamond on I and II, a large one from III, a row out of the end on IV and V.
                float tie = w + _stem;
                if (Level >= 3)
                {
                    int ends = compact ? 1 : Level >= 5 ? 3 : Level == 4 ? 2 : 1;
                    EndDiamonds(m, tie, 1f, _metal, heart, ends);
                    EndDiamonds(m, -tie, -1f, _metal, heart, ends);
                }
                else
                {
                    float size = compact ? 0.085f : 0.07f;
                    m.Diamond(tie, 0f, size, _metal, default);
                    m.Diamond(-tie, 0f, size, _metal, default);
                }

                float top = h + _stem;
                if (_crest)
                {
                    // V: the star the two sprays cradle.
                    float y = top + (compact ? 0.05f : 0.07f);
                    m.Sparkle(0f, y, 0.2f, compact ? 0.2f : 0.24f, _light);
                    m.Diamond(0f, y, 0.075f, _metal, _white);
                    if (!compact)
                    {
                        m.Diamond(-0.17f, top, 0.036f, _light, default);
                        m.Diamond(0.17f, top, 0.036f, _light, default);
                    }
                }
                else if (Level >= 4)
                {
                    m.Diamond(0f, top, compact ? 0.085f : 0.075f, _metal, heart);
                    if (!compact) SideDiamonds(m, 0.15f, top, _metal, default);
                }
                else if (Level == 3)
                {
                    m.Diamond(0f, top, compact ? 0.075f : 0.06f, _metal, default);
                }

                if (Level < 4) return;
                // IV: a diamond under the middle; V makes it a row.
                m.Diamond(0f, -top, compact ? 0.08f : 0.07f, _metal, heart);
                if (Level >= 5 && !compact) SideDiamonds(m, 0.16f, -top, _metal, heart);
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                // A light climbs the branches leaf by leaf, from the ties to the crest, and the star flashes once.
                float head = VectorMesh.Cycle(time, LAP) * SWEEP;
                foreach (Leaf leaf in _leaves)
                {
                    float since = head - leaf.Order;
                    if (since < 0f || since > AFTERGLOW) continue;
                    float glow = 1f - since / AFTERGLOW;
                    Ink ink = _white.With(0.92f * glow * glow);
                    DrawLeaf(m, leaf, ink, ink, false, false);
                }

                if (!_crest) return;
                float after = head - 1.02f;
                if (after < 0f || after > 0.5f) return;
                float flash = (1f - after / 0.5f) * (1f - after / 0.5f);
                float y = Space.HalfHeight + _stem + (Space.Compact ? 0.05f : 0.07f);
                float reach = 0.2f + 0.08f * flash;
                m.Sparkle(0f, y, reach, reach, _white.With(flash));
            }

            internal override void Emblem(VectorMesh m)
            {
                // The wreath closes a leaf further with each grade, round a diamond; V's holds a star.
                Wreath(m, 0f, -0.02f, 0.33f, 0.2f, Level + 2, 0.37f, 1f, 0.03f);
                if (Level >= 5)
                {
                    m.Sparkle(0f, 0f, 0.23f, 0.23f, _light);
                    m.Diamond(0f, 0f, 0.06f, _white, default);
                }
                else
                {
                    m.Diamond(0f, 0f, Level >= 3 ? 0.13f : 0.11f, Lerped(0.5f), Heart);
                }
            }

            private Ink Lerped(float share) => Ink.Lerp(_deep, _light, share);

            /// <summary>
            /// A point on the upper left branch's stem, <paramref name="s"/> along it from the middle of the left
            /// end: up the end, round the corner, then right along the top edge.
            /// </summary>
            private Point StemAt(float s, out Point tangent)
            {
                float width = Space.HalfWidth + _stem;
                float height = Space.HalfHeight + _stem;
                float r = Space.Radius + _stem;
                float up = height - r;
                float turn = r * PI * 0.5f;
                if (s < up)
                {
                    tangent = new Point(0f, 1f);
                    return new Point(-width, s);
                }

                if (s < up + turn)
                {
                    float angle = PI - (s - up) / r;
                    float cos = (float)Math.Cos(angle);
                    float sin = (float)Math.Sin(angle);
                    tangent = new Point(sin, -cos);
                    return new Point(-width + r + r * cos, height - r + r * sin);
                }

                tangent = new Point(1f, 0f);
                return new Point(-width + r + s - up - turn, height);
            }

            /// <summary>
            /// A leaf on a branch, <paramref name="s"/> along its stem and leaning <paramref name="lean"/> out of
            /// it (inward when negative); <paramref name="mx"/> and <paramref name="my"/> mirror the upper left
            /// branch into the other three.
            /// </summary>
            private void AddLeaf(float s, float lean, float length, float order, float mx, float my)
            {
                Point at = StemAt(s, out Point along);
                var outward = new Point(-along.Y, along.X);
                Point dir = along * (float)Math.Cos(lean) + outward * (float)Math.Sin(lean);
                _leaves.Add(new Leaf(new Point(at.X * mx, at.Y * my), new Point(dir.X * mx, dir.Y * my), length, order));
            }

            /// <summary>
            /// One laurel leaf, pointed at both ends and widest a third along. When <paramref name="split"/> its
            /// upper half takes <paramref name="lit"/> and its lower <paramref name="shaded"/>;
            /// <paramref name="vein"/> adds a white midrib.
            /// </summary>
            private static void DrawLeaf(VectorMesh m, in Leaf leaf, Ink lit, Ink shaded, bool split, bool vein)
            {
                Point dir = leaf.Dir;
                var side = new Point(-dir.Y, dir.X);
                if (side.Y < 0f) side = side * -1f;
                float half = leaf.Length * 0.25f;
                Point root = leaf.Base;
                Point tip = root + dir * leaf.Length;
                Point belly = root + dir * (leaf.Length * 0.3f);
                Point shoulder = root + dir * (leaf.Length * 0.66f);
                Point upperBelly = belly + side * half;
                Point upperShoulder = shoulder + side * (half * 0.74f);
                Point lowerBelly = belly - side * half;
                Point lowerShoulder = shoulder - side * (half * 0.74f);
                if (split)
                {
                    m.Quad(root, upperBelly, upperShoulder, tip, lit);
                    m.Quad(root, tip, lowerShoulder, lowerBelly, shaded);
                }
                else
                {
                    Path path = m.NewPath();
                    path.Add(root);
                    path.Add(upperBelly);
                    path.Add(upperShoulder);
                    path.Add(tip);
                    path.Add(lowerShoulder);
                    path.Add(lowerBelly);
                    m.Fill(path, root + dir * (leaf.Length * 0.45f), lit);
                }

                if (!vein) return;
                Point from = root + dir * (leaf.Length * 0.12f);
                Point to = root + dir * (leaf.Length * 0.86f);
                m.Line(from.X, from.Y, to.X, to.Y, leaf.Length * 0.045f, _white.With(0.35f), _white.With(0.95f));
            }

            /// <summary>
            /// Two branches tied at the bottom of a circle and bent up round it, <paramref name="perSide"/> leaves
            /// each, open at the top.
            /// </summary>
            private void Wreath(VectorMesh m, float x, float y, float radius, float length, int perSide, float step, float show, float stem)
            {
                const float START = 0.3f;
                float end = START + (perSide - 1) * step + 0.12f;
                m.ArcLine(x, y, radius, -PI * 0.5f - end, -PI * 0.5f + end, stem, Lerped(0.4f).With(show));
                bool split = Level >= 3;
                Ink lit = (split ? Lit : _metal).With(show);
                Ink shaded = (split ? _deep : _metal).With(show);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i < perSide; i++)
                    {
                        float angle = -PI * 0.5f + side * (START + i * step);
                        var radial = new Point((float)Math.Cos(angle), (float)Math.Sin(angle));
                        Point along = new Point(-radial.Y, radial.X) * side;
                        Point dir = along * (float)Math.Cos(0.6f) + radial * (float)Math.Sin(0.6f);
                        float size = 1f - 0.28f * i / Math.Max(1, perSide - 1);
                        var leaf = new Leaf(new Point(x, y) + radial * radius, dir, length * size, 0f);
                        DrawLeaf(m, leaf, lit, shaded, split, false);
                    }
                }

                m.Diamond(x, y - radius, length * 0.3f, Lerped(0.6f).With(show), default);
            }

            /// <summary>A leaf: where it leaves the stem, which way it points, and when the light reaches it.</summary>
            private readonly struct Leaf
            {
                internal readonly Point Base;
                internal readonly Point Dir;
                internal readonly float Length;
                internal readonly float Order;

                internal Leaf(Point root, Point dir, float length, float order)
                {
                    Base = root;
                    Dir = dir;
                    Length = length;
                    Order = order;
                }
            }
        }
    }
}
