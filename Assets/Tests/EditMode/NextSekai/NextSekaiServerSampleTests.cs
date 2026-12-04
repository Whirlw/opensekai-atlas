using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using OpenSekai.Charts;
using OpenSekai.Infrastructure.Charts;
using OpenSekai.NextSekai;

namespace OpenSekai.Tests.EditMode.NextSekai
{
    /// <summary>
    /// Runs downloaded server levels through the path a dynamic-stage live takes: read and classify the chart as
    /// PlayService does, load it as a Sonolus level, drop the ignored entities as the controller does, prepare
    /// the runtime and autoplay it to the end. Each level gets one outcome; the table goes to
    /// TestResults/next-sekai/server-samples.tsv. The test fails for a level that does not load or does not play
    /// to the end; one that autoplay does not play all Perfect (a gimmick that wants a held finger to dodge
    /// damage notes) is only listed. Community levels are not MIT and never enter the repository:
    /// <c>OPENSEKAI_NEXT_SEKAI_SAMPLES</c> names a local directory with one folder per level, each holding
    /// level-data.json.gz.
    /// </summary>
    [Explicit("Needs downloaded server levels in OPENSEKAI_NEXT_SEKAI_SAMPLES.")]
    public class NextSekaiServerSampleTests
    {
        private const string ENGINE_DIRECTORY = "Assets/Game/Resources/NextSekai";
        private const string REPORT_PATH = "TestResults/next-sekai/server-samples.tsv";
        private const double FPS = 60;
        private const double LEVEL_BUDGET_SECONDS = 600;

        [Test]
        public void ServerLevelsAutoplayToTheEnd()
        {
            string root = Environment.GetEnvironmentVariable("OPENSEKAI_NEXT_SEKAI_SAMPLES");
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                Assert.Ignore("Set OPENSEKAI_NEXT_SEKAI_SAMPLES to a directory of downloaded levels.");
            }

            SonolusEngine engine;
            using (var play = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EnginePlay.bytes")))
            using (var configuration = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EngineConfiguration.bytes")))
            {
                engine = SonolusEngine.Load(play, configuration,
                    File.ReadAllBytes(Path.Combine(ENGINE_DIRECTORY, "EngineRom.bytes")));
            }

            string filter = Environment.GetEnvironmentVariable("OPENSEKAI_NEXT_SEKAI_SAMPLE_FILTER");
            var rows = new List<(string Level, string Category, string Detail)>();
            foreach (string directory in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal))
            {
                string path = Path.Combine(directory, "level-data.json.gz");
                if (!File.Exists(path)) continue;
                string name = Path.GetFileName(directory);
                if (!string.IsNullOrEmpty(filter) && name.IndexOf(filter, StringComparison.Ordinal) < 0) continue;
                var (category, detail) = Run(engine, path);
                rows.Add((name, category, detail));
                TestContext.Progress.WriteLine($"{name}\t{category}\t{detail}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(REPORT_PATH));
            var report = new StringBuilder("level\tcategory\tdetail\n");
            foreach (var row in rows) report.Append(row.Level).Append('\t').Append(row.Category).Append('\t').Append(row.Detail).Append('\n');
            File.WriteAllText(REPORT_PATH, report.ToString());

            var summary = rows.GroupBy(r => r.Category).OrderByDescending(g => g.Count())
                .Select(g => $"{g.Key}: {g.Count()} (e.g. {g.First().Level})");
            TestContext.WriteLine(string.Join("\n", summary));
            Assert.That(rows.Where(r => r.Category != "ok" && r.Category != "not-dynamic" && r.Category != "not-perfect")
                .Select(r => $"{r.Level}: {r.Category} {r.Detail}"), Is.Empty);
        }

        private static (string Category, string Detail) Run(SonolusEngine engine, string path)
        {
            NextRushChart chart;
            try
            {
                chart = NextRushChartLoader.ReadFile(path);
            }
            catch (Exception exception)
            {
                return ("read", Flat(exception));
            }

            var report = NextRushCompatibility.Analyze(chart);
            if (!report.HasDynamicStage) return ("not-dynamic", "");
            if (!report.IsDynamicStagePlayable)
            {
                return ("classify", string.Join("; ", report.InvalidData.Concat(report.UnsupportedFeatures
                    .Where(f => f.StartsWith("未知实体", StringComparison.Ordinal)))));
            }

            SonolusPlayRuntime runtime;
            try
            {
                SonolusLevel level;
                using (var stream = File.OpenRead(path)) level = SonolusLevel.Load(stream);
                runtime = new SonolusPlayRuntime(engine, level.PlayableBy(engine), new NullSonolusPlayHost(), 16.0 / 9.0);
            }
            catch (Exception exception)
            {
                return ("load", Flat(exception));
            }

            try
            {
                runtime.Prepare();
            }
            catch (Exception exception)
            {
                return ("prepare", Flat(exception));
            }

            var tally = new SonolusJudgmentTally(runtime, auto: true);
            var autoplay = new SonolusAutoplay(runtime);
            double end = 0;
            for (int e = 0; e < runtime.LevelEntityCount; e++)
            {
                if (!engine.Archetypes[runtime.ArchetypeOf(e)].HasInput) continue;
                end = Math.Max(end, runtime.EntityData(e, SonolusAutoplay.NOTE_TARGET_TIME));
            }

            double deltaTime = 1 / FPS;
            var clock = Stopwatch.StartNew();
            double time = -2;
            int frames = 0;
            try
            {
                for (; time < end + 10 && tally.Remaining > 0; time += deltaTime, frames++)
                {
                    runtime.Step(time, deltaTime, autoplay.Touches(time, deltaTime));
                    tally.Update();
                    if (clock.Elapsed.TotalSeconds > LEVEL_BUDGET_SECONDS)
                    {
                        return ("slow", $"stopped at {time:0.0}s of {end:0.0}s after {clock.Elapsed.TotalSeconds:0}s");
                    }
                }
            }
            catch (Exception exception)
            {
                return ("step", $"at {time:0.000}s: {Flat(exception)}");
            }

            var score = tally.Score;
            double msPerFrame = clock.Elapsed.TotalMilliseconds / Math.Max(1, frames);
            string stats = $"{tally.NoteCount} notes, {end:0.0}s, {msPerFrame:0.00} ms/frame";
            if (tally.Remaining > 0) return ("unjudged", $"{tally.Remaining} of {tally.NoteCount} never judged; {stats}");
            int notPerfect = tally.NoteCount - score.autoCount;
            if (notPerfect > 0)
            {
                var notes = new List<string>();
                for (int e = 0; e < runtime.LevelEntityCount && notes.Count < 5; e++)
                {
                    if (!engine.Archetypes[runtime.ArchetypeOf(e)].HasInput) continue;
                    if (runtime.EntityInput(e, 0) == SonolusJudgmentTally.JUDGMENT_PERFECT) continue;
                    notes.Add($"{engine.Archetypes[runtime.ArchetypeOf(e)].Name} at " +
                        $"{runtime.EntityData(e, SonolusAutoplay.NOTE_TARGET_TIME):0.000}s judged {runtime.EntityInput(e, 0)}");
                }

                return ("not-perfect", $"{notPerfect} notes not Perfect ({string.Join(", ", notes)}); {stats}");
            }
            return ("ok", stats);
        }

        private static string Flat(Exception exception)
        {
            string at = exception.StackTrace?.Split('\n').FirstOrDefault()?.Trim() ?? "";
            return $"{exception.GetType().Name}: {exception.Message} {at}".Replace('\t', ' ').Replace('\n', ' ');
        }
    }
}
