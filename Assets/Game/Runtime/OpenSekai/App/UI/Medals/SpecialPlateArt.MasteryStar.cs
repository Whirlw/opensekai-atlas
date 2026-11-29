using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>皆传 FCLVL 13: a star, a sun burning in the plate's right end.</summary>
        private static SpecialPlateArt StarFullCombo(in MedalStep step) => new StarFullComboArt();

        /// <summary>
        /// 皆传 FCLVL 13 (Lv.38): a sun. The plate's right end swells into a round window that
        /// breaks out of the top, the bottom and the end, and a sun burns in it where the grade would
        /// be written: a limb-darkened globe with a corona, inside a graduated ring, with a crown of
        /// rays standing on the frame all round it. An orbit ring leans round the whole window, its
        /// far half behind the sun and its near half over the frame; wider orbits sweep across the face
        /// under the text, lit by beams from the sun, among a few faint points of light.
        /// It moves as a body in space: sunspots and faculae ride the turning globe, foreshortened
        /// toward the limb; planets go round the ring, hidden behind the sun, a dark dot crossing in
        /// front of it; prominences loop off the limb, the corona breathes and a wind streams down the
        /// face. Two lights leave the left end, run along both sides and set off the rays one by one
        /// until they meet at the far side of the sun, which flares: a shock ring and sparks leave it.
        /// The chip and the thumbnail keep the window, the sun, the rays and the ring.
        /// </summary>
        private sealed class StarFullComboArt : SpecialPlateArt
        {
            private const float LAP = 6f;

            /// <summary>The share of a lap at which the two lights meet.</summary>
            private const float MEET = 0.7f;

            /// <summary>Seconds for the globe to turn once, and for a planet to go round the ring.</summary>
            private const float SPIN = 10f;
            private const float YEAR = 7.5f;

            /// <summary>How the ring leans, how the sun's axis leans sideways and toward the eye.</summary>
            private const float TILT = -0.2f;
            private const float AXIS = 0.3f;
            private const float LEAN = 0.38f;
            private const int RAYS = 24;
            private const int SPOTS = 16;
            private const int DISC_RAYS = 16;
            private const float DISC_RIM = 0.482f;

            /// <summary>The finest the globe's surface is cut: rings round its middle, and cells in a ring.</summary>
            private const int MAX_RINGS = 6;
            private const int MAX_SECTORS = 24;

            /// <summary>How far out the surface reaches, against the globe, and how fine its plasma is.</summary>
            private const float SURFACE = 0.975f;
            private const float GRAIN = 2.3f;

            private static readonly Ink _top = Ink.Of(255, 244, 200);
            private static readonly Ink _deep = Ink.Of(255, 160, 70);
            private static readonly Ink _gold = Ink.Of(255, 208, 124);
            private static readonly Ink _white = Ink.Of(255, 253, 242);
            private static readonly Ink _ember = Ink.Of(255, 122, 72);
            private static readonly Ink _limb = Ink.Of(255, 112, 40);
            private static readonly Ink _sunCore = Ink.Of(255, 248, 200);
            private static readonly Ink _sunEdge = Ink.Of(255, 172, 62);
            private static readonly Ink _lane = Ink.Of(240, 122, 34);
            private static readonly Ink _plasma = Ink.Of(255, 196, 88);
            private static readonly Ink _hot = Ink.Of(255, 252, 226);
            private static readonly Ink _spot = Ink.Of(226, 104, 34);
            private static readonly Ink _umbra = Ink.Of(150, 56, 26);
            private static readonly Ink _planet = Ink.Of(74, 44, 52);
            private static readonly Ink _groundTop = Ink.Of(70, 50, 86);
            private static readonly Ink _groundBottom = Ink.Of(30, 20, 42);
            private static readonly Ink _windowCore = Ink.Of(132, 64, 44);
            private static readonly Ink _windowRim = Ink.Of(36, 22, 46);

            private static readonly float _cosAxis = (float)Math.Cos(AXIS);
            private static readonly float _sinAxis = (float)Math.Sin(AXIS);
            private static readonly float _cosLean = (float)Math.Cos(LEAN);
            private static readonly float _sinLean = (float)Math.Sin(LEAN);
            private static readonly float[] _orbitReach = { 1.35f, 2.3f, 3.5f };
            private static readonly float[] _orbitDepth = { 0.2f, 0.29f, 0.35f };
            private static readonly float[] _loopAt = { 0.75f, 2.55f, 4.25f, 5.5f };

            private readonly float[] _spotLat = new float[SPOTS];
            private readonly float[] _spotLon = new float[SPOTS];
            private readonly float[] _spotSize = new float[SPOTS];
            private readonly float[] _rayAngle = new float[RAYS];
            private readonly float[] _rayLength = new float[RAYS];
            private readonly float[] _rayAt = new float[RAYS];
            private readonly float[] _orbits = new float[3];
            private readonly Path _back = new Path();
            private readonly Ink[] _surface = new Ink[(MAX_RINGS + 1) * MAX_SECTORS];
            private int _rayCount;
            private int _orbitCount;
            private float _cx;
            private float _bulge;
            private float _globe;
            private float _ring;
            private bool _capped;

            internal StarFullComboArt()
            {
                for (int i = 0; i < SPOTS; i++)
                {
                    _spotLat[i] = (Hash(i + 3) * 2f - 1f) * 0.95f;
                    _spotLon[i] = (i + Hash(i + 71) * 0.7f) * TAU / SPOTS;
                    _spotSize[i] = 0.09f + 0.09f * Hash(i + 29);
                }
            }

            internal override Ink TextTop => _top;

            internal override Ink TextBottom => Ink.Of(255, 204, 122);

            internal override bool HasDisc => true;

            internal override bool Animated => true;

            internal override bool DrawsGrade => true;

            internal override bool DividesGrade => true;

            private float Outer => Space.Compact ? 0.09f : 0.062f;

            protected override void Outline(Path path, float grow)
            {
                Layout();
                Shape(path, grow);
            }

            protected override void Arrange()
            {
                Layout();
                bool compact = Space.Compact;
                float outer = Outer;
                float open = (float)Math.Asin(Math.Min(0.999f, (Space.HalfHeight + outer) / (_bulge + outer)));

                // The rays stand where the window is outside the plate.
                _rayCount = 0;
                for (int i = 0; i < RAYS; i++)
                {
                    float angle = i * TAU / RAYS;
                    float from = Math.Abs(angle > PI ? angle - TAU : angle);
                    if (from > PI - open - 0.14f || (!_capped && from < open + 0.14f)) continue;
                    float length = compact ? 0.13f : 0.22f;
                    if (i % 2 == 1) length *= 0.5f;
                    else if (i % 6 == 0 && !compact) length += 0.04f;
                    _rayAngle[_rayCount] = angle;
                    _rayLength[_rayCount] = length;
                    _rayAt[_rayCount] = Along(Point.Polar(angle, _bulge) + new Point(_cx, 0f));
                    _rayCount++;
                }

                // The wide orbits on the face, as many as there is room for.
                _orbitCount = 0;
                if (compact) return;
                float room = _cx - Space.Band - 0.12f;
                float last = 0.45f;
                for (int i = 0; i < _orbitReach.Length; i++)
                {
                    float reach = Math.Min(_orbitReach[i], room);
                    if (reach < last + 0.45f) break;
                    _orbits[_orbitCount++] = reach;
                    last = reach;
                }
            }

            internal override void Ground(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                m.Box(0f, 0f, w, h, Space.Radius, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));
                Path path;
                if (!compact)
                {
                    // Far points of light.
                    float span = _cx - _bulge - 0.2f - Space.Band;
                    for (int i = 0; i < 14; i++)
                    {
                        float x = Space.Band + 0.1f + span * Hash(i + 11);
                        float y = (Hash(i + 53) - 0.5f) * 0.66f;
                        m.Dot(x, y, 0.007f + 0.008f * Hash(i + 97), _top.With(0.2f + 0.4f * Hash(i + 5)));
                    }

                    path = m.NewPath();
                    LeftPart(path, Space.Band, Corner.Round, 0f);
                    m.Fill(path, new Point((Space.Band - w) * 0.5f, 0f),
                        new VectorMesh.Rise(_ember.With(0.22f), _gold.With(0.46f), -0.4f, 0.4f));
                    m.Line(Space.Band, h, Space.Band, -h, 0.03f, _top.With(0.95f), _deep.With(0.9f));
                    m.Line(Space.Band, h, Space.Band, -h, 0.009f, _white.With(0.8f));

                    // The sun's light down the face.
                    float far = Math.Max(Space.Band + 0.2f, _cx - 3.4f);
                    var source = new Point(_cx - _bulge + 0.04f, 0f);
                    m.Beam(source, new Point(far, 0.17f), 0.1f, 0.34f, _gold.With(0.2f), _gold.With(0f));
                    m.Beam(source, new Point(far, -0.03f), 0.1f, 0.3f, _top.With(0.16f), _top.With(0f));
                    m.Beam(source, new Point(far, -0.2f), 0.1f, 0.34f, _ember.With(0.2f), _ember.With(0f));

                    for (int i = 0; i < _orbitCount; i++)
                    {
                        float reach = _orbits[i];
                        float cut = (float)Math.Acos(-Math.Min(0.999f, 0.5f / reach));
                        path = m.NewPath();
                        path.Arc(_cx, 0f, reach, _orbitDepth[i], cut, TAU - cut, 26 + 10 * i);
                        m.Stroke(path, false, 0.012f, new Leaving(_gold.With(0.5f), _cx - 0.55f, 0.4f, _cx - reach));
                    }
                }

                // The window the sun burns in.
                path = m.NewPath();
                path.Arc(_cx, 0f, _bulge, _bulge, 0f, TAU, 48, false);
                m.Fill(path, new Point(_cx, 0f), new Radial(new Point(_cx, 0f), _windowCore, _windowRim, _bulge));
                if (!compact)
                {
                    float scale = (_globe + _bulge) * 0.5f + 0.015f;
                    m.Ring(_cx, 0f, scale, 0.008f, _gold.With(0.4f));
                    for (int i = 0; i < 36; i++)
                    {
                        Point a = Point.Polar(i * TAU / 36f, scale);
                        Point b = Point.Polar(i * TAU / 36f, scale + (i % 3 == 0 ? 0.045f : 0.022f));
                        m.Line(_cx + a.X, a.Y, _cx + b.X, b.Y, 0.008f, _gold.With(i % 3 == 0 ? 0.7f : 0.4f));
                    }
                }

                // The far half of the ring, behind the sun.
                path = m.NewPath();
                path.Arc(_cx, 0f, _ring, _ring * 0.26f, 0f, PI, 24, true, TILT);
                m.Stroke(path, false, compact ? 0.03f : 0.02f, _deep.With(0.6f));

                m.Glow(_cx, 0f, _globe * 1.75f, _globe * 1.75f, _ember.With(0.55f));
                m.Glow(_cx, 0f, _globe * 1.4f, _globe * 1.4f, _gold.With(0.5f));
                for (int i = 0; i < 16; i++)
                {
                    float angle = (i + 0.5f) * TAU / 16f;
                    float reach = _globe + (i % 2 == 0 ? 0.17f : 0.1f) * (_globe / 0.32f);
                    m.Beam(Point.Polar(angle, _globe * 0.9f) + new Point(_cx, 0f), Point.Polar(angle, reach) + new Point(_cx, 0f),
                        0.1f, 0.012f, _top.With(0.6f), _deep.With(0f));
                }

                Globe(m, _cx, 0f, _globe, 4, 14);
            }

            internal override void GroundMotion(VectorMesh m, float time)
            {
                bool compact = Space.Compact;
                float turn = VectorMesh.Cycle(time, LAP);
                float burst = turn < MEET ? 0f : 1f - (turn - MEET) / (1f - MEET);
                burst *= burst;
                Path path;

                if (!compact)
                {
                    // The wind down the face.
                    float span = Math.Min(2.4f, _cx - _bulge - Space.Band - 0.35f);
                    for (int i = 0; span > 0.5f && i < 8; i++)
                    {
                        float life = VectorMesh.Cycle(time + i * 0.47f, 2.6f);
                        float x = _cx - _bulge - 0.04f - life * span;
                        float y = (Hash(i + 40) - 0.5f) * 0.56f * (0.45f + 0.55f * life);
                        float shown = (float)Math.Sin(life * PI) * 0.42f;
                        m.Line(x, y, x + 0.16f + 0.12f * Hash(i + 61), y, 0.012f, _top.With(shown), _top.With(0f));
                    }

                    // Worlds on the wide orbits, larger on the near side.
                    for (int i = 0; i < _orbitCount * 2; i++)
                    {
                        int orbit = i / 2;
                        float at = TAU * (VectorMesh.Cycle(time, 13f + 9f * orbit) + i * 0.5f + orbit * 0.31f);
                        float x = _cx + _orbits[orbit] * (float)Math.Cos(at);
                        float depth = (float)Math.Sin(at);
                        float shown = VectorMesh.Clamp01((_cx - 0.55f - x) / 0.4f);
                        if (shown <= 0f) continue;
                        float size = 0.022f * (1f - 0.4f * depth);
                        m.Dot(x, _orbitDepth[orbit] * depth, size * 1.9f, _gold.With(0.22f * shown));
                        m.Dot(x, _orbitDepth[orbit] * depth, size, _top.With(shown));
                    }
                }

                // The corona breathes, and leaps when the sun flares.
                for (int i = 0; i < 10; i++)
                {
                    float angle = i * TAU / 10f + time * 0.13f;
                    float reach = _globe * (1.5f + 0.3f * (float)Math.Sin(time * 1.4f + i * 2.1f) + 0.7f * burst);
                    m.Beam(Point.Polar(angle, _globe * 0.9f) + new Point(_cx, 0f), Point.Polar(angle, reach) + new Point(_cx, 0f),
                        0.12f, 0.02f, _gold.With(0.5f), _ember.With(0f));
                }

                // The plasma boils and turns with the globe.
                Surface(m, _cx, 0f, _globe, compact ? 4 : MAX_RINGS, compact ? 16 : MAX_SECTORS, time);

                // Prominences loop off the limb.
                for (int i = 0; i < (compact ? 2 : _loopAt.Length); i++)
                {
                    float life = VectorMesh.Cycle(time + i * 1.37f, 3.4f + 0.6f * i);
                    float shown = (float)Math.Sin(life * PI);
                    float height = _globe * (0.2f + 0.34f * VectorMesh.Smooth(0f, 0.6f, life));
                    float half = 0.17f + 0.04f * (i % 2);
                    float at = _loopAt[i] + 0.1f * (float)Math.Sin(time * 0.3f + i);
                    path = m.NewPath();
                    path.Add(Point.Polar(at - half, _globe * 0.97f) + new Point(_cx, 0f));
                    path.Curve(Point.Polar(at - half * 0.9f, _globe + height * 1.35f) + new Point(_cx, 0f),
                        Point.Polar(at + half * 0.9f, _globe + height * 1.35f) + new Point(_cx, 0f),
                        Point.Polar(at + half, _globe * 0.97f) + new Point(_cx, 0f), 12);
                    m.Stroke(path, false, _globe * 0.11f, _ember.With(0.55f * shown));
                    m.Stroke(path, false, _globe * 0.04f, _top.With(0.9f * shown));
                }

                Planet(m, time, 0f, false);
                Planet(m, time, 0.46f, false);

                // What rides the turning globe: sunspots with their penumbra, and bright faculae.
                float spin = TAU * VectorMesh.Cycle(time, SPIN);
                for (int i = 0; i < SPOTS; i++)
                {
                    float across = (float)Math.Cos(_spotLat[i]);
                    float x = across * (float)Math.Sin(_spotLon[i] + spin);
                    float y = (float)Math.Sin(_spotLat[i]);
                    float z = across * (float)Math.Cos(_spotLon[i] + spin);
                    float up = y * _cosLean - z * _sinLean;
                    float near = y * _sinLean + z * _cosLean;
                    if (near < 0.14f) continue;
                    float px = x * _cosAxis - up * _sinAxis;
                    float py = x * _sinAxis + up * _cosAxis;
                    float shown = VectorMesh.Smooth(0.14f, 0.5f, near);
                    float size = _spotSize[i] * _globe;
                    float angle = (float)Math.Atan2(py, px);
                    float sx = _cx + px * _globe * 0.97f;
                    float sy = py * _globe * 0.97f;
                    if (i % 3 == 0)
                    {
                        m.Ellipse(sx, sy, size * near, size, angle, _spot.With(0.6f * shown));
                        m.Ellipse(sx, sy, size * 0.5f * near, size * 0.5f, angle, _umbra.With(0.75f * shown));
                    }
                    else
                    {
                        m.Ellipse(sx, sy, size * 1.25f * near, size * 1.25f, angle, _white.With(0.42f * shown));
                    }
                }

                m.Glow(_cx, 0f, _globe * 1.25f, _globe * 1.25f, _white.With(0.12f + 0.06f * (float)Math.Sin(time * 2.3f) + 0.5f * burst));
            }

            internal override void Frame(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                float outer = Outer;
                var shade = new VectorMesh.Rise(_deep, _top, -h - 0.1f, h + 0.2f);
                Path path;
                if (!compact)
                {
                    path = m.NewPath();
                    Shape(path, -0.085f);
                    m.Stroke(path, true, 0.011f, _gold.With(0.45f));
                }

                path = m.NewPath();
                Shape(path, outer);
                m.Stroke(path, true, compact ? 0.032f : 0.018f, _gold.With(0.9f));
                if (!compact)
                {
                    path = m.NewPath();
                    Shape(path, outer + 0.042f);
                    m.Stroke(path, true, 0.01f, _gold.With(0.6f));
                    path = m.NewPath();
                    Shape(path, outer + 0.07f);
                    m.Stroke(path, true, 0.008f, _gold.With(0.4f));
                }

                // The window's rim where it crosses the face.
                float rim = _bulge - 0.016f;
                float open = (float)Math.Asin(Math.Min(0.999f, (h - 0.016f) / rim));
                for (int side = 0; side < (_capped ? 1 : 2); side++)
                {
                    float middle = side == 0 ? PI : 0f;
                    path = m.NewPath();
                    path.Arc(_cx, 0f, rim, rim, middle - open, middle + open, 22);
                    m.Stroke(path, false, compact ? 0.045f : 0.032f, shade);
                    m.Stroke(path, false, compact ? 0.014f : 0.009f, _white.With(0.75f));
                }

                // The golden line, one stroke all the way round, and its white-hot core.
                path = m.NewPath();
                Shape(path, -0.016f);
                m.Stroke(path, true, compact ? 0.066f : 0.048f, shade);
                m.Stroke(path, true, compact ? 0.02f : 0.013f, _white.With(0.8f));

                // The crown of rays.
                float foot = _bulge + outer + (compact ? 0.02f : 0.03f);
                for (int i = 0; i < _rayCount; i++)
                {
                    Point at = Point.Polar(_rayAngle[i], foot);
                    bool tall = _rayLength[i] > (compact ? 0.1f : 0.15f);
                    float half = (tall ? 0.04f : 0.027f) * (compact ? 1.25f : 1f);
                    m.Place(_cx + at.X, at.Y, _rayAngle[i] - PI * 0.5f);
                    m.Kite(0f, 0f, half, _rayLength[i], 0.03f, tall ? _top : _gold);
                    if (tall) m.Kite(0f, 0f, half * 0.36f, _rayLength[i] * 0.62f, 0.014f, _white);
                }

                m.Place(0f, 0f);

                // Where the window leaves the plate.
                float joint = (float)Math.Asin(Math.Min(0.999f, (h + outer) / (_bulge + outer)));
                float reach = (_bulge + outer) * (float)Math.Cos(joint);
                for (int i = 0; i < (_capped ? 2 : 4); i++)
                    m.Diamond(_cx + (i < 2 ? -reach : reach), i % 2 == 0 ? h + outer : -h - outer, compact ? 0.07f : 0.062f, _top, _white);

                EndDiamonds(m, -w - outer, -1f, _gold, _white, compact ? 1 : 3);
                if (!compact)
                {
                    float turn = (Space.Radius + outer) * (1f - 0.7071f);
                    m.Diamond(-w - outer + turn, h + outer - turn, 0.062f, _gold, _white);
                    m.Diamond(-w - outer + turn, -h - outer + turn, 0.062f, _gold, _white);
                    float middle = (-w + _cx - reach) * 0.5f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float y = side * (h + outer);
                        m.Diamond(middle, y, 0.075f, _gold, _white);
                        m.Diamond(middle - 0.15f, y, 0.045f, _gold, _white);
                        m.Diamond(middle + 0.15f, y, 0.045f, _gold, _white);
                        m.Diamond(middle - 0.25f, y, 0.028f, _gold, default);
                        m.Diamond(middle + 0.25f, y, 0.028f, _gold, default);
                    }
                }

                // The near half of the ring, over the frame.
                path = m.NewPath();
                path.Arc(_cx, 0f, _ring, _ring * 0.26f, PI, TAU, 28, true, TILT);
                m.Stroke(path, false, compact ? 0.042f : 0.03f, new VectorMesh.Across(_deep, _top, _cx - _ring, _cx + _ring));
                m.Stroke(path, false, compact ? 0.013f : 0.009f, _white.With(0.8f));
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                bool compact = Space.Compact;
                float outer = Outer;
                float width = compact ? 0.075f : 0.05f;
                float turn = VectorMesh.Cycle(time, LAP);

                // Two lights leave the left end, run along both sides and meet at the sun's far side.
                float head = 0.5f * turn / MEET;
                float lit = VectorMesh.Smooth(0f, 0.06f, turn) * (1f - VectorMesh.Smooth(MEET, MEET + 0.2f, turn));
                if (lit > 0f)
                {
                    Path back = Backwards();
                    m.Stroke(OutlinePath, true, width, new VectorMesh.Comet(_white.Fade(lit), _top, head, 0.16f, false));
                    m.Stroke(back, true, width, new VectorMesh.Comet(_white.Fade(lit), _top, head, 0.16f, false));
                    if (!compact)
                    {
                        m.Stroke(OutlinePath, true, width * 3f, new VectorMesh.Comet(_gold.With(0.35f * lit), _deep, head, 0.1f, false));
                        m.Stroke(back, true, width * 3f, new VectorMesh.Comet(_gold.With(0.35f * lit), _deep, head, 0.1f, false));
                    }
                }

                // Each ray lights as a light passes its foot.
                float foot = _bulge + outer + (compact ? 0.02f : 0.03f);
                for (int i = 0; i < _rayCount; i++)
                {
                    float since = (head - Math.Min(_rayAt[i], 1f - _rayAt[i])) / 0.1f;
                    if (since < 0f || since > 1f) continue;
                    float flash = (1f - since) * (1f - since);
                    Point at = Point.Polar(_rayAngle[i], foot);
                    m.Place(_cx + at.X, at.Y, _rayAngle[i] - PI * 0.5f);
                    m.Kite(0f, 0f, 0.05f, _rayLength[i] * (1f + 0.25f * flash), 0.03f, _white.With(flash));
                }

                m.Place(0f, 0f);

                // The sun flares as they meet: a shock ring and sparks leave it.
                if (turn > MEET)
                {
                    float gone = (turn - MEET) / (1f - MEET);
                    float left = (1f - gone) * (1f - gone);
                    float eased = 1f - left;
                    float radius = _bulge + outer + (compact ? 0.2f : 0.27f) * eased;
                    m.Ring(_cx, 0f, radius, 0.006f + 0.03f * left, _top.With(0.9f * left));
                    m.Glow(_cx, 0f, _globe * 1.5f, _globe * 1.5f, _white.With(0.45f * left));
                    for (int i = 0; i < 7; i++)
                    {
                        float angle = (i - 3) * 0.42f + 0.1f * (i % 2);
                        Point at = Point.Polar(angle, _globe + (radius + 0.06f - _globe) * (0.5f + 0.5f * eased) * (0.82f + 0.2f * Hash(i + 7)));
                        m.Diamond(_cx + at.X, at.Y, 0.036f * (1f - gone), _top.With(left), default);
                    }
                }

                Planet(m, time, 0f, true);
                Planet(m, time, 0.46f, true);

                // A glint slides along the near half of the ring.
                float slide = VectorMesh.Cycle(time, 2.9f) * 1.3f;
                Path ring = m.NewPath();
                ring.Arc(_cx, 0f, _ring, _ring * 0.26f, PI, TAU, 28, true, TILT);
                m.Stroke(ring, false, compact ? 0.05f : 0.036f, new VectorMesh.Comet(_white, _top, slide, 0.3f, false));
            }

            internal override void Emblem(VectorMesh m)
            {
                // A small sun: the ring behind, the rays, the globe, the ring in front and one world on it.
                Path path = m.NewPath();
                path.Arc(0f, 0f, 0.5f, 0.13f, 0f, PI, 18, true, TILT);
                m.Stroke(path, false, 0.03f, _deep.With(0.7f));
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * TAU / 12f;
                    Point at = Point.Polar(angle, 0.25f);
                    m.Place(at.X, at.Y, angle - PI * 0.5f);
                    m.Kite(0f, 0f, i % 2 == 0 ? 0.05f : 0.036f, i % 2 == 0 ? 0.2f : 0.11f, 0.03f, i % 2 == 0 ? _top : _gold);
                }

                m.Place(0f, 0f);
                Globe(m, 0f, 0f, 0.215f, 3, 10);
                path = m.NewPath();
                path.Arc(0f, 0f, 0.5f, 0.13f, PI, TAU, 20, true, TILT);
                m.Stroke(path, false, 0.04f, new VectorMesh.Across(_deep, _top, -0.5f, 0.5f));
                m.Stroke(path, false, 0.012f, _white.With(0.8f));
                m.Dot(0.3f, -0.165f, 0.06f, _planet);
                m.Dot(0.288f, -0.158f, 0.043f, _top);
            }

            internal override void Disc(VectorMesh m)
            {
                Path path = m.NewPath();
                path.Arc(0f, 0f, 0.5f, 0.5f, 0f, TAU, 64, false);
                m.Fill(path, default, new Radial(default, _windowCore, _windowRim, 0.5f));
                m.Glow(0f, 0f, 0.47f, 0.47f, _ember.With(0.4f));
                m.Glow(0f, 0f, 0.34f, 0.34f, _gold.With(0.3f));
                m.Ring(0f, 0f, 0.405f, 0.008f, _gold.With(0.45f));
                for (int i = 0; i < 36; i++)
                {
                    Point a = Point.Polar(i * TAU / 36f, 0.405f);
                    Point b = Point.Polar(i * TAU / 36f, i % 3 == 0 ? 0.445f : 0.425f);
                    m.Line(a.X, a.Y, b.X, b.Y, 0.008f, _gold.With(i % 3 == 0 ? 0.7f : 0.4f));
                }

                path = m.NewPath();
                path.Arc(0f, 0f, DISC_RIM, DISC_RIM, 0f, TAU, 64, false);
                m.Stroke(path, true, 0.046f, new VectorMesh.Rise(_deep, _top, -0.5f, 0.6f));
                m.Stroke(path, true, 0.013f, _white.With(0.8f));
                m.Ring(0f, 0f, 0.545f, 0.011f, _gold.With(0.7f));
                for (int i = 0; i < DISC_RAYS; i++)
                {
                    float angle = i * TAU / DISC_RAYS;
                    bool tall = i % 2 == 0;
                    Point at = Point.Polar(angle, 0.575f);
                    m.Place(at.X, at.Y, angle - PI * 0.5f);
                    m.Kite(0f, 0f, tall ? 0.042f : 0.028f, DiscRay(i), 0.03f, tall ? _top : _gold);
                    if (tall) m.Kite(0f, 0f, 0.015f, DiscRay(i) * 0.62f, 0.014f, _white);
                }

                m.Place(0f, 0f);
            }

            internal override void DiscMotion(VectorMesh m, float time)
            {
                float turn = VectorMesh.Cycle(time, LAP);
                float head = turn / MEET;
                float lit = VectorMesh.Smooth(0f, 0.06f, turn) * (1f - VectorMesh.Smooth(MEET, MEET + 0.2f, turn));

                // Two lights climb the rim from its foot and meet on top.
                for (int side = -1; lit > 0f && side <= 1; side += 2)
                {
                    Path path = m.NewPath();
                    path.Arc(0f, 0f, DISC_RIM, DISC_RIM, -PI * 0.5f, -PI * 0.5f + side * PI * 1.4f, 44);
                    m.Stroke(path, false, 0.05f, new VectorMesh.Comet(_white.Fade(lit), _top, head / 1.4f, 0.24f, false));
                }

                for (int i = 0; i < DISC_RAYS; i++)
                {
                    float angle = i * TAU / DISC_RAYS + PI * 0.5f;
                    float from = Math.Abs(angle > PI ? angle - TAU : angle) / PI;
                    float since = (head - from) / 0.22f;
                    if (since < 0f || since > 1f) continue;
                    float flash = (1f - since) * (1f - since);
                    Point at = Point.Polar(i * TAU / DISC_RAYS, 0.575f);
                    m.Place(at.X, at.Y, i * TAU / DISC_RAYS - PI * 0.5f);
                    m.Kite(0f, 0f, 0.05f, DiscRay(i) * (1f + 0.12f * flash), 0.03f, _white.With(flash));
                }

                m.Place(0f, 0f);

                // The corona breathes behind the emblem's sun.
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * TAU / 8f + time * 0.13f;
                    float reach = 0.3f + 0.06f * (float)Math.Sin(time * 1.4f + i * 2.1f);
                    m.Beam(Point.Polar(angle, 0.16f), Point.Polar(angle, reach), 0.1f, 0.02f, _gold.With(0.4f), _ember.With(0f));
                }

                if (turn <= MEET) return;
                float gone = (turn - MEET) / (1f - MEET);
                float left = (1f - gone) * (1f - gone);
                m.Ring(0f, 0f, 0.56f + 0.24f * (1f - left), 0.006f + 0.028f * left, _top.With(0.9f * left));
                m.Glow(0f, 0f, 0.4f, 0.4f, _white.With(0.3f * left));
            }

            private static float DiscRay(int index) => index % 2 == 1 ? 0.1f : index % 4 == 0 ? 0.22f : 0.18f;

            private static float Hash(int seed)
            {
                double value = Math.Sin(seed * 12.9898d) * 43758.5453d;
                return (float)(value - Math.Floor(value));
            }

            /// <summary>Value noise on a lattice, 0 to 1.</summary>
            private static float Noise(float x, float y, float z)
            {
                int ix = (int)Math.Floor(x);
                int iy = (int)Math.Floor(y);
                int iz = (int)Math.Floor(z);
                float fx = x - ix;
                float fy = y - iy;
                float fz = z - iz;
                fx = fx * fx * (3f - 2f * fx);
                fy = fy * fy * (3f - 2f * fy);
                fz = fz * fz * (3f - 2f * fz);
                float low = VectorMesh.Mix(
                    VectorMesh.Mix(Lattice(ix, iy, iz), Lattice(ix + 1, iy, iz), fx),
                    VectorMesh.Mix(Lattice(ix, iy + 1, iz), Lattice(ix + 1, iy + 1, iz), fx), fy);
                float high = VectorMesh.Mix(
                    VectorMesh.Mix(Lattice(ix, iy, iz + 1), Lattice(ix + 1, iy, iz + 1), fx),
                    VectorMesh.Mix(Lattice(ix, iy + 1, iz + 1), Lattice(ix + 1, iy + 1, iz + 1), fx), fy);
                return VectorMesh.Mix(low, high, fz);
            }

            private static float Lattice(int x, int y, int z)
            {
                unchecked
                {
                    uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    h ^= h >> 16;
                    return (h & 0xFFFF) / 65535f;
                }
            }

            /// <summary>
            /// Fractal noise in three octaves, 0 to 1, each drifting its own way with
            /// <paramref name="time"/> so that the whole churns instead of sliding.
            /// </summary>
            private static float Turbulence(float x, float y, float z, float time)
            {
                float sum = 0f;
                float weight = 0.5f;
                float grain = GRAIN;
                for (int octave = 0; octave < 3; octave++)
                {
                    float drift = time * (0.1f + 0.07f * octave);
                    sum += weight * Noise(x * grain + drift, y * grain - drift * 0.7f + octave * 5.2f, z * grain + drift * 0.5f + octave * 9.1f);
                    weight *= 0.5f;
                    grain *= 2.1f;
                }

                return sum / 0.875f;
            }

            /// <summary>
            /// The plasma's colour at a point of the globe's face, <paramref name="reach"/> 0 at its middle
            /// and 1 on the limb: fractal noise read on the sphere, which is turned back by its lean and
            /// its spin first, so the grain rides the globe and crowds toward the limb.
            /// </summary>
            private static Ink Plasma(float reach, float angle, float spin, float time)
            {
                float px = reach * (float)Math.Cos(angle);
                float py = reach * (float)Math.Sin(angle);
                float near = (float)Math.Sqrt(Math.Max(0f, 1f - reach * reach));
                float x = px * _cosAxis + py * _sinAxis;
                float up = py * _cosAxis - px * _sinAxis;
                float y = up * _cosLean + near * _sinLean;
                float z = near * _cosLean - up * _sinLean;
                float cos = (float)Math.Cos(spin);
                float sin = (float)Math.Sin(spin);
                float noise = Turbulence(x * cos - z * sin, y, x * sin + z * cos, time);
                // Dark lanes, bright granules, and a face that is hottest toward the eye.
                float heat = VectorMesh.Clamp01(VectorMesh.Smooth(0.28f, 0.74f, noise) * 0.85f + 0.3f * near * near - 0.06f);
                Ink ink = heat < 0.5f ? Ink.Lerp(_lane, _plasma, heat * 2f) : Ink.Lerp(_plasma, _hot, heat * 2f - 1f);
                return Ink.Lerp(ink, _limb, (1f - near) * (1f - near) * 0.8f);
            }

            /// <summary>The sun's globe as it stands still: a hot rim, a limb-darkened face and its plasma at rest.</summary>
            private void Globe(VectorMesh m, float x, float y, float radius, int rings, int sectors)
            {
                var center = new Point(x, y);
                m.Dot(x, y, radius, _limb);
                Path path = m.NewPath();
                path.Arc(x, y, radius * SURFACE, radius * SURFACE, 0f, TAU, 40, false);
                m.Fill(path, center, new Radial(center, _sunCore, _sunEdge, radius * SURFACE));
                Surface(m, x, y, radius, rings, sectors, 0f);
            }

            /// <summary>
            /// The globe's face as a mesh of cells, each corner and each middle in its plasma's colour:
            /// a cap in the middle and <paramref name="rings"/> rings of <paramref name="sectors"/> round it.
            /// </summary>
            private void Surface(VectorMesh m, float x, float y, float radius, int rings, int sectors, float time)
            {
                float spin = TAU * VectorMesh.Cycle(time, SPIN);
                float step = 1f / (rings + 1);
                for (int ring = 0; ring <= rings; ring++)
                    for (int i = 0; i < sectors; i++)
                        _surface[ring * sectors + i] = Plasma((ring + 1) * step, i * TAU / sectors, spin, time);

                var center = new Point(x, y);
                float size = radius * SURFACE;
                Path path = m.NewPath();
                path.Arc(x, y, size * step, size * step, 0f, TAU, sectors, false);
                m.Fill(path, center, new Cap(center, Plasma(0f, 0f, spin, time), _surface, sectors));
                for (int ring = 0; ring < rings; ring++)
                {
                    float inner = (ring + 1) * step;
                    float outer = (ring + 2) * step;
                    for (int i = 0; i < sectors; i++)
                    {
                        int next = (i + 1) % sectors;
                        float from = i * TAU / sectors;
                        float to = (i + 1) * TAU / sectors;
                        Point middle = center + Point.Polar((from + to) * 0.5f, (inner + outer) * 0.5f * size);
                        path = m.NewPath();
                        path.Add(center + Point.Polar(from, inner * size));
                        path.Add(center + Point.Polar(from, outer * size));
                        path.Add(center + Point.Polar(to, outer * size));
                        path.Add(center + Point.Polar(to, inner * size));
                        m.Fill(path, middle, new Cell(middle, Plasma((inner + outer) * 0.5f, (from + to) * 0.5f, spin, time),
                            _surface[ring * sectors + i], _surface[(ring + 1) * sectors + i],
                            _surface[(ring + 1) * sectors + next], _surface[ring * sectors + next]));
                    }
                }
            }

            /// <summary>Where the star stands and how large, by the plate's size.</summary>
            private void Layout()
            {
                bool compact = Space.Compact;
                _capped = Space.HalfWidth - Space.Grade > 0.3f;
                _bulge = compact ? 0.6f : 0.5f;
                _globe = compact ? 0.38f : 0.32f;
                _ring = compact ? 0.8f : 0.72f;
                // With a grade the window ends the plate; without one (the thumbnail) it sits in the middle.
                _cx = _capped ? Space.HalfWidth - (compact ? 0.46f : 0.4f) : 0f;
            }

            /// <summary>The plate with the round window swelling out of it, grown by <paramref name="grow"/>.</summary>
            private void Shape(Path path, float grow)
            {
                float w = Space.HalfWidth + grow;
                float h = Space.HalfHeight + grow;
                float r = Space.Radius + grow;
                float b = _bulge + grow;
                float open = (float)Math.Asin(Math.Min(0.999f, h / b));
                path.Add(-w, 0f);
                AddCorner(path, -w, h, r, Corner.Round, 0);
                if (_capped)
                {
                    path.Arc(_cx, 0f, b, b, PI - open, open - PI, 56);
                }
                else
                {
                    path.Arc(_cx, 0f, b, b, PI - open, open, 22);
                    AddCorner(path, w, h, r, Corner.Round, 1);
                    path.Add(w, 0f);
                    AddCorner(path, w, -h, r, Corner.Round, 2);
                    path.Arc(_cx, 0f, b, b, -open, open - PI, 22);
                }

                AddCorner(path, -w, -h, r, Corner.Round, 3);
            }

            /// <summary>How far along the outline, 0 to 1, the point nearest to <paramref name="point"/> is.</summary>
            private float Along(Point point)
            {
                Path outline = OutlinePath;
                float total = 0f;
                float best = float.MaxValue;
                float found = 0f;
                for (int i = 0; i < outline.Count; i++)
                {
                    if (i > 0) total += (outline[i] - outline[i - 1]).Length;
                    float away = (outline[i] - point).Length;
                    if (away >= best) continue;
                    best = away;
                    found = total;
                }

                total += (outline[0] - outline[outline.Count - 1]).Length;
                return found / total;
            }

            /// <summary>The outline walked the other way round, for the light that runs along the bottom.</summary>
            private Path Backwards()
            {
                Path outline = OutlinePath;
                if (_back.Count == outline.Count) return _back;
                _back.Clear();
                _back.Add(outline[0]);
                for (int i = outline.Count - 1; i > 0; i--) _back.Add(outline[i]);
                return _back;
            }

            /// <summary>
            /// A world on the ring, a quarter of the way round at <paramref name="phase"/> 0.25: lit on
            /// the side that faces the sun, hidden behind it, a dark dot while it crosses in front.
            /// The far half belongs under the frame and the near half over it.
            /// </summary>
            private void Planet(VectorMesh m, float time, float phase, bool near)
            {
                float at = TAU * (VectorMesh.Cycle(time, YEAR) + phase);
                float depth = (float)Math.Sin(at);
                if (depth > 0f == near) return;
                float lx = _ring * (float)Math.Cos(at);
                float ly = _ring * 0.26f * depth;
                float x = lx * (float)Math.Cos(TILT) - ly * (float)Math.Sin(TILT);
                float y = lx * (float)Math.Sin(TILT) + ly * (float)Math.Cos(TILT);
                float size = (Space.Compact ? 0.05f : 0.04f) * (phase > 0f ? 0.72f : 1f) * (1f - 0.3f * depth);
                float away = (float)Math.Sqrt(x * x + y * y);
                if (!near && away < _globe + size) return;
                float sunlit = near ? VectorMesh.Smooth(_globe * 0.75f, _globe * 1.3f, away) : 1f;
                m.Dot(_cx + x, y, size, _planet);
                m.Dot(_cx + x - x / away * size * 0.28f, y - y / away * size * 0.28f, size * 0.72f, _top.With(sunlit));
            }

            /// <summary>One cell of the globe's face: a colour at its middle and one at each corner, in the path's order.</summary>
            private readonly struct Cell : VectorMesh.IShade
            {
                private readonly Point _center;
                private readonly Ink _middle;
                private readonly Ink _first;
                private readonly Ink _second;
                private readonly Ink _third;
                private readonly Ink _fourth;

                internal Cell(Point center, Ink middle, Ink first, Ink second, Ink third, Ink fourth)
                {
                    _center = center;
                    _middle = middle;
                    _first = first;
                    _second = second;
                    _third = third;
                    _fourth = fourth;
                }

                public Ink At(Point point, float along)
                {
                    if (point.X == _center.X && point.Y == _center.Y) return _middle;
                    int corner = (int)(along * 4f + 0.5f);
                    return corner == 0 ? _first : corner == 1 ? _second : corner == 2 ? _third : _fourth;
                }
            }

            /// <summary>The middle of the globe's face: a colour at its center and one at each point round it.</summary>
            private readonly struct Cap : VectorMesh.IShade
            {
                private readonly Point _center;
                private readonly Ink _middle;
                private readonly Ink[] _round;
                private readonly int _count;

                internal Cap(Point center, Ink middle, Ink[] round, int count)
                {
                    _center = center;
                    _middle = middle;
                    _round = round;
                    _count = count;
                }

                public Ink At(Point point, float along) =>
                    point.X == _center.X && point.Y == _center.Y ? _middle : _round[(int)(along * _count + 0.5f) % _count];
            }

            /// <summary>From a core at the center to a rim at <c>radius</c>.</summary>
            private readonly struct Radial : VectorMesh.IShade
            {
                private readonly Point _center;
                private readonly Ink _core;
                private readonly Ink _rim;
                private readonly float _radius;

                internal Radial(Point center, Ink core, Ink rim, float radius)
                {
                    _center = center;
                    _core = core;
                    _rim = rim;
                    _radius = radius;
                }

                public Ink At(Point point, float along) =>
                    Ink.Lerp(_core, _rim, VectorMesh.Clamp01((point - _center).Length / _radius));
            }

            /// <summary>An orbit's line: gone toward the right of <c>clear</c> and at its left tip, and fainter on its far (upper) half.</summary>
            private readonly struct Leaving : VectorMesh.IShade
            {
                private readonly Ink _ink;
                private readonly float _clear;
                private readonly float _fade;
                private readonly float _tip;

                internal Leaving(Ink ink, float clear, float fade, float tip)
                {
                    _tip = tip;
                    _ink = ink;
                    _clear = clear;
                    _fade = fade;
                }

                public Ink At(Point point, float along) =>
                    _ink.Fade(VectorMesh.Clamp01((_clear - point.X) / _fade) * VectorMesh.Clamp01((point.X - _tip) / 0.45f - 0.1f)
                        * (point.Y > 0f ? 0.5f : 1f));
            }
        }
    }
}
