using System;
using System.IO;
using Newtonsoft.Json;
using NUnit.Framework;
using OpenSekai.App.Library;
using OpenSekai.Shared.Playback;

namespace OpenSekai.Tests.EditMode.Packages
{
    /// <summary>
    /// A new run is folded into its package's summary in memory and saved as a snapshot: the history
    /// file is only folded in full when there is no snapshot, or on a reload (the refresh button).
    /// </summary>
    public class PlayHistorySummaryCacheTests
    {
        private string _root;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "opensekai-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _path = Path.Combine(_root, "PlayHistory.jsonl");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        private static CustomMusicScorePlayHistoryRecord Run(string key, int score, string playedAt)
        {
            return new CustomMusicScorePlayHistoryRecord { ScoreKey = key, TotalScore = score, PlayedAtUtc = playedAt };
        }

        private void WriteExisting(params CustomMusicScorePlayHistoryRecord[] records)
        {
            foreach (CustomMusicScorePlayHistoryRecord record in records)
            {
                File.AppendAllText(_path, JsonConvert.SerializeObject(record) + Environment.NewLine);
            }
        }

        [Test]
        public void ALowerRunKeepsTheBestButMovesLastPlayedAndCount()
        {
            WriteExisting(Run("a", 300, "2026-11-01T00:00:00Z"), Run("b", 100, "2026-11-02T00:00:00Z"));
            var cache = new PlayHistorySummaryCache();

            CustomMusicScorePlayHistorySummary summary = cache.Append(_path, Run("a", 200, "2026-11-16T00:00:00Z"));

            Assert.That(summary.Best.TotalScore, Is.EqualTo(300));
            Assert.That(summary.LastPlayedAtUtc, Is.EqualTo("2026-11-16T00:00:00Z"));
            Assert.That(summary.PlayCount, Is.EqualTo(2));
            Assert.That(cache.Load(_path)["b"].PlayCount, Is.EqualTo(1), "other packages are untouched");
        }

        [Test]
        public void PublishedSummaryCannotChangeTheNextSnapshot()
        {
            var cache = new PlayHistorySummaryCache();
            var run = Run("a", 300, "2026-11-01");
            var first = cache.Append(_path, run);
            var queried = (System.Collections.Generic.IDictionary<string, CustomMusicScorePlayHistorySummary>)cache.Load(_path);
            Assert.Throws<NotSupportedException>(() => queried.Remove("a"));
            cache.Append(_path, Run("a", 100, "2026-11-02"));

            Assert.That(first.PlayCount, Is.EqualTo(1));
            Assert.That(new PlayHistorySummaryCache().Load(_path)["a"].Best.TotalScore, Is.EqualTo(300));
        }

        [Test]
        public void FailedAndAbandonedRunsCountAsPlaysButNeverAsTheBest()
        {
            var cache = new PlayHistorySummaryCache();
            var failed = new CustomMusicScorePlayHistoryRecord
                { ScoreKey = "a", TotalScore = 900, PlayedAtUtc = "2026-11-01T00:00:00Z", EndReason = PlayResultKind.Failed };
            CustomMusicScorePlayHistorySummary summary = cache.Append(_path, failed);
            // A chart only ever failed has plays and a last-played time, and no best (X-D1).
            Assert.That(summary.Best, Is.Null);
            Assert.That(summary.PlayCount, Is.EqualTo(1));
            Assert.That(new PlayHistorySummaryCache().Load(_path)["a"].PlayCount, Is.EqualTo(1), "the snapshot keeps it");

            cache.Append(_path, Run("a", 300, "2026-11-02T00:00:00Z"));
            var retired = new CustomMusicScorePlayHistoryRecord
                { ScoreKey = "a", TotalScore = 950, PlayedAtUtc = "2026-11-03T00:00:00Z", EndReason = PlayResultKind.Retired };
            summary = cache.Append(_path, retired);
            Assert.That(summary.Best.TotalScore, Is.EqualTo(300));
            Assert.That(summary.LastPlayedAtUtc, Is.EqualTo("2026-11-03T00:00:00Z"));
            Assert.That(summary.PlayCount, Is.EqualTo(3));
            var fromFile = CustomMusicScorePlayHistoryStorage.Summarize(File.ReadLines(_path))["a"];
            Assert.That((fromFile.Best.TotalScore, fromFile.PlayCount), Is.EqualTo((300, 3)));
        }

        [Test]
        public void AHigherRunBecomesTheBest()
        {
            WriteExisting(Run("a", 300, "2026-11-01T00:00:00Z"));
            var cache = new PlayHistorySummaryCache();

            CustomMusicScorePlayHistorySummary summary = cache.Append(_path, Run("a", 400, "2026-11-16T00:00:00Z"));

            Assert.That(summary.Best.TotalScore, Is.EqualTo(400));
            Assert.That(summary.PlayCount, Is.EqualTo(2));
        }

        [Test]
        public void AppendsAreFoldedWithoutReadingTheFileAgain()
        {
            var cache = new PlayHistorySummaryCache();
            var loaded = cache.Load(_path);

            cache.Append(_path, Run("a", 100, "2026-11-16T00:00:00Z"));
            cache.Append(_path, Run("a", 250, "2026-11-16T00:01:00Z"));

            Assert.That(cache.Load(_path), Is.SameAs(loaded));
            var fromFile = CustomMusicScorePlayHistoryStorage.Summarize(File.ReadLines(_path));
            Assert.That(loaded["a"].Best.TotalScore, Is.EqualTo(fromFile["a"].Best.TotalScore));
            Assert.That(loaded["a"].PlayCount, Is.EqualTo(fromFile["a"].PlayCount));
        }

        [Test]
        public void AFileChangedElsewhereOnlyShowsAfterAReload()
        {
            WriteExisting(Run("a", 100, "2026-11-01T00:00:00Z"));
            var cache = new PlayHistorySummaryCache();
            cache.Load(_path);

            WriteExisting(Run("c", 900, "2026-11-02T00:00:00Z"));

            Assert.That(cache.Load(_path).ContainsKey("c"), Is.False);
            Assert.That(cache.Reload(_path).ContainsKey("c"), Is.True);
            Assert.That(new PlayHistorySummaryCache().Load(_path).ContainsKey("c"), Is.True, "the reload saved the snapshot");
        }

        [Test]
        public void ACurrentSnapshotCanLoadWithoutOpeningTheHistory()
        {
            var cache = new PlayHistorySummaryCache();
            cache.Append(_path, Run("a", 100, "2026-11-01T00:00:00Z"));
            using (File.Open(_path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var relaunched = new PlayHistorySummaryCache().Load(_path);
                Assert.That(relaunched["a"].PlayCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void ANewLaunchIncludesRunsWrittenAfterTheSnapshot()
        {
            var cache = new PlayHistorySummaryCache();
            cache.Append(_path, Run("a", 100, "2026-11-01T00:00:00Z"));
            WriteExisting(Run("a", 250, "2026-11-02T00:00:00Z"));

            var relaunched = new PlayHistorySummaryCache().Load(_path);

            Assert.That(File.Exists(PlayHistorySummaryCache.SnapshotPathOf(_path)), Is.True);
            Assert.That(relaunched["a"].Best.TotalScore, Is.EqualTo(250));
            Assert.That(relaunched["a"].PlayCount, Is.EqualTo(2));
            Assert.That(relaunched["a"].LastPlayedAtUtc, Is.EqualTo("2026-11-02T00:00:00Z"));
        }

        [Test]
        public void AnInterruptedLineDoesNotSwallowTheNextCompletedRun()
        {
            var cache = new PlayHistorySummaryCache();
            cache.Append(_path, Run("a", 100, "2026-11-01T00:00:00Z"));
            File.AppendAllText(_path, "{\"scoreKey\":");
            var summary = cache.Append(_path, Run("a", 250, "2026-11-02T00:00:00Z"));

            Assert.That(summary.PlayCount, Is.EqualTo(2));
            var rebuilt = new PlayHistorySummaryCache().Reload(_path)["a"];
            Assert.That(rebuilt.PlayCount, Is.EqualTo(2));
            Assert.That(rebuilt.Best.TotalScore, Is.EqualTo(250));
        }
    }
}
