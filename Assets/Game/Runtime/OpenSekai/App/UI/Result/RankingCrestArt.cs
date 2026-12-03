using System;
using System.Collections.Generic;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The Ranking Score crests from 新星 up, grown from the plain 星尘 badge: the same tinted
    /// hexagon, solid outline, fine inner line and center diamond. Up to 银河 each tier adds one
    /// thing in the same flat color: the diamond lights into a star, gains diagonal points and a
    /// ring (see <see cref="Heart"/>), a diamond and then two run out of each flank, and 银河 adds
    /// an outer frame. From 星海 up a tier is told by what it is made of rather than by how much is
    /// on it: the outline thickens into a wide flat band, the star is cut in facets,
    /// and each tier has one thing of its own. 星海 has a diamond on the frame's top and bottom
    /// corners, 天穹 a turning sun of tapered rays and a second inner line, and 寰宇 the ALL PERFECT
    /// prism on its band and star over a dark plaque, with fine lines in white, a diamond on every
    /// corner and a still six-pointed flare through them. 寰宇 is also the one crest that holds a
    /// sky: its plaque is a night with two clouds of the prism and a scatter of stars, its star is
    /// a compass rose of eight points inside a ticked dial, fine needles run out between the
    /// flare's points, and a pair of rings like the brand mark's orbit circles it.
    /// The hexagon shrinks a little up to 银河 and holds that size above it, so every crest fits the
    /// space a badge is given (a caption sits above it and text beside it on most pages).
    ///
    /// The badge moves some parts on its own, so they are separate layers: the rays turn, one flank
    /// is drawn for the badge to mirror and slide out, and the orbit is cut into the half behind the
    /// plaque and the half in front of it.
    ///
    /// Pure math with no Unity types, so it can run off the main thread. Units: the badge's square
    /// is -0.5..0.5 on both axes, y up. Output is RGBA32 with straight alpha, bottom row first
    /// (Unity's texture order).
    /// </summary>
    internal static class RankingCrestArt
    {
        internal enum Layer
        {
            /// <summary>Tapered rays behind everything: 天穹's sun, which the badge turns slowly, and 寰宇's still flare.</summary>
            Rays,

            /// <summary>The far half of the orbits, behind the plaque. 寰宇 only.</summary>
            OrbitBack,

            /// <summary>The row of diamonds out of the right flank; the badge mirrors it for the left. 流星 and up.</summary>
            Side,

            /// <summary>The plaque: frames, corner diamonds, outline, inner line and the heart.</summary>
            Core,

            /// <summary>The near half of the orbits, over the plaque. 寰宇 only.</summary>
            OrbitFront
        }

        /// <summary>The lowest tier drawn here; 星尘 below it keeps the plain badge.</summary>
        internal const int FIRST_TIER = 1;

        internal const int TOP_TIER = 6;

        // The plain badge's proportions, against the badge's size.
        private const float RING_STROKE = 0.045f;

        /// <summary>The outline from 星海 up: a wider flat band.</summary>
        private const float WIDE_STROKE = 0.06f;

        private const float INNER_SCALE = 0.8f;
        private const float INNER_STROKE = 0.02f;
        private const float ROUNDING = 0.035f;

        private const float PI = (float)Math.PI;
        private const float TAU = PI * 2f;

        private static readonly Rgb _white = new Rgb(255, 255, 255);
        private static readonly Rgb _surface = new Rgb(21, 26, 34);

        /// <summary>The ALL PERFECT pill's stops: pink, violet, cyan.</summary>
        private static readonly Rgb[] _prism = { new Rgb(255, 146, 214), new Rgb(186, 158, 255), new Rgb(112, 224, 255) };

        /// <summary>The same prism at full strength, for 寰宇's solid shapes: the pill's stops wash out against a dark plaque.</summary>
        private static readonly Rgb[] _prismDeep = { new Rgb(255, 104, 198), new Rgb(158, 118, 255), new Rgb(58, 204, 255) };

        /// <summary>寰宇's plaque, before its tint: darker than the surface, so the prism stands off it.</summary>
        private static readonly Rgb _night = new Rgb(12, 14, 34);

        /// <summary>
        /// The stars of 寰宇's plaque, in badge units: between the heart's dial and the inner line,
        /// clear of the star's points. The first two are sparkles and glint; the rest are dots.
        /// </summary>
        private static readonly SkyStar[] _skyStars =
        {
            new SkyStar(-0.17f, 0.19f, 0.02f), new SkyStar(0.13f, -0.22f, 0.017f),
            new SkyStar(0.2f, 0.14f, 0.008f), new SkyStar(-0.23f, -0.08f, 0.009f), new SkyStar(0.24f, -0.1f, 0.007f),
            new SkyStar(-0.1f, -0.25f, 0.007f), new SkyStar(0.08f, 0.27f, 0.008f), new SkyStar(-0.25f, 0.07f, 0.006f),
            new SkyStar(0.25f, 0.05f, 0.005f), new SkyStar(-0.07f, 0.26f, 0.005f)
        };

        private static readonly Design[] _designs = BuildDesigns();

        // ---------------------------------------------------------------- what the badge needs to know

        /// <summary>True when <paramref name="tier"/> has a crest; 星尘 keeps the plain badge.</summary>
        internal static bool HasCrest(int tier) => tier >= FIRST_TIER && tier <= TOP_TIER;

        /// <summary>The plaque's size against the badge: 1 fills the badge's square top to bottom.</summary>
        internal static float HexScale(int tier) => Get(tier).HexScale;

        /// <summary>寰宇 strokes run through the ALL PERFECT prism instead of one color.</summary>
        internal static bool IsPrismatic(int tier) => Get(tier).Prismatic;

        /// <summary>Degrees a second the badge turns the rays: 天穹's sun turns, 寰宇's flare stays on the corners.</summary>
        internal static float RaySpeed(int tier) => Get(tier).Flare ? 0f : 5f;

        internal static bool Has(int tier, Layer layer)
        {
            Design design = Get(tier);
            switch (layer)
            {
                case Layer.Rays: return design.Rays > 0;
                case Layer.OrbitBack:
                case Layer.OrbitFront: return design.Orbits.Length > 0;
                case Layer.Side: return design.Side.Length > 0;
                default: return true;
            }
        }

        /// <summary>The rectangle a layer covers, in badge units, and the point it turns around.</summary>
        internal static Box Bounds(int tier, Layer layer)
        {
            Design design = Get(tier);
            switch (layer)
            {
                case Layer.Rays: return new Box(-0.66f, -0.66f, 0.66f, 0.66f, 0f, 0f);
                case Layer.OrbitBack:
                case Layer.OrbitFront: return new Box(-0.7f, -0.4f, 0.7f, 0.4f, 0f, 0f);
                case Layer.Side: return new Box(0.3f, -0.08f, 0.7f, 0.08f, design.SideRoot, 0f);
                default: return new Box(-0.54f, -0.54f, 0.54f, 0.54f, 0f, 0f);
            }
        }

        /// <summary>The orbits a satellite can ride: radii and tilt in badge units and radians.</summary>
        internal static Orbit[] Orbits(int tier) => Get(tier).Orbits;

        /// <summary>
        /// Points worth a twinkle, in badge units: the heart, the corner diamonds and the first
        /// diamond out of each flank. Higher tiers have more.
        /// </summary>
        internal static Point[] Glints(int tier)
        {
            Design design = Get(tier);
            var points = new List<Point>();
            float s = design.HexScale;
            points.Add(new Point(0.13f * s, 0.12f * s));
            if (design.Studs > 0)
            {
                float radius = design.FrameRadius;
                points.Add(new Point(0f, -radius));
                points.Add(design.Studs >= 6 ? new Point(-radius * 0.866f, radius * 0.5f) : new Point(0f, radius));
            }

            if (design.Side.Length > 0)
            {
                float first = design.SideRoot + design.Side[0].Offset;
                points.Add(new Point(first, 0f));
                points.Add(new Point(-first, 0f));
            }

            if (design.Sky)
            {
                // The two largest stars of the plaque's sky.
                points.Add(new Point(_skyStars[0].X, _skyStars[0].Y));
                points.Add(new Point(_skyStars[1].X, _skyStars[1].Y));
            }

            return points.ToArray();
        }

        /// <summary>
        /// Renders one layer of a tier's crest in <paramref name="color"/> (the tier's color) at
        /// <paramref name="pixelsPerUnit"/> pixels per badge width; <see cref="Bounds"/> says how
        /// much of the badge it covers.
        /// </summary>
        internal static byte[] Render(int tier, Layer layer, Rgb color, float pixelsPerUnit, out int width, out int height)
        {
            Design design = Get(tier);
            var ink = new Ink(design, color);
            Box box = Bounds(tier, layer);
            width = Math.Max(2, (int)Math.Ceiling(box.Width * pixelsPerUnit));
            height = Math.Max(2, (int)Math.Ceiling(box.Height * pixelsPerUnit));
            float pixel = box.Width / width;
            float pixelY = box.Height / height;
            var pixels = new byte[width * height * 4];
            for (int row = 0; row < height; row++)
            {
                float y = box.Y0 + (row + 0.5f) * pixelY;
                for (int column = 0; column < width; column++)
                {
                    float x = box.X0 + (column + 0.5f) * pixel;
                    Paint paint;
                    switch (layer)
                    {
                        case Layer.Rays: paint = Rays(design, ink, x, y, pixel); break;
                        case Layer.OrbitBack: paint = OrbitLines(design, ink, x, y, pixel, false); break;
                        case Layer.OrbitFront: paint = OrbitLines(design, ink, x, y, pixel, true); break;
                        case Layer.Side: paint = Side(design, ink, x, y, pixel); break;
                        default: paint = Core(design, ink, x, y, pixel); break;
                    }

                    paint.Write(pixels, (row * width + column) * 4);
                }
            }

            return pixels;
        }

        /// <summary>A soft white four-pointed sparkle filling a square, for glints and twinkling stars.</summary>
        internal static byte[] RenderSparkle(int size)
        {
            var pixels = new byte[size * size * 4];
            float pixel = 1f / size;
            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    float x = (column + 0.5f) * pixel - 0.5f;
                    float y = (row + 0.5f) * pixel - 0.5f;
                    float r = Length(x, y);
                    float spikes = Cover(Star4(x, y, 0.48f, 1f), pixel * 2f) * Smooth(0.5f, 0.1f, r);
                    float core = Gauss(r, 0.07f);
                    float glow = Gauss(r, 0.2f) * 0.3f;
                    Paint.Of(_white, Math.Max(spikes, Math.Max(core, glow))).Write(pixels, (row * size + column) * 4);
                }
            }

            return pixels;
        }

        /// <summary>
        /// The ALL PERFECT prism, pink through violet to cyan. Positions past 1 come back down, so
        /// a prism running round a closed stroke has no seam.
        /// </summary>
        internal static Rgb Prism(float position) => Prism(_prism, position);

        /// <summary>The prism 寰宇's band, star and orbit are drawn in: <see cref="Prism(float)"/> at full strength.</summary>
        internal static Rgb DeepPrism(float position) => Prism(_prismDeep, position);

        private static Rgb Prism(Rgb[] stops, float position)
        {
            float wrapped = position - (float)Math.Floor(position);
            float t = 1f - Math.Abs(wrapped * 2f - 1f);
            float scaled = t * (stops.Length - 1);
            int stop = Math.Min((int)scaled, stops.Length - 2);
            return Rgb.Lerp(stops[stop], stops[stop + 1], scaled - stop);
        }

        private static Design Get(int tier) => _designs[Math.Max(FIRST_TIER, Math.Min(TOP_TIER, tier))];

        // ---------------------------------------------------------------- the designs

        private static Design[] BuildDesigns()
        {
            var designs = new Design[TOP_TIER + 1];
            designs[1] = new Design(1, 1f);
            designs[2] = new Design(2, 0.92f)
            {
                Side = new[] { new SideDiamond(0.075f, 0.034f) }, SideReach = 0.12f
            };
            designs[3] = new Design(3, 0.88f)
            {
                Frames = 1,
                Side = new[] { new SideDiamond(0.08f, 0.036f), new SideDiamond(0.15f, 0.024f) }, SideReach = 0.19f
            };
            // From here up the plaque holds 银河's size and no tier carries more than two flank diamonds.
            designs[4] = new Design(4, 0.88f)
            {
                Frames = 1, Studs = 2, Faceted = true,
                Side = new[] { new SideDiamond(0.085f, 0.044f), new SideDiamond(0.165f, 0.026f) }, SideReach = 0.2f
            };
            designs[5] = new Design(5, 0.88f)
            {
                Frames = 1, Studs = 2, Faceted = true, Rays = 12, DoubleLine = true,
                Side = new[] { new SideDiamond(0.085f, 0.044f), new SideDiamond(0.165f, 0.026f) }, SideReach = 0.2f
            };
            designs[6] = new Design(6, 0.88f)
            {
                Frames = 1, Studs = 6, Faceted = true, Rays = 12, Flare = true, DoubleLine = true, Prismatic = true,
                Sky = true, Compass = true,
                // A pair of rings in one plane: the brand mark's orbit, and a finer one inside it.
                Orbits = new[] { new Orbit(0.64f, 0.15f, -0.24f), new Orbit(0.55f, 0.112f, -0.24f) },
                Side = new[] { new SideDiamond(0.085f, 0.044f) }, SideReach = 0.13f
            };
            return designs;
        }

        // ---------------------------------------------------------------- core: frames, plaque, emblem

        private static Paint Core(Design d, Ink ink, float x, float y, float pixel)
        {
            float s = d.HexScale;
            float radius = d.Radius;
            float hex = Hexagon(x, y, radius, ROUNDING * s);
            if (d.Frames == 0 && hex > pixel)
            {
                return default;
            }

            float angle = (float)Math.Atan2(y, x);
            Paint paint = default;
            if (d.Frames > 0 && hex > -pixel)
            {
                paint = Frames(d, ink, x, y, angle, pixel);
            }

            if (hex > pixel)
            {
                return paint;
            }

            // The plain badge's plaque: a tinted fill with a solid outline, and a fine line at four fifths.
            float r = Length(x, y);
            Rgb fill = Rgb.Add(ink.Fill, ink.Glow, 0.16f * Gauss(r, 0.3f * s));
            if (d.Sky)
            {
                fill = Clouds(fill, x, y, s);
            }

            paint = paint.Over(Paint.Of(fill, Cover(hex, pixel)));
            float inner = Hexagon(x, y, radius * INNER_SCALE, ROUNDING * s * INNER_SCALE);
            if (d.Sky && inner < 0f)
            {
                paint = paint.Over(Stars(ink, x, y, pixel));
            }

            float innerLine = Math.Max(inner, -inner - INNER_STROKE * s);
            paint = paint.Over(Paint.Of(ink.Line, Cover(innerLine, pixel) * 0.36f));
            float stroke = d.RingStroke * s;
            if (d.DoubleLine)
            {
                // Midway between the inner line and the band.
                float between = d.Faceted ? 0.83f : 0.86f;
                float second = Hexagon(x, y, radius * between, ROUNDING * s * between);
                paint = paint.Over(Paint.Of(ink.Line, Cover(Math.Abs(second) - 0.004f * s, pixel) * 0.28f));
            }

            if (-hex > stroke + pixel)
            {
                paint = paint.Over(Heart(d, ink, x, y, angle, pixel));
            }

            float ring = Math.Max(hex, -hex - stroke);
            paint = paint.Over(Paint.Of(ink.Stroke(angle), Cover(ring, pixel)));
            return paint;
        }

        /// <summary>寰宇's night: a cloud of the prism's pink low on the left and one of its cyan high on the right.</summary>
        private static Rgb Clouds(Rgb fill, float x, float y, float s)
        {
            fill = Rgb.Add(fill, _prismDeep[0], 0.2f * Gauss(Length(x + 0.17f * s, y + 0.15f * s), 0.19f * s));
            return Rgb.Add(fill, _prismDeep[2], 0.17f * Gauss(Length(x - 0.18f * s, y - 0.14f * s), 0.19f * s));
        }

        /// <summary>The stars of 寰宇's night: white dots with a pale halo, the first two four-pointed.</summary>
        private static Paint Stars(Ink ink, float x, float y, float pixel)
        {
            Paint paint = default;
            for (int i = 0; i < _skyStars.Length; i++)
            {
                SkyStar star = _skyStars[i];
                float dx = x - star.X;
                float dy = y - star.Y;
                float reach = star.Size * 3f;
                if (Math.Abs(dx) > reach || Math.Abs(dy) > reach)
                {
                    continue;
                }

                float r = Length(dx, dy);
                paint = paint.Over(Paint.Of(ink.Line, 0.4f * Gauss(r, star.Size * 1.4f)));
                float shape = i < 2 ? Star4(dx, dy, star.Size, 1f) : r - star.Size;
                paint = paint.Over(Paint.Of(_white, Cover(shape, pixel) * (i < 2 ? 0.95f : 0.8f)));
            }

            return paint;
        }

        /// <summary>
        /// A four-pointed star cut like a compass rose: each point is split down its middle, one
        /// half in <paramref name="color"/> and the other lighter.
        /// </summary>
        private static Rgb Facet(Rgb color, float x, float y, float pixel)
        {
            float toAxis = Math.Min(Math.Abs(x), Math.Abs(y));
            float lit = Clamp01(0.5f + (x * y > 0f ? toAxis : -toAxis) / pixel);
            return Rgb.Lerp(color, _white, 0.55f * lit);
        }

        /// <summary>The outer frame line(s) and their corner diamonds, around the plaque.</summary>
        private static Paint Frames(Design d, Ink ink, float x, float y, float angle, float pixel)
        {
            float s = d.HexScale;
            float frame = d.FrameRadius;
            Paint paint = default;
            for (int i = 0; i < d.Frames; i++)
            {
                float radius = frame + i * 0.032f * s;
                float line = Math.Abs(Hexagon(x, y, radius, ROUNDING * s)) - (i == 0 ? 0.007f : 0.004f) * s;
                paint = paint.Over(Paint.Of(ink.Line, Cover(line, pixel) * (i == 0 ? 0.75f : 0.5f)));
            }

            if (d.Studs == 0)
            {
                return paint;
            }

            // Only the nearest studded corner can be under the pixel: from the top, every corner or every third.
            float between = TAU / d.Studs;
            float corner = (float)Math.Round((angle - PI * 0.5f) / between) * between + PI * 0.5f;
            float cx = x - (float)Math.Cos(corner) * frame;
            float cy = y - (float)Math.Sin(corner) * frame;
            return paint.Over(Diamond(ink, cx, cy, 0.036f * s, pixel, corner));
        }

        /// <summary>A flat diamond in the tier's color with a light heart, as on the plain badge but brighter.</summary>
        private static Paint Diamond(Ink ink, float x, float y, float size, float pixel, float hue)
        {
            float distance = (Math.Abs(x) + Math.Abs(y) - size) * 0.7071f;
            if (distance > pixel)
            {
                return default;
            }

            float heart = (Math.Abs(x) + Math.Abs(y) - size * 0.42f) * 0.7071f;
            Rgb color = Rgb.Lerp(ink.Stroke(hue), ink.Light, Cover(heart, pixel));
            return Paint.Of(color, Cover(distance, pixel));
        }

        // ---------------------------------------------------------------- the heart

        /// <summary>
        /// The plain badge's diamond, grown one step per tier up to 银河: 新星 lights a four-pointed
        /// star behind it, 流星 adds short diagonal points and 银河 a ring round the star. From 星海
        /// up nothing more is added: the star is larger and cut in facets. 寰宇's runs the prism, and
        /// is a compass rose: the diagonal points grow to a second faceted star, inside a ticked dial.
        /// </summary>
        private static Paint Heart(Design d, Ink ink, float x, float y, float angle, float pixel)
        {
            float s = d.HexScale;
            int tier = d.Tier;
            float r = Length(x, y);
            // No brighter above 银河: more glow only blurs the crest.
            Paint paint = Paint.Of(ink.Glow, (0.3f + 0.04f * Math.Min(tier, 3)) * Gauss(r, 0.15f * s));

            if (tier >= 3)
            {
                float ring = Math.Abs(r - 0.15f * s) - 0.006f * s;
                paint = paint.Over(Paint.Of(ink.Line, Cover(ring, pixel) * 0.8f));
            }

            if (d.Compass)
            {
                // A dial round the ring: a second fine circle, and ticks between the two wherever no point of the rose crosses.
                float outer = Math.Abs(r - 0.205f * s) - 0.004f * s;
                paint = paint.Over(Paint.Of(ink.Line, Cover(outer, pixel) * 0.5f));
                float step = TAU / 24f;
                float index = (float)Math.Round(angle / step);
                if ((((int)index % 3) + 3) % 3 != 0)
                {
                    float across = Math.Abs(angle - index * step) * r - 0.004f * s;
                    float along = Math.Abs(r - 0.18f * s) - 0.013f * s;
                    paint = paint.Over(Paint.Of(ink.Line, Cover(Math.Max(across, along), pixel) * 0.7f));
                }
            }

            if (tier >= 2)
            {
                Rotate(x, y, PI * 0.25f, out float rx, out float ry);
                if (d.Compass)
                {
                    // The diagonal points grow into the rose's second four, cut in facets like the first.
                    Rgb rose = Facet(ink.Stroke(angle + 1f), rx, ry, pixel);
                    paint = paint.Over(Paint.Of(rose, Cover(Star4(rx, ry, 0.175f * s, 1.1f), pixel) * 0.92f));
                }
                else
                {
                    paint = paint.Over(Paint.Of(ink.Stroke(angle + 1f), Cover(Star4(rx, ry, 0.12f * s, 1.1f), pixel) * 0.6f));
                }
            }

            float star = (d.Faceted ? 0.25f : 0.22f) * s;
            Rgb color = d.Faceted ? Facet(ink.Stroke(angle), x, y, pixel) : ink.Stroke(angle);
            paint = paint.Over(Paint.Of(color, Cover(Star4(x, y, star, 1.12f), pixel)));
            return paint.Over(Diamond(ink, x, y, 0.07f * s, pixel, angle));
        }

        // ---------------------------------------------------------------- flanks

        /// <summary>
        /// Out of the right flank: a fine line fading outward with a row of diamonds on it, the
        /// nearest largest, like the plain badge's diamond carried outside the plaque.
        /// </summary>
        private static Paint Side(Design d, Ink ink, float x, float y, float pixel)
        {
            float along = x - d.SideRoot;
            float line = Math.Abs(y) - 0.0045f;
            float fade = Smooth(d.SideReach, d.SideReach * 0.55f, along) * Smooth(-0.01f, 0.02f, along);
            Paint paint = Paint.Of(ink.Line, Cover(line, pixel) * fade * 0.8f);
            for (int i = 0; i < d.Side.Length; i++)
            {
                SideDiamond diamond = d.Side[i];
                paint = paint.Over(Diamond(ink, along - diamond.Offset, y, diamond.Size, pixel, 1.2f + i * 1.1f));
            }

            return paint;
        }

        // ---------------------------------------------------------------- rays and orbits

        /// <summary>
        /// Solid rays from behind the plaque, each tapering to a point and cut down its middle like
        /// the heart's star. 天穹's sun has long and short in turn; 寰宇's flare has one through
        /// every corner, the top and bottom ones longest, and a fine needle between each pair.
        /// </summary>
        private static Paint Rays(Design d, Ink ink, float x, float y, float pixel)
        {
            // Where a ray is at its full width: under the plaque for the sun, and at the frame's corners for the flare,
            // which shows only past them.
            float root = d.Flare ? 0.44f : 0.34f;
            float r = Length(x, y);
            if (r < 0.3f || r > 0.66f)
            {
                return default;
            }

            float angle = (float)Math.Atan2(y, x) - PI * 0.5f;
            float step = TAU / d.Rays;
            float index = (float)Math.Round(angle / step);
            float across = (angle - index * step) * r;
            int place = (((int)index % d.Rays) + d.Rays) % d.Rays;
            // The flare's twelve: top and bottom, the four other corners, and a needle through the middle of each side.
            bool isLong = d.Flare ? place % 6 == 0 : place % 2 == 0;
            bool isNeedle = d.Flare && place % 2 != 0;
            float reach = isLong ? 0.64f : isNeedle ? 0.535f : d.Flare ? 0.6f : 0.55f;
            float half = (isLong ? 0.036f : isNeedle ? 0.013f : 0.026f) * Clamp01((reach - r) / (reach - root));
            float lit = Clamp01(0.5f + across / pixel);
            Rgb color = Rgb.Lerp(ink.Stroke(angle + PI * 0.5f), _white, 0.5f * lit);
            // Past the tip the width is nothing, which on its own would still half cover the middle line.
            float wedge = Math.Max(Math.Abs(across) - half, r - reach);
            return Paint.Of(color, Cover(wedge, pixel) * (isLong ? 0.95f : isNeedle ? 0.8f : 0.7f));
        }

        /// <summary>The orbit lines, cut into the half behind the plaque and the half in front.</summary>
        private static Paint OrbitLines(Design d, Ink ink, float x, float y, float pixel, bool front)
        {
            Paint paint = default;
            for (int i = 0; i < d.Orbits.Length; i++)
            {
                Orbit orbit = d.Orbits[i];
                Rotate(x, y, orbit.Tilt, out float u, out float v);
                float line = Math.Abs(Ellipse(u, v, orbit.RadiusX, orbit.RadiusY)) - (i == 0 ? 0.009f : 0.006f);
                if (line > pixel)
                {
                    continue;
                }

                float near = Smooth(pixel, -pixel, v);
                float share = front ? near : 1f - near;
                float hue = (float)Math.Atan2(v / orbit.RadiusY, u / orbit.RadiusX);
                paint = paint.Over(Paint.Of(ink.Stroke(hue + i), Cover(line, pixel) * share * (i == 0 ? 0.95f : 0.65f)));
            }

            return paint;
        }

        // ---------------------------------------------------------------- shapes

        /// <summary>Signed distance to a pointy-top hexagon of the given circumradius with rounded corners.</summary>
        private static float Hexagon(float x, float y, float radius, float rounding)
        {
            const float KX = -0.8660254f;
            const float KY = 0.5f;
            const float KZ = 0.57735027f;
            float inradius = radius * 0.8660254f - rounding;
            float px = Math.Abs(y);
            float py = Math.Abs(x);
            float fold = 2f * Math.Min(KX * px + KY * py, 0f);
            px -= fold * KX;
            py -= fold * KY;
            px -= Clamp(px, -KZ * inradius, KZ * inradius);
            py -= inradius;
            return (float)Math.Sqrt(px * px + py * py) * Math.Sign(py) - rounding;
        }

        /// <summary>
        /// A four-pointed sparkle with curved sides, points up, down and sideways: a square with a
        /// circle cut from each corner. <paramref name="fullness"/> 1 gives slim points; more fattens the waist.
        /// </summary>
        private static float Star4(float x, float y, float radius, float fullness)
        {
            float qx = Math.Abs(x);
            float qy = Math.Abs(y);
            float box = Math.Max(qx, qy) - radius;
            float center = radius * fullness;
            float bite = (float)Math.Sqrt((radius - center) * (radius - center) + center * center);
            return Math.Max(box, bite - Length(qx - center, qy - center));
        }

        /// <summary>Approximate signed distance to an axis-aligned ellipse; close enough for thin lines.</summary>
        private static float Ellipse(float x, float y, float rx, float ry)
        {
            float k0 = Length(x / rx, y / ry);
            float k1 = Length(x / (rx * rx), y / (ry * ry));
            return k1 <= 0f ? -Math.Min(rx, ry) : k0 * (k0 - 1f) / k1;
        }

        // ---------------------------------------------------------------- helpers

        private static void Rotate(float x, float y, float angle, out float u, out float v)
        {
            float cos = (float)Math.Cos(angle);
            float sin = (float)Math.Sin(angle);
            u = x * cos + y * sin;
            v = -x * sin + y * cos;
        }

        private static float Cover(float distance, float pixel) => Clamp01(0.5f - distance / pixel);

        private static float Gauss(float distance, float width) => (float)Math.Exp(-(distance * distance) / (width * width));

        private static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        private static float Smooth(float edge0, float edge1, float x)
        {
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;

        private static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;

        // ---------------------------------------------------------------- types

        /// <summary>A layer's rectangle in badge units and the point it turns around.</summary>
        internal readonly struct Box
        {
            internal readonly float X0;
            internal readonly float Y0;
            internal readonly float X1;
            internal readonly float Y1;
            internal readonly float PivotX;
            internal readonly float PivotY;

            internal Box(float x0, float y0, float x1, float y1, float pivotX, float pivotY)
            {
                X0 = x0;
                Y0 = y0;
                X1 = x1;
                Y1 = y1;
                PivotX = pivotX;
                PivotY = pivotY;
            }

            internal float Width => X1 - X0;
            internal float Height => Y1 - Y0;
        }

        internal readonly struct Point
        {
            internal readonly float X;
            internal readonly float Y;

            internal Point(float x, float y)
            {
                X = x;
                Y = y;
            }
        }

        /// <summary>A tilted ellipse around the badge, in badge units; <see cref="Tilt"/> is in radians, counterclockwise.</summary>
        internal readonly struct Orbit
        {
            internal readonly float RadiusX;
            internal readonly float RadiusY;
            internal readonly float Tilt;

            internal Orbit(float radiusX, float radiusY, float tilt)
            {
                RadiusX = radiusX;
                RadiusY = radiusY;
                Tilt = tilt;
            }

            /// <summary>The point at <paramref name="angle"/> round the orbit; its far half has y above the orbit's center line.</summary>
            internal Point At(float angle)
            {
                float u = (float)Math.Cos(angle) * RadiusX;
                float v = (float)Math.Sin(angle) * RadiusY;
                float cos = (float)Math.Cos(Tilt);
                float sin = (float)Math.Sin(Tilt);
                return new Point(u * cos - v * sin, u * sin + v * cos);
            }
        }

        /// <summary>Color in 0..1 sRGB components.</summary>
        internal readonly struct Rgb
        {
            internal readonly float R;
            internal readonly float G;
            internal readonly float B;

            internal Rgb(float r, float g, float b)
            {
                R = r;
                G = g;
                B = b;
            }

            internal Rgb(int r, int g, int b) : this(r / 255f, g / 255f, b / 255f)
            {
            }

            internal static Rgb Lerp(Rgb a, Rgb b, float t) =>
                new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

            internal static Rgb Add(Rgb a, Rgb light, float amount) =>
                new Rgb(a.R + light.R * amount, a.G + light.G * amount, a.B + light.B * amount);
        }

        /// <summary>The colors one crest is drawn in, from the tier's color.</summary>
        private readonly struct Ink
        {
            private readonly bool _prismatic;

            /// <summary>The tier's color.</summary>
            internal readonly Rgb Base;

            /// <summary>Hearts of diamonds and stars.</summary>
            internal readonly Rgb Light;

            /// <summary>Fine lines: the tier's color, or for 寰宇 a pale violet, as a thin line cannot carry the prism.</summary>
            internal readonly Rgb Line;

            /// <summary>The plaque, as on the plain badge: the surface with a fifth of the color. 寰宇's is darker.</summary>
            internal readonly Rgb Fill;

            internal readonly Rgb Glow;

            internal Ink(Design design, Rgb color)
            {
                _prismatic = design.Prismatic;
                Rgb tone = _prismatic ? _prism[1] : color;
                Base = color;
                Light = Rgb.Lerp(color, _white, 0.65f);
                Line = _prismatic ? Rgb.Lerp(tone, _white, 0.4f) : color;
                Fill = _prismatic ? Rgb.Lerp(_night, tone, 0.14f) : Rgb.Lerp(_surface, tone, 0.22f);
                Glow = tone;
            }

            /// <summary>A solid shape's color; 寰宇's runs round the prism with <paramref name="angle"/> (radians).</summary>
            internal Rgb Stroke(float angle) => _prismatic ? DeepPrism(angle / TAU) : Base;
        }

        /// <summary>Premultiplied color, composited front over back.</summary>
        private readonly struct Paint
        {
            private readonly float _r;
            private readonly float _g;
            private readonly float _b;
            internal readonly float A;

            private Paint(float r, float g, float b, float a)
            {
                _r = r;
                _g = g;
                _b = b;
                A = a;
            }

            internal static Paint Of(Rgb color, float alpha)
            {
                alpha = Clamp01(alpha);
                return new Paint(color.R * alpha, color.G * alpha, color.B * alpha, alpha);
            }

            /// <summary>This paint with <paramref name="top"/> laid over it.</summary>
            internal Paint Over(Paint top)
            {
                if (top.A <= 0f)
                {
                    return this;
                }

                float keep = 1f - top.A;
                return new Paint(top._r + _r * keep, top._g + _g * keep, top._b + _b * keep, top.A + A * keep);
            }

            internal void Write(byte[] target, int offset)
            {
                if (A <= 0f)
                {
                    return;
                }

                target[offset] = ToByte(_r / A);
                target[offset + 1] = ToByte(_g / A);
                target[offset + 2] = ToByte(_b / A);
                target[offset + 3] = ToByte(A);
            }

            private static byte ToByte(float value)
            {
                int scaled = (int)(value * 255f + 0.5f);
                return (byte)(scaled < 0 ? 0 : scaled > 255 ? 255 : scaled);
            }
        }

        /// <summary>One diamond in a flank's row: how far out from the plaque's side, and its size.</summary>
        private readonly struct SideDiamond
        {
            internal readonly float Offset;
            internal readonly float Size;

            internal SideDiamond(float offset, float size)
            {
                Offset = offset;
                Size = size;
            }
        }

        /// <summary>One star of 寰宇's plaque: where it is in badge units, and its radius.</summary>
        private readonly struct SkyStar
        {
            internal readonly float X;
            internal readonly float Y;
            internal readonly float Size;

            internal SkyStar(float x, float y, float size)
            {
                X = x;
                Y = y;
                Size = size;
            }
        }

        private sealed class Design
        {
            internal readonly int Tier;
            internal readonly float HexScale;
            internal int Frames;

            /// <summary>Diamonds on the frame's corners, evenly round from the top: 2 or 6.</summary>
            internal int Studs;

            /// <summary>The outline is a wide flat band and the heart's star is cut in facets.</summary>
            internal bool Faceted;

            internal bool DoubleLine;
            internal int Rays;

            /// <summary>The rays are a still flare through the corners rather than a turning sun.</summary>
            internal bool Flare;

            internal bool Prismatic;

            /// <summary>The plaque holds a night sky: clouds of the prism and a scatter of stars.</summary>
            internal bool Sky;

            /// <summary>The heart is a compass rose of eight faceted points inside a ticked dial.</summary>
            internal bool Compass;

            internal Orbit[] Orbits = Array.Empty<Orbit>();
            internal SideDiamond[] Side = Array.Empty<SideDiamond>();

            /// <summary>How far the flank's line runs out from the plaque's side.</summary>
            internal float SideReach;

            internal Design(int tier, float hexScale)
            {
                Tier = tier;
                HexScale = hexScale;
            }

            /// <summary>Circumradius of the plaque, as the plain badge's hexagon sits in its square.</summary>
            internal float Radius => 0.5f * HexScale - 0.005f;

            /// <summary>The outline's width against the plaque's size.</summary>
            internal float RingStroke => Faceted ? WIDE_STROKE : RING_STROKE;

            internal float FrameRadius => Radius + 0.05f * HexScale;

            /// <summary>The plaque's flat side, where the flank's row starts.</summary>
            internal float SideRoot => Radius * 0.8660254f;
        }
    }
}
