using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>校音师 (EAR): a plate held between two tuning forks, I to III.</summary>
        private static SpecialPlateArt Tuner(in MedalStep step) => new TunerArt(step.Level);

        /// <summary>
        /// 校音师: an ear that tunes. Each end of the plate is a tuning fork's U, its two tines reaching out past
        /// the plate along the long sides, and past the text a fine waveform rings out and settles into a straight
        /// line that runs into the grade's divider: in tune. The tuning tightens with each level, the ringing dying
        /// sooner and the tines reaching further.
        /// Every level uses the same cyan at the same hue and saturation; only the light and dark range widens.
        /// I is flat: its lines all in one mid-tone of the cyan, its face lifted and evenly lit: short plain forks,
        /// one main line along each side, a single trace settling into the line.
        /// II spreads the cyan toward its deep and pale ends: longer tines with a light core and a tuning weight
        /// clamped on each tip, a fine inner line along each side, and a second trace beating against the first
        /// until both close into one.
        /// III has the full ramp and the white highlights: the longest tines, a stone ringing between each fork's
        /// tines and a stone where the beat settles.
        /// None of them moves.
        /// </summary>
        private sealed class TunerArt : SpecialPlateArt
        {
            // The cyan series: the cyan is the middle of its ramp, the teal its deep end, the pale and the white its lights.
            private static readonly Ink _seriesCyan = Ink.Of(129, 225, 229);
            private static readonly Ink _seriesTeal = Ink.Of(58, 164, 172);
            private static readonly Ink _seriesPale = Ink.Of(198, 244, 246);
            private static readonly Ink _seriesLight = Ink.Of(244, 255, 255);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(236, 254, 255);
            private static readonly Ink _textBottom = Ink.Of(164, 230, 234);

            private readonly int _level;
            private readonly Ink _cyan;
            private readonly Ink _teal;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at III.</summary>
            private readonly Ink _light;

            private readonly Ink _deep;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private readonly Path _wave = new Path();
            private readonly Path _echo = new Path();
            private float _waveLeft;
            private float _waveRight;
            private float _settle;

            public TunerArt(int level)
            {
                _level = Math.Max(1, Math.Min(3, level));
                // How far the cyan's range is spread: flat at I, partway at II, the full ramp at III.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.55f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _cyan = _seriesCyan;
                _teal = Ink.Lerp(_seriesCyan, _seriesTeal, tone);
                _pale = Ink.Lerp(_seriesCyan, _seriesPale, tone);
                _light = Ink.Lerp(_seriesCyan, _seriesLight, glint);
                // The darks are lifted below III at the same hue and saturation: the face lighter and flatter.
                _deep = Ink.Lerp(Ink.Of(22, 88, 96), Ink.Of(10, 52, 60), tone);
                _groundTop = Ink.Lerp(Ink.Of(36, 111, 121), Ink.Of(29, 94, 104), tone);
                _groundBottom = Ink.Lerp(Ink.Of(26, 86, 96), Ink.Of(13, 54, 64), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>Half the thickness of a tine.</summary>
            private float TineHalf => Space.Compact ? 0.07f : 0.045f;

            /// <summary>The middle of the upper tine, its outer edge flush with the plate's long side.</summary>
            private float TineY => Space.HalfHeight + 0.005f - TineHalf;

            /// <summary>How far the tines reach past the plate's end: further at each level.</summary>
            private float Reach => Space.Compact ? 0.17f + 0.055f * _level : 0.16f + 0.07f * _level;

            /// <summary>The radius of the fork's U where a tine turns into its base, along the tine's middle.</summary>
            private float BendRadius => TineHalf + (Space.Compact ? 0.07f : 0.09f);

            /// <summary>The plate with a fork's open U at each end: the slot between the tines stays open.</summary>
            protected override void Outline(Path path, float grow)
            {
                float w = Space.HalfWidth;
                float th = TineHalf;
                float outer = TineY + th + grow;
                float inner = TineY - th - grow;
                float crotch = w + th + grow;
                float tip = w + Reach + grow;
                float round = Math.Max(0.01f, BendRadius - th - grow);
                path.Add(-crotch, 0f);
                Bend(path, -1f, crotch + round, inner - round, round, PI, PI * 0.5f, 3);
                path.Add(-tip, inner);
                path.Add(-tip, outer);
                path.Add(tip, outer);
                path.Add(tip, inner);
                Bend(path, 1f, crotch + round, inner - round, round, PI * 0.5f, PI, 3);
                Bend(path, 1f, crotch + round, -inner + round, round, PI, PI * 1.5f, 3);
                path.Add(tip, -inner);
                path.Add(tip, -outer);
                path.Add(-tip, -outer);
                path.Add(-tip, -inner);
                Bend(path, -1f, crotch + round, -inner + round, round, PI * 1.5f, PI, 3);
            }

            protected override void Arrange()
            {
                _wave.Clear();
                _echo.Clear();
                if (!HasGrade) return;
                // The wave runs from clear of the text to just short of the grade's divider.
                bool compact = Space.Compact;
                _waveRight = Space.Grade - (compact ? 0.03f : 0.02f);
                _waveLeft = Math.Max(Space.TextEnd + (compact ? 0.16f : 0.26f), _waveRight - 1.8f);
                float length = _waveRight - _waveLeft;
                if (length < 0.6f) return;
                // Tighter tuning each level: the beat dies away sooner and the straight line is longer.
                float share = _level == 1 ? 0.7f : _level == 2 ? 0.56f : 0.44f;
                _settle = _waveLeft + length * share;
                float period = compact ? 0.22f : 0.16f;
                float swing = compact ? 0.2f : 0.17f;
                int steps = Math.Max(8, (int)((_settle - _waveLeft) / period * 10f));
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    float x = VectorMesh.Mix(_waveLeft, _settle, t);
                    float fade = 0.5f + 0.5f * (float)Math.Cos(PI * t);
                    float y = swing * fade * (float)Math.Sin(TAU * (x - _waveLeft) / period);
                    _wave.Add(x, y);
                    _echo.Add(x, -y);
                }
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                PlateOutline(face, 0f, Corner.Cut, 0.05f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (!Space.Compact)
                {
                    Path band = m.NewPath();
                    LeftPart(band, Space.Band, Corner.Cut, 0.05f);
                    m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_teal.With(0.16f), _cyan.With(0.34f), -h, h));
                    m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(_level >= 3 ? 0.75f : 0.5f), _teal.With(0.6f));
                }

                if (_wave.Count > 0) Wave(m);
                if (HasGrade) Divider(m, Space.Grade);
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                for (int side = -1; side <= 1; side += 2)
                {
                    // The main line along each long side, from fork to fork; a sheen along it from II.
                    float y = side * (h - (compact ? 0.024f : 0.016f));
                    m.Line(-w, y, w, y, compact ? 0.062f : 0.042f, _cyan);
                    if (_level >= 2)
                    {
                        float sheen = y + (compact ? 0.012f : 0.008f);
                        m.Line(-w, sheen, w, sheen, compact ? 0.016f : 0.01f, _pale.With(_level >= 3 ? 0.8f : 0.45f));
                        // A fine inner line, from II.
                        float fine = side * (h - (compact ? 0.11f : 0.08f));
                        float end = w - TineHalf - 0.04f;
                        m.Line(-end, fine, end, fine, compact ? 0.022f : 0.012f, _cyan.With(0.55f));
                    }
                }

                for (int side = -1; side <= 1; side += 2) Fork(m, side);
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: an upright tuning fork, with a pair of sound rings for each level.
                var fork = new Path();
                fork.Add(-0.15f, 0.42f);
                fork.Arc(0f, 0.02f, 0.15f, 0.15f, PI, TAU, 8);
                fork.Add(0.15f, 0.42f);
                m.Stroke(fork, false, 0.075f, new VectorMesh.Rise(_teal, _pale, -0.15f, 0.42f));
                m.Line(0f, -0.12f, 0f, -0.34f, 0.08f, _cyan, _teal);
                m.Dot(0f, -0.38f, 0.06f, _cyan);
                for (int i = 0; i < _level; i++)
                {
                    float r = 0.27f + 0.075f * i;
                    Ink ring = _pale.With(0.85f - 0.2f * i);
                    m.ArcLine(0f, 0.26f, r, -0.42f, 0.42f, 0.03f, ring);
                    m.ArcLine(0f, 0.26f, r, PI - 0.42f, PI + 0.42f, 0.03f, ring);
                }
            }

            /// <summary>Adds an arc of the right-hand end, mirrored to the left when <paramref name="side"/> is -1.</summary>
            private static void Bend(Path path, float side, float x, float y, float r, float from, float to, int steps)
            {
                for (int i = 0; i <= steps; i++)
                {
                    float a = VectorMesh.Mix(from, to, (float)i / steps);
                    path.Add(side * (x + r * (float)Math.Cos(a)), y + r * (float)Math.Sin(a));
                }
            }

            /// <summary>The middle of a fork's U: out along the upper tine's tip, round the base, out to the lower tip.</summary>
            private void ForkPath(Path path, float side, float extra)
            {
                float w = Space.HalfWidth;
                float y = TineY;
                float r = BendRadius;
                float tip = w + Reach + extra;
                path.Add(side * tip, y);
                Bend(path, side, w + r, y - r, r, PI * 0.5f, PI, 5);
                Bend(path, side, w + r, -y + r, r, PI, PI * 1.5f, 5);
                path.Add(side * tip, -y);
            }

            /// <summary>
            /// A tuning fork at one end: a plain U at I; from II with a light core along each tine and a weight
            /// on each tip; at III with a stone ringing in the slot between the tines.
            /// </summary>
            private void Fork(VectorMesh m, int side)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float th = TineHalf;
                float reach = Reach;
                float rim = compact ? 0.02f : 0.013f;
                Path back = m.NewPath();
                ForkPath(back, side, rim);
                m.Stroke(back, false, 2f * (th + rim), _deep);
                Path body = m.NewPath();
                ForkPath(body, side, 0f);
                if (side > 0) m.Stroke(body, false, 2f * th, new VectorMesh.Across(_teal, _pale, w - th, w + reach));
                else m.Stroke(body, false, 2f * th, new VectorMesh.Across(_pale, _teal, -w - reach, -w + th));
                if (_level < 2) return;
                float y = TineY;
                float from = w + BendRadius;
                float to = w + reach;
                float block = compact ? 0.09f : 0.075f;
                float swell = th + (compact ? 0.025f : 0.018f);
                for (int end = -1; end <= 1; end += 2)
                {
                    // A light core along each tine, and a tuning weight clamped at its tip.
                    float core = end * y + th * 0.25f;
                    m.Line(side * from, core, side * (to - block), core, th * 0.5f, _light.With(_level >= 3 ? 0.85f : 0.6f));
                    Block(m, side * (to - block * 0.5f), end * y, block * 0.5f + rim, swell + rim, _deep);
                    Block(m, side * (to - block * 0.5f), end * y, block * 0.5f, swell, end > 0 ? _pale : _cyan);
                    m.Line(side * (to - block * 0.5f), end * y + swell * 0.55f, side * (to - block * 0.5f), end * y - swell * 0.55f, block * 0.3f, _light.With(_level >= 3 ? 0.9f : 0.5f));
                }

                if (_level < 3) return;
                float slot = w + th + (reach - th) * 0.55f;
                m.Diamond(side * slot, 0f, compact ? 0.075f : 0.056f, _cyan, _light);
            }

            /// <summary>A plain upright rectangle, four corners only.</summary>
            private static void Block(VectorMesh m, float x, float y, float halfWidth, float halfHeight, Ink ink)
            {
                m.Quad(new Point(x - halfWidth, y - halfHeight), new Point(x - halfWidth, y + halfHeight), new Point(x + halfWidth, y + halfHeight), new Point(x + halfWidth, y - halfHeight), ink);
            }

            /// <summary>
            /// The beat: a trace ringing out and settling into the straight line; from II a second trace beating
            /// against it, at III a white line along the settled part and a stone where it settles.
            /// </summary>
            private void Wave(VectorMesh m)
            {
                float width = Space.Compact ? 0.026f : 0.014f;
                if (_level >= 2) m.Stroke(_echo, false, width * 0.8f, _teal.With(0.75f));
                if (_level >= 2) m.Stroke(_wave, false, width, new VectorMesh.Across(_cyan.With(0.7f), _pale, _waveLeft, _settle));
                else m.Stroke(_wave, false, width, _cyan);
                m.Line(_settle, 0f, _waveRight, 0f, width * 1.6f, _cyan, _pale);
                if (_level >= 3)
                {
                    m.Line(_settle, 0f, _waveRight, 0f, width * 0.5f, _light.With(0.8f));
                    m.Diamond(_settle, 0f, Space.Compact ? 0.07f : 0.05f, _cyan, _light);
                }
            }

            /// <summary>The grade's divider, the line the beat settles into; with a light core from II.</summary>
            private void Divider(VectorMesh m, float x)
            {
                float half = Space.Compact ? 0.3f : 0.26f;
                float wide = Space.Compact ? 0.03f : 0.022f;
                float rim = Space.Compact ? 0.014f : 0.01f;
                m.Line(x, half + rim, x, -half - rim, wide + 2f * rim, _deep);
                m.Line(x, half, x, -half, wide, _pale, _teal);
                if (_level >= 2) m.Line(x, half - 0.04f, x, -half + 0.04f, wide * 0.4f, _light.With(0.75f));
            }
        }
    }
}
