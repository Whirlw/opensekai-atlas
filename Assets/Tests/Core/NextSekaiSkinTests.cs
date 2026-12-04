using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenSekai.NextSekai;

namespace OpenSekai.Tests.Core
{
    /// <summary>
    /// The dynamic stage drawn with the note skin's own art: every upstream sprite maps to a region of the skin atlas,
    /// the atlas files match <see cref="NextSekaiSkinLayout"/>, and <see cref="SonolusQuadBatch"/> puts note bodies,
    /// arrows and ribbons where the live view would.
    /// </summary>
    public class NextSekaiSkinTests
    {
        private const string ENGINE_DIRECTORY = "Assets/Game/Resources/NextSekai";
        private const string FIXTURE_DIRECTORY = "Tools/fixtures/next-sekai-stage";
        private const string ARROW_TABLE = "ArtSource/Tools/data/flick-arrows.csv";

        private static readonly string[] _atlasFiles =
        {
            "Assets/Game/Resources/live/note/custom01/textures/next_sekai.png",
            "Assets/Game/Resources/live/note/custom02/textures/next_sekai.png",
            "ArtSource/Notes/next_sekai.png",
            "ArtSource/NotesV2/next_sekai.png",
        };

        private static SonolusEngine _engine;

        [OneTimeSetUp]
        public void LoadEngine()
        {
            if (_engine != null) return;
            using (var play = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EnginePlay.bytes")))
            using (var configuration = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EngineConfiguration.bytes")))
            {
                _engine = SonolusEngine.Load(play, configuration,
                    File.ReadAllBytes(Path.Combine(ENGINE_DIRECTORY, "EngineRom.bytes")));
            }
        }

        [Test]
        public void RegionsFitTheAtlasWithoutOverlapping()
        {
            var regions = Enumerable.Range(0, NextSekaiSkinLayout.RegionCount).Select(NextSekaiSkinLayout.RegionAt).ToArray();
            int gutter = NextSekaiSkinLayout.GUTTER;
            for (int i = 0; i < regions.Length; i++)
            {
                var a = regions[i];
                NextSekaiSkinLayout.SizeOf(i, out int width, out int height);
                Assert.That((a.Width, a.Height), Is.EqualTo((width, height)), $"region {i}");
                Assert.That(a.X, Is.GreaterThanOrEqualTo(gutter), $"region {i}");
                Assert.That(a.Y, Is.GreaterThanOrEqualTo(gutter), $"region {i}");
                Assert.That(a.X + a.Width + gutter, Is.LessThanOrEqualTo(NextSekaiSkinLayout.WIDTH), $"region {i}");
                Assert.That(a.Y + a.Height + gutter, Is.LessThanOrEqualTo(NextSekaiSkinLayout.HEIGHT), $"region {i}");
                for (int j = 0; j < i; j++)
                {
                    var b = regions[j];
                    bool apart = a.X + a.Width + gutter <= b.X || b.X + b.Width + gutter <= a.X ||
                                 a.Y + a.Height + gutter <= b.Y || b.Y + b.Height + gutter <= a.Y;
                    Assert.That(apart, Is.True, $"regions {j} and {i} touch");
                }
            }
        }

        [Test]
        public void ArrowSizesMatchTheArtTable()
        {
            var rows = File.ReadAllLines(ARROW_TABLE).Skip(1).Where(line => line.Trim().Length > 0)
                .Select(line => line.Split(',')).ToArray();
            Assert.That(rows, Has.Length.EqualTo(2 * NextSekaiSkinLayout.ARROW_SIZES));
            foreach (var row in rows)
            {
                bool diagonal = row[0].EndsWith("_diagonal", StringComparison.Ordinal);
                int size = int.Parse(row[0].Substring(0, 2));
                foreach (bool critical in new[] { false, true })
                {
                    var region = NextSekaiSkinLayout.Arrow(size, diagonal, critical);
                    Assert.That((region.Width, region.Height), Is.EqualTo((int.Parse(row[1]), int.Parse(row[2]))), row[0]);
                }
            }
        }

        [Test]
        public void AtlasFilesHaveTheLayoutSize()
        {
            byte[] first = null;
            foreach (string file in _atlasFiles)
            {
                byte[] bytes = File.ReadAllBytes(file);

                // PNG: an 8-byte signature, then the IHDR chunk with the width and height, big-endian.
                Assert.That(Ascii(bytes, 12, 4), Is.EqualTo("IHDR"), file);
                Assert.That(BigEndian(bytes, 16), Is.EqualTo(NextSekaiSkinLayout.WIDTH), file);
                Assert.That(BigEndian(bytes, 20), Is.EqualTo(NextSekaiSkinLayout.HEIGHT), file);
                first = first ?? bytes;
            }

            // The skins ship what ArtSource/Tools generated (Tools/apply-paint-kit.ps1 copies it over).
            CollectionAssert.AreEqual(File.ReadAllBytes(_atlasFiles[2]), File.ReadAllBytes(_atlasFiles[0]));
            CollectionAssert.AreEqual(File.ReadAllBytes(_atlasFiles[3]), File.ReadAllBytes(_atlasFiles[1]));
        }

        [Test]
        public void EverySpriteTheEngineNeedsIsDrawn()
        {
            var missing = new List<string>();
            foreach (string name in _engine.SpriteNames)
            {
                var style = SonolusSpriteStyle.For(name);
                if (style.IsDrawn)
                {
                    Assert.That(style.Region, Is.InRange(0, NextSekaiSkinLayout.RegionCount - 1), name);
                    var region = NextSekaiSkinLayout.RegionAt(style.Region);
                    Assert.That(style.X0, Is.InRange(0f, region.Width), name);
                    Assert.That(style.X1, Is.InRange(0f, region.Width), name);
                    Assert.That(style.Y0, Is.InRange(0f, region.Height), name);
                    Assert.That(style.Y1, Is.InRange(0f, region.Height), name);
                    Assert.That(style.A, Is.GreaterThan(0f), name);
                    continue;
                }

                // Previews, the plain standard sprites, recoloured notes and whole-note sprites have stand-ins upstream.
                if (name.Contains("Preview") || name.StartsWith("#", StringComparison.Ordinal)) continue;
                if (name.EndsWith(" Basic", StringComparison.Ordinal) || name == "Sekai Stage") continue;
                if (IsRecoloured(name)) continue;
                missing.Add(name);
            }

            Assert.That(missing, Is.Empty);
        }

        [Test]
        public void NoteSpritesUseTheirKindsCell()
        {
            Assert.That(Cell("Sekai Normal Note Left"), Is.EqualTo(SkinPiece.TapNote));
            Assert.That(Cell("Sekai Critical Note Middle"), Is.EqualTo(SkinPiece.CriticalNote));
            Assert.That(Cell("Sekai Flick Note Right"), Is.EqualTo(SkinPiece.FlickNote));
            Assert.That(Cell("Sekai Down Flick Note Left Neutral"), Is.EqualTo(SkinPiece.FlickNote));
            Assert.That(Cell("Sekai Slide Note Left"), Is.EqualTo(SkinPiece.HoldNote));
            Assert.That(Cell("Sekai Critical Slide Note Left"), Is.EqualTo(SkinPiece.CriticalNote));
            Assert.That(Cell("Sekai Normal Trace Note Left"), Is.EqualTo(SkinPiece.TraceNote));
            Assert.That(Cell("Sekai Critical Trace Note Left"), Is.EqualTo(SkinPiece.CriticalTraceNote));
            Assert.That(Cell("Sekai Trace Flick Note Left"), Is.EqualTo(SkinPiece.FlickTraceNote));
            Assert.That(Cell("Sekai Damage Note Middle"), Is.EqualTo(SkinPiece.DamageNote));
            Assert.That(SonolusSpriteStyle.For("Sekai Normal Trace Note Left").Slim, Is.True);
            Assert.That(SonolusSpriteStyle.For("Sekai Normal Note Left").Slim, Is.False);

            var arrow = SonolusSpriteStyle.For("Sekai Critical Flick Arrow Down Left 3");
            Assert.That(arrow.Region, Is.EqualTo(NextSekaiSkinLayout.ArrowIndex(3, diagonal: true, critical: true)));
            Assert.That(arrow.V0, Is.GreaterThan(arrow.V1), "a down arrow is the up arrow turned over");
        }

        [Test]
        public void ResliceKeepsTheSkinsEndWidth([Values(1.0, 2.0, 6.0, 12.0)] double lanes)
        {
            Reslice(lanes, slim: false, out double left, out double middle, out double right, out double endShare);
            Assert.That(left, Is.EqualTo(SonolusSkinGeometry.BODY_END_LANES).Within(1e-9));
            Assert.That(right, Is.EqualTo(SonolusSkinGeometry.BODY_END_LANES).Within(1e-9));
            Assert.That(middle, Is.EqualTo(lanes - 2 * SonolusSkinGeometry.BODY_END_LANES).Within(1e-9));
            Assert.That(endShare, Is.EqualTo(1));

            Reslice(lanes, slim: true, out left, out _, out right, out _);
            Assert.That(left, Is.EqualTo(SonolusSkinGeometry.BODY_END_LANES).Within(1e-9), "slim");
            Assert.That(right, Is.EqualTo(SonolusSkinGeometry.BODY_END_LANES).Within(1e-9), "slim");
        }

        [Test]
        public void ResliceSplitsANarrowBodyInHalf()
        {
            Reslice(0.5, slim: false, out double left, out double middle, out double right, out double endShare);
            Assert.That(left, Is.EqualTo(0.25).Within(1e-9));
            Assert.That(right, Is.EqualTo(0.25).Within(1e-9));
            Assert.That(middle, Is.EqualTo(0).Within(1e-9));
            Assert.That(endShare, Is.EqualTo(0.25 / SonolusSkinGeometry.BODY_END_LANES).Within(1e-9));
        }

        [Test]
        public void BatchCutsAWholeBodyIntoTheSkinsSlices()
        {
            var names = new[] { "Sekai Normal Note Left", "Sekai Normal Note Middle", "Sekai Normal Note Right", "Sekai Guide Green" };
            var batch = new SonolusQuadBatch(names);
            DrawBody(batch, 0, 3, 0.25, z: 1);
            batch.Sort();
            Assert.That(batch.Count, Is.EqualTo(3));

            // The ends come out as wide as notes.png's, glow included past the body's edge.
            double glow = SonolusSkinMap.BODY_GLOW / SonolusSkinMap.LANE_PIXELS;
            Assert.That(batch.Corners[0], Is.EqualTo(-glow).Within(1e-4));
            Assert.That(batch.Corners[6], Is.EqualTo(SonolusSkinGeometry.BODY_END_LANES).Within(1e-4));
            Assert.That(batch.Corners[8 + 0], Is.EqualTo(SonolusSkinGeometry.BODY_END_LANES).Within(1e-4));
            Assert.That(batch.Corners[8 + 6], Is.EqualTo(3 - SonolusSkinGeometry.BODY_END_LANES).Within(1e-4));
            Assert.That(batch.Corners[16 + 6], Is.EqualTo(3 + glow).Within(1e-4));

            // The cell's rows 1 to 187 stand around the body's rows 50 to 133, which fill the quad's height.
            double unit = 1.0 / (SonolusSkinMap.BODY_BOTTOM - SonolusSkinMap.BODY_TOP);
            Assert.That(batch.Corners[1], Is.EqualTo(-(187 - SonolusSkinMap.BODY_BOTTOM) * unit).Within(1e-4));
            Assert.That(batch.Corners[3], Is.EqualTo(1 + (SonolusSkinMap.BODY_TOP - 1) * unit).Within(1e-4));

            // Texture rectangles: the left end, the stretched middle and the right end of the tap note cell.
            var cell = NextSekaiSkinLayout.Of(SkinPiece.TapNote);
            float texel = 1f / NextSekaiSkinLayout.WIDTH;
            Assert.That(batch.TextureRects[0], Is.EqualTo((cell.X + SonolusSkinMap.BODY_LEFT - SonolusSkinMap.BODY_GLOW) * texel).Within(1e-6));
            Assert.That(batch.TextureRects[4], Is.EqualTo((cell.X + SonolusSkinMap.BODY_LEFT + SonolusSkinMap.BODY_END) * texel).Within(1e-6));
            Assert.That(batch.TextureRects[10], Is.EqualTo((cell.X + SonolusSkinMap.BODY_RIGHT + SonolusSkinMap.BODY_GLOW) * texel).Within(1e-6));
        }

        [Test]
        public void BatchDrawsStraySlicesAndSortsByDepthKeepingCallOrder()
        {
            var names = new[] { "Sekai Normal Note Left", "Sekai Normal Note Middle", "Sekai Normal Note Right", "Sekai Guide Green" };
            var batch = new SonolusQuadBatch(names);
            batch.Draw(3, 0, 0, 0, 1, 1, 1, 1, 0, 5, 1);
            batch.Draw(0, 0, 0, 0, 1, 0.25, 1, 0.25, 0, 2, 1);
            batch.Draw(3, 0, 0, 0, 1, 1, 1, 1, 0, 5, 0.5);
            DrawBody(batch, 0, 2, 0.25, z: 2);
            batch.Draw(2, 0, 0, 0, 1, 0.25, 1, 0.25, 0, 1, 1);
            batch.Draw(3, 0, 0, 0, 1, 1, 1, 1, 0, 0, 0);
            batch.Sort();

            // A guide, a lone left slice, a guide, a body of three and a lone right slice; the clear guide is skipped.
            Assert.That(batch.Count, Is.EqualTo(7));
            var order = batch.Order.Take(batch.Count).ToArray();
            Assert.That(order, Is.EqualTo(new[] { 6, 1, 3, 4, 5, 0, 2 }));
            Assert.That(batch.Colors[2 * 4 + 3], Is.EqualTo(Math.Round(255 * 0.4f * 0.5)).Within(1));
        }

        [Test]
        public void TestLevelFramesStayInsideTheAtlas()
        {
            SonolusLevel level;
            using (var stream = File.OpenRead(Path.Combine(FIXTURE_DIRECTORY, "test", "level-data.json.gz")))
            {
                level = SonolusLevel.Load(stream);
            }

            var host = new BatchHost(_engine.SpriteNames);
            var runtime = new SonolusPlayRuntime(_engine, level.PlayableBy(_engine), host, 16.0 / 9.0);
            runtime.Prepare();
            var autoplay = new SonolusAutoplay(runtime);
            int quads = 0;
            const double STEP = 1 / 30.0;
            for (double time = -1; time < 20; time += STEP)
            {
                host.Batch.Clear();
                runtime.Step(time, STEP, autoplay.Touches(time, STEP));
                host.Batch.Sort();
                quads = Math.Max(quads, host.Batch.Count);
                for (int i = 0; i < host.Batch.Count * 4; i++)
                {
                    Assert.That(host.Batch.TextureRects[i], Is.InRange(0f, 1f), $"t={time:0.00}");
                }
            }

            Assert.That(quads, Is.GreaterThan(100));
        }

        private static SkinPiece Cell(string name) => (SkinPiece)SonolusSpriteStyle.For(name).Region;

        private static bool IsRecoloured(string name)
        {
            string last = name.Substring(name.LastIndexOf(' ') + 1);
            bool colour = last == "Black" || last == "Blue" || last == "Cyan" || last == "Green" || last == "Neutral" ||
                          last == "Purple" || last == "Red" || last == "Yellow";
            return colour && (name.Contains(" Note ") || name.Contains("Flick Arrow"));
        }

        /// <summary>A flat body from x0 to x1 one unit high, cut the way upstream cuts it, at the given end width.</summary>
        private static void DrawBody(SonolusQuadBatch batch, double x0, double x1, double end, double z)
        {
            double cut = Math.Min(end, (x1 - x0) / 2);
            batch.Draw(0, x0, 0, x0, 1, x0 + cut, 1, x0 + cut, 0, z, 1);
            batch.Draw(1, x0 + cut, 0, x0 + cut, 1, x1 - cut, 1, x1 - cut, 0, z, 1);
            batch.Draw(2, x1 - cut, 0, x1 - cut, 1, x1, 1, x1, 0, z, 1);
        }

        private static void Reslice(double lanes, bool slim, out double left, out double middle, out double right, out double endShare)
        {
            double end = Math.Min(slim ? SonolusSkinGeometry.UPSTREAM_SLIM_END_LANES : SonolusSkinGeometry.UPSTREAM_END_LANES, lanes / 2);
            double[] leftSlice = { 0, 0, 0, 1, end, 1, end, 0 };
            double[] rightSlice = { lanes - end, 0, lanes - end, 1, lanes, 1, lanes, 0 };
            var slices = new double[24];
            SonolusSkinGeometry.Reslice(leftSlice, rightSlice, slim, slices, out endShare);
            left = slices[6] - slices[0];
            middle = slices[14] - slices[8];
            right = slices[22] - slices[16];
        }

        private static string Ascii(byte[] bytes, int offset, int count) => System.Text.Encoding.ASCII.GetString(bytes, offset, count);

        private static int BigEndian(byte[] bytes, int offset) =>
            (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];

        private sealed class BatchHost : NullSonolusPlayHost
        {
            public BatchHost(IReadOnlyList<string> names)
            {
                Batch = new SonolusQuadBatch(names);
            }

            public SonolusQuadBatch Batch { get; }

            public override bool HasSprite(int spriteId) => Batch.HasSprite(spriteId);

            public override void Draw(int spriteId, double x1, double y1, double x2, double y2, double x3, double y3, double x4,
                double y4, double z, double alpha) =>
                Batch.Draw(spriteId, x1, y1, x2, y2, x3, y3, x4, y4, z, alpha);
        }
    }
}
