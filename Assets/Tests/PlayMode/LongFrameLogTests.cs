using System.Collections;
using System.Diagnostics;
using System.Text;
using System.Threading;
using NUnit.Framework;
using OpenSekai.Diagnostics;
using OpenSekai.Shared.Diagnostics;
using UnityEngine.LowLevel;
using UnityEngine.TestTools;

namespace OpenSekai.Tests.PlayMode
{
    public sealed class LongFrameLogTests
    {
        [TearDown]
        public void TearDown()
        {
            LongFrameLog.Remove();
            FrameSpans.Active = false;
            FrameSpans.Drain(null, 0d);
        }

        [Test]
        public void SpansAreKeptOnlyWhileSomeoneListens()
        {
            var text = new StringBuilder();
            FrameSpans.Active = false;
            using (FrameSpans.Measure("idle")) Thread.Sleep(3);
            FrameSpans.Drain(text, 0d);
            Assert.That(text.ToString(), Is.Empty);

            FrameSpans.Active = true;
            using (FrameSpans.Measure("work")) Thread.Sleep(3);
            using (FrameSpans.Measure("work")) Thread.Sleep(3);
            using (FrameSpans.Measure("page", "step1")) Thread.Sleep(3);
            using (FrameSpans.Measure("quick")) { }
            FrameSpans.Drain(text, 1d);
            Assert.That(text.ToString(), Does.Match(@"^ work=\d+\.\d page:step1=\d+\.\d$"), "the same label adds up; a short span is left out");

            text.Clear();
            FrameSpans.Drain(text, 0d);
            Assert.That(text.ToString(), Is.Empty, "a drain forgets what it reported");
        }

        [Test]
        public void ALineNamesTheStretchesTheSpansAndTheGlyphs()
        {
            long tick = Stopwatch.Frequency / 1000;
            var stamps = new long[13];
            stamps[0] = 1000 * tick;
            stamps[4] = 1002 * tick;
            stamps[9] = 1042 * tick;
            stamps[10] = 1092 * tick;
            FrameSpans.Active = true;
            using (FrameSpans.Measure("ShopScreen", "step2")) Thread.Sleep(2);

            string line = LongFrameLog.Describe(stamps, 1092 * tick + tick / 2, 3, 1, new StringBuilder());

            Assert.That(line, Does.StartWith("[LongFrame] ms=92.5 glyphs=+3 gc=1 | init=2.0 update=40.0 canvases=50.0 | ShopScreen:step2="));
        }

        [Test]
        public void AWindowLineGivesEachStretchsMeanOverItsFrames()
        {
            var sums = new double[13];
            sums[4] = 3.0;
            sums[6] = 1.2;
            sums[9] = 0.01;

            string line = LongFrameLog.DescribeWindow(sums, 4, new StringBuilder());

            Assert.That(line, Is.EqualTo("[FrameWork] frames=4 | update=0.75 lateUpdate=0.30"), "a stretch under 0.01 ms is left out");
        }

        [UnityTest]
        public IEnumerator InstallingAndRemovingLeavesThePlayerLoopAsItWas()
        {
            // The HUD may have it installed already, when both switches are on in this editor.
            LongFrameLog.Remove();
            int before = CountSystems(PlayerLoop.GetCurrentPlayerLoop());
            LongFrameLog.Install();
            LongFrameLog.Install();
            Assert.That(CountSystems(PlayerLoop.GetCurrentPlayerLoop()), Is.EqualTo(before + 13));
            Assert.That(FrameSpans.Active, Is.True);
            yield return null;
            yield return null;

            LongFrameLog.Remove();
            Assert.That(CountSystems(PlayerLoop.GetCurrentPlayerLoop()), Is.EqualTo(before));
            Assert.That(FrameSpans.Active, Is.False);
        }

        [UnityTest]
        public IEnumerator EachCamerasRenderIsASpanUnderItsName()
        {
            LongFrameLog.Remove();
            LongFrameLog.Install();
            var camera = new UnityEngine.GameObject("SpanProbeCamera", typeof(UnityEngine.Camera)).GetComponent<UnityEngine.Camera>();
            camera.enabled = false;
            var target = new UnityEngine.RenderTexture(64, 64, 16);
            camera.targetTexture = target;
            try
            {
                yield return null;
                FrameSpans.Drain(null, 0d);
                camera.Render();
                var text = new StringBuilder();
                FrameSpans.Drain(text, 0d);
                Assert.That(text.ToString(), Does.Match(@"(^| )camera:SpanProbeCamera=\d+\.\d"));

                LongFrameLog.Remove();
                FrameSpans.Active = true;
                camera.Render();
                text.Clear();
                FrameSpans.Drain(text, 0d);
                Assert.That(text.ToString(), Does.Not.Contain("camera:"), "removed, it no longer times cameras");
            }
            finally
            {
                camera.targetTexture = null;
                UnityEngine.Object.Destroy(camera.gameObject);
                target.Release();
                UnityEngine.Object.Destroy(target);
            }
        }

        private static int CountSystems(PlayerLoopSystem system)
        {
            int count = 1;
            if (system.subSystemList == null) return count;
            foreach (PlayerLoopSystem child in system.subSystemList) count += CountSystems(child);
            return count;
        }
    }
}
