using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>牵丝 (HOLD): a jade scroll strung between two notes, I to III.</summary>
        private static SpecialPlateArt Silk(in MedalStep step) => new SilkArt(step.Level);

        /// <summary>
        /// 牵丝: a hold drawn out like silk. The plate is a scroll of silk strung between two upright notes
        /// that stand past its long sides as rollers, a strand runs along each long side from one roller to
        /// the other, and past the text a hold ribbon sways from its start note to its end note, which
        /// divides off the grade, with one lit mid-point on it for each level.
        /// Every level uses the same jade at the same hue and saturation; only the light and dark range widens.
        /// I is flat: its lines all in one mid-tone of the jade, its face lifted a little and evenly lit:
        /// plain rollers, one strand, a short plain hold.
        /// II spreads the jade toward its deep and pale ends and caps each roller with a scroll's knobs; its
        /// rollers get a pale core and its strands a sheen. III has the full ramp and the white highlights:
        /// a fine outer strand along each side, a stone past each roller and a stone on each roller.
        /// None of them moves.
        /// </summary>
        private sealed class SilkArt : SpecialPlateArt
        {
            // The jade series: the mint is the middle of its ramp, the jade its deep end, the pale and the white its lights.
            private static readonly Ink _seriesMint = Ink.Of(130, 226, 160);
            private static readonly Ink _seriesJade = Ink.Of(58, 166, 114);
            private static readonly Ink _seriesPale = Ink.Of(198, 246, 214);
            private static readonly Ink _seriesLight = Ink.Of(244, 255, 248);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(238, 255, 244);
            private static readonly Ink _textBottom = Ink.Of(166, 236, 190);

            private readonly int _level;
            private readonly float _sway;
            private readonly Ink _mint;
            private readonly Ink _jade;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at III.</summary>
            private readonly Ink _light;

            private readonly Ink _deep;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Path _hold = new Path();
            private float _holdLeft;
            private float _holdRight;

            public SilkArt(int level)
            {
                _level = Math.Max(1, Math.Min(3, level));
                // How far the jade's range is spread: flat at I, partway at II, the full ramp at III.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.55f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _sway = 0.06f + 0.02f * _level;
                // The lines start as one flat mint and spread toward the deep jade and the pale.
                _mint = _seriesMint;
                _jade = Ink.Lerp(_seriesMint, _seriesJade, tone);
                _pale = Ink.Lerp(_seriesMint, _seriesPale, tone);
                _light = Ink.Lerp(_seriesMint, _seriesLight, glint);
                // The darks are lifted below III at the same hue and saturation: the face a little lighter and flatter.
                _deep = Ink.Lerp(Ink.Of(22, 90, 70), Ink.Of(16, 64, 50), tone);
                _groundTop = Ink.Lerp(Ink.Of(38, 118, 99), Ink.Of(28, 94, 79), tone);
                _groundBottom = Ink.Lerp(Ink.Of(25, 84, 81), Ink.Of(11, 49, 48), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>The middle of each roller, out from the plate's center.</summary>
            private float NoteX => Space.HalfWidth + (Space.Compact ? 0f : 0.012f);

            private float NoteHalf => Space.Compact ? 0.08f : 0.058f;

            /// <summary>How high a roller's body stands over the plate's middle.</summary>
            private float NoteTop => Space.HalfHeight + (Space.Compact ? 0.08f : 0.1f);

            /// <summary>How high a roller reaches with its knob, from II on.</summary>
            private float NoteTip => NoteTop + (_level >= 2 ? (Space.Compact ? 0.06f : 0.04f) : 0f);

            /// <summary>The two rollers and the strands between them, the rollers' ends round.</summary>
            protected override void Outline(Path path, float grow)
            {
                float h = Space.HalfHeight + grow;
                float x = NoteX;
                float r = NoteHalf + grow;
                float cap = NoteTop - NoteHalf;
                path.Add(-x - r, 0f);
                path.Arc(-x, cap, r, r, PI, 0f, 8);
                path.Add(-x + r, h);
                path.Add(x - r, h);
                path.Arc(x, cap, r, r, PI, 0f, 8);
                path.Arc(x, -cap, r, r, 0f, -PI, 8);
                path.Add(x - r, -h);
                path.Add(-x + r, -h);
                path.Arc(-x, -cap, r, r, 0f, -PI, 8);
            }

            protected override void Arrange()
            {
                _hold.Clear();
                if (Space.Compact || !HasGrade) return;
                // The hold ends on the grade's divider and starts clear of the text: short at I, longer at each level.
                _holdRight = Space.Grade;
                _holdLeft = Math.Max(Space.TextEnd + 0.26f, _holdRight - 0.6f - 0.5f * _level);
                if (_holdRight - _holdLeft < 0.7f) return;
                int steps = 6 + 6 * _level;
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    _hold.Add(VectorMesh.Mix(_holdLeft, _holdRight, t), HoldY(t));
                }
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                PlateOutline(face, 0f, Corner.Cut, 0.05f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                // The sheen of silk: none on I's faded cloth, one soft slant of light at II, two at III, kept to the face.
                float left = Space.Compact ? -w : Space.Band;
                for (int i = 0; i < _level - 1; i++)
                {
                    float x = VectorMesh.Mix(left, w, _level == 2 ? 0.6f : i == 0 ? 0.34f : 0.72f);
                    Path middle = m.NewPath();
                    middle.Add(x + 0.22f, h);
                    middle.Add(x - 0.22f, -h);
                    for (int edge = -1; edge <= 1; edge += 2)
                    {
                        Path rim = m.NewPath();
                        rim.Add(x + 0.22f + edge * 0.27f, h);
                        rim.Add(x - 0.22f + edge * 0.27f, -h);
                        m.Strip(middle, rim, _pale.With(0.06f), _pale.With(0f));
                    }
                }

                if (Space.Compact)
                {
                    if (HasGrade) EndNote(m, Space.Grade);
                    return;
                }

                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Cut, 0.05f);
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_jade.With(0.16f), _mint.With(0.34f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(_level >= 3 ? 0.75f : 0.5f), _jade.With(0.6f));
                if (_hold.Count > 0) Hold(m);
                if (HasGrade) EndNote(m, Space.Grade);
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                float x = NoteX;
                for (int side = -1; side <= 1; side += 2)
                {
                    // The strand along each long side, into the rollers; a sheen along it from II, a fine outer strand at III.
                    float y = side * (h - (compact ? 0.02f : 0.016f));
                    m.Line(-x, y, x, y, compact ? 0.062f : 0.042f, _mint);
                    if (_level >= 2)
                    {
                        float sheen = y + (compact ? 0.012f : 0.008f);
                        m.Line(-x, sheen, x, sheen, compact ? 0.016f : 0.01f, _pale.With(_level >= 3 ? 0.8f : 0.4f));
                    }

                    if (_level >= 3)
                    {
                        float outer = side * (h + (compact ? 0.07f : 0.052f));
                        m.Line(-x, outer, x, outer, compact ? 0.028f : 0.014f, _mint.With(0.75f));
                    }
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    Roller(m, side * x);
                    if (_level < 3) continue;
                    // A stone out past each roller.
                    float stone = x + NoteHalf + (compact ? 0.1f : 0.08f);
                    m.Diamond(side * stone, 0f, compact ? 0.065f : 0.05f, _mint, _light);
                }
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: a hold from its start note to its end note, a mid-point on it for each level.
                var left = new Path();
                var right = new Path();
                for (int i = 0; i <= 18; i++)
                {
                    float t = i / 18f;
                    float y = VectorMesh.Mix(0.38f, -0.32f, t);
                    float x = 0.2f * (float)Math.Cos(t * PI);
                    float half = VectorMesh.Mix(0.11f, 0.15f, t);
                    left.Add(x - half, y);
                    right.Add(x + half, y);
                }

                m.Strip(left, right, _mint.With(0.5f), _jade.With(0.45f));
                m.Stroke(right, false, 0.03f, _pale.With(0.75f));
                m.Box(0.2f, 0.39f, 0.2f, 0.06f, 0.06f, _pale);
                m.Box(-0.2f, -0.35f, 0.25f, 0.08f, 0.08f, _mint);
                for (int i = 0; i < _level; i++)
                {
                    float t = (i + 1f) / (_level + 1f);
                    float y = VectorMesh.Mix(0.38f, -0.32f, t);
                    m.Diamond(0.2f * (float)Math.Cos(t * PI), y, 0.068f, _light, default);
                }
            }

            /// <summary>Where the hold is, <paramref name="t"/> 0 at its start note and 1 at its end.</summary>
            private float HoldY(float t) => -_sway * (float)Math.Cos(t * PI);

            private static float HoldHalf(float t) => VectorMesh.Mix(0.1f, 0.072f, t);

            /// <summary>
            /// The hold on the face: a ribbon with its upper edge, its start note and a mid-point for each level;
            /// from II its lower edge and a core in the start note, at III a pale line along it and a soft glow under it.
            /// </summary>
            private void Hold(VectorMesh m)
            {
                var top = new Path();
                var bottom = new Path();
                for (int i = 0; i < _hold.Count; i++)
                {
                    float t = (float)i / (_hold.Count - 1);
                    top.Add(_hold[i].X, _hold[i].Y + HoldHalf(t));
                    bottom.Add(_hold[i].X, _hold[i].Y - HoldHalf(t));
                }

                if (_level >= 3) m.Glow((_holdLeft + _holdRight) * 0.5f, 0f, (_holdRight - _holdLeft) * 0.6f, 0.4f, _mint.With(0.12f));
                m.Strip(top, bottom, _pale.With(0.3f), _jade.With(0.24f));
                m.Stroke(top, false, 0.014f, new VectorMesh.Across(_pale.With(0.35f), _pale.With(0.9f), _holdLeft, _holdRight));
                if (_level >= 2) m.Stroke(bottom, false, 0.01f, new VectorMesh.Across(_mint.With(0.25f), _mint.With(0.7f), _holdLeft, _holdRight));
                if (_level >= 3) m.Stroke(_hold, false, 0.008f, _light.With(0.35f));

                // The start note, upright as the hold runs across.
                float y0 = HoldY(0f);
                Bar(m, _holdLeft, y0, 0.036f, 0.16f, new VectorMesh.Solid(_deep));
                Bar(m, _holdLeft, y0, 0.026f, 0.15f, new VectorMesh.Rise(_jade, _pale, y0 - 0.15f, y0 + 0.15f));
                if (_level >= 2) m.Line(_holdLeft, y0 + 0.11f, _holdLeft, y0 - 0.11f, 0.01f, _light.With(0.8f));

                // The lit mid-points: plain stones, white-hearted at III.
                for (int i = 0; i < _level; i++)
                {
                    float t = (i + 1f) / (_level + 1f);
                    m.Diamond(VectorMesh.Mix(_holdLeft, _holdRight, t), HoldY(t), 0.056f, _mint, _level >= 3 ? _light : default);
                }
            }

            /// <summary>The hold's end note, standing as the grade's divider; with a core from II.</summary>
            private void EndNote(VectorMesh m, float x)
            {
                float half = Space.Compact ? 0.3f : 0.26f;
                Bar(m, x, 0f, 0.034f, half + 0.01f, new VectorMesh.Solid(_deep));
                Bar(m, x, 0f, 0.024f, half, new VectorMesh.Rise(_jade, _pale, -half, half));
                if (_level >= 2) m.Line(x, half - 0.04f, x, -half + 0.04f, 0.008f, _light.With(0.75f));
            }

            /// <summary>
            /// One of the two rollers the silk is strung between: a plain upright note at I; from II with a pale core
            /// and a knob over each end, as a scroll roller's; at III with a stone in its middle.
            /// </summary>
            private void Roller(VectorMesh m, float x)
            {
                float half = NoteHalf;
                float top = NoteTop;
                float rim = Space.Compact ? 0.018f : 0.012f;
                Bar(m, x, 0f, half + rim, top + rim, new VectorMesh.Solid(_deep));
                Bar(m, x, 0f, half, top, new VectorMesh.Rise(_jade, _mint, -top, top));
                if (_level < 2) return;
                Bar(m, x, 0f, half * 0.42f, top - half * 0.7f, new VectorMesh.Solid(_pale.With(0.7f)));
                float capHalf = half * 1.6f;
                float capHeight = (NoteTip - top) * 0.5f + 0.016f;
                for (int end = -1; end <= 1; end += 2)
                {
                    float y = end * (NoteTip - capHeight);
                    Bar(m, x, y, capHalf + rim, capHeight + rim, new VectorMesh.Solid(_deep));
                    Bar(m, x, y, capHalf, capHeight, new VectorMesh.Solid(end > 0 ? _pale : _mint));
                }

                if (_level >= 3) m.Diamond(x, 0f, half * 1.2f, _light, _mint);
            }

            /// <summary>A bar with round ends, upright or lying as it is taller or wider; lighter than a box.</summary>
            private static void Bar<T>(VectorMesh m, float x, float y, float half, float tall, in T shade) where T : struct, VectorMesh.IShade
            {
                Path path = m.NewPath();
                if (half <= tall)
                {
                    path.Arc(x, y + tall - half, half, half, 0f, PI, 6);
                    path.Arc(x, y - tall + half, half, half, PI, TAU, 6);
                }
                else
                {
                    path.Arc(x + half - tall, y, tall, tall, -PI * 0.5f, PI * 0.5f, 6);
                    path.Arc(x - half + tall, y, tall, tall, PI * 0.5f, PI * 1.5f, 6);
                }

                m.Fill(path, new Point(x, y), shade);
            }
        }
    }
}
