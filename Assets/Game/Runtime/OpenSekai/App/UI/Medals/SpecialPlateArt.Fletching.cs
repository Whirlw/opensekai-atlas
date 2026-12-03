using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>箭羽 (FLICK): an arrow's shaft with its fletching and its head, I to III.</summary>
        private static SpecialPlateArt Fletching(in MedalStep step) => new FletchingArt(step.Level);

        /// <summary>
        /// 箭羽: every flick sent true. The plate is an arrow's shaft: its tail is cut into a nock, a pair of
        /// feathers stands out over and under the tail for each level, and a broad head points out past the
        /// right end, its barbs standing past the long sides.
        /// Every level uses the same pink at the same hue and saturation; only the light and dark range widens.
        /// I is flat: its lines all in one mid-tone of the pink, its face lifted and evenly lit: one line round
        /// the shaft, nock and head, one pair of feathers.
        /// II spreads the pink toward its deep and pale ends: a second pair of feathers, a sheen along each long
        /// side and down the shaft. III has the full ramp and the white highlights: a third pair of feathers lit
        /// along their front edges, a fine outer line along each long side, a stone in the nock and one on the head.
        /// None of them moves.
        /// </summary>
        private sealed class FletchingArt : SpecialPlateArt
        {
            // The pink series: the pink is the middle of its ramp, the deep its dark end, the pale and the light its lights.
            private static readonly Ink _seriesPink = Ink.Of(253, 150, 185);
            private static readonly Ink _seriesDeep = Ink.Of(250, 103, 152);
            private static readonly Ink _seriesPale = Ink.Of(255, 198, 220);
            private static readonly Ink _seriesLight = Ink.Of(255, 244, 248);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(255, 242, 247);
            private static readonly Ink _textBottom = Ink.Of(255, 186, 213);

            private readonly int _level;
            private readonly Ink _pink;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at III.</summary>
            private readonly Ink _light;

            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Path _rim = new Path();

            public FletchingArt(int level)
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
                _groundTop = Ink.Lerp(Ink.Of(178, 46, 96), Ink.Of(155, 44, 86), tone);
                _groundBottom = Ink.Lerp(Ink.Of(132, 33, 70), Ink.Of(92, 32, 55), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            /// <summary>How deep the nock cuts into the tail at its middle.</summary>
            private float Nock => Space.Compact ? 0.13f : 0.12f;

            /// <summary>The point of the head, past the right end.</summary>
            private float HeadTip => Space.HalfWidth + (Space.Compact ? 0.28f : 0.3f);

            /// <summary>The head's back edge, where its barbs stand.</summary>
            private float HeadBack => Space.HalfWidth - (Space.Compact ? 0.3f : 0.28f);

            /// <summary>How far the barbs reach from the shaft's middle.</summary>
            private float HeadHalf => Space.HalfHeight + (Space.Compact ? 0.13f : 0.11f);

            /// <summary>Where the head's edge crosses the shaft's long side.</summary>
            private float HeadMeet => HeadBack + (HeadTip - HeadBack) * (HeadHalf - Space.HalfHeight) / HeadHalf;

            /// <summary>The head's half-height at <paramref name="x"/>.</summary>
            private float HeadAt(float x) => HeadHalf * (HeadTip - x) / (HeadTip - HeadBack);

            /// <summary>The front root of the <paramref name="i"/>th pair of feathers, from the tail.</summary>
            private float FeatherFront(int i) => -Space.HalfWidth + (Space.Compact ? 0.38f : 0.33f) + i * (Space.Compact ? 0.23f : 0.2f);

            /// <summary>The nocked tail, the shaft's long sides, and the head with its barbs.</summary>
            protected override void Outline(Path path, float grow)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight + grow;
                float back = HeadBack - grow;
                float half = HeadHalf + grow;
                path.Add(-w + Nock - grow, 0f);
                path.Add(-w - grow, h);
                path.Add(back, h);
                path.Add(back, half);
                path.Add(HeadTip + grow * 1.6f, 0f);
                path.Add(back, -half);
                path.Add(back, -h);
                path.Add(-w - grow, -h);
            }

            protected override void Arrange()
            {
                _rim.Clear();
                Outline(_rim, 0f);
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                bool compact = Space.Compact;

                // The shaft and the head as one face, and the barbs past the long sides.
                Path face = m.NewPath();
                face.Add(-w + Nock, 0f);
                face.Add(-w, h);
                face.Add(HeadMeet, h);
                face.Add(HeadTip, 0f);
                face.Add(HeadMeet, -h);
                face.Add(-w, -h);
                m.Fill(face, new Point(0f, 0f), new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                m.Triangle(new Point(HeadBack, h), new Point(HeadBack, HeadHalf), new Point(HeadMeet, h), _groundTop);
                m.Triangle(new Point(HeadBack, -h), new Point(HeadMeet, -h), new Point(HeadBack, -HeadHalf), _groundBottom);

                // The head tinted apart from the shaft toward its point, clear behind the grade.
                Path head = m.NewPath();
                head.Add(HeadBack, HeadHalf);
                head.Add(HeadTip, 0f);
                head.Add(HeadBack, -HeadHalf);
                m.Fill(head, new Point((2f * HeadBack + HeadTip) / 3f, 0f), new VectorMesh.Across(_pink.With(0f), _pink.With(0.16f), Space.HalfWidth - 0.05f, HeadTip));

                // The round of the shaft: a soft sheen down its length from II.
                if (_level >= 2)
                {
                    float left = compact ? -w + Nock : Space.Band;
                    float y = h * 0.74f;
                    Path middle = m.NewPath();
                    middle.Add(left, y);
                    middle.Add(HeadBack, y);
                    for (int edge = -1; edge <= 1; edge += 2)
                    {
                        Path rim = m.NewPath();
                        rim.Add(left, y + edge * 0.1f);
                        rim.Add(HeadBack, y + edge * 0.1f);
                        m.Strip(middle, rim, _pale.With(_level >= 3 ? 0.06f : 0.04f), _pale.With(0f));
                    }
                }

                if (compact) return;

                Path band = m.NewPath();
                band.Add(Space.Band, h);
                band.Add(-w, h);
                band.Add(-w + Nock, 0f);
                band.Add(-w, -h);
                band.Add(Space.Band, -h);
                m.Fill(band, new Point((Space.Band - w) * 0.5f + Nock, 0f), new VectorMesh.Rise(_deep.With(0.16f), _pink.With(0.34f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(_level >= 3 ? 0.75f : 0.5f), _deep.With(0.6f));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                for (int i = 0; i < _level; i++) Feathers(m, i);

                // III: a fine outer line along each long side, from the feathers to the barbs.
                if (_level >= 3)
                {
                    float from = FeatherFront(_level - 1) + (compact ? 0.12f : 0.1f);
                    float to = HeadBack - (compact ? 0.1f : 0.08f);
                    float off = compact ? 0.07f : 0.052f;
                    m.Line(from, h + off, to, h + off, compact ? 0.026f : 0.014f, _pink.With(0.8f));
                    m.Line(from, -h - off, to, -h - off, compact ? 0.026f : 0.014f, _deep.With(0.8f));
                }

                // The one line round the shaft, the nock and the head: flat at I, deep below and pale above from II.
                m.Stroke(_rim, true, compact ? 0.056f : 0.036f, new VectorMesh.Rise(_deep, _pale, -HeadHalf, HeadHalf));

                // From II a sheen along each long side.
                if (_level >= 2)
                {
                    float sheen = compact ? 0.012f : 0.008f;
                    Ink lit = _pale.With(_level >= 3 ? 0.85f : 0.45f);
                    m.Line(-w + 0.04f, h + sheen, HeadBack, h + sheen, compact ? 0.016f : 0.01f, lit);
                    m.Line(-w + 0.04f, -h + sheen, HeadBack, -h + sheen, compact ? 0.016f : 0.01f, lit.Fade(0.6f));
                }

                if (_level < 3) return;
                // III: a stone sat in the nock as on a bowstring, and one on the head past the grade.
                float size = compact ? 0.064f : 0.05f;
                m.Diamond(-w + 0.01f, 0f, size, _pink, _light);
                float stone = w + (compact ? 0.1f : 0.09f);
                if (HeadAt(stone) > size * 1.6f) m.Diamond(stone, 0f, size, _pale, _light);
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: an arrow flicked up and to the right, a pair of feathers for each level.
                m.Place(0f, 0f, PI * 0.25f);
                for (int i = 0; i < _level; i++)
                {
                    float x = -0.2f - 0.12f * (2 - i);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        m.Quad(
                            new Point(x + 0.1f, side * 0.03f),
                            new Point(x, side * 0.17f),
                            new Point(x - 0.07f, side * 0.17f),
                            new Point(x + 0.02f, side * 0.03f),
                            side > 0 ? _pale : _pink);
                    }
                }

                m.Line(-0.46f, 0f, 0.2f, 0f, 0.07f, _pink, _pale);
                m.Triangle(new Point(0.46f, 0f), new Point(0.16f, 0.16f), new Point(0.16f, -0.16f), _pale);
                m.Line(0.18f, 0f, 0.4f, 0f, 0.025f, _light.With(0.8f));
                m.Place(0f, 0f);
            }

            /// <summary>
            /// The <paramref name="i"/>th pair of feathers from the tail, one over and one under the shaft, swept back
            /// from their roots: flat pink at I, deep at the root and pale at the tip from II, lit along the front at III.
            /// </summary>
            private void Feathers(VectorMesh m, int i)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                float front = FeatherFront(i);
                float root = compact ? 0.16f : 0.14f;
                float sweep = compact ? 0.16f : 0.14f;
                float tall = compact ? 0.2f : 0.17f;
                float tip = compact ? 0.09f : 0.08f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float y0 = side * h;
                    float y1 = side * (h + tall);
                    Path vane = m.NewPath();
                    vane.Add(front, y0);
                    vane.Add(front - sweep, y1);
                    vane.Add(front - sweep - tip, side * (h + tall * 0.9f));
                    vane.Add(front - root, y0);
                    var center = new Point(front - (sweep + root) * 0.5f, side * (h + tall * 0.5f));
                    if (side > 0) m.Fill(vane, center, new VectorMesh.Rise(_deep, _pale, y0, y1));
                    else m.Fill(vane, center, new VectorMesh.Rise(_pink, _deep, y1, y0));
                    if (_level >= 3) m.Line(front, y0, front - sweep, y1, 0.012f, _light.With(side > 0 ? 0.85f : 0.45f));
                }
            }
        }
    }
}
