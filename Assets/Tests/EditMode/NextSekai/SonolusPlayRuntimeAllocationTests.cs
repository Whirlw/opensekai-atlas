using System.IO;
using NUnit.Framework;
using OpenSekai.NextSekai;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace OpenSekai.Tests.EditMode.NextSekai
{
    /// <summary>
    /// A frame of the dynamic-stage live allocates nothing once the interpreter's memory blocks have grown: the
    /// interpreter, autoplay's touches and the judgment tally, as NextSekaiLiveController runs them.
    /// </summary>
    public class SonolusPlayRuntimeAllocationTests
    {
        private const string ENGINE_DIRECTORY = "Assets/Game/Resources/NextSekai";
        private const double DELTA = 1.0 / 60;

        [Test]
        public void AFrameAllocatesNothingOnceWarm()
        {
            SonolusEngine engine;
            using (var play = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EnginePlay.bytes")))
            using (var configuration = File.OpenRead(Path.Combine(ENGINE_DIRECTORY, "EngineConfiguration.bytes")))
            {
                engine = SonolusEngine.Load(play, configuration, File.ReadAllBytes(Path.Combine(ENGINE_DIRECTORY, "EngineRom.bytes")));
            }

            SonolusLevel level;
            using (var stream = File.OpenRead("Tools/fixtures/next-sekai-stage/lane-color-demo/level-data.json.gz"))
            {
                level = SonolusLevel.Load(stream);
            }

            var runtime = new SonolusPlayRuntime(engine, level, new NullSonolusPlayHost(), 16.0 / 9.0);
            runtime.Prepare();
            var autoplay = new SonolusAutoplay(runtime);
            var tally = new SonolusJudgmentTally(runtime);
            int frame = 0;
            for (; frame < 600; frame++) Frame(runtime, autoplay, tally, frame);

            Assert.That(() =>
            {
                for (int i = 0; i < 600; i++, frame++) Frame(runtime, autoplay, tally, frame);
            }, Is.Not.AllocatingGCMemory());
            Assert.That(tally.Score.perfectCount, Is.GreaterThan(0), "autoplay should have hit notes meanwhile");
        }

        private static void Frame(SonolusPlayRuntime runtime, SonolusAutoplay autoplay, SonolusJudgmentTally tally, int frame)
        {
            double time = frame * DELTA;
            runtime.Step(time, DELTA, autoplay.Touches(time, DELTA));
            tally.Update();
        }
    }
}
