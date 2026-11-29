using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>腱鞘炎 (COMBO): a plate taped up at both ends like a sore wrist, I to III.</summary>
        private static SpecialPlateArt Tendon(in MedalStep step) => new TendonArt(step.Level);

        /// <summary>
        /// 腱鞘炎: a wrist sore from long combos. Both ends of the plate are taped like a wrist: strips of
        /// bandage wound diagonally round each end, leaning out at the top, lying over the face as a soft gauze
        /// and solid where they fold over the border and round the end. Each level winds one more wrap.
        /// Every level uses the same red-pink at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one wrap at each end, its lines and folds all in one mid-tone of the pink, the face lifted
        /// and evenly lit, a single frame line.
        /// II winds a second wrap, spreads the pink toward its deep and pale ends and lights the crest of each fold.
        /// III winds a third wrap with the full ramp and white crests, adds a fine outer line along each long side
        /// and a clip past each end.
        /// None of them moves.
        /// </summary>
        private sealed class TendonArt : SpecialPlateArt
        {
            // The red-pink series: the pink is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesPink = Ink.Of(254, 142, 150);
            private static readonly Ink _seriesDeep = Ink.Of(254, 101, 110);
            private static readonly Ink _seriesPale = Ink.Of(255, 198, 204);
            private static readonly Ink _seriesLight = Ink.Of(255, 246, 247);

            // How strong the gauze is at the borders and over the middle, where the text is.
            private const float GAUZE_EDGE = 0.55f;
            private const float GAUZE_MIDDLE = 0.05f;
            private const float EDGE_LINE = 0.85f;

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(255, 240, 242);
            private static readonly Ink _textBottom = Ink.Of(255, 188, 196);

            private readonly int _level;
            private readonly Ink _pink;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at III.</summary>
            private readonly Ink _light;

            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;

            // Scratch shapes for cutting a wrap into its parts.
            private readonly Path _wrap = new Path();
            private readonly Path _cutA = new Path();
            private readonly Path _cutB = new Path();
            private readonly Path _part = new Path();

            public TendonArt(int level)
            {
                _level = Math.Max(1, Math.Min(3, level));
                // How far the pink's range is spread: flat at I, partway at II, the full ramp at III.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.55f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _pink = _seriesPink;
                _deep = Ink.Lerp(_seriesPink, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesPink, _seriesPale, tone);
                _light = Ink.Lerp(_seriesPink, _seriesLight, glint);
                // The darks are lifted below III at the same hue and saturation: the face lighter and flatter.
                _groundTop = Ink.Lerp(Ink.Of(180, 54, 77), Ink.Of(147, 48, 66), tone);
                _groundBottom = Ink.Lerp(Ink.Of(128, 40, 59), Ink.Of(91, 38, 47), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>How far a wrap's edge moves toward the end per unit of height: the wraps lean out at the top.</summary>
            private float Lean => Space.Compact ? 0.2f : 0.22f;

            /// <summary>A wrap's width across the plate.</summary>
            private float WrapWidth => Space.Compact ? 0.13f : 0.11f;

            /// <summary>From one wrap to the next: a narrow gap between wraps keeps them countable.</summary>
            private float Pitch => Space.Compact ? 0.18f : 0.145f;

            /// <summary>How far the tape stands past the border where it folds over it.</summary>
            private float Over => Space.Compact ? 0.06f : 0.042f;

            /// <summary>How far in from the end wrap <paramref name="k"/>'s outer edge crosses the plate's middle.</summary>
            private float Inward(int k) => Lean * Space.HalfHeight * 0.6f + k * Pitch;

            /// <summary>How far the outer wrap stands past the end where it goes round its top corner.</summary>
            private float EndOver => Space.Compact ? 0.035f : 0.024f;

            /// <summary>Half the height of the quiet middle, where the gauze is all but clear behind the text and grade.</summary>
            private float Quiet => Space.Compact ? 0.1f : 0.13f;

            /// <summary>How deep the solid fold reaches in from the border.</summary>
            private float Fold => Space.Compact ? 0.08f : 0.065f;

            protected override void Outline(Path path, float grow)
            {
                PlateOutline(path, grow, Corner.Round, 0f);
            }

            internal override void Ground(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                PlateOutline(face, 0f, Corner.Round, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));

                if (!compact)
                {
                    Path band = m.NewPath();
                    LeftPart(band, Space.Band, Corner.Round, 0f);
                    m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.12f), _pink.With(0.24f), -h, h));
                    m.Line(Space.Band, h, Space.Band, -h, 0.018f, _pale.With(0.55f), _deep.With(0.5f));
                }

                // The gauze of each wrap over the face, wound from the end inward.
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int k = 0; k < _level; k++) Gauze(m, side, k);
                }

                if (!HasGrade) return;
                // The grade's divider: a short plain stroke.
                float tall = compact ? 0.26f : 0.22f;
                m.Line(Space.Grade, tall, Space.Grade, -tall, compact ? 0.03f : 0.016f, _pale.With(0.7f), _pink.With(0.45f));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path line = m.NewPath();
                PlateOutline(line, 0f, Corner.Round, 0f);
                m.Stroke(line, true, compact ? 0.05f : 0.03f, new VectorMesh.Rise(_deep, _pale, -h, h));

                if (_level >= 3)
                {
                    // A fine outer line along each long side, between the two taped ends.
                    float reach = w - Inward(_level - 1) - WrapWidth - Lean * h - 0.06f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float y = side * (h + (compact ? 0.085f : 0.07f));
                        m.Line(-reach, y, reach, y, compact ? 0.026f : 0.014f, _pink.With(0.8f));
                    }
                }

                // The folds of each wrap over the border and round the end, on top of the frame line.
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int k = 0; k < _level; k++) Folds(m, side, k);
                    if (_level < 3) continue;
                    // A clip past each end, holding the tape.
                    float clip = w + Over + (compact ? 0.1f : 0.075f);
                    m.Diamond(side * clip, 0f, compact ? 0.065f : 0.05f, _pink, _light);
                }
            }

            /// <summary>
            /// Wrap <paramref name="k"/> at one end (<paramref name="side"/> -1 left, 1 right), counted from the end
            /// inward, from just past the top border to just past the bottom one.
            /// </summary>
            private void Wrap(Path path, int side, int k)
            {
                path.Clear();
                float y = Space.HalfHeight + Over;
                float outer = Inward(k);
                AddAt(path, side, outer - Lean * y, y);
                AddAt(path, side, outer + WrapWidth - Lean * y, y);
                AddAt(path, side, outer + WrapWidth + Lean * y, -y);
                AddAt(path, side, outer + Lean * y, -y);
            }

            /// <summary>Adds a point <paramref name="inward"/> in from the end on <paramref name="side"/>.</summary>
            private void AddAt(Path path, int side, float inward, float y) => path.Add(side * (Space.HalfWidth - inward), y);

            /// <summary>
            /// The wrap over the face: a gauze that is clear near the borders and all but gone over the quiet middle,
            /// with both its edges drawn there.
            /// </summary>
            private void Gauze(VectorMesh m, int side, int k)
            {
                float h = Space.HalfHeight;
                float q = Quiet;
                Wrap(_wrap, side, k);
                Clip(_wrap, _cutA, side, 0f, Space.HalfWidth);
                Slice(m, q, h, new VectorMesh.Rise(_pink.With(GAUZE_MIDDLE), _pink.With(GAUZE_EDGE), q, h));
                Slice(m, -q, q, new VectorMesh.Solid(_pink.With(GAUZE_MIDDLE)));
                Slice(m, -h, -q, new VectorMesh.Rise(_pink.With(GAUZE_EDGE), _pink.With(GAUZE_MIDDLE), -h, -q));
                for (int e = 0; e <= 1; e++)
                {
                    float edge = Inward(k) + e * WrapWidth;
                    Edge(m, side, edge, q, h);
                    Edge(m, side, edge, -h, -q);
                }
            }

            /// <summary>Fills the part of the cut wrap between <paramref name="low"/> and <paramref name="high"/>.</summary>
            private void Slice<T>(VectorMesh m, float low, float high, in T shade) where T : struct, VectorMesh.IShade
            {
                Clip(_cutA, _cutB, 0f, 1f, high);
                Clip(_cutB, _part, 0f, -1f, -low);
                FillPart(m, _part, shade);
            }

            /// <summary>
            /// One edge of a wrap between two heights, bright at the border and fading toward the middle; only where it
            /// is on the face, not past the end.
            /// </summary>
            private void Edge(VectorMesh m, int side, float edge, float low, float high)
            {
                float h = Space.HalfHeight;
                // The edge reaches the end at this height; above it the wrap has gone round the end.
                float reach = edge / Lean;
                if (low >= reach) return;
                if (high > reach) high = reach;
                float outer = Math.Abs(low) > Math.Abs(high) ? low : high;
                float inner = outer == low ? high : low;
                Ink bright = _pale.With(EDGE_LINE * Math.Abs(outer) / h);
                Ink faint = _pale.With(EDGE_LINE * 0.1f);
                float width = Space.Compact ? 0.024f : 0.012f;
                float w = Space.HalfWidth;
                m.Line(side * (w - edge + Lean * outer), outer, side * (w - edge + Lean * inner), inner, width, bright, faint);
            }

            /// <summary>
            /// The solid parts of a wrap: where it folds over the top and bottom borders, and, for the outer wraps,
            /// where it goes round the end. Its top fold is lit at the crest from II, white at III.
            /// </summary>
            private void Folds(VectorMesh m, int side, int k)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float inner = h - Fold;
                Wrap(_wrap, side, k);
                Clip(_wrap, _cutA, side, 0f, w + EndOver);

                Clip(_cutA, _part, 0f, -1f, -inner);
                FillPart(m, _part, new VectorMesh.Rise(_pink, _pale, inner, h + Over));
                Clip(_cutA, _part, 0f, 1f, -inner);
                FillPart(m, _part, new VectorMesh.Rise(_deep, _pink, -h - Over, -inner));

                Clip(_cutA, _cutB, -side, 0f, -(w - Fold));
                Clip(_cutB, _part, 0f, 1f, inner);
                Clip(_part, _cutB, 0f, -1f, inner);
                FillPart(m, _cutB, new VectorMesh.Rise(_deep, _pale, -inner, inner));

                if (_level < 2) return;
                // The crest of the top fold, where the tape turns over the border.
                float crest = h + Over * 0.2f;
                float near = Math.Max(Inward(k) - Lean * crest, -EndOver);
                float far = Inward(k) + WrapWidth - Lean * crest;
                if (far - near < 0.02f) return;
                m.Line(side * (w - near), crest, side * (w - far), crest, Space.Compact ? 0.022f : 0.012f, _light.With(0.9f));
            }

            /// <summary>Keeps the part of a convex <paramref name="from"/> where nx·x + ny·y ≤ c.</summary>
            private static void Clip(Path from, Path to, float nx, float ny, float c)
            {
                to.Clear();
                int count = from.Count;
                for (int i = 0; i < count; i++)
                {
                    Point a = from[i];
                    Point b = from[(i + 1) % count];
                    float da = nx * a.X + ny * a.Y - c;
                    float db = nx * b.X + ny * b.Y - c;
                    if (da <= 0f) to.Add(a.X, a.Y);
                    if (da <= 0f == db <= 0f) continue;
                    float t = da / (da - db);
                    to.Add(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                }
            }

            /// <summary>Fills a convex part around its own middle, if anything is left of it.</summary>
            private static void FillPart<T>(VectorMesh m, Path part, in T shade) where T : struct, VectorMesh.IShade
            {
                int count = part.Count;
                if (count < 3) return;
                float x = 0f;
                float y = 0f;
                for (int i = 0; i < count; i++)
                {
                    x += part[i].X;
                    y += part[i].Y;
                }

                m.Fill(part, new Point(x / count, y / count), shade);
            }
        }
    }
}
