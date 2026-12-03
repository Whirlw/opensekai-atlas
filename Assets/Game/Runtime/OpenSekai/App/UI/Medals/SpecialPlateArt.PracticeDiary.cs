using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>练习日记 (DAY): a ring-bound practice diary, I to III.</summary>
        private static SpecialPlateArt PracticeDiary(in MedalStep step) => new PracticeDiaryArt(step.Level);

        /// <summary>
        /// 练习日记: a ring-bound notebook kept day by day. The band is the cover and the rest the page, with coil
        /// rings arching across the binding between them through punched holes (over the left edge on the home chip),
        /// faint ruled lines across the page and a bookmark ribbon that comes out from under the top edge, lies
        /// across the page as the grade's divider and hangs off the bottom edge. The emblem is the series' own notebook.
        /// Every level uses the same periwinkle at the same hue and saturation; only the light and dark range widens.
        /// I is flat: its lines all in one mid-tone of the periwinkle, its face lifted and evenly lit:
        /// one frame line, two rings and a plain square-cut ribbon.
        /// II spreads the periwinkle toward its deep and pale ends and adds a fine inner line, a third ring and
        /// a notched, longer tail with a pale edge on the ribbon. III has the full ramp and the white highlights:
        /// a fourth ring, a glint on each ring, the practice room's crescent moon on the page by the ribbon, and a
        /// stone on the ribbon's top and on each end of the plate (the right end only on the home chip).
        /// None of them moves.
        /// </summary>
        private sealed class PracticeDiaryArt : SpecialPlateArt
        {
            // The periwinkle series: the periwinkle is the middle of its ramp, the deep its dark end, the pale and the light its lights.
            private static readonly Ink _seriesPeriwinkle = Ink.Of(168, 180, 253);
            private static readonly Ink _seriesDeep = Ink.Of(117, 132, 248);
            private static readonly Ink _seriesPale = Ink.Of(212, 218, 255);
            private static readonly Ink _seriesLight = Ink.Of(246, 247, 255);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(242, 244, 255);
            private static readonly Ink _textBottom = Ink.Of(190, 198, 255);

            private const float CUT = 0.06f;

            private readonly int _level;
            private readonly Ink _mid;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at III.</summary>
            private readonly Ink _light;

            /// <summary>The dark behind the rings, the holes and the ribbon.</summary>
            private readonly Ink _rim;

            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Path _ring = new Path();
            private readonly Path _glint = new Path();
            private float _ribbonX;
            private float _moonX;
            private bool _hasMoon;

            public PracticeDiaryArt(int level)
            {
                _level = Math.Max(1, Math.Min(3, level));
                // How far the periwinkle's range is spread: flat at I, partway at II, the full ramp at III.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.55f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _mid = _seriesPeriwinkle;
                _deep = Ink.Lerp(_seriesPeriwinkle, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesPeriwinkle, _seriesPale, tone);
                _light = Ink.Lerp(_seriesPeriwinkle, _seriesLight, glint);
                // The darks are lifted below III at the same hue and saturation: the face lighter and flatter.
                _rim = Ink.Lerp(Ink.Of(38, 42, 100), Ink.Of(18, 20, 54), tone);
                _groundTop = Ink.Lerp(Ink.Of(67, 74, 160), Ink.Of(54, 60, 129), tone);
                _groundBottom = Ink.Lerp(Ink.Of(45, 51, 122), Ink.Of(32, 33, 78), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>Two rings at I, one more at each level.</summary>
            private int RingCount => _level + 1;

            private float RibbonHalf => Space.Compact ? 0.075f : 0.055f;

            /// <summary>How far the ribbon hangs below the plate's bottom edge.</summary>
            private float RibbonDrop => (Space.Compact ? 0.08f : 0.07f) + 0.03f * _level;

            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Round, CUT);

            protected override void Arrange()
            {
                // The ribbon lies across the page on the grade's divider, or near the right end without a grade.
                _ribbonX = HasGrade ? Space.Grade : Space.HalfWidth - 0.35f;
                _moonX = _ribbonX - RibbonHalf - 0.24f;
                _hasMoon = _level >= 3 && !Space.Compact && _moonX - 0.16f > Space.TextEnd;
            }

            internal override void Ground(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                PlateOutline(face, 0f, Corner.Round, CUT);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));

                if (!compact)
                {
                    // The cover's strip on the left, where the emblem sits.
                    Path band = m.NewPath();
                    LeftPart(band, Space.Band, Corner.Round, CUT);
                    m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.18f), _mid.With(0.32f), -h, h));
                    m.Line(Space.Band, h, Space.Band, -h, 0.018f, _pale.With(_level >= 3 ? 0.7f : 0.5f), _deep.With(0.6f));
                }

                // The ruled lines across the page, faint behind the text.
                float left = compact ? -w + 0.24f : Space.Band + 0.2f;
                float end = w - 0.08f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float y = side * 0.2f;
                    m.Line(left, y, end, y, compact ? 0.016f : 0.01f, _mid.With(0.22f));
                }

                if (_hasMoon) Moon(m, _moonX, 0.1f, 0.14f);
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;

                // The page's edge, flat at I and lit from the top from II; a fine inner line from II.
                Path edge = m.NewPath();
                PlateOutline(edge, -0.008f, Corner.Round, CUT);
                m.Stroke(edge, true, compact ? 0.05f : 0.034f, new VectorMesh.Rise(_deep, _pale, -h, h));
                if (_level >= 2)
                {
                    Path inner = m.NewPath();
                    PlateOutline(inner, compact ? -0.075f : -0.06f, Corner.Round, CUT);
                    m.Stroke(inner, true, compact ? 0.022f : 0.012f, _mid.With(0.6f));
                }

                Rings(m);
                Ribbon(m);
                if (_level < 3) return;
                // A stone on the page's right end, and on its left end where the rings leave room.
                m.Diamond(Space.HalfWidth, 0f, compact ? 0.08f : 0.066f, _mid, _light);
                if (!compact) m.Diamond(-Space.HalfWidth, 0f, 0.066f, _mid, _light);
            }

            /// <summary>
            /// The coil rings across the binding between the cover strip and the page (over the left edge on the
            /// home chip), each arching from one punched hole to the next: flat at I; lit along their top from II;
            /// with a white glint at III.
            /// </summary>
            private void Rings(VectorMesh m)
            {
                bool compact = Space.Compact;
                int count = RingCount;
                float spacing = compact ? 0.18f : 0.17f;
                float width = compact ? 0.072f : 0.05f;
                float rim = compact ? 0.034f : 0.022f;
                float center = compact ? -Space.HalfWidth + 0.03f : Space.Band;
                float reach = compact ? 0.115f : 0.09f;
                float arch = compact ? 0.05f : 0.036f;
                for (int i = 0; i < count; i++)
                {
                    float y = (i - (count - 1) * 0.5f) * spacing;
                    _ring.Clear();
                    _glint.Clear();
                    for (int j = 0; j <= 8; j++)
                    {
                        // Over the top from the left hole to the right one, the right end a little lower as a coil's.
                        float a = PI * (1f - j / 8f);
                        float c = (float)Math.Cos(a);
                        float x = center + reach * c;
                        float ringY = y + arch * (float)Math.Sin(a) - 0.014f * c;
                        _ring.Add(x, ringY);
                        if (j >= 2 && j <= 5) _glint.Add(x, ringY + width * 0.22f);
                    }

                    float hole = width * 0.62f;
                    m.Dot(center + reach, y - 0.02f, hole, _rim);
                    if (!compact) m.Dot(center - reach, y + 0.008f, hole, _rim);
                    m.Stroke(_ring, false, width + rim, _rim);
                    m.Stroke(_ring, false, width, new VectorMesh.Rise(_deep, _pale, y - width, y + arch + width * 0.5f));
                    if (_level >= 3) m.Stroke(_glint, false, width * 0.3f, _light.With(0.9f));
                }
            }

            /// <summary>
            /// The bookmark ribbon from under the top edge across the page and out past its bottom edge, dividing off
            /// the grade: square-cut at I, a notched tail and a pale edge from II, longer at each level, a stone
            /// where it comes out of the top at III.
            /// </summary>
            private void Ribbon(VectorMesh m)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                float half = RibbonHalf;
                float x = _ribbonX;
                float top = h - (compact ? 0.03f : 0.022f);
                float bottom = -h - RibbonDrop;
                float notch = _level >= 2 ? half * 0.9f : 0f;
                float rim = compact ? 0.016f : 0.011f;
                Path back = m.NewPath();
                RibbonShape(back, x, half + rim, top, bottom - rim, notch);
                m.Fill(back, new Point(x, (top + bottom) * 0.5f), _rim);
                Path body = m.NewPath();
                RibbonShape(body, x, half, top, bottom, notch);
                m.Fill(body, new Point(x, (top + bottom) * 0.5f), new VectorMesh.Rise(_deep, _mid, bottom, top));
                if (_level >= 2) m.Line(x - half * 0.5f, top, x - half * 0.5f, bottom + notch, compact ? 0.014f : 0.009f, _pale.With(_level >= 3 ? 0.8f : 0.45f));
                if (_level >= 3) m.Diamond(x, h, compact ? 0.07f : 0.054f, _mid, _light);
            }

            /// <summary>A crescent moon, its horns to the upper right.</summary>
            private void Moon(VectorMesh m, float x, float y, float r)
            {
                var outer = new Path();
                var inner = new Path();
                for (int i = 0; i <= 12; i++)
                {
                    float a = VectorMesh.Mix(-PI * 0.5f, PI * 0.5f, i / 12f);
                    float c = (float)Math.Cos(a);
                    float s = (float)Math.Sin(a);
                    outer.Add(-r * c, r * s);
                    inner.Add(-r * 0.3f * c, r * s);
                }

                m.Place(x, y, -0.5f);
                m.Strip(outer, inner, _pale, _light);
                m.Place(0f, 0f);
            }

            /// <summary>A ribbon's outline from its top down to its tail, notched when <paramref name="notch"/> is above 0.</summary>
            private static void RibbonShape(Path path, float x, float half, float top, float bottom, float notch)
            {
                path.Add(x - half, top);
                path.Add(x - half, bottom);
                if (notch > 0f) path.Add(x, bottom + notch);
                path.Add(x + half, bottom);
                path.Add(x + half, top);
            }
        }
    }
}
