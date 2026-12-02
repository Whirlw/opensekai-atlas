using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The avatars only the 商店 sells. The six at 3000 coins have more to them than the achievements'
    /// avatars: shading across their parts, a highlight, the small pieces the real thing has, each piece
    /// in the color of what it is made of (graphite, brass, wood, chrome) beside the avatar's. The six at
    /// 10000 are in full color on a sky of their own and add a second layer that moves
    /// (<see cref="DrawMotion"/>): sparks, a slow turn, light on its way round, all slow enough to sit on a page.
    /// </summary>
    internal static partial class AvatarArt
    {
        /// <summary>Where the crown's sparks land, in turn: the points, then the gems.</summary>
        private static readonly Point[] _crownSparks =
        {
            new Point(-0.27f, 0.14f), new Point(0.13f, 0.22f), new Point(0.02f, -0.14f), new Point(-0.13f, 0.22f),
            new Point(0.27f, 0.14f), new Point(-0.17f, -0.13f)
        };

        /// <summary>The constellation on the whale's back, in the order its lines join them.</summary>
        private static readonly Point[] _whaleStars =
        {
            new Point(-0.2f, 0.06f), new Point(-0.08f, 0.09f), new Point(0.03f, 0.065f), new Point(0.14f, 0.03f),
            new Point(0.07f, -0.05f), new Point(-0.09f, -0.03f)
        };

        /// <summary>Stars in the sky round the whale and the eclipse.</summary>
        private static readonly Point[] _sky =
        {
            new Point(-0.33f, 0.27f), new Point(-0.12f, 0.38f), new Point(0.2f, 0.36f), new Point(0.38f, 0.02f),
            new Point(-0.4f, -0.08f), new Point(0.3f, -0.3f), new Point(-0.24f, -0.36f), new Point(0.05f, 0.44f)
        };

        /// <summary>True for an avatar drawn again every frame over its still layer.</summary>
        internal static bool Moves(string id)
        {
            switch (id)
            {
                case "star_crown":
                case "crystal_note":
                case "galaxy_record":
                case "corona":
                case "star_whale":
                case "phoenix_feather":
                // The three a special medal gives.
                case "prism_eye":
                case "seventh_light":
                case "final_barline":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The moving layer of <paramref name="id"/> at <paramref name="time"/> seconds; nothing for one that holds still.</summary>
        internal static void DrawMotion(VectorMesh mesh, string id, Ink color, float time)
        {
            var tones = new Tones(color);
            mesh.Place(0f, 0f);
            switch (id)
            {
                case "star_crown": StarCrownMotion(mesh, tones, time); break;
                case "crystal_note": CrystalNoteMotion(mesh, tones, time); break;
                case "galaxy_record": GalaxyRecordMotion(mesh, tones, time); break;
                case "corona": CoronaMotion(mesh, tones, time); break;
                case "star_whale": StarWhaleMotion(mesh, tones, time); break;
                case "phoenix_feather": PhoenixFeatherMotion(mesh, tones, time); break;
                case "prism_eye": PrismEyeMotion(mesh, time); break;
                case "seventh_light": SeventhLightMotion(mesh, time); break;
                case "final_barline": FinalBarlineMotion(mesh, time); break;
            }

            mesh.Place(0f, 0f);
        }

        private static Action<VectorMesh, Tones> FindSold(string id)
        {
            switch (id)
            {
                case "headphones": return Headphones;
                case "microphone": return Microphone;
                case "metronome": return Metronome;
                case "cassette": return Cassette;
                case "penlights": return Penlights;
                case "snare_drum": return SnareDrum;
                case "star_crown": return StarCrown;
                case "crystal_note": return CrystalNote;
                case "galaxy_record": return GalaxyRecord;
                case "corona": return Corona;
                case "star_whale": return StarWhale;
                case "phoenix_feather": return PhoenixFeather;
                default: return null;
            }
        }

        // ---------------------------------------------------------------- 3000 coins

        /// <summary>耳机: a graphite band padded in rose over two cups, the sound spilling out to both sides.</summary>
        private static void Headphones(VectorMesh m, Tones t)
        {
            m.Glow(0f, -0.04f, 0.46f, 0.4f, t.Color.With(0.45f));
            for (int side = -1; side <= 1; side += 2)
            {
                float facing = side > 0 ? 0f : PI;
                for (int i = 0; i < 3; i++)
                {
                    m.ArcLine(side * 0.27f, -0.17f, 0.13f + i * 0.055f, facing - 0.5f, facing + 0.5f, 0.022f - i * 0.005f,
                        Ink.Lerp(t.Light, _rose, i * 0.5f).With(0.8f - i * 0.22f));
                }
            }

            // The band: dark underneath, lit along its top, a cushion under the crown.
            m.Stroke(Oval(m, 0f, -0.06f, 0.272f, 0.302f, PI * 1.02f, -PI * 0.02f), false, 0.072f, _soot);
            m.Stroke(Oval(m, 0f, -0.06f, 0.27f, 0.3f, PI * 1.02f, -PI * 0.02f), false, 0.048f,
                new VectorMesh.Rise(_graphite, Ink.Lerp(_graphite, _silver, 0.5f), -0.06f, 0.24f));
            m.Stroke(Oval(m, 0f, -0.06f, 0.284f, 0.314f, PI * 0.8f, PI * 0.42f), false, 0.012f, _white.With(0.6f));
            m.Stroke(Oval(m, 0f, -0.06f, 0.22f, 0.25f, PI * 0.74f, PI * 0.26f), false, 0.05f,
                new VectorMesh.Rise(Ink.Lerp(_rose, _soot, 0.4f), _rose, 0.1f, 0.2f));
            for (int i = 0; i < 6; i++)
            {
                float angle = PI * 0.71f - i * PI * 0.42f / 5f;
                m.Dot(0.22f * (float)Math.Cos(angle), -0.06f + 0.25f * (float)Math.Sin(angle), 0.007f, _white.With(0.8f));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.27f;
                float plate = x + side * 0.025f;
                m.Box(x, -0.02f, 0.022f, 0.05f, 0.012f, new VectorMesh.Across(_white, Ink.Lerp(_silver, _graphite, 0.45f), x - 0.022f, x + 0.022f));
                m.Box(x - side * 0.05f, -0.17f, 0.045f, 0.12f, 0.045f, Ink.Lerp(_soot, _graphite, 0.45f));
                m.Box(x + side * 0.015f, -0.17f, 0.07f, 0.135f, 0.06f, new VectorMesh.Rise(_soot, _graphite, -0.3f, -0.04f));
                m.Box(plate, -0.17f, 0.045f, 0.1f, 0.042f, new VectorMesh.Rise(t.Color, t.Light, -0.27f, -0.07f));
                m.Line(plate - 0.024f, -0.12f, plate - 0.024f, -0.21f, 0.01f, _white.With(0.65f));
                m.Dot(plate, -0.17f, 0.022f, _white);
                m.Dot(plate, -0.17f, 0.011f, _rose);
            }
        }

        /// <summary>麦克风: a stage microphone under its spot: a silver grille, a gold collar and a black handle.</summary>
        private static void Microphone(VectorMesh m, Tones t)
        {
            Ink steel = Ink.Of(116, 124, 146);
            m.Beam(new Point(0f, 0.62f), new Point(0f, -0.3f), 0.18f, 0.8f, _white.With(0.2f), t.Color.With(0.04f));
            m.Glow(0f, 0.12f, 0.34f, 0.34f, t.Color.With(0.5f));
            m.Ellipse(0f, -0.385f, 0.17f, 0.035f, 0f, _graphite);
            m.Line(0f, -0.38f, 0f, -0.25f, 0.032f, steel);
            // The handle narrows down; a switch on it and rings round the grip.
            Path handle = m.NewPath();
            handle.Add(-0.072f, -0.03f);
            handle.Add(0.072f, -0.03f);
            handle.Add(0.042f, -0.28f);
            handle.Add(-0.042f, -0.28f);
            m.Fill(handle, new Point(0f, -0.15f), new VectorMesh.Across(Ink.Lerp(_graphite, _silver, 0.3f), _soot, -0.07f, 0.07f));
            m.Box(-0.012f, -0.09f, 0.014f, 0.03f, 0.012f, t.Color);
            for (int i = 0; i < 3; i++)
            {
                float y = -0.18f - i * 0.03f;
                float half = 0.05f - i * 0.004f;
                m.Line(-half, y, half, y, 0.008f, steel.With(0.6f));
            }

            m.Box(0f, -0.025f, 0.118f, 0.03f, 0.014f, new VectorMesh.Rise(_goldDeep, Ink.Lerp(_gold, _white, 0.4f), -0.055f, 0.005f));
            // The head, its grille a lattice of holes.
            m.Box(0f, 0.16f, 0.14f, 0.165f, 0.14f, new VectorMesh.Rise(steel, Ink.Lerp(_silver, _white, 0.55f), 0f, 0.32f));
            for (int row = 0; row < 11; row++)
            {
                for (int column = 0; column < 10; column++)
                {
                    float x = -0.126f + column * 0.028f + row % 2 * 0.014f;
                    float y = 0.02f + row * 0.028f;
                    if (InCapsule(x, y, 0.16f, 0.118f, 0.143f)) m.Dot(x, y, 0.0075f, _soot.With(0.45f));
                }
            }

            m.Line(-0.138f, 0.15f, 0.138f, 0.15f, 0.02f, t.Color);
            m.ArcLine(0f, 0.185f, 0.115f, PI * 0.6f, PI * 0.9f, 0.022f, _white.With(0.85f));
            m.Dot(-0.085f, 0.06f, 0.012f, _white.With(0.5f));
            m.Sparkle(0.27f, 0.3f, 0.05f, 0.05f, _white);
            m.Sparkle(-0.29f, 0.12f, 0.032f, 0.032f, _gold);
            m.Diamond(0.3f, 0.02f, 0.018f, t.Light.Fade(0.7f), default);
        }

        /// <summary>节拍器: the walnut pyramid with its cream scale, the brass rod swung out to one side of the beat.</summary>
        private static void Metronome(VectorMesh m, Tones t)
        {
            const float SWING = 0.42f;
            const float ROD = 0.46f;
            Ink walnut = Ink.Of(176, 104, 62);
            Ink walnutDeep = Ink.Of(88, 46, 30);
            var pivot = new Point(0f, -0.14f);
            m.Glow(0f, 0.02f, 0.44f, 0.44f, t.Color.With(0.42f));
            // Where the rod swings: its arc, and a ghost of it on the far side.
            Path arc = m.NewPath();
            arc.Arc(pivot.X, pivot.Y, ROD, ROD, PI * 0.5f - SWING, PI * 0.5f + SWING, 24);
            m.Stroke(arc, false, 0.012f, _white.With(0.3f));
            Point far = pivot + Point.Polar(PI * 0.5f + SWING, ROD);
            m.Line(pivot.X, pivot.Y, far.X, far.Y, 0.016f, _white.With(0f), _white.With(0.22f));

            Path body = Pyramid(m);
            m.Fill(body, new Point(0f, -0.05f), new VectorMesh.Across(walnut, walnutDeep, -0.2f, 0.2f));
            m.Stroke(Pyramid(m), true, 0.022f, _gold);
            m.Box(0f, 0.28f, 0.1f, 0.026f, 0.02f, Ink.Lerp(_gold, _white, 0.35f));
            // The scale down the middle, its tempo mark in red.
            Path plate = m.NewPath();
            plate.Add(-0.065f, -0.1f);
            plate.Add(0.065f, -0.1f);
            plate.Add(0.036f, 0.225f);
            plate.Add(-0.036f, 0.225f);
            m.Fill(plate, new Point(0f, 0.06f), _cream);
            for (int i = 0; i < 9; i++)
            {
                float y = -0.07f + i * 0.034f;
                float half = (i % 2 == 0 ? 0.034f : 0.02f) * (1f - i * 0.05f);
                m.Line(-half, y, half, y, i == 4 ? 0.011f : 0.008f, i == 4 ? Ink.Of(222, 64, 78) : walnutDeep.With(0.85f));
            }

            // The door to the works, and the plinth.
            m.Box(0f, -0.205f, 0.09f, 0.05f, 0.02f, Ink.Lerp(walnutDeep, _soot, 0.3f));
            m.BoxLine(0f, -0.205f, 0.09f, 0.05f, 0.02f, 0.01f, _gold.With(0.6f));
            m.Dot(0.055f, -0.205f, 0.011f, _gold);
            m.Box(0f, -0.315f, 0.275f, 0.036f, 0.02f, new VectorMesh.Rise(Ink.Lerp(walnutDeep, _soot, 0.45f), walnut, -0.35f, -0.28f));
            m.Line(-0.25f, -0.285f, 0.25f, -0.285f, 0.008f, _gold.With(0.6f));

            // The rod, its weight, and the pivot.
            float angle = PI * 0.5f - SWING;
            Point tip = pivot + Point.Polar(angle, ROD);
            m.Line(pivot.X, pivot.Y, tip.X, tip.Y, 0.02f, Ink.Lerp(_silver, _white, 0.4f));
            Point at = pivot + Point.Polar(angle, 0.3f);
            m.Place(at.X, at.Y, angle - PI * 0.5f);
            Path weight = m.NewPath();
            weight.Add(-0.048f, -0.03f);
            weight.Add(0.048f, -0.03f);
            weight.Add(0.032f, 0.036f);
            weight.Add(-0.032f, 0.036f);
            m.Fill(weight, default, new VectorMesh.Across(Ink.Lerp(_gold, _white, 0.45f), _goldDeep, -0.04f, 0.04f));
            m.Place(0f, 0f);
            m.Dot(pivot.X, pivot.Y, 0.024f, _gold);
            m.Dot(pivot.X, pivot.Y, 0.01f, walnutDeep);
            m.Dot(tip.X, tip.Y, 0.014f, _white);
        }

        /// <summary>磁带: a cassette with a cream label striped coral, mustard and teal, most of the tape wound onto one reel.</summary>
        private static void Cassette(VectorMesh m, Tones t)
        {
            Ink ink = Ink.Of(70, 54, 66);
            m.Glow(0f, 0f, 0.46f, 0.38f, t.Color.With(0.42f));
            m.Box(0f, -0.01f, 0.37f, 0.245f, 0.045f, new VectorMesh.Rise(t.Deep, Ink.Lerp(t.Deep, t.Color, 0.55f), -0.25f, 0.24f));
            m.BoxLine(0f, -0.01f, 0.37f, 0.245f, 0.045f, 0.022f, t.Light);
            // The label: a title, three stripes, and the window through it.
            m.Box(0f, 0.065f, 0.315f, 0.14f, 0.028f, _cream);
            m.Line(-0.265f, 0.168f, 0.04f, 0.168f, 0.02f, ink.With(0.8f));
            m.Line(0.09f, 0.168f, 0.2f, 0.168f, 0.014f, ink.With(0.4f));
            m.Box(0f, -0.018f, 0.315f, 0.01f, 0f, Ink.Of(255, 124, 104));
            m.Box(0f, -0.04f, 0.315f, 0.01f, 0f, Ink.Of(255, 196, 84));
            m.Box(0f, -0.062f, 0.315f, 0.01f, 0f, t.Color);
            m.Box(0f, 0.06f, 0.18f, 0.064f, 0.064f, _soot);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.105f;
                m.Dot(x, 0.06f, side < 0 ? 0.058f : 0.04f, Ink.Of(96, 60, 46));
                m.Ring(x, 0.06f, 0.026f, 0.011f, _white);
                for (int tooth = 0; tooth < 6; tooth++)
                {
                    Point from = Point.Polar(tooth * TAU / 6f, 0.011f);
                    Point to = Point.Polar(tooth * TAU / 6f, 0.02f);
                    m.Line(x + from.X, 0.06f + from.Y, x + to.X, 0.06f + to.Y, 0.006f, _white.With(0.85f));
                }
            }

            m.Line(-0.155f, 0.095f, -0.125f, 0.112f, 0.01f, _white.With(0.55f));
            // The bottom, with the holes the heads go through.
            m.Quad(new Point(-0.235f, -0.255f), new Point(0.235f, -0.255f), new Point(0.19f, -0.15f), new Point(-0.19f, -0.15f),
                Ink.Lerp(t.Deep, t.Color, 0.3f));
            Path lip = m.NewPath();
            lip.Add(-0.235f, -0.255f);
            lip.Add(-0.19f, -0.15f);
            lip.Add(0.19f, -0.15f);
            lip.Add(0.235f, -0.255f);
            m.Stroke(lip, false, 0.012f, t.Light.With(0.6f));
            for (int side = -1; side <= 1; side += 2)
            {
                m.Dot(side * 0.13f, -0.205f, 0.018f, _soot);
                m.Box(side * 0.055f, -0.21f, 0.014f, 0.012f, 0.004f, _soot);
                m.Dot(side * 0.335f, 0.205f, 0.013f, _silver.With(0.85f));
                m.Dot(side * 0.335f, -0.225f, 0.013f, _silver.With(0.85f));
            }

            m.Sparkle(0.33f, 0.31f, 0.045f, 0.045f, _white);
        }

        /// <summary>应援棒: a pink and a cyan penlight crossed on black grips, their light running together.</summary>
        private static void Penlights(VectorMesh m, Tones t)
        {
            m.Glow(0f, 0.08f, 0.46f, 0.42f, t.Color.With(0.4f));
            Penlight(m, 0.46f, _cyan);
            Penlight(m, -0.46f, t.Color);
            m.Place(0f, 0f);
            m.Sparkle(-0.33f, 0.3f, 0.04f, 0.04f, _white);
            m.Sparkle(0.34f, 0.22f, 0.03f, 0.03f, _gold);
            m.Diamond(0.02f, 0.38f, 0.024f, _gold, default);
            m.Diamond(-0.37f, -0.04f, 0.018f, _cyan, default);
            m.Diamond(0.36f, -0.12f, 0.018f, t.Light, default);
            m.Dot(-0.2f, 0.4f, 0.012f, t.Light.With(0.8f));
            m.Dot(0.22f, 0.4f, 0.01f, _cyan.With(0.8f));
        }

        /// <summary>One penlight, turned <paramref name="angle"/> from upright about the crossing.</summary>
        private static void Penlight(VectorMesh m, float angle, Ink color)
        {
            Ink lit = Ink.Lerp(color, _white, 0.6f);
            m.Place(0f, -0.06f, angle);
            m.Glow(0f, 0.17f, 0.15f, 0.31f, color.With(0.55f));
            m.Box(0f, 0.16f, 0.05f, 0.2f, 0.05f, new VectorMesh.Rise(color, lit, -0.04f, 0.36f));
            m.Line(0f, 0.0f, 0f, 0.32f, 0.022f, _white.With(0.92f));
            m.Line(-0.03f, 0.03f, -0.03f, 0.29f, 0.007f, _white.With(0.5f));
            m.Box(0f, -0.13f, 0.055f, 0.1f, 0.025f, new VectorMesh.Across(Ink.Lerp(_graphite, _silver, 0.25f), _soot, -0.05f, 0.05f));
            for (int i = 0; i < 3; i++)
            {
                float y = -0.19f + i * 0.03f;
                m.Line(-0.04f, y, 0.04f, y, 0.008f, _silver.With(0.3f));
            }

            m.Box(0f, -0.04f, 0.06f, 0.016f, 0.008f, new VectorMesh.Across(_white, Ink.Lerp(_silver, _graphite, 0.4f), -0.06f, 0.06f));
            m.Dot(0f, -0.1f, 0.013f, color);
            m.Place(0f, 0f);
        }

        /// <summary>小鼓: a red snare drum with chrome hoops and a white head, two wooden sticks crossed over it.</summary>
        private static void SnareDrum(VectorMesh m, Tones t)
        {
            const float RX = 0.3f;
            const float RY = 0.085f;
            const float TOP = 0f;
            const float BOTTOM = -0.24f;
            Ink chrome = Ink.Of(214, 222, 238);
            m.Glow(0f, -0.02f, 0.46f, 0.4f, t.Color.With(0.42f));
            Path shell = m.NewPath();
            shell.Arc(0f, BOTTOM, RX, RY, PI, TAU, 28);
            shell.Arc(0f, TOP, RX, RY, 0f, -PI, 28);
            shell.Subdivide(0.04f, true);
            m.Fill(shell, new Point(-0.1f, (TOP + BOTTOM) * 0.5f), new Barrel(Ink.Lerp(t.Color, _white, 0.15f), Ink.Of(128, 28, 42), -0.1f, 0.4f));
            // Lugs and rods round the front.
            for (int i = 0; i < 5; i++)
            {
                float angle = PI + 0.42f + i * (PI - 0.84f) / 4f;
                float x = RX * (float)Math.Cos(angle);
                float dip = RY * (float)Math.Sin(angle);
                float shade = 1f - Math.Abs(x) / RX * 0.5f;
                m.Line(x, TOP + dip - 0.01f, x, BOTTOM + dip + 0.01f, 0.012f, chrome.With(0.8f * shade));
                m.Box(x, (TOP + BOTTOM) * 0.5f + dip, 0.018f, 0.032f, 0.01f, Ink.Lerp(chrome, _white, 0.4f).Fade(shade));
            }

            m.Stroke(Oval(m, 0f, BOTTOM, RX, RY, PI, TAU), false, 0.028f, chrome);
            m.Ellipse(0f, TOP, RX, RY, 0f, Ink.Lerp(_cream, _silver, 0.2f));
            m.Ellipse(0.03f, TOP + 0.008f, RX * 0.55f, RY * 0.48f, 0f, _white.With(0.6f));
            Path rim = m.NewPath();
            rim.Arc(0f, TOP, RX, RY, 0f, TAU, 40, false);
            m.Stroke(rim, true, 0.03f, chrome);
            m.Stroke(Oval(m, 0f, TOP, RX, RY, PI * 1.12f, PI * 1.5f), false, 0.012f, _white.With(0.85f));
            // The sticks, crossed, their tips on the head.
            Stick(m, new Point(-0.3f, 0.34f), new Point(0.18f, 0.01f));
            Stick(m, new Point(0.3f, 0.34f), new Point(-0.18f, 0.01f));
            m.Sparkle(-0.3f, 0.12f, 0.035f, 0.035f, _white);
            m.Sparkle(0.31f, 0.15f, 0.026f, 0.026f, _gold);
            m.Diamond(0f, 0.36f, 0.02f, t.Light.Fade(0.8f), default);
        }

        /// <summary>A drumstick of pale wood, taped black at the butt.</summary>
        private static void Stick(VectorMesh m, Point butt, Point tip)
        {
            Ink wood = Ink.Of(236, 196, 140);
            m.Line(butt.X, butt.Y, tip.X, tip.Y, 0.03f, Ink.Lerp(wood, _goldDeep, 0.3f), Ink.Lerp(wood, _white, 0.35f));
            Point grip = Point.Lerp(butt, tip, 0.24f);
            m.Line(butt.X, butt.Y, grip.X, grip.Y, 0.034f, Ink.Lerp(_soot, _graphite, 0.5f));
            Point along = tip - butt;
            m.Ellipse(tip.X, tip.Y, 0.03f, 0.022f, (float)Math.Atan2(along.Y, along.X), _cream);
        }

        // ---------------------------------------------------------------- 10000 coins

        /// <summary>
        /// 星冠: a gold crown on royal purple, crimson velvet inside, a star on its tallest point, pearls on
        /// the others, and a sapphire, rubies and emeralds in its band; light all round it.
        /// </summary>
        private static void StarCrown(VectorMesh m, Tones t)
        {
            Ink light = Ink.Of(255, 238, 170);
            Ink shadow = Ink.Of(116, 62, 26);
            Ink pearl = Ink.Of(255, 246, 232);
            Backdrop(m, Ink.Of(22, 16, 54), Ink.Of(78, 42, 116));
            var heart = new Point(0f, 0.04f);
            for (int i = 0; i < 20; i++)
            {
                float angle = i * TAU / 20f + 0.08f;
                bool tall = i % 2 == 0;
                Ink ray = tall ? _gold.With(0.45f) : _rose.With(0.3f);
                m.Beam(heart, heart + Point.Polar(angle, tall ? 0.5f : 0.38f), 0.02f, tall ? 0.13f : 0.08f, ray, ray.Clear());
            }

            m.Glow(0f, 0.02f, 0.44f, 0.4f, _gold.With(0.45f));
            // Velvet inside, between the points.
            Path cap = m.NewPath();
            cap.Arc(0f, 0f, 0.25f, 0.17f, 0f, TAU, 36, false);
            m.Fill(cap, default, new VectorMesh.Rise(Ink.Of(116, 24, 58), Ink.Of(212, 70, 110), -0.1f, 0.17f));
            // The points, lit on their left faces. Their feet stay inside the band's ends; the outer two
            // lean out a little toward their tips.
            for (int i = 0; i < 5; i++)
            {
                int step = i - 2;
                float x = step * (Math.Abs(step) == 2 ? 0.1225f : 0.125f);
                float lean = step * (Math.Abs(step) == 2 ? 0.0125f : 0.005f);
                float top = i == 2 ? 0.29f : i % 2 == 1 ? 0.2f : 0.12f;
                float half = i == 2 ? 0.085f : Math.Abs(step) == 1 ? 0.068f : 0.06f;
                var tip = new Point(x + lean, top);
                m.Triangle(new Point(x - half, -0.1f), new Point(x, -0.1f), tip, Ink.Lerp(_gold, light, 0.55f));
                m.Triangle(new Point(x, -0.1f), new Point(x + half, -0.1f), tip, Ink.Lerp(_goldDeep, _gold, 0.3f));
                if (i == 2) continue;
                m.Dot(tip.X, top + 0.012f, 0.03f, pearl);
                m.Dot(tip.X - 0.009f, top + 0.021f, 0.01f, _white);
            }

            m.Glow(0f, 0.31f, 0.15f, 0.15f, _white.With(0.6f));
            m.Sparkle(0f, 0.31f, 0.075f, 0.095f, _white);
            // The band, curved round the head, with pearls along its top.
            var topLeft = new Point(-0.31f, -0.06f);
            var topRight = new Point(0.31f, -0.06f);
            var lift0 = new Point(-0.15f, -0.105f);
            var lift1 = new Point(0.15f, -0.105f);
            Path band = m.NewPath();
            band.Add(topLeft);
            band.Curve(lift0, lift1, topRight, 16);
            band.Add(0.31f, -0.2f);
            band.Curve(new Point(0.15f, -0.25f), new Point(-0.15f, -0.25f), new Point(-0.31f, -0.2f), 16);
            m.Fill(band, new Point(0f, -0.15f), new VectorMesh.Rise(shadow, Ink.Lerp(_gold, light, 0.25f), -0.24f, -0.07f));
            Path edge = m.NewPath();
            edge.Add(topLeft);
            edge.Curve(lift0, lift1, topRight, 16);
            m.Stroke(edge, false, 0.016f, light);
            edge = m.NewPath();
            edge.Add(0.31f, -0.2f);
            edge.Curve(new Point(0.15f, -0.25f), new Point(-0.15f, -0.25f), new Point(-0.31f, -0.2f), 16);
            m.Stroke(edge, false, 0.016f, Ink.Lerp(_gold, light, 0.4f).Fade(0.85f));
            for (int i = 1; i < 12; i++)
            {
                Point bead = Bezier(topLeft, lift0, lift1, topRight, i / 12f);
                m.Dot(bead.X, bead.Y - 0.022f, 0.009f, pearl.With(0.9f));
            }

            m.Kite(0f, -0.162f, 0.052f, 0.062f, 0.062f, Ink.Of(56, 112, 236));
            m.Kite(0f, -0.162f, 0.052f, 0.062f, 0f, Ink.Of(140, 196, 255));
            m.Kite(-0.012f, -0.146f, 0.016f, 0.02f, 0.02f, _white);
            for (int side = -1; side <= 1; side += 2)
            {
                m.Ellipse(side * 0.17f, -0.155f, 0.036f, 0.03f, 0f, Ink.Of(232, 44, 86));
                m.Dot(side * 0.17f - 0.012f, -0.144f, 0.009f, _white);
                m.Dot(side * 0.265f, -0.148f, 0.018f, Ink.Of(48, 200, 140));
                m.Dot(side * 0.265f - 0.006f, -0.142f, 0.006f, _white.With(0.9f));
            }
        }

        private static void StarCrownMotion(VectorMesh m, Tones t, float time)
        {
            // The star on top breathes; sparks catch the points and the gems in turn.
            float breath = 0.5f + 0.5f * (float)Math.Sin(time * 2.1f);
            float reach = 0.17f + 0.05f * breath;
            m.Glow(0f, 0.31f, reach, reach, _white.With(0.2f + 0.2f * breath));
            for (int i = 0; i < _crownSparks.Length; i++)
            {
                float flash = Spark(VectorMesh.Cycle(time + i * 0.47f, 2.8f));
                if (flash <= 0f) continue;
                Point at = _crownSparks[i];
                m.Glow(at.X, at.Y, 0.09f * flash, 0.09f * flash, t.Light.With(0.5f * flash));
                m.Sparkle(at.X, at.Y, 0.07f * flash, 0.07f * flash, _white.With(flash));
            }
        }

        /// <summary>
        /// 水晶音符: two beamed notes cut from crystal that throws pink, violet and cyan from its facets,
        /// on a night sky; light goes in at one end and out of the other as a rainbow.
        /// </summary>
        private static void CrystalNote(VectorMesh m, Tones t)
        {
            Ink deep = Ink.Of(34, 28, 86);
            Backdrop(m, Ink.Of(14, 20, 58), Ink.Of(58, 40, 106));
            m.Glow(-0.12f, -0.14f, 0.34f, 0.3f, Ink.Prism(0.5f, 0.4f));
            m.Glow(0.16f, 0.22f, 0.32f, 0.28f, Ink.Prism(0f, 0.32f));
            m.Line(-0.5f, 0.4f, -0.1f, 0.245f, 0.014f, _white.With(0f), _white.With(0.85f));
            var exit = new Point(0.28f, 0.27f);
            for (int i = 0; i < _five.Length; i++)
            {
                float angle = -0.02f - i * 0.12f;
                m.Beam(exit, exit + Point.Polar(angle, 0.3f), 0.012f, 0.06f, _five[i].With(0.85f), _five[i].With(0f));
            }

            // The stems, cut in two faces.
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.075f : 0.265f;
                float bottom = i == 0 ? -0.18f : -0.1f;
                float top = i == 0 ? 0.22f : 0.3f;
                m.Quad(new Point(x - 0.017f, bottom), new Point(x, bottom), new Point(x, top), new Point(x - 0.017f, top),
                    Ink.Lerp(Ink.Prism(0.5f), _white, 0.5f));
                m.Quad(new Point(x, bottom), new Point(x + 0.017f, bottom), new Point(x + 0.017f, top), new Point(x, top),
                    Ink.Lerp(Ink.Prism(0.25f), deep, 0.3f));
            }

            // The beam: a lit top face over a front that turns from cyan to pink, a bevel along the bottom.
            var tl = new Point(-0.092f, 0.25f);
            var tr = new Point(0.282f, 0.33f);
            var down = new Point(0f, -0.085f);
            var split = new Point(0f, -0.03f);
            m.Quad(tl, tr, tr + split, tl + split, Ink.Lerp(Ink.Prism(0.1f), _white, 0.6f));
            Path front = m.NewPath();
            front.Add(tl + split);
            front.Add(tr + split);
            front.Add(tr + down);
            front.Add(tl + down);
            m.Fill(front, Point.Lerp(tl, tr, 0.5f) + new Point(0f, -0.057f),
                new VectorMesh.Across(Ink.Lerp(Ink.Prism(0.5f), _white, 0.15f), Ink.Lerp(Ink.Prism(0f), _white, 0.1f), tl.X, tr.X));
            m.Quad(tl + down + new Point(0f, 0.018f), tr + down + new Point(0f, 0.018f), tr + down, tl + down, Ink.Lerp(Ink.Prism(0.25f), deep, 0.45f));
            m.Triangle(tl + split, Point.Lerp(tl, tr, 0.35f) + split, tl + down, _white.With(0.3f));
            Path outline = m.NewPath();
            outline.Add(tl);
            outline.Add(tr);
            outline.Add(tr + down);
            outline.Add(tl + down);
            m.Stroke(outline, true, 0.01f, _white.With(0.8f));
            Cut(m, -0.165f, -0.2f, 0.105f, 0.076f, 0.38f, 0.45f, deep);
            Cut(m, 0.175f, -0.12f, 0.105f, 0.076f, 0.38f, 0.05f, deep);
            m.Sparkle(-0.33f, 0.05f, 0.03f, 0.03f, Ink.Prism(0.5f));
            m.Diamond(0.04f, -0.34f, 0.022f, Ink.Prism(0f, 0.8f), default);
        }

        /// <summary>
        /// A note's head cut like a gem: facets going round the prism from <paramref name="hue"/>, lit by
        /// which way they face, a table on top, a bright edge.
        /// </summary>
        private static void Cut(VectorMesh m, float x, float y, float radiusX, float radiusY, float tilt, float hue, Ink deep)
        {
            const int FACETS = 10;
            float cos = (float)Math.Cos(tilt);
            float sin = (float)Math.Sin(tilt);
            var middle = new Point(x, y);
            for (int i = 0; i < FACETS; i++)
            {
                Point a = Rim(middle, radiusX, radiusY, cos, sin, i * TAU / FACETS);
                Point b = Rim(middle, radiusX, radiusY, cos, sin, (i + 1) * TAU / FACETS);
                float facing = (float)Math.Cos((i + 0.5f) * TAU / FACETS + tilt - PI * 0.75f);
                Ink color = Ink.Prism(hue + i * 0.1f);
                Ink ink = facing > 0f ? Ink.Lerp(color, _white, facing * 0.7f) : Ink.Lerp(color, deep, -facing * 0.6f);
                m.Triangle(middle, a, b, ink);
            }

            Path table = m.NewPath();
            Point inner = middle + new Point(-0.012f, 0.01f);
            for (int i = 0; i < FACETS; i++) table.Add(Rim(inner, radiusX * 0.5f, radiusY * 0.48f, cos, sin, i * TAU / FACETS));
            m.Fill(table, inner, Ink.Lerp(Ink.Prism(hue + 0.25f), _white, 0.6f).With(0.9f));
            Path edge = m.NewPath();
            for (int i = 0; i < FACETS; i++) edge.Add(Rim(middle, radiusX, radiusY, cos, sin, i * TAU / FACETS));
            m.Stroke(edge, true, 0.01f, _white.With(0.85f));
        }

        private static void CrystalNoteMotion(VectorMesh m, Tones t, float time)
        {
            // A light runs up one stem, along the beam and down the other, then rests.
            Path edge = m.NewPath();
            edge.Add(-0.092f, -0.17f);
            edge.Add(-0.092f, 0.25f);
            edge.Add(0.282f, 0.33f);
            edge.Add(0.282f, -0.09f);
            float at = VectorMesh.Cycle(time, 3.6f) * 1.5f;
            m.Stroke(edge, false, 0.024f, new VectorMesh.Comet(_white, t.Light, at, 0.32f, false));
            for (int i = 0; i < 3; i++)
            {
                float flash = Spark(VectorMesh.Cycle(time + 1.2f + i * 1.1f, 3.6f));
                if (flash <= 0f) continue;
                Point spot = i == 0 ? new Point(-0.2f, -0.17f) : i == 1 ? new Point(0.06f, 0.29f) : new Point(0.14f, -0.09f);
                m.Sparkle(spot.X, spot.Y, 0.06f * flash, 0.06f * flash, _white.With(flash));
            }
        }

        /// <summary>
        /// 银河唱片: a black record whose grooves are a galaxy's arms, gold at the core through pink and
        /// violet to cyan at the edge, turning under a silver tonearm; the label is a sunset.
        /// </summary>
        private static void GalaxyRecord(VectorMesh m, Tones t)
        {
            Ink vinyl = Ink.Lerp(_night, t.Color, 0.1f);
            Backdrop(m, Ink.Of(16, 14, 44), Ink.Of(40, 26, 82));
            m.Glow(0f, 0f, 0.5f, 0.5f, t.Color.With(0.45f));
            m.Dot(0f, 0f, 0.43f, vinyl);
            for (int i = 0; i < 9; i++) m.Ring(0f, 0f, 0.17f + i * 0.029f, 0.004f, _white.With(0.07f));
            Path edge = m.NewPath();
            edge.Arc(0f, 0f, 0.424f, 0.424f, 0f, TAU, 64, false);
            m.Stroke(edge, true, 0.014f, new VectorMesh.Spectrum(1.2f, 0f, 0.35f, 0.6f));
            m.Glow(-0.12f, 0.16f, 0.24f, 0.2f, Ink.Of(255, 90, 180, 0.22f));
            m.Glow(0.16f, -0.14f, 0.24f, 0.2f, Ink.Of(80, 200, 255, 0.2f));
            m.Glow(0f, 0f, 0.26f, 0.26f, Ink.Of(255, 200, 140, 0.35f));
            Path label = m.NewPath();
            label.Arc(0f, 0f, 0.125f, 0.125f, 0f, TAU, 40, false);
            m.Fill(label, default, new VectorMesh.Rise(Ink.Of(236, 84, 128), Ink.Of(255, 196, 104), -0.12f, 0.12f));
            m.Ring(0f, 0f, 0.1f, 0.006f, _white.With(0.5f));
            m.ArcLine(0f, 0f, 0.074f, PI * 0.2f, PI * 0.8f, 0.012f, _white.With(0.8f));
            m.ArcLine(0f, 0f, 0.074f, PI * 1.3f, PI * 1.7f, 0.01f, _white.With(0.45f));
            m.Dot(0f, 0f, 0.016f, vinyl);
        }

        private static void GalaxyRecordMotion(VectorMesh m, Tones t, float time)
        {
            // Two arms of stars from the label out, turning with the record.
            float turn = -time * 0.3f;
            for (int arm = 0; arm < 2; arm++)
            {
                for (int k = 0; k < 22; k++)
                {
                    float u = k / 21f;
                    Point along = Point.Polar(turn + arm * PI + u * 3.3f, 0.15f + 0.26f * u);
                    m.Glow(along.X, along.Y, 0.06f, 0.06f, Arm(u).With(0.24f * (1f - u * 0.5f)));
                }

                for (int k = 0; k < 44; k++)
                {
                    float u = k / 43f;
                    float scatter = ((k * 37 + arm * 11) % 7 - 3) * 0.01f;
                    Point at = Point.Polar(turn + arm * PI + u * 3.3f + scatter, 0.15f + 0.26f * u + scatter * 0.7f);
                    m.Dot(at.X, at.Y, (k % 4 == 0 ? 0.011f : 0.007f) - 0.003f * u, Ink.Lerp(_white, Arm(u), 0.35f + 0.4f * u).With(0.95f - 0.4f * u));
                }
            }

            for (int i = 0; i < 6; i++)
            {
                Point at = Point.Polar(turn + i * 1.05f + 0.5f, 0.2f + (i % 3) * 0.07f);
                float flash = 0.4f + 0.6f * Spark(VectorMesh.Cycle(time + i * 0.6f, 3.2f));
                m.Sparkle(at.X, at.Y, 0.022f * flash + 0.008f, 0.022f * flash + 0.008f, _white.With(flash));
            }

            // The sheen stays where the light is while the record turns under it.
            for (int side = 0; side < 2; side++)
            {
                Point to = Point.Polar(2.3f + side * PI, 0.42f);
                m.Beam(new Point(0f, 0f), to, 0.02f, 0.22f, _white.With(0.02f), _white.With(0.16f));
            }

            // The tonearm, over it all.
            var pivot = new Point(0.33f, 0.28f);
            var head = new Point(0.13f, -0.19f);
            m.Line(0.35f, 0.3f, 0.39f, 0.345f, 0.05f, _graphite);
            m.Dot(pivot.X, pivot.Y, 0.055f, Ink.Lerp(_soot, _graphite, 0.6f));
            m.Ring(pivot.X, pivot.Y, 0.055f, 0.012f, _silver);
            m.Line(pivot.X, pivot.Y, 0.17f, -0.12f, 0.022f, Ink.Lerp(_silver, _white, 0.4f));
            m.Place(head.X, head.Y, -0.5f);
            m.Box(0f, 0f, 0.035f, 0.05f, 0.01f, _silver);
            m.Box(0f, -0.04f, 0.022f, 0.012f, 0.004f, t.Color);
            m.Place(0f, 0f);
            m.Dot(pivot.X, pivot.Y, 0.018f, _white);
        }

        /// <summary>The galaxy's color <paramref name="u"/> of the way out along an arm: gold, pink, violet, cyan.</summary>
        private static Ink Arm(float u)
        {
            if (u < 0.35f) return Ink.Lerp(Ink.Of(255, 214, 150), Ink.Of(255, 112, 190), u / 0.35f);
            if (u < 0.7f) return Ink.Lerp(Ink.Of(255, 112, 190), Ink.Of(168, 124, 255), (u - 0.35f) / 0.35f);
            return Ink.Lerp(Ink.Of(168, 124, 255), Ink.Of(96, 214, 255), (u - 0.7f) / 0.3f);
        }

        /// <summary>
        /// 日冕: the sun behind the moon in an indigo sky, its corona pearl and gold out all round, rose
        /// prominences on the rim, a diamond ring on the edge.
        /// </summary>
        private static void Corona(VectorMesh m, Tones t)
        {
            Backdrop(m, Ink.Of(12, 12, 40), Ink.Of(36, 24, 76));
            m.Glow(0f, 0f, 0.5f, 0.5f, Ink.Of(140, 170, 255, 0.25f));
            m.Glow(0f, 0f, 0.42f, 0.42f, t.Color.With(0.45f));
            m.Glow(0f, 0f, 0.32f, 0.32f, Ink.Of(255, 214, 130, 0.6f));
            for (int i = 0; i < _sky.Length; i++) m.Dot(_sky[i].X, _sky[i].Y, i % 3 == 0 ? 0.01f : 0.007f, _white.With(0.7f));
            m.Ring(0f, 0f, 0.215f, 0.035f, Ink.Of(255, 236, 196, 0.45f));
            m.Dot(0f, 0f, 0.19f, Ink.Of(8, 8, 22));
            m.Dot(-0.05f, 0.05f, 0.12f, Ink.Of(70, 90, 160, 0.12f));
            m.Ring(0f, 0f, 0.192f, 0.016f, Ink.Of(255, 246, 228));
        }

        private static void CoronaMotion(VectorMesh m, Tones t, float time)
        {
            // Streamers, longest across the equator, each breathing on its own; pearl and gold in turn.
            Ink pearl = Ink.Of(240, 236, 255);
            Ink gold = Ink.Of(255, 214, 130);
            for (int i = 0; i < 32; i++)
            {
                float angle = i * TAU / 32f + (i * 7 % 5) * 0.03f;
                float equator = (float)Math.Cos(angle);
                float length = 0.09f + 0.2f * equator * equator + (i * 13 % 4) * 0.022f;
                length *= 1f + 0.14f * (float)Math.Sin(time * 1.1f + i * 1.7f);
                Ink streamer = i % 3 == 0 ? gold : pearl;
                m.Beam(Point.Polar(angle, 0.205f), Point.Polar(angle, 0.205f + length), 0.05f, 0.012f, streamer.With(0.55f), t.Color.With(0f));
            }

            // Loops of fire standing off the rim, flickering.
            Ink fire = Ink.Of(255, 84, 140);
            Prominence(m, 3.7f, 0.035f, fire.With(0.75f + 0.25f * (float)Math.Sin(time * 2.3f)));
            Prominence(m, 4.15f, 0.022f, fire.With(0.8f));
            Prominence(m, 0.35f + PI, 0.028f, fire.With(0.7f + 0.3f * (float)Math.Sin(time * 1.9f + 1f)));
            Prominence(m, 2.2f, 0.02f, fire.With(0.7f));
            // The diamond ring flares and settles.
            Point ring = Point.Polar(0.85f, 0.2f);
            float flare = 0.78f + 0.22f * (float)Math.Sin(time * 1.6f);
            m.Glow(ring.X, ring.Y, 0.17f * flare, 0.17f * flare, Ink.Of(200, 236, 255, 0.55f));
            m.Sparkle(ring.X, ring.Y, 0.14f * flare, 0.14f * flare, _white);
            m.Dot(ring.X, ring.Y, 0.026f, _white);
        }

        /// <summary>A loop of fire standing off the moon's rim at <paramref name="angle"/>.</summary>
        private static void Prominence(VectorMesh m, float angle, float size, Ink ink)
        {
            Point foot = Point.Polar(angle, 0.2f);
            Path loop = m.NewPath();
            loop.Arc(foot.X, foot.Y, size, size * 1.25f, -PI * 0.5f, PI * 0.5f, 12, true, angle);
            m.Stroke(loop, false, size * 0.5f, ink);
        }

        /// <summary>
        /// 星鲸: a whale swimming between an indigo night and a teal sea, deep blue on its back and pale
        /// underneath, with a gold constellation on its back.
        /// </summary>
        private static void StarWhale(VectorMesh m, Tones t)
        {
            Ink star = Ink.Of(255, 222, 130);
            Backdrop(m, Ink.Of(14, 58, 84), Ink.Of(24, 18, 60));
            m.Glow(0f, 0.02f, 0.48f, 0.42f, t.Color.With(0.4f));
            for (int i = 0; i < _sky.Length; i++) m.Dot(_sky[i].X, _sky[i].Y, i % 3 == 0 ? 0.011f : 0.007f, Ink.Lerp(star, _white, 0.5f).With(0.65f));
            Swell(m, -0.3f, 0.02f, t.Light.With(0.6f));
            Swell(m, -0.37f, 0.015f, Ink.Of(176, 160, 255, 0.4f));
            var shade = new VectorMesh.Rise(Ink.Of(184, 236, 240), Ink.Of(40, 82, 164), -0.15f, 0.1f);
            // The underside from the fin forward to the chin; the grooves are drawn along it.
            var belly = new Point(-0.08f, -0.165f);
            var throat0 = new Point(-0.25f, -0.17f);
            var throat1 = new Point(-0.37f, -0.12f);
            var chin = new Point(-0.408f, -0.035f);
            // The flukes start where the body narrows into its tail stock, so the two meet along one line.
            Path tail = m.NewPath();
            tail.Add(0.3f, 0.08f);
            tail.Add(0.335f, 0.115f);
            tail.Curve(new Point(0.3f, 0.17f), new Point(0.27f, 0.22f), new Point(0.25f, 0.26f), 6);
            tail.Curve(new Point(0.31f, 0.245f), new Point(0.35f, 0.2f), new Point(0.37f, 0.16f), 6);
            tail.Curve(new Point(0.4f, 0.19f), new Point(0.42f, 0.21f), new Point(0.45f, 0.21f), 6);
            tail.Curve(new Point(0.44f, 0.16f), new Point(0.41f, 0.1f), new Point(0.36f, 0.075f), 6);
            m.Fill(tail, new Point(0.36f, 0.12f), shade);
            Path body = m.NewPath();
            body.Add(chin.X - 0.002f, chin.Y + 0.005f);
            body.Curve(new Point(-0.4f, 0.06f), new Point(-0.22f, 0.15f), new Point(-0.02f, 0.13f), 14);
            body.Curve(new Point(0.12f, 0.12f), new Point(0.25f, 0.075f), new Point(0.335f, 0.115f), 12);
            body.Add(0.36f, 0.075f);
            body.Curve(new Point(0.27f, 0.015f), new Point(0.1f, -0.165f), belly, 14);
            body.Curve(throat0, throat1, chin, 12);
            m.Fill(body, new Point(-0.04f, -0.01f), shade);
            // A light along its back, the grooves under its jaw, a fin and an eye.
            Path back = m.NewPath();
            back.Add(-0.38f, 0.04f);
            back.Curve(new Point(-0.3f, 0.12f), new Point(-0.18f, 0.145f), new Point(-0.02f, 0.125f), 12);
            m.Stroke(back, false, 0.014f, new VectorMesh.Ramp(t.Light.With(0f), t.Light.With(0.7f)));
            for (int i = 0; i < 4; i++)
            {
                // Each groove follows the underside a little further in, the inner ones shorter toward the chin.
                Path groove = m.NewPath();
                float inset = 0.02f + i * 0.018f;
                float from = 0.1f + i * 0.03f;
                float to = 0.84f - i * 0.07f;
                for (int step = 0; step <= 12; step++)
                {
                    float u = from + (to - from) * step / 12f;
                    Point along = Unit(Bezier(belly, throat0, throat1, chin, u + 0.01f) - Bezier(belly, throat0, throat1, chin, u - 0.01f));
                    groove.Add(Bezier(belly, throat0, throat1, chin, u) + new Point(along.Y, -along.X) * inset);
                }

                m.Stroke(groove, false, 0.008f, Ink.Of(46, 120, 156, 0.5f));
            }

            Path fin = m.NewPath();
            fin.Add(-0.14f, -0.12f);
            fin.Curve(new Point(-0.12f, -0.2f), new Point(-0.08f, -0.27f), new Point(-0.02f, -0.31f), 8);
            fin.Curve(new Point(-0.03f, -0.24f), new Point(-0.04f, -0.17f), new Point(-0.05f, -0.12f), 8);
            m.Fill(fin, new Point(-0.07f, -0.17f), new VectorMesh.Rise(Ink.Of(32, 64, 140), Ink.Of(64, 120, 196), -0.31f, -0.12f));
            m.Dot(-0.29f, -0.025f, 0.016f, _white);
            m.Dot(-0.286f, -0.027f, 0.008f, _night);
            for (int i = 0; i + 1 < _whaleStars.Length; i++)
            {
                Point a = _whaleStars[i == 4 ? 2 : i];
                Point b = _whaleStars[i + 1];
                m.Line(a.X, a.Y, b.X, b.Y, 0.006f, star.With(0.55f));
            }

            for (int i = 0; i < _whaleStars.Length; i++)
            {
                Point at = _whaleStars[i];
                m.Glow(at.X, at.Y, 0.03f, 0.03f, star.With(0.5f));
                m.Dot(at.X, at.Y, i % 2 == 0 ? 0.016f : 0.012f, Ink.Lerp(star, _white, 0.4f));
            }
        }

        private static void StarWhaleMotion(VectorMesh m, Tones t, float time)
        {
            // The constellation twinkles, and stars come up out of the spout.
            Ink star = Ink.Of(255, 222, 130);
            for (int i = 0; i < _whaleStars.Length; i++)
            {
                float flash = Spark(VectorMesh.Cycle(time + i * 0.43f, 2.6f));
                if (flash <= 0f) continue;
                Point at = _whaleStars[i];
                m.Sparkle(at.X, at.Y, 0.05f * flash, 0.05f * flash, _white.With(flash));
            }

            for (int i = 0; i < 5; i++)
            {
                float u = VectorMesh.Cycle(time * 0.45f + i * 0.2f, 1f);
                float x = -0.15f + (i - 2) * 0.05f * u;
                float y = 0.15f + u * 0.27f - u * u * 0.08f;
                float alpha = (float)Math.Sin(u * PI);
                float reach = 0.018f + 0.02f * (1f - u);
                m.Glow(x, y, reach * 2f, reach * 2f, (i % 2 == 0 ? star : t.Light).With(0.45f * alpha));
                m.Sparkle(x, y, reach, reach, _white.With(alpha));
            }
        }

        /// <summary>A wave across the whole disc at <paramref name="y"/>.</summary>
        private static void Swell(VectorMesh m, float y, float width, Ink ink)
        {
            Path path = m.NewPath();
            for (int i = 0; i <= 40; i++)
            {
                float x = -0.46f + i * 0.023f;
                path.Add(x, y + 0.018f * (float)Math.Sin(x * 18f));
            }

            m.Stroke(path, false, width, ink);
        }

        /// <summary>
        /// 凤羽: a phoenix's feather on a wine-to-indigo dusk, crimson at the quill through orange to gold
        /// at the tip, a peacock eye of gold, teal and indigo near its end.
        /// </summary>
        private static void PhoenixFeather(VectorMesh m, Tones t)
        {
            Ink pale = Ink.Of(255, 238, 196);
            Ink ember = Ink.Of(168, 28, 58);
            var s0 = new Point(-0.2f, -0.41f);
            var c0 = new Point(-0.12f, -0.1f);
            var c1 = new Point(0f, 0.18f);
            var s1 = new Point(0.15f, 0.37f);
            Backdrop(m, Ink.Of(58, 12, 36), Ink.Of(26, 18, 62));
            m.Glow(0.02f, 0.06f, 0.42f, 0.46f, t.Color.With(0.5f));
            m.Glow(0.12f, 0.27f, 0.22f, 0.22f, _gold.With(0.4f));
            // The vane on each side: solid underneath, its barbs over it swept toward the tip, and two
            // splits on the wider side where the barbs have come apart.
            const int BARBS = 34;
            var roots = new Point[BARBS];
            var ends = new Point[BARBS];
            var bends = new Point[BARBS];
            for (int side = -1; side <= 1; side += 2)
            {
                float width = side < 0 ? 0.25f : 0.2f;
                for (int k = 0; k < BARBS; k++)
                {
                    float u = 0.14f + 0.85f * k / (BARBS - 1);
                    Point at = Bezier(s0, c0, c1, s1, u);
                    Point tangent = Unit(Bezier(s0, c0, c1, s1, u + 0.01f) - Bezier(s0, c0, c1, s1, u - 0.01f));
                    Point normal = new Point(-tangent.Y, tangent.X) * side;
                    float profile = (float)Math.Pow(Math.Sin(VectorMesh.Clamp01((u - 0.08f) / 0.94f) * PI), 0.65d);
                    float length = width * profile + 0.015f;
                    Point direction = Unit(normal * 0.62f + tangent * 0.78f);
                    roots[k] = at;
                    ends[k] = at + direction * length;
                    bends[k] = at + direction * (length * 0.5f) + tangent * (length * 0.14f);
                }

                for (int k = 0; k + 1 < BARBS; k++)
                {
                    if (side < 0 && (k == 12 || k == 23)) continue;
                    float u = 0.14f + 0.85f * (k + 0.5f) / (BARBS - 1);
                    Ink under = Ink.Lerp(Plume(u, ember, t.Color, pale), t.Deep, 0.3f);
                    m.Quad(roots[k], roots[k + 1], Point.Lerp(roots[k + 1], ends[k + 1], 0.94f), Point.Lerp(roots[k], ends[k], 0.94f), under);
                }

                for (int k = 0; k < BARBS; k++)
                {
                    float u = 0.14f + 0.85f * k / (BARBS - 1);
                    Ink root = Ink.Lerp(Plume(u, ember, t.Color, pale), _white, 0.18f);
                    Path barb = m.NewPath();
                    barb.Add(roots[k]);
                    barb.Curve(bends[k], bends[k], ends[k], 5);
                    m.Stroke(barb, false, 0.014f, new VectorMesh.Ramp(root, root.Fade(0.35f)));
                }
            }

            // The eye near the tip.
            Point eye = Bezier(s0, c0, c1, s1, 0.73f);
            Point slope = Bezier(s0, c0, c1, s1, 0.75f) - Bezier(s0, c0, c1, s1, 0.71f);
            float angle = (float)Math.Atan2(slope.Y, slope.X);
            m.Ellipse(eye.X, eye.Y, 0.082f, 0.06f, angle, _gold);
            m.Ellipse(eye.X, eye.Y, 0.06f, 0.043f, angle, Ink.Of(36, 186, 176));
            m.Ellipse(eye.X, eye.Y, 0.036f, 0.026f, angle, Ink.Of(40, 34, 128));
            m.Dot(eye.X - 0.012f, eye.Y + 0.01f, 0.008f, _white);
            // The shaft over the barbs; bare at the quill.
            Path shaft = m.NewPath();
            shaft.Add(s0);
            shaft.Curve(c0, c1, s1, 28);
            m.Stroke(shaft, false, 0.018f, new VectorMesh.Ramp(Ink.Lerp(t.Light, _white, 0.3f), pale));
            Point quill = Bezier(s0, c0, c1, s1, 0.14f);
            m.Line(s0.X, s0.Y, quill.X, quill.Y, 0.028f, t.Light);
            m.Dot(0.2f, 0.42f, 0.012f, _gold);
            m.Dot(-0.02f, 0.38f, 0.009f, _gold.With(0.8f));
        }

        private static void PhoenixFeatherMotion(VectorMesh m, Tones t, float time)
        {
            // Embers drift up off the feather and go out; the tip's glow flickers.
            for (int i = 0; i < 8; i++)
            {
                float u = VectorMesh.Cycle(time * 0.3f + i * 0.125f, 1f);
                float x = -0.3f + i * 5 % 8 * 0.075f + (float)Math.Sin(u * 5f + i) * 0.03f;
                float y = -0.18f + i * 3 % 5 * 0.06f + u * 0.36f;
                float alpha = (float)Math.Sin(u * PI);
                Ink ink = Ink.Lerp(_gold, t.Color, u).With(alpha);
                m.Glow(x, y, 0.045f, 0.045f, ink.Fade(0.55f));
                m.Dot(x, y, 0.012f * (1f - 0.5f * u), Ink.Lerp(_white, ink, 0.4f).With(alpha));
            }

            float flicker = 0.5f + 0.25f * (float)Math.Sin(time * 3.1f) + 0.25f * (float)Math.Sin(time * 4.7f + 1f);
            m.Glow(0.15f, 0.37f, 0.13f, 0.13f, _gold.With(0.2f + 0.3f * flicker));
        }

        /// <summary>A feather's color <paramref name="u"/> of the way from its quill to its tip.</summary>
        private static Ink Plume(float u, Ink ember, Ink crimson, Ink pale)
        {
            Ink orange = Ink.Of(255, 138, 64);
            if (u < 0.42f) return Ink.Lerp(ember, crimson, (u - 0.14f) / 0.28f);
            if (u < 0.62f) return Ink.Lerp(crimson, orange, (u - 0.42f) / 0.2f);
            if (u < 0.82f) return Ink.Lerp(orange, _gold, (u - 0.62f) / 0.2f);
            return Ink.Lerp(_gold, pale, (u - 0.82f) / 0.18f);
        }

        // ---------------------------------------------------------------- parts

        /// <summary>A brief flash over the first quarter of a turn, nothing the rest of it.</summary>
        private static float Spark(float phase) => phase < 0.25f ? (float)Math.Sin(phase / 0.25f * PI) : 0f;

        /// <summary>A path along an ellipse about (<paramref name="x"/>, <paramref name="y"/>) from one angle to another.</summary>
        private static Path Oval(VectorMesh m, float x, float y, float radiusX, float radiusY, float from, float to)
        {
            Path path = m.NewPath();
            path.Arc(x, y, radiusX, radiusY, from, to, 36);
            return path;
        }

        /// <summary>The metronome's body, wide at the foot.</summary>
        private static Path Pyramid(VectorMesh m)
        {
            Path body = m.NewPath();
            body.Add(-0.23f, -0.29f);
            body.Add(0.23f, -0.29f);
            body.Add(0.085f, 0.27f);
            body.Add(-0.085f, 0.27f);
            return body;
        }

        /// <summary>True inside an upright capsule centered on x = 0.</summary>
        private static bool InCapsule(float x, float y, float centerY, float halfWidth, float halfHeight)
        {
            float reach = halfHeight - halfWidth;
            float nearest = Math.Max(centerY - reach, Math.Min(centerY + reach, y));
            return x * x + (y - nearest) * (y - nearest) <= halfWidth * halfWidth;
        }

        private static Point Rim(Point middle, float radiusX, float radiusY, float cos, float sin, float angle)
        {
            float u = (float)Math.Cos(angle) * radiusX;
            float v = (float)Math.Sin(angle) * radiusY;
            return middle + new Point(u * cos - v * sin, u * sin + v * cos);
        }

        private static Point Bezier(Point a, Point b, Point c, Point d, float u)
        {
            float s = 1f - u;
            return a * (s * s * s) + b * (3f * s * s * u) + c * (3f * s * u * u) + d * (u * u * u);
        }

        private static Point Unit(Point point)
        {
            float length = point.Length;
            return length > 1e-6f ? point * (1f / length) : new Point(0f, 1f);
        }

        /// <summary>Round like a drum's shell: lit down the line at <c>x</c>, darker toward both sides.</summary>
        private readonly struct Barrel : VectorMesh.IShade
        {
            private readonly Ink _lit;
            private readonly Ink _dark;
            private readonly float _x;
            private readonly float _reach;

            internal Barrel(Ink lit, Ink dark, float x, float reach)
            {
                _lit = lit;
                _dark = dark;
                _x = x;
                _reach = reach;
            }

            public Ink At(Point point, float along) => Ink.Lerp(_lit, _dark, VectorMesh.Clamp01(Math.Abs(point.X - _x) / _reach));
        }
    }
}
