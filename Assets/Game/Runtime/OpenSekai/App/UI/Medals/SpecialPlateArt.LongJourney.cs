using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>长途旅行 (LONG): a road running off into the distance past its milestones, I to III.</summary>
        private static SpecialPlateArt LongJourney(in MedalStep step) => new LongJourneyArt(step.Level);

        /// <summary>
        /// 长途旅行: a long way on one chart. Past the text a dashed road bends off to a vanishing point on the
        /// horizon before the grade, and milestones stand on the plate's top edge, each farther one smaller, as if
        /// along the road's far side. Each level adds a milestone and lifts the horizon, so the road reaches farther.
        /// Every level uses the same orange at the same hue and saturation; only the light and dark range widens.
        /// I is flat: one mid-tone frame line, one plain milestone, the road under a low horizon.
        /// II spreads the orange toward its deep and pale ends: a second milestone, painted caps on the milestones,
        /// a fine inner line and the road lit toward the horizon. III has the full ramp and the white highlights:
        /// a third milestone, the farthest horizon with a stone where the road meets it, and a stone at each end.
        /// None of them moves.
        /// </summary>
        private sealed class LongJourneyArt : SpecialPlateArt
        {
            // The orange series: the orange is the middle of its ramp, the deep its dark end, the pale and the white its lights.
            private static readonly Ink _seriesOrange = Ink.Of(254, 183, 129);
            private static readonly Ink _seriesDeep = Ink.Of(254, 162, 103);
            private static readonly Ink _seriesPale = Ink.Of(255, 214, 176);
            private static readonly Ink _seriesLight = Ink.Of(255, 247, 238);

            // The light text, the same at every level.
            private static readonly Ink _textTop = Ink.Of(255, 246, 236);
            private static readonly Ink _textBottom = Ink.Of(255, 204, 160);

            // How the road bends: below 1 it runs up first, then sweeps over to its vanishing point as it nears the horizon.
            private const float ROAD_BEND = 0.7f;
            private const int ROAD_STEPS = 14;

            // The milestones, nearest first: where each stands left of the grade, and how big it is.
            private static readonly float[] _stoneOffset = { 1.2f, 0.68f, 0.3f };
            private static readonly float[] _stoneSize = { 1f, 0.8f, 0.62f };

            private readonly int _level;
            private readonly Ink _orange;
            private readonly Ink _deep;
            private readonly Ink _pale;

            /// <summary>The brightest touch: white only at III.</summary>
            private readonly Ink _light;

            private readonly Ink _rim;
            private readonly Ink _groundTop;
            private readonly Ink _groundBottom;
            private bool _hasRoad;
            private float _roadLeft;
            private float _roadRight;
            private float _vanish;
            private float _horizon;

            public LongJourneyArt(int level)
            {
                _level = Math.Max(1, Math.Min(3, level));
                // How far the orange's range is spread: flat at I, partway at II, the full ramp at III.
                float tone = _level == 1 ? 0f : _level == 2 ? 0.55f : 1f;
                // The highlights lag behind, so white only comes in at the top.
                float glint = tone * tone;
                _orange = _seriesOrange;
                _deep = Ink.Lerp(_seriesOrange, _seriesDeep, tone);
                _pale = Ink.Lerp(_seriesOrange, _seriesPale, tone);
                _light = Ink.Lerp(_seriesOrange, _seriesLight, glint);
                // The darks are lifted below III at the same hue and saturation: the face lighter and flatter.
                _rim = Ink.Lerp(Ink.Of(104, 64, 34), Ink.Of(46, 27, 13), tone);
                _groundTop = Ink.Lerp(Ink.Of(159, 94, 36), Ink.Of(138, 78, 29), tone);
                _groundBottom = Ink.Lerp(Ink.Of(112, 64, 22), Ink.Of(88, 47, 15), tone);
            }

            internal override Ink TextTop => _textTop;

            internal override Ink TextBottom => _textBottom;

            internal override bool DividesGrade => true;

            private bool HasGrade => Space.Grade < Space.HalfWidth - 0.01f;

            /// <summary>Half the road's width where it comes in at the bottom edge.</summary>
            private float RoadHalf => 0.34f + 0.03f * _level;

            /// <summary>How far left of its vanishing point the road comes in.</summary>
            private float RoadReach => 0.22f + 0.06f * _level;

            /// <summary>Where the milestones are measured from: the grade's divider, or near the right end.</summary>
            private float StoneAnchor => HasGrade ? Space.Grade : Space.HalfWidth - 0.12f;

            private float StoneHalf => Space.Compact ? 0.14f : 0.07f;

            /// <summary>How far the nearest milestone stands over the plate's top edge.</summary>
            private float StoneRise => Space.Compact ? 0.24f : 0.15f;

            /// <summary>The plate with each milestone's arched head standing over its top edge.</summary>
            protected override void Outline(Path path, float grow)
            {
                float w = Space.HalfWidth + grow;
                float h = Space.HalfHeight + grow;
                float r = Math.Max(0.01f, Space.Radius + grow);
                path.Add(-w, 0f);
                path.Arc(-w + r, h - r, r, r, PI, PI * 0.5f, 4);
                for (int i = 0; i < _level; i++)
                {
                    StoneAt(i, out float x, out float half, out float top);
                    half += grow;
                    top += grow;
                    path.Add(x - half, h);
                    path.Arc(x, top - half, half, half, PI, 0f, 6);
                    path.Add(x + half, h);
                }

                path.Arc(w - r, h - r, r, r, PI * 0.5f, 0f, 4);
                path.Arc(w - r, -h + r, r, r, 0f, -PI * 0.5f, 4);
                path.Arc(-w + r, -h + r, r, r, -PI * 0.5f, -PI, 4);
            }

            protected override void Arrange()
            {
                _hasRoad = false;
                if (Space.Compact) return;
                // The road meets the horizon before the grade and starts clear of the text: wider and farther at each level.
                _roadRight = (HasGrade ? Space.Grade : Space.HalfWidth - 0.04f) - 0.1f;
                _vanish = _roadRight - 0.14f;
                _roadLeft = Math.Max(Space.TextEnd + 0.24f, _vanish - 0.9f - 0.3f * _level);
                _horizon = -0.08f + 0.1f * _level;
                _hasRoad = _vanish - RoadReach - RoadHalf >= Space.TextEnd + 0.2f;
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
                    m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_deep.With(0.16f), _orange.With(0.32f), -h, h));
                    m.Line(Space.Band, h, Space.Band, -h, 0.02f, _pale.With(_level >= 3 ? 0.75f : 0.5f), _deep.With(0.6f));
                    if (_hasRoad) Road(m);
                }

                if (HasGrade)
                {
                    // The grade's divider: a plain post, lit along its top from II.
                    float half = Space.Compact ? 0.3f : 0.26f;
                    float width = Space.Compact ? 0.04f : 0.024f;
                    m.Line(Space.Grade, half, Space.Grade, -half, width, _level >= 2 ? _pale : _orange, _deep);
                }
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                for (int i = 0; i < _level; i++) Stone(m, i);

                // The frame: one flat line at I; the deep-to-pale ramp from II, with a fine inner line.
                float width = compact ? 0.05f : 0.032f;
                Path line = m.NewPath();
                PlateOutline(line, -width * 0.5f, Corner.Round, 0f);
                if (_level == 1) m.Stroke(line, true, width, _orange);
                else m.Stroke(line, true, width, new VectorMesh.Rise(_deep, _pale, -h, h));
                if (_level >= 2)
                {
                    Path inner = m.NewPath();
                    PlateOutline(inner, -width - (compact ? 0.05f : 0.04f), Corner.Round, 0f);
                    m.Stroke(inner, true, compact ? 0.022f : 0.012f, _pale.With(_level >= 3 ? 0.55f : 0.4f));
                }

                if (_level < 3) return;
                // A stone at each end, white-hearted.
                for (int side = -1; side <= 1; side += 2)
                {
                    m.Diamond(side * (w + (compact ? 0.01f : 0.004f)), 0f, compact ? 0.09f : 0.055f, _orange, _light);
                }
            }

            internal override void Emblem(VectorMesh m)
            {
                // The series' emblem: a road bending off to the horizon, a milestone beside it for each level.
                const float HORIZON = 0.12f;
                const float FOOT = -0.44f;
                const float HALF = 0.33f;
                var near = new Point(-0.1f, FOOT);
                var vanish = new Point(0.1f, HORIZON);
                m.Line(-0.46f, HORIZON, 0.46f, HORIZON, 0.035f, _pale.With(0.8f));
                DrawRoad(m, near, HALF, vanish, 0.04f, 0.014f, 0.034f, _orange.With(0.5f), _orange, _pale, _pale);
                for (int i = _level - 1; i >= 0; i--)
                {
                    float v = i == 0 ? 0f : i == 1 ? 0.45f : 0.72f;
                    float scale = 1f - v;
                    Point foot = RoadPoint(near, HALF, vanish, v, 1.45f);
                    StoneShape(m, foot.X, foot.Y - 0.022f, 0.08f * scale + 0.024f, 0.22f * scale + 0.044f, new VectorMesh.Solid(_rim));
                    StoneShape(m, foot.X, foot.Y, 0.08f * scale, 0.22f * scale, new VectorMesh.Rise(_orange, _light, foot.Y, foot.Y + 0.22f * scale));
                }
            }

            /// <summary>Where milestone <paramref name="index"/> stands: its middle, half-width and the top of its head.</summary>
            private void StoneAt(int index, out float x, out float half, out float top)
            {
                float size = _stoneSize[index];
                float reach = Space.Compact ? 0.7f : 1f;
                x = Math.Max(-Space.HalfWidth + 0.4f, StoneAnchor - _stoneOffset[index] * reach);
                half = StoneHalf * (0.7f + 0.3f * size);
                top = Space.HalfHeight + StoneRise * size;
            }

            /// <summary>
            /// A milestone standing on the top edge: a plain arched stone at I; from II with a painted cap,
            /// at III with a white line down its face.
            /// </summary>
            private void Stone(VectorMesh m, int index)
            {
                StoneAt(index, out float x, out float half, out float top);
                float rim = Space.Compact ? 0.02f : 0.014f;
                float foot = Space.HalfHeight - (Space.Compact ? 0.06f : 0.05f);
                StoneShape(m, x, foot - rim, half + rim, top - foot + rim * 2f, new VectorMesh.Solid(_rim));
                if (_level == 1)
                {
                    StoneShape(m, x, foot, half, top - foot, new VectorMesh.Solid(_orange));
                    return;
                }

                StoneShape(m, x, foot, half, top - foot, new VectorMesh.Rise(_deep, _orange, foot, top));
                // The painted cap over the head.
                Path cap = m.NewPath();
                cap.Arc(x, top - half, half, half, PI, 0f, 6);
                m.Fill(cap, new Point(x, top - half * 0.5f), _pale);
                if (_level >= 3) m.Line(x - half * 0.4f, top - half * 1.2f, x - half * 0.4f, foot + 0.03f, 0.01f, _light.With(0.8f));
            }

            /// <summary>An arched stone from its foot at <paramref name="y"/>, <paramref name="tall"/> high.</summary>
            private static void StoneShape<T>(VectorMesh m, float x, float y, float half, float tall, in T shade) where T : struct, VectorMesh.IShade
            {
                Path path = m.NewPath();
                path.Add(x + half, y);
                path.Add(x - half, y);
                path.Arc(x, y + tall - half, half, half, PI, 0f, 6);
                m.Fill(path, new Point(x, y + tall * 0.5f), shade);
            }

            /// <summary>
            /// The road past the text: it comes in at the bottom edge and bends off to a vanishing point on the
            /// horizon, with its centre dashes; flat at I, lit toward the horizon from II, and at III a
            /// white-hearted stone where it meets the horizon.
            /// </summary>
            private void Road(VectorMesh m)
            {
                float half = RoadHalf;
                var near = new Point(_vanish - RoadReach, -Space.HalfHeight);
                var vanish = new Point(_vanish, _horizon);

                // The horizon, brightest where the road meets it.
                Ink sky = _pale.With(_level >= 3 ? 0.85f : _level == 2 ? 0.7f : 0.55f);
                m.Line(_roadLeft - 0.14f, _horizon, _vanish, _horizon, 0.014f, sky.With(0f), sky);
                m.Line(_vanish, _horizon, _roadRight + 0.04f, _horizon, 0.014f, sky, sky.With(0f));

                Ink far = _level == 1 ? _orange : _pale.With(0.75f);
                DrawRoad(m, near, half, vanish, 0.018f, 0.006f, 0.016f, _orange.With(0.16f), _orange, far, _pale.With(_level >= 2 ? 0.85f : 0.7f));
                if (_level >= 3) m.Diamond(_vanish, _horizon, 0.05f, _orange, _light);
            }

            /// <summary>
            /// A point on a road that bends off to its vanishing point: <paramref name="v"/> is 0 at its near end
            /// and 1 at the horizon, <paramref name="side"/> -1 to 1 from one edge to the other.
            /// </summary>
            private static Point RoadPoint(Point near, float nearHalf, Point vanish, float v, float side)
            {
                float reach = (float)Math.Pow(1f - v, ROAD_BEND);
                float x = vanish.X + (near.X - vanish.X) * reach + side * nearHalf * (1f - v);
                return new Point(x, VectorMesh.Mix(near.Y, vanish.Y, v));
            }

            /// <summary>The road's surface, its two edges and its centre dashes, shorter, closer and finer as they go.</summary>
            private static void DrawRoad(VectorMesh m, Point near, float nearHalf, Point vanish, float edge, float thin, float thick, Ink fill, Ink edgeNear, Ink edgeFar, Ink dash)
            {
                var left = new Path();
                var right = new Path();
                for (int i = 0; i <= ROAD_STEPS; i++)
                {
                    float v = (float)i / ROAD_STEPS;
                    left.Add(RoadPoint(near, nearHalf, vanish, v, -1f));
                    right.Add(RoadPoint(near, nearHalf, vanish, v, 1f));
                }

                m.Strip(left, right, fill, fill.Fade(0.6f));
                m.Stroke(left, false, edge, new VectorMesh.Ramp(edgeNear, edgeFar));
                m.Stroke(right, false, edge, new VectorMesh.Ramp(edgeNear, edgeFar));
                float u = 0.04f;
                while (u < 0.86f)
                {
                    float next = u + (1f - u) * 0.3f;
                    Point a = RoadPoint(near, nearHalf, vanish, u, 0f);
                    Point b = RoadPoint(near, nearHalf, vanish, VectorMesh.Mix(u, next, 0.55f), 0f);
                    m.Line(a.X, a.Y, b.X, b.Y, thin + thick * (1f - u), dash);
                    u = next;
                }
            }
        }
    }
}
