using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>今日歌单 (SETLIST): a setlist sheet taped down, I and II.</summary>
        private static SpecialPlateArt Setlist(in MedalStep step) => new SetlistArt(step.Level);

        /// <summary>
        /// 今日歌单: the day's setlist, taped down on the stage floor. The plate is the sheet, held by strips of
        /// tape across its corners; past the text a column of ticks marks the songs played, beside the margin
        /// rule that divides off the grade.
        /// Both levels use the same pale yellow at the same hue and saturation; only the light and dark range widens.
        /// I is flat: its lines in one mid-tone of the yellow, its face lifted and evenly lit: one frame line,
        /// tape on the two top corners, two ticks and a single margin rule.
        /// II has the full ramp and the white highlights: tape on all four corners with torn ends and a sheen,
        /// a fine inner line, a third tick with ruled rows, a double margin rule and a stone at each end.
        /// None of them moves.
        /// </summary>
        private sealed class SetlistArt : SpecialPlateArt
        {
            // The yellow series: the mid-tone is the series colour, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesMid = Ink.Of(224, 214, 120);
            private static readonly Ink _seriesDeep = Ink.Of(197, 181, 87);
            private static readonly Ink _seriesPale = Ink.Of(246, 240, 184);
            private static readonly Ink _seriesLight = Ink.Of(255, 253, 236);

            // The light text, the same at both levels.
            private static readonly Ink _textTop = Ink.Of(255, 252, 230);
            private static readonly Ink _textBottom = Ink.Of(236, 226, 156);

            /// <summary>The sheet's corners are clipped only a hair, as paper's are.</summary>
            private const float CUT = 0.03f;

            /// <summary>How steeply the tape crosses a corner, in radians.</summary>
            private const float TAPE_SLANT = 0.62f;

            private readonly bool _full;
            private readonly Ink _mid;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at II.</summary>
            private readonly Ink _light;

            private readonly Ink _rim;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;

            public SetlistArt(int level)
            {
                _full = level >= 2;
                // How far the yellow's range is spread: flat at I, the full ramp at II.
                float tone = _full ? 1f : 0f;
                _mid = _seriesMid;
                _deep = Ink.Lerp(_seriesMid, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesMid, _seriesPale, tone);
                _light = Ink.Lerp(_seriesMid, _seriesLight, tone);
                // The darks are lifted at I at the same hue and saturation: the face lighter and flatter.
                _rim = Ink.Lerp(Ink.Of(96, 88, 36), Ink.Of(44, 40, 16), tone);
                _groundTop = Ink.Lerp(Ink.Of(126, 113, 37), Ink.Of(116, 103, 33), tone);
                _groundBottom = Ink.Lerp(Ink.Of(101, 90, 28), Ink.Of(74, 66, 18), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            private float Scale => Space.Compact ? 1.5f : 1f;

            /// <summary>The sheet: a plain rectangle with its corners clipped a hair.</summary>
            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Cut, CUT);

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
                    m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.16f), _mid.With(0.3f), -h, h));
                    m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(0.6f), _deep.With(0.6f));
                }

                float right = HasGrade ? Space.Grade : w;
                if (right - Space.TextEnd > 0.42f * Scale) Ticks(m, right - 0.2f * Scale);
                if (HasGrade) Margin(m, Space.Grade);
            }

            internal override void Frame(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float s = Scale;
                // The sheet's edge: one flat line at I, a ramp from deep to pale and a fine inner line at II.
                Path edge = m.NewPath();
                PlateOutline(edge, -0.012f * s, Corner.Cut, CUT);
                if (_full)
                {
                    m.Stroke(edge, true, 0.03f * s, new VectorMesh.Rise(_deep, _pale, -h, h));
                    Path inner = m.NewPath();
                    PlateOutline(inner, -0.05f * s, Corner.Cut, CUT);
                    m.Stroke(inner, true, 0.01f * s, _pale.With(0.45f));
                }
                else
                {
                    m.Stroke(edge, true, 0.03f * s, _mid);
                }

                // The tape: across the top corners at I, across all four at II.
                for (int side = -1; side <= 1; side += 2)
                {
                    Tape(m, side, 1);
                    if (_full) Tape(m, side, -1);
                }

                if (!_full) return;
                // A stone at the middle of each end.
                for (int side = -1; side <= 1; side += 2)
                {
                    m.Diamond(side * (w - 0.012f * s), 0f, 0.05f * s, _pale, _light);
                }
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: a small taped sheet with a tick on each of its rows.
                m.Quad(new Point(-0.28f, 0.38f), new Point(0.28f, 0.38f), new Point(0.28f, -0.38f), new Point(-0.28f, -0.38f), _rim);
                m.BoxLine(0f, 0f, 0.28f, 0.38f, 0.02f, 0.05f, _mid);
                int rows = _full ? 3 : 2;
                for (int i = 0; i < rows; i++)
                {
                    float y = rows == 3 ? 0.18f - 0.2f * i : 0.1f - 0.22f * i;
                    Tick(m, -0.1f, y, 0.2f, 0.05f, _pale);
                    m.Line(0.04f, y - 0.03f, 0.18f, y - 0.03f, 0.035f, _mid.With(0.6f));
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    TapeAt(m, side * 0.26f, 0.36f, -side * TAPE_SLANT, 0.13f, 0.055f, _full);
                    if (_full) TapeAt(m, side * 0.26f, -0.36f, side * TAPE_SLANT, 0.13f, 0.055f, true);
                }
            }

            /// <summary>
            /// The column of ticks past the text, one for each song played: two plain ticks at I; three at II,
            /// each with a shadow and a ruled row under it.
            /// </summary>
            private void Ticks(VectorMesh m, float x)
            {
                float s = Scale;
                int count = _full ? 3 : 2;
                float gap = (_full ? 0.22f : 0.24f) * (Space.Compact ? 1.05f : 1f);
                float size = (_full ? 0.15f : 0.17f) * s;
                for (int i = 0; i < count; i++)
                {
                    float y = (count - 1) * gap * 0.5f - i * gap;
                    if (_full)
                    {
                        m.Line(x - 0.14f * s, y - 0.085f, x + 0.14f * s, y - 0.085f, 0.008f * s, _mid.With(0.3f));
                        Tick(m, x + 0.008f, y - 0.008f, size, 0.034f * s, _rim);
                    }

                    Tick(m, x, y, size, 0.026f * s, _full ? _pale : _mid);
                }
            }

            /// <summary>The margin rule that divides off the grade: single at I, doubled at II.</summary>
            private void Margin(VectorMesh m, float x)
            {
                float s = Scale;
                float h = Space.HalfHeight;
                if (!_full)
                {
                    m.Line(x, h, x, -h, 0.02f * s, _mid.With(0.8f));
                    return;
                }

                m.Line(x, h, x, -h, 0.02f * s, _pale, _deep);
                m.Line(x - 0.04f * s, h, x - 0.04f * s, -h, 0.008f * s, _mid.With(0.5f));
            }

            /// <summary>A strip of tape across one corner of the sheet.</summary>
            private void Tape(VectorMesh m, int sideX, int sideY)
            {
                float s = Scale;
                // Centred a little inside the corner, so most of the strip lies on the sheet.
                float x = sideX * (Space.HalfWidth - 0.09f * s);
                float y = sideY * (Space.HalfHeight - 0.03f * s);
                TapeAt(m, x, y, -sideX * sideY * TAPE_SLANT, 0.18f * s, 0.058f * s, _full);
            }

            /// <summary>
            /// A strip of tape lying at <paramref name="angle"/>: flat and cut square at I; at II with torn ends,
            /// a pale sheen along its upper edge and a shade along its lower one.
            /// </summary>
            private void TapeAt(VectorMesh m, float x, float y, float angle, float length, float half, bool torn)
            {
                m.Place(x, y, angle);
                Path body = m.NewPath();
                float tooth = torn ? half * 0.35f : 0f;
                body.Add(-length, half);
                body.Add(length, half);
                body.Add(length - tooth, half * 0.33f);
                body.Add(length + tooth, -half * 0.33f);
                body.Add(length, -half);
                body.Add(-length, -half);
                body.Add(-length + tooth, -half * 0.33f);
                body.Add(-length - tooth, half * 0.33f);
                m.Fill(body, new Point(0f, 0f), torn ? _pale.With(0.72f) : _mid.With(0.62f));
                if (torn)
                {
                    m.Line(-length, half * 0.7f, length, half * 0.7f, half * 0.3f, _light.With(0.7f));
                    m.Line(-length, -half * 0.8f, length, -half * 0.8f, half * 0.25f, _deep.With(0.5f));
                }

                m.Place(0f, 0f);
            }

            /// <summary>A tick: a short stroke down and a long one up, <paramref name="size"/> tall.</summary>
            private static void Tick(VectorMesh m, float x, float y, float size, float width, Ink ink)
            {
                Path path = m.NewPath();
                path.Add(x - 0.42f * size, y + 0.02f * size);
                path.Add(x - 0.1f * size, y - 0.4f * size);
                path.Add(x + 0.5f * size, y + 0.55f * size);
                m.Stroke(path, false, width, ink);
            }
        }
    }
}
