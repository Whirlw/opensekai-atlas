using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>The largest of the four builds the limit plates were first drawn with; α uses it.</summary>
        private const int LIMIT_BUILD = 4;

        /// <summary>
        /// 皆传 FCLVL 11 to 14, four drawings of their own: α the line at the limit, one great summit;
        /// ω past the limit (<see cref="OverlimitFullCombo"/>); then a star (<see cref="StarFullCombo"/>)
        /// and a tear in the screen (<see cref="CorruptFullCombo"/>).
        /// </summary>
        private static SpecialPlateArt LimitFullCombo(in MedalStep step) => step.Number switch
        {
            12 => OverlimitFullCombo(step),
            13 => StarFullCombo(step),
            14 => CorruptFullCombo(step),
            _ => new LimitFullComboArt(LIMIT_BUILD),
        };

        /// <summary>
        /// 真·皆传 APLVL 11 to 14, four drawings of their own: α the crystal at the limit, one great
        /// stone; ω past the limit (<see cref="OverlimitAllPerfect"/>); then a galaxy
        /// (<see cref="GalaxyAllPerfect"/>) and a tear in the screen (<see cref="CorruptAllPerfect"/>).
        /// </summary>
        private static SpecialPlateArt LimitAllPerfect(in MedalStep step) => step.Number switch
        {
            12 => OverlimitAllPerfect(step),
            13 => GalaxyAllPerfect(step),
            14 => CorruptAllPerfect(step),
            _ => new LimitAllPerfectArt(LIMIT_BUILD),
        };

        /// <summary>
        /// 皆传 α: what the unbroken golden line becomes at the limit of play. The peaks of VII to X
        /// gather into one great summit that stands far out of the top with a star on its tip, and the
        /// line itself is doubled by a white-hot core. The summit stands among shoulders and two more
        /// peaks, with a summit and peaks hanging under the plate, long points leaving both ends, three
        /// outer lines, and a second range behind the one on the face. Two lights leave the foot of the
        /// plate, climb both sides and meet on the summit, which bursts; embers rise beside it, and a
        /// light crosses the range on the face. Builds 1 to 3 are smaller steps from when the plate
        /// spanned α to δ; α draws build <see cref="LIMIT_BUILD"/>. Pairs with
        /// <see cref="LimitAllPerfectArt"/>, which has the same build in crystal.
        /// </summary>
        private class LimitFullComboArt : SpecialPlateArt
        {
            private const float LAP = 5.2f;
            private const float EMBER = 2.8f;
            private const float BASE = -0.25f;
            private const int DISC_STEPS = 144;

            private readonly Ink _top;
            private readonly Ink _deep;
            private readonly Ink _gold;
            private readonly Ink _white;
            private readonly Ink _ember;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Ink _textBottom;

            private readonly int _rank;
            private readonly Path _trace = new Path();
            private readonly Path _back = new Path();
            private readonly float[] _tips = new float[5];
            private readonly Peak[] _discPeaks;
            private Peak[] _peaks = Array.Empty<Peak>();
            private Peak[] _under = Array.Empty<Peak>();
            private Peak[] _range = Array.Empty<Peak>();

            internal LimitFullComboArt(int rank)
                : this(rank, Ink.Of(255, 244, 200), Ink.Of(255, 160, 70), Ink.Of(255, 208, 124), Ink.Of(255, 253, 242),
                    Ink.Of(255, 122, 72), Ink.Of(56, 46, 84), Ink.Of(19, 15, 34), Ink.Of(255, 204, 122))
            {
            }

            /// <summary>The same plate in other colors, for a drawing that builds on it (ω).</summary>
            protected LimitFullComboArt(int rank, Ink top, Ink deep, Ink gold, Ink white, Ink ember, Ink groundTop, Ink groundBottom,
                Ink textBottom)
            {
                _rank = rank;
                _top = top;
                _deep = deep;
                _gold = gold;
                _white = white;
                _ember = ember;
                _groundTop = groundTop;
                _groundBottom = groundBottom;
                _textBottom = textBottom;
                _discPeaks = DiscPeaks();
            }

            internal override Ink TextTop => _top;

            internal override Ink TextBottom => _textBottom;

            internal override bool HasDisc => true;

            internal override bool Animated => true;

            /// <summary>How far outside the plate its first outer line runs.</summary>
            protected float Outer => Space.Compact ? 0.09f : 0.062f;

            /// <summary>The peaks along the top, the summit in the middle.</summary>
            protected Peak[] Crown => _peaks;

            /// <summary>The peaks under the plate.</summary>
            protected Peak[] Pendants => _under;

            private float Lap => 4f * (Space.HalfWidth + Space.HalfHeight);

            protected override void Outline(Path path, float grow)
            {
                _peaks = TopPeaks();
                _under = BottomPeaks();
                PlateOutline(path, grow, Corner.Round, 0f, _peaks, _under);
            }

            protected override void Arrange()
            {
                _peaks = TopPeaks();
                _under = BottomPeaks();
                _back.Clear();
                _trace.Clear();
                _range = Array.Empty<Peak>();
                if (Space.Compact) return;
                // The line across the face: flat under the text, then a range before the grade.
                float right = Space.Grade - 0.14f;
                int count = _rank < 3 ? 3 : 5;
                float left = Math.Max(Space.TextEnd + 0.2f, right - 0.5f - 0.36f * count);
                float width = right - left;
                _trace.Add(Space.Band, BASE);
                if (width > 0.35f)
                {
                    if (width / count < 0.24f) count = 1;
                    _range = new Peak[count];
                    float half = width / count * 0.5f;
                    for (int i = 0; i < count; i++) _range[i] = new Peak(left + half * (2 * i + 1), half, RangeHeight(i, count));
                    int steps = 10 * count;
                    for (int i = 0; i <= steps; i++)
                    {
                        float x = left + width * i / steps;
                        _trace.Add(x, BASE + Ridge(_range, x, 2.1d));
                    }
                }

                _trace.Add(Space.Grade, BASE);
                _trace.Subdivide(0.12f, false);
                float total = _trace.Length(false);
                for (int i = 0; i < _range.Length; i++)
                {
                    float along = 0f;
                    for (int p = 1; p < _trace.Count && _trace[p].X <= _range[i].X + 0.001f; p++) along += (_trace[p] - _trace[p - 1]).Length;
                    _tips[i] = along / total;
                }
            }

            internal override void Ground(VectorMesh m)
            {
                float h = Space.HalfHeight;
                foreach (Peak peak in _peaks) PeakGround(m, peak, 1f);
                foreach (Peak peak in _under) PeakGround(m, peak, -1f);
                m.Box(0f, 0f, Space.HalfWidth, h, Space.Radius, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact)
                {
                    m.Glow(0f, h * 0.2f, Space.HalfWidth * 0.6f, h * 0.8f, _gold.With(0.14f));
                    return;
                }

                // A sheet of fine lines, as under a score's graph.
                for (int i = 0; i < 4; i++)
                {
                    float y = BASE + 0.14f * (i + 1);
                    m.Line(Space.Band, y, Space.Grade, y, 0.008f, _gold.With(0.02f), _gold.With(0.16f));
                }

                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Round, 0f);
                m.Fill(band, new Point((Space.Band - Space.HalfWidth) * 0.5f, 0f),
                    new VectorMesh.Rise(_ember.With(0.2f), _gold.With(0.44f), -0.4f, 0.4f));
                m.Line(Space.Band, h, Space.Band, -h, 0.03f, _top.With(0.95f), _deep.With(0.9f));
                m.Line(Space.Band, h, Space.Band, -h, 0.009f, _white.With(0.8f));

                if (_range.Length > 0)
                {
                    float left = _range[0].X - _range[0].Half;
                    float right = _range[_range.Length - 1].X + _range[0].Half;
                    Peak summit = _range[_range.Length / 2];
                    // Dawn behind the summit.
                    m.Glow(summit.X, BASE + summit.Height * 0.6f, 0.34f + 0.14f * _range.Length, 0.42f, _gold.With(0.2f + 0.03f * _rank));
                    m.Glow(summit.X, BASE + summit.Height * 0.8f, 0.2f, 0.2f, _white.With(0.1f + 0.03f * _rank));
                    if (_rank >= 3 && _range.Length > 1) BackRange(m, left, right);
                    var top = new Path();
                    var bottom = new Path();
                    for (int i = 0; i < _trace.Count; i++)
                    {
                        if (_trace[i].X < left || _trace[i].X > right) continue;
                        top.Add(_trace[i]);
                        bottom.Add(_trace[i].X, BASE - 0.002f);
                    }

                    m.Strip(top, bottom, _gold.With(0.4f), _ember.With(0.1f));
                    foreach (Peak peak in _range) m.Line(peak.X, BASE + peak.Height, peak.X, BASE, 0.012f, _top.With(0.55f), _top.With(0.1f));
                }

                if (_rank >= 2) m.Line(Space.Band, BASE - 0.055f, Space.Grade, BASE - 0.055f, 0.01f, _gold.With(0.08f), _gold.With(0.5f));
                m.Stroke(_trace, false, 0.03f, new VectorMesh.Across(_gold.With(0.3f), _top.With(0.95f), Space.Band, Space.Grade));
                m.Stroke(_trace, false, 0.009f, new VectorMesh.Across(_white.With(0.1f), _white.With(0.85f), Space.Band, Space.Grade));
                for (int i = 0; i < _range.Length; i++)
                {
                    bool summit = i == _range.Length / 2;
                    float y = BASE + _range[i].Height;
                    m.Diamond(_range[i].X, y, summit ? 0.05f : 0.036f, _top, _white);
                    if (summit) m.Sparkle(_range[i].X, y, 0.11f, 0.05f, _white.With(0.9f));
                }
            }

            internal override void GroundMotion(VectorMesh m, float time)
            {
                if (Space.Compact) return;
                float at = VectorMesh.Cycle(time, LAP) * 1.7f;
                m.Stroke(_trace, false, 0.06f, new VectorMesh.Comet(_white, _gold, at, 0.3f, false));
                m.Stroke(_trace, false, 0.14f, new VectorMesh.Comet(_gold.With(0.4f), _deep, at, 0.2f, false));
                for (int i = 0; i < _range.Length; i++)
                {
                    float since = at - _tips[i];
                    if (since < 0f || since > 0.5f) continue;
                    float flash = (1f - since / 0.5f) * (1f - since / 0.5f);
                    bool summit = i == _range.Length / 2;
                    float y = BASE + _range[i].Height;
                    float reach = summit ? 0.3f : 0.2f;
                    m.Glow(_range[i].X, y, reach, reach, _gold.With(0.6f * flash));
                    m.Sparkle(_range[i].X, y, reach * 0.8f * flash, Math.Min(reach * 0.8f * flash, Space.HalfHeight - y), _white.With(flash));
                }
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float outer = Outer;
                Path path;
                if (!compact)
                {
                    path = m.NewPath();
                    PlateOutline(path, -0.085f, Corner.Round, 0f);
                    m.Stroke(path, true, 0.011f, _gold.With(0.45f));
                }

                path = m.NewPath();
                PlateOutline(path, outer, Corner.Round, 0f, _peaks, _under);
                m.Stroke(path, true, compact ? 0.032f : 0.018f, _gold.With(0.9f));
                if (!compact)
                {
                    path = m.NewPath();
                    PlateOutline(path, outer + 0.042f, Corner.Round, 0f, _peaks, _under);
                    m.Stroke(Thinned(path), true, 0.01f, _gold.With(0.6f));
                }

                if (_rank >= 3 && !compact)
                {
                    path = m.NewPath();
                    PlateOutline(path, outer + 0.07f, Corner.Round, 0f, _peaks, _under);
                    m.Stroke(Thinned(path), true, 0.008f, _gold.With(0.4f));
                }

                // The line itself, one stroke all the way round, and its white-hot core.
                path = m.NewPath();
                PlateOutline(path, compact ? -0.02f : -0.016f, Corner.Round, 0f, _peaks, _under);
                m.Stroke(path, true, compact ? 0.066f : 0.048f, new VectorMesh.Rise(_deep, _top, -h, h + 0.2f));
                m.Stroke(path, true, compact ? 0.02f : 0.013f, _white.With(0.8f));

                int ends = compact ? 1 : _rank >= 3 ? 3 : 2;
                EndDiamonds(m, -w - outer, -1f, _gold, _white, ends);
                EndDiamonds(m, w + outer, 1f, _gold, _white, ends);
                if (!compact)
                {
                    EndPoint(m, -w - outer, PI * 0.5f);
                    EndPoint(m, w + outer, -PI * 0.5f);
                }

                if (!compact)
                {
                    Peak last = _peaks[_peaks.Length - 1];
                    SideDiamonds(m, last.X + last.Half + 0.14f, h + outer, _gold, _white);
                    CornerDiamonds(m, outer, Space.Radius, 0.062f, _gold, _white);
                    if (_under.Length == 0)
                    {
                        m.Diamond(0f, -h - outer, 0.085f, _gold, _white);
                        SideDiamonds(m, 0.16f, -h - outer, _gold, _white);
                    }
                    else
                    {
                        Peak low = _under[_under.Length - 1];
                        SideDiamonds(m, low.X + low.Half + 0.12f, -h - outer, _gold, _white);
                    }
                }

                foreach (Peak peak in _peaks)
                {
                    bool summit = peak.X == 0f;
                    float y = h + peak.Height + 0.03f;
                    m.Diamond(peak.X, y, (summit ? 0.066f : 0.048f) * (compact ? 1.3f : 1f), _top, _white);
                    if (summit) m.Sparkle(0f, y, compact ? 0.2f : 0.17f, 0.055f, _white);
                }

                foreach (Peak peak in _under) m.Diamond(peak.X, -h - peak.Height - 0.03f, compact ? 0.06f : 0.046f, _top, _white);
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                float width = compact ? 0.075f : 0.05f;
                // Two lights leave the foot of the plate, climb both sides and meet on the summit.
                float turn = VectorMesh.Cycle(time, LAP);
                float head = Wrap(0.25f + turn);
                float mirror = Wrap(0.75f + turn);
                Path back = Backwards();
                RunAround(m, _white, _top, width, head, 0.2f);
                m.Stroke(back, true, width, new VectorMesh.Comet(_white, _top, mirror, 0.2f, true));
                if (!compact)
                {
                    RunAround(m, _gold.With(0.35f), _deep, width * 3f, head, 0.12f);
                    m.Stroke(back, true, width * 3f, new VectorMesh.Comet(_gold.With(0.35f), _deep, mirror, 0.12f, true));
                }

                foreach (Peak peak in _peaks)
                {
                    float flash = Met(head, 0.25f + peak.X / Lap, 0.16f);
                    if (flash <= 0f) continue;
                    bool summit = peak.X == 0f;
                    float y = h + peak.Height + 0.03f;
                    float reach = summit ? 0.34f : 0.2f;
                    m.Glow(peak.X, y - 0.04f, reach, Math.Min(reach, 0.12f), _gold.With(0.7f * flash));
                    m.Sparkle(peak.X, y, reach * flash, Math.Min(reach, 0.06f) * flash, _white.With(flash));
                }

                foreach (Peak peak in _under)
                {
                    float flash = Met(head, 0.75f - peak.X / Lap, 0.16f);
                    if (flash <= 0f) continue;
                    float y = -h - peak.Height - 0.03f;
                    m.Glow(peak.X, y + 0.04f, 0.2f, 0.12f, _gold.With(0.6f * flash));
                    m.Sparkle(peak.X, y, 0.16f * flash, 0.07f * flash, _white.With(flash));
                }

                // Embers rise beside the summit.
                Peak top = _peaks[_peaks.Length / 2];
                for (int i = 0; i < 2 + _rank; i++)
                {
                    float life = VectorMesh.Cycle(time + i * 0.71f, EMBER);
                    float side = i % 2 == 0 ? 1f : -1f;
                    float x = side * top.Half * (0.3f + 0.5f * Wrap(i * 0.381f)) * (1f - 0.5f * life);
                    float y = h + 0.06f + top.Height * 0.8f * life;
                    float shown = (float)Math.Sin(life * PI);
                    m.Diamond(x, y, 0.03f * shown, _top.With(shown), default);
                }
            }

            internal override void Emblem(VectorMesh m)
            {
                Peak[] peaks = EmblemPeaks();
                Path path = m.NewPath();
                for (int i = 0; i <= 64; i++)
                {
                    float x = -0.48f + 0.96f * i / 64f;
                    path.Add(x, -0.24f + Ridge(peaks, x, 1.9d));
                }

                m.Stroke(path, false, 0.08f, new VectorMesh.Rise(_deep, _top, -0.3f, 0.4f));
                m.Stroke(path, false, 0.022f, _white.With(0.8f));
                foreach (Peak peak in peaks)
                {
                    bool summit = peak.X == 0f;
                    m.Diamond(peak.X, -0.24f + peak.Height, summit ? 0.1f : 0.07f, _top, _white);
                    if (summit) m.Sparkle(0f, -0.24f + peak.Height, 0.2f, 0.07f, _white);
                }

                m.Dot(-0.47f, -0.24f, 0.055f, _gold);
                m.Dot(0.47f, -0.24f, 0.055f, _gold);
                for (int i = 0; i < (_rank + 1) / 2; i++)
                {
                    float half = 0.36f - i * 0.12f;
                    m.Line(-half, -0.37f - i * 0.085f, half, -0.37f - i * 0.085f, 0.045f, _gold.With(0.65f - i * 0.2f));
                }

                if (_rank >= 2) m.Kite(0f, -0.38f, 0.06f, 0.05f, 0.11f, _top);
            }

            internal override void Disc(VectorMesh m)
            {
                Path path = m.NewPath();
                DiscLine(path, 0f, false);
                m.Fill(path, default, new VectorMesh.Rise(_groundBottom, _groundTop, -0.5f, 0.6f));
                m.Glow(0f, -0.06f, 0.46f, 0.42f, _gold.With(0.24f));
                m.Ring(0f, 0f, 0.41f, 0.012f, _gold.With(0.5f));
                if (_rank >= 3) m.Ring(0f, 0f, 0.375f, 0.007f, _gold.With(0.3f));
                path = m.NewPath();
                DiscLine(path, -0.018f, false);
                m.Stroke(path, true, 0.046f, new VectorMesh.Rise(_deep, _top, -0.5f, 0.6f));
                m.Stroke(path, true, 0.013f, _white.With(0.8f));
                foreach (Peak peak in _discPeaks)
                {
                    Point tip = Point.Polar(peak.X, 0.5f + peak.Height);
                    bool summit = peak.X == PI * 0.5f;
                    m.Diamond(tip.X, tip.Y, summit ? 0.058f : 0.042f, _top, _white);
                    if (summit) m.Sparkle(tip.X, tip.Y, 0.13f, 0.06f, _white);
                }
            }

            internal override void DiscMotion(VectorMesh m, float time)
            {
                float head = Wrap(0.5f + VectorMesh.Cycle(time, LAP));
                Path path = m.NewPath();
                DiscLine(path, -0.018f, false);
                m.Stroke(path, true, 0.05f, new VectorMesh.Comet(_white, _top, head, 0.26f, true));
                path = m.NewPath();
                DiscLine(path, -0.018f, true);
                m.Stroke(path, true, 0.05f, new VectorMesh.Comet(_white, _top, head, 0.26f, true));
                foreach (Peak peak in _discPeaks)
                {
                    float place = Wrap((-PI * 0.5f - peak.X) / TAU);
                    float flash = Math.Max(Passed(head, place, 0.2f), Passed(head, Wrap(1f - place), 0.2f));
                    if (flash <= 0f) continue;
                    Point tip = Point.Polar(peak.X, 0.5f + peak.Height);
                    bool summit = peak.X == PI * 0.5f;
                    m.Glow(tip.X, tip.Y, summit ? 0.24f : 0.16f, summit ? 0.24f : 0.16f, _gold.With(0.6f * flash));
                    m.Sparkle(tip.X, tip.Y, (summit ? 0.2f : 0.12f) * flash, (summit ? 0.08f : 0.06f) * flash, _white.With(flash));
                }
            }

            private static float Wrap(float value) => value - (float)Math.Floor(value);

            /// <summary>How high a line of peaks stands at x.</summary>
            private static float Ridge(Peak[] peaks, float x, double power)
            {
                float rise = 0f;
                foreach (Peak peak in peaks)
                {
                    float near = 1f - Math.Abs(x - peak.X) / peak.Half;
                    if (near > 0f) rise = Math.Max(rise, peak.Height * (float)Math.Pow(near, power));
                }

                return rise;
            }

            /// <summary>The same closed line with fewer points, for the thin lines outside the plate.</summary>
            private static Path Thinned(Path path)
            {
                var thin = new Path();
                Point kept = path[0];
                thin.Add(kept);
                for (int i = 1; i < path.Count; i++)
                {
                    Point here = path[i];
                    Point before = here - path[i - 1];
                    Point after = path[(i + 1) % path.Count] - here;
                    float turn = before.X * after.X + before.Y * after.Y;
                    bool corner = turn < 0.9f * before.Length * after.Length;
                    if (!corner && (here - kept).Length < 0.055f) continue;
                    kept = here;
                    thin.Add(kept);
                }

                return thin;
            }

            private static Peak Mirror(Peak peak) => new Peak(-peak.X, peak.Half, peak.Height);

            /// <summary>A light from each side reaches the point: either one sets it off.</summary>
            private float Met(float head, float point, float fade) =>
                Math.Max(Passed(head, Wrap(point), fade), Passed(head, Wrap(0.5f - point), fade));

            /// <summary>The outline walked the other way round, for the light that climbs the far side.</summary>
            private Path Backwards()
            {
                Path outline = OutlinePath;
                if (_back.Count == outline.Count) return _back;
                _back.Clear();
                _back.Add(outline[0]);
                for (int i = outline.Count - 1; i > 0; i--) _back.Add(outline[i]);
                return _back;
            }

            private Peak[] TopPeaks()
            {
                float zoom = Space.Compact ? 0.76f : 1f;
                var summit = new Peak(0f, 0.34f * zoom, (_rank < 3 ? 0.3f : 0.26f) * zoom);
                var near = new Peak(0.5f * zoom, 0.2f * zoom, 0.17f * zoom);
                float far = Math.Min(0.88f * zoom, Space.HalfWidth - 0.36f);
                if (_rank < 3 || far < 0.76f * zoom) return new[] { Mirror(near), summit, near };
                var outer = new Peak(far, 0.16f * zoom, 0.1f * zoom);
                return new[] { Mirror(outer), Mirror(near), summit, near, outer };
            }

            private Peak[] BottomPeaks()
            {
                if (_rank < 2) return Array.Empty<Peak>();
                float zoom = Space.Compact ? 0.76f : 1f;
                var summit = new Peak(0f, 0.3f * zoom, (_rank < 4 ? 0.17f : 0.19f) * zoom);
                if (_rank < 4) return new[] { summit };
                var near = new Peak(0.42f * zoom, 0.18f * zoom, 0.1f * zoom);
                return new[] { Mirror(near), summit, near };
            }

            private static float RangeHeight(int index, int count)
            {
                if (count == 1) return 0.56f;
                if (count == 3) return index == 1 ? 0.58f : index == 0 ? 0.3f : 0.38f;
                switch (index)
                {
                    case 0: return 0.2f;
                    case 1: return 0.36f;
                    case 2: return 0.58f;
                    case 3: return 0.42f;
                    default: return 0.26f;
                }
            }

            private void PeakGround(VectorMesh m, Peak peak, float up)
            {
                var top = new Path();
                var bottom = new Path();
                float edge = up * (Space.HalfHeight - 0.03f);
                for (int i = 0; i <= 14; i++)
                {
                    float t = i / 7f - 1f;
                    float x = peak.X + t * peak.Half;
                    top.Add(x, up * (Space.HalfHeight + peak.Height * (float)Math.Pow(1f - Math.Abs(t), 2.4d)));
                    bottom.Add(x, edge);
                }

                Ink ink = up > 0f ? _groundTop : _groundBottom;
                m.Strip(top, bottom, Ink.Lerp(ink, _gold, 0.5f), ink);
            }

            /// <summary>A second, fainter range behind the one the line draws.</summary>
            private void BackRange(VectorMesh m, float left, float right)
            {
                var behind = new Peak[_range.Length - 1];
                for (int i = 0; i < behind.Length; i++)
                {
                    float height = Math.Min(_range[i].Height, _range[i + 1].Height) + 0.13f;
                    behind[i] = new Peak(_range[i].X + _range[i].Half, _range[i].Half * 1.15f, height);
                }

                var top = new Path();
                var bottom = new Path();
                for (int i = 0; i <= 24; i++)
                {
                    float x = left + (right - left) * i / 24f;
                    top.Add(x, BASE + Ridge(behind, x, 1.7d));
                    bottom.Add(x, BASE);
                }

                m.Strip(top, bottom, _gold.With(0.2f), _ember.With(0.04f));
                m.Stroke(top, false, 0.009f, _gold.With(0.4f));
            }

            /// <summary>A long point that leaves the end of the plate.</summary>
            private void EndPoint(VectorMesh m, float x, float angle)
            {
                float reach = _rank == 4 ? 0.27f : 0.2f;
                m.Place(x, 0f, angle);
                m.Kite(0f, 0f, 0.06f, reach, 0.1f, _gold);
                m.Kite(0f, 0f, 0.024f, reach * 0.8f, 0.06f, _white);
                m.Place(0f, 0f);
            }

            private Peak[] EmblemPeaks()
            {
                var summit = new Peak(0f, 0.24f, 0.66f);
                var near = new Peak(0.25f, 0.14f, 0.36f);
                if (_rank < 3) return new[] { Mirror(near), summit, near };
                var outer = new Peak(0.4f, 0.09f, 0.2f);
                return new[] { Mirror(outer), Mirror(near), summit, near, outer };
            }

            /// <summary>The disc's peaks: X is the angle, Half the angle each takes to either side.</summary>
            private Peak[] DiscPeaks()
            {
                const float UP = PI * 0.5f;
                var summit = new Peak(UP, 0.36f, 0.2f);
                var right = new Peak(UP - 0.52f, 0.26f, 0.11f);
                var left = new Peak(UP + 0.52f, 0.26f, 0.11f);
                var east = new Peak(0f, 0.2f, 0.085f);
                var west = new Peak(PI, 0.2f, 0.085f);
                var foot = new Peak(-UP, 0.3f, 0.12f);
                var farRight = new Peak(UP - 0.94f, 0.2f, 0.07f);
                var farLeft = new Peak(UP + 0.94f, 0.2f, 0.07f);
                switch (_rank)
                {
                    case 1: return new[] { summit, right, left, east, west };
                    case 2: return new[] { summit, right, left, east, west, foot };
                    case 3: return new[] { summit, right, left, east, west, foot, farRight, farLeft };
                    default:
                        return new[]
                        {
                            summit, right, left, east, west, foot, farRight, farLeft,
                            new Peak(-UP - 0.48f, 0.2f, 0.07f), new Peak(-UP + 0.48f, 0.2f, 0.07f)
                        };
                }
            }

            /// <summary>A circle that rises into the peaks, from the bottom round by the left.</summary>
            protected void DiscLine(Path path, float grow, bool backwards)
            {
                for (int i = 0; i < DISC_STEPS; i++)
                {
                    int step = backwards ? (DISC_STEPS - i) % DISC_STEPS : i;
                    float angle = -PI * 0.5f - TAU * step / DISC_STEPS;
                    float rise = 0f;
                    foreach (Peak peak in _discPeaks)
                    {
                        float away = (float)Math.IEEERemainder(angle - peak.X, TAU);
                        float near = 1f - Math.Abs(away) / peak.Half;
                        if (near > 0f) rise = Math.Max(rise, peak.Height * (float)Math.Pow(near, 2.2d));
                    }

                    path.Add(Point.Polar(angle, 0.5f + grow + rise));
                }
            }
        }

        /// <summary>
        /// 真·皆传 α: what the flawless crystal becomes at the limit of play. The crystals of VII to X
        /// gather into one great stone that stands far out of the top with a star on its tip, and the
        /// prism stroke of the cut plate is doubled by a white core. The great stone stands among four
        /// shards, with stones hanging under the plate, long crystals pointing out of both ends, three
        /// outer lines, and ghost crystals behind the ones on the face. The prism drifts along the frame
        /// while two white lights leave the foot of the plate, climb both sides and meet on the great
        /// stone, every crystal glinting as they pass. Pairs with <see cref="LimitFullComboArt"/>.
        /// </summary>
        private class LimitAllPerfectArt : SpecialPlateArt
        {
            private const float CUT = 0.19f;
            private const float DRIFT = 6f;
            private const float LAP = 5.2f;
            private const float GLINT = 3.4f;

            private readonly Ink _white;
            private readonly Ink _pale;
            private readonly Ink _mid;
            private readonly Ink _shade;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Ink _textBottom;

            private readonly int _rank;
            private readonly Path _back = new Path();
            private Crystal[] _crown = Array.Empty<Crystal>();
            private Crystal[] _pendants = Array.Empty<Crystal>();
            private Crystal[] _ends = Array.Empty<Crystal>();
            private Crystal[] _cluster = Array.Empty<Crystal>();

            internal LimitAllPerfectArt(int rank)
                : this(rank, Ink.White(1f), Ink.Of(236, 226, 255), Ink.Of(188, 166, 250), Ink.Of(118, 100, 208), Ink.Of(70, 52, 112),
                    Ink.Of(22, 16, 44), Ink.Of(218, 200, 255))
            {
            }

            /// <summary>The same plate in other colors, for a drawing that builds on it (ω); see <see cref="Hue"/>.</summary>
            protected LimitAllPerfectArt(int rank, Ink white, Ink pale, Ink mid, Ink shade, Ink groundTop, Ink groundBottom, Ink textBottom)
            {
                _rank = rank;
                _white = white;
                _pale = pale;
                _mid = mid;
                _shade = shade;
                _groundTop = groundTop;
                _groundBottom = groundBottom;
                _textBottom = textBottom;
            }

            internal override Ink TextTop => _white;

            internal override Ink TextBottom => _textBottom;

            internal override bool HasDisc => true;

            internal override bool Animated => true;

            private float Turns => 0.5f / (Space.HalfWidth * 2f);

            /// <summary>How far outside the plate its first outer line runs.</summary>
            protected float Outer => Space.Compact ? 0.09f : 0.062f;

            /// <summary>The middle of the great stone on the top edge.</summary>
            protected Point GreatStone
            {
                get
                {
                    Crystal great = _crown[_crown.Length - 1];
                    return new Point(great.X, great.Y + (great.Up - great.Down) * 0.5f * great.Zoom);
                }
            }

            /// <summary>The colors the frame runs through, 1 a whole turn: the prism, unless a drawing changes it.</summary>
            protected virtual Ink Hue(float position, float a) => Ink.Prism(position, a);

            private float Lap => 4f * (Space.HalfWidth + Space.HalfHeight);

            protected override void Outline(Path path, float grow) =>
                PlateOutline(path, grow, Corner.Cut, Space.Compact ? 0.24f : CUT);

            protected override void Arrange()
            {
                bool compact = Space.Compact;
                float zoom = compact ? 0.8f : 1f;
                float w = Space.HalfWidth;
                float edge = Space.HalfHeight;
                _back.Clear();

                // On the top edge: the great stone last, so it stands in front.
                var great = new Crystal(0f, edge + 0.05f, 0.165f, 0.31f, 0.2f, 0f, zoom);
                var left = new Crystal(-0.28f * zoom, edge + 0.02f, 0.105f, 0.2f, 0.13f, 0.36f, zoom);
                var right = new Crystal(0.28f * zoom, edge + 0.02f, 0.105f, 0.2f, 0.13f, -0.36f, zoom);
                if (_rank < 3) _crown = new[] { left, right, great };
                else
                {
                    _crown = new[]
                    {
                        new Crystal(-0.52f * zoom, edge, 0.085f, 0.15f, 0.1f, 0.6f, zoom),
                        new Crystal(0.52f * zoom, edge, 0.085f, 0.15f, 0.1f, -0.6f, zoom), left, right, great
                    };
                }

                // Under the plate they hang point down.
                var drop = new Crystal(0f, -edge - 0.03f, 0.1f, 0.1f, _rank < 4 ? 0.2f : 0.23f, 0f, zoom);
                if (_rank < 2) _pendants = Array.Empty<Crystal>();
                else if (_rank < 4) _pendants = new[] { drop };
                else
                {
                    _pendants = new[]
                    {
                        new Crystal(-0.23f * zoom, -edge - 0.02f, 0.07f, 0.07f, 0.14f, -0.32f, zoom),
                        new Crystal(0.23f * zoom, -edge - 0.02f, 0.07f, 0.07f, 0.14f, 0.32f, zoom), drop
                    };
                }

                _ends = Array.Empty<Crystal>();
                _cluster = Array.Empty<Crystal>();
                if (compact) return;
                float reach = _rank == 4 ? 0.27f : 0.2f;
                _ends = new[]
                {
                    new Crystal(-w - Outer, 0f, 0.075f, reach, 0.11f, PI * 0.5f, 1f),
                    new Crystal(w + Outer, 0f, 0.075f, reach, 0.11f, -PI * 0.5f, 1f)
                };

                // On the face: a cluster before the grade, the great stone in its middle.
                int count = _rank < 3 ? 3 : 5;
                float end = Space.Grade - 0.1f;
                float width = Math.Min(0.3f * count + 0.14f, end - Space.TextEnd - 0.16f);
                if (width < 0.3f) return;
                if (width / count < 0.2f) count = 1;
                _cluster = new Crystal[count];
                float step = count == 1 ? width : width / count;
                for (int i = 0; i < count; i++)
                {
                    // Outermost first, so the great stone is drawn last.
                    int order = i / 2;
                    int slot = i % 2 == 0 ? order : count - 1 - order;
                    float away = Math.Abs(slot - (count - 1) * 0.5f);
                    float tall = away < 0.5f ? 1f : away < 1.5f ? 0.66f : 0.46f;
                    float lean = count == 3 && slot == 2 ? 0.08f : 0f;
                    const float DOWN = 0.2f;
                    _cluster[i] = new Crystal(end - width + step * (slot + 0.5f), -0.31f + DOWN,
                        Math.Min(0.17f, step * 0.5f) * (0.62f + 0.38f * tall), 0.47f * (tall + lean), DOWN,
                        (slot - (count - 1) * 0.5f) * -0.13f, 1f);
                }
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                Outline(face, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact)
                {
                    Facets(m, -w + 0.4f, w - 0.4f, 0.1f);
                    return;
                }

                Facets(m, Space.Band + 0.1f, Space.Grade, 0.07f + 0.008f * _rank);
                Path band = m.NewPath();
                LeftPart(band, Space.Band, Corner.Cut, CUT);
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_shade.With(0.24f), _pale.With(0.4f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.03f, Hue(0f, 0.95f), Hue(0.5f, 0.95f));
                m.Line(Space.Band, h, Space.Band, -h, 0.009f, _white.With(0.8f));
                if (_cluster.Length == 0) return;
                Crystal great = _cluster[_cluster.Length - 1];
                float span = 0.3f + 0.16f * _cluster.Length;
                m.Glow(great.X, -0.08f, span + 0.3f, 0.42f, _mid.With(0.3f + 0.03f * _rank));
                m.Glow(great.X, 0f, 0.22f, 0.3f, _white.With(0.1f + 0.03f * _rank));
                m.Line(great.X - span - 0.5f, -0.31f, great.X + span, -0.31f, 0.014f, _pale.With(0f), _pale.With(0.7f));
                if (_rank >= 2) m.Line(great.X - span - 0.2f, -0.355f, great.X + span, -0.355f, 0.008f, _pale.With(0f), _pale.With(0.45f));
                if (_rank >= 3)
                {
                    // Ghosts of crystals further back.
                    for (int i = 0; i < _cluster.Length - 1; i++)
                    {
                        Crystal near = _cluster[i];
                        float x = (near.X + great.X) * 0.5f;
                        Draw(m, new Crystal(x, near.Y, near.Half * 0.9f, near.Up + 0.1f, near.Down, near.Tilt * 0.5f, 1f), 0.26f);
                    }
                }

                foreach (Crystal crystal in _cluster) Draw(m, crystal, 0.9f);
                m.Sparkle(great.X, great.Y + great.Up * 0.62f, 0.1f, 0.1f, _white.With(0.85f));
            }

            internal override void GroundMotion(VectorMesh m, float time)
            {
                float at = VectorMesh.Cycle(time, GLINT);
                for (int i = 0; i < _cluster.Length; i++)
                {
                    Crystal crystal = _cluster[i];
                    float flash = Passed(at, 0.1f + 0.5f * (crystal.X - _cluster[0].X + 0.4f) / (Space.Grade - _cluster[0].X + 0.8f), 0.24f);
                    Glint(m, crystal, flash, 0.7f);
                }
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float outer = Outer;
                Path path;
                if (!compact)
                {
                    path = m.NewPath();
                    PlateOutline(path, -0.085f, Corner.Cut, CUT);
                    m.Stroke(path, true, 0.011f, new Sheen(this, Turns, 0.5f, 0.4f, 0.5f));
                }

                Line(m, outer, compact ? 0.032f : 0.018f, 0.9f);
                if (!compact) Line(m, outer + 0.042f, 0.01f, 0.6f);
                if (_rank >= 3 && !compact) Line(m, outer + 0.075f, 0.008f, 0.4f);

                // The plate's own stroke through the prism, and its white core.
                path = m.NewPath();
                Outline(path, compact ? -0.02f : -0.016f);
                path.Subdivide(0.2f, true);
                m.Stroke(path, true, compact ? 0.066f : 0.046f, new Sheen(this, Turns, 0.5f, 0.2f, 1f));
                m.Stroke(path, true, compact ? 0.018f : 0.012f, _white.With(0.75f));

                int ends = compact ? 1 : _rank >= 3 ? 3 : 2;
                EndDiamonds(m, -w - outer, -1f, Hue(0f, 1f), _white, ends);
                EndDiamonds(m, w + outer, 1f, Hue(0.5f, 1f), _white, ends);
                foreach (Crystal crystal in _ends) Draw(m, crystal, 1f);
                if (!compact)
                {
                    Ink violet = Hue(0.25f, 1f);
                    SideDiamonds(m, _rank < 3 ? 0.56f : 0.8f, h + outer, violet, _white);
                    SideDiamonds(m, _rank < 2 ? 0.2f : _rank < 4 ? 0.26f : 0.46f, -h - outer, violet, _white);
                    // Small stones set in the cut corners.
                    float cut = CUT + outer * 0.42f;
                    float x = w + outer - cut * 0.5f;
                    float y = h + outer - cut * 0.5f;
                    for (int i = 0; i < 4; i++)
                    {
                        bool right = i % 2 == 0;
                        m.Diamond(right ? x : -x, i < 2 ? y : -y, 0.06f, Hue(right ? 0.5f : 0f, 1f), _white);
                    }

                    if (_pendants.Length == 0) Draw(m, new Crystal(0f, -h - outer, 0.055f, 0.08f, 0.11f, 0f, 1f), 1f);
                }

                foreach (Crystal crystal in _pendants) Draw(m, crystal, 1f);
                foreach (Crystal crystal in _crown) Draw(m, crystal, 1f);
                Crystal great = _crown[_crown.Length - 1];
                m.Sparkle(0f, great.Y + great.Up * great.Zoom, compact ? 0.2f : 0.17f, 0.08f, _white);
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                bool compact = Space.Compact;
                // The prism moves on along the whole outline, over the one that stands still.
                m.Stroke(OutlinePath, true, compact ? 0.05f : 0.032f,
                    new Sheen(this, Turns * 2f, 0.5f - VectorMesh.Cycle(time, DRIFT), 0.35f, 0.9f));

                // Two lights leave the foot of the plate, climb both sides and meet on the great stone.
                float turn = VectorMesh.Cycle(time, LAP);
                float head = Wrap(0.25f + turn);
                float width = compact ? 0.06f : 0.042f;
                RunAround(m, _white, _pale, width, head, 0.16f);
                m.Stroke(Backwards(), true, width, new VectorMesh.Comet(_white, _pale, Wrap(0.75f + turn), 0.16f, true));
                foreach (Crystal crystal in _crown) Glint(m, crystal, Met(head, 0.25f + crystal.X / Lap, 0.2f), 0.6f);
                foreach (Crystal crystal in _pendants) Glint(m, crystal, Met(head, 0.75f - crystal.X / Lap, 0.2f), 0.5f);
                foreach (Crystal crystal in _ends) Glint(m, crystal, Met(head, crystal.X < 0f ? 0f : 0.5f, 0.2f), 0.5f);
                if (compact) return;
                for (int i = 0; i < 3 + _rank; i++)
                {
                    float shown = (float)Math.Sin(VectorMesh.Cycle(time + i * 0.83f, 2.6f) * PI);
                    float x = (Wrap(i * 0.381f + 0.11f) * 2f - 1f) * Space.HalfWidth * 0.94f;
                    float y = (i % 2 == 0 ? 1f : -1f) * (Space.HalfHeight + 0.05f);
                    float size = 0.1f * shown * shown;
                    if (size > 0.012f) m.Sparkle(x, y, size, size, _white.With(shown));
                }
            }

            internal override void Emblem(VectorMesh m)
            {
                if (_rank >= 3)
                {
                    Draw(m, new Crystal(-0.39f, -0.24f, 0.09f, 0.2f, 0.12f, 0.62f, 1f), 1f);
                    Draw(m, new Crystal(0.39f, -0.24f, 0.09f, 0.2f, 0.12f, -0.62f, 1f), 1f);
                }

                Draw(m, new Crystal(-0.24f, -0.14f, 0.13f, 0.3f, 0.22f, 0.36f, 1f), 1f);
                Draw(m, new Crystal(0.24f, -0.14f, 0.13f, 0.3f, 0.22f, -0.36f, 1f), 1f);
                Draw(m, new Crystal(0f, -0.04f, 0.2f, 0.44f, 0.36f, 0f, 1f), 1f);
                m.Sparkle(0f, 0.4f, 0.2f, 0.08f, _white);
                m.Line(-0.36f, -0.46f, 0.36f, -0.46f, 0.045f, Hue(0f, 0.85f), Hue(0.5f, 0.85f));
                if (_rank >= 2) m.Kite(0f, -0.46f, 0.07f, 0.05f, 0.05f, _white);
            }

            internal override void Disc(VectorMesh m)
            {
                const int SIDES = 8;
                Path path = m.NewPath();
                path.Arc(0f, 0f, 0.5f, 0.5f, 0f, TAU, 64, false);
                m.Fill(path, default, new VectorMesh.Rise(_groundBottom, _groundTop, -0.5f, 0.5f));
                m.Glow(0f, 0f, 0.44f, 0.44f, _mid.With(0.34f));
                // Cut like a stone seen from above.
                for (int i = 0; i < SIDES; i++)
                {
                    Point a = Point.Polar(PI / SIDES + i * TAU / SIDES, _rank >= 3 ? 0.33f : 0.4f);
                    Point b = Point.Polar(PI / SIDES + i * TAU / SIDES, 0.48f);
                    m.Line(a.X, a.Y, b.X, b.Y, 0.012f, _pale.With(0.38f));
                }

                Table(m, 0.4f, 0.014f, 0.65f);
                if (_rank >= 3) Table(m, 0.33f, 0.009f, 0.4f);
                path = m.NewPath();
                path.Arc(0f, 0f, 0.482f, 0.482f, 0f, TAU, 64, false);
                m.Stroke(path, true, 0.046f, new Sheen(this, 0.5f, 0.75f, 0.2f, 1f));
                m.Stroke(path, true, 0.012f, _white.With(0.75f));
                Crystal[] crystals = DiscCrystals();
                foreach (Crystal crystal in crystals) Draw(m, crystal, 1f);
                Crystal great = crystals[crystals.Length - 1];
                m.Sparkle(0f, great.Y + great.Up, 0.13f, 0.06f, _white);
            }

            internal override void DiscMotion(VectorMesh m, float time)
            {
                Path path = m.NewPath();
                path.Arc(0f, 0f, 0.482f, 0.482f, -PI * 0.5f, -PI * 2.5f, 64, false);
                m.Stroke(path, true, 0.032f, new Sheen(this, 1f, 0.5f - VectorMesh.Cycle(time, DRIFT), 0.35f, 0.9f));
                float head = Wrap(0.5f + VectorMesh.Cycle(time, LAP));
                m.Stroke(path, true, 0.044f, new VectorMesh.Comet(_white, _pale, head, 0.2f, true));
                path = m.NewPath();
                path.Arc(0f, 0f, 0.482f, 0.482f, -PI * 0.5f, PI * 1.5f, 64, false);
                m.Stroke(path, true, 0.044f, new VectorMesh.Comet(_white, _pale, head, 0.2f, true));
                foreach (Crystal crystal in DiscCrystals())
                {
                    float place = Wrap((-PI * 0.5f - (crystal.Tilt + PI * 0.5f)) / TAU);
                    Glint(m, crystal, Math.Max(Passed(head, place, 0.22f), Passed(head, Wrap(1f - place), 0.22f)), 0.6f);
                }
            }

            private static float Wrap(float value) => value - (float)Math.Floor(value);

            /// <summary>A light from each side reaches the point: either one sets it off.</summary>
            private float Met(float head, float point, float fade) =>
                Math.Max(Passed(head, Wrap(point), fade), Passed(head, Wrap(0.5f - point), fade));

            /// <summary>The outline walked the other way round, for the light that climbs the far side.</summary>
            private Path Backwards()
            {
                Path outline = OutlinePath;
                if (_back.Count == outline.Count) return _back;
                _back.Clear();
                _back.Add(outline[0]);
                for (int i = outline.Count - 1; i > 0; i--) _back.Add(outline[i]);
                return _back;
            }

            /// <summary>One line of the frame outside the plate, through the prism.</summary>
            private void Line(VectorMesh m, float grow, float width, float alpha)
            {
                Path path = m.NewPath();
                Outline(path, grow);
                path.Subdivide(0.2f, true);
                m.Stroke(path, true, width, new Sheen(this, Turns, 0.5f, 0.3f, alpha));
            }

            /// <summary>The eight-sided table of the disc's stone.</summary>
            private void Table(VectorMesh m, float radius, float width, float alpha)
            {
                const int SIDES = 8;
                Path path = m.NewPath();
                path.Arc(0f, 0f, radius, radius, PI / SIDES, PI / SIDES + TAU, SIDES, false);
                path.Subdivide(0.1f, true);
                m.Stroke(path, true, width, new Sheen(this, 0.5f, 0.75f, 0.4f, alpha));
            }

            /// <summary>The crystals round the disc, each pointing away from its middle, the great one last.</summary>
            private Crystal[] DiscCrystals()
            {
                const float UP = PI * 0.5f;
                Crystal great = DiscCrystal(UP, 1f);
                Crystal right = DiscCrystal(UP - 0.46f, 0.74f);
                Crystal left = DiscCrystal(UP + 0.46f, 0.74f);
                Crystal east = DiscCrystal(0f, 0.62f);
                Crystal west = DiscCrystal(PI, 0.62f);
                Crystal foot = DiscCrystal(-UP, 0.72f);
                Crystal farRight = DiscCrystal(UP - 0.84f, 0.54f);
                Crystal farLeft = DiscCrystal(UP + 0.84f, 0.54f);
                switch (_rank)
                {
                    case 1: return new[] { east, west, right, left, great };
                    case 2: return new[] { foot, east, west, right, left, great };
                    case 3: return new[] { foot, east, west, farRight, farLeft, right, left, great };
                    default:
                        return new[]
                        {
                            DiscCrystal(-UP - 0.44f, 0.5f), DiscCrystal(-UP + 0.44f, 0.5f), foot, east, west, farRight, farLeft,
                            right, left, great
                        };
                }
            }

            private static Crystal DiscCrystal(float angle, float size)
            {
                Point place = Point.Polar(angle, 0.515f);
                return new Crystal(place.X, place.Y, 0.1f * size, 0.19f * size, 0.13f * size, angle - PI * 0.5f, 1f);
            }

            /// <summary>Wide flat panes across the face, as if it were cut.</summary>
            private void Facets(VectorMesh m, float left, float right, float strength)
            {
                float h = Space.HalfHeight;
                const float STEP = 0.62f;
                int index = 0;
                for (float x = left; x + 0.3f < right; x += STEP, index++)
                {
                    float end = Math.Min(x + STEP, right);
                    float middle = (x + end) * 0.5f;
                    m.Triangle(new Point(x, h), new Point(end, h), new Point(middle, -h), _white.With(strength * (index % 2 == 0 ? 0.9f : 0.5f)));
                    if (end + STEP * 0.5f <= right)
                        m.Triangle(new Point(middle, -h), new Point(end, h), new Point(middle + STEP, -h), _white.With(strength * 0.35f));
                }
            }

            /// <summary>One crystal: four flat panes, the light one upper left, a thin white edge.</summary>
            private void Draw(VectorMesh m, in Crystal c, float alpha)
            {
                m.Place(c.X, c.Y, c.Tilt, c.Zoom);
                var top = new Point(0f, c.Up);
                var right = new Point(c.Half, 0f);
                var bottom = new Point(0f, -c.Down);
                var left = new Point(-c.Half, 0f);
                var heart = new Point(-c.Half * 0.16f, (c.Up - c.Down) * 0.1f);
                Path path = m.NewPath();
                path.Add(top);
                path.Add(right);
                path.Add(bottom);
                path.Add(left);
                m.Fill(path, default, _mid.With(alpha));
                m.Triangle(top, heart, left, _white.With(alpha));
                m.Triangle(left, heart, bottom, _pale.Fade(0.75f * alpha));
                m.Triangle(heart, right, bottom, _shade.With(alpha));
                path = m.NewPath();
                path.Add(top);
                path.Add(right);
                path.Add(bottom);
                path.Add(left);
                m.Stroke(path, true, Math.Max(0.012f, c.Half * 0.1f), _white.With(0.9f * alpha));
                m.Place(0f, 0f);
            }

            /// <summary>The same crystal as the light crosses it.</summary>
            private void Glint(VectorMesh m, in Crystal c, float flash, float reach)
            {
                if (flash <= 0f) return;
                float size = Math.Max(c.Up, c.Down) * c.Zoom;
                m.Glow(c.X, c.Y, size * 0.9f, size * 0.9f, _mid.With(0.5f * flash));
                m.Place(c.X, c.Y, c.Tilt, c.Zoom);
                m.Kite(0f, 0f, c.Half, c.Up, c.Down, _white.With(0.7f * flash));
                m.Sparkle(0f, (c.Up - c.Down) * 0.4f, size * reach * flash, size * reach * flash, _white.With(flash));
                m.Place(0f, 0f);
            }

            /// <summary><see cref="VectorMesh.Spectrum"/> through this plate's <see cref="Hue"/>.</summary>
            private readonly struct Sheen : VectorMesh.IShade
            {
                private readonly LimitAllPerfectArt _art;
                private readonly float _turns;
                private readonly float _phase;
                private readonly float _white;
                private readonly float _alpha;

                internal Sheen(LimitAllPerfectArt art, float turns, float phase, float white, float alpha)
                {
                    _art = art;
                    _turns = turns;
                    _phase = phase;
                    _white = white;
                    _alpha = alpha;
                }

                public Ink At(Point point, float along) =>
                    Ink.Lerp(_art.Hue(point.X * _turns + point.Y * 0.06f + _phase, 1f), Ink.White(1f), _white).With(_alpha);
            }

            private readonly struct Crystal
            {
                internal readonly float X;
                internal readonly float Y;
                internal readonly float Half;
                internal readonly float Up;
                internal readonly float Down;
                internal readonly float Tilt;
                internal readonly float Zoom;

                internal Crystal(float x, float y, float half, float up, float down, float tilt, float zoom)
                {
                    X = x;
                    Y = y;
                    Half = half;
                    Up = up;
                    Down = down;
                    Tilt = tilt;
                    Zoom = zoom;
                }
            }
        }
    }
}
