using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>再来一曲 (SET): a coral passage between two repeat signs, I to IV.</summary>
        private static SpecialPlateArt AnotherSong(in MedalStep step) => new AnotherSongArt(step.Level);

        /// <summary>
        /// 再来一曲: one more song. The plate is a passage of music marked to be played again: a start repeat
        /// stands at its left end (on the band's edge where there is a band) and an end repeat divides off the
        /// grade, so the grade reads as the count of times through; on a plate without a grade it closes the right end.
        /// The band carries a segno, the sign to go back to.
        /// Every level uses the same coral at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one frame line and the two repeat signs, all in one mid coral, its face lifted and evenly lit.
        /// II spreads the coral toward its deep and pale ends, stands each repeat's thick bar out past the long sides
        /// and marks the bar before the end repeat with a measure-repeat sign.
        /// III hangs a first-ending bracket over the top edge into the end repeat, doubles the measure-repeat sign
        /// and puts a pale core in the thick bars.
        /// IV has the full ramp and the white highlights: a second-ending bracket over the grade and a white-hearted
        /// stone capping each thick bar.
        /// None of them moves.
        /// </summary>
        private sealed class AnotherSongArt : SpecialPlateArt
        {
            // The coral series: the coral is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesCoral = Ink.Of(254, 172, 155);
            private static readonly Ink _seriesDeep = Ink.Of(254, 145, 130);
            private static readonly Ink _seriesPale = Ink.Of(255, 210, 198);
            private static readonly Ink _seriesLight = Ink.Of(255, 247, 243);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(255, 243, 238);
            private static readonly Ink _textBottom = Ink.Of(255, 194, 178);

            private const float CUT = 0.04f;

            private readonly int _level;
            private readonly Ink _coral;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at IV.</summary>
            private readonly Ink _light;

            private readonly Ink _shadow;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private float _startX;
            private float _endX;
            private float _voltaLeft;
            private float _measureX;
            private bool _hasMeasure;

            public AnotherSongArt(int level)
            {
                _level = Math.Max(1, Math.Min(4, level));
                // How far the coral's range is spread: flat at I, the full ramp at IV.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.4f : _level == 3 ? 0.72f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _coral = _seriesCoral;
                _deep = Ink.Lerp(_seriesCoral, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesCoral, _seriesPale, tone);
                _light = Ink.Lerp(_seriesCoral, _seriesLight, glint);
                // The darks are lifted below IV at the same hue and saturation: the face lighter and flatter.
                _shadow = Ink.Lerp(Ink.Of(108, 40, 44), Ink.Of(50, 17, 22), tone);
                _groundTop = Ink.Lerp(Ink.Of(183, 66, 71), Ink.Of(154, 59, 62), tone);
                _groundBottom = Ink.Lerp(Ink.Of(117, 40, 56), Ink.Of(84, 35, 46), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>How far the thick bars stand out past the long sides from II, and where the brackets hang.</summary>
            private float Stand => Space.Compact ? 0.11f : 0.075f;

            private float FrameWidth => Space.Compact ? 0.05f : 0.03f;

            /// <summary>The plate with its corners cut.</summary>
            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Cut, CUT);

            protected override void Arrange()
            {
                float w = Space.HalfWidth;
                _startX = Space.Compact ? -w + 0.02f : Space.Band;
                _endX = HasGrade ? Space.Grade : w - 0.02f;
                // The first ending reaches back over the bar before the end repeat; on the small plates over nearly all of it.
                _voltaLeft = Space.Compact ? Math.Min(_startX + 0.4f, _endX - 0.4f) : Math.Max(_startX + 0.5f, _endX - 1.3f);
                // The measure-repeat sign sits in the middle of that bar, clear of the text.
                _measureX = _endX - 0.62f;
                _hasMeasure = !Space.Compact && _level >= 2 && _measureX - 0.32f > Space.TextEnd + 0.12f;
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                PlateOutline(face, 0f, Corner.Cut, CUT);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact) return;

                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Cut, CUT);
                m.Fill(band, new VectorMesh.Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.14f), _coral.With(0.3f), -h, h));
                if (_hasMeasure) MeasureRepeat(m, _measureX, _level >= 3 ? 2 : 1);
            }

            internal override void Frame(VectorMesh m)
            {
                float h = Space.HalfHeight;
                Path rim = m.NewPath();
                PlateOutline(rim, 0f, Corner.Cut, CUT);
                m.Stroke(rim, true, FrameWidth, new VectorMesh.Rise(_deep, _pale, -h, h));

                // The endings over the top edge: the first into the end repeat from III, the second on over the grade at IV.
                if (_level >= 3) Volta(m, _voltaLeft, _endX, true);
                if (_level >= 4 && HasGrade) Volta(m, _endX, Space.HalfWidth - (Space.Compact ? 0.08f : 0.1f), true);

                Repeat(m, _startX, 1);
                Repeat(m, _endX, -1);
                if (_level < 4) return;

                // A white-hearted stone capping each thick bar.
                float size = Space.Compact ? 0.13f : 0.066f;
                m.Diamond(_startX, h + Stand, size, _coral, _light);
                m.Diamond(_endX, h + Stand, size, _coral, _light);
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: a segno, the sign to go back to, its S crossed by a slash between two dots.
                m.Line(-0.27f, -0.42f, 0.27f, 0.42f, 0.07f, _deep, _pale);

                // The S as two bowls turning opposite ways, meeting once in the middle.
                var s = new Path();
                int steps = 14;
                for (int i = 0; i <= steps; i++)
                {
                    float a = VectorMesh.Mix(0.45f, PI * 1.5f, (float)i / steps);
                    s.Add(0.19f * (float)Math.Cos(a), 0.17f + 0.17f * (float)Math.Sin(a));
                }

                for (int i = 1; i <= steps; i++)
                {
                    float a = VectorMesh.Mix(PI * 0.5f, 0.45f - PI, (float)i / steps);
                    s.Add(0.19f * (float)Math.Cos(a), -0.17f + 0.17f * (float)Math.Sin(a));
                }

                m.Stroke(s, false, 0.1f, new VectorMesh.Rise(_deep, _pale, -0.36f, 0.36f));
                m.Dot(-0.31f, -0.09f, 0.065f, _coral);
                m.Dot(0.31f, 0.09f, 0.065f, _level >= 4 ? _light : _pale);
            }

            /// <summary>
            /// A repeat sign with its thick bar at <paramref name="x"/> and its thin bar and two dots toward
            /// <paramref name="dir"/>: +1 a start repeat, -1 an end repeat. From II the thick bar stands out past
            /// the long sides; from III it has a pale core.
            /// </summary>
            private void Repeat(VectorMesh m, float x, int dir)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                float thick = compact ? 0.08f : 0.056f;
                float thin = compact ? 0.032f : 0.02f;
                float gap = compact ? 0.095f : 0.068f;
                float dot = compact ? 0.17f : 0.13f;
                float r = compact ? 0.04f : 0.03f;
                float rise = compact ? 0.15f : 0.12f;
                float edge = FrameWidth * 0.5f;
                float top = h + (_level >= 2 ? Stand : edge);
                if (_level >= 2) m.Line(x, top + edge, x, -top - edge, thick + 2f * edge, _shadow);
                m.Line(x, top, x, -top, thick, _pale, _deep);
                if (_level >= 3) m.Line(x - dir * thick * 0.18f, top - edge, x - dir * thick * 0.18f, -top + edge, thick * 0.3f, _light.With(0.8f), _pale.With(0.3f));
                float thinX = x + dir * gap;
                m.Line(thinX, h, thinX, -h, thin, _pale, _deep);
                m.Dot(x + dir * dot, rise, r, Ink.Lerp(_coral, _pale, 0.5f));
                m.Dot(x + dir * dot, -rise, r, Ink.Lerp(_coral, _deep, 0.5f));
            }

            /// <summary>An ending's bracket over the top edge from x0 to x1, hooked down to the edge at x0 and, when closed, at x1.</summary>
            private void Volta(VectorMesh m, float x0, float x1, bool closed)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                float width = compact ? 0.06f : 0.03f;
                float half = width * 0.5f;
                float y = h + Stand - half;
                m.Line(x0 - half, y, x1 + half, y, width, _coral, _pale);
                m.Line(x0, y + half, x0, h, width, _coral, _deep);
                if (closed) m.Line(x1, y + half, x1, h, width, _pale, _deep);
            }

            /// <summary>The measure-repeat sign on the face: one slash or two between a dot above and a dot below.</summary>
            private void MeasureRepeat(VectorMesh m, float x, int count)
            {
                float lean = 0.08f;
                float half = 0.15f;
                float gap = 0.12f;
                float span = (count - 1) * gap * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    float sx = x - span + i * gap;
                    m.Line(sx - lean, -half, sx + lean, half, 0.06f, _deep.With(0.7f), _pale.With(0.8f));
                }

                m.Dot(x - span - 0.13f, 0.09f, 0.03f, _pale.With(0.8f));
                m.Dot(x + span + 0.13f, -0.09f, 0.03f, _coral.With(0.7f));
            }
        }
    }
}
