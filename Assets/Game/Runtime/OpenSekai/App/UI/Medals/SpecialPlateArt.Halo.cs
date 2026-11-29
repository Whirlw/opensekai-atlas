using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>后光 (GOLRIOLE): an aureole radiating from behind the band's emblem, I to III.</summary>
        private static SpecialPlateArt Halo(in MedalStep step) => new HaloArt(step.Level);

        /// <summary>
        /// 后光: an aureole. Behind the plate, centred on the band's emblem, a halo ring stands and fine rays
        /// radiate from it, so the ring and the rays show past the plate's left end and above and below the band.
        /// On the home chip, which has no band, the aureole stands behind the plate's left end.
        /// I is flat, in one mid-tone of the gold: one ring, eight short rays, one frame line.
        /// II spreads the gold toward its deep and pale ends: twelve longer rays, long and short, and a fine inner frame line.
        /// III has the full ramp and the white highlights: a second, finer ring, sixteen rays, white-hearted stones set
        /// in the halo and one at the plate's right end. None of them moves.
        /// </summary>
        private sealed class HaloArt : SpecialPlateArt
        {
            // The gold series: the gold is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesGold = Ink.Of(254, 225, 160);
            private static readonly Ink _seriesDeep = Ink.Of(254, 200, 109);
            private static readonly Ink _seriesPale = Ink.Of(255, 238, 196);
            private static readonly Ink _seriesLight = Ink.Of(255, 252, 240);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(255, 249, 230);
            private static readonly Ink _textBottom = Ink.Of(244, 218, 158);

            private readonly int _level;
            private readonly Ink _gold;
            private readonly Ink _deep;
            private readonly Ink _pale;
            private readonly Ink _light;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;

            /// <summary>The aureole's centre: the band's middle, or the plate's left end on the chip.</summary>
            private float _cx;

            public HaloArt(int level)
            {
                _level = Math.Max(1, Math.Min(3, level));
                // How far the gold's range is spread: flat at I, partway at II, the full ramp at III.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.55f : 1f;
                float glint = tone * tone;
                _gold = _seriesGold;
                _deep = Ink.Lerp(_seriesGold, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesGold, _seriesPale, tone);
                _light = Ink.Lerp(_seriesGold, _seriesLight, glint);
                // The face is lifted below III at the same hue: lighter and flatter.
                _groundTop = Ink.Lerp(Ink.Of(173, 123, 36), Ink.Of(154, 109, 30), tone);
                _groundBottom = Ink.Lerp(Ink.Of(126, 89, 23), Ink.Of(102, 71, 17), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            /// <summary>The halo ring's radius around the aureole's centre.</summary>
            private float RingRadius => Space.Compact ? 0.5f : 0.52f;

            /// <summary>How much bolder the aureole's lines are on the chip.</summary>
            private float Weight => Space.Compact ? 1.8f : 1f;

            /// <summary>A plate with round corners.</summary>
            protected override void Outline(Path path, float grow)
            {
                PlateOutline(path, grow, Corner.Round, 0f);
            }

            protected override void Arrange()
            {
                float w = Space.HalfWidth;
                _cx = Space.Compact ? -w + 0.3f : (Space.Band - w) * 0.5f;
            }

            internal override void Ground(VectorMesh m)
            {
                float h = Space.HalfHeight;
                // The aureole first, so the plate covers its middle and it shows only past the plate.
                Aureole(m);

                Path face = m.NewPath();
                PlateOutline(face, 0f, Corner.Round, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact) return;

                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Round, 0f);
                m.Fill(band, new Point(_cx, 0f), new VectorMesh.Rise(_deep.With(0.18f), _gold.With(0.32f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(_level >= 3 ? 0.75f : 0.5f), _deep.With(0.6f));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                float width = compact ? 0.05f : 0.032f;
                // The frame line along the plate's own corners, not the finely divided outline: a vertical ramp needs no more.
                Path rim = m.NewPath();
                PlateOutline(rim, 0f, Corner.Round, 0f);
                if (_level == 1) m.Stroke(rim, true, width, _gold);
                else m.Stroke(rim, true, width, new VectorMesh.Rise(_deep, _pale, -h, h));

                if (_level >= 2)
                {
                    Path inner = m.NewPath();
                    PlateOutline(inner, compact ? -0.06f : -0.04f, Corner.Round, 0f);
                    m.Stroke(inner, true, compact ? 0.018f : 0.01f, _pale.With(_level >= 3 ? 0.7f : 0.45f));
                }

                if (_level >= 3)
                {
                    float x = Space.HalfWidth;
                    float size = compact ? 0.07f : 0.05f;
                    m.Diamond(x, 0f, size, _gold, _light);
                }
            }

            /// <summary>
            /// The halo ring and the rays around it, behind the plate: eight short rays at I, twelve long and short at II,
            /// sixteen and a second ring at III.
            /// </summary>
            private void Aureole(VectorMesh m)
            {
                float r = RingRadius;
                int rays = 4 + 4 * _level;
                // The rays lengthen with each level, most of all on the chip, where they carry the step.
                float reach = _level == 1 ? (Space.Compact ? 0.07f : 0.1f) : _level == 2 ? 0.16f : 0.2f;
                float fine = Weight;
                // On the chip the rays are bolder and keep some light to their tips, so they still read at 36 px.
                float ray = Space.Compact ? fine * 1.3f : fine;
                Ink tip = _gold.With(Space.Compact ? 0.2f : 0f);
                for (int i = 0; i < rays; i++)
                {
                    float angle = TAU * i / rays;
                    bool shortRay = _level >= 2 && i % 2 == 1;
                    float inner = r + 0.035f;
                    float outer = inner + (shortRay ? reach * 0.55f : reach);
                    Point a = Point.Polar(angle, inner);
                    Point b = Point.Polar(angle, outer);
                    Ink root = _level == 1 ? _gold : shortRay ? _gold : _pale;
                    m.Line(_cx + a.X, a.Y, _cx + b.X, b.Y, (shortRay ? 0.012f : 0.018f) * ray, root, tip);
                }

                m.Ring(_cx, 0f, r, 0.022f * fine, _level == 1 ? _gold : _pale);
                if (_level < 3) return;
                m.Ring(_cx, 0f, r - 0.05f * fine, 0.01f * fine, _pale.With(0.75f));
                // Stones set in the halo: at its top and bottom, or at its far left on the chip.
                float size = 0.045f * fine;
                if (Space.Compact)
                {
                    m.Diamond(_cx - r, 0f, size, _gold, _light);
                    return;
                }

                m.Diamond(_cx, r, size, _gold, _light);
                m.Diamond(_cx, -r, size, _gold, _light);
            }
        }
    }
}
