using System.Collections;
using System.IO;
using NUnit.Framework;
using OpenSekai.NextSekai;
using OpenSekai.NextSekai.Live;
using OpenSekai.Shared.Playback;
using Sekai;
using UnityEngine;
using UnityEngine.TestTools;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace OpenSekai.Tests.PlayMode
{
    /// <summary>
    /// The dynamic-stage scene end to end: an upstream test level (no music, so the clock runs free) is played by
    /// autoplay from boot to result. Frames on a few beats are written to TestResults/next-sekai for a look.
    /// </summary>
    public sealed class NextSekaiLiveTests
    {
        private const string LEVEL = "arc-test";
        private static readonly double[] _snapshots = { 2.0, 5.0, 8.0 };

        [UnityTest]
        public IEnumerator AutoplayPlaysADynamicStageLevelToAFullScore()
        {
            SonolusLevel level;
            using (var stream = File.OpenRead(Path.Combine("Tools/fixtures/next-sekai-stage", LEVEL, "level-data.json.gz")))
            {
                level = SonolusLevel.Load(stream);
            }

            PlayResultHandoff.Clear();
            NextSekaiBoot.Publish(new NextSekaiBootData
            {
                Level = level, BgmOffset = level.BgmOffset, IsAuto = true, Title = LEVEL,
                ReturnScene = SceneManager.Scene.None,
            });
            UnitySceneManager.LoadScene("NextSekaiLive");
            yield return null;

            string output = Path.GetFullPath(Path.Combine("TestResults", "next-sekai"));
            Directory.CreateDirectory(output);
            NextSekaiLiveController live = null;
            int shot = 0;
            float until = Time.realtimeSinceStartup + 60f;
            while (PlayResultHandoff.Pending == null)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(until), "the level should end within a minute");
                if (live == null) live = Object.FindFirstObjectByType<NextSekaiLiveController>();
                if (live != null && shot < _snapshots.Length && live.EngineTime >= _snapshots[shot])
                {
                    Capture(live.StageCamera, Path.Combine(output, $"{LEVEL}-{_snapshots[shot]:0.0}s.png"));
                    shot++;
                }

                yield return null;
            }

            var result = PlayResultHandoff.Take();
            Assert.That(result.Kind, Is.EqualTo(PlayResultKind.Completed), result.Message);
            Assert.That(result.TotalCombo, Is.GreaterThan(0));
            Assert.That(result.AutoCount, Is.EqualTo(result.TotalCombo));
            Assert.That(result.IsDynamicStage, Is.True);
            Assert.That(result.Score, Is.EqualTo(1_000_000));
            Assert.That(shot, Is.EqualTo(_snapshots.Length));
        }

        private static void Capture(Camera camera, string path)
        {
            var target = RenderTexture.GetTemporary(1280, 720, 24);
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.Destroy(texture);
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
