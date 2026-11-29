// The medal lab: draws achievement medals the way MedalPlate, MedalChip, AchievementRewardBox and
// AchievementMedal place them, without Unity, and checks the drawings as AchievementMedalArtTests
// does. Tools/medal-lab.ps1 compiles it together with the App's runtime code; Unity never sees it.
// Text is not drawn: a bar in the text's colours stands where the label and the grade go.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using OpenSekai.App.Library;

namespace OpenSekai.App.UI
{
    public static class MedalLab
    {
        private const float INSET = MedalArt.INSET;
        private const float BAND = 1.04f;
        private const float GRADE = 1.16f;
        private const float GRADE_END = 0.06f;
        private const float SPECIAL_ART = 0.7f;
        private const float LABEL = 0.38f;
        private const float CHIP_HEIGHT = 36f;
        private const float CHIP_PADDING = 18f;
        private const float CHIP_GRADE = 46f;
        private const float GAP = 22f;

        private static readonly string[] _contexts = { "large", "profile", "picker", "locked", "chip", "thumb", "emblem", "disc", "motion" };
        private static readonly Rgba _card = Rgba.Of(23, 28, 39);
        private static readonly Rgba _sheet = Rgba.Of(12, 14, 20);
        private static readonly Rgba _muted = Rgba.Of(132, 138, 150);

        /// <returns>The report: what each level is, its vertices and what is wrong with it.</returns>
        public static string Run(string series, string outPath, float scale, float[] times, int[] levels, string[] only)
        {
            var report = new StringBuilder();
            string[] wanted = only == null || only.Length == 0 ? _contexts : only.Select(item => item.ToLowerInvariant()).ToArray();
            foreach (string name in wanted)
            {
                if (Array.IndexOf(_contexts, name) < 0) throw new ArgumentException("unknown -Only " + name + "; use " + string.Join(",", _contexts));
            }

            List<AchievementGoal> goals = AchievementGoals.All.Where(goal => goal.Series == series && goal.MedalName != null).ToList();
            if (goals.Count == 0) throw new ArgumentException("no medals in series " + series);
            var rows = new List<Row>();
            foreach (AchievementGoal goal in goals)
            {
                if (!MedalStep.TryOf(goal.Id, out MedalStep step)) continue;
                if (levels != null && levels.Length > 0 && Array.IndexOf(levels, step.Level) < 0) continue;
                SpecialPlateArt art = SpecialPlateArt.Create(goal.Id);
                AchievementLook look = AchievementCopy.For(goal.Id);
                MedalLook medal = MedalLook.Of(look);
                rows.Add(new Row(goal, step, art, medal));
                Describe(report, rows[rows.Count - 1]);
            }

            var canvas = Layout(rows, wanted, scale, times, out List<Action<Canvas>> paint);
            foreach (Action<Canvas> draw in paint) draw(canvas);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
            canvas.SavePng(outPath);
            report.AppendLine("wrote " + Path.GetFullPath(outPath) + " (" + canvas.Width + "x" + canvas.Height + ")");
            report.AppendLine("layout: one block per level, top to bottom (dots on the left = level). Top line: large (reward panel 640x136), "
                + "profile (488x62), picker (400x80). Second line: locked picker, home chip, reward thumbnail, band emblem, disc. "
                + "Levels that move add a line of the profile plate at each -Times.");
            return report.ToString();
        }

        // ---------------------------------------------------------------- report

        private static void Describe(StringBuilder report, Row row)
        {
            MedalStep step = row.Step;
            report.Append(row.Goal.Id).Append("  level ").Append(step.Level).Append('/').Append(step.Levels)
                .Append(step.Rare ? "  RARE (moves)" : row.Art != null && row.Art.Animated ? "  moves" : "  still").Append("  grade ").Append(row.Goal.MedalGrade ?? "-")
                .Append("  \"").Append(row.Goal.MedalName).Append("\"");
            if (row.Art == null)
            {
                report.AppendLine("  -> no drawing yet (keeps the tint and the tier's frame; not rendered)");
                return;
            }

            report.Append("  -> ").AppendLine(row.Art.GetType().Name);
            var issues = new List<string>();
            var mesh = new VectorMesh();
            foreach ((string name, PlateSpace space) in TestSpaces())
            {
                SpecialPlateArt art = SpecialPlateArt.Create(row.Goal.Id);
                art.SetSpace(space);
                mesh.Begin(1f, 0.02f);
                art.Ground(mesh);
                int ground = mesh.Vertices.Count;
                Check(mesh, space.HalfWidth + SpecialPlateArt.MARGIN + 0.1f, 0.5f + SpecialPlateArt.MARGIN, name + " ground", issues);
                mesh.Begin(1f, 0.02f);
                art.Frame(mesh);
                int frame = mesh.Vertices.Count;
                Check(mesh, space.HalfWidth + SpecialPlateArt.MARGIN + 0.1f, 0.5f + SpecialPlateArt.MARGIN, name + " frame", issues);
                int motion = 0;
                for (float time = 0f; time < 9f; time += 0.37f)
                {
                    mesh.Begin(1f, 0.02f);
                    art.GroundMotion(mesh, time);
                    art.FrameMotion(mesh, time);
                    motion = Math.Max(motion, mesh.Vertices.Count);
                    Check(mesh, space.HalfWidth + SpecialPlateArt.MARGIN + 0.2f, 0.5f + SpecialPlateArt.MARGIN + 0.15f, name + " motion at " + time.ToString("F2"), issues);
                }

                report.Append("    ").Append(name.PadRight(8)).Append(" ground ").Append(ground.ToString().PadLeft(5))
                    .Append("  frame ").Append(frame.ToString().PadLeft(5)).Append("  motion max ").Append(motion.ToString().PadLeft(5));
                if (!art.Animated && motion > 0) report.Append("  (still level: motion is never drawn)");
                report.AppendLine();
                int still = step.Rare ? 6000 : 3000;
                if (name == "profile" && ground + frame > still)
                {
                    issues.Add("profile still layers have " + (ground + frame) + " vertices; keep a " + (step.Rare ? "rare" : "still") + " medal's under " + still);
                }
                if (art.Animated && motion >= 5000) issues.Add(name + " motion has " + motion + " vertices a frame; the test allows under 5000");
                else if (art.Animated && motion > 2500) issues.Add(name + " motion has " + motion + " vertices a frame; aim for 2500 or fewer");
            }

            SpecialPlateArt plain = SpecialPlateArt.Create(row.Goal.Id);
            mesh.Begin(1f, 0.02f);
            plain.Emblem(mesh);
            report.Append("    emblem ").Append(mesh.Vertices.Count);
            Check(mesh, 0.72f, 0.6f, "emblem", issues);
            if (mesh.Indices.Count == 0) issues.Add("the emblem draws nothing");
            if (plain.HasDisc)
            {
                mesh.Begin(1f, 0.02f);
                plain.Disc(mesh);
                plain.DiscMotion(mesh, 1.3f);
                report.Append("  disc ").Append(mesh.Vertices.Count);
                Check(mesh, 0.85f, 0.85f, "disc", issues);
            }

            (float lightness, float chroma) = Tone(row.Goal.Id, false);
            float lines = Tone(row.Goal.Id, true).Item1;
            report.Append("  face L ").Append(lightness.ToString("F2")).Append(" C ").Append(chroma.ToString("F3"))
                .Append("  frame L ").Append(lines.ToString("F2")).Append(" (+").Append((lines - lightness).ToString("F2")).Append(')');
            report.AppendLine();
            foreach (string issue in issues.Distinct().Take(12)) report.Append("    ! ").AppendLine(issue);
        }

        /// <summary>
        /// The mean OKLab lightness and chroma of the face (the ground layer), or of the frame's lines, where they
        /// cover the profile's plate.
        /// </summary>
        private static (float, float) Tone(string id, bool frame)
        {
            const float scale = 2f;
            const float h = 62f;
            PlateSpace space = TestSpaces().First().Item2;
            int width = (int)((space.HalfWidth + 0.5f) * 2f * h * scale);
            int height = (int)(2f * h * scale);
            // Drawn over black and over white: where the two agree, the layer covers the pixel.
            var dark = new Canvas(width, height, Rgba.Of(0, 0, 0));
            var light = new Canvas(width, height, Rgba.Of(255, 255, 255));
            foreach (Canvas canvas in new[] { dark, light })
            {
                SpecialPlateArt art = SpecialPlateArt.Create(id);
                art.SetSpace(space);
                Layer(canvas, new VectorMesh(), h, width * 0.5f, height * 0.5f, scale, false, m =>
                {
                    if (frame) art.Frame(m);
                    else art.Ground(m);
                });
            }

            return dark.Tone(light);
        }

        /// <summary>The spaces AchievementMedalArtTests checks: the profile's plate, the picker's, a home chip and a reward thumbnail.</summary>
        private static IEnumerable<(string, PlateSpace)> TestSpaces()
        {
            yield return ("profile", TestPlate(488f / 62f, 1.4f));
            yield return ("picker", TestPlate(5f, 1.1f));
            yield return ("chip", new PlateSpace(4f, true, -2f, 0.72f, 0.4f));
            yield return ("thumb", new PlateSpace(2f, true, -1f, 1f, 1f));
        }

        private static PlateSpace TestPlate(float aspect, float text)
        {
            float half = aspect * 0.5f - INSET;
            return new PlateSpace(aspect, false, -half + 0.83f, half - 0.93f, -half + 1.04f + text);
        }

        private static void Check(VectorMesh mesh, float reachX, float reachY, string what, List<string> issues)
        {
            if (mesh.Indices.Count % 3 != 0) issues.Add(what + ": indices are not whole triangles");
            if (mesh.Indices.Any(index => index < 0 || index >= mesh.Vertices.Count)) issues.Add(what + ": an index points past the vertices");
            foreach (VectorMesh.Vertex vertex in mesh.Vertices)
            {
                if (float.IsNaN(vertex.X) || float.IsNaN(vertex.Y) || float.IsInfinity(vertex.X) || float.IsInfinity(vertex.Y))
                {
                    issues.Add(what + ": a vertex is not a number");
                    return;
                }

                if (vertex.Ink.A < 0f || vertex.Ink.A > 1.0001f)
                {
                    issues.Add(what + ": an alpha of " + vertex.Ink.A.ToString("F3") + ", outside 0..1");
                    return;
                }

                // As the test: an edge that has faded out may lie further off.
                bool faded = vertex.Ink.A < 0.004f && Math.Abs(vertex.X) + Math.Abs(vertex.Y) < 100f;
                if ((Math.Abs(vertex.X) > reachX || Math.Abs(vertex.Y) > reachY) && !faded)
                {
                    issues.Add(what + ": reaches (" + vertex.X.ToString("F2") + ", " + vertex.Y.ToString("F2") + "), past ±" + reachX.ToString("F2")
                        + ", ±" + reachY.ToString("F2") + " plate heights");
                    return;
                }
            }
        }

        // ---------------------------------------------------------------- layout

        private static Canvas Layout(List<Row> rows, string[] wanted, float scale, float[] times, out List<Action<Canvas>> steps)
        {
            var paint = new List<Action<Canvas>>();
            steps = paint;
            bool Want(string name) => Array.IndexOf(wanted, name) >= 0;
            float margin = 62f * SpecialPlateArt.MARGIN;
            float y = GAP;
            float width = 0f;
            foreach (Row row in rows)
            {
                if (row.Art == null) continue;
                Row r = row;
                float top = y;
                float x = 40f;
                float lineHeight = 0f;
                void Put(float w, float h, Action<Canvas, float, float> draw)
                {
                    float cx = (x + w * 0.5f) * scale;
                    float cy = (top + h * 0.5f) * scale;
                    paint.Add(c => draw(c, cx, cy));
                    x += w + GAP;
                    lineHeight = Math.Max(lineHeight, h);
                }

                void NextLine()
                {
                    width = Math.Max(width, x);
                    if (lineHeight > 0f) top += lineHeight + GAP * 0.5f;
                    x = 40f;
                    lineHeight = 0f;
                }

                float pipTop = top;
                paint.Add(c => Pips(c, 10f, pipTop + 8f, r.Step.Level, r.Step.Rare, scale));
                if (Want("large")) Put(640f + 136f * SpecialPlateArt.MARGIN * 2f, 136f * (1f + SpecialPlateArt.MARGIN * 2f), (c, cx, cy) => Plate(c, r, 640f, 136f, cx, cy, scale, false, null));
                if (Want("profile")) Put(488f + margin * 2f, 62f + margin * 2f, (c, cx, cy) => Plate(c, r, 488f, 62f, cx, cy, scale, false, null));
                if (Want("picker")) Put(400f + 80f * SpecialPlateArt.MARGIN * 2f, 80f * (1f + SpecialPlateArt.MARGIN * 2f), (c, cx, cy) => Plate(c, r, 400f, 80f, cx, cy, scale, false, null));
                NextLine();
                if (Want("locked")) Put(400f + 80f * SpecialPlateArt.MARGIN * 2f, 80f * (1f + SpecialPlateArt.MARGIN * 2f), (c, cx, cy) => Plate(c, r, 400f, 80f, cx, cy, scale, true, null));
                if (Want("chip"))
                {
                    float chip = ChipWidth(r.Medal);
                    Put(chip + CHIP_HEIGHT * SpecialPlateArt.MARGIN * 2f, CHIP_HEIGHT * (1f + SpecialPlateArt.MARGIN * 2f), (c, cx, cy) => Chip(c, r, chip, cx, cy, scale));
                }

                if (Want("thumb")) Put(84f + 42f * SpecialPlateArt.MARGIN * 2f, 42f * (1f + SpecialPlateArt.MARGIN * 2f), (c, cx, cy) => Thumb(c, r, cx, cy, scale));
                if (Want("emblem")) Put(64f, 64f, (c, cx, cy) => Emblem(c, r, cx, cy, scale));
                if (Want("disc") && r.Art.HasDisc) Put(96f, 96f, (c, cx, cy) => Disc(c, r, cx, cy, scale, times.Length > 0 ? times[0] : 0f));
                NextLine();
                if (Want("motion") && r.Art.Animated)
                {
                    foreach (float time in times)
                    {
                        float t = time;
                        Put(488f + margin * 2f, 62f + margin * 2f, (c, cx, cy) => Plate(c, r, 488f, 62f, cx, cy, scale, false, t));
                    }

                    NextLine();
                }

                y = top + GAP;
            }

            var canvas = new Canvas((int)Math.Ceiling(Math.Max(width, 200f) * scale), (int)Math.Ceiling(Math.Max(y, 60f) * scale), _sheet);
            return canvas;
        }

        private static void Pips(Canvas c, float x, float y, int level, bool rare, float scale)
        {
            Rgba ink = rare ? Rgba.Of(255, 214, 120) : Rgba.Of(170, 180, 200);
            for (int i = 0; i < level; i++) c.Box((x) * scale, (y + i * 9f) * scale, (x + 6f) * scale, (y + i * 9f + 6f) * scale, ink);
        }

        // ---------------------------------------------------------------- the medals as the pages place them

        /// <summary>MedalPlate: face, motion under the text, the band's emblem, the text, the frame and what runs on it.</summary>
        /// <param name="time">Null draws the plate as a still medal shows; a time draws its motions too.</param>
        private static void Plate(Canvas c, Row row, float w, float h, float cx, float cy, float scale, bool locked, float? time)
        {
            SpecialPlateArt art = SpecialPlateArt.Create(row.Goal.Id);
            float face = 1f - 2f * INSET;
            float faceHeight = h * face;
            float aspect = w / h;
            float half = aspect * 0.5f - INSET;
            bool graded = row.Medal.Grade != null;
            float grade = graded ? half - face * GRADE : half;
            float start = -half + face * (BAND + 0.26f);
            float room = grade - face * 0.14f - start;
            float text = TextWidth(row.Medal.Label, faceHeight * LABEL) / h;
            var space = new PlateSpace(aspect, false, -half + face * BAND, grade, start + Math.Min(text, room));
            art.SetSpace(space);
            bool moving = art.Animated && !locked;
            float t = time ?? 1.3f;
            var mesh = new VectorMesh();
            Layer(c, mesh, h, cx, cy, scale, locked, m => art.Ground(m));
            if (moving && time.HasValue) Layer(c, mesh, h, cx, cy, scale, false, m => art.GroundMotion(m, t));
            float emblem = faceHeight * SPECIAL_ART;
            float band = faceHeight * BAND;
            Layer(c, mesh, emblem, cx + (-w * 0.5f + h * INSET + band * 0.5f) * scale, cy, scale, locked, m => art.Emblem(m));
            TextBar(c, art, locked, cx + start * h * scale, cx + space.TextEnd * h * scale, cy, faceHeight * 0.5f * scale);
            if (graded && !art.DrawsGrade)
            {
                float right = half - face * GRADE_END;
                float mid = (grade + right) * 0.5f * h;
                string letters = art.GradeAt(t) ?? row.Medal.Grade;
                float gw = Math.Min((right - grade) * h * 0.8f, faceHeight * 0.3f * letters.Length + faceHeight * 0.1f);
                TextBar(c, art, locked, cx + (mid - gw * 0.5f) * scale, cx + (mid + gw * 0.5f) * scale, cy, faceHeight * 0.56f * scale);
            }

            Layer(c, mesh, h, cx, cy, scale, locked, m => art.Frame(m));
            if (moving && time.HasValue) Layer(c, mesh, h, cx, cy, scale, false, m => art.FrameMotion(m, t));
        }

        /// <summary>MedalChip on the home page: compact, its text centred, the grade on the right.</summary>
        private static void Chip(Canvas c, Row row, float w, float cx, float cy, float scale)
        {
            SpecialPlateArt art = SpecialPlateArt.Create(row.Goal.Id);
            bool graded = row.Medal.Grade != null;
            float half = w / CHIP_HEIGHT * 0.5f;
            float end = half - (CHIP_PADDING - 4f + (graded ? CHIP_GRADE - 8f : 0f)) / CHIP_HEIGHT;
            art.SetSpace(new PlateSpace(w / CHIP_HEIGHT, true, -half, graded ? half - CHIP_GRADE / CHIP_HEIGHT : half, end));
            var mesh = new VectorMesh();
            Layer(c, mesh, CHIP_HEIGHT, cx, cy, scale, false, m => art.Ground(m));
            float left = -w * 0.5f + CHIP_PADDING - 4f;
            float right = w * 0.5f - CHIP_PADDING + 4f - (graded ? CHIP_GRADE - 8f : 0f);
            float text = Math.Min(TextWidth(row.Medal.Label, 18f), right - left);
            float mid = (left + right) * 0.5f;
            TextBar(c, art, false, cx + (mid - text * 0.5f) * scale, cx + (mid + text * 0.5f) * scale, cy, 18f * scale);
            if (graded && !art.DrawsGrade)
            {
                float gx = w * 0.5f - CHIP_GRADE * 0.5f;
                TextBar(c, art, false, cx + (gx - 9f) * scale, cx + (gx + 9f) * scale, cy, 20f * scale);
            }

            Layer(c, mesh, CHIP_HEIGHT, cx, cy, scale, false, m => art.Frame(m));
        }

        /// <summary>AchievementRewardBox's thumbnail: compact, its emblem in the middle.</summary>
        private static void Thumb(Canvas c, Row row, float cx, float cy, float scale)
        {
            SpecialPlateArt art = SpecialPlateArt.Create(row.Goal.Id);
            art.SetSpace(new PlateSpace(2f, true, -1f, 1f, 1f));
            var mesh = new VectorMesh();
            Layer(c, mesh, 42f, cx, cy, scale, false, m => art.Ground(m));
            Layer(c, mesh, 42f * 0.74f, cx, cy, scale, false, m => art.Emblem(m));
            Layer(c, mesh, 42f, cx, cy, scale, false, m => art.Frame(m));
        }

        private static void Emblem(Canvas c, Row row, float cx, float cy, float scale)
        {
            SpecialPlateArt art = SpecialPlateArt.Create(row.Goal.Id);
            c.Box(cx - 32f * scale, cy - 32f * scale, cx + 32f * scale, cy + 32f * scale, _card);
            Layer(c, new VectorMesh(), 64f, cx, cy, scale, false, m => art.Emblem(m));
        }

        private static void Disc(Canvas c, Row row, float cx, float cy, float scale, float time)
        {
            SpecialPlateArt art = SpecialPlateArt.Create(row.Goal.Id);
            var mesh = new VectorMesh();
            Layer(c, mesh, 96f, cx, cy, scale, false, m => art.Disc(m));
            if (art.Animated) Layer(c, mesh, 96f, cx, cy, scale, false, m => art.DiscMotion(m, time));
            Layer(c, mesh, 96f * 0.5f, cx, cy, scale, false, m => art.Emblem(m));
        }

        /// <summary>One VectorGraphic: drawn with <paramref name="unit"/> canvas units per drawing unit, about its middle.</summary>
        private static void Layer(Canvas c, VectorMesh mesh, float unit, float cx, float cy, float scale, bool muted, Action<VectorMesh> draw)
        {
            // About a device pixel of antialiasing, as VectorGraphic's 0.9 canvas units are at 1.5 pixels a unit.
            mesh.Begin(unit, 1.35f / scale);
            draw(mesh);
            c.Mesh(mesh, cx, cy, scale, muted);
        }

        private static void TextBar(Canvas c, SpecialPlateArt art, bool locked, float x0, float x1, float cy, float height)
        {
            if (x1 <= x0) return;
            Rgba top = locked ? _muted : Rgba.From(art.TextTop);
            Rgba bottom = locked ? _muted : Rgba.From(art.TextBottom);
            float h = height * 0.5f;
            c.Gradient(x0, cy - h * 0.5f, x1, cy + h * 0.5f, top.With(0.7f), bottom.With(0.7f));
        }

        private static float ChipWidth(MedalLook look)
        {
            float grade = look.Grade != null ? CHIP_GRADE - 8f : 0f;
            float width = Math.Max(120f, (float)Math.Ceiling(TextWidth(look.Label, 18f)) + CHIP_PADDING * 2f + grade);
            return (float)Math.Ceiling(width / 8f) * 8f;
        }

        /// <summary>About how wide TextMeshPro sets <paramref name="text"/>: a Han character an em, others a little over half.</summary>
        private static float TextWidth(string text, float size)
        {
            float width = 0f;
            foreach (char ch in text ?? string.Empty) width += ch >= 0x2E80 ? 1f : ch == '·' || ch == ' ' ? 0.32f : 0.56f;
            return width * size;
        }

        private sealed class Row
        {
            internal Row(AchievementGoal goal, MedalStep step, SpecialPlateArt art, MedalLook medal)
            {
                Goal = goal;
                Step = step;
                Art = art;
                Medal = medal;
            }

            internal AchievementGoal Goal { get; }
            internal MedalStep Step { get; }
            internal SpecialPlateArt Art { get; }
            internal MedalLook Medal { get; }
        }

        // ---------------------------------------------------------------- pixels

        private readonly struct Rgba
        {
            internal Rgba(float r, float g, float b, float a)
            {
                R = r;
                G = g;
                B = b;
                A = a;
            }

            internal readonly float R;
            internal readonly float G;
            internal readonly float B;
            internal readonly float A;

            internal static Rgba Of(int r, int g, int b) => new Rgba(r / 255f, g / 255f, b / 255f, 1f);
            internal static Rgba From(VectorMesh.Ink ink) => new Rgba(ink.R, ink.G, ink.B, ink.A);
            internal Rgba With(float a) => new Rgba(R, G, B, a);
        }

        private sealed class Canvas
        {
            private readonly float[] _pixels;

            internal Canvas(int width, int height, Rgba ground)
            {
                Width = width;
                Height = height;
                _pixels = new float[width * height * 3];
                for (int i = 0; i < width * height; i++)
                {
                    _pixels[i * 3] = ground.R;
                    _pixels[i * 3 + 1] = ground.G;
                    _pixels[i * 3 + 2] = ground.B;
                }
            }

            internal int Width { get; }
            internal int Height { get; }

            internal void Box(float x0, float y0, float x1, float y1, Rgba ink) => Gradient(x0, y0, x1, y1, ink, ink);

            /// <summary>A rectangle in pixels, y down, from <paramref name="top"/> to <paramref name="bottom"/>.</summary>
            internal void Gradient(float x0, float y0, float x1, float y1, Rgba top, Rgba bottom)
            {
                int ix0 = Math.Max(0, (int)Math.Floor(x0));
                int ix1 = Math.Min(Width - 1, (int)Math.Ceiling(x1));
                int iy0 = Math.Max(0, (int)Math.Floor(y0));
                int iy1 = Math.Min(Height - 1, (int)Math.Ceiling(y1));
                for (int y = iy0; y <= iy1; y++)
                {
                    float t = y1 > y0 ? Math.Clamp((y + 0.5f - y0) / (y1 - y0), 0f, 1f) : 0f;
                    for (int x = ix0; x <= ix1; x++)
                    {
                        float cover = Math.Clamp(Math.Min(x + 1f, x1) - Math.Max(x, x0), 0f, 1f) * Math.Clamp(Math.Min(y + 1f, y1) - Math.Max(y, y0), 0f, 1f);
                        Blend(x, y, top.R + (bottom.R - top.R) * t, top.G + (bottom.G - top.G) * t, top.B + (bottom.B - top.B) * t,
                            (top.A + (bottom.A - top.A) * t) * cover);
                    }
                }
            }

            /// <summary>The mesh in canvas units about (<paramref name="cx"/>, <paramref name="cy"/>) pixels, y up, with straight alpha as the UI shader blends it.</summary>
            internal void Mesh(VectorMesh mesh, float cx, float cy, float scale, bool muted)
            {
                List<VectorMesh.Vertex> vertices = mesh.Vertices;
                List<int> indices = mesh.Indices;
                for (int i = 0; i + 2 < indices.Count; i += 3)
                {
                    Triangle(vertices[indices[i]], vertices[indices[i + 1]], vertices[indices[i + 2]], cx, cy, scale, muted);
                }
            }

            private void Triangle(VectorMesh.Vertex a, VectorMesh.Vertex b, VectorMesh.Vertex c, float cx, float cy, float scale, bool muted)
            {
                float ax = cx + a.X * scale, ay = cy - a.Y * scale;
                float bx = cx + b.X * scale, by = cy - b.Y * scale;
                float qx = cx + c.X * scale, qy = cy - c.Y * scale;
                float area = (bx - ax) * (qy - ay) - (by - ay) * (qx - ax);
                if (Math.Abs(area) < 1e-6f) return;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, qx))));
                int x1 = Math.Min(Width - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, qx))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, qy))));
                int y1 = Math.Min(Height - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, qy))));
                for (int y = y0; y <= y1; y++)
                {
                    float py = y + 0.5f;
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f;
                        float wa = ((bx - px) * (qy - py) - (by - py) * (qx - px)) / area;
                        float wb = ((qx - px) * (ay - py) - (qy - py) * (ax - px)) / area;
                        float wc = 1f - wa - wb;
                        if (wa < -1e-4f || wb < -1e-4f || wc < -1e-4f) continue;
                        float r = a.Ink.R * wa + b.Ink.R * wb + c.Ink.R * wc;
                        float g = a.Ink.G * wa + b.Ink.G * wb + c.Ink.G * wc;
                        float bl = a.Ink.B * wa + b.Ink.B * wb + c.Ink.B * wc;
                        float al = a.Ink.A * wa + b.Ink.A * wb + c.Ink.A * wc;
                        if (muted)
                        {
                            // As VectorGraphic greys a medal not earned yet.
                            float grey = (0.299f * r + 0.587f * g + 0.114f * bl) * 0.72f;
                            r = grey;
                            g = grey;
                            bl = grey * 1.06f;
                        }

                        Blend(x, y, r, g, bl, al);
                    }
                }
            }

            private void Blend(int x, int y, float r, float g, float b, float a)
            {
                if (a <= 0f) return;
                a = Math.Min(1f, a);
                int i = (y * Width + x) * 3;
                _pixels[i] += (r - _pixels[i]) * a;
                _pixels[i + 1] += (g - _pixels[i + 1]) * a;
                _pixels[i + 2] += (b - _pixels[i + 2]) * a;
            }

            /// <summary>
            /// The mean OKLab lightness (0 black, 1 white) and chroma (0 grey) of the pixels this canvas shares with
            /// <paramref name="other"/>, the same drawing over another ground: those the drawing covers.
            /// </summary>
            internal (float Lightness, float Chroma) Tone(Canvas other)
            {
                double sum = 0;
                double chroma = 0;
                int count = 0;
                for (int y = 0; y < Height; y++)
                {
                    for (int x = 0; x < Width; x++)
                    {
                        int i = (y * Width + x) * 3;
                        float apart = Math.Max(Math.Abs(_pixels[i] - other._pixels[i]),
                            Math.Max(Math.Abs(_pixels[i + 1] - other._pixels[i + 1]), Math.Abs(_pixels[i + 2] - other._pixels[i + 2])));
                        if (apart > 0.02f) continue;
                        double r = Linear(_pixels[i]);
                        double g = Linear(_pixels[i + 1]);
                        double b = Linear(_pixels[i + 2]);
                        double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
                        double m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
                        double s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
                        sum += 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s;
                        double a = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s;
                        double bb = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;
                        chroma += Math.Sqrt(a * a + bb * bb);
                        count++;
                    }
                }

                return count == 0 ? (0f, 0f) : ((float)(sum / count), (float)(chroma / count));
            }

            private static double Linear(float c)
            {
                c = Math.Clamp(c, 0f, 1f);
                return c <= 0.04045f ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }

            internal void SavePng(string path)
            {
                var raw = new byte[(Width * 3 + 1) * Height];
                for (int y = 0; y < Height; y++)
                {
                    int row = y * (Width * 3 + 1);
                    raw[row] = 0;
                    for (int x = 0; x < Width * 3; x++)
                    {
                        raw[row + 1 + x] = (byte)Math.Round(Math.Clamp(_pixels[y * Width * 3 + x], 0f, 1f) * 255f);
                    }
                }

                using var file = File.Create(path);
                file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
                var header = new byte[13];
                WriteBig(header, 0, Width);
                WriteBig(header, 4, Height);
                header[8] = 8;
                header[9] = 2;
                Chunk(file, "IHDR", header);
                using (var packed = new MemoryStream())
                {
                    using (var zlib = new ZLibStream(packed, CompressionLevel.Fastest, true)) zlib.Write(raw, 0, raw.Length);
                    Chunk(file, "IDAT", packed.ToArray());
                }

                Chunk(file, "IEND", Array.Empty<byte>());
            }

            private static void Chunk(Stream stream, string type, byte[] data)
            {
                var length = new byte[4];
                WriteBig(length, 0, data.Length);
                stream.Write(length);
                byte[] name = Encoding.ASCII.GetBytes(type);
                stream.Write(name);
                stream.Write(data);
                uint crc = Crc(Crc(0xFFFFFFFFu, name), data) ^ 0xFFFFFFFFu;
                var tail = new byte[4];
                WriteBig(tail, 0, (int)crc);
                stream.Write(tail);
            }

            private static readonly uint[] _crcTable = Enumerable.Range(0, 256).Select(n =>
            {
                uint c = (uint)n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                return c;
            }).ToArray();

            private static uint Crc(uint crc, byte[] data)
            {
                foreach (byte b in data) crc = _crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
                return crc;
            }

            private static void WriteBig(byte[] buffer, int at, int value)
            {
                buffer[at] = (byte)(value >> 24);
                buffer[at + 1] = (byte)(value >> 16);
                buffer[at + 2] = (byte)(value >> 8);
                buffer[at + 3] = (byte)value;
            }
        }
    }
}
