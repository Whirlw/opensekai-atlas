using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>断点续接 (FIX): a crack across a steel plate, stitched shut, I to III.</summary>
        private static SpecialPlateArt Mended(in MedalStep step) => new MendedArt(step.Level);

        /// <summary>
        /// 断点续接: a break mended. A steel-cyan plate, whole, with a crack running across it from its top edge
        /// to its bottom edge; the crack stands as the grade's divider and is stitched shut, one stitch more at
        /// each level: two at I, three at II, four at III.
        /// Every level uses the same steel cyan at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one rim line, the crack and its stitches all in one mid-tone, its face lifted and evenly lit.
        /// II spreads the cyan toward its deep and pale ends: a fine outer line, a shadowed seam in the crack and
        /// stitches with knobbed ends over a shadow. III has the full ramp and the white highlights: a lit lip
        /// along the crack, white stitches and a stone at each end of the rim.
        /// None of them moves.
        /// </summary>
        private sealed class MendedArt : SpecialPlateArt
        {
            // The steel series: the cyan is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesSteel = Ink.Of(133, 209, 227);
            private static readonly Ink _seriesDeep = Ink.Of(79, 154, 179);
            private static readonly Ink _seriesPale = Ink.Of(200, 238, 248);
            private static readonly Ink _seriesLight = Ink.Of(242, 252, 255);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(236, 250, 255);
            private static readonly Ink _textBottom = Ink.Of(164, 222, 236);

            // The crack's zigzag from the top edge to the bottom: its sideways swings, and how far down each turn is.
            private static readonly float[] _crackSwing = { 0.2f, -0.7f, 0.5f, -0.4f, 0.9f, -0.5f, 0.3f };
            private static readonly float[] _crackDrop = { 0f, 0.15f, 0.34f, 0.5f, 0.64f, 0.83f, 1f };

            private readonly int _level;
            private readonly Ink _steel;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at III.</summary>
            private readonly Ink _light;

            private readonly Ink _shadow;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Path _crack = new Path();

            public MendedArt(int level)
            {
                _level = Math.Max(1, Math.Min(3, level));
                // How far the cyan's range is spread: flat at I, partway at II, the full ramp at III.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.55f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _steel = _seriesSteel;
                _deep = Ink.Lerp(_seriesSteel, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesSteel, _seriesPale, tone);
                _light = Ink.Lerp(_seriesSteel, _seriesLight, glint);
                // The darks are lifted below III at the same hue and saturation: the face lighter and flatter.
                _shadow = Ink.Lerp(Ink.Of(18, 58, 72), Ink.Of(6, 20, 26), tone);
                _groundTop = Ink.Lerp(Ink.Of(37, 112, 136), Ink.Of(30, 95, 117), tone);
                _groundBottom = Ink.Lerp(Ink.Of(24, 79, 100), Ink.Of(14, 55, 71), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>The plate, whole: a plain rounded plate.</summary>
            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Round, 0f);

            protected override void Arrange()
            {
                // The crack divides off the grade, its stitches clear of it; with no grade it runs down past the middle.
                _crack.Clear();
                float h = Space.HalfHeight;
                float x = HasGrade ? Space.Grade - (Space.Compact ? 0.17f : 0.13f) : Space.HalfWidth * 0.6f;
                float swing = Space.Compact ? 0.05f : 0.04f;
                for (int i = 0; i < _crackSwing.Length; i++) _crack.Add(x + swing * _crackSwing[i], VectorMesh.Mix(h, -h, _crackDrop[i]));
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                PlateOutline(face, 0f, Corner.Round, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (!Space.Compact)
                {
                    Path band = m.NewPath();
                    LeftPart(band, Space.Band, Corner.Round, 0f);
                    m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.16f), _steel.With(0.34f), -h, h));
                    m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(_level >= 3 ? 0.75f : 0.5f), _deep.With(0.6f));
                }

                Crack(m);
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;

                // The rim: one flat line at I, the deep-to-pale ramp from II.
                Path rim = m.NewPath();
                PlateOutline(rim, compact ? -0.022f : -0.016f, Corner.Round, 0f);
                float width = compact ? 0.052f : 0.034f;
                if (_level == 1) m.Stroke(rim, true, width, _steel);
                else m.Stroke(rim, true, width, new VectorMesh.Rise(_deep, _pale, -h, h));

                // A fine outer line from II.
                if (_level >= 2)
                {
                    Path outer = m.NewPath();
                    PlateOutline(outer, compact ? 0.06f : 0.046f, Corner.Round, 0f);
                    m.Stroke(outer, true, compact ? 0.026f : 0.014f, _steel.With(_level >= 3 ? 0.8f : 0.6f));
                }

                Stitches(m);
                if (_level < 3) return;

                // A stone on the rim at each end.
                float size = compact ? 0.08f : 0.06f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (w + (compact ? 0.0f : 0.004f));
                    m.Diamond(x, 0f, size + (compact ? 0.024f : 0.016f), _shadow, default);
                    m.Diamond(x, 0f, size, _pale, _light);
                }
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: a round plate cracked top to bottom and stitched, a stitch more for each level.
                m.Ring(0f, 0f, 0.36f, 0.06f, _steel);
                var crack = new Path();
                for (int i = 0; i < _crackSwing.Length; i++) crack.Add(0.07f * _crackSwing[i], VectorMesh.Mix(0.36f, -0.36f, _crackDrop[i]));
                m.Stroke(crack, false, 0.05f, _level >= 2 ? _pale : _steel);
                int count = _level + 1;
                for (int i = 0; i < count; i++)
                {
                    float y = VectorMesh.Mix(0.24f, -0.24f, (i + 0.5f) / count);
                    float x = AlongCrack(crack, y);
                    m.Line(x - 0.14f, y - 0.04f, x + 0.14f, y + 0.04f, 0.05f, _light);
                }
            }

            /// <summary>
            /// The crack across the face: a plain mid-tone line at I; from II a shadowed seam under it;
            /// at III a lit lip along its right side.
            /// </summary>
            private void Crack(VectorMesh m)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                float width = compact ? 0.04f : 0.024f;
                if (_level >= 2) m.Stroke(_crack, false, width * 2.6f, _shadow.With(0.85f));
                if (_level == 1) m.Stroke(_crack, false, width, _steel);
                else m.Stroke(_crack, false, width, new VectorMesh.Rise(_deep, _pale, -h, h));
                if (_level < 3) return;
                m.Place(compact ? 0.024f : 0.016f, 0f);
                m.Stroke(_crack, false, width * 0.45f, _light.With(0.7f));
                m.Place(0f, 0f);
            }

            /// <summary>
            /// The stitches across the crack, one more at each level: plain slanted lines at I; from II with knobbed
            /// ends over a shadow; white at III.
            /// </summary>
            private void Stitches(VectorMesh m)
            {
                bool compact = Space.Compact;
                float span = Space.HalfHeight - (compact ? 0.1f : 0.08f);
                float reach = compact ? 0.1f : 0.075f;
                float tilt = compact ? 0.03f : 0.024f;
                float width = compact ? 0.046f : 0.026f;
                float drop = compact ? 0.02f : 0.014f;
                int count = _level + 1;
                for (int i = 0; i < count; i++)
                {
                    float y = VectorMesh.Mix(span, -span, (i + 0.5f) / count);
                    float x = AlongCrack(_crack, y);
                    if (_level >= 2) m.Line(x - reach, y - tilt - drop, x + reach, y + tilt - drop, width * 1.4f, _shadow.With(0.8f));
                    if (_level == 1)
                    {
                        m.Line(x - reach, y - tilt, x + reach, y + tilt, width, _steel);
                        continue;
                    }

                    m.Line(x - reach, y - tilt, x + reach, y + tilt, width, _pale, _light);
                    m.Dot(x - reach, y - tilt, width * 0.9f, _pale);
                    m.Dot(x + reach, y + tilt, width * 0.9f, _light);
                }
            }

            /// <summary>Where the crack crosses the height <paramref name="y"/>.</summary>
            private static float AlongCrack(Path crack, float y)
            {
                for (int i = 1; i < crack.Count; i++)
                {
                    Point a = crack[i - 1];
                    Point b = crack[i];
                    if (y > a.Y || y < b.Y) continue;
                    float t = (a.Y - y) / Math.Max(1e-5f, a.Y - b.Y);
                    return VectorMesh.Mix(a.X, b.X, t);
                }

                return crack[crack.Count - 1].X;
            }
        }
    }
}
