using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    internal abstract partial class SpecialPlateArt
    {
        /// <summary>皆传 ω (FCLVL 12): past the limit, <see cref="OverlimitFullComboArt"/>.</summary>
        private static SpecialPlateArt OverlimitFullCombo(in MedalStep step) => new OverlimitFullComboArt();

        /// <summary>真·皆传 ω (APLVL 12): past the limit, <see cref="OverlimitAllPerfectArt"/>.</summary>
        private static SpecialPlateArt OverlimitAllPerfect(in MedalStep step) => new OverlimitAllPerfectArt();

        /// <summary>
        /// 皆传 ω: α's great summit (<see cref="LimitFullComboArt"/>) driven past its limit. The gold is
        /// gone: the plate is blood red on a dark wine face, its cores and hearts a sick acid yellow.
        /// Nothing on it keeps one color. The line round the plate runs from red to acid and back while
        /// black stretches crawl up both sides toward the summit; the face swells with a double heartbeat,
        /// and at each beat the whole outline is thrown outward as two fading echoes, red then acid, and
        /// the grade's ω jumps to Ω. Warning stripes march across the band, and two rings turn round the
        /// summit's star like a gyroscope come loose, the near side bright, the far side dim, a bead on
        /// each. The emblem's summit wears a broken ring that passes behind it. α's own lights, bursts
        /// and embers stay, in the new colors. Pairs with <see cref="OverlimitAllPerfectArt"/>, which also
        /// uses the parts kept here.
        /// </summary>
        private sealed class OverlimitFullComboArt : LimitFullComboArt
        {
            /// <summary>One heartbeat: half of α's lap, so a beat lands as its lights meet at the summit and at the foot.</summary>
            internal const float BEAT = 2.6f;

            private const float SECOND_THUMP = 0.28f;
            private const float ECHO = 0.95f;
            private const string CALM = "ω";
            private const string SURGE = "Ω";

            private static readonly Ink _blood = Ink.Of(255, 44, 84);
            private static readonly Ink _acid = Ink.Of(206, 255, 64);
            private static readonly Ink _void = Ink.Of(26, 0, 16);
            private static readonly Ink _pale = Ink.Of(226, 255, 120);
            private static readonly Ink _text = Ink.Of(246, 255, 214);

            private readonly Point[] _clip = new Point[8];
            private readonly Point[] _clipped = new Point[8];
            private readonly Path _echo = new Path();

            internal OverlimitFullComboArt()
                : base(LIMIT_BUILD, Ink.Of(255, 104, 92), Ink.Of(188, 6, 52), Ink.Of(255, 56, 88), _pale, Ink.Of(150, 44, 230),
                    Ink.Of(118, 22, 50), Ink.Of(48, 8, 28), Ink.Of(196, 240, 84))
            {
            }

            internal override Ink TextTop => _text;

            internal override string GradeAt(float time) => Surging(time) ? SURGE : CALM;

            private float RingWeight => Space.Compact ? 0.62f : 0.5f;

            private Point Summit
            {
                get
                {
                    Peak summit = Crown[Crown.Length / 2];
                    return new Point(summit.X, Space.HalfHeight + summit.Height + 0.03f);
                }
            }

            internal override void Ground(VectorMesh m)
            {
                base.Ground(m);
                // The limiter round the summit's star, broken: its far half, behind the line.
                Point summit = Summit;
                BrokenRing(m, summit.X, summit.Y, 0.4f * RingWeight, 0.12f * RingWeight, 0.3f, false, _acid, RingWeight);
            }

            internal override void Frame(VectorMesh m)
            {
                base.Frame(m);
                Point summit = Summit;
                BrokenRing(m, summit.X, summit.Y, 0.4f * RingWeight, 0.12f * RingWeight, 0.3f, true, _acid, RingWeight);
            }

            internal override void GroundMotion(VectorMesh m, float time)
            {
                float h = Space.HalfHeight;
                // The face swells with the beat.
                m.Glow(0f, 0f, Space.HalfWidth * 0.92f, h * 0.95f, _blood.With(0.06f + 0.16f * Thump(time)));
                if (!Space.Compact) Hazard(m, _clip, _clipped, -Space.HalfWidth + 0.1f, Space.Band - 0.04f, h - 0.1f, time, _void.With(0.42f));
                base.GroundMotion(m, time);
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                bool compact = Space.Compact;
                // The line itself changes color, and black crawls up it toward the summit.
                m.Stroke(OutlinePath, true, compact ? 0.07f : 0.05f, new Creep(_blood, _acid, _void, time, 0.25f, compact ? 3 : 7));
                base.FrameMotion(m, time);

                // Each beat throws the outline outward, twice.
                for (int thump = 0; thump < 2; thump++)
                {
                    float age = Age(time, thump);
                    if (age <= 0f || age >= 1f) continue;
                    float fade = (1f - age) * (1f - age);
                    Path path = m.NewPath();
                    PlateOutline(path, Outer + 0.03f + (compact ? 0.07f : 0.1f) * (1f - fade), Corner.Round, 0f, Crown, Pendants);
                    Thin(path, _echo);
                    m.Stroke(_echo, true, 0.008f + 0.03f * (1f - age), (thump == 0 ? _blood : _acid).With(0.85f * fade));
                }

                Point summit = Summit;
                Gyro(m, summit.X, summit.Y, compact ? 0.115f : 0.15f, time, _acid, _pale);
            }

            internal override void Emblem(VectorMesh m)
            {
                BrokenRing(m, 0f, 0.42f, 0.23f, 0.068f, 0.3f, false, _acid, 1f);
                base.Emblem(m);
                BrokenRing(m, 0f, 0.42f, 0.23f, 0.068f, 0.3f, true, _acid, 1f);
            }

            internal override void DiscMotion(VectorMesh m, float time)
            {
                Path path = m.NewPath();
                DiscLine(path, -0.018f, false);
                m.Stroke(path, true, 0.05f, new Creep(_blood, _acid, _void, time, 0.5f, 4));
                base.DiscMotion(m, time);
                for (int thump = 0; thump < 2; thump++)
                {
                    float age = Age(time, thump);
                    if (age <= 0f || age >= 1f) continue;
                    float fade = (1f - age) * (1f - age);
                    path = m.NewPath();
                    DiscLine(path, 0.02f + 0.065f * (1f - fade), false);
                    m.Stroke(path, true, 0.006f + 0.02f * (1f - age), (thump == 0 ? _blood : _acid).With(0.85f * fade));
                }

                Gyro(m, 0f, 0.7f, 0.1f, time, _acid, _pale);
            }

            // ------------------------------------------------------------ what both ω plates are made of

            /// <summary>True for a moment after each beat, never at 0: the grade shows Ω instead of ω.</summary>
            internal static bool Surging(float time)
            {
                float into = VectorMesh.Cycle(time, BEAT) * BEAT;
                return into > 0.04f && into < 0.2f;
            }

            /// <summary>A double heartbeat: 1 at each beat and again just after, falling away between.</summary>
            internal static float Thump(float time)
            {
                float into = VectorMesh.Cycle(time, BEAT) * BEAT;
                float first = into < 0.5f ? 1f - into / 0.5f : 0f;
                float second = into > SECOND_THUMP && into < 0.9f ? 1f - (into - SECOND_THUMP) / (0.9f - SECOND_THUMP) : 0f;
                return Math.Max(first * first, 0.8f * second * second);
            }

            /// <summary>How far an echo has gone since its thump, 0 to 1; outside that it is not there.</summary>
            internal static float Age(float time, int thump) => (VectorMesh.Cycle(time, BEAT) * BEAT - thump * SECOND_THUMP) / ECHO;

            /// <summary>
            /// Two rings turning round a point like a gyroscope come loose: each an ellipse that swings
            /// and tips, its near side bright and its far side dim, with a bead riding it.
            /// </summary>
            internal static void Gyro(VectorMesh m, float x, float y, float radius, float time, Ink ink, Ink bead)
            {
                const int STEPS = 20;
                for (int ring = 0; ring < 2; ring++)
                {
                    float tilt = ring == 0 ? time * 0.8f : 1.9f - time * 0.55f;
                    float pitch = 0.36f + 0.2f * (float)Math.Sin(time * 0.9f + ring * 2.1f);
                    float size = radius * (ring == 0 ? 1f : 0.72f);
                    Path path = m.NewPath();
                    path.Arc(x, y, size, size * pitch, 0f, TAU, STEPS, false, tilt);
                    m.Stroke(path, true, radius * 0.1f, new Orbit(ink));

                    float at = time * (ring == 0 ? 2.6f : -1.9f);
                    float u = (float)Math.Cos(at) * size;
                    float v = (float)Math.Sin(at) * size * pitch;
                    float cos = (float)Math.Cos(tilt);
                    float sin = (float)Math.Sin(tilt);
                    float near = 0.5f - 0.5f * (float)Math.Sin(at);
                    m.Diamond(x + u * cos - v * sin, y + u * sin + v * cos, radius * (0.1f + 0.1f * near), bead.With(0.35f + 0.65f * near), default);
                }
            }

            /// <summary>
            /// Half of a tilted ring with a piece missing: the far half goes under what it is round, the
            /// near half over it.
            /// </summary>
            internal static void BrokenRing(VectorMesh m, float x, float y, float radiusX, float radiusY, float tilt, bool near, Ink ink,
                float weight)
            {
                Path path = m.NewPath();
                if (near)
                {
                    path.Arc(x, y, radiusX, radiusY, PI, PI * 1.62f, 10, true, tilt);
                    m.Stroke(path, false, 0.034f * weight, ink);
                    path = m.NewPath();
                    path.Arc(x, y, radiusX, radiusY, PI * 1.8f, TAU, 6, true, tilt);
                    m.Stroke(path, false, 0.034f * weight, ink);
                    Point end = Point.Polar(tilt, radiusX);
                    m.Diamond(x + end.X, y + end.Y, 0.05f * weight, ink, default);
                    m.Diamond(x - end.X, y - end.Y, 0.05f * weight, ink, default);
                }
                else
                {
                    path.Arc(x, y, radiusX, radiusY, 0f, PI, 14, true, tilt);
                    m.Stroke(path, false, 0.022f * weight, ink.With(0.5f));
                }
            }

            /// <summary>Warning stripes marching to the right, cut off at <paramref name="left"/> and <paramref name="right"/>.</summary>
            internal static void Hazard(VectorMesh m, Point[] clip, Point[] clipped, float left, float right, float half, float time, Ink ink)
            {
                const float PITCH = 0.25f;
                const float STRIPE = 0.115f;
                if (right - left < PITCH) return;
                float slant = half * 2f;
                for (float x = left - slant - PITCH + VectorMesh.Cycle(time, 5f) * PITCH; x < right; x += PITCH)
                {
                    clip[0] = new Point(x, -half);
                    clip[1] = new Point(x + slant, half);
                    clip[2] = new Point(x + slant + STRIPE, half);
                    clip[3] = new Point(x + STRIPE, -half);
                    int count = Clip(clip, 4, clipped, left, 1f);
                    count = Clip(clipped, count, clip, right, -1f);
                    if (count < 3) continue;
                    Path path = m.NewPath();
                    Point middle = default;
                    for (int i = 0; i < count; i++)
                    {
                        path.Add(clip[i]);
                        middle += clip[i];
                    }

                    m.Fill(path, middle * (1f / count), ink);
                }
            }

            /// <summary>The same closed line with fewer points along its straight and gentle stretches.</summary>
            private static void Thin(Path from, Path to)
            {
                to.Clear();
                Point kept = from[0];
                to.Add(kept);
                for (int i = 1; i < from.Count; i++)
                {
                    Point here = from[i];
                    Point before = here - from[i - 1];
                    Point after = from[(i + 1) % from.Count] - here;
                    bool corner = before.X * after.X + before.Y * after.Y < 0.9f * before.Length * after.Length;
                    if (!corner && (here - kept).Length < 0.06f) continue;
                    kept = here;
                    to.Add(kept);
                }
            }

            /// <summary>The part of a convex shape on one side of <paramref name="x"/>: the right with keep 1, the left with -1.</summary>
            private static int Clip(Point[] from, int count, Point[] to, float x, float keep)
            {
                int kept = 0;
                for (int i = 0; i < count; i++)
                {
                    Point a = from[i];
                    Point b = from[(i + 1) % count];
                    bool insideA = (a.X - x) * keep >= 0f;
                    bool insideB = (b.X - x) * keep >= 0f;
                    if (insideA) to[kept++] = a;
                    if (insideA != insideB) to[kept++] = Point.Lerp(a, b, (x - a.X) / (b.X - a.X));
                }

                return kept;
            }

            /// <summary>
            /// The color of a line that will not hold still: it runs between two colors along its length
            /// and in time, and dark stretches crawl along it from both sides toward <c>fold</c> (where
            /// the summit is, 0 to 1 along the stroke). Colors that are clear leave only the dark.
            /// </summary>
            internal readonly struct Creep : VectorMesh.IShade
            {
                private readonly Ink _first;
                private readonly Ink _second;
                private readonly Ink _dark;
                private readonly float _time;
                private readonly float _fold;
                private readonly int _bands;

                internal Creep(Ink first, Ink second, Ink dark, float time, float fold, int bands)
                {
                    _first = first;
                    _second = second;
                    _dark = dark;
                    _time = time;
                    _fold = fold;
                    _bands = bands;
                }

                public Ink At(Point point, float along)
                {
                    float away = Math.Abs(along - _fold);
                    if (away > 0.5f) away = 1f - away;
                    away *= 2f;
                    float drift = 0.5f + 0.5f * (float)Math.Sin(TAU * (away * 1.5f + _time * 0.21f));
                    float crawl = 0.5f + 0.5f * (float)Math.Sin(TAU * (away * _bands + _time * 0.5f));
                    return Ink.Lerp(Ink.Lerp(_first, _second, drift * drift), _dark, VectorMesh.Smooth(0.55f, 0.92f, crawl));
                }
            }

            /// <summary>A ring seen at a slant: the half that is nearer is bright, the farther half dim.</summary>
            private readonly struct Orbit : VectorMesh.IShade
            {
                private readonly Ink _ink;

                internal Orbit(Ink ink) => _ink = ink;

                public Ink At(Point point, float along) => _ink.Fade(0.6f - 0.4f * (float)Math.Sin(TAU * along));
            }
        }

        /// <summary>
        /// 真·皆传 ω: α's great stone (<see cref="LimitAllPerfectArt"/>) driven past its limit. The clear
        /// violet crystal has turned: the stones are dark, one pane lit a cold mint and one almost black,
        /// on a deep teal face, and where α's frame ran through the prism this one runs through poison
        /// green, cyan, violet and magenta, drifting all the time. Black stretches crawl up both sides
        /// of the frame toward the great stone; the face flushes magenta with a double heartbeat, and at
        /// each beat the cut outline is thrown outward as two fading echoes, magenta then mint, and the
        /// grade's ω jumps to Ω. Warning stripes march across the band, and two magenta rings turn round
        /// the great stone like a gyroscope come loose. The emblem's stone wears a broken ring that
        /// passes behind it. α's lights and glints stay, in the new colors. Pairs with
        /// <see cref="OverlimitFullComboArt"/>, whose parts it borrows.
        /// </summary>
        private sealed class OverlimitAllPerfectArt : LimitAllPerfectArt
        {
            private static readonly Ink _mint = Ink.Of(226, 255, 244);
            private static readonly Ink _venom = Ink.Of(255, 56, 176);
            private static readonly Ink _void = Ink.Of(8, 2, 26);

            /// <summary>Round and back again, so the turn has no seam.</summary>
            private static readonly Ink[] _hues =
            {
                Ink.Of(156, 255, 84), Ink.Of(30, 236, 196), Ink.Of(156, 255, 84), Ink.Of(255, 40, 160), Ink.Of(120, 30, 210),
                Ink.Of(255, 40, 160)
            };

            private readonly Point[] _clip = new Point[8];
            private readonly Point[] _clipped = new Point[8];

            internal OverlimitAllPerfectArt()
                : base(LIMIT_BUILD, _mint, Ink.Of(36, 132, 136), Ink.Of(26, 50, 92), Ink.Of(8, 6, 30), Ink.Of(22, 92, 92),
                    Ink.Of(12, 24, 52), Ink.Of(132, 240, 212))
            {
            }

            internal override string GradeAt(float time) => OverlimitFullComboArt.Surging(time) ? "Ω" : "ω";

            protected override Ink Hue(float position, float a)
            {
                float at = (position - (float)Math.Floor(position)) * _hues.Length;
                int index = (int)at;
                return Ink.Lerp(_hues[index % _hues.Length], _hues[(index + 1) % _hues.Length], at - index).With(a);
            }

            private float RingWeight => Space.Compact ? 0.62f : 0.5f;

            internal override void Ground(VectorMesh m)
            {
                base.Ground(m);
                // The limiter round the great stone, broken: its far half, behind the stones.
                Point stone = GreatStone;
                OverlimitFullComboArt.BrokenRing(m, stone.X, stone.Y, 0.56f * RingWeight, 0.15f * RingWeight, -0.2f, false, _venom, RingWeight);
            }

            internal override void Frame(VectorMesh m)
            {
                base.Frame(m);
                Point stone = GreatStone;
                OverlimitFullComboArt.BrokenRing(m, stone.X, stone.Y, 0.56f * RingWeight, 0.15f * RingWeight, -0.2f, true, _venom, RingWeight);
            }

            internal override void GroundMotion(VectorMesh m, float time)
            {
                float h = Space.HalfHeight;
                // The face flushes with the beat.
                m.Glow(0f, 0f, Space.HalfWidth * 0.92f, h * 0.95f, _venom.With(0.04f + 0.15f * OverlimitFullComboArt.Thump(time)));
                if (!Space.Compact)
                {
                    OverlimitFullComboArt.Hazard(m, _clip, _clipped, -Space.HalfWidth + 0.12f, Space.Band - 0.04f, h - 0.1f, time,
                        _void.With(0.4f));
                }

                base.GroundMotion(m, time);
            }

            internal override void FrameMotion(VectorMesh m, float time)
            {
                bool compact = Space.Compact;
                base.FrameMotion(m, time);
                // Black crawls up the frame toward the great stone.
                m.Stroke(OutlinePath, true, compact ? 0.062f : 0.044f,
                    new OverlimitFullComboArt.Creep(_void.With(0f), _void.With(0f), _void.With(0.9f), time, 0.25f, compact ? 3 : 7));

                // Each beat throws the outline outward, twice.
                for (int thump = 0; thump < 2; thump++)
                {
                    float age = OverlimitFullComboArt.Age(time, thump);
                    if (age <= 0f || age >= 1f) continue;
                    float fade = (1f - age) * (1f - age);
                    Path path = m.NewPath();
                    Outline(path, Outer + 0.03f + (compact ? 0.12f : 0.17f) * (1f - fade));
                    m.Stroke(path, true, 0.008f + 0.03f * (1f - age), (thump == 0 ? _venom : _mint).With(0.85f * fade));
                }

                Point stone = GreatStone;
                OverlimitFullComboArt.Gyro(m, stone.X, stone.Y, compact ? 0.2f : 0.25f, time, _venom, _mint);
            }

            internal override void Emblem(VectorMesh m)
            {
                OverlimitFullComboArt.BrokenRing(m, 0f, 0.06f, 0.36f, 0.1f, -0.16f, false, _venom, 1f);
                base.Emblem(m);
                OverlimitFullComboArt.BrokenRing(m, 0f, 0.06f, 0.36f, 0.1f, -0.16f, true, _venom, 1f);
            }

            internal override void DiscMotion(VectorMesh m, float time)
            {
                base.DiscMotion(m, time);
                Path path = m.NewPath();
                path.Arc(0f, 0f, 0.482f, 0.482f, -PI * 0.5f, -PI * 2.5f, 64, false);
                m.Stroke(path, true, 0.044f, new OverlimitFullComboArt.Creep(_void.With(0f), _void.With(0f), _void.With(0.9f), time, 0.5f, 4));
                for (int thump = 0; thump < 2; thump++)
                {
                    float age = OverlimitFullComboArt.Age(time, thump);
                    if (age <= 0f || age >= 1f) continue;
                    float fade = (1f - age) * (1f - age);
                    m.Ring(0f, 0f, 0.53f + 0.1f * (1f - fade), 0.006f + 0.02f * (1f - age), (thump == 0 ? _venom : _mint).With(0.85f * fade));
                }

                OverlimitFullComboArt.Gyro(m, 0f, 0.545f, 0.14f, time, _venom, _mint);
            }
        }
    }
}
