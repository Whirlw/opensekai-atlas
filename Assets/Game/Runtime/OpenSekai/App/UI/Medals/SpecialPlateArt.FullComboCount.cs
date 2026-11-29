using System;
using OpenSekai.App.Library;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        private static SpecialPlateArt FullComboCount(in MedalStep step) => new ComboRingArt(step.Rise);

        /// <summary>
        /// 全连达人: FULL COMBO as a ring that closes without a gap. The band is a round medallion that
        /// breaks out of the plate's top and bottom, one line runs round the medallion and the plate
        /// alike, the medallion carries a mark per chart the medal asks for, and before the grade stands
        /// a closed ring per level; a chip is a loop with a small ring on its left end. Grade I is just
        /// that, in one flat mid-tone of the series' bronze on a lifted, flatter brown face, with no ramp
        /// and no highlights. Each grade opens the metal's ramp a step toward deep bronze below and bright
        /// brass and champagne above, and adds one thing: a second, outer line (II), a diamond at either
        /// end and on the emblem (III), a diamond over and under the medallion with the first pale hearts
        /// (IV), and paired end diamonds with white hearts (V). On the rare one a light runs round the
        /// medallion, and nothing else moves.
        /// </summary>
        private sealed class ComboRingArt : SpecialPlateArt
        {
            private const float RING = 0.54f;
            private const float KNOB = 0.25f;
            private const float GAP = 0.1f;
            private const float LAP = 4f;

            private static readonly Ink _white = Ink.Of(255, 250, 236);

            /// <summary>The rings' radii, from the one next to the grade outward.</summary>
            private static readonly float[] _sizes = { 0.135f, 0.105f, 0.09f, 0.08f, 0.072f };

            private readonly float[] _seals = new float[5];
            private readonly Ink _light;
            private readonly Ink _metal;
            private readonly Ink _deep;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Ink _discTop;
            private readonly Ink _discBottom;
            private readonly Ink _textTop;
            private readonly Ink _textBottom;
            private int _sealCount;
            private float _sealZoom;
            private int _marks;

            /// <summary>
            /// Every grade uses the same bronze, brass and brown. Grade I flattens the metal to one mid-tone of
            /// grade V's ramp and lifts the face's dark end; each grade opens the deep-to-light ramp a step, the
            /// pale end last, until grade V's full contrast.
            /// </summary>
            internal ComboRingArt(float rise)
            {
                float shine = rise * rise;
                var flat = Ink.Of(228, 178, 104);
                _light = Ink.Lerp(flat, Ink.Of(255, 234, 192), shine);
                _metal = Ink.Lerp(flat, Ink.Of(238, 188, 110), rise);
                _deep = Ink.Lerp(flat, Ink.Of(190, 122, 52), rise);
                _groundTop = Ink.Lerp(Ink.Of(96, 70, 48), Ink.Of(62, 45, 31), rise);
                _groundBottom = Ink.Lerp(Ink.Of(72, 52, 35), Ink.Of(22, 15, 10), rise);
                _discTop = Ink.Lerp(Ink.Of(114, 79, 46), Ink.Of(96, 66, 38), rise);
                _discBottom = Ink.Lerp(Ink.Of(80, 56, 33), Ink.Of(30, 21, 13), rise);
                _textTop = Ink.Of(255, 244, 218);
                _textBottom = Ink.Of(250, 202, 128);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            private int Level => Step.Level;

            /// <summary>Diamond hearts: none below IV, pale on IV, white on V.</summary>
            private Ink Heart => Level >= 5 ? _white : Level == 4 ? _light : default;

            /// <summary>The medallion's middle, in the band; on a chip, the small ring's, on its left end.</summary>
            private float HubX => Space.Compact ? -Space.HalfWidth - 0.02f : (Space.Band - Space.HalfWidth) * 0.5f;

            private float Ring => Space.Compact ? KNOB : RING;

            private VectorMesh.Rise Metal => new VectorMesh.Rise(_deep, _light, -Space.HalfHeight - 0.1f, Space.HalfHeight + 0.16f);

            protected override void Outline(Path path, float grow)
            {
                if (Space.Compact)
                {
                    ChipOutline(path, grow);
                    return;
                }

                float w = Space.HalfWidth + grow;
                float h = Space.HalfHeight + grow;
                float r = Space.Radius + grow;
                float ring = RING + grow;
                float meet = Meet(grow);
                path.Arc(HubX, 0f, ring, ring, PI, meet, 18);
                path.Arc(w - r, h - r, r, r, PI * 0.5f, 0f, 8);
                path.Arc(w - r, -h + r, r, r, 0f, -PI * 0.5f, 8);
                path.Arc(HubX, 0f, ring, ring, -meet, -PI, 18, false);
            }

            protected override void Arrange()
            {
                // One mark per chart, as many as the ring has room for.
                _marks = Math.Clamp(AchievementGoals.Find(FaceId)?.Target ?? Level, 1, 60);
                // The rings before the grade, closer together and smaller when the room is short.
                _sealCount = 0;
                if (Space.Compact) return;
                int count = Math.Min(Level, _sizes.Length);
                float needed = (count - 1) * GAP;
                for (int i = 0; i < count; i++) needed += _sizes[i] * 2f;
                float right = Space.Grade - 0.12f;
                _sealZoom = Math.Min(1.15f, (right - Space.TextEnd - 0.18f) / needed);
                if (_sealZoom < 0.45f) return;
                _sealCount = count;
                float x = right;
                for (int i = 0; i < count; i++)
                {
                    _seals[i] = x - _sizes[i] * _sealZoom;
                    x -= (_sizes[i] * 2f + GAP) * _sealZoom;
                }
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                var sky = new VectorMesh.Rise(_groundBottom, _groundTop, -h, h);
                var disc = new VectorMesh.Rise(_discBottom, _discTop, -Ring, Ring);
                // A soft sheen in the medallion only on the polished grades.
                float sheen = Level >= 5 ? 0.16f : Level == 4 ? 0.08f : 0f;
                if (Space.Compact)
                {
                    m.Box(0f, 0f, w, h, h, sky);
                    m.Box(HubX, 0f, KNOB, KNOB, KNOB, disc);
                    return;
                }

                m.Box(0f, 0f, w, h, Space.Radius, sky);
                for (int i = 0; i < _sealCount; i++) Seal(m, _seals[i], _sizes[i] * _sealZoom, i == 0);
                m.Box(HubX, 0f, RING, RING, RING, disc);
                if (sheen > 0f) m.Glow(HubX, 0.05f, RING * 0.9f, RING * 0.9f, _metal.With(sheen));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float outer = compact ? 0.09f : 0.062f;
                float main = compact ? -0.02f : -0.016f;
                float width = compact ? 0.05f : 0.04f;
                Ink heart = Heart;
                Path path;
                if (!compact) Marks(m);

                // II: a second line outside the first.
                if (Level >= 2)
                {
                    path = m.NewPath();
                    Outline(path, outer);
                    m.Stroke(path, true, compact ? 0.024f : 0.016f, _metal.With(0.8f));
                }

                // The line itself, round the plate and the medallion as one; the medallion closes across the face.
                path = m.NewPath();
                Outline(path, main);
                m.Stroke(path, true, compact ? 0.062f : width, Metal);
                float ring = Ring + main;
                float meet = Meet(main);
                path = m.NewPath();
                path.Arc(HubX, 0f, ring, ring, meet, -meet, 14);
                m.Stroke(path, false, width, Metal);

                float spread = Level >= 2 ? outer : 0f;
                float reach = Ring + spread;
                if (compact) m.Diamond(HubX, 0f, 0.08f, _light, heart);

                // III: a diamond at either end, a pair on V; a chip has room on its right end only.
                if (Level >= 3)
                {
                    int ends = Level >= 5 ? 2 : 1;
                    EndDiamonds(m, Space.HalfWidth + spread, 1f, _metal, heart, ends);
                    if (!compact) EndDiamonds(m, HubX - reach, -1f, _metal, heart, ends);
                }

                // IV: a diamond over and under the medallion.
                if (Level >= 4)
                {
                    m.Diamond(HubX, reach, compact ? 0.09f : 0.075f, _light, heart);
                    m.Diamond(HubX, -reach, compact ? 0.075f : 0.06f, _metal, heart);
                }
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                // One light round the medallion, clockwise from the top, a lap every few seconds.
                bool compact = Space.Compact;
                float at = VectorMesh.Cycle(time, LAP);
                float ring = Ring + (compact ? -0.02f : -0.016f);
                Path path = m.NewPath();
                path.Arc(HubX, 0f, ring, ring, PI * 0.5f, PI * 0.5f - TAU, compact ? 32 : 64, false);
                m.Stroke(path, true, compact ? 0.07f : 0.056f, new VectorMesh.Comet(_white, _light, at, 0.32f, true));
            }

            internal override void Emblem(VectorMesh m)
            {
                Ink heart = Heart;
                Path path = m.NewPath();
                path.Arc(0f, 0f, 0.34f, 0.34f, 0f, TAU, 48, false);
                m.Stroke(path, true, 0.08f, new VectorMesh.Rise(_deep, _light, -0.42f, 0.42f));
                if (Level >= 3)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Point node = Point.Polar(i * PI * 0.5f, 0.34f);
                        m.Diamond(node.X, node.Y, 0.12f, i == 1 ? _light : _metal, heart);
                    }
                }

                m.Diamond(0f, 0f, 0.13f, _light, default);
            }

            /// <summary>Where the medallion's line grown by <paramref name="grow"/> meets the plate's long sides, or the chip's round end.</summary>
            private float Meet(float grow)
            {
                if (!Space.Compact) return (float)Math.Asin(Math.Min(1f, (Space.HalfHeight + grow) / (RING + grow)));
                ChipJoin(grow, out float onKnob, out _);
                return onKnob;
            }

            /// <summary>A loop with round ends, and a small ring on its left end that the line runs round.</summary>
            private void ChipOutline(Path path, float grow)
            {
                float h = Space.HalfHeight;
                float end = h + grow;
                float knob = KNOB + grow;
                float left = -Space.HalfWidth + h;
                ChipJoin(grow, out float onKnob, out float onEnd);
                path.Arc(HubX, 0f, knob, knob, PI, onKnob, 10, false);
                path.Arc(left, 0f, end, end, onEnd, PI * 0.5f, 6);
                path.Arc(Space.HalfWidth - h, 0f, end, end, PI * 0.5f, -PI * 0.5f, 16);
                path.Arc(left, 0f, end, end, -PI * 0.5f, -onEnd, 6, false);
                path.Arc(HubX, 0f, knob, knob, -onKnob, -PI, 10, false);
            }

            /// <summary>Where a chip's small ring and its round left end cross, as an angle round each.</summary>
            private void ChipJoin(float grow, out float onKnob, out float onEnd)
            {
                float end = Space.HalfHeight + grow;
                float knob = KNOB + grow;
                float apart = -Space.HalfWidth + Space.HalfHeight - HubX;
                float along = (apart * apart + knob * knob - end * end) / (2f * apart);
                float up = (float)Math.Sqrt(Math.Max(0f, knob * knob - along * along));
                onKnob = (float)Math.Atan2(up, along);
                onEnd = (float)Math.Atan2(up, along - apart);
            }

            /// <summary>One closed ring before the grade; the one next to the grade holds a dot, a diamond from IV.</summary>
            private void Seal(VectorMesh m, float x, float radius, bool nearest)
            {
                Path path = m.NewPath();
                path.Arc(x, 0f, radius, radius, 0f, TAU, 24, false);
                m.Stroke(path, true, 0.026f * _sealZoom, new VectorMesh.Rise(_deep, _light, -radius, radius));
                if (!nearest) return;
                if (Level >= 4) m.Diamond(x, 0f, radius * 0.4f, _light, Heart);
                else m.Dot(x, 0f, radius * 0.22f, _metal);
            }

            /// <summary>Inside the medallion's line, a mark per chart, the first at the top.</summary>
            private void Marks(VectorMesh m)
            {
                for (int i = 0; i < _marks; i++)
                {
                    float angle = PI * 0.5f - i * TAU / _marks;
                    Point at = Point.Polar(angle, RING - 0.058f);
                    m.Place(HubX + at.X, at.Y, angle - PI * 0.5f);
                    m.Kite(0f, 0f, 0.011f, 0.02f, 0.02f, i == 0 ? _light : _metal.With(0.85f));
                }

                m.Place(0f, 0f);
            }
        }
    }
}
