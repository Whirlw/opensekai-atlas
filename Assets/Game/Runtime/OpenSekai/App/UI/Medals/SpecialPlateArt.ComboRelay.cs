using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>全连接力 (CHAIN): a run of interlocking links set into the frame, I to IV.</summary>
        private static SpecialPlateArt ComboRelay(in MedalStep step) => new ComboRelayArt(step.Level);

        /// <summary>
        /// 全连接力: full combos passed on like a relay. A short chain of interlocking oval links is set into the top
        /// and the bottom frame line, each link passing over its neighbour at one crossing and under it at the other,
        /// and both chains end in a link over the grade's divider, which hangs between them.
        /// Each level adds one link to both chains: three at I, six at IV.
        /// Every level uses the same orange at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one frame line and its links all in one mid-tone of the orange, its face lifted and even.
        /// II spreads the orange toward its deep and pale ends and adds a fine inner line.
        /// III adds a stone at each end of the frame and a light along the top of every link.
        /// IV has the full ramp with white lights and a stone on the divider; as the rare one,
        /// a light passes from link to link toward the grade.
        /// </summary>
        private sealed class ComboRelayArt : SpecialPlateArt
        {
            /// <summary>How long one pass of the light takes, in seconds, rest included.</summary>
            private const float PERIOD = 4f;

            /// <summary>The share of the period the light spends travelling along the chain.</summary>
            private const float TRAVEL = 0.72f;

            // The orange series: the orange is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesOrange = Ink.Of(254, 188, 118);
            private static readonly Ink _seriesDeep = Ink.Of(253, 161, 88);
            private static readonly Ink _seriesPale = Ink.Of(255, 222, 172);
            private static readonly Ink _seriesLight = Ink.Of(255, 249, 238);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(255, 246, 232);
            private static readonly Ink _textBottom = Ink.Of(255, 208, 152);

            /// <summary>The links of the band's emblem.</summary>
            private static readonly Gauge _emblemGauge = new Gauge(0.17f, 0.105f, 0.055f, 0.02f, 0.25f);

            private readonly int _level;
            private readonly int _links;
            private readonly Ink _orange;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at IV.</summary>
            private readonly Ink _light;

            /// <summary>The dark edge that keeps links apart where they cross.</summary>
            private readonly Ink _edge;

            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;

            private Gauge _gauge;
            private float _lineY;
            private float _anchor;

            public ComboRelayArt(int level)
            {
                _level = Math.Max(1, Math.Min(4, level));
                _links = _level + 2;
                // How far the orange's range is spread: flat at I, the full ramp at IV.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.42f : _level == 3 ? 0.74f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _orange = _seriesOrange;
                _deep = Ink.Lerp(_seriesOrange, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesOrange, _seriesPale, tone);
                _light = Ink.Lerp(_seriesOrange, _seriesLight, glint);
                // The darks are lifted below IV at the same hue and saturation: the face lighter and flatter.
                _edge = Ink.Lerp(Ink.Of(82, 46, 20), Ink.Of(42, 22, 8), tone);
                _groundTop = Ink.Lerp(Ink.Of(156, 87, 34), Ink.Of(141, 80, 30), tone);
                _groundBottom = Ink.Lerp(Ink.Of(125, 67, 25), Ink.Of(92, 47, 16), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>How far the frame line sits in from the face's edge.</summary>
            private float Inset => Space.Compact ? 0.018f : 0.012f;

            /// <summary>The outer left end of the chain, where the frame line runs into its first link.</summary>
            private float ChainLeft => LinkX(0) - _gauge.Half;

            /// <summary>The outer right end of the chain.</summary>
            private float ChainRight => _anchor + _gauge.Half;

            private float DividerHalf => Space.Compact ? 0.026f : 0.016f;

            /// <summary>How far the divider reaches up and down: into the hole of the link above and below it.</summary>
            private float DividerTall => _lineY - _gauge.Tall + _gauge.Wire * 1.7f;

            /// <summary>A rounded plate, its ends round.</summary>
            protected override void Outline(Path path, float grow)
            {
                float w = Space.HalfWidth + grow;
                float h = Space.HalfHeight + grow;
                float r = Math.Max(0.001f, Space.Radius + grow);
                path.Add(-w, 0f);
                path.Arc(-w + r, h - r, r, r, PI, PI * 0.5f, 6);
                path.Arc(w - r, h - r, r, r, PI * 0.5f, 0f, 6);
                path.Arc(w - r, -h + r, r, r, 0f, -PI * 0.5f, 6);
                path.Arc(-w + r, -h + r, r, r, -PI * 0.5f, -PI, 6);
            }

            protected override void Arrange()
            {
                bool compact = Space.Compact;
                // The links are drawn bigger on the small plates so their holes still show.
                _gauge = compact ? new Gauge(0.22f, 0.135f, 0.056f, 0.018f, 0.31f) : new Gauge(0.125f, 0.072f, 0.028f, 0.009f, 0.18f);
                _lineY = Space.HalfHeight - Inset;
                float span = (_links - 1) * _gauge.Pitch;
                float end = Space.HalfWidth - Math.Max(0f, Space.Radius) - 0.06f;
                float start = compact ? -end : Space.Band + 0.2f;
                float room;
                if (HasGrade)
                {
                    // The chain ends over the grade's divider and reaches back toward the band.
                    _anchor = Space.Grade;
                    room = _anchor - start;
                }
                else
                {
                    // Without a grade the chain sits in the middle of the long sides.
                    _anchor = span * 0.5f;
                    room = end - start;
                }

                // A plate too short for the whole chain gets smaller links, never fewer.
                float length = HasGrade ? span + _gauge.Half : span + 2f * _gauge.Half;
                if (length > room && room > 0f)
                {
                    _gauge = _gauge.Scaled(room / length);
                    if (!HasGrade) _anchor = (_links - 1) * _gauge.Pitch * 0.5f;
                }
            }

            internal override void Ground(VectorMesh m)
            {
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                Outline(face, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                if (Space.Compact) return;

                // The band: the left end of the face, tinted with the orange.
                float r = Math.Max(0.001f, Space.Radius);
                Path band = m.NewPath();
                band.Add(Space.Band, h);
                band.Arc(-w + r, h - r, r, r, PI * 0.5f, PI, 6);
                band.Arc(-w + r, -h + r, r, r, PI, PI * 1.5f, 6);
                band.Add(Space.Band, -h);
                m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.18f), _orange.With(0.34f), -h, h));
                m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(_level >= 3 ? 0.75f : 0.55f), _deep.With(0.6f));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                // The frame line, broken where the chains are set into it; a fine inner line from II.
                float tuck = _gauge.Wire * 0.5f;
                Run(m, Inset, ChainLeft + tuck, ChainRight - tuck, compact ? 0.056f : 0.034f, new VectorMesh.Rise(_deep, _pale, -h, h));
                if (_level >= 2)
                {
                    float inner = Inset + (compact ? 0.075f : 0.052f);
                    Run(m, inner, ChainLeft - 0.02f, ChainRight + 0.02f, compact ? 0.02f : 0.012f, new VectorMesh.Solid(_pale.With(0.55f)));
                }

                if (HasGrade) Divider(m);
                for (int side = -1; side <= 1; side += 2) Chain(m, LinkX(0), side * _lineY, _links, _gauge);
                if (HasGrade) Hang(m);

                if (_level < 3) return;
                // A stone at each end of the frame from III, and one on the divider at IV.
                float end = Space.HalfWidth - Inset;
                float size = compact ? 0.07f : 0.052f;
                Ink heart = _level >= 4 ? _light : _pale;
                m.Diamond(-end, 0f, size, _orange, heart);
                m.Diamond(end, 0f, size, _orange, heart);
                if (_level >= 4 && HasGrade) m.Diamond(_anchor, 0f, size * 1.15f, _orange, _light);
            }

            /// <summary>IV only: a light passes from link to link toward the grade, then down the divider.</summary>
            internal override void FrameMotion(VectorMesh m, float time)
            {
                float phase = (time % PERIOD + PERIOD) % PERIOD / PERIOD;
                float at = phase / TRAVEL * (_links + 1.4f) - 0.7f;
                float reach = _gauge.Reach;
                for (int i = 0; i <= _links; i++)
                {
                    float lit = VectorMesh.Smooth(0f, 1f, VectorMesh.Clamp01(1f - Math.Abs(at - i) / 0.85f));
                    if (lit <= 0.01f) continue;
                    Ink glow = _light.With(lit);
                    if (i == _links)
                    {
                        if (!HasGrade) continue;
                        float tall = DividerTall - 2f * _gauge.Wire;
                        m.Line(_anchor, tall, _anchor, -tall, DividerHalf * 1.2f, glow);
                        continue;
                    }

                    // The lit link's whole wire, then its neighbours' wires laid back over it where they pass over it.
                    float x = LinkX(i);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float y = side * _lineY;
                        var wire = new VectorMesh.Rise(_deep, _pale, y - _gauge.Tall, y + _gauge.Tall);
                        Path path = m.NewPath();
                        Loop(path, x, y, _gauge);
                        m.Stroke(path, true, _gauge.Wire * 0.8f, glow);
                        if (i + 1 < _links) Crossing(m, x + _gauge.Pitch - reach, y, PI - _gauge.Cross, _gauge, wire);
                        if (i > 0) Crossing(m, x - _gauge.Pitch + reach, y, -_gauge.Cross, _gauge, wire);
                    }
                }
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: three interlocking links, rising to the right.
                m.Place(0f, 0f, PI * 0.25f);
                Chain(m, -_emblemGauge.Pitch, 0f, 3, _emblemGauge);
                m.Place(0f, 0f);
            }

            /// <summary>Where link <paramref name="i"/> sits, 0 the leftmost; the last one is over the divider.</summary>
            private float LinkX(int i) => _anchor - (_links - 1 - i) * _gauge.Pitch;

            /// <summary>
            /// A chain of <paramref name="count"/> links from <paramref name="left"/> rightward: plain loops of wire, lit
            /// from below to above with a light along their tops from III, then at every crossing the wire on top
            /// laid again with a dark edge: the right link over the left above, the left over the right below.
            /// </summary>
            private void Chain(VectorMesh m, float left, float y, int count, in Gauge g)
            {
                var wire = new VectorMesh.Rise(_deep, _pale, y - g.Tall, y + g.Tall);
                float bend = g.Bend;
                float reach = g.Reach;
                for (int i = 0; i < count; i++)
                {
                    float x = left + i * g.Pitch;
                    Path path = m.NewPath();
                    Loop(path, x, y, g);
                    m.Stroke(path, true, g.Wire, wire);
                    if (_level >= 3) m.Line(x - reach, y + bend, x + reach, y + bend, g.Wire * 0.4f, _light.With(0.85f));
                }

                for (int i = 1; i < count; i++)
                {
                    float x = left + i * g.Pitch;
                    Crossing(m, x - reach, y, PI - g.Cross, g, wire);
                    Crossing(m, x - g.Pitch + reach, y, -g.Cross, g, wire);
                }
            }

            /// <summary>The middle of a link's wire: an oval round its two round ends.</summary>
            private static void Loop(Path path, float x, float y, in Gauge g)
            {
                path.Arc(x + g.Reach, y, g.Bend, g.Bend, -PI * 0.5f, PI * 0.5f, 5);
                path.Arc(x - g.Reach, y, g.Bend, g.Bend, PI * 0.5f, PI * 1.5f, 5);
            }

            /// <summary>The short piece of a link's round end, about <paramref name="angle"/>, that passes over another wire.</summary>
            private void Crossing(VectorMesh m, float x, float y, float angle, in Gauge g, in VectorMesh.Rise wire)
            {
                Path path = m.NewPath();
                path.Arc(x, y, g.Bend, g.Bend, angle - g.Span, angle + g.Span, 3);
                m.Stroke(path, false, g.Wire + 2f * g.Rim, _edge);
                m.Stroke(path, false, g.Wire, wire);
            }

            /// <summary>The wire of the links over the divider laid again over its ends, so it hangs from them.</summary>
            private void Hang(VectorMesh m)
            {
                float reach = DividerHalf * 2.4f;
                float y = _lineY - _gauge.Bend;
                for (int side = -1; side <= 1; side += 2)
                {
                    // The upper link's lower wire and the lower link's upper wire.
                    Ink ink = Ink.Lerp(_deep, _pale, side > 0 ? 0.15f : 0.85f);
                    m.Line(_anchor - reach, side * y, _anchor + reach, side * y, _gauge.Wire + 2f * _gauge.Rim, _edge);
                    m.Line(_anchor - reach, side * y, _anchor + reach, side * y, _gauge.Wire, ink);
                }
            }

            /// <summary>The grade's divider: an upright link hung between the two chains, cored from II.</summary>
            private void Divider(VectorMesh m)
            {
                float tall = DividerTall;
                float half = DividerHalf;
                float rim = _gauge.Rim;
                Bar(m, _anchor, 0f, half + rim, tall + rim, new VectorMesh.Solid(_edge));
                Bar(m, _anchor, 0f, half, tall, new VectorMesh.Rise(_deep, _pale, -tall, tall));
                if (_level >= 2) m.Line(_anchor, tall - half * 2f, _anchor, -tall + half * 2f, half * 0.6f, _light.With(0.6f));
            }

            /// <summary>
            /// A line round the face <paramref name="inset"/> in from its edge, in two runs: round the left end up to
            /// <paramref name="left"/> and round the right end back from <paramref name="right"/>, open between.
            /// </summary>
            private void Run<T>(VectorMesh m, float inset, float left, float right, float width, in T shade) where T : struct, VectorMesh.IShade
            {
                float w = Space.HalfWidth - inset;
                float h = Space.HalfHeight - inset;
                float r = Math.Max(0.001f, Space.Radius - inset);
                Path path = m.NewPath();
                path.Add(left, h);
                path.Arc(-w + r, h - r, r, r, PI * 0.5f, PI, 6);
                path.Arc(-w + r, -h + r, r, r, PI, PI * 1.5f, 6);
                path.Add(left, -h);
                m.Stroke(path, false, width, shade);
                path = m.NewPath();
                path.Add(right, h);
                path.Arc(w - r, h - r, r, r, PI * 0.5f, 0f, 6);
                path.Arc(w - r, -h + r, r, r, 0f, -PI * 0.5f, 6);
                path.Add(right, -h);
                m.Stroke(path, false, width, shade);
            }

            /// <summary>A bar with round ends, upright or lying as it is taller or wider; lighter than a box.</summary>
            private static void Bar<T>(VectorMesh m, float x, float y, float half, float tall, in T shade) where T : struct, VectorMesh.IShade
            {
                Path path = m.NewPath();
                if (half <= tall)
                {
                    path.Arc(x, y + tall - half, half, half, 0f, PI, 6);
                    path.Arc(x, y - tall + half, half, half, PI, TAU, 6);
                }
                else
                {
                    path.Arc(x + half - tall, y, tall, tall, -PI * 0.5f, PI * 0.5f, 6);
                    path.Arc(x - half + tall, y, tall, tall, PI * 0.5f, PI * 1.5f, 6);
                }

                m.Fill(path, new Point(x, y), shade);
            }

            /// <summary>The size of the links in one chain and where neighbouring links cross.</summary>
            private readonly struct Gauge
            {
                public Gauge(float half, float tall, float wire, float rim, float pitch)
                {
                    Half = half;
                    Tall = tall;
                    Wire = wire;
                    Rim = rim;
                    Pitch = pitch;
                    float bend = tall - wire * 0.5f;
                    float gap = pitch - 2f * (half - tall);
                    float share = Math.Max(0f, Math.Min(1f, gap / (2f * bend)));
                    Cross = (float)Math.Acos(share);
                    // The wires cross at twice this angle off parallel; the piece laid over must cover the other wire and its edge.
                    float slant = Math.Max(0.5f, (float)Math.Sin(2f * Math.Asin(share)));
                    float cover = ((wire + 2f * rim) * 0.5f / slant + wire * 0.35f) / bend;
                    Span = Math.Max(0.05f, Math.Min(cover, Math.Min(Cross, PI * 0.5f - Cross) + 0.02f));
                }

                /// <summary>Half the link's outer length.</summary>
                public float Half { get; }

                /// <summary>Half the link's outer height.</summary>
                public float Tall { get; }

                public float Wire { get; }

                /// <summary>The width of the dark edge on each side of the wire.</summary>
                public float Rim { get; }

                /// <summary>From one link's middle to the next.</summary>
                public float Pitch { get; }

                /// <summary>The angle on a link's right end where it crosses the next link.</summary>
                public float Cross { get; }

                /// <summary>How far either side of the crossing the piece laid over reaches, as an angle.</summary>
                public float Span { get; }

                /// <summary>The radius of the wire's middle round each end.</summary>
                public float Bend => Tall - Wire * 0.5f;

                /// <summary>From the link's middle to the centre of each round end.</summary>
                public float Reach => Half - Tall;

                public Gauge Scaled(float zoom) => new Gauge(Half * zoom, Tall * zoom, Wire * zoom, Rim * zoom, Pitch * zoom);
            }
        }
    }
}
