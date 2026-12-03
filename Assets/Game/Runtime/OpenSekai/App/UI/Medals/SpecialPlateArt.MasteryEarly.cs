using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>皆传 I to VI (FCLVL 1 to 6): the golden line laid flat, one diamond note strung on it per level.</summary>
        private static SpecialPlateArt EarlyFullCombo(in MedalStep step) => new EarlyFullComboArt(step.Number);

        /// <summary>真·皆传 I to VI (APLVL 1 to 6): the violet stone before it is cut, one unpolished crystal per level.</summary>
        private static SpecialPlateArt EarlyAllPerfect(in MedalStep step) => new EarlyAllPerfectArt(step.Number);

        /// <summary>
        /// 皆传 I to VI: the golden line before it rises. A single gold line runs round the round-cornered
        /// plate and lies flat across the face from the band to the grade; the notes of the combo are
        /// strung on it as VII's small gold diamonds, one per level, along the top of the frame and before
        /// the grade, about half the size of the stones at the ends. From VII the line rises into a peak
        /// under them.
        /// Every level uses the same gold at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one mid gold line, one plain diamond, the face lifted and evenly lit.
        /// II adds a stone at each end; III a pale heart in each note; IV a fine outer line; V a stone
        /// under the middle of the bottom edge; VI two stones at each end and a white heart in each note.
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
                _groundTop = Ink.Lerp(Ink.Of(76, 83, 143), Ink.Of(56, 60, 104), tone);
                _groundBottom = Ink.Lerp(Ink.Of(51, 55, 120), Ink.Of(29, 31, 62), tone);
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
                // The notes on the face sit before the grade, clear of the text.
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
                for (int i = 0; _rowStep > 0f && i < _number; i++) Note(m, _rowLeft + _rowStep * (i + 0.5f), BASE, 0.05f);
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
                for (int i = 0; i < _number; i++) Note(m, (i - (_number - 1) * 0.5f) * spacing, h + Inset, compact ? 0.09f : 0.062f);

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
                // The line laid flat, a diamond note on it for each level.
                const float Y = -0.06f;
                m.Line(-0.46f, Y, 0.46f, Y, 0.07f, _deep, _pale);
                float spacing = Math.Min(0.22f, 0.76f / _number);
                float size = Math.Min(0.09f, spacing * 0.4f);
                for (int i = 0; i < _number; i++) Note(m, (i - (_number - 1) * 0.5f) * spacing, Y, size);
            }

            /// <summary>
            /// A note strung on the line: one of VII's small gold diamonds, about half the size of the stones
            /// at the ends. Plain gold at I and II, a pale heart from III, and VII's white heart at VI.
            /// </summary>
            private void Note(VectorMesh m, float x, float y, float size) =>
                m.Diamond(x, y, size, _gold, _number >= 6 ? _light : _number >= 3 ? _pale : default);
        }

        /// <summary>
        /// 真·皆传 I to VI: the stone before it is cut. The plate is rounder than the cut plate of VII, a
        /// single violet line runs round it, and VII's upright kite crystals, smaller and not yet polished,
        /// are set along the top of the line, one per level, with a row of the same crystals standing on a
        /// ledge before the grade. From VII the corners are cut and the crystals grow, gain a white facet
        /// and a white edge, and stand in the prism.
        /// Every level uses the same violet at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one mid violet line, one flat violet crystal, the face lifted and evenly lit.
        /// II adds a stone at each end and a shaded right half on each crystal; III a pale facet; IV a fine
        /// outer line; V a stone under the middle of the bottom edge; VI two stones at each end and a small
        /// white chip at each crystal's tip.
        /// </summary>
        private sealed class EarlyAllPerfectArt : SpecialPlateArt
        {
            private const int TOP = 6;

            /// <summary>Where the stones on the face rest, as VII's crystals.</summary>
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
                // The stones on the face rest before the grade, clear of the text.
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

                // The ledge the stones rest on: faint under the text, full past it.
                float end = HasGrade ? Space.Grade : w;
                m.Line(Space.Band, LEDGE, end, LEDGE, 0.016f, _violet.With(0.2f), _violet.With(0.75f));
                for (int i = 0; _rowStep > 0f && i < _number; i++)
                {
                    // Smaller crystals than VII's standing on the ledge, the tallest last but one, fanned a little as VII's.
                    float tall = _number == 1 || i == _number - 2 ? 1f : i == _number - 1 ? 0.82f : 0.62f + 0.08f * i;
                    float half = Math.Min(0.11f, _rowStep * 0.4f);
                    float up = Math.Min(0.27f, half * 2.5f) * tall;
                    float down = half * 1.2f;
                    Stone(m, _rowLeft + _rowStep * (i + 0.5f), LEDGE + down, half, up, down, (i - (_number - 1) * 0.5f) * -0.08f, false);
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

                // The rough crystals set upright along the top of the line, one per level, the outer ones leaning out a little.
                float spacing = Math.Min(compact ? 0.36f : 0.27f, (w - Round - 0.12f) * 2f / _number);
                float half = Math.Min(compact ? 0.085f : 0.06f, spacing * 0.3f);
                for (int i = 0; i < _number; i++)
                {
                    float offset = i - (_number - 1) * 0.5f;
                    Stone(m, offset * spacing, h + Inset, half, half * 2f, half * 1.35f, offset * -0.07f, true);
                }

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
                // A cluster of crystals, one per level, standing on a flat ledge: the outer ones shorter and leaning out, as VII's.
                float half = Math.Min(0.2f, 0.02f + 0.4f / _number);
                float step = _number == 1 ? 0f : Math.Min(0.32f, (0.84f - 2f * half) / (_number - 1));
                float down = half * 1.4f;
                float up = half * 2.3f;
                float floor = -0.5f * (0.03f + down + up);
                m.Line(-0.44f, floor, 0.44f, floor, 0.045f, _shade, _pale);
                float spread = Math.Max(1f, (_number - 1) * 0.5f);
                for (int j = 0; j < _number; j++)
                {
                    // The outer crystals first, so the middle ones stand in front.
                    int i = j % 2 == 0 ? j / 2 : _number - 1 - j / 2;
                    float offset = i - (_number - 1) * 0.5f;
                    Stone(m, offset * step, floor + 0.03f + down, half, up * (1f - 0.3f * Math.Abs(offset) / spread), down, -0.4f * offset / spread, false);
                }
            }

            /// <summary>
            /// One crystal, VII's upright kite not yet polished: one flat violet at I, light against a shaded
            /// right half from II, a pale facet upper left from III and a small white chip at the tip at VI.
            /// It never has VII's white facet or white outline. A set stone sits in a dark collar on the frame.
            /// </summary>
            private void Stone(VectorMesh m, float x, float y, float half, float up, float down, float tilt, bool set)
            {
                m.Place(x, y, tilt);
                if (set)
                {
                    // The collar follows the kite's edges, a rim out all round.
                    float rim = Space.Compact ? 0.016f : 0.012f;
                    m.Kite(0f, 0f, half + rim * Reach(half, up), up + rim * Reach(up, half), down + rim * Reach(down, half), _groundBottom);
                }

                m.Kite(0f, 0f, half, up, down, _violet);
                var top = new Point(0f, up);
                if (_number >= 2) m.Triangle(top, new Point(half, 0f), new Point(0f, -down), _shade);
                if (_number >= 3)
                {
                    var left = new Point(-half, 0f);
                    var heart = new Point(-half * 0.16f, up * 0.04f);
                    m.Triangle(top, heart, left, _pale);
                    if (_number >= 6) m.Triangle(top, Mix(top, left, 0.45f), Mix(top, heart, 0.45f), _light);
                }

                m.Place(0f, 0f);
            }

            /// <summary>How far a kite's point moves out when the edges beside it move out by one.</summary>
            private static float Reach(float along, float across) => (float)Math.Sqrt(1f + along * along / (across * across));

            private static Point Mix(Point a, Point b, float t) => new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }
    }
}
