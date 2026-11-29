using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>万键之路 (HIT): a road paved with keycaps along the plate, I to IV.</summary>
        private static SpecialPlateArt Keystrokes(in MedalStep step) => new KeystrokesArt(step.Level);

        /// <summary>
        /// 万键之路: the road of ten thousand keys. A row of keycaps is laid end to end along the plate's lower
        /// edge as a paved road, built on from the left; each level paves more of it, a quarter of the way at I
        /// and the whole length at IV.
        /// Every level uses the same sky blue at the same hue and saturation; only the light and dark range widens.
        /// I is flat: its frame and keys in one mid-tone of the sky, its face lifted and evenly lit.
        /// II paves half the road and gives each key a lighter top face; the frame spreads toward deep and pale.
        /// III paves three quarters, adds a fine inner line and a stone out past each end.
        /// IV paves the whole road with the full ramp: a white glint on each key's face and white-hearted stones.
        /// As the rare level, a press runs along its road, lighting the keys in turn.
        /// </summary>
        private sealed class KeystrokesArt : SpecialPlateArt
        {
            /// <summary>Seconds for one press to run the road and rest.</summary>
            private const float PRESS_PERIOD = 4f;

            /// <summary>The share of the period the press takes to run the road.</summary>
            private const float PRESS_SWEEP = 0.7f;

            // The sky series: the sky is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesSky = Ink.Of(135, 208, 254);
            private static readonly Ink _seriesDeep = Ink.Of(40, 130, 212);
            private static readonly Ink _seriesPale = Ink.Of(196, 236, 255);
            private static readonly Ink _seriesLight = Ink.Of(246, 252, 255);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(238, 249, 255);
            private static readonly Ink _textBottom = Ink.Of(170, 220, 252);

            private readonly int _level;
            private readonly Ink _sky;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at IV.</summary>
            private readonly Ink _light;

            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private float _roadLeft;
            private float _pitch;
            private int _paved;

            public KeystrokesArt(int level)
            {
                _level = Math.Max(1, Math.Min(4, level));
                // How far the sky's range is spread: flat at I, the full ramp at IV.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.4f : _level == 3 ? 0.72f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _sky = _seriesSky;
                _deep = Ink.Lerp(_seriesSky, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesSky, _seriesPale, tone);
                _light = Ink.Lerp(_seriesSky, _seriesLight, glint);
                // The darks are lifted below IV at the same hue and saturation: the face lighter and flatter.
                _groundTop = Ink.Lerp(Ink.Of(39, 106, 161), Ink.Of(30, 82, 128), tone);
                _groundBottom = Ink.Lerp(Ink.Of(28, 82, 132), Ink.Of(13, 43, 76), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            private float KeyHalfHeight => Space.Compact ? Math.Min(0.09f, _pitch * 0.33f) : 0.066f;

            private float KeyHalfWidth => _pitch * 0.36f;

            protected override void Outline(Path path, float grow) => PlateOutline(path, grow, Corner.Round, Space.Radius);

            protected override void Arrange()
            {
                // The road runs the lower edge between the corners, in slots of one key each.
                float w = Space.HalfWidth;
                float end = Space.Radius + (Space.Compact ? 0.04f : 0.03f);
                float length = 2f * (w - end);
                // Narrow plates take smaller keys, so even the thumbnail's road has a few slots to build.
                _pitch = Space.Compact ? Math.Min(0.3f, length / 6f) : 0.26f;
                int slots = Math.Max(4, (int)(length / _pitch));
                _pitch = length / slots;
                _roadLeft = -w + end;
                // A quarter of the road is paved at I, the whole of it at IV.
                _paved = _level >= 4 ? slots : Math.Max(1, (int)Math.Ceiling(slots * 0.25f * _level - 0.01f));
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                PlateOutline(face, 0f, Corner.Round, Space.Radius);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact) return;

                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Round, Space.Radius);
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.16f), _sky.With(0.32f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(0.6f), _deep.With(0.5f));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                // The frame: one flat sky line at I, spread from deep below to pale above as the levels rise.
                // It stops where the road is paved: there the keys are the lower edge.
                float paved = KeyX(_paved - 1) + KeyHalfWidth + (compact ? 0.03f : 0.02f);
                float start = KeyX(0) - KeyHalfWidth - (compact ? 0.03f : 0.02f);
                Path frame = m.NewPath();
                Border(frame, 0f, paved, start);
                m.Stroke(frame, false, compact ? 0.05f : 0.032f, new VectorMesh.Rise(_deep, _pale, -h, h));
                if (_level >= 3)
                {
                    // A fine inner line from III, the road's inner kerb along the bottom.
                    Path inner = m.NewPath();
                    Border(inner, compact ? 0.075f : 0.055f, 0f, -w);
                    m.Stroke(inner, true, compact ? 0.02f : 0.012f, _sky.With(0.5f));
                }

                // The road of keys along the lower edge.
                for (int i = 0; i < _paved; i++) Keycap(m, KeyX(i), -h);

                if (_level < 3) return;
                // A stone out past each end; white-hearted at IV.
                float stone = w + (compact ? 0.1f : 0.08f);
                for (int side = -1; side <= 1; side += 2)
                {
                    m.Diamond(side * stone, 0f, compact ? 0.065f : 0.05f, _sky, _level >= 4 ? _light : default);
                }
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                // A press runs the road from its start, lighting each key as it passes and fading behind it.
                float phase = time / PRESS_PERIOD;
                phase = (phase - (float)Math.Floor(phase)) / PRESS_SWEEP;
                if (phase >= 1f) return;
                float fade = _pitch * 3f;
                float head = VectorMesh.Mix(_roadLeft, KeyX(_paved - 1) + fade, phase);
                float hw = KeyHalfWidth;
                float hh = KeyHalfHeight;
                float y = -Space.HalfHeight;
                for (int i = 0; i < _paved; i++)
                {
                    float behind = head - KeyX(i);
                    if (behind < 0f || behind > fade) continue;
                    float lit = 1f - behind / fade;
                    Cap(m, KeyX(i), y, hw, hh, new VectorMesh.Solid(_light.With(0.9f * lit)));
                }
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: one keycap seen from the front, its skirt widening to the base,
                // with a dot on its top face for each level.
                m.Quad(new Point(-0.4f, -0.36f), new Point(0.4f, -0.36f), new Point(0.32f, 0.36f), new Point(-0.32f, 0.36f), _deep.With(0.75f));
                Cap(m, 0f, 0.08f, 0.26f, 0.25f, new VectorMesh.Rise(_sky, _pale, -0.17f, 0.33f), 4);
                m.Line(-0.36f, -0.36f, 0.36f, -0.36f, 0.04f, _sky);
                if (_level >= 4) m.Line(-0.15f, 0.27f, 0.15f, 0.27f, 0.03f, _light);
                for (int i = 0; i < _level; i++)
                {
                    float x = (i - (_level - 1) * 0.5f) * 0.12f;
                    m.Dot(x, 0.06f, 0.035f, _deep);
                }
            }

            /// <summary>
            /// The plate's rounded edge, <paramref name="inset"/> in from it, run as one line from <paramref name="from"/>
            /// on the lower edge out right, over the top and back along the lower edge to <paramref name="to"/>.
            /// </summary>
            private void Border(Path path, float inset, float from, float to)
            {
                float hw = Space.HalfWidth - inset;
                float hh = Space.HalfHeight - inset;
                float r = Math.Max(0.01f, Space.Radius - inset);
                // The straight ends are only added where they reach past the corners, so no end doubles back.
                if (from < hw - r - 0.005f) path.Add(from, -hh);
                path.Arc(hw - r, -hh + r, r, r, -PI * 0.5f, 0f, 5);
                path.Arc(hw - r, hh - r, r, r, 0f, PI * 0.5f, 5);
                path.Arc(-hw + r, hh - r, r, r, PI * 0.5f, PI, 5);
                path.Arc(-hw + r, -hh + r, r, r, PI, PI * 1.5f, 5);
                if (to > -hw + r + 0.005f) path.Add(to, -hh);
            }

            private float KeyX(int index) => _roadLeft + (index + 0.5f) * _pitch;

            /// <summary>
            /// One keycap of the road on the edge at <paramref name="y"/>: a flat sky key in a dark rim at I;
            /// from II a lighter top face, at IV a white glint across it.
            /// </summary>
            private void Keycap(VectorMesh m, float x, float y)
            {
                float hw = KeyHalfWidth;
                float hh = KeyHalfHeight;
                Cap(m, x, y, hw, hh, new VectorMesh.Solid(_deep));
                if (_level < 2) return;
                float top = y + hh * 0.2f;
                Cap(m, x, top, hw * 0.7f, hh * 0.64f, new VectorMesh.Rise(_sky, _pale, top - hh * 0.64f, top + hh * 0.64f));
                if (_level >= 4) m.Line(x - hw * 0.4f, top + hh * 0.36f, x + hw * 0.4f, top + hh * 0.36f, Space.Compact ? 0.014f : 0.009f, _light.With(0.85f));
            }

            /// <summary>A rounded rectangle cut from few points, <paramref name="steps"/> to a corner; lighter than a box.</summary>
            private static void Cap<T>(VectorMesh m, float x, float y, float hw, float hh, in T shade, int steps = 1) where T : struct, VectorMesh.IShade
            {
                float r = Math.Min(hw, hh) * 0.4f;
                Path path = m.NewPath();
                path.Arc(x + hw - r, y + hh - r, r, r, 0f, PI * 0.5f, steps);
                path.Arc(x - hw + r, y + hh - r, r, r, PI * 0.5f, PI, steps);
                path.Arc(x - hw + r, y - hh + r, r, r, PI, PI * 1.5f, steps);
                path.Arc(x + hw - r, y - hh + r, r, r, PI * 1.5f, TAU, steps);
                m.Fill(path, new Point(x, y), shade);
            }
        }
    }
}
