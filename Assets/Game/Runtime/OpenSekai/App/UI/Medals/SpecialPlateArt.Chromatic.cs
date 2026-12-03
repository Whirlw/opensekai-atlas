using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>半音阶 (STAIR): an indigo plate whose top edge climbs to the right in steps, I to IV.</summary>
        private static SpecialPlateArt Chromatic(in MedalStep step) => new ChromaticArt(step.Level, step.Rare);

        /// <summary>
        /// 半音阶: full combos in a row, each chart a level higher. The plate's top edge climbs to the right in
        /// even steps, one step for each chart in the run, and the top step's riser runs down the plate as the
        /// grade's divider, so the grade stands on the landing.
        /// Every level uses the same indigo at the same hue and saturation; only the light and dark range widens.
        /// I is flat: three steps, one frame line in a single mid-tone, the face lifted and evenly lit.
        /// II has four steps, the frame shading from deep to pale as it climbs, and each step lit as a block.
        /// III has five steps and a fine inner line along the frame.
        /// IV has six steps, the full ramp with white, and a stone at each end and (past the chip) on the landing; as the rare
        /// level, a light climbs the steps.
        /// </summary>
        private sealed class ChromaticArt : SpecialPlateArt
        {
            private const int MAX_STEPS = 6;

            /// <summary>Seconds for the light to climb the stair once.</summary>
            private const float CLIMB_PERIOD = 4f;

            // The indigo series: the indigo is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesIndigo = Ink.Of(156, 165, 253);
            private static readonly Ink _seriesDeep = Ink.Of(95, 111, 249);
            private static readonly Ink _seriesPale = Ink.Of(206, 210, 255);
            private static readonly Ink _seriesLight = Ink.Of(246, 247, 255);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(242, 243, 255);
            private static readonly Ink _textBottom = Ink.Of(184, 190, 255);

            private readonly int _level;
            private readonly int _steps;
            private readonly bool _rare;
            private readonly Ink _indigo;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at IV.</summary>
            private readonly Ink _light;

            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly float[] _stairX = new float[MAX_STEPS * 2 + 2];
            private readonly float[] _stairY = new float[MAX_STEPS * 2 + 2];

            public ChromaticArt(int level, bool rare)
            {
                _level = Math.Max(1, Math.Min(4, level));
                _steps = _level + 2;
                _rare = rare;
                // How far the indigo's range is spread: flat at I, the full ramp at IV.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.4f : _level == 3 ? 0.72f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _indigo = _seriesIndigo;
                _deep = Ink.Lerp(_seriesIndigo, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesIndigo, _seriesPale, tone);
                _light = Ink.Lerp(_seriesIndigo, _seriesLight, glint);
                // The face is lifted below IV at the same hue and saturation: lighter and flatter, most at I.
                _groundTop = Ink.Lerp(Ink.Of(69, 73, 189), Ink.Of(56, 58, 143), tone);
                _groundBottom = Ink.Lerp(Ink.Of(48, 49, 148), Ink.Of(34, 34, 86), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>How much each step rises.</summary>
            private float StepRise => Space.Compact ? 0.06f : 0.055f;

            /// <summary>How wide each step's tread is.</summary>
            private float Tread => Space.Compact ? 0.22f : 0.26f;

            private float FrameWidth => Space.Compact ? 0.055f : 0.03f;

            private float Corner => Math.Max(0.02f, Math.Min(Space.Radius, 0.12f));

            /// <summary>The landing's height: the top edge over the grade.</summary>
            private float Landing => Space.HalfHeight + _steps * StepRise;

            /// <summary>Where the fan that fills the stepped face is centered: on the landing, so it sees every step.</summary>
            private float FanX => (Riser(_steps - 1) + Space.HalfWidth) * 0.5f;

            /// <summary>The stepped plate: the top edge climbs a riser at each step and ends on the landing.</summary>
            protected override void Outline(Path path, float grow)
            {
                float w = Space.HalfWidth + grow;
                float h = Space.HalfHeight + grow;
                float r = Math.Max(0.01f, Corner + grow);
                float rise = StepRise;
                path.Add(-w, 0f);
                path.Arc(-w + r, h - r, r, r, PI, PI * 0.5f, 6);
                for (int i = 0; i < _steps; i++)
                {
                    // A step offsets outward as a whole: its riser out to the left, its tread up.
                    float x = Riser(i) - grow;
                    path.Add(x, h + i * rise);
                    path.Add(x, h + (i + 1) * rise);
                }

                float top = h + _steps * rise;
                path.Arc(w - r, top - r, r, r, PI * 0.5f, 0f, 6);
                path.Arc(w - r, -h + r, r, r, 0f, -PI * 0.5f, 6);
                path.Arc(-w + r, -h + r, r, r, -PI * 0.5f, -PI, 6);
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                Outline(face, 0f);
                m.Fill(face, new Point(FanX, 0f), new VectorMesh.Rise(_groundBottom, _groundTop, -h, Landing));
                if (_level >= 2) Blocks(m);
                if (Space.Compact) return;

                float r = Corner;
                Path band = m.NewPath();
                band.Add(Space.Band, h);
                band.Arc(-w + r, h - r, r, r, PI * 0.5f, PI, 6);
                band.Arc(-w + r, -h + r, r, r, PI, PI * 1.5f, 6);
                band.Add(Space.Band, -h);
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.18f), _indigo.With(0.32f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(_level >= 4 ? 0.75f : 0.5f), _deep.With(0.6f));
            }

            internal override void Frame(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float width = FrameWidth;
                float inset = width * 0.5f;
                Path line = m.NewPath();
                Outline(line, -inset);
                // The frame: one flat indigo at I, from II deep at the foot of the stair and pale at its top.
                if (_level == 1) m.Stroke(line, true, width, _indigo);
                else m.Stroke(line, true, width, new VectorMesh.Across(_deep, _pale, -w, w));

                // The grade's divider: the top step's riser carried down to the foot of the plate.
                if (HasGrade)
                {
                    float x = Riser(_steps - 1) + inset;
                    float y = h + (_steps - 1) * StepRise - inset;
                    m.Line(x, y, x, -h + inset, width * 0.85f, _level == 1 ? _indigo : _pale, _level == 1 ? _indigo : _deep);
                }

                // A fine inner line along the frame from III.
                if (_level >= 3)
                {
                    float gap = Space.Compact ? 0.075f : 0.05f;
                    Path inner = m.NewPath();
                    Outline(inner, -inset - gap);
                    m.Stroke(inner, true, Space.Compact ? 0.022f : 0.012f, _indigo.With(0.6f));
                }

                // A stone at each end and on the landing at IV.
                if (_level >= 4)
                {
                    float size = Space.Compact ? 0.075f : 0.055f;
                    m.Diamond(-w + inset, 0f, size, _indigo, _light);
                    m.Diamond(w - inset, 0f, size, _indigo, _light);
                    if (!Space.Compact) m.Diamond(FanX, Landing - inset, size, _pale, _light);
                }
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                if (!_rare) return;
                // A light climbs the stair, riser by riser, then fades on the landing.
                float phase = time / CLIMB_PERIOD - (float)Math.Floor(time / CLIMB_PERIOD);
                int count = BuildStair();
                float total = 0f;
                for (int i = 1; i < count; i++) total += Distance(i);
                float length = total * 0.22f;
                float head = VectorMesh.Mix(0f, total + length * 0.2f, VectorMesh.Smooth(0f, 0.82f, phase));
                float fade = VectorMesh.Smooth(0f, 0.06f, phase) * (1f - VectorMesh.Smooth(0.8f, 0.97f, phase));
                if (fade <= 0f) return;

                // Each step lights as the light reaches its riser, then dims behind it, as a scale played upward.
                float h = Space.HalfHeight;
                float reached = Distance(1);
                for (int i = 0; i < _steps; i++)
                {
                    float past = head - reached;
                    reached += Distance(2 + 2 * i) + Distance(3 + 2 * i);
                    if (past <= 0f) continue;
                    float lit = VectorMesh.Smooth(0f, total * 0.03f, past) * (1f - VectorMesh.Smooth(0f, total * 0.32f, past)) * fade;
                    if (lit <= 0.01f) continue;
                    float top = h + (i + 1) * StepRise;
                    Path block = m.NewPath();
                    Point center = BlockPath(block, i);
                    m.Fill(block, center, new VectorMesh.Rise(_pale.With(0.05f * lit), _light.With(0.55f * lit), h, top));
                }

                Path comet = m.NewPath();
                Section(comet, count, head - length, Math.Min(head, total));
                if (comet.Count < 2) return;
                m.Stroke(comet, false, FrameWidth * 1.7f, new VectorMesh.Ramp(_pale.With(0f), _light.With(fade)));
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: a stair of as many steps as the level's run, climbing to the right.
                float step = 0.8f / _steps;
                Path stair = new Path();
                stair.Add(-0.4f, -0.4f);
                for (int i = 0; i < _steps; i++)
                {
                    float x = -0.4f + i * step;
                    stair.Add(x, -0.4f + (i + 1) * step);
                    stair.Add(x + step, -0.4f + (i + 1) * step);
                }

                stair.Add(0.4f, -0.4f);
                m.Fill(stair, new Point(0.38f, -0.38f), new VectorMesh.Rise(_deep.With(0.5f), _indigo.With(0.7f), -0.4f, 0.4f));
                for (int i = 0; i < _steps; i++)
                {
                    float x = -0.4f + i * step;
                    float y = -0.4f + (i + 1) * step;
                    m.Line(x, y, x + step, y, 0.05f, _pale);
                }

                if (_level >= 4) m.Diamond(0.4f - step * 0.5f, 0.46f, 0.07f, _light, default);
            }

            /// <summary>The x of the riser up to step <paramref name="i"/>; the top one stands on the grade's divider.</summary>
            private float Riser(int i)
            {
                float last = HasGrade ? Space.Grade : Space.HalfWidth - Tread * 1.4f;
                return last - (_steps - 1 - i) * Tread;
            }

            /// <summary>
            /// Each step lit as a block from the face's top edge up to its tread, lighter the higher it stands.
            /// </summary>
            private void Blocks(VectorMesh m)
            {
                float h = Space.HalfHeight;
                for (int i = 0; i < _steps; i++)
                {
                    float top = h + (i + 1) * StepRise;
                    Path block = m.NewPath();
                    Point center = BlockPath(block, i);
                    float share = (i + 1f) / _steps;
                    var shade = new VectorMesh.Rise(_indigo.With(0.12f), _pale.With(0.18f + 0.3f * share), h, top);
                    m.Fill(block, center, shade);
                }

                // A joint under each riser, so each step reads as a key of its own.
                float joint = Space.Compact ? 0.02f : 0.012f;
                Ink seam = _groundBottom.With(0.85f);
                for (int i = 1; i < _steps; i++)
                {
                    float x = Riser(i);
                    m.Line(x, h, x, h + i * StepRise - FrameWidth * 0.5f, joint, seam);
                }
            }

            /// <summary>Step <paramref name="i"/> as a block from the face's top edge up to its tread; returns its middle.</summary>
            private Point BlockPath(Path block, int i)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float r = Corner;
                float x0 = Riser(i);
                float top = h + (i + 1) * StepRise;
                bool last = i == _steps - 1;
                float x1 = last ? w : Riser(i + 1);
                block.Add(x0, h);
                block.Add(x0, top);
                if (last)
                {
                    block.Arc(w - r, top - r, r, r, PI * 0.5f, 0f, 4);
                    block.Add(w, h);
                }
                else
                {
                    block.Add(x1, top);
                    block.Add(x1, h);
                }

                return new Point((x0 + x1) * 0.5f, (h + top) * 0.5f);
            }

            /// <summary>The stair along the inside of the frame, from the foot of the first riser to the landing.</summary>
            private int BuildStair()
            {
                float inset = FrameWidth * 0.5f;
                float h = Space.HalfHeight - inset;
                float rise = StepRise;
                int count = 0;
                _stairX[count] = Riser(0) - Tread;
                _stairY[count++] = h;
                for (int i = 0; i < _steps; i++)
                {
                    float x = Riser(i) + inset;
                    _stairX[count] = x;
                    _stairY[count++] = h + i * rise;
                    _stairX[count] = x;
                    _stairY[count++] = h + (i + 1) * rise;
                }

                _stairX[count] = Space.HalfWidth - Corner;
                _stairY[count++] = h + _steps * rise;
                return count;
            }

            private float Distance(int i)
            {
                float dx = _stairX[i] - _stairX[i - 1];
                float dy = _stairY[i] - _stairY[i - 1];
                return (float)Math.Sqrt(dx * dx + dy * dy);
            }

            /// <summary>The part of the stair from <paramref name="from"/> to <paramref name="to"/> along it.</summary>
            private void Section(Path path, int count, float from, float to)
            {
                from = Math.Max(0f, from);
                if (to <= from) return;
                float walked = 0f;
                for (int i = 1; i < count; i++)
                {
                    float span = Distance(i);
                    float start = walked;
                    float end = walked + span;
                    walked = end;
                    if (end < from || span <= 0f) continue;
                    if (start > to) break;
                    float a = Math.Max(0f, (from - start) / span);
                    float b = Math.Min(1f, (to - start) / span);
                    if (path.Count == 0) path.Add(VectorMesh.Mix(_stairX[i - 1], _stairX[i], a), VectorMesh.Mix(_stairY[i - 1], _stairY[i], a));
                    path.Add(VectorMesh.Mix(_stairX[i - 1], _stairX[i], b), VectorMesh.Mix(_stairY[i - 1], _stairY[i], b));
                }
            }
        }
    }
}
