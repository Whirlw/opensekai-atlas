using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using OpenSekai.NextSekai;

namespace OpenSekai.Tests.Core
{
    /// <summary>
    /// Plays the upstream Next SEKAI test levels with <see cref="SonolusAutoplay"/>: the engine judges the planned
    /// touches itself, so every scored note should come out Perfect and no damage note should be hit.
    /// </summary>
    public class NextSekaiAutoplayTests
    {
        private const string ENGINE_DIRECTORY = "Assets/Game/Resources/NextSekai";
        private const string FIXTURE_DIRECTORY = "Tools/fixtures/next-sekai-stage";
        private const double FPS = 60;

        private static SonolusEngine _engine;

        private static readonly string[] _levels =
        {
            "arc-test", "color-demo", "elevation-demo", "note-elevation-test", "mask-notes-test", "test", "easing-demo",
            "lane-color-demo",
        };

        private static IEnumerable<string> Levels => _levels;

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
        public void NoteOffsetsMatchThePinnedEngine()
        {
            JObject layout;
            using (var stream = File.OpenRead(Path.Combine(FIXTURE_DIRECTORY, "engine-layout.json.gz")))
            {
                layout = SonolusEngineFile.ReadObject(stream);
            }

            int notes = 0;
            foreach (var archetype in _engine.Archetypes.Where(a => a.Name.EndsWith("Note", StringComparison.Ordinal)))
            {
                var fields = (JObject)layout["archetypes"][archetype.Name];
                Assert.That((int)fields["data"]["target_time"], Is.EqualTo(SonolusAutoplay.NOTE_TARGET_TIME), archetype.Name);
                Assert.That((int)fields["shared"]["hitbox.bounds.bl.x"], Is.EqualTo(SonolusAutoplay.NOTE_HITBOX_BOUNDS), archetype.Name);
                notes++;
            }

            Assert.That(notes, Is.GreaterThan(60));
        }

        [TestCaseSource(nameof(Levels))]
        public void AutoplayHitsEveryNotePerfect(string level)
        {
            SonolusLevel sonolusLevel;
            using (var stream = File.OpenRead(Path.Combine(FIXTURE_DIRECTORY, level, "level-data.json.gz")))
            {
                sonolusLevel = SonolusLevel.Load(stream);
            }

            var runtime = new SonolusPlayRuntime(_engine, sonolusLevel, new NullSonolusPlayHost(), 16.0 / 9.0);
            runtime.Prepare();
            var autoplay = new SonolusAutoplay(runtime);
            var scored = new List<int>();
            double end = 0;
            for (int e = 0; e < runtime.LevelEntityCount; e++)
            {
                if (!_engine.Archetypes[runtime.ArchetypeOf(e)].HasInput) continue;
                scored.Add(e);
                end = Math.Max(end, runtime.EntityData(e, SonolusAutoplay.NOTE_TARGET_TIME));
            }

            Assert.That(scored, Is.Not.Empty);
            double deltaTime = 1 / FPS;
            for (int n = 0; n * deltaTime < end + 3 && scored.Any(e => runtime.StateOf(e) != SonolusPlayRuntime.STATE_DESPAWNED); n++)
            {
                double time = n * deltaTime;
                runtime.Step(time, deltaTime, autoplay.Touches(time, deltaTime));
            }

            var failures = new List<string>();
            foreach (int e in scored)
            {
                string name = _engine.Archetypes[runtime.ArchetypeOf(e)].Name;
                double judgment = runtime.EntityInput(e, 0);
                if (runtime.StateOf(e) == SonolusPlayRuntime.STATE_DESPAWNED && judgment == SonolusJudgmentTally.JUDGMENT_PERFECT)
                {
                    continue;
                }

                failures.Add($"{name} #{e} at {runtime.EntityData(e, SonolusAutoplay.NOTE_TARGET_TIME):0.000}: " +
                    $"state {runtime.StateOf(e)}, judgment {judgment}, accuracy {runtime.EntityInput(e, 1):0.0000}");
            }

            Assert.That(failures, Is.Empty, $"{level}: {failures.Count} of {scored.Count} notes not Perfect\n" +
                string.Join("\n", failures.Take(25)));
        }
    }
}
