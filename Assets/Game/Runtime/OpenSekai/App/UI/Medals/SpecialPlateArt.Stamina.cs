using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>耐力惊人 (DENSE): a rain of notes past the text, denser at each level, I to IV.</summary>
        private static SpecialPlateArt Stamina(in MedalStep step) => new StaminaArt(step.Level);

        /// <summary>
        /// 耐力惊人: a chart so dense its notes come down like rain. The plate is a hot pink face with cut
        /// corners; past the text, short upright notes fall in staggered lanes just before the grade's divider,
        /// more lanes at each level. On the small plates the rain itself divides off the grade, two lanes at I
        /// and one more at each level.
        /// Every level uses the same hot pink at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one frame line and four lanes of notes, all in one mid-tone of the pink, on a lifted face.
        /// II adds a stone at each end, six lanes, and lets the notes trail off above their heads.
        /// III adds a fine inner line, eight lanes and pale heads on the notes.
        /// IV has the full ramp and the white highlights: ten lanes with lit heads, a glint along the top
        /// of the frame and white-hearted stones.
        /// None of them moves.
        /// </summary>
        private sealed class StaminaArt : SpecialPlateArt
        {
            private const float CUT = 0.07f;
            private const int DROPS = 2;
            private const float LEAST_GAP = 0.09f;
            private const float COMPACT_GAP = 0.075f;

            // The pink series: the hot pink is the middle of its ramp, the rose its deep end, the pale and the white its lights.
            private static readonly Ink _seriesPink = Ink.Of(255, 132, 167);
            private static readonly Ink _seriesRose = Ink.Of(255, 114, 145);
            private static readonly Ink _seriesPale = Ink.Of(255, 188, 210);
            private static readonly Ink _seriesLight = Ink.Of(255, 242, 247);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(255, 240, 246);
            private static readonly Ink _textBottom = Ink.Of(255, 180, 206);

            private readonly int _level;
            private readonly float _tone;
            private readonly Ink _pink;
            private readonly Ink _rose;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at IV.</summary>
            private readonly Ink _light;

            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private float _rainLeft;
            private float _rainRight;
            private int _lanes;

            public StaminaArt(int level)
            {
                _level = Math.Max(1, Math.Min(4, level));
                // How far the pink's range is spread: flat at I, the full ramp at IV.
                _tone = (_level - 1) / 3f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = _tone * _tone * _tone;
                _pink = _seriesPink;
                _rose = Ink.Lerp(_seriesPink, _seriesRose, _tone);
                _pale = Ink.Lerp(_seriesPink, _seriesPale, _tone);
                _light = Ink.Lerp(_seriesPink, _seriesLight, glint);
                // The darks are lifted below IV at the same hue and saturation: the face lighter and flatter.
                _groundTop = Ink.Lerp(Ink.Of(181, 45, 90), Ink.Of(157, 42, 81), _tone);
                _groundBottom = Ink.Lerp(Ink.Of(129, 35, 65), Ink.Of(86, 37, 55), _tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            private float LineWidth => Space.Compact ? 0.06f : 0.04f;

            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Cut, CUT);

            protected override void Arrange()
            {
                _lanes = 0;
                if (Space.Compact)
                {
                    // On the small plates there is no room past the text: the rain itself divides off the grade,
                    // a narrow cluster of lanes around the divider, one more lane at each level.
                    if (!HasGrade) return;
                    _lanes = _level + 1;
                    float half = 0.5f * _lanes * COMPACT_GAP;
                    _rainLeft = Space.Grade - half;
                    _rainRight = Space.Grade + half;
                    return;
                }

                // The rain comes down just before the grade's divider, clear of the text: a little wider at each level.
                _rainRight = (HasGrade ? Space.Grade : Space.HalfWidth) - 0.14f;
                _rainLeft = Math.Max(Space.TextEnd + 0.22f, _rainRight - 0.9f - 0.2f * _level);
                float room = _rainRight - _rainLeft;
                _lanes = Math.Max(0, Math.Min(2 * _level + 2, (int)(room / LEAST_GAP)));
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                PlateOutline(face, 0f, Corner.Cut, CUT);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (!Space.Compact)
                {
                    Path band = m.NewPath();
                    LeftPart(band, Space.Band, Corner.Cut, CUT);
                    m.Fill(band, new VectorMesh.Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_rose.With(0.18f), _pink.With(0.32f), -h, h));
                    m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(0.6f), _rose.With(0.6f));
                }

                Rain(m);
                if (HasGrade && !Space.Compact) Divider(m, Space.Grade);
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                // The frame line: one flat pink at I, the ramp from the rose below to the pale above as it rises.
                m.Stroke(OutlinePath, true, LineWidth, new VectorMesh.Rise(_rose, _pale, -h, h));
                if (_level >= 3)
                {
                    // A fine inner line from III.
                    float inset = compact ? 0.07f : 0.05f;
                    Path inner = m.NewPath();
                    PlateOutline(inner, -inset, Corner.Cut, CUT * 0.6f);
                    m.Stroke(inner, true, compact ? 0.02f : 0.012f, _pink.With(0.6f));
                }

                if (_level >= 4)
                {
                    // A white glint along the top of the frame.
                    float y = h - 0.004f;
                    float x0 = -w * 0.7f;
                    float x1 = -w * 0.1f;
                    float mid = (x0 + x1) * 0.5f;
                    m.Line(x0, y, mid, y, LineWidth * 0.4f, _light.With(0f), _light);
                    m.Line(mid, y, x1, y, LineWidth * 0.4f, _light, _light.With(0f));
                }

                if (_level < 2) return;
                // A stone at each end from II, white-hearted at IV.
                float size = compact ? 0.07f : 0.06f;
                for (int side = -1; side <= 1; side += 2)
                {
                    m.Diamond(side * w, 0f, size, _pink, _level >= 4 ? _light : default);
                }
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: notes coming down three lanes onto a judgment line, one more note at each level.
                m.Line(-0.4f, -0.36f, 0.4f, -0.36f, 0.05f, _pale);
                Ink tail = Ink.Lerp(_pink, _rose.With(0.3f), _tone);
                Ink head = _level >= 4 ? _light : _pale;
                int notes = _level + 2;
                for (int i = 0; i < notes; i++)
                {
                    float x = (i % 3 - 1) * 0.26f;
                    float top = 0.44f - (i / 3) * 0.34f - (i % 3 == 1 ? 0.14f : 0f);
                    m.Line(x, top, x, top - 0.26f, 0.08f, tail, head);
                }
            }

            /// <summary>A number between 0 and 1 from <paramref name="value"/>'s fractional part.</summary>
            private static float Fraction(float value) => value - (float)Math.Floor(value);

            /// <summary>
            /// The rain of notes: staggered lanes of short upright notes, each trailing off above its head from II,
            /// with a pale head from III and a white one at IV.
            /// </summary>
            private void Rain(VectorMesh m)
            {
                if (_lanes <= 0) return;
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                float length = compact ? 0.2f : 0.15f;
                float width = compact ? 0.036f : 0.026f;
                float pad = compact ? 0.05f : 0.07f;
                float span = 2f * (h - pad) - length;
                float gap = (_rainRight - _rainLeft) / _lanes;
                Ink tail = Ink.Lerp(_pink, _rose.With(0.15f), _tone);
                Ink head = _level >= 4 ? _light : _pale;
                for (int i = 0; i < _lanes; i++)
                {
                    float x = _rainLeft + gap * (i + 0.5f);
                    float phase = Fraction(i * 0.618f + 0.2f);
                    for (int j = 0; j < DROPS; j++)
                    {
                        float y = -h + pad + Fraction(phase + (float)j / DROPS) * span;
                        m.Line(x, y + length, x, y, width, tail, head);
                    }
                }
            }

            /// <summary>The grade's divider: an upright line the rain comes down beside.</summary>
            private void Divider(VectorMesh m, float x)
            {
                float half = Space.HalfHeight - (Space.Compact ? 0.08f : 0.1f);
                m.Line(x, half, x, -half, Space.Compact ? 0.03f : 0.02f, _pale, _rose);
            }
        }
    }
}
