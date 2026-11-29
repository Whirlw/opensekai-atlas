using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>皆传 I to VI (FCLVL 1 to 6): the golden line laid flat, one note strung on it per level.</summary>
        private static SpecialPlateArt EarlyFullCombo(in MedalStep step) => new EarlyFullComboArt(step.Number);

        /// <summary>真·皆传 I to VI (APLVL 1 to 6): the violet stone before it is cut, one pebble per level.</summary>
        private static SpecialPlateArt EarlyAllPerfect(in MedalStep step) => new EarlyAllPerfectArt(step.Number);

        /// <summary>
        /// 皆传 I to VI: the golden line before it rises. A single gold line runs round the round-cornered
        /// plate and lies flat across the face from the band to the grade; the notes of the combo are
        /// strung on it as beads, one per level, along the top of the frame and before the grade. From
        /// VII the line rises into a peak under them.
        /// Every level uses the same gold at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one mid gold line, one bead, the face lifted and evenly lit.
        /// II adds a stone at each end; III a pale glint on each bead; IV a fine outer line; V a stone
        /// under the middle of the bottom edge; VI two stones at each end and a white heart in each bead.
        /// </summary>
        private sealed class EarlyFullComboArt : SpecialPlateArt
        {
            private const int TOP = 6;

            /// <summary>Where the line lies across the face, as VII's line before its peaks.</summary>
            private const float BASE = -0.25f;

            // The gold series: the gold is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesGold = Ink.Of(255, 196, 96);
            private static readonly Ink _seriesDeep = Ink.Of(236, 160, 62);
            private static readonly Ink _seriesPale = Ink.Of(255, 232, 172);
            private static readonly Ink _seriesLight = Ink.Of(255, 252, 238);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(255, 240, 186);
            private static readonly Ink _textBottom = Ink.Of(255, 200, 118);

            private readonly int _number;
            private readonly Ink _gold;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only near the top.</summary>
            private readonly Ink _light;

            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private float _rowLeft;
            private float _rowStep;

            internal EarlyFullComboArt(int number)
            {
                _number = Math.Max(1, Math.Min(TOP, number));
                // How far the gold's range is spread: flat at I, the full ramp at VI.
                float tone = (_number - 1f) / (TOP - 1f);
                // The highlights lag behind, so white only comes in near the top.
                float glint = tone * tone;
                _gold = _seriesGold;
                _deep = Ink.Lerp(_seriesGold, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesGold, _seriesPale, tone);
                _light = Ink.Lerp(_seriesGold, _seriesLight, glint);
                // The night-blue face of the whole series, lifted below VI at the same hue and saturation.
                _groundTop = Ink.Lerp(Ink.Of(66, 71, 111), Ink.Of(44, 47, 74), tone);
                _groundBottom = Ink.Lerp(Ink.Of(41, 46, 86), Ink.Of(17, 19, 36), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            private float Inset => Space.Compact ? -0.02f : -0.016f;

            private float Outer => Space.Compact ? 0.09f : 0.062f;

            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Round, 0f);

            protected override void Arrange()
            {
                _rowStep = 0f;
                if (Space.Compact) return;
                // The beads on the face sit before the grade, clear of the text.
                float right = (HasGrade ? Space.Grade : Space.HalfWidth) - 0.16f;
                float left = Math.Max(Space.TextEnd + 0.22f, right - 0.24f * _number);
                float step = (right - left) / _number;
                if (step < 0.13f) return;
                _rowStep = step;
                _rowLeft = left;
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                Outline(face, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact) return;

                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Round, 0f);
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.16f), _gold.With(0.36f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.024f, _pale.With(0.9f), _deep.With(0.85f));

                // The line across the face, laid flat: faint under the text, full past it.
                float end = HasGrade ? Space.Grade : w;
                m.Line(Space.Band, BASE, end, BASE, 0.024f, _gold.With(0.25f), _gold.With(0.9f));
                for (int i = 0; _rowStep > 0f && i < _number; i++) Bead(m, _rowLeft + _rowStep * (i + 0.5f), BASE, 0.052f);
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path path;
                if (_number >= 4)
                {
                    // A fine outer line from IV.
                    path = m.NewPath();
                    Outline(path, Outer);
                    m.Stroke(path, true, compact ? 0.026f : 0.012f, _gold.With(0.7f));
                }

                // The line itself, one stroke all the way round: one flat gold at I, deep to pale by VI.
                path = m.NewPath();
                Outline(path, Inset);
                m.Stroke(path, true, compact ? 0.062f : 0.042f, new VectorMesh.Rise(_deep, _pale, -h, h));

                // The notes strung along the top of the line, one per level.
                float spacing = Math.Min(compact ? 0.34f : 0.25f, (w - Space.Radius - 0.12f) * 2f / _number);
                for (int i = 0; i < _number; i++) Bead(m, (i - (_number - 1) * 0.5f) * spacing, h + Inset, compact ? 0.1f : 0.06f);

                if (_number < 2) return;
                // A stone at each end from II, two at VI; a stone under the bottom edge from V.
                float x = w + (_number >= 4 ? Outer : 0.03f);
                int count = compact || _number < 6 ? 1 : 2;
                Ink heart = _number >= 5 ? _light : default;
                EndDiamonds(m, -x, -1f, _gold, heart, count);
                EndDiamonds(m, x, 1f, _gold, heart, count);
                if (_number >= 5) m.Diamond(0f, -h - (compact ? 0.03f : 0.022f), compact ? 0.075f : 0.06f, _gold, heart);
            }

            internal override void Emblem(VectorMesh m)
            {
                // The line laid flat, a bead on it for each level.
                const float Y = -0.06f;
                m.Line(-0.46f, Y, 0.46f, Y, 0.07f, _deep, _pale);
                float spacing = Math.Min(0.22f, 0.76f / _number);
                float r = _number <= 3 ? 0.085f : 0.056f;
                for (int i = 0; i < _number; i++) Bead(m, (i - (_number - 1) * 0.5f) * spacing, Y, r);
            }

            /// <summary>A note strung on the line: a plain gold bead, with a pale glint from III and a white heart at VI.</summary>
            private void Bead(VectorMesh m, float x, float y, float r)
            {
                m.Dot(x, y, r, _gold);
                if (_number < 3) return;
                m.Dot(x - r * 0.25f, y + r * 0.25f, r * 0.45f, _pale);
                if (_number >= 6) m.Dot(x - r * 0.3f, y + r * 0.3f, r * 0.2f, _light);
            }
        }

        /// <summary>
        /// 真·皆传 I to VI: the stone before it is cut. The plate is rounder than the cut plate of VII, a
        /// single violet line runs round it, and smooth uncut stones are set along the top of the line,
        /// one per level, with a row of the same pebbles resting on a ledge before the grade. From VII
        /// the corners are cut and the stones become crystals in the prism.
        /// Every level uses the same violet at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one mid violet line, one stone, the face lifted and evenly lit.
        /// II adds a stone at each end; III a pale sheen on each pebble; IV a fine outer line; V a stone
        /// under the middle of the bottom edge; VI two stones at each end and a white glint on each pebble.
        /// </summary>
        private sealed class EarlyAllPerfectArt : SpecialPlateArt
        {
            private const int TOP = 6;

            /// <summary>Where the pebbles on the face rest, as VII's crystals.</summary>
            private const float LEDGE = -0.31f;

            // The violet series: the violet is the middle of its ramp, the shade its dark end, the pale and the white its lights.
            private static readonly Ink _seriesViolet = Ink.Of(192, 154, 255);
            private static readonly Ink _seriesShade = Ink.Of(132, 102, 212);
            private static readonly Ink _seriesPale = Ink.Of(230, 218, 255);
            private static readonly Ink _seriesLight = Ink.Of(250, 247, 255);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.White(1f);
            private static readonly Ink _textBottom = Ink.Of(214, 196, 255);

            private readonly int _number;
            private readonly Ink _violet;
            private readonly Ink _shade;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only near the top.</summary>
            private readonly Ink _light;

            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private float _rowLeft;
            private float _rowStep;

            internal EarlyAllPerfectArt(int number)
            {
                _number = Math.Max(1, Math.Min(TOP, number));
                // How far the violet's range is spread: flat at I, the full ramp at VI.
                float tone = (_number - 1f) / (TOP - 1f);
                // The highlights lag behind, so white only comes in near the top.
                float glint = tone * tone;
                _violet = _seriesViolet;
                _shade = Ink.Lerp(_seriesViolet, _seriesShade, tone);
                _pale = Ink.Lerp(_seriesViolet, _seriesPale, tone);
                _light = Ink.Lerp(_seriesViolet, _seriesLight, glint);
                // The deep violet face of the whole series, lifted below VI at the same hue and saturation.
                _groundTop = Ink.Lerp(Ink.Of(96, 75, 153), Ink.Of(64, 50, 102), tone);
                _groundBottom = Ink.Lerp(Ink.Of(53, 41, 101), Ink.Of(22, 17, 42), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>The plate's wide round corners: a stone not yet cut, where VII's corners are cut.</summary>
            private float Round => Space.Compact ? 0.26f : 0.24f;

            private float Inset => Space.Compact ? -0.02f : -0.016f;

            private float Outer => Space.Compact ? 0.09f : 0.062f;

            /// <summary>The plate with wide round corners, like a pebble.</summary>
            protected override void Outline(Path path, float grow)
            {
                float w = Space.HalfWidth + grow;
                float h = Space.HalfHeight + grow;
                float r = Round + grow;
                path.Add(-w, 0f);
                path.Arc(-w + r, h - r, r, r, PI, PI * 0.5f, 8);
                path.Arc(w - r, h - r, r, r, PI * 0.5f, 0f, 8);
                path.Arc(w - r, -h + r, r, r, 0f, -PI * 0.5f, 8);
                path.Arc(-w + r, -h + r, r, r, -PI * 0.5f, -PI, 8);
            }

            protected override void Arrange()
            {
                _rowStep = 0f;
                if (Space.Compact) return;
                // The pebbles on the face rest before the grade, clear of the text.
                float right = (HasGrade ? Space.Grade : Space.HalfWidth) - 0.12f;
                float left = Math.Max(Space.TextEnd + 0.2f, right - 0.28f * _number);
                float step = (right - left) / _number;
                if (step < 0.15f) return;
                _rowStep = step;
                _rowLeft = left;
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                Outline(face, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact) return;

                Path band = m.NewPath();
                float r = Round;
                band.Add(Space.Band, h);
                band.Arc(-w + r, h - r, r, r, PI * 0.5f, PI, 8);
                band.Arc(-w + r, -h + r, r, r, PI, PI * 1.5f, 8);
                band.Add(Space.Band, -h);
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_shade.With(0.18f), _violet.With(0.36f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.024f, _pale.With(0.9f), _shade.With(0.85f));

                // The ledge the pebbles rest on: faint under the text, full past it.
                float end = HasGrade ? Space.Grade : w;
                m.Line(Space.Band, LEDGE, end, LEDGE, 0.016f, _violet.With(0.2f), _violet.With(0.75f));
                for (int i = 0; _rowStep > 0f && i < _number; i++)
                {
                    // Pebbles lying on the ledge, the largest last but one, where VII's tallest crystal will stand.
                    float size = _number == 1 || i == _number - 2 ? 1f : i == _number - 1 ? 0.86f : 0.7f + 0.05f * i;
                    float rx = Math.Min(0.15f, _rowStep * 0.47f) * size;
                    float up = 0.115f * size;
                    Stone(m, _rowLeft + _rowStep * (i + 0.5f), LEDGE + up * 0.74f, rx, up, up * 0.74f, false);
                }
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path path;
                if (_number >= 4)
                {
                    // A fine outer line from IV.
                    path = m.NewPath();
                    Outline(path, Outer);
                    m.Stroke(path, true, compact ? 0.026f : 0.012f, _violet.With(0.7f));
                }

                // The line itself, one stroke all the way round: one flat violet at I, shade to pale by VI.
                path = m.NewPath();
                Outline(path, Inset);
                m.Stroke(path, true, compact ? 0.062f : 0.042f, new VectorMesh.Rise(_shade, _pale, -h, h));

                // The uncut stones set along the top of the line as smooth domes, one per level.
                float spacing = Math.Min(compact ? 0.36f : 0.27f, (w - Round - 0.12f) * 2f / _number);
                float rx = Math.Min(compact ? 0.12f : 0.08f, spacing * 0.36f);
                float up = compact ? 0.085f : 0.058f;
                for (int i = 0; i < _number; i++) Stone(m, (i - (_number - 1) * 0.5f) * spacing, h + Inset, rx, up, up * 0.86f, true);

                if (_number < 2) return;
                // A stone at each end from II, two at VI; a stone under the bottom edge from V.
                float x = w + (_number >= 4 ? Outer : 0.03f);
                int count = compact || _number < 6 ? 1 : 2;
                Ink heart = _number >= 5 ? _light : default;
                EndDiamonds(m, -x, -1f, _violet, heart, count);
                EndDiamonds(m, x, 1f, _violet, heart, count);
                if (_number >= 5) m.Diamond(0f, -h - (compact ? 0.03f : 0.022f), compact ? 0.075f : 0.06f, _violet, heart);
            }

            internal override void Emblem(VectorMesh m)
            {
                // A heap of uncut stones, one per level, on a flat ledge.
                int[] rows = _number switch
                {
                    1 => new[] { 1 },
                    2 => new[] { 2 },
                    3 => new[] { 2, 1 },
                    4 => new[] { 3, 1 },
                    5 => new[] { 3, 2 },
                    _ => new[] { 3, 2, 1 }
                };
                float rx = rows[0] == 1 ? 0.32f : rows[0] == 2 ? 0.22f : 0.155f;
                float up = rx * 0.78f;
                float down = up * 0.74f;
                float rise = (up + down) * 0.82f;
                float floor = -0.5f * (up + down + rise * (rows.Length - 1)) + 0.02f;
                m.Line(-0.44f, floor - 0.035f, 0.44f, floor - 0.035f, 0.045f, _shade, _pale);
                float y = floor + down;
                foreach (int count in rows)
                {
                    for (int i = 0; i < count; i++) Stone(m, (i - (count - 1) * 0.5f) * rx * 2.06f, y, rx, up, down, false);
                    y += rise;
                }
            }

            /// <summary>
            /// One smooth uncut stone, rounder above than below: one flat violet at I, shaded from II, a pale
            /// sheen from III and a white glint at VI. A set stone sits in a dark collar on the frame.
            /// </summary>
            private void Stone(VectorMesh m, float x, float y, float rx, float up, float down, bool set)
            {
                if (set)
                {
                    float rim = Space.Compact ? 0.016f : 0.012f;
                    Path collar = m.NewPath();
                    collar.Arc(x, y, rx + rim, up + rim, 0f, PI, 10, false);
                    collar.Arc(x, y, rx + rim, down + rim, PI, TAU, 10, false);
                    m.Fill(collar, new Point(x, y), _groundBottom);
                }

                Path path = m.NewPath();
                path.Arc(x, y, rx, up, 0f, PI, 10, false);
                path.Arc(x, y, rx, down, PI, TAU, 10, false);
                m.Fill(path, new Point(x, y), new VectorMesh.Rise(_shade, _pale, y - down, y + up));
                if (_number < 3) return;
                m.Ellipse(x - rx * 0.3f, y + up * 0.4f, rx * 0.38f, up * 0.2f, 0.4f, _pale.With(0.8f));
                if (_number >= 6) m.Dot(x - rx * 0.38f, y + up * 0.46f, rx * 0.16f, _light);
            }
        }
    }
}
