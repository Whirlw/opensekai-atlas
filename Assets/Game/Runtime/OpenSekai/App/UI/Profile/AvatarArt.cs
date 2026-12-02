using System;
using Ink = OpenSekai.App.UI.VectorMesh.Ink;
using Path = OpenSekai.App.UI.VectorMesh.Path;
using Point = OpenSekai.App.UI.VectorMesh.Point;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The emblems of the avatars that the achievements give, each drawn from what its name says. How
    /// many colors one has goes with how hard it is to get. Those of a 高阶 medal or lower are flat, in
    /// the avatar's color and its lighter tone, with white kept for the one part that is lit. With a 星阶
    /// medal the things in them take the colors they really have (paper, metal, a yellow moon) next to
    /// the avatar's; with a 虹阶 or special medal they are in full color, most on a sky of their own
    /// (<see cref="Backdrop"/>). The three a special medal gives also move, in a second layer over the still
    /// one (<see cref="DrawMotion"/>). The ones only the 商店 sells are in <c>AvatarArt.Shop.cs</c>.
    ///
    /// Pure math with no Unity types. Units: the avatar's disc is 1 across, the origin its center, y up.
    /// </summary>
    internal static partial class AvatarArt
    {
        private const float PI = (float)Math.PI;
        private const float TAU = VectorMesh.TAU;

        private static readonly Ink _white = Ink.White(1f);
        private static readonly Ink _gold = Ink.Of(255, 198, 96);
        private static readonly Ink _goldDeep = Ink.Of(164, 102, 40);
        private static readonly Ink _night = Ink.Of(14, 12, 28);

        // What the things in the richer avatars are made of, in their own colors rather than the avatar's.
        private static readonly Ink _graphite = Ink.Of(58, 64, 82);
        private static readonly Ink _soot = Ink.Of(24, 26, 38);
        private static readonly Ink _silver = Ink.Of(206, 214, 230);
        private static readonly Ink _cream = Ink.Of(250, 240, 218);
        private static readonly Ink _rose = Ink.Of(255, 140, 172);
        private static readonly Ink _cyan = Ink.Of(110, 214, 255);

        /// <summary>The five difficulties of 白昼折光, red to violet.</summary>
        private static readonly Ink[] _five =
        {
            Ink.Of(255, 116, 124), Ink.Of(255, 208, 92), Ink.Of(120, 226, 146), Ink.Of(104, 190, 255), Ink.Of(198, 136, 255)
        };

        /// <summary>第七束光's beams from left to right: red to violet, the seventh (white) in the middle.</summary>
        private static readonly Ink[] _seven =
        {
            Ink.Of(255, 96, 118), Ink.Of(255, 158, 84), Ink.Of(255, 220, 96), Ink.White(1f), Ink.Of(120, 226, 146),
            Ink.Of(104, 190, 255), Ink.Of(198, 136, 255)
        };

        /// <summary>折光之眼's specks of light in the sky above and below the eye: x, y and size of each; the larger are sparkles.</summary>
        private static readonly float[] _dust =
        {
            -0.27f, 0.34f, 0.012f, 0.2f, 0.4f, 0.009f, -0.12f, 0.41f, 0.007f, 0.33f, 0.27f, 0.009f, -0.38f, 0.17f, 0.007f,
            0.4f, 0.17f, 0.007f, 0.26f, -0.35f, 0.012f, -0.19f, -0.4f, 0.009f, 0.12f, -0.41f, 0.007f, -0.34f, -0.26f, 0.009f,
            0.38f, -0.18f, 0.007f, -0.41f, -0.1f, 0.006f
        };

        /// <summary>
        /// 第七束光's confetti: x, where in its fall it starts (y, as it was when it held still) and the tilt of each
        /// piece, one in each of the beams' colors in turn, the white skipped.
        /// </summary>
        private static readonly float[] _confetti =
        {
            0.29f, 0.25f, -0.6f, -0.13f, 0.36f, 1.1f, 0.4f, 0.03f, 0.8f, -0.3f, 0.2f, 0.5f, 0.15f, 0.38f, -0.3f, -0.39f, 0f, -0.9f
        };

        /// <summary>终止双线's chord: how high each of its notes sits, top to bottom, and the color and light of each.</summary>
        private static readonly float[] _chord = { 0.105f, -0.0525f, -0.21f };

        private static readonly Ink[] _chordInks = { Ink.Of(255, 140, 172), Ink.Of(255, 198, 96), Ink.Of(110, 214, 255) };

        /// <summary>Where 终止双线's stars glint in turn: x and y of each.</summary>
        private static readonly float[] _barlineGlints = { 0.36f, 0.13f, 0.18f, 0.318f, -0.28f, 0.05f, 0.37f, -0.12f };

        /// <summary>The colors the stars burn in on 无瑕星图's chart, as real stars do: blue-white, gold, cream, orange, cyan, rose.</summary>
        private static readonly Ink[] _starHues =
        {
            Ink.Of(150, 200, 255), Ink.Of(255, 198, 96), Ink.Of(250, 240, 218), Ink.Of(255, 150, 90), Ink.Of(110, 214, 255),
            Ink.Of(255, 140, 172)
        };

        internal static bool Has(string id) => Find(id) != null;

        internal static void Draw(VectorMesh mesh, string id, Ink color)
        {
            Action<VectorMesh, Tones> draw = Find(id);
            if (draw == null) return;
            mesh.Place(0f, 0f);
            draw(mesh, new Tones(color));
            mesh.Place(0f, 0f);
        }

        private static Action<VectorMesh, Tones> Find(string id)
        {
            switch (id)
            {
                case "encore_light": return EncoreLight;
                case "tour_book": return TourBook;
                case "practice_moon": return PracticeMoon;
                case "long_kite": return LongKite;
                case "flawless_atlas": return FlawlessAtlas;
                case "flying_arrow": return FlyingArrow;
                case "silk_moon": return SilkMoon;
                case "setlist": return Setlist;
                case "baton": return Baton;
                case "chromatic_keys": return ChromaticKeys;
                case "ranker": return Ranker;
                case "aureole": return Aureole;
                case "prism_eye": return PrismEye;
                case "seventh_light": return SeventhLight;
                case "final_barline": return FinalBarline;
                default: return FindSold(id);
            }
        }

        // ---------------------------------------------------------------- practice and technique

        /// <summary>返场灯: a black stage lamp hung from above, its warm cone on a note on a violet floor.</summary>
        private static void EncoreLight(VectorMesh m, Tones t)
        {
            Ink warm = Ink.Of(255, 234, 178);
            Ink floor = Ink.Of(168, 132, 255);
            var lamp = new Point(0f, 0.21f);
            m.Glow(0f, -0.24f, 0.4f, 0.16f, t.Color.With(0.5f));
            m.Beam(lamp, new Point(0f, -0.27f), 0.16f, 0.78f, warm.With(0.75f), t.Light.With(0.12f));
            m.Ellipse(0f, -0.27f, 0.27f, 0.065f, 0f, floor.With(0.45f));
            m.Box(0f, -0.25f, 0.16f, 0.042f, 0.042f, _white);
            // The yoke and the lamp.
            m.Line(0f, 0.46f, 0f, 0.36f, 0.032f, _silver);
            Path yoke = m.NewPath();
            yoke.Add(-0.15f, 0.22f);
            yoke.Add(-0.15f, 0.35f);
            yoke.Add(0.15f, 0.35f);
            yoke.Add(0.15f, 0.22f);
            m.Stroke(yoke, false, 0.03f, Ink.Lerp(_graphite, _silver, 0.45f));
            Path body = m.NewPath();
            body.Add(-0.085f, 0.33f);
            body.Add(0.085f, 0.33f);
            body.Add(0.125f, 0.15f);
            body.Add(-0.125f, 0.15f);
            m.Fill(body, new Point(0f, 0.24f), new VectorMesh.Across(Ink.Lerp(_graphite, _silver, 0.35f), _soot, -0.12f, 0.12f));
            m.Line(-0.074f, 0.31f, -0.104f, 0.18f, 0.012f, _white.With(0.4f));
            m.Ellipse(0f, 0.15f, 0.125f, 0.035f, 0f, warm);
            m.Diamond(-0.24f, 0.02f, 0.028f, _gold, default);
            m.Diamond(0.26f, -0.06f, 0.022f, floor, default);
        }

        /// <summary>巡演手册: a paper booklet folded open, a red route across its pages to a pin.</summary>
        private static void TourBook(VectorMesh m, Tones t)
        {
            Ink paper = Ink.Of(236, 228, 206);
            Ink route = Ink.Of(244, 96, 92);
            m.Glow(0f, 0f, 0.46f, 0.4f, t.Color.With(0.4f));
            m.Quad(new Point(-0.33f, 0.21f), new Point(0f, 0.15f), new Point(0f, -0.27f), new Point(-0.33f, -0.2f), Ink.Lerp(paper, t.Deep, 0.22f));
            m.Quad(new Point(0f, 0.15f), new Point(0.33f, 0.21f), new Point(0.33f, -0.2f), new Point(0f, -0.27f), paper);
            Path cover = m.NewPath();
            cover.Add(-0.33f, 0.21f);
            cover.Add(0f, 0.15f);
            cover.Add(0.33f, 0.21f);
            cover.Add(0.33f, -0.2f);
            cover.Add(0f, -0.27f);
            cover.Add(-0.33f, -0.2f);
            m.Stroke(cover, true, 0.034f, t.Color);
            m.Line(0f, 0.15f, 0f, -0.27f, 0.024f, Ink.Lerp(paper, t.Deep, 0.45f));
            Point[] stops = { new Point(-0.24f, -0.1f), new Point(-0.15f, 0.05f), new Point(-0.05f, -0.06f), new Point(0.09f, -0.12f), new Point(0.19f, 0f) };
            for (int i = 0; i + 1 < stops.Length; i++)
            {
                for (int dot = 0; dot < 3; dot++)
                {
                    Point at = Point.Lerp(stops[i], stops[i + 1], dot / 3f);
                    m.Dot(at.X, at.Y, dot == 0 ? 0.022f : 0.012f, route.Fade(dot == 0 ? 1f : 0.8f));
                }
            }

            // The pin stands over the page.
            m.Kite(0.19f, 0.13f, 0.085f, 0.085f, 0.15f, route);
            m.Dot(0.19f, 0.135f, 0.034f, _white);
            m.Line(-0.25f, 0.13f, -0.1f, 0.103f, 0.02f, t.Color.Fade(0.6f));
            m.Line(-0.25f, 0.08f, -0.17f, 0.065f, 0.02f, t.Color.Fade(0.6f));
        }

        /// <summary>练习室的月亮: a yellow moon in the practice room's window, over a row of keys.</summary>
        private static void PracticeMoon(VectorMesh m, Tones t)
        {
            Ink moon = Ink.Of(255, 232, 160);
            m.Glow(0.02f, 0.1f, 0.4f, 0.36f, t.Color.With(0.5f));
            Path window = m.NewPath();
            window.Add(-0.25f, -0.15f);
            window.Arc(0f, 0.11f, 0.25f, 0.25f, PI, 0f, 22);
            window.Add(0.25f, -0.15f);
            m.Fill(window, new Point(0f, 0.05f), new VectorMesh.Rise(Ink.Of(26, 24, 70), Ink.Of(74, 70, 158), -0.15f, 0.36f));
            m.Glow(0.01f, 0.12f, 0.2f, 0.2f, moon.With(0.35f));
            MedalEmblemArt.Crescent(m, 0.01f, 0.12f, 0.15f, moon);
            m.Diamond(0.13f, 0.2f, 0.026f, _gold, default);
            m.Diamond(-0.17f, 0.04f, 0.018f, _gold.Fade(0.8f), default);
            m.Diamond(0.17f, -0.03f, 0.018f, _white.Fade(0.8f), default);
            m.Line(0f, 0.36f, 0f, -0.15f, 0.016f, t.Light.With(0.4f));
            m.Line(-0.25f, 0.06f, 0.25f, 0.06f, 0.016f, t.Light.With(0.4f));
            window = m.NewPath();
            window.Add(-0.25f, -0.15f);
            window.Arc(0f, 0.11f, 0.25f, 0.25f, PI, 0f, 22);
            window.Add(0.25f, -0.15f);
            m.Stroke(window, true, 0.032f, t.Light);
            // The keys under the sill, moonlit.
            for (int i = 0; i < 7; i++) m.Box(-0.21f + i * 0.07f, -0.26f, 0.03f, 0.07f, 0.01f, i == 3 ? moon : _cream.Fade(0.88f));
            foreach (int i in new[] { 0, 1, 3, 4, 5 }) m.Box(-0.175f + i * 0.07f, -0.23f, 0.018f, 0.044f, 0.006f, _soot);
        }

        /// <summary>长线风筝: a kite in four colors at the end of one very long line.</summary>
        private static void LongKite(VectorMesh m, Tones t)
        {
            Ink yellow = Ink.Of(255, 212, 92);
            Ink blue = Ink.Of(96, 168, 255);
            m.Glow(0.12f, 0.14f, 0.36f, 0.36f, t.Color.With(0.45f));
            // Its own path: the bows are drawn along it.
            var line = new Path();
            line.Add(0.04f, 0.02f);
            line.Curve(new Point(-0.06f, -0.16f), new Point(0.2f, -0.2f), new Point(0.04f, -0.28f), 14);
            line.Curve(new Point(-0.1f, -0.35f), new Point(-0.12f, -0.16f), new Point(-0.4f, -0.3f), 16);
            m.Stroke(line, false, 0.02f, new VectorMesh.Ramp(_white.With(0.9f), _white.With(0.3f)));
            float[] bows = { 0.16f, 0.36f, 0.56f, 0.78f };
            for (int i = 0; i < bows.Length; i++)
            {
                Point bow = line.At(bows[i], false);
                m.Kite(bow.X, bow.Y, 0.045f, 0.022f, 0.022f, (i % 2 == 0 ? yellow : blue).Fade(1f - bows[i] * 0.4f));
            }

            m.Place(0.14f, 0.15f, -0.6f);
            var top = new Point(0f, 0.22f);
            var right = new Point(0.165f, 0.04f);
            var bottom = new Point(0f, -0.24f);
            var left = new Point(-0.165f, 0.04f);
            var heart = new Point(0f, 0.04f);
            m.Kite(0f, 0.04f, 0.165f, 0.18f, 0.28f, t.Color);
            m.Triangle(top, heart, left, yellow);
            m.Triangle(top, right, heart, _white);
            m.Triangle(heart, left, bottom, blue);
            m.Triangle(heart, right, bottom, t.Color);
            m.Line(0f, 0.22f, 0f, -0.24f, 0.014f, _soot.With(0.55f));
            m.Line(-0.165f, 0.04f, 0.165f, 0.04f, 0.014f, _soot.With(0.55f));
        }

        /// <summary>
        /// 无瑕星图: a chart of the night sky in a brass ring, every star where it should be. Each star burns in
        /// its own color and they are joined in silver; the Milky Way runs behind them, the ring is marked off in
        /// degrees outside with the four quarters set with diamonds, and a brass compass star is at the middle.
        /// </summary>
        private static void FlawlessAtlas(VectorMesh m, Tones t)
        {
            Ink brass = Ink.Lerp(_gold, _white, 0.15f);
            Ink chart = Ink.Lerp(_silver, _cyan, 0.3f);
            Backdrop(m, Ink.Of(8, 22, 50), Ink.Of(22, 52, 100));
            m.Beam(new Point(-0.5f, -0.36f), new Point(0.5f, 0.36f), 0.32f, 0.32f, _rose.With(0.22f), _cyan.With(0.26f));
            Specks(m, 24, 0.06f, 0.46f, _white.With(0.7f));
            m.Glow(0f, 0f, 0.36f, 0.36f, t.Color.With(0.18f));
            Path ring = m.NewPath();
            ring.Arc(0f, 0f, 0.36f, 0.36f, 0f, TAU, 48, false);
            m.Stroke(ring, true, 0.022f, new VectorMesh.Rise(_goldDeep, brass, -0.36f, 0.36f));
            ring = m.NewPath();
            ring.Arc(0f, 0f, 0.2f, 0.2f, 0f, TAU, 48, false);
            m.Stroke(ring, true, 0.01f, chart.With(0.4f));
            // Degrees outside the ring, every tenth longer, and hours inside it.
            for (int i = 0; i < 36; i++)
            {
                Point from = Point.Polar(i * TAU / 36f, 0.38f);
                Point to = Point.Polar(i * TAU / 36f, i % 3 == 0 ? 0.41f : 0.395f);
                m.Line(from.X, from.Y, to.X, to.Y, 0.008f, brass.With(0.55f));
            }

            for (int i = 0; i < 12; i++)
            {
                Point from = Point.Polar(i * PI / 6f, 0.315f);
                Point to = Point.Polar(i * PI / 6f, 0.345f);
                m.Line(from.X, from.Y, to.X, to.Y, 0.012f, brass.With(0.8f));
            }

            for (int i = 0; i < 4; i++)
            {
                Point quarter = Point.Polar(i * PI * 0.5f, 0.44f);
                m.Diamond(quarter.X, quarter.Y, 0.026f, brass, default);
            }

            m.Line(-0.34f, 0f, 0.34f, 0f, 0.008f, chart.With(0.25f));
            m.Line(0f, -0.34f, 0f, 0.34f, 0.008f, chart.With(0.25f));
            Point[] stars = { new Point(-0.24f, 0.12f), new Point(-0.1f, 0.22f), new Point(0.12f, 0.17f), new Point(0.23f, -0.02f), new Point(0.1f, -0.2f), new Point(-0.15f, -0.18f) };
            Path figure = m.NewPath();
            foreach (Point star in stars) figure.Add(star);
            m.Stroke(figure, true, 0.012f, chart.With(0.75f));
            for (int i = 0; i < stars.Length; i++)
            {
                Ink hue = _starHues[i % _starHues.Length];
                m.Glow(stars[i].X, stars[i].Y, 0.08f, 0.08f, hue.With(0.45f));
                m.Diamond(stars[i].X, stars[i].Y, i % 2 == 0 ? 0.042f : 0.034f, Ink.Lerp(hue, _white, 0.2f), _white);
            }

            m.Place(0f, 0f, PI * 0.25f);
            m.Sparkle(0f, 0f, 0.1f, 0.1f, brass);
            m.Place(0f, 0f);
            m.Sparkle(0f, 0f, 0.19f, 0.19f, _white);
        }

        /// <summary>流矢: an arrow in flight, a golden shaft fletched pink and white, a steel head.</summary>
        private static void FlyingArrow(VectorMesh m, Tones t)
        {
            Ink lilac = Ink.Of(190, 160, 255);
            m.Glow(0.12f, 0.12f, 0.36f, 0.36f, t.Color.With(0.45f));
            m.Place(0.035f, 0.035f, PI * 0.25f);
            // Along x: the tail streaks, the shaft, the feathers, the head.
            m.Line(-0.42f, 0.1f, -0.12f, 0.1f, 0.022f, lilac.With(0f), lilac.With(0.7f));
            m.Line(-0.36f, -0.11f, -0.04f, -0.11f, 0.022f, t.Light.With(0f), t.Light.With(0.65f));
            m.Line(-0.3f, 0.18f, -0.14f, 0.18f, 0.016f, _cyan.With(0f), _cyan.With(0.5f));
            m.Line(-0.42f, 0f, 0.22f, 0f, 0.042f, _gold.With(0.25f), Ink.Lerp(_gold, _white, 0.55f));
            for (int i = 0; i < 3; i++)
            {
                float x = -0.18f - i * 0.085f;
                Path feather = m.NewPath();
                feather.Add(x - 0.13f, 0.085f);
                feather.Add(x, 0f);
                feather.Add(x - 0.13f, -0.085f);
                m.Stroke(feather, false, 0.036f, (i == 1 ? _white : t.Color).Fade(1f - i * 0.24f));
            }

            Path head = m.NewPath();
            head.Add(0.4f, 0f);
            head.Add(0.14f, 0.15f);
            head.Add(0.2f, 0f);
            head.Add(0.14f, -0.15f);
            m.Fill(head, new Point(0.24f, 0f), new VectorMesh.Rise(Ink.Lerp(_silver, _graphite, 0.35f), _white, -0.15f, 0.15f));
        }

        /// <summary>丝线月: a moon strung from silk, one thread still hanging.</summary>
        private static void SilkMoon(VectorMesh m, Tones t)
        {
            m.Glow(0f, 0.04f, 0.44f, 0.44f, t.Color.With(0.45f));
            const int THREADS = 6;
            const float R = 0.27f;
            const float TIP = PI * 0.24f;
            var place = new Point(-0.03f, 0.1f);
            for (int i = 0; i < THREADS; i++)
            {
                // Every thread runs between the same two tips; the first is the moon's edge.
                float share = (float)i / (THREADS - 1);
                Path thread = m.NewPath();
                for (int step = 0; step <= 30; step++)
                {
                    float along = step / 30f;
                    Point edge = Point.Polar(TIP + (TAU - 2f * TIP) * along, R);
                    Point chord = Point.Lerp(Point.Polar(TIP, R), Point.Polar(TAU - TIP, R), along);
                    var inside = new Point(chord.X - 0.2f * (float)Math.Sin(along * PI), chord.Y);
                    Point at = Point.Lerp(edge, inside, share);
                    thread.Add(at + place);
                }

                Ink ink = Ink.Lerp(_white, t.Light, Math.Min(1f, share * 1.6f));
                m.Stroke(thread, false, i == 0 ? 0.032f : 0.015f, ink.With(i == 0 ? 1f : 0.9f - 0.3f * share));
            }

            Point upper = Point.Polar(TIP, R) + place;
            Point lower = Point.Polar(-TIP, R) + place;
            m.Diamond(upper.X, upper.Y, 0.04f, _white, default);
            // The loose thread, drawn out like a hold past its points down to its note.
            var loose = new Path();
            loose.Add(lower);
            loose.Curve(new Point(0.3f, -0.26f), new Point(0.16f, -0.3f), new Point(-0.02f, -0.22f), 12);
            loose.Curve(new Point(-0.2f, -0.14f), new Point(-0.3f, -0.26f), new Point(-0.2f, -0.35f), 12);
            m.Stroke(loose, false, 0.02f, new VectorMesh.Ramp(_white, _rose));
            m.Diamond(lower.X, lower.Y, 0.04f, _white, default);
            for (int i = 0; i < 2; i++)
            {
                Point knot = loose.At(0.34f + i * 0.3f, false);
                m.Diamond(knot.X, knot.Y, 0.03f, _gold, default);
            }

            m.Box(-0.17f, -0.365f, 0.13f, 0.032f, 0.032f, _rose);
            m.Diamond(0.16f, 0.13f, 0.03f, _gold, default);
            m.Diamond(0.27f, 0.06f, 0.02f, t.Light.Fade(0.7f), default);
        }

        // ---------------------------------------------------------------- consistency and courses

        /// <summary>点歌单: the sheet with the songs asked for, the next one marked.</summary>
        private static void Setlist(VectorMesh m, Tones t)
        {
            m.Glow(0f, 0f, 0.42f, 0.44f, t.Color.With(0.4f));
            m.Place(0.02f, -0.01f, -0.09f);
            m.Box(0f, 0f, 0.22f, 0.3f, 0.035f, t.Deep);
            m.BoxLine(0f, 0f, 0.22f, 0.3f, 0.035f, 0.03f, t.Light);
            m.Box(0f, 0.3f, 0.085f, 0.04f, 0.02f, t.Light);
            m.Dot(0f, 0.325f, 0.018f, t.Deep);
            float[] end = { 0.15f, 0.08f, 0.13f, 0.04f };
            for (int i = 0; i < end.Length; i++)
            {
                float y = 0.16f - i * 0.12f;
                bool next = i == 1;
                if (next) m.Box(0f, y, 0.19f, 0.052f, 0.026f, t.Color.With(0.75f));
                m.Diamond(-0.13f, y, next ? 0.036f : 0.026f, next ? _white : t.Light.Fade(0.8f), default);
                m.Line(-0.07f, y, end[i], y, 0.03f, next ? _white : t.Light.Fade(0.55f));
            }

            m.Line(-0.1f, -0.25f, 0.1f, -0.25f, 0.016f, t.Light.Fade(0.35f));
        }

        /// <summary>接力棒: a golden baton banded in blue, handed on along an unbroken line, on a night track.</summary>
        private static void Baton(VectorMesh m, Tones t)
        {
            Ink band = Ink.Of(70, 108, 226);
            Backdrop(m, Ink.Of(22, 24, 60), Ink.Of(62, 40, 98));
            m.Glow(0f, 0f, 0.46f, 0.4f, t.Color.With(0.5f));
            Path arc = m.NewPath();
            arc.Add(-0.42f, -0.1f);
            arc.Curve(new Point(-0.2f, -0.34f), new Point(0.16f, -0.34f), new Point(0.4f, -0.12f), 20);
            m.Stroke(arc, false, 0.02f, new VectorMesh.Ramp(_rose.With(0f), _cyan));
            MedalEmblemArt.Head(m, new Point(0.385f, -0.135f), 0.72f, 0.06f, _cyan);
            m.Place(0f, 0.03f, 0.5f);
            for (int i = 0; i < 3; i++)
                m.Line(-0.46f + i * 0.03f, 0.17f - i * 0.17f, -0.36f, 0.17f - i * 0.17f, 0.02f, _cyan.With(0f), _cyan.With(0.65f));
            m.Box(0f, 0f, 0.31f, 0.078f, 0.04f, new VectorMesh.Rise(Ink.Lerp(t.Color, _goldDeep, 0.45f), Ink.Lerp(_gold, _white, 0.25f), -0.078f, 0.06f));
            m.Box(0f, 0.038f, 0.28f, 0.022f, 0.02f, _white.With(0.85f));
            for (int i = 0; i < 3; i++) m.Box(-0.15f + i * 0.15f, 0f, 0.026f, 0.078f, 0f, new VectorMesh.Rise(Ink.Lerp(band, _soot, 0.4f), band, -0.078f, 0.06f));
            m.Place(0f, 0f);
            m.Diamond(0.3f, 0.28f, 0.04f, _white, default);
            m.Diamond(0.38f, 0.2f, 0.022f, _rose, default);
        }

        /// <summary>半音键盘: a keyboard going up a step at a time through the colors, the next key lit.</summary>
        private static void ChromaticKeys(VectorMesh m, Tones t)
        {
            Backdrop(m, Ink.Of(18, 18, 46), Ink.Of(54, 44, 106));
            m.Glow(0.06f, 0f, 0.44f, 0.4f, t.Color.With(0.45f));
            const int KEYS = 5;
            for (int i = 0; i < KEYS; i++)
            {
                float x = -0.28f + i * 0.14f;
                float top = -0.06f + i * 0.085f;
                bool lit = i == KEYS - 1;
                Ink key = Ink.Lerp(_five[i], _white, lit ? 0.8f : 0.3f);
                Ink foot = lit ? Ink.Lerp(_five[i], _white, 0.45f) : Ink.Lerp(_five[i], _soot, 0.3f);
                m.Box(x, (top - 0.3f) * 0.5f, 0.06f, (top + 0.3f) * 0.5f, 0.02f, new VectorMesh.Rise(foot, key, -0.3f, top));
                if (lit) m.Glow(x, top - 0.06f, 0.16f, 0.2f, Ink.Lerp(_five[i], _white, 0.5f).With(0.6f));
            }

            for (int i = 0; i < KEYS - 1; i++)
            {
                if (i == 2) continue;
                float x = -0.21f + i * 0.14f;
                float top = i * 0.085f;
                m.Box(x, top - 0.13f, 0.037f, 0.13f, 0.012f, _soot);
                m.BoxLine(x, top - 0.13f, 0.037f, 0.13f, 0.012f, 0.012f, Ink.Lerp(_five[i + 1], _white, 0.3f).With(0.6f));
            }

            Path climb = m.NewPath();
            climb.Add(-0.33f, 0.12f);
            climb.Add(-0.2f, 0.12f);
            climb.Add(-0.2f, 0.22f);
            climb.Add(-0.06f, 0.22f);
            climb.Add(-0.06f, 0.32f);
            climb.Add(0.07f, 0.32f);
            m.Stroke(climb, false, 0.022f, new Rainbow(0.35f, 1f));
            MedalEmblemArt.Head(m, new Point(0.07f, 0.32f), 0f, 0.055f, _five[_five.Length - 1]);
        }

        /// <summary>
        /// Ranker: a crown for whoever stands first, held over a small 寰宇 crest, the top Ranking Score badge
        /// (<see cref="RankingCrestArt"/>). The crown runs the ALL PERFECT prism from pink on the left to cyan on
        /// the right: three points, each cut down its middle like the crest's star and tipped with a jewel, on a
        /// band set with three diamonds. The crest under it is the badge made simple: the dark plaque in its
        /// bevelled prism band, lit from the upper left, with the star at its heart. It sits in a night sky lit
        /// pink and cyan, with a few stars about it.
        /// </summary>
        private static void Ranker(VectorMesh m, Tones t)
        {
            const float BAND_Y = 0.065f;
            const float BAND_HALF = 0.037f;
            const float FOOT = BAND_Y + BAND_HALF - 0.006f;
            const float CREST_Y = -0.19f;
            const float RADIUS = 0.16f;
            const float STROKE = 0.034f;
            Ink violet = Ink.Prism(0.25f);
            Backdrop(m, Ink.Of(12, 14, 34), Ink.Of(30, 26, 64));
            m.Glow(-0.22f, 0.2f, 0.36f, 0.3f, Ink.Prism(0f, 0.24f));
            m.Glow(0.22f, -0.18f, 0.36f, 0.3f, Ink.Prism(0.5f, 0.24f));
            Specks(m, 18, 0.34f, 0.47f, _white.With(0.6f));
            m.Glow(0f, 0.14f, 0.34f, 0.26f, t.Color.With(0.34f));

            // The crown's points: the side ones lean out. Each is cut from its tip to the middle of its foot,
            // the left half in the light.
            for (int i = -1; i <= 1; i++)
            {
                var tip = new Point(i * 0.28f, i == 0 ? 0.345f : 0.28f);
                float inner = i == 0 ? -0.105f : i * 0.06f;
                float outer = i == 0 ? 0.105f : i * 0.23f;
                var left = new Point(Math.Min(inner, outer), FOOT);
                var right = new Point(Math.Max(inner, outer), FOOT);
                Point middle = Point.Lerp(left, right, 0.5f);
                Ink ink = Ink.DeepPrism(0.25f + i * 0.2f);
                m.Triangle(left, middle, tip, Ink.Lerp(ink, _white, 0.5f));
                m.Triangle(middle, right, tip, ink);
                m.Glow(tip.X, tip.Y, 0.06f, 0.06f, _white.With(0.5f));
                m.Dot(tip.X, tip.Y, 0.024f, _white);
                m.Dot(tip.X, tip.Y, 0.013f, Ink.Lerp(ink, _white, 0.3f));
            }

            // The band, the prism across it, with a light edge along its top and a diamond under each point.
            Path band = m.NewPath();
            band.Box(0f, BAND_Y, 0.24f, BAND_HALF, 0.014f);
            m.Fill(band, new Point(0f, BAND_Y), new Sweep(-0.24f, 0.24f, 0f));
            m.Line(-0.225f, BAND_Y + BAND_HALF - 0.008f, 0.225f, BAND_Y + BAND_HALF - 0.008f, 0.008f, _white.With(0.55f));
            m.Line(-0.225f, BAND_Y - BAND_HALF + 0.007f, 0.225f, BAND_Y - BAND_HALF + 0.007f, 0.008f, Ink.Of(22, 14, 52, 0.4f));
            for (int i = -1; i <= 1; i++)
            {
                m.Diamond(i * 0.145f, BAND_Y, i == 0 ? 0.03f : 0.023f, _white, Ink.Lerp(Ink.DeepPrism(0.25f + i * 0.2f), _white, 0.4f));
            }

            // The crest under the crown.
            m.Place(0f, CREST_Y);
            Path hex = m.NewPath();
            hex.Arc(0f, 0f, RADIUS, RADIUS, PI * 0.5f, PI * 2.5f, 6, false);
            m.Fill(hex, default, Ink.Lerp(Ink.Of(12, 14, 34), violet, 0.14f));
            m.Glow(0f, 0f, RADIUS * 0.7f, RADIUS * 0.7f, violet.With(0.4f));
            m.Sparkle(0f, 0f, 0.075f, 0.075f, new Sweep(-0.075f, 0.075f, 0.35f));
            m.Diamond(0f, 0f, 0.02f, _white, _white);
            // The band, then its bevel: each side's outer half takes the light from the upper left and its
            // inner half the opposite, as on the badge.
            CrestLine(m, RADIUS - STROKE * 0.5f, STROKE, new Sweep(-RADIUS, RADIUS, 0f));
            for (int i = 0; i < 6; i++)
            {
                float normal = i * PI / 3f;
                float light = (float)Math.Cos(normal) * -0.34f + (float)Math.Sin(normal) * 0.94f;
                float middle = RADIUS - STROKE * 0.5f / 0.8660254f;
                float inner = RADIUS - STROKE / 0.8660254f;
                float a = normal - PI / 6f;
                float b = normal + PI / 6f;
                m.Quad(Point.Polar(a, RADIUS), Point.Polar(b, RADIUS), Point.Polar(b, middle), Point.Polar(a, middle), Bevel(light));
                m.Quad(Point.Polar(a, middle), Point.Polar(b, middle), Point.Polar(b, inner), Point.Polar(a, inner), Bevel(-0.6f * light));
            }

            m.Place(0f, 0f);
            // Stars about it, and a glint on the crown's middle point.
            m.Sparkle(-0.33f, -0.08f, 0.04f, 0.04f, _white.With(0.9f));
            m.Sparkle(0.32f, 0.03f, 0.03f, 0.03f, _white.With(0.8f));
            m.Sparkle(0.27f, -0.25f, 0.034f, 0.034f, _white.With(0.85f));
            m.Sparkle(0f, 0.345f, 0.05f, 0.05f, _white.With(0.9f));
        }

        /// <summary>
        /// The ALL PERFECT prism at full strength from pink at <c>x0</c> to cyan at <c>x1</c>, some white mixed in.
        /// </summary>
        private readonly struct Sweep : VectorMesh.IShade
        {
            private readonly float _x0;
            private readonly float _x1;
            private readonly float _white;

            internal Sweep(float x0, float x1, float white)
            {
                _x0 = x0;
                _x1 = x1;
                _white = white;
            }

            public Ink At(Point point, float along) =>
                Ink.Lerp(Ink.DeepPrism(0.5f * VectorMesh.Clamp01((point.X - _x0) / (_x1 - _x0))), Ink.White(1f), _white);
        }

        /// <summary>What the bevel lays over the 寰宇 crest's band: white where a facet takes <paramref name="light"/>, a deep violet where it is turned away.</summary>
        private static Ink Bevel(float light) => light >= 0f ? _white.With(0.6f * light) : Ink.Of(22, 14, 52, -0.58f * light);

        /// <summary>A line round the 寰宇 crest's plaque, a pointy-topped hexagon <paramref name="radius"/> to its corners.</summary>
        private static void CrestLine<T>(VectorMesh m, float radius, float width, in T shade) where T : struct, VectorMesh.IShade
        {
            Path line = m.NewPath();
            line.Arc(0f, 0f, radius, radius, PI * 0.5f, PI * 2.5f, 6, false);
            line.Subdivide(0.03f, true);
            m.Stroke(line, true, width, shade);
        }

        /// <summary>后光: golden light all round a 段位 plate, its ring set with cyan and rose stones.</summary>
        private static void Aureole(VectorMesh m, Tones t)
        {
            m.Glow(0f, 0f, 0.48f, 0.48f, t.Color.With(0.55f));
            for (int i = 0; i < 24; i++)
            {
                bool tall = i % 2 == 0;
                float angle = i * TAU / 24f;
                Point from = Point.Polar(angle, 0.3f);
                Point to = Point.Polar(angle, tall ? 0.44f : 0.37f);
                m.Line(from.X, from.Y, to.X, to.Y, tall ? 0.024f : 0.016f, t.Light, t.Light.With(0.2f));
            }

            m.Ring(0f, 0f, 0.25f, 0.036f, _white);
            m.Ring(0f, 0f, 0.2f, 0.012f, t.Light.With(0.6f));
            for (int i = 0; i < 4; i++)
            {
                Point gem = Point.Polar(PI * 0.25f + i * PI * 0.5f, 0.25f);
                m.Diamond(gem.X, gem.Y, 0.04f, i % 2 == 0 ? _cyan : _rose, _white);
            }

            m.Box(0f, 0f, 0.3f, 0.095f, 0.03f, new VectorMesh.Rise(Ink.Of(22, 26, 60), Ink.Of(48, 50, 104), -0.095f, 0.095f));
            m.BoxLine(0f, 0f, 0.3f, 0.095f, 0.03f, 0.028f, t.Light);
            m.Diamond(-0.2f, 0f, 0.052f, _white, default);
            m.Line(-0.1f, 0.025f, 0.22f, 0.025f, 0.026f, t.Light);
            m.Line(-0.1f, -0.032f, 0.12f, -0.032f, 0.022f, t.Light.Fade(0.6f));
        }

        // ---------------------------------------------------------------- the special ones

        /// <summary>
        /// 折光之眼: an eye drawn only in light. Daylight is at its middle, a white ring round a star, and
        /// round it the light is refracted out into one eye-shaped band of the five colors of 白昼折光,
        /// red outside blending through to violet inside, soft at both edges. Round it is all light too: a warm
        /// and a cool glow in the sky, specks in the five colors, a faint arc of light above the band and one below,
        /// a cross of light from the middle glinting at the band's two points, and a halo of dots round the ring.
        /// </summary>
        private static void PrismEye(VectorMesh m, Tones t)
        {
            // The band runs between seven nested eye shapes: clear, the five colors, clear again.
            const int EDGES = 7;
            Backdrop(m, Ink.Of(16, 14, 46), Ink.Of(46, 38, 102));
            m.Glow(-0.26f, 0.3f, 0.34f, 0.24f, _five[1].With(0.16f));
            m.Glow(0.26f, -0.3f, 0.34f, 0.24f, _five[3].With(0.2f));
            for (int i = 0; i < _dust.Length; i += 3)
            {
                Ink speck = Ink.Lerp(_five[i / 3 % _five.Length], _white, 0.5f).With(0.85f);
                float size = _dust[i + 2];
                if (size > 0.01f) m.Sparkle(_dust[i], _dust[i + 1], size * 2.6f, size * 2.6f, speck);
                else m.Dot(_dust[i], _dust[i + 1], size, speck);
            }

            m.Glow(0f, 0f, 0.5f, 0.36f, t.Color.With(0.4f));
            // An arc above the band and one below, the diamonds at their tops.
            for (int side = -1; side <= 1; side += 2) ArcOfLight(m, 0.44f, side * 0.3947f, _white.With(0.3f));

            var outer = new Path();
            var inner = new Path();
            for (int k = 0; k + 1 < EDGES; k++)
            {
                outer.Clear();
                inner.Clear();
                Almond(outer, 0.46f - k * 0.037f, 0.29f - k * 0.0275f);
                Almond(inner, 0.46f - (k + 1) * 0.037f, 0.29f - (k + 1) * 0.0275f);
                m.Strip(outer, inner, BandInk(k), BandInk(k + 1));
            }

            // The cross of light: across, out past the band's points, and a short way up and down into the band.
            for (int side = -1; side <= 1; side += 2)
            {
                m.Beam(new Point(side * 0.08f, 0f), new Point(side * 0.5f, 0f), 0.034f, 0.012f, _white.With(0.85f), _white.With(0f));
                m.Beam(new Point(0f, side * 0.08f), new Point(0f, side * 0.21f), 0.024f, 0.008f, _white.With(0.6f), _white.With(0f));
                m.Sparkle(side * 0.42f, 0f, 0.045f, 0.028f, _white.With(0.9f));
            }

            m.Glow(0f, 0f, 0.2f, 0.16f, _white.With(0.45f));
            for (int i = 0; i < 12; i++)
            {
                Point dot = Point.Polar(i * TAU / 12f, 0.105f);
                m.Dot(dot.X, dot.Y, 0.008f, _white.With(0.55f));
            }

            m.Ring(0f, 0f, 0.072f, 0.02f, _white);
            m.Sparkle(0f, 0f, 0.05f, 0.05f, _white);
            m.Diamond(0f, 0.37f, 0.03f, _white, default);
            m.Diamond(0f, -0.37f, 0.03f, _white, default);
        }

        /// <summary>
        /// 折光之眼 in motion: two lights go round inside the band, one opposite the other; the daylight at the
        /// middle breathes, a second star turns in its ring and a light runs round the halo of dots; the specks in
        /// the sky sparkle in turn and the band's two points glint one after the other.
        /// </summary>
        private static void PrismEyeMotion(VectorMesh m, float time)
        {
            for (int i = 0; i < _dust.Length; i += 3)
            {
                float flash = Spark(VectorMesh.Cycle(time + i * 0.29f, 4.4f));
                if (flash <= 0f) continue;
                float reach = (0.016f + _dust[i + 2] * 2f) * flash;
                m.Sparkle(_dust[i], _dust[i + 1], reach, reach, Ink.Lerp(_five[i / 3 % _five.Length], _white, 0.7f).With(flash));
            }

            // Along the middle of the band, where yellow, green and blue meet.
            Path band = m.NewPath();
            Almond(band, 0.349f, 0.2075f);
            float at = VectorMesh.Cycle(time, 5.2f);
            m.Stroke(band, true, 0.03f, new VectorMesh.Comet(_white.With(0.85f), _white, at, 0.28f, true));
            m.Stroke(band, true, 0.03f, new VectorMesh.Comet(_white.With(0.85f), _white, VectorMesh.Cycle(at + 0.5f, 1f), 0.28f, true));
            for (int side = -1; side <= 1; side += 2)
            {
                float flash = Spark(VectorMesh.Cycle(time + (side < 0 ? 0f : 2.6f), 5.2f));
                if (flash <= 0f) continue;
                m.Glow(side * 0.42f, 0f, 0.1f * flash, 0.07f * flash, _white.With(0.5f * flash));
                m.Sparkle(side * 0.42f, 0f, 0.045f + 0.045f * flash, 0.028f + 0.028f * flash, _white.With(flash));
            }

            float breath = 0.5f + 0.5f * (float)Math.Sin(time * 1.3f);
            m.Glow(0f, 0f, 0.17f + 0.06f * breath, 0.14f + 0.05f * breath, _white.With(0.3f * breath));
            for (int i = 0; i < 12; i++)
            {
                float facing = (float)Math.Cos(i * TAU / 12f + time * 1.1f);
                if (facing <= 0f) continue;
                Point dot = Point.Polar(i * TAU / 12f, 0.105f);
                m.Dot(dot.X, dot.Y, 0.008f + 0.004f * facing, _white.With(facing * facing * facing));
            }

            m.Place(0f, 0f, time * 0.35f);
            m.Sparkle(0f, 0f, 0.036f, 0.036f, _white.With(0.75f));
            m.Place(0f, 0f);
        }

        /// <summary>
        /// One of 折光之眼's arcs of light: the top (or with <paramref name="rise"/> below 0, the bottom) of an eye
        /// shape <paramref name="half"/> wide each way, full in the middle and gone at its ends.
        /// </summary>
        private static void ArcOfLight(VectorMesh m, float half, float rise, Ink ink)
        {
            Path arc = m.NewPath();
            arc.Add(-half, 0f);
            arc.Curve(new Point(-half * 0.5f, rise * 1.25f), new Point(half * 0.5f, rise * 1.25f), new Point(half, 0f), 24);
            m.Stroke(arc, false, Math.Max(0.007f, m.Pixel), new Arch(ink));
        }

        /// <summary>True for an avatar that draws a rim of its own (<see cref="DrawRim"/>) in place of the plain one in its color.</summary>
        internal static bool HasRim(string id) => id == "prism_eye";

        /// <summary>
        /// <paramref name="id"/>'s own rim, outside the disc's mask: on its edge where the plain rim is, and a
        /// little past it. Nothing for an avatar without one.
        /// </summary>
        internal static void DrawRim(VectorMesh mesh, string id)
        {
            mesh.Place(0f, 0f);
            if (id == "prism_eye") PrismEyeRim(mesh);
        }

        /// <summary>
        /// 折光之眼's rim, as the edge of the 白昼折光 medal: a line going through the five colors from red at
        /// the top down to violet at the bottom, and a thin one the same just inside it. Over both, as over
        /// the medal's, white at the left fades out a little past the middle.
        /// </summary>
        private static void PrismEyeRim(VectorMesh m)
        {
            // As wide as the plain rim, which never goes under two pixels.
            float width = Math.Max(0.025f, m.Pixel * 2.2f);
            float radius = 0.5f - width * 0.5f;
            RimLine(m, radius, width);
            RimLine(m, radius - width * 0.5f - 0.022f, Math.Max(0.008f, m.Pixel));
        }

        /// <summary>One of 折光之眼's rim lines: the five colors top to bottom, and the white over them.</summary>
        private static void RimLine(VectorMesh m, float radius, float width)
        {
            Path ring = m.NewPath();
            ring.Arc(0f, 0f, radius, radius, 0f, TAU, 96, false);
            m.Stroke(ring, true, width, new Downward(radius, -radius));
            m.Stroke(ring, true, width, new VectorMesh.Across(_white.With(0.9f), _white.With(0f), -radius, radius * 0.2f));
        }

        /// <summary>
        /// 折光之眼's band at its <paramref name="edge"/>th edge from outside: red clear, the five colors,
        /// violet clear. The colors are opaque, so where two pieces of the band overlap along an edge it does not show.
        /// </summary>
        private static Ink BandInk(int edge)
        {
            if (edge <= 0) return _five[0].With(0f);
            if (edge > _five.Length) return _five[_five.Length - 1].With(0f);
            return _five[edge - 1];
        }

        /// <summary>
        /// 第七束光: seven beams in seven colors over a ticket torn a hundred times; the seventh, white, is lit.
        /// Each beam has a bright thread down its middle and dust lit up in it, the light spills over the ticket's
        /// top edge with a glint, the ticket has a thin line printed inside its edge, and below it are seven
        /// footlights in the beams' colors. The confetti in the beams' colors is in the layer that moves
        /// (<see cref="SeventhLightMotion"/>).
        /// </summary>
        private static void SeventhLight(VectorMesh m, Tones t)
        {
            Backdrop(m, Ink.Of(54, 14, 40), Ink.Of(14, 12, 34));
            var stage = new Point(0f, -0.22f);
            for (int i = 0; i < _seven.Length; i++)
            {
                if (i == 3) continue;
                // Out past the rim, which cuts them off, so none of them stops short of it.
                float angle = PI * 0.5f + (3 - i) * 0.33f;
                Point to = Point.Polar(angle, 0.9f) + stage;
                m.Beam(stage, to, 0.03f, 0.23f, _seven[i].With(0.8f), _seven[i].With(0f));
                Ink thread = Ink.Lerp(_seven[i], _white, 0.5f);
                m.Line(stage.X, stage.Y, to.X, to.Y, 0.006f, thread.With(0.6f), thread.With(0f));
                // The dust floats off the thread, about halfway out to the beam's edge on one side or the other.
                for (int k = 0; k < 2; k++)
                {
                    Point speck = Point.Polar(angle + (k == 0 ? 0.08f : -0.06f), 0.3f + 0.06f * (i % 3) + k * 0.19f) + stage;
                    if (speck.Length < 0.43f) m.Dot(speck.X, speck.Y, k == 0 ? 0.01f : 0.007f, thread.With(0.85f));
                }
            }

            m.Beam(stage, new Point(0f, 0.5f), 0.07f, 0.34f, _white, _white.With(0.5f));
            m.Beam(stage, new Point(0f, 0.5f), 0.03f, 0.14f, _white, _white.With(0.7f));
            m.Glow(0f, -0.2f, 0.4f, 0.2f, _gold.With(0.55f));
            for (int i = 0; i < _seven.Length; i++)
            {
                float x = (i - 3) * 0.07f;
                m.Glow(x, -0.41f, 0.06f, 0.045f, _seven[i].With(0.7f));
                m.Dot(x, -0.41f, 0.012f, Ink.Lerp(_seven[i], _white, 0.6f));
            }

            // The light spilling over the ticket's top edge.
            m.Glow(0f, -0.075f, 0.24f, 0.07f, _white.With(0.5f));
            m.Place(0f, -0.2f, 0f);
            Path ticket = m.NewPath();
            const float W = 0.27f;
            const float H = 0.125f;
            const float BITE = 0.045f;
            ticket.Arc(-W, 0f, BITE, BITE, -PI * 0.5f, PI * 0.5f, 8);
            ticket.Add(-W, H);
            ticket.Add(W, H);
            ticket.Arc(W, 0f, BITE, BITE, PI * 0.5f, PI * 1.5f, 8);
            ticket.Add(W, -H);
            ticket.Add(-W, -H);
            m.Fill(ticket, default, new VectorMesh.Rise(Ink.Of(112, 20, 50), Ink.Lerp(t.Color, _white, 0.1f), -H, H));
            m.Stroke(ticket, true, 0.028f, _gold);
            TicketInnerLine(m, W, H, BITE, 0.026f);
            for (int i = 0; i < 4; i++) m.Dot(0.172f, -0.075f + i * 0.05f, 0.011f, _gold);
            SpecialPlateArt.Hundred(m, 0f, 0f, 0.068f, 0.026f, _white);
            m.Sparkle(0f, H, 0.07f, 0.03f, _white);
        }

        /// <summary>
        /// 第七束光 in motion: the confetti falls through the beams, turning over, and is gone before it reaches the
        /// ticket; the seventh beam breathes, the dust in the others catches the light in turn, the footlights
        /// run from left to right, and a sheen crosses the ticket.
        /// </summary>
        private static void SeventhLightMotion(VectorMesh m, float time)
        {
            var stage = new Point(0f, -0.22f);
            float breath = 0.5f + 0.5f * (float)Math.Sin(time * 1.5f);
            m.Beam(stage, new Point(0f, 0.5f), 0.05f, 0.26f, _white.With(0.3f * breath), _white.With(0.14f * breath));
            for (int i = 0; i < _seven.Length; i++)
            {
                if (i == 3) continue;
                float flash = Spark(VectorMesh.Cycle(time + i * 0.61f, 3.7f));
                if (flash <= 0f) continue;
                Point speck = Point.Polar(PI * 0.5f + (3 - i) * 0.33f + 0.08f, 0.3f + 0.06f * (i % 3)) + stage;
                m.Sparkle(speck.X, speck.Y, 0.034f * flash, 0.034f * flash, Ink.Lerp(_seven[i], _white, 0.6f).With(flash));
            }

            for (int i = 0; i < _confetti.Length; i += 3)
            {
                int piece = i / 3;
                // From above the rim down to just over the ticket, in sight only between the two.
                float fall = VectorMesh.Cycle(time * 0.085f + (0.47f - _confetti[i + 1]) * 2f + piece * 0.07f, 1f);
                float seen = VectorMesh.Smooth(0f, 0.14f, fall) * (1f - VectorMesh.Smooth(0.74f, 0.96f, fall));
                if (seen <= 0f) continue;
                var middle = new Point(_confetti[i] + 0.03f * (float)Math.Sin(time * 1.1f + piece * 2.1f), 0.47f - 0.5f * fall);
                float tilt = _confetti[i + 2] + time * (0.5f + 0.13f * piece) * (piece % 2 == 0 ? 1f : -1f);
                // It turns over as it falls: edge on, then flat again.
                float flat = 0.3f + 0.7f * Math.Abs((float)Math.Cos(time * 1.7f + piece * 1.3f));
                Point along = Point.Polar(tilt, 0.02f);
                Point across = Point.Polar(tilt + PI * 0.5f, 0.009f * flat);
                Ink paper = _seven[piece < 3 ? piece : piece + 1].Fade(seen);
                m.Quad(middle - along - across, middle + along - across, middle + along + across, middle - along + across, paper);
            }

            for (int i = 0; i < _seven.Length; i++)
            {
                float flash = Spark(VectorMesh.Cycle(time - i * 0.2f, 3.1f));
                if (flash <= 0f) continue;
                float x = (i - 3) * 0.07f;
                m.Glow(x, -0.41f, 0.085f, 0.06f, _seven[i].With(0.8f * flash));
                m.Dot(x, -0.41f, 0.016f, _white.With(flash));
            }

            // The sheen: over the ticket only, faint where it comes on and goes off at the bites.
            float sweep = VectorMesh.Cycle(time, 4.6f) / 0.3f;
            if (sweep < 1f)
            {
                float x = VectorMesh.Mix(-0.24f, 0.24f, sweep);
                Ink sheen = _white.With(0.55f * (float)Math.Sin(sweep * PI));
                var middle = new Point(x, -0.2f);
                m.Beam(middle, new Point(x + 0.03f, -0.085f), 0.09f, 0.09f, sheen, sheen.Clear());
                m.Beam(middle, new Point(x - 0.03f, -0.315f), 0.09f, 0.09f, sheen, sheen.Clear());
            }

            m.Sparkle(0f, -0.075f, 0.07f + 0.035f * breath, 0.03f + 0.014f * breath, _white.With(0.55f * breath));
        }

        /// <summary>
        /// The thin line printed <paramref name="inset"/> inside the edge of 第七束光's ticket, its bites taken out
        /// of both ends round the same middles as the edge's, only wider.
        /// </summary>
        private static void TicketInnerLine(VectorMesh m, float halfWidth, float halfHeight, float bite, float inset)
        {
            float radius = bite + inset;
            // Where the wider bite meets the line's ends.
            float meet = (float)Math.Acos(inset / radius);
            float x = halfWidth - inset;
            float y = halfHeight - inset;
            Path line = m.NewPath();
            line.Arc(-halfWidth, 0f, radius, radius, -meet, meet, 8);
            line.Add(-x, y);
            line.Add(x, y);
            line.Arc(halfWidth, 0f, radius, radius, PI - meet, PI + meet, 8);
            line.Add(x, -y);
            line.Add(-x, -y);
            m.Stroke(line, true, 0.008f, _gold.With(0.6f));
        }

        /// <summary>
        /// 终止双线: the last chord before the final barline, on a gold staff in a dark hall. The staff is pinned
        /// to the barline with a bead on each line, the chord is held under a fermata and dies away over a hairpin
        /// below the staff; each note has a shaded side, and there is a little starlight in the hall.
        /// </summary>
        private static void FinalBarline(VectorMesh m, Tones t)
        {
            Ink hall = Ink.Of(50, 18, 38);
            Backdrop(m, hall, Ink.Of(18, 22, 54));
            m.Glow(0.1f, 0f, 0.42f, 0.42f, t.Color.With(0.3f));
            Specks(m, 16, 0.3f, 0.47f, _white.With(0.5f));
            m.Glow(0.18f, 0f, 0.15f, 0.32f, _gold.With(0.2f));
            for (int i = 0; i < 5; i++)
            {
                float y = (2 - i) * 0.105f;
                m.Line(-0.42f, y, 0.25f, y, 0.014f, _gold.With(0.1f), _gold.With(0.8f));
            }

            // The hairpin under the staff: the chord dying away.
            Path hairpin = m.NewPath();
            hairpin.Add(-0.27f, -0.283f);
            hairpin.Add(0.02f, -0.315f);
            hairpin.Add(-0.27f, -0.347f);
            m.Stroke(hairpin, false, 0.009f, _gold.With(0.65f));

            m.Line(0.13f, 0.225f, 0.13f, -0.225f, 0.026f, _gold);
            m.Line(0.225f, 0.225f, 0.225f, -0.225f, 0.075f, _white);
            for (int i = 0; i < 5; i++) m.Dot(0.13f, (2 - i) * 0.105f, 0.011f, Ink.Lerp(_gold, _white, 0.7f));
            // The fermata over the two lines.
            m.ArcLine(0.18f, 0.3f, 0.07f, 0f, PI, 0.018f, _gold);
            m.Dot(0.18f, 0.318f, 0.016f, _gold);
            // The chord, each note in a color and a light of its own.
            for (int i = 0; i < _chord.Length; i++) m.Glow(-0.1f, _chord[i], 0.2f, 0.14f, _chordInks[i].With(0.5f));
            m.Line(-0.034f, -0.2f, -0.034f, 0.32f, 0.026f, _white);
            for (int i = 0; i < _chord.Length; i++)
            {
                Ink head = Ink.Lerp(_chordInks[i], _white, 0.15f);
                m.Ellipse(-0.1f, _chord[i], 0.074f, 0.054f, 0.38f, Ink.Lerp(head, hall, 0.3f));
                m.Ellipse(-0.106f, _chord[i] + 0.007f, 0.066f, 0.045f, 0.38f, head);
                m.Ellipse(-0.118f, _chord[i] + 0.016f, 0.026f, 0.014f, 0.38f, _white.With(0.75f));
            }

            m.Diamond(-0.28f, 0.05f, 0.028f, _rose.Fade(0.8f), default);
            m.Diamond(-0.28f, -0.16f, 0.02f, _cyan.Fade(0.6f), default);
            m.Sparkle(0.36f, 0.13f, 0.03f, 0.03f, _white.With(0.8f));
            m.Diamond(0.37f, -0.12f, 0.018f, _gold.Fade(0.7f), default);
        }

        /// <summary>
        /// 终止双线 in motion: the chord rings. Its notes light up one after another, rings of sound go out from it
        /// to the left, a light runs along each line of the staff into the barline, which glows as they arrive, and
        /// the stars glint in turn.
        /// </summary>
        private static void FinalBarlineMotion(VectorMesh m, float time)
        {
            for (int ring = 0; ring < 3; ring++)
            {
                float reach = VectorMesh.Cycle(time * 0.36f + ring / 3f, 1f);
                float seen = (float)Math.Sin(reach * PI);
                m.ArcLine(-0.1f, -0.0525f, 0.19f + 0.24f * reach, PI * 0.74f, PI * 1.26f, 0.012f, _cream.With(0.5f * seen * seen));
            }

            Ink light = Ink.Lerp(_gold, _white, 0.6f);
            for (int i = 0; i < 5; i++)
            {
                float run = VectorMesh.Cycle(time + i * 0.16f, 3.4f) / 0.45f;
                if (run >= 1f) continue;
                float y = (i - 2) * 0.105f;
                float x = VectorMesh.Mix(-0.42f, 0.13f, run);
                m.Line(Math.Max(-0.42f, x - 0.16f), y, x, y, 0.014f, light.With(0f), light.With(VectorMesh.Smooth(0f, 0.2f, run)));
            }

            float arrive = Spark(VectorMesh.Cycle(time - 1.3f, 3.4f));
            if (arrive > 0f)
            {
                m.Glow(0.18f, 0f, 0.2f, 0.36f, _gold.With(0.3f * arrive));
                m.Line(0.13f, 0.225f, 0.13f, -0.225f, 0.026f, _white.With(0.7f * arrive));
            }

            for (int i = 0; i < _chord.Length; i++)
            {
                float swell = 0.5f + 0.5f * (float)Math.Sin(time * 1.85f + i * 1.1f);
                m.Glow(-0.1f, _chord[i], 0.17f + 0.07f * swell, 0.12f + 0.05f * swell, Ink.Lerp(_chordInks[i], _white, 0.25f).With(0.34f * swell));
            }

            for (int i = 0; i < _barlineGlints.Length; i += 2)
            {
                float flash = Spark(VectorMesh.Cycle(time + i * 0.65f, 4.2f));
                if (flash <= 0f) continue;
                m.Sparkle(_barlineGlints[i], _barlineGlints[i + 1], 0.05f * flash, 0.05f * flash, _white.With(flash));
            }
        }

        // ---------------------------------------------------------------- parts

        /// <summary>
        /// A sky of the avatar's own over the whole disc, from <paramref name="bottom"/> up to
        /// <paramref name="top"/>, in place of the disc's wash of the avatar's color. Only the rim keeps that color.
        /// </summary>
        private static void Backdrop(VectorMesh m, Ink bottom, Ink top)
        {
            Path disc = m.NewPath();
            disc.Arc(0f, 0f, 0.5f, 0.5f, 0f, TAU, 64, false);
            m.Fill(disc, default, new VectorMesh.Rise(bottom, top, -0.5f, 0.5f));
        }

        /// <summary>The five colors of 白昼折光 along a stroke, red to violet, fading in from <c>alpha0</c>.</summary>
        private readonly struct Rainbow : VectorMesh.IShade
        {
            private readonly float _alpha0;
            private readonly float _alpha1;

            internal Rainbow(float alpha0, float alpha1)
            {
                _alpha0 = alpha0;
                _alpha1 = alpha1;
            }

            public Ink At(Point point, float along) => Five(along).With(VectorMesh.Mix(_alpha0, _alpha1, along));
        }

        /// <summary>
        /// <paramref name="count"/> specks of starlight between <paramref name="inner"/> and <paramref name="outer"/>
        /// from the middle, a few larger, spread all round with none in line.
        /// </summary>
        private static void Specks(VectorMesh m, int count, float inner, float outer, Ink ink)
        {
            for (int i = 0; i < count; i++)
            {
                // Round by the golden angle and out by the golden ratio, so no two fall in a row.
                float share = i * 0.618034f;
                share -= (float)Math.Floor(share);
                Point at = Point.Polar(i * 2.39996f, inner + (outer - inner) * share);
                m.Dot(at.X, at.Y, i % 3 == 0 ? 0.008f : 0.005f, ink.Fade(i % 2 == 0 ? 1f : 0.6f));
            }
        }

        /// <summary>One ink along a stroke, full at its middle and gone at both its ends.</summary>
        private readonly struct Arch : VectorMesh.IShade
        {
            private readonly Ink _ink;

            internal Arch(Ink ink)
            {
                _ink = ink;
            }

            // Never under nothing, as the sine of a whole turn in floats can be.
            public Ink At(Point point, float along) => _ink.Fade(Math.Max(0f, (float)Math.Sin(along * PI)));
        }

        /// <summary>The five colors of 白昼折光 from top to bottom: red at <c>top</c>, violet at <c>bottom</c>.</summary>
        private readonly struct Downward : VectorMesh.IShade
        {
            private readonly float _top;
            private readonly float _bottom;

            internal Downward(float top, float bottom)
            {
                _top = top;
                _bottom = bottom;
            }

            public Ink At(Point point, float along) => Five((_top - point.Y) / (_top - _bottom));
        }

        /// <summary>The five colors of 白昼折光 <paramref name="share"/> of the way from red to violet, each blending into the next.</summary>
        private static Ink Five(float share)
        {
            float at = VectorMesh.Clamp01(share) * (_five.Length - 1);
            int stop = Math.Min((int)at, _five.Length - 2);
            return Ink.Lerp(_five[stop], _five[stop + 1], at - stop);
        }

        /// <summary>An eye's outline, pointed at both ends.</summary>
        private static void Almond(Path path, float half, float tall)
        {
            path.Add(-half, 0f);
            path.Curve(new Point(-half * 0.5f, tall * 1.25f), new Point(half * 0.5f, tall * 1.25f), new Point(half, 0f), 24);
            path.Curve(new Point(half * 0.5f, -tall * 1.25f), new Point(-half * 0.5f, -tall * 1.25f), new Point(-half + 0.001f, 0f), 24);
        }

        /// <summary>The tones of one avatar.</summary>
        private readonly struct Tones
        {
            internal readonly Ink Color;

            /// <summary>Strokes and solid parts, as on the built-in avatars.</summary>
            internal readonly Ink Light;

            /// <summary>Parts in shadow, over the disc.</summary>
            internal readonly Ink Deep;

            internal Tones(Ink color)
            {
                Color = color;
                Light = Ink.Lerp(color, Ink.White(1f), 0.55f);
                Deep = Ink.Lerp(Ink.Of(21, 26, 34), color, 0.3f);
            }
        }
    }
}
