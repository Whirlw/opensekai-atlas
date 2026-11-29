using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>完美无缺 (AP): pearls set in the frame, I to V.</summary>
        private static SpecialPlateArt Flawless(in MedalStep step) => new FlawlessArt(step.Level);

        /// <summary>
        /// 完美无缺: not one flaw, like a perfect pearl. The frame swells into a round seat at the plate's
        /// right end with a pearl set in it, and the string of pearls grows along the frame level by level.
        /// Every level uses the same pink at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one frame line and one pearl, both in one mid-tone of the pink, the face lifted and evenly lit.
        /// II sets a second pearl in a seat at the left end and gives the pearls a deeper rim and a paler crown.
        /// III strings a seed pearl at each corner, so each end holds three.
        /// IV strings one more seed pearl along each long side past the corners, five to an end.
        /// V has the full ramp and the white glints, a fine inner line along each long side between the strings
        /// and a stone at the middle of each long side as a clasp; as the rare level a sheen crosses the left
        /// end's pearls and then the right end's every four seconds.
        /// </summary>
        private sealed class FlawlessArt : SpecialPlateArt
        {
            private const int MAX_PEARLS = 12;
            private const float SHEEN_PERIOD = 4f;

            // Where in each period the sheen crosses the left end's pearls, starts on the right end's and is done.
            private const float SHEEN_LEFT = 0.35f;
            private const float SHEEN_RIGHT = 0.4f;
            private const float SHEEN_END = 0.75f;

            // The pink series: the pink is the middle of its ramp, the rose its deep end, the pale and the white its lights.
            private static readonly Ink _seriesPink = Ink.Of(255, 150, 210);
            private static readonly Ink _seriesRose = Ink.Of(210, 70, 149);
            private static readonly Ink _seriesPale = Ink.Of(255, 208, 235);
            private static readonly Ink _seriesLight = Ink.Of(255, 246, 251);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(255, 240, 248);
            private static readonly Ink _textBottom = Ink.Of(255, 196, 229);

            private readonly int _level;
            private readonly Ink _pink;
            private readonly Ink _rose;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at V.</summary>
            private readonly Ink _light;

            private readonly Ink _deep;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;

            // The pearls on the frame, set in Arrange: the two set pearls first, then the seed pearls.
            private readonly float[] _pearlX = new float[MAX_PEARLS];
            private readonly float[] _pearlY = new float[MAX_PEARLS];
            private readonly float[] _pearlR = new float[MAX_PEARLS];
            private int _pearls;

            public FlawlessArt(int level)
            {
                _level = Math.Max(1, Math.Min(5, level));
                // How far the pink's range is spread: flat at I, the full ramp at V.
                float tone = (_level - 1) / 4f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _pink = _seriesPink;
                _rose = Ink.Lerp(_seriesPink, _seriesRose, tone);
                _pale = Ink.Lerp(_seriesPink, _seriesPale, tone);
                _light = Ink.Lerp(_seriesPink, _seriesLight, glint);
                // The darks are lifted below V at the same hue and saturation: the face lighter and flatter.
                _deep = Ink.Lerp(Ink.Of(120, 44, 88), Ink.Of(72, 20, 50), tone);
                _groundTop = Ink.Lerp(Ink.Of(108, 40, 78), Ink.Of(70, 24, 50), tone);
                _groundBottom = Ink.Lerp(Ink.Of(70, 26, 51), Ink.Of(26, 8, 18), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            private float LineWidth => Space.Compact ? 0.056f : 0.034f;

            /// <summary>The radius of the round seat a pearl is set in, centered on the plate's end.</summary>
            private float SeatRadius => Space.Compact ? 0.17f : 0.15f;

            private float PearlRadius => SeatRadius - (Space.Compact ? 0.05f : 0.038f);

            private float SeedRadius => Space.Compact ? 0.062f : 0.046f;

            /// <summary>How far past the plate's end a seat's center stands, so the pearl clears the grade.</summary>
            private float SeatShift => Space.Compact ? 0.04f : 0.06f;

            /// <summary>The dark seat under every pearl, keeping it off the line it sits on.</summary>
            private float Rim => Space.Compact ? 0.022f : 0.014f;

            /// <summary>The plate with a round seat swelling out of its right end, and from II out of its left end.</summary>
            protected override void Outline(Path path, float grow)
            {
                float w = Space.HalfWidth + grow;
                float x = Space.HalfWidth + SeatShift;
                float h = Space.HalfHeight + grow;
                float r = Math.Max(0.004f, Space.Radius + grow);
                float seat = SeatRadius + grow;
                // Where a seat meets the plate's end, as an angle from the seat's center.
                float meet = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, (w - x) / seat)));
                bool left = _level >= 2;
                if (left) path.Arc(-x, 0f, seat, seat, PI, PI - meet, 5);
                else path.Add(-w, 0f);
                path.Arc(-w + r, h - r, r, r, PI, PI * 0.5f, 4);
                path.Arc(w - r, h - r, r, r, PI * 0.5f, 0f, 4);
                path.Arc(x, 0f, seat, seat, meet, -meet, 10);
                path.Arc(w - r, -h + r, r, r, 0f, -PI * 0.5f, 4);
                path.Arc(-w + r, -h + r, r, r, -PI * 0.5f, -PI, 4);
                if (!left) return;
                for (int i = 0; i < 5; i++)
                {
                    float a = PI + meet * (1f - i / 5f);
                    path.Add(-x + seat * (float)Math.Cos(a), seat * (float)Math.Sin(a));
                }
            }

            protected override void Arrange()
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float r = Space.Radius;
                _pearls = 0;
                AddPearl(w + SeatShift, 0f, PearlRadius);
                if (_level >= 2) AddPearl(-w - SeatShift, 0f, PearlRadius);
                if (_level < 3) return;
                // A seed pearl on each corner's curve, then from IV one more along each long side.
                float cornerX = w - r + r * 0.7071f;
                float cornerY = h - r + r * 0.7071f;
                float seed = SeedRadius;
                float along = cornerX - Math.Max(0.17f, 2f * (seed + Rim) + 0.06f);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int end = -1; end <= 1; end += 2)
                    {
                        AddPearl(end * cornerX, side * cornerY, seed);
                        if (_level >= 4) AddPearl(end * along, side * h, seed);
                    }
                }
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                Outline(face, 0f);
                m.Fill(face, new Point(0f, 0f), new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact) return;
                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Round, 0f);
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_rose.With(0.14f), _pink.With(0.3f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.018f, _pale.With(0.6f), _rose.With(0.5f));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                var line = new VectorMesh.Rise(_rose, _pale, -h, h);
                m.Stroke(OutlinePath, true, LineWidth, line);
                if (_level >= 5)
                {
                    // A fine inner line along each long side, between the strings.
                    float reach = w - (compact ? 0.42f : 0.5f);
                    float start = compact ? -reach : Math.Max(-reach, Space.Band + 0.08f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float y = side * (h - (compact ? 0.075f : 0.06f));
                        m.Line(start, y, reach, y, compact ? 0.026f : 0.012f, _pale.With(0.7f));
                    }
                }

                // Each set pearl's seat closes into a ring on the face; its outer side is the frame line itself.
                for (int i = 0; i < Math.Min(_pearls, 2); i++) Seat(m, _pearlX[i], line);
                for (int i = 0; i < _pearls; i++) Pearl(m, _pearlX[i], _pearlY[i], _pearlR[i], Rim, i >= 2);
                if (_level >= 5)
                {
                    // A stone at the middle of each long side, as a string's clasp.
                    for (int side = -1; side <= 1; side += 2) m.Diamond(0f, side * h, compact ? 0.075f : 0.056f, _pink, _light);
                }
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                // The sheen: light crossing the pearls left to right, first the left end's, then the right end's,
                // sliding a glint over each pearl it passes; the plain middle between them is skipped.
                double turns = time / SHEEN_PERIOD;
                float phase = (float)(turns - Math.Floor(turns));
                float inner = Space.HalfWidth - (Space.Compact ? 0.45f : 0.7f);
                float outer = Space.HalfWidth + SeatShift + SeatRadius + 0.3f;
                float sheen;
                if (phase < SHEEN_LEFT) sheen = VectorMesh.Mix(-outer, -inner, phase / SHEEN_LEFT);
                else if (phase >= SHEEN_RIGHT && phase < SHEEN_END) sheen = VectorMesh.Mix(inner, outer, (phase - SHEEN_RIGHT) / (SHEEN_END - SHEEN_RIGHT));
                else return;
                float spread = Space.Compact ? 0.22f : 0.26f;
                for (int i = 0; i < _pearls; i++)
                {
                    float off = (sheen - _pearlX[i]) / spread;
                    float lit = (float)Math.Exp(-off * off);
                    if (lit < 0.03f) continue;
                    float r = _pearlR[i];
                    float slide = Math.Max(-1f, Math.Min(1f, off));
                    float x = _pearlX[i];
                    float y = _pearlY[i];
                    m.Dot(x, y, r * 0.96f, _light.With(0.5f * lit));
                    m.Ellipse(x + slide * r * 0.4f, y + r * 0.3f, r * 0.5f, r * 0.28f, -slide * 0.45f, _light.With(lit));
                }
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: a pearl in its seat, a strand of seed pearls curving under it, two more for each level.
                float y = 0.08f;
                var seat = new Path();
                seat.Arc(0f, y, 0.3f, 0.3f, 0f, TAU, 28);
                m.Stroke(seat, true, 0.05f, new VectorMesh.Rise(_rose, _pale, y - 0.3f, y + 0.3f));
                Pearl(m, 0f, y, 0.22f, 0.03f, false);
                int seeds = 2 * (_level - 1);
                for (int i = 0; i < seeds; i++)
                {
                    float a = -PI * 0.5f + (i - (seeds - 1) * 0.5f) * 0.36f;
                    Pearl(m, 0.41f * (float)Math.Cos(a), y + 0.41f * (float)Math.Sin(a), 0.06f, 0.016f, true);
                }
            }

            private void AddPearl(float x, float y, float r)
            {
                if (_pearls >= MAX_PEARLS) return;
                _pearlX[_pearls] = x;
                _pearlY[_pearls] = y;
                _pearlR[_pearls] = r;
                _pearls++;
            }

            /// <summary>The inner side of the round seat a pearl is set in at one end of the plate.</summary>
            private void Seat(VectorMesh m, float x, in VectorMesh.Rise line)
            {
                Path ring = m.NewPath();
                float r = SeatRadius;
                float meet = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, -SeatShift / r)));
                if (x > 0f) ring.Arc(x, 0f, r, r, meet, TAU - meet, 10);
                else ring.Arc(x, 0f, r, r, meet - PI, PI - meet, 10);
                m.Stroke(ring, false, LineWidth, line);
            }

            /// <summary>
            /// One pearl on a dark seat: a flat disc of the pink at I; from II a deeper lower rim and a paler crown
            /// lit from the upper left, and a glint that turns white toward V. A small seed pearl skips the middle tone.
            /// </summary>
            private void Pearl(VectorMesh m, float x, float y, float r, float rim, bool seed)
            {
                m.Dot(x, y, r + rim, _deep);
                if (_level == 1)
                {
                    m.Dot(x, y, r, _pink);
                    return;
                }

                m.Dot(x, y, r, _rose);
                if (!seed) m.Dot(x - 0.1f * r, y + 0.1f * r, r * 0.84f, _pink);
                m.Dot(x - 0.2f * r, y + 0.22f * r, r * (seed ? 0.66f : 0.56f), seed ? Ink.Lerp(_pink, _pale, 0.5f) : _pale);
                m.Dot(x - 0.3f * r, y + 0.36f * r, r * 0.24f, _light);
            }
        }
    }
}
