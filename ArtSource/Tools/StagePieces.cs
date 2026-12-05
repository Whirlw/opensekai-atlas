using System;
using OpenSekai.NextSekai;

// The live view's lane and judgement line (Hud.cs: lane_base, lane_line, judgeLine) laid flat for the dynamic stage,
// whose engine gives the stage, its lines and the judgement line as quads of its own. The formulas are Hud.cs's;
// only the coordinates change: y runs along the depth (0 at the vanishing point, 1 at the judgement line) and x
// across the quad, and the renderer puts the depth back where the engine's perspective has it.
namespace ArtV2
{
    public static class StagePieces
    {
        // Hud.cs's lane: notes run from the vanishing point (0, 5.46) to the judge line at y -2.96; lane_base and
        // lane_line are 101.27473 px per unit with the pivot row 588 placed at y -0.8, and lane_line is 1176 rows.
        private const float VanishY = 5.46f, JudgeY = -2.96f, LanePpu = 101.27473f, LaneRow = 588f, LaneY = -0.8f;
        private const float LaneTop = 8f, LaneBottom = 1171f, LineRows = 1176f;

        // How wide the engine's quads are at the judgement line, in lane_line pixels (a lane is 1.19 units): a
        // divider about 0.03 lanes, a border about 0.1 lanes (sekai/lib/stage.py, draw_dynamic_stage).
        private const float DividerPixels = 0.03f * 1.19f * LanePpu, BorderPixels = 0.1f * 1.19f * LanePpu;

        /// <summary>The lane_base row at a depth.</summary>
        private static float Row(float depth)
        {
            float worldY = VanishY - depth * (VanishY - JudgeY);
            return LaneRow - (worldY - LaneY) * LanePpu;
        }

        private static float Depth(Canvas c, float y)
        {
            return y / c.H * NextSekaiSkinLayout.STAGE_DEPTH;
        }

        /// <summary>lane_base across the whole stage: quiet at the horizon, fuller toward the bottom, faint violet at the line.</summary>
        public static void Floor(Canvas c)
        {
            float judge = Row(1f);
            c.Pixels(delegate(float x, float y)
            {
                float row = Row(Depth(c, y));
                float top = M.Smooth(LaneTop - 6f, LaneTop + 6f, row);
                float t = M.Unit((row - LaneTop) / (LaneBottom - LaneTop)), k = M.Unit(t / 0.55f), rise = 1f - (1f - k) * (1f - k) * (1f - k);
                float alpha = (26f + 144f * rise + 8f * M.Smooth(0.55f, 1f, t)) / 255f;
                float across = Math.Abs(2f * x / c.W - 1f);
                float light = 0.085f * M.Gauss(row - judge, 120f) * (1f - 0.65f * across * across);
                return Ink.Mix(Theme.Ground, Theme.Violet, light).Fade(alpha * top);
            });
        }

        /// <summary>
        /// lane_line's fine inner line along the middle of a divider quad. Upstream fades its lines out toward the
        /// screen's bottom edge; a dynamic stage may reach past it, so here they only fade in at the horizon.
        /// </summary>
        public static void Divider(Canvas c)
        {
            float width = 1.9f * c.W / DividerPixels;
            c.Pixels(delegate(float x, float y)
            {
                float depth = M.Unit(Row(Depth(c, y)) / LineRows);
                float cover = c.Line(x - c.W * 0.5f, width);
                return Theme.Light(Theme.Violet, 0.62f).Fade(cover * M.Smooth(0f, 0.06f, depth) * M.Lerp(0.16f, 0.3f, depth));
            });
        }

        /// <summary>
        /// lane_line's outer rail, centred on the stage's edge. The engine's border quad lies outside the edge (x 0
        /// at its outer side, the edge at <see cref="NextSekaiSkinLayout.BORDER_REACH"/> short of the right), so the
        /// rail's inner half reaches past the quad into the stage.
        /// </summary>
        public static void Border(Canvas c)
        {
            float edge = c.W / (1f + NextSekaiSkinLayout.BORDER_REACH);
            float width = 4.2f * edge / BorderPixels;
            c.Pixels(delegate(float x, float y)
            {
                float depth = M.Unit(Row(Depth(c, y)) / LineRows);
                float cover = c.Line(x - edge, width);
                float strength = M.Lerp(0.3f, 0.86f, M.Smooth(0.05f, 0.72f, depth));
                return Theme.LaneEdge.Fade(cover * M.Smooth(0f, 0.06f, depth) * strength);
            });
        }

        /// <summary>
        /// judgeLine's slab without its perspective: rounded ends that keep their shape, a middle the renderer
        /// stretches, the floor showing through, a bar of violet light, the rim and the two diamonds near the ends.
        /// The lane marks are <see cref="Tick"/>, drawn where the engine puts its judgement dividers.
        /// </summary>
        public static void Bar(Canvas c)
        {
            const float margin = NextSekaiSkinLayout.BAR_MARGIN, slab = NextSekaiSkinLayout.BAR_SLAB;
            const float cap = NextSekaiSkinLayout.BAR_CAP, middle = NextSekaiSkinLayout.BAR_MIDDLE;
            float centre = c.W * 0.5f, row = margin + slab * 0.5f;
            Sdf shape = Shape.Rect(margin, margin, c.W - 2f * margin, slab, 12f);
            Func<float, float> across = delegate(float x) { return M.Unit(Math.Abs(x - centre) / (middle * 0.5f)); };

            c.Fill(shape, Theme.Ground.Fade(0.46f));
            c.Pixels(delegate(float x, float y)
            {
                float cover = c.Cover(shape(x, y));
                if (cover <= 0f) return default(Ink);
                float a = across(x);
                return Ink.Mix(Theme.Violet, Theme.Periwinkle, a).Fade(cover * 0.2f * M.Gauss(y - row, 24f) * (1f - 0.4f * a));
            });
            c.Stroke(shape, 3.6f, (x, y) => Ink.Mix(Theme.Light(Theme.Violet, 0.8f), Theme.Light(Theme.Periwinkle, 0.12f),
                M.Smooth(0.15f, 1f, across(x))), -1f);

            foreach (float x in new[] { margin + 24f, c.W - margin - 24f })
            {
                c.Fill(Shape.Diamond(x, row, 6f, 9f, 0.8f), Theme.TextPrimary);
                c.Fill(Shape.Diamond(x, row, 2.2f, 3.4f, 0.2f), Theme.Periwinkle);
            }

            if (cap < margin + 24f + 9f) throw new InvalidOperationException("The judgement line's ends cut through its diamonds.");
        }

        /// <summary>
        /// judgeLine's lane mark: a line half as wide as the engine's divider quad, which runs between the line's
        /// gradient strips (a fifth of half the slab from each edge), fading toward both ends as in judgeLine.
        /// </summary>
        public static void Tick(Canvas c)
        {
            const float slab = NextSekaiSkinLayout.BAR_SLAB, strip = slab * 0.5f / 5f;
            c.Pixels(delegate(float x, float y)
            {
                float at = strip + y / c.H * (slab - 2f * strip);
                float ends = M.Smooth(5f, 17f, at) * M.Smooth(slab - 5f, slab - 17f, at);
                return Theme.Light(Theme.Violet, 0.7f).Fade(c.Line(x - c.W * 0.5f, c.W * 0.5f) * ends);
            });
        }
    }
}
