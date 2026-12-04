using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenSekai.NextSekai;

namespace OpenSekai.Tests.Core
{
    /// <summary>
    /// <see cref="SonolusJudgmentTally"/> scores a dynamic-stage run from the engine's own judgments by the
    /// project's cumulative rules.
    /// </summary>
    public class SonolusJudgmentTallyTests
    {
        private const string ENGINE_DIRECTORY = "Assets/Game/Resources/NextSekai";
        private const string FIXTURE_DIRECTORY = "Tools/fixtures/next-sekai-stage";
        private const double DELTA_TIME = 1.0 / 60.0;

        private static SonolusEngine _engine;

        [OneTimeSetUp]
        public void LoadEngine()
        {
            if (_engine != null) return;
            using (var play = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EnginePlay.bytes")))
            using (var configuration = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EngineConfiguration.bytes")))
            {
                _engine = SonolusEngine.Load(play, configuration, File.ReadAllBytes(Path.Combine(ENGINE_DIRECTORY, "EngineRom.bytes")));
            }
        }

        [Test]
        public void AnAutoplayRunScoresAMillionWithAFullCombo()
        {
            var runtime = Prepare("color-demo");
            var autoplay = new SonolusAutoplay(runtime);
            var tally = new SonolusJudgmentTally(runtime, auto: true);
            Run(runtime, tally, autoplay);

            var score = tally.Score;
            Assert.That(tally.Remaining, Is.Zero);
            Assert.That(score.autoCount, Is.EqualTo(tally.NoteCount), "autoplay counts its notes as auto, as ScoreLogic does");
            Assert.That(score.perfectCount, Is.Zero);
            Assert.That(score.totalScore, Is.EqualTo(1_000_000));
            Assert.That(score.maxCombo, Is.EqualTo(tally.NoteCount));
        }

        [Test]
        public void EachCountedNoteIsRaisedWithThePointsItAdded()
        {
            var runtime = Prepare("color-demo");
            var tally = new SonolusJudgmentTally(runtime);
            int raised = 0, points = 0, misses = 0;
            tally.Judged += (judgment, added) =>
            {
                raised++;
                points += added;
                if (judgment == SonolusJudgmentTally.JUDGMENT_MISS) misses++;
                Assert.That(tally.Score.totalScore, Is.EqualTo(points), "the score already includes the raised note");
            };
            Run(runtime, tally, null);

            Assert.That(raised, Is.EqualTo(tally.NoteCount));
            Assert.That(points, Is.EqualTo(tally.Score.totalScore));
            Assert.That(misses, Is.EqualTo(tally.Score.missCount));
        }

        [Test]
        public void WithoutFingersOnlyTheAvoidedDamageNotesScore()
        {
            var runtime = Prepare("color-demo");
            var tally = new SonolusJudgmentTally(runtime);
            Run(runtime, tally, null);

            int damage = Enumerable.Range(0, runtime.LevelEntityCount)
                .Count(e => _engine.Archetypes[runtime.ArchetypeOf(e)].HasInput
                    && _engine.Archetypes[runtime.ArchetypeOf(e)].Name.Contains("Damage"));
            var score = tally.Score;
            Assert.That(tally.Remaining, Is.Zero);
            Assert.That(score.perfectCount, Is.EqualTo(damage), "an untouched damage note counts as avoided");
            Assert.That(score.missCount, Is.EqualTo(tally.NoteCount - damage));
            Assert.That(score.greatCount + score.goodCount, Is.Zero);
            // Each note is worth about 1,000,000 / n; the damage notes alone add up to about that share.
            Assert.That(score.totalScore, Is.EqualTo(1_000_000.0 * damage / tally.NoteCount).Within(damage + 1));
            Assert.That(score.maxCombo, Is.LessThanOrEqualTo(damage));
        }

        private static SonolusPlayRuntime Prepare(string level)
        {
            SonolusLevel sonolusLevel;
            using (var stream = File.OpenRead(Path.Combine(FIXTURE_DIRECTORY, level, "level-data.json.gz")))
            {
                sonolusLevel = SonolusLevel.Load(stream);
            }

            var runtime = new SonolusPlayRuntime(_engine, sonolusLevel, new NullSonolusPlayHost(), 16.0 / 9.0);
            runtime.Prepare();
            return runtime;
        }

        private static void Run(SonolusPlayRuntime runtime, SonolusJudgmentTally tally, SonolusAutoplay autoplay)
        {
            for (int n = 0; tally.Remaining > 0; n++)
            {
                Assert.That(n, Is.LessThan(60 * 120), "the level should be judged within two minutes");
                double time = n * DELTA_TIME;
                runtime.Step(time, DELTA_TIME, autoplay != null ? autoplay.Touches(time, DELTA_TIME) : ReadOnlySpan<SonolusTouch>.Empty);
                tally.Update();
            }
        }
    }
}
