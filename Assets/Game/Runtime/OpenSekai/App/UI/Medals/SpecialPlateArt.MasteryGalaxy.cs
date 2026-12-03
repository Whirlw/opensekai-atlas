using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>真·皆传 APLVL 13: the Milky Way.</summary>
        private static SpecialPlateArt GalaxyAllPerfect(in MedalStep step) => new GalaxyAllPerfectArt();

        /// <summary>
        /// 真·皆传 13 (Lv.38): the Milky Way, seen through a plate of violet crystal. Where the grade would
        /// be written a barred spiral galaxy lies tilted in space, threaded through the frame: its far half
        /// passes behind the border and its near half in front, the bulge stands up out of the disc, one
        /// great arm is ALL PERFECT pink and the other sky blue, and a small spark marks the Sun on the
        /// Orion spur. A stream of stardust crosses the face behind the text and pours into it. The frame
        /// keeps the series' cut corners and prism lines; the crystals have become cut-crystal stars: a
        /// ringed one with its moon on the top edge, smaller ones beside it, under the plate and at the
        /// left end. Moving: stars orbit the galaxy, quicker near the middle and brighter as they cross an
        /// arm, light runs out along the arms, the core breathes, stardust flows down the stream, meteors
        /// cross the face, the moon rounds its ring, and the prism drifts along the outline with a comet.
        /// </summary>
        private sealed class GalaxyAllPerfectArt : SpecialPlateArt
        {
            private const float CUT = 0.19f;
            private const float DRIFT = 6f;
            private const float LAP = 5.6f;
            private const float METEOR = 3.7f;
            private const float PULSE = 3.2f;
            private const float MOON = 4.4f;

            // The galaxy's disc: how flat it lies, how far it is turned, how much the far side shrinks.
            private const float SQUASH = 0.46f;
            private const float ROLL = 0.42f;
            private const float DEPTH = 0.2f;
            private const float WIND = 2.6f;
            private const float BAR = 0.5f;
            private const float CORE = 0.22f;
            private const float SPIN = 0.34f;
            private const int FAR = 1;
            private const int NEAR = -1;
            private const float DISC_Y = 0.03f;

            private static readonly Ink _white = Ink.White(1f);
            private static readonly Ink _pale = Ink.Of(236, 226, 255);
            private static readonly Ink _mid = Ink.Of(176, 158, 250);
            private static readonly Ink _shade = Ink.Of(112, 96, 210);
            private static readonly Ink _groundTop = Ink.Of(70, 54, 130);
            private static readonly Ink _groundBottom = Ink.Of(28, 20, 62);
            private static readonly Ink _warm = Ink.Of(255, 240, 248);
            private static readonly Arm[] _arms = BuildArms();
            private static readonly Point _sun = Project(0.6f, -2.05f, 0f);

            private readonly Path _ring = new Path();
            private float _galaxyX;
            private float _galaxyY;
            private float _galaxySize;
            private float _streamX;
            private float _streamY;
            private float _zoom = 1f;
            private bool _grade;

            internal override Ink TextTop => _white;

            internal override Ink TextBottom => Ink.Of(206, 208, 255);

            internal override bool HasDisc => true;

            internal override bool Animated => true;

            internal override bool DrawsGrade => true;

            private float Turns => 0.5f / (Space.HalfWidth * 2f);

            private float Outer => Space.Compact ? 0.09f : 0.062f;

            private float Lap => 4f * (Space.HalfWidth + Space.HalfHeight);

            private float CrestY => Space.HalfHeight + 0.09f;

            protected override void Outline(Path path, float grow) =>
                PlateOutline(path, grow, Corner.Cut, Space.Compact ? 0.24f : CUT);

            protected override void Arrange()
            {
                bool compact = Space.Compact;
                float room = Space.HalfWidth - Space.Grade;
                _zoom = compact ? 0.8f : 1f;
                // Larger than the room the grade leaves: it reaches out over the frame.
                _galaxySize = compact ? 0.6f : 0.86f;
                _galaxyX = Space.HalfWidth - (compact ? 0.42f : 0.52f);
                // The reward thumbnail has no grade: its emblem is the galaxy.
                _grade = room > 0.15f;
                _galaxyY = compact ? 0f : -0.02f;
                _streamX = compact ? -Space.HalfWidth + 0.3f : Space.Band + 0.16f;
                _streamY = -0.13f;
            }

            // ---------------------------------------------------------------- still

            internal override void Ground(VectorMesh m)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;
                Path face = m.NewPath();
                Outline(face, 0f);
                m.Fill(face, default, new VectorMesh.Rise(_groundBottom, _groundTop, -h, h));

                // The plate is cut crystal still: a few faint panes.
                Facets(m, compact ? -w + 0.4f : Space.Band + 0.1f, _galaxyX - _galaxySize * 0.5f, compact ? 0.07f : 0.05f);

                // Nebulae: pink where the stream rises, blue where it meets the galaxy.
                float reach = Math.Min(1.3f, w * 0.4f);
                m.Glow(_streamX + reach * 0.6f, -0.04f, reach, h * 0.9f, Ink.Prism(0f, 0.2f));
                m.Glow((_streamX + _galaxyX) * 0.5f, 0.04f, reach, h * 0.9f, Ink.Prism(0.25f, 0.2f));
                m.Glow(_galaxyX - _galaxySize * 0.7f, 0f, Math.Min(reach, _galaxySize * 1.4f), h * 0.92f, Ink.Prism(0.5f, 0.26f));

                if (!compact)
                {
                    Path band = m.NewPath();
                    LeftPart(band, Space.Band, Corner.Cut, CUT);
                    m.Fill(band, new Point((Space.Band - w) * 0.5f, 0f), new VectorMesh.Rise(_shade.With(0.22f), _pale.With(0.36f), -h, h));
                    m.Line(Space.Band, h, Space.Band, -h, 0.03f, Ink.Prism(0f, 0.95f), Ink.Prism(0.5f, 0.95f));
                    m.Line(Space.Band, h, Space.Band, -h, 0.009f, _white.With(0.8f));
                }

                // Far stars over the whole face.
                int stars = compact ? 10 : Math.Min(46, (int)(w * 11f));
                for (int i = 0; i < stars; i++)
                {
                    float x = (Hash(i * 3 + 90) * 2f - 1f) * (w - 0.08f);
                    float y = (Hash(i * 3 + 91) * 2f - 1f) * (h - 0.05f);
                    if (Math.Abs(x) > w - 0.24f && Math.Abs(y) > h - 0.24f) continue;
                    float grain = Hash(i * 3 + 92);
                    float size = (0.006f + 0.012f * grain * grain) * (compact ? 1.5f : 1f);
                    m.Kite(x, y, size, size, size, Ink.Lerp(Ink.Prism(Hash(i + 7) * 0.5f), _white, 0.7f).With(0.35f + 0.5f * grain));
                }

                // The stream of stardust that pours into the galaxy.
                if (!_grade) return;
                var from = new Point(_streamX, _streamY);
                Point to = StreamEnd();
                Stream(m, 0.3f, 0.52f, Ink.Prism(0.04f, 0.12f), Ink.Prism(0.46f, 0.36f));
                Stream(m, 0.08f, 0.2f, _white.With(0.04f), _white.With(0.24f));
                int dust = compact ? 9 : Math.Min(40, (int)((to.X - from.X) * 9f));
                for (int i = 0; i < dust; i++)
                {
                    float t = Hash(i * 3 + 40);
                    Point at = StreamPoint(t, Hash(i * 3 + 41) - 0.5f);
                    float size = (0.007f + 0.013f * Hash(i * 3 + 42)) * (compact ? 1.5f : 1f);
                    m.Kite(at.X, at.Y, size, size, size, Ink.Lerp(Ink.Prism(t * 0.5f), _white, 0.55f).With(0.5f + 0.5f * t));
                }

                if (!compact)
                {
                    m.Sparkle(_streamX + 0.34f, 0.26f, 0.05f, 0.05f, _white.With(0.75f));
                    m.Sparkle((_streamX + _galaxyX) * 0.5f, -0.3f, 0.04f, 0.04f, _white.With(0.6f));
                }

                DrawGalaxy(m, _galaxyX, _galaxyY, _galaxySize, FAR, !compact);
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
                    m.Stroke(path, true, 0.011f, new VectorMesh.Spectrum(Turns, 0.5f, 0.4f, 0.5f));
                }

                FrameLine(m, outer, compact ? 0.032f : 0.018f, 0.9f);
                if (!compact)
                {
                    FrameLine(m, outer + 0.042f, 0.01f, 0.6f);
                    FrameLine(m, outer + 0.075f, 0.008f, 0.4f);
                }

                // The plate's own stroke through the prism, and its white core.
                path = m.NewPath();
                Outline(path, compact ? -0.02f : -0.016f);
                path.Subdivide(0.2f, true);
                m.Stroke(path, true, compact ? 0.066f : 0.046f, new VectorMesh.Spectrum(Turns, 0.5f, 0.2f, 1f));
                m.Stroke(path, true, compact ? 0.018f : 0.012f, _white.With(0.75f));

                // The left end: a long star. The right end belongs to the galaxy.
                EndDiamonds(m, -w - outer, -1f, Ink.Prism(0f), _white, compact ? 1 : 2);
                if (!compact)
                {
                    Ink violet = Ink.Prism(0.25f);
                    SideDiamonds(m, 0.86f, h + outer, violet, _white);
                    SideDiamonds(m, 0.46f, -h - outer, violet, _white);
                    float cut = CUT + outer * 0.42f;
                    float x = w + outer - cut * 0.5f;
                    float y = h + outer - cut * 0.5f;
                    m.Diamond(-x, y, 0.06f, Ink.Prism(0f), _white);
                    m.Diamond(-x, -y, 0.06f, Ink.Prism(0f), _white);
                    CrystalStar(m, -w - outer - 0.03f, 0f, 0.27f, 0.1f, 1f, 1f);
                }

                // Under the plate the stars hang point down.
                if (!compact)
                {
                    CrystalStar(m, -0.25f, -h - 0.045f, 0.05f, 0.12f, 1f, 1f);
                    CrystalStar(m, 0.25f, -h - 0.045f, 0.05f, 0.12f, 1f, 1f);
                }

                CrystalStar(m, 0f, -h - 0.05f, 0.075f, 0.2f, _zoom, 1f);

                // On the top edge: a ringed star, lesser ones beside it.
                float crest = CrestY;
                if (!compact)
                {
                    CrystalStar(m, -0.64f, h + 0.045f, 0.05f, 0.12f, 1f, 1f);
                    CrystalStar(m, 0.64f, h + 0.045f, 0.05f, 0.12f, 1f, 1f);
                }

                CrystalStar(m, -0.37f * _zoom, h + 0.05f, 0.075f, 0.18f, _zoom, 1f);
                CrystalStar(m, 0.37f * _zoom, h + 0.05f, 0.075f, 0.18f, _zoom, 1f);
                CrestRing(m, crest, PI, 0f, compact ? 0.02f : 0.013f, 0.75f);
                CrystalStar(m, 0f, crest, 0.12f, 0.3f, _zoom, 1f);
                CrestRing(m, crest, -PI, 0f, compact ? 0.026f : 0.017f, 1f);
                m.Sparkle(0f, crest + 0.3f * _zoom, compact ? 0.18f : 0.15f, 0.07f, _white);

                if (_grade) DrawGalaxy(m, _galaxyX, _galaxyY, _galaxySize, NEAR, !compact);
            }

            // ---------------------------------------------------------------- motion

            internal override void GroundMotion(VectorMesh m, float time)
            {
                bool compact = Space.Compact;
                float w = Space.HalfWidth;
                float h = Space.HalfHeight;

                // Stardust flows down the stream, quicker as the galaxy takes it.
                int motes = !_grade ? 0 : compact ? 6 : 18;
                for (int i = 0; i < motes; i++)
                {
                    float t = VectorMesh.Cycle(time * (0.1f + 0.05f * Hash(i * 5 + 3)) + Hash(i * 5 + 4), 1f);
                    float along = t * (0.55f + 0.45f * t);
                    float shown = (float)Math.Sin(t * PI);
                    Point at = StreamPoint(along, (Hash(i * 5 + 5) - 0.5f) * (1f - 0.7f * t));
                    float size = (0.012f + 0.012f * Hash(i * 5 + 6)) * (compact ? 1.5f : 1f) * (0.5f + 0.5f * shown);
                    m.Kite(at.X, at.Y, size * 1.8f, size, size, Ink.Lerp(Ink.Prism(along * 0.5f), _white, 0.7f).With(shown));
                }

                // A meteor now and then, from a new place each time.
                float fall = VectorMesh.Cycle(time, METEOR) / 0.2f;
                if (fall < 1f && !compact)
                {
                    float turn = (float)Math.Floor(time / METEOR);
                    float x = VectorMesh.Mix(Space.Band + 0.3f, _galaxyX - _galaxySize - 1.1f, Hash((int)turn * 13 + 5));
                    var head = new Point(x + 0.95f * fall, h * 0.72f - h * 1.25f * fall);
                    var tail = new Point(head.X - 0.42f * Math.Min(1f, fall * 3f), head.Y + 0.553f * Math.Min(1f, fall * 3f) * h);
                    float glow = (float)Math.Sin(fall * PI);
                    m.Line(tail.X, tail.Y, head.X, head.Y, 0.02f, _pale.With(0f), _white.With(glow));
                    m.Sparkle(head.X, head.Y, 0.05f * glow, 0.05f * glow, _white.With(glow));
                }

                // Far stars that twinkle.
                int twinkles = compact ? 2 : 6;
                for (int i = 0; i < twinkles; i++)
                {
                    float shown = (float)Math.Sin(VectorMesh.Cycle(time + i * 0.77f, 2.3f + 0.3f * i) * PI);
                    shown *= shown * shown;
                    if (shown < 0.08f) continue;
                    float x = VectorMesh.Mix(_streamX, _galaxyX - _galaxySize, Hash(i * 2 + 60));
                    float y = (Hash(i * 2 + 61) * 2f - 1f) * (h - 0.12f);
                    m.Sparkle(x, y, 0.07f * shown, 0.07f * shown, _white.With(shown));
                }

                if (!_grade) return;
                GalaxyMotion(m, _galaxyX, _galaxyY, _galaxySize, time, FAR, compact ? 22 : 64);
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                bool compact = Space.Compact;
                float h = Space.HalfHeight;
                // The prism moves on along the whole outline, over the one that stands still.
                m.Stroke(OutlinePath, true, compact ? 0.05f : 0.032f,
                    new VectorMesh.Spectrum(Turns * 2f, 0.5f - VectorMesh.Cycle(time, DRIFT), 0.35f, 0.9f));

                // A comet rounds the plate and sets each star off as it passes.
                float head = VectorMesh.Cycle(time, LAP);
                RunAround(m, _white, Ink.Prism(head), compact ? 0.06f : 0.044f, head, 0.2f);
                float lap = Lap;
                Flash(m, 0f, CrestY + 0.3f * _zoom, 0.24f * _zoom, Passed(head, 0.25f, 0.2f));
                Flash(m, 0f, -h - 0.05f - 0.2f * _zoom, 0.16f * _zoom, Passed(head, 0.75f, 0.2f));
                if (!compact) Flash(m, -Space.HalfWidth - Outer - 0.2f, 0f, 0.14f, Passed(head, 0f, 0.2f));
                Flash(m, 0.37f * _zoom, h + 0.05f + 0.17f * _zoom, 0.13f * _zoom, Passed(head, 0.25f + 0.37f * _zoom / lap, 0.2f));
                Flash(m, -0.37f * _zoom, h + 0.05f + 0.17f * _zoom, 0.13f * _zoom, Passed(head, 0.25f - 0.37f * _zoom / lap, 0.2f));

                // The moon on its ring: behind the star, then in front of it.
                float turn = -TAU * VectorMesh.Cycle(time, MOON);
                bool behind = Math.Sin(turn) > 0f;
                if (!behind || Math.Abs(Math.Cos(turn)) > 0.4f)
                {
                    CrestRing(m, CrestY, turn + 1.1f, turn, compact ? 0.03f : 0.022f, -1f);
                    Path ring = m.NewPath();
                    ring.Arc(0f, CrestY, 0.36f * _zoom, 0.1f * _zoom, turn, turn, 1, false, 0.22f);
                    float size = (behind ? 0.026f : 0.036f) * _zoom;
                    m.Kite(ring[0].X, ring[0].Y, size, size, size, _white);
                }

                if (!compact)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float shown = (float)Math.Sin(VectorMesh.Cycle(time + i * 0.83f, 2.6f) * PI);
                        float x = (Hash(i + 20) * 2f - 1f) * (Space.HalfWidth - _galaxySize) * 0.94f - _galaxySize * 0.5f;
                        float y = (i % 2 == 0 ? 1f : -1f) * (h + 0.05f);
                        float size = 0.1f * shown * shown;
                        if (size > 0.012f) m.Sparkle(x, y, size, size, _white.With(shown));
                    }
                }

                if (_grade) GalaxyMotion(m, _galaxyX, _galaxyY, _galaxySize, time, NEAR, compact ? 22 : 64);
            }

            // ---------------------------------------------------------------- emblem and disc

            internal override void Emblem(VectorMesh m)
            {
                DrawGalaxy(m, 0f, 0.05f, 0.62f, FAR, false);
                DrawGalaxy(m, 0f, 0.05f, 0.62f, NEAR, false);
                m.Line(-0.36f, -0.46f, 0.36f, -0.46f, 0.045f, Ink.Prism(0f, 0.85f), Ink.Prism(0.5f, 0.85f));
                m.Kite(0f, -0.46f, 0.07f, 0.05f, 0.05f, _white);
            }

            internal override void Disc(VectorMesh m)
            {
                // The emblem, the galaxy, lies in the middle, half the disc across; this is the sky round it.
                Path path = m.NewPath();
                path.Arc(0f, 0f, 0.5f, 0.5f, 0f, TAU, 64, false);
                m.Fill(path, default, new VectorMesh.Rise(_groundBottom, _groundTop, -0.5f, 0.5f));
                m.Glow(-0.14f, -0.08f, 0.34f, 0.34f, Ink.Prism(0f, 0.26f));
                m.Glow(0.14f, 0.1f, 0.34f, 0.34f, Ink.Prism(0.5f, 0.3f));
                m.Glow(0f, DISC_Y, 0.46f, 0.3f, _mid.With(0.34f));
                for (int i = 0; i < 22; i++)
                {
                    Point at = Point.Polar(Hash(i * 2 + 130) * TAU, 0.2f + 0.25f * (float)Math.Sqrt(Hash(i * 2 + 131)));
                    float size = 0.006f + 0.011f * Hash(i + 150);
                    m.Kite(at.X, at.Y, size, size, size, Ink.Lerp(Ink.Prism(Hash(i + 7) * 0.5f), _white, 0.7f).With(0.4f + 0.5f * Hash(i + 170)));
                }

                // The orbits of the outermost stars.
                DiscOrbit(m, 0.37f, 0.012f, 0.5f);
                DiscOrbit(m, 0.445f, 0.009f, 0.34f);
                path = m.NewPath();
                path.Arc(0f, 0f, 0.482f, 0.482f, 0f, TAU, 64, false);
                m.Stroke(path, true, 0.046f, new VectorMesh.Spectrum(0.5f, 0.75f, 0.2f, 1f));
                m.Stroke(path, true, 0.012f, _white.With(0.75f));
                path = m.NewPath();
                path.Arc(0f, 0f, 0.545f, 0.545f, 0f, TAU, 64, false);
                m.Stroke(path, true, 0.01f, new VectorMesh.Spectrum(0.5f, 0.75f, 0.3f, 0.6f));
                m.Diamond(-0.5f, 0f, 0.055f, Ink.Prism(0f), _white);
                m.Diamond(0.5f, 0f, 0.055f, Ink.Prism(0.5f), _white);
                CrystalStar(m, -0.2f, 0.47f, 0.045f, 0.11f, 1f, 1f);
                CrystalStar(m, 0.2f, 0.47f, 0.045f, 0.11f, 1f, 1f);
                CrystalStar(m, 0f, 0.5f, 0.08f, 0.22f, 1f, 1f);
                CrystalStar(m, 0f, -0.5f, 0.055f, 0.14f, 1f, 1f);
                m.Sparkle(0f, 0.72f, 0.11f, 0.05f, _white);
            }

            internal override void DiscMotion(VectorMesh m, float time)
            {
                // The core breathes under the emblem; the outer stars go round it, behind and in front.
                float breath = 0.5f + 0.5f * (float)Math.Sin(time * TAU / 3.4f);
                m.Glow(0f, DISC_Y, 0.2f + 0.12f * breath, 0.14f + 0.08f * breath, _white.With(0.25f + 0.3f * breath));
                m.Place(0f, DISC_Y, ROLL);
                for (int i = 0; i < 30; i++)
                {
                    float radius = i % 3 == 0 ? 0.445f : i % 3 == 1 ? 0.37f : 0.33f + 0.13f * Hash(i * 4 + 201);
                    float angle = Hash(i * 4 + 202) * TAU - time * 0.16f / radius;
                    Point at = Project(radius, angle, 0f);
                    float near = 0.5f - 0.5f * (float)Math.Sin(angle);
                    float star = (0.007f + 0.01f * Hash(i * 4 + 204)) * (0.6f + 0.8f * near);
                    Ink ink = Ink.Lerp(Ink.Prism(i % 2 == 0 ? 0.04f : 0.46f), _white, 0.4f + 0.6f * near).With(0.45f + 0.55f * near);
                    m.Kite(at.X, at.Y, star, star, star, ink);
                    if (i % 6 == 0) m.Sparkle(at.X, at.Y, star * 3.4f, star * 3.4f, _white.With(near));
                }

                m.Place(0f, 0f);
                Path path = m.NewPath();
                path.Arc(0f, 0f, 0.482f, 0.482f, -PI * 0.5f, -PI * 2.5f, 64, false);
                m.Stroke(path, true, 0.032f, new VectorMesh.Spectrum(1f, 0.5f - VectorMesh.Cycle(time, DRIFT), 0.35f, 0.9f));
                float head = VectorMesh.Cycle(time, LAP);
                m.Stroke(path, true, 0.044f, new VectorMesh.Comet(_white, Ink.Prism(head), head, 0.22f, true));
                Flash(m, 0f, 0.72f, 0.14f, Passed(head, 0.5f, 0.2f));
                Flash(m, 0f, -0.64f, 0.1f, Passed(head, 0f, 0.2f));
            }

            /// <summary>One orbit round the galaxy on the disc, tilted as it is.</summary>
            private static void DiscOrbit(VectorMesh m, float radius, float width, float alpha)
            {
                Path path = m.NewPath();
                for (int i = 0; i < 44; i++) path.Add(Project(radius, TAU * i / 44f, 0f));
                m.Place(0f, DISC_Y, ROLL);
                m.Stroke(path, true, width, new VectorMesh.Spectrum(1f, 0.25f, 0.4f, alpha));
                m.Place(0f, 0f);
            }

            // ---------------------------------------------------------------- the galaxy

            /// <summary>A point of the disc as it is seen: tilted away, the far side smaller. <c>lift</c> rises out of the disc.</summary>
            private static Point Project(float radius, float angle, float lift)
            {
                float sin = (float)Math.Sin(angle);
                float near = 1f - DEPTH * radius * sin;
                return new Point(radius * (float)Math.Cos(angle) * near, radius * sin * SQUASH * near + lift);
            }

            /// <summary>Where the arm through the bar's end lies at this distance from the middle.</summary>
            private static float ArmAngle(float radius) => BAR + WIND * (float)Math.Log(radius / CORE);

            private static bool BehindBulge(Point at)
            {
                float x = at.X / 0.17f;
                float y = (at.Y - 0.025f) / 0.13f;
                return x * x + y * y < 1f;
            }

            private static Arm[] BuildArms()
            {
                return new[]
                {
                    // The two great arms leave the ends of the bar; the pink one and the blue one.
                    new Arm(0f, CORE, 1f, 34, 0.02f, 0.2f, 1f, 1f, 15),
                    new Arm(PI, CORE, 1f, 34, 0.5f, 0.3f, 1f, 1f, 15),
                    // The lesser arms between them.
                    new Arm(PI * 0.5f, 0.32f, 0.84f, 20, 0.3f, 0.42f, 0.6f, 0.62f, 7),
                    new Arm(PI * 1.5f, 0.32f, 0.84f, 20, 0.2f, 0.08f, 0.6f, 0.62f, 7),
                    // The Orion spur, where the Sun is.
                    new Arm(PI * 1.19f, 0.5f, 0.7f, 8, 0.25f, 0.25f, 0.5f, 0.5f, 0)
                };
            }

            /// <summary>
            /// Half of the galaxy, in front of or behind its middle: the far half goes under the frame and
            /// the near half, with the bulge, over it.
            /// </summary>
            private static void DrawGalaxy(VectorMesh m, float x, float y, float size, int pass, bool rich)
            {
                m.Place(x, y, ROLL, size);
                float thick = rich ? 1f : 1.7f;
                if (pass == FAR)
                {
                    m.Glow(0f, 0f, 1f, 0.62f, _shade.With(0.3f));
                    m.Glow(0f, 0f, 1.04f, SQUASH * 1.08f, _mid.With(0.42f));
                    if (rich)
                    {
                        // The bubbles the core has blown out above and below the disc.
                        m.Glow(0f, 0.3f, 0.2f, 0.3f, Ink.Prism(0.5f, 0.2f));
                        m.Glow(0f, -0.28f, 0.2f, 0.3f, Ink.Prism(0f, 0.2f));
                    }
                }
                else
                {
                    // The bar, then the bulge standing up out of the disc.
                    Point end = Project(0.3f, BAR, 0f);
                    float angle = (float)Math.Atan2(end.Y, end.X);
                    m.Glow(0f, 0.02f, 0.42f, 0.3f, _pale.With(0.6f));
                    m.Ellipse(0f, 0f, end.Length, 0.06f, angle, _pale.With(0.6f));
                    m.Ellipse(0f, 0.025f, 0.17f, 0.13f, 0f, _warm.With(0.9f));
                    m.Glow(0.01f, 0.04f, 0.13f, 0.1f, _white);
                }

                foreach (Arm arm in _arms)
                {
                    m.Stroke(arm.Path, false, 0.12f * arm.Width * thick, new ArmShade(arm, 0.34f, 0.2f, pass, -1f));
                    m.Stroke(arm.Path, false, 0.036f * arm.Width * thick, new ArmShade(arm, 0.95f, 0.75f, pass, -1f));
                    if (!rich) continue;
                    // Bright stars and knots strung along it.
                    for (int i = 0; i < arm.Stars; i++)
                    {
                        float t = (i + 0.3f + 0.4f * Hash(arm.Seed + i * 3)) / (arm.Stars + 0.5f);
                        Point at = arm.Path[(int)(t * (arm.Path.Count - 1))];
                        at = new Point(at.X + (Hash(arm.Seed + i * 3 + 1) - 0.5f) * 0.09f, at.Y + (Hash(arm.Seed + i * 3 + 2) - 0.5f) * 0.05f);
                        if (at.Y > 0f != (pass == FAR)) continue;
                        if (pass == FAR && BehindBulge(at)) continue;
                        float star = (0.007f + 0.011f * Hash(arm.Seed + i * 5 + 3)) * (1f - at.Y * 0.5f);
                        m.Kite(at.X, at.Y, star, star, star, Ink.Lerp(Ink.Prism(VectorMesh.Mix(arm.From, arm.To, t)), _white, 0.55f + 0.4f * t));
                    }
                }

                if (pass == NEAR)
                {
                    m.Sparkle(0.01f, 0.04f, 0.4f, 0.11f, _white.With(0.9f));
                    if (rich) m.Sparkle(_sun.X, _sun.Y, 0.05f, 0.05f, _white);
                }

                m.Place(0f, 0f);
            }

            /// <summary>What moves in one half of the galaxy: its stars on their orbits, the light along its arms, its core.</summary>
            private static void GalaxyMotion(VectorMesh m, float x, float y, float size, float time, int pass, int count)
            {
                m.Place(x, y, ROLL, size);
                bool rich = count > 40;
                float thick = rich ? 1f : 1.7f;

                // Light runs out along each arm, one after another.
                for (int i = 0; i < _arms.Length - 1; i++)
                {
                    Arm arm = _arms[i];
                    float at = VectorMesh.Cycle(time + i * PULSE * 0.5f + (i > 1 ? 0.9f : 0f), PULSE) * 1.5f - 0.2f;
                    m.Stroke(arm.Path, false, 0.06f * arm.Width * thick, new ArmShade(arm, 1f, 0.9f, pass, at));
                }

                // The stars go round, the inner ones sooner, and light up as they cross an arm.
                for (int i = 0; i < count; i++)
                {
                    float radius = 0.26f + 0.72f * (float)Math.Sqrt(Hash(i * 4 + 201));
                    float angle = Hash(i * 4 + 202) * TAU - time * SPIN / Math.Max(radius, 0.34f);
                    if (Math.Sin(angle) > 0d != (pass == FAR)) continue;
                    Point at = Project(radius, angle, (Hash(i * 4 + 203) - 0.5f) * 0.05f);
                    if (pass == FAR && BehindBulge(at)) continue;
                    float off = (angle - ArmAngle(radius)) / PI;
                    off = (off - (float)Math.Floor(off) - 0.5f) * 2f;
                    float lit = (float)Math.Pow(Math.Abs(off), 5d);
                    float edge = 1f - VectorMesh.Smooth(0.82f, 0.98f, radius);
                    float star = (0.008f + 0.011f * Hash(i * 4 + 204)) * (1f - at.Y * 0.6f) * (0.7f + 0.7f * lit) * thick;
                    Ink ink = Ink.Lerp(Ink.Prism(i % 2 == 0 ? 0.04f : 0.46f), _white, 0.45f + 0.55f * lit).With((0.4f + 0.6f * lit) * edge);
                    m.Kite(at.X, at.Y, star, star, star, ink);
                    if (rich && lit > 0.55f && i % 5 == 0) m.Sparkle(at.X, at.Y, star * 3.2f, star * 3.2f, _white.With(lit * edge));
                }

                if (pass == NEAR)
                {
                    // The core breathes; the Sun glints.
                    float breath = 0.5f + 0.5f * (float)Math.Sin(time * TAU / 3.4f);
                    m.Glow(0.01f, 0.03f, 0.2f + 0.16f * breath, 0.15f + 0.12f * breath, _white.With(0.2f + 0.3f * breath));
                    m.Sparkle(0.01f, 0.04f, 0.3f + 0.24f * breath, 0.05f + 0.1f * breath, _white.With(0.35f + 0.5f * breath));
                    float glint = (float)Math.Sin(VectorMesh.Cycle(time, 2.2f) * PI);
                    glint *= glint;
                    if (rich) m.Sparkle(_sun.X, _sun.Y, 0.04f + 0.08f * glint, 0.04f + 0.08f * glint, _white.With(0.3f + 0.7f * glint));
                }

                m.Place(0f, 0f);
            }

            // ---------------------------------------------------------------- helpers

            private static float Hash(int seed)
            {
                double value = Math.Sin(seed * 12.9898d + 4.137d) * 43758.5453d;
                return (float)(value - Math.Floor(value));
            }

            /// <summary>Where the stream runs into the galaxy.</summary>
            private Point StreamEnd()
            {
                var from = new Point(_streamX, _streamY);
                var middle = new Point(_galaxyX, _galaxyY);
                return Point.Lerp(from, middle, 1f - _galaxySize * 0.45f / Math.Max(0.5f, (middle - from).Length));
            }

            /// <summary>A place in the stream: <c>along</c> from its start to the galaxy, <c>across</c> from -0.5 to 0.5.</summary>
            private Point StreamPoint(float along, float across)
            {
                Point at = Point.Lerp(new Point(_streamX, _streamY), StreamEnd(), along);
                return new Point(at.X, at.Y + across * VectorMesh.Mix(0.26f, 0.42f, along));
            }

            /// <summary>The stream's light: it rises out of nothing and sinks into the galaxy's middle.</summary>
            private void Stream(VectorMesh m, float width0, float width1, Ink ink0, Ink ink1)
            {
                var from = new Point(_streamX, _streamY);
                Point to = StreamEnd();
                Point early = Point.Lerp(from, to, 0.25f);
                float width = VectorMesh.Mix(width0, width1, 0.25f);
                Ink ink = Ink.Lerp(ink0, ink1, 0.25f);
                m.Beam(from, early, width0, width, ink0.With(0f), ink);
                m.Beam(early, to, width, width1, ink, ink1);
                m.Beam(to, new Point(_galaxyX, _galaxyY), width1, width1 * 0.4f, ink1, ink1.With(0f));
            }

            /// <summary>One line of the frame outside the plate, through the prism.</summary>
            private void FrameLine(VectorMesh m, float grow, float width, float alpha)
            {
                Path path = m.NewPath();
                Outline(path, grow);
                path.Subdivide(0.2f, true);
                m.Stroke(path, true, width, new VectorMesh.Spectrum(Turns, 0.5f, 0.3f, alpha));
            }

            /// <summary>The faint panes of the crystal the sky is seen through.</summary>
            private void Facets(VectorMesh m, float left, float right, float strength)
            {
                float h = Space.HalfHeight;
                const float STEP = 0.9f;
                int index = 0;
                for (float x = left; x + 0.4f < right; x += STEP, index++)
                {
                    float end = Math.Min(x + STEP, right);
                    float middle = (x + end) * 0.5f;
                    m.Triangle(new Point(x, h), new Point(end, h), new Point(middle, -h), _white.With(strength * (index % 2 == 0 ? 0.9f : 0.5f)));
                }
            }

            /// <summary>
            /// Half of the ring round the crest's star, from one angle to another. A negative
            /// <paramref name="alpha"/> draws the moon's trail instead, bright at <paramref name="to"/>.
            /// </summary>
            private void CrestRing(VectorMesh m, float y, float from, float to, float width, float alpha)
            {
                _ring.Clear();
                _ring.Arc(0f, y, 0.36f * _zoom, 0.1f * _zoom, from, to, 14, true, 0.22f);
                if (alpha < 0f) m.Stroke(_ring, false, width, new VectorMesh.Ramp(_white.With(0f), _white));
                else m.Stroke(_ring, false, width, new VectorMesh.Spectrum(1.4f, 0.25f, 0.45f, alpha));
            }

            /// <summary>A four-pointed star cut like a stone: each point has a light pane and a dark one.</summary>
            private static void CrystalStar(VectorMesh m, float x, float y, float reachX, float reachY, float zoom, float alpha)
            {
                m.Place(x, y, 0f, zoom);
                float waist = Math.Min(reachX, reachY) * 0.34f;
                var middle = new Point(0f, 0f);
                var top = new Point(0f, reachY);
                var right = new Point(reachX, 0f);
                var bottom = new Point(0f, -reachY);
                var left = new Point(-reachX, 0f);
                var upLeft = new Point(-waist, waist);
                var upRight = new Point(waist, waist);
                var downRight = new Point(waist, -waist);
                var downLeft = new Point(-waist, -waist);
                m.Triangle(middle, top, upLeft, _white.With(alpha));
                m.Triangle(middle, top, upRight, _mid.With(alpha));
                m.Triangle(middle, right, upRight, _pale.With(alpha));
                m.Triangle(middle, right, downRight, _shade.With(alpha));
                m.Triangle(middle, bottom, downRight, _shade.With(alpha));
                m.Triangle(middle, bottom, downLeft, _mid.With(alpha));
                m.Triangle(middle, left, downLeft, _mid.With(alpha));
                m.Triangle(middle, left, upLeft, _white.With(alpha));
                m.Kite(0f, 0f, waist * 0.7f, waist * 0.7f, waist * 0.7f, _white.With(alpha));
                m.Place(0f, 0f);
            }

            /// <summary>The flash on a star's tip as the comet passes it.</summary>
            private static void Flash(VectorMesh m, float x, float y, float size, float shown)
            {
                if (shown < 0.04f) return;
                m.Sparkle(x, y, size * (0.5f + shown), size * 0.5f * (0.5f + shown), _white.With(shown));
            }

            /// <summary>One spiral arm, as it is seen.</summary>
            private sealed class Arm
            {
                internal readonly Path Path = new Path();
                internal readonly float From;
                internal readonly float To;
                internal readonly float Alpha;
                internal readonly float Width;
                internal readonly int Stars;
                internal readonly int Seed;

                /// <param name="turn">How far round from the bar's end it starts.</param>
                /// <param name="from">The prism at its root.</param>
                /// <param name="to">The prism at its tip.</param>
                internal Arm(float turn, float inner, float outer, int steps, float from, float to, float alpha, float width, int stars)
                {
                    From = from;
                    To = to;
                    Alpha = alpha;
                    Width = width;
                    Stars = stars;
                    Seed = 300 + (int)(turn * 100f);
                    for (int i = 0; i <= steps; i++)
                    {
                        float radius = VectorMesh.Mix(inner, outer, (float)i / steps);
                        Path.Add(Project(radius, turn + ArmAngle(radius), 0f));
                    }
                }
            }

            /// <summary>
            /// An arm's colour: white hot at its root, the prism toward its tip, fading out there; only the
            /// half of the disc asked for. With a light on its way, only the light.
            /// </summary>
            private readonly struct ArmShade : VectorMesh.IShade
            {
                private readonly float _from;
                private readonly float _to;
                private readonly float _alpha;
                private readonly float _heat;
                private readonly int _pass;
                private readonly float _light;

                internal ArmShade(Arm arm, float alpha, float heat, int pass, float light)
                {
                    _from = arm.From;
                    _to = arm.To;
                    _alpha = alpha * arm.Alpha;
                    _heat = heat;
                    _pass = pass;
                    _light = light;
                }

                public Ink At(Point point, float along)
                {
                    if (point.Y > 0f != (_pass == FAR)) return default;
                    float shown = VectorMesh.Smooth(0f, 0.1f, along) * (1f - VectorMesh.Smooth(0.5f, 1f, along));
                    // The near side is the brighter.
                    shown *= 0.9f - 0.25f * point.Y;
                    if (_pass == FAR && BehindBulge(point)) shown = 0f;
                    Ink ink = Ink.Lerp(Ink.Prism(VectorMesh.Mix(_from, _to, along)), Ink.White(1f), _heat * (1f - 0.75f * along));
                    if (_light <= -1f) return ink.With(VectorMesh.Clamp01(_alpha * shown));
                    float near = 1f - Math.Abs(along - _light) / 0.16f;
                    return near <= 0f ? default : ink.With(VectorMesh.Clamp01(_alpha * shown * near * 1.3f));
                }
            }
        }
    }
}
