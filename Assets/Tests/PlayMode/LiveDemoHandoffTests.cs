using System;
using System.Collections;
using System.Threading;
using NUnit.Framework;
using OpenSekai.App.UI;
using OpenSekai.Shared.Settings;
using Sekai.Core.Live;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace OpenSekai.Tests.PlayMode
{
    /// <summary>
    /// A demo that another one paused plays on once that one goes (code review X-A1), into its own
    /// texture; when its page destroyed that texture meanwhile, it stays held instead of drawing over the
    /// screen.
    /// </summary>
    public sealed class LiveDemoHandoffTests
    {
        [UnityTest]
        public IEnumerator APausedDemoPlaysOnIntoItsTextureOrStaysHeldWhenTheTextureIsGone()
        {
            var parent = new GameObject("Demo handoff");
            var first = new RenderTexture(64, 36, 24);
            var second = new RenderTexture(64, 36, 24);
            var third = new RenderTexture(64, 36, 24);
            LiveDemoController a = null, b = null, c = null;
            try
            {
                yield return Start(parent.transform, first, demo => a = demo);
                Assert.That(LiveDemoController.Current, Is.SameAs(a));
                Assert.That(a.IsHeld, Is.False);

                yield return Start(parent.transform, second, demo => b = demo);
                Assert.That(LiveDemoController.Current, Is.SameAs(b));
                Assert.That(a.IsHeld, Is.True, "the first demo waits while the second one plays");

                // Its page released the GPU side meanwhile: it is made again and drawn into.
                LogAssert.Expect(LogType.Error, "Releasing render texture that is set as Camera.targetTexture!");
                first.Release();
                Object.Destroy(b.gameObject);
                yield return null;
                yield return null;
                Assert.That(a.IsHeld, Is.False);
                Assert.That(LiveDemoController.Current, Is.SameAs(a));
                Assert.That(a.BaseCamera.targetTexture, Is.SameAs(first));
                Assert.That(first.IsCreated(), Is.True);

                // Its page destroyed the texture: nothing to draw into, so no drawing over the screen.
                yield return Start(parent.transform, third, demo => c = demo);
                Assert.That(a.IsHeld, Is.True);
                Object.Destroy(first);
                yield return null;
                Object.Destroy(c.gameObject);
                yield return null;
                yield return null;
                Assert.That(a.IsHeld, Is.True, "a demo without its texture stays held");
                Assert.That(a.BaseCamera == null || !a.BaseCamera.enabled, Is.True, "its camera would draw on the display");
            }
            finally
            {
                Object.Destroy(parent);
                if (first != null) Object.Destroy(first);
                Object.Destroy(second);
                Object.Destroy(third);
            }
        }

        private static IEnumerator Start(Transform parent, RenderTexture target, Action<LiveDemoController> done)
        {
            var settings = LiveSettingsStore.Shared.CaptureSnapshot().ToLegacyData();
            var boot = PackDemo.CreateBoot(settings, PackDemoChart.Empty(), "Demo handoff", null);
            var awaiter = LiveDemoController.CreateAsync(parent, Vector3.zero, boot, target, CancellationToken.None, stageOnly: true)
                .GetAwaiter();
            float until = Time.realtimeSinceStartup + 30f;
            while (!awaiter.IsCompleted)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(until), "starting a demo");
                yield return null;
            }
            done(awaiter.GetResult());
        }
    }
}
