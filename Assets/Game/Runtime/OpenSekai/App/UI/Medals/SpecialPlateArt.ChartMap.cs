using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>谱面地图 (MAP): a folded chart map with a dotted route and its pins, I to III.</summary>
        private static SpecialPlateArt ChartMap(in MedalStep step) => new ChartMapArt(step.Level);

        /// <summary>
        /// 谱面地图: the charts cleared, drawn as a folded map. The plate is a sheet of map folded like an accordion,
        /// its creases running across the face, the last one standing as the grade's divider; past the text a dotted
        /// route wanders from a start ring to its pins, longer and with one more pin at each level.
        /// Every level uses the same teal at the same hue and saturation; only the light and dark range widens.
        /// I is flat: its lines in one mid-tone of the teal, its face lifted and evenly lit: plain creases, a short
        /// route and one pin.
        /// II spreads the teal toward its deep and pale ends: the panels between the creases catch the light and the
        /// shade of their folds, the top right corner is turned down as a dog-ear, and the route reaches a second pin.
        /// III has the full ramp and the white highlights: a fine inner line, a stone at each end, a third pin, and
        /// white glints on the pins. None of them moves.
        /// </summary>
        private sealed class ChartMapArt : SpecialPlateArt
        {
            private const float CUT = 0.05f;
            private const int CREASES = 2;
            private const float ROUTE_WAVE = 2.6f;

            // The teal series: the teal is the middle of its ramp, the deep its dark end, the pale and the light its lights.
            private static readonly Ink _seriesTeal = Ink.Of(107, 222, 198);
            private static readonly Ink _seriesDeep = Ink.Of(67, 173, 148);
            private static readonly Ink _seriesPale = Ink.Of(182, 240, 228);
            private static readonly Ink _seriesLight = Ink.Of(240, 255, 252);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(236, 255, 251);
            private static readonly Ink _textBottom = Ink.Of(166, 236, 222);

            private readonly int _level;
            private readonly float _tone;
            private readonly Ink _teal;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at III.</summary>
            private readonly Ink _light;

            private readonly Ink _rim;
            private readonly Ink _shadow;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly float[] _panels = new float[CREASES + 2];
            private float _routeLeft;
            private float _routeRight;
            private bool _hasRoute;

            public ChartMapArt(int level)
            {
                _level = Math.Max(1, Math.Min(3, level));
                // How far the teal's range is spread: flat at I, partway at II, the full ramp at III.
                _tone = _level == 1 ? 0f : _level == 2 ? 0.55f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = _tone * _tone;
                _teal = _seriesTeal;
                _deep = Ink.Lerp(_seriesTeal, _seriesDeep, _tone);
                _pale = Ink.Lerp(_seriesTeal, _seriesPale, _tone);
                _light = Ink.Lerp(_seriesTeal, _seriesLight, glint);
                // The darks are lifted below III at the same hue and saturation: the face lighter and flatter.
                _rim = Ink.Lerp(Ink.Of(20, 86, 74), Ink.Of(12, 50, 43), _tone);
                _shadow = Ink.Lerp(Ink.Of(18, 70, 60), Ink.Of(4, 18, 15), _tone);
                _groundTop = Ink.Lerp(Ink.Of(38, 119, 102), Ink.Of(30, 98, 86), _tone);
                _groundBottom = Ink.Lerp(Ink.Of(26, 87, 75), Ink.Of(14, 57, 50), _tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>The dog-ear turned down at the top right, from II.</summary>
            private float Fold => _level >= 2 ? (Space.Compact ? 0.2f : 0.15f) : CUT;

            /// <summary>The map sheet: cut corners, the top right one turned down from II.</summary>
            protected override void Outline(Path path, float grow)
            {
                float x = Space.HalfWidth + grow;
                float h = Space.HalfHeight + grow;
                // A chamfer grows by less than the sides do.
                float spread = grow * (2f - (float)Math.Sqrt(2.0));
                float c = CUT + spread;
                float f = Fold + spread;
                path.Add(-x, 0f);
                path.Add(-x, h - c);
                path.Add(-x + c, h);
                path.Add(x - f, h);
                path.Add(x, h - f);
                path.Add(x, -h + c);
                path.Add(x - c, -h);
                path.Add(-x + c, -h);
                path.Add(-x, -h + c);
            }

            protected override void Arrange()
            {
                float w = Space.HalfWidth;
                float left = Space.Compact ? -w : Space.Band;
                float right = HasGrade ? Space.Grade : w;
                // The panels between the creases, evenly folded from the band (or the left end) to the grade.
                for (int i = 0; i < _panels.Length; i++) _panels[i] = VectorMesh.Mix(left, right, (float)i / (_panels.Length - 1));

                // The route ends short of the grade and starts clear of the text: short at I, longer at each level.
                _routeRight = right - (Space.Compact ? 0.24f : 0.2f);
                _routeLeft = Math.Max(Space.TextEnd + 0.22f, _routeRight - 0.2f - 0.5f * _level);
                _hasRoute = _routeRight - _routeLeft >= 0.4f;
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                Outline(face, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (_level >= 2) Panels(m);
                if (!Space.Compact)
                {
                    Path band = m.NewPath();
                    LeftPart(band, Space.Band, Corner.Cut, CUT);
                    m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.16f), _teal.With(0.32f), -h, h));
                }

                Creases(m);
                if (_hasRoute) Route(m);
                else if (Space.Compact && HasGrade) PinRow(m);
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path edge = m.NewPath();
                Outline(edge, 0f);
                m.Stroke(edge, true, compact ? 0.06f : 0.04f, new VectorMesh.Rise(_deep, _pale, -h, h));
                if (_level >= 3)
                {
                    // A fine inner line inside the edge.
                    Path inner = m.NewPath();
                    Outline(inner, compact ? -0.07f : -0.05f);
                    m.Stroke(inner, true, compact ? 0.02f : 0.012f, _pale.With(0.55f));
                }

                if (_level >= 2) DogEar(m);
                if (_level < 3) return;
                // A stone on each end of the sheet.
                for (int side = -1; side <= 1; side += 2) m.Diamond(side * w, 0f, compact ? 0.075f : 0.055f, _teal, _light);
            }

            internal override void Emblem(VectorMesh m)
            {
                // A map folded in three, its panels in light and shade, a dotted route across it to a pin.
                for (int i = 0; i < 3; i++)
                {
                    float x0 = -0.42f + 0.28f * i;
                    float x1 = x0 + 0.28f;
                    bool rising = i % 2 == 0;
                    float a = rising ? 0.28f : 0.38f;
                    float b = rising ? 0.38f : 0.28f;
                    Ink ink = rising ? _teal.With(0.55f) : _deep.With(0.6f);
                    m.Quad(new Point(x0, a), new Point(x1, b), new Point(x1, b - 0.7f), new Point(x0, a - 0.7f), ink);
                }

                for (int i = 0; i < 6; i++)
                {
                    float t0 = i / 6f;
                    float t1 = (i + 0.5f) / 6f;
                    m.Line(EmblemX(t0), EmblemY(t0), EmblemX(t1), EmblemY(t1), 0.045f, _pale);
                }

                Marker(m, EmblemX(1f), EmblemY(1f), 0.1f, _level >= 3);
            }

            private static float EmblemX(float t) => VectorMesh.Mix(-0.34f, 0.22f, t);

            private static float EmblemY(float t) => -0.2f + 0.1f * (float)Math.Sin(t * TAU * 0.8f);

            /// <summary>The light and shade of each panel from II: valleys dark, ridges catching the light.</summary>
            private void Panels(VectorMesh m)
            {
                float h = Space.HalfHeight;
                float w = Space.HalfWidth;
                Ink lit = _pale.With(0.07f * _tone);
                Ink shade = _shadow.With(0.4f * _tone);
                for (int i = 0; i + 1 < _panels.Length; i++)
                {
                    float x0 = Math.Max(_panels[i], -w + CUT);
                    float x1 = Math.Min(_panels[i + 1], w - CUT);
                    Path a = m.NewPath();
                    a.Add(x0, h);
                    a.Add(x0, -h);
                    Path b = m.NewPath();
                    b.Add(x1, h);
                    b.Add(x1, -h);
                    bool rising = i % 2 == 0;
                    m.Strip(a, b, rising ? lit : shade, rising ? shade : lit);
                }
            }

            /// <summary>The creases: flat lines at I; from II a dark valley or a lit ridge, the grade's one the strongest.</summary>
            private void Creases(VectorMesh m)
            {
                float h = Space.HalfHeight;
                bool compact = Space.Compact;
                float width = compact ? 0.02f : 0.014f;
                for (int i = 0; i < _panels.Length; i++)
                {
                    bool first = i == 0;
                    bool last = i == _panels.Length - 1;
                    if (first && compact) continue;
                    if (last && !HasGrade) continue;
                    float x = _panels[i];
                    if (_level == 1)
                    {
                        m.Line(x, h, x, -h, last ? width * 1.6f : width, _teal.With(last ? 0.7f : 0.38f));
                        continue;
                    }

                    // A valley sits between a falling and a rising panel; the band's edge and the grade's crease are ridges.
                    bool valley = !first && !last && i % 2 == 1;
                    if (valley)
                    {
                        m.Line(x, h, x, -h, width * 1.4f, _shadow.With(0.6f));
                        m.Line(x + width, h, x + width, -h, width * 0.6f, _teal.With(0.35f));
                    }
                    else
                    {
                        float strength = last ? 1f : 0.55f;
                        m.Line(x, h, x, -h, width * (last ? 1.6f : 1f), _pale.With(0.75f * strength), _deep.With(0.5f * strength));
                    }
                }
            }

            private float RouteX(float t) => VectorMesh.Mix(_routeLeft, _routeRight, t);

            private float RouteY(float t) => 0.1f * (float)Math.Sin((RouteX(t) - _routeRight) * ROUTE_WAVE) - 0.06f;

            /// <summary>The dotted route from a start ring to its pins, one pin at I, one more at each level.</summary>
            private void Route(VectorMesh m)
            {
                bool compact = Space.Compact;
                float period = compact ? 0.13f : 0.085f;
                float width = compact ? 0.034f : 0.022f;
                int count = Math.Max(3, (int)((_routeRight - _routeLeft) / period));
                // The dashes start clear of the start ring and end under the last pin.
                for (int i = 0; i < count; i++)
                {
                    float t0 = (i + 0.5f) / count;
                    float t1 = (i + 1f) / count;
                    m.Line(RouteX(t0), RouteY(t0), RouteX(t1), RouteY(t1), width, Ink.Lerp(_deep, _pale, 0.3f + 0.7f * t0));
                }

                m.Ring(RouteX(0f), RouteY(0f), compact ? 0.05f : 0.035f, compact ? 0.024f : 0.016f, _teal);
                float head = compact ? 0.075f : 0.052f;
                for (int i = _level - 1; i >= 0; i--)
                {
                    float t = 1f - 0.38f * i;
                    Marker(m, RouteX(t), RouteY(t), head, i == 0 && _level >= 3);
                }
            }

            /// <summary>
            /// The small plates have no room for the route: its pins stand in a row over the end of the text,
            /// left of the grade, one for each level.
            /// </summary>
            private void PinRow(VectorMesh m)
            {
                float h = Space.HalfHeight;
                float tip = h * 0.3f;
                for (int i = _level - 1; i >= 0; i--) Marker(m, Space.Grade - 0.17f - 0.21f * i, tip, 0.068f, i == 0 && _level >= 3);
            }

            /// <summary>
            /// A map pin with its tip on the route: a flat teal pin at I; from II a shaded body and a shadow under
            /// its tip; at III a white glint.
            /// </summary>
            private void Marker(VectorMesh m, float x, float y, float r, bool lit)
            {
                float lift = r * 2.2f;
                float cy = y + lift;
                // Where the sides leave the head toward the tip.
                float reach = (float)Math.Asin(r / lift);
                if (_level >= 2) m.Ellipse(x, y, r * 0.8f, r * 0.3f, 0f, _shadow.With(0.5f));
                float rim = r * 0.22f;
                Path outer = m.NewPath();
                outer.Add(x, y - rim);
                outer.Arc(x, cy, r + rim, r + rim, -reach, PI + reach, 10);
                m.Fill(outer, new Point(x, cy), new VectorMesh.Solid(_rim));
                Path body = m.NewPath();
                body.Add(x, y);
                body.Arc(x, cy, r, r, -reach, PI + reach, 10);
                m.Fill(body, new Point(x, cy), new VectorMesh.Rise(_deep, _pale, y, cy + r));
                m.Dot(x, cy, r * 0.38f, _rim);
                if (_level >= 3) m.Dot(x - r * 0.38f, cy + r * 0.38f, r * 0.2f, lit ? _light : _pale);
            }

            /// <summary>The top right corner turned down from II, its back paler than the face, a shadow under it.</summary>
            private void DogEar(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float f = Fold;
                float drop = Space.Compact ? 0.025f : 0.018f;
                m.Triangle(new Point(w - f, h - drop), new Point(w - drop, h - f), new Point(w - f - drop, h - f - drop), _shadow.With(0.5f));
                m.Triangle(new Point(w - f, h), new Point(w, h - f), new Point(w - f, h - f), Ink.Lerp(_deep, _pale, 0.5f));
                m.Line(w - f, h, w - f, h - f, Space.Compact ? 0.02f : 0.012f, _pale);
                m.Line(w - f, h - f, w, h - f, Space.Compact ? 0.02f : 0.012f, _deep);
            }
        }
    }
}
