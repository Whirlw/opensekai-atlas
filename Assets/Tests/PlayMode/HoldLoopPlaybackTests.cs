using System.Collections;
using System.Linq;
using CriWare;
using NUnit.Framework;
using OpenSekai.App.UI;
using Sekai;
using Sekai.Live;
using UnityEngine;
using UnityEngine.TestTools;

namespace OpenSekai.Tests.PlayMode
{
    public class HoldLoopPlaybackTests
    {
        [UnityTest]
        public IEnumerator DenseNotesShareOneOutputWhileMusicAndAnnouncementsKeepPriority()
        {
            var sound = new SoundManager();
            var previous = UserDataManager.Instance.FreeLiveBootData;
            using var pack = new LiveMaterialAudio(null);
            var clip = AudioClip.Create("voice limit test", 44100, 1, 44100, false);
            var wave = new float[clip.samples];
            for (int i = 0; i < wave.Length; i++) wave[i] = .5f * Mathf.Sin(2 * Mathf.PI * i / 64);
            clip.SetData(wave, 0);
            uint announcement = 0;
            var music = AudioClip.Create("custom_priority_test", 44100, 1, 44100, false);
            try
            {
                UserDataManager.Instance.FreeLiveBootData = new FreeLiveBootData(1, "master", 0) { MaterialAudio = pack };
                pack.Bind(LiveSoundDefine.SE_LIVE_FLICK, false, clip);
                pack.Bind(LiveSoundDefine.SE_LIVE_LONG, true, clip);
                sound.RegisterExternalAudioClip("test-tap", LiveSoundDefine.SE_LIVE_TAP, clip);
                sound.RegisterExternalAudioClip("test-countdown", LiveSoundDefine.SE_LIVE_COUNT_DOWN, clip);

                sound.RegisterPackageAudioClip(music.name, music);
                sound.PrepareIngameBGM(music.name, 0);
                sound.ResumePreparedPlaybackIngame();
                uint hit = 0;
                for (int i = 0; i < 3000; i++)
                {
                    hit = sound.PlayIngameSE(i % 2 == 0 ? LiveSoundDefine.SE_LIVE_TAP : LiveSoundDefine.SE_LIVE_FLICK);
                    Assert.That(hit, Is.Not.Zero);
                }
                uint loop = 0;
                for (int i = 0; i < 60; i++)
                {
                    loop = sound.PlayHoldLoop(LiveSoundDefine.SE_LIVE_LONG);
                    Assert.That(loop, Is.Not.Zero);
                }
                announcement = sound.PlayIngameSE(LiveSoundDefine.SE_LIVE_COUNT_DOWN);
                var outputs = Resources.FindObjectsOfTypeAll<AudioSource>();
                var ui = outputs.Single(s => s.clip == clip);
                var bgm = outputs.Single(s => s.clip == music);
                var bus = CriAtomAudioRuntime.NoteBus;
                Assert.That(bgm.priority, Is.LessThan(ui.priority));
                Assert.That(ui.priority, Is.LessThan(bus.GetComponent<AudioSource>().priority));
                Assert.That(bus.TryGetClip(hit, out var input), Is.True);
                Assert.That(input, Is.SameAs(clip));
                yield return new WaitForSecondsRealtime(1.3f);
                Assert.That(bus.TryGetClip(hit, out _), Is.False);
                Assert.That(bus.TryGetClip(loop, out _), Is.True);
                var block = new float[1024];
                float peak = 0f;
                double deadline = Time.realtimeSinceStartupAsDouble + 1;
                while (peak == 0f && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    // The first read allocates Unity's output history and may return silence.
                    yield return null;
                    AudioListener.GetOutputData(block, 0);
                    peak = block.Max(x => Mathf.Abs(x));
                }
                Assert.That(peak, Is.InRange(.01f, .321f), "the listener receives the attenuated note output");
                sound.SetupVolume(1f, 1f, .25f, 1f);
                yield return new WaitForSecondsRealtime(.2f);
                AudioListener.GetOutputData(block, 0);
                Assert.That(block.Max(x => Mathf.Abs(x)), Is.EqualTo(peak * .25f).Within(.005f),
                    "the hit volume slider also scales already playing, heavily limited hold loops");
                sound.StopAll();
                Assert.That(bus.TryGetClip(loop, out _), Is.False);
            }
            finally
            {
                sound.ReleasePackageAudio();
                sound.StopSE(announcement);
                sound.StopAll();
                UserDataManager.Instance.FreeLiveBootData = previous;
                Object.Destroy(clip);
            }
        }

        [UnityTest]
        public IEnumerator MenuPressAtFullUiVolumeIsSixDecibelsAboveTheOriginalClip()
        {
            Assert.That(CriAtomAudioRuntime.EnsureInitialized(), Is.True);
            var clip = Resources.Load<AudioClip>("UiSound/Zen/press");
            var host = new GameObject("UI reference");
            var reference = host.AddComponent<AudioSource>();
            float previous = UiSound.Volume;
            var block = new float[8192];
            AudioListener.GetOutputData(block, 0);
            float peak = 0f;
            IEnumerator Measure()
            {
                double end = Time.realtimeSinceStartupAsDouble + clip.length + .3;
                peak = 0f;
                while (Time.realtimeSinceStartupAsDouble < end)
                {
                    yield return null;
                    AudioListener.GetOutputData(block, 0);
                    peak = Mathf.Max(peak, block.Max(Mathf.Abs));
                }
            }
            try
            {
                reference.PlayOneShot(clip);
                yield return Measure();
                float original = peak;
                Assert.That(original, Is.GreaterThan(.01f));
                UiSound.Volume = 1f;
                UiSound.Play(UiCue.Press);
                yield return Measure();
                Assert.That(peak / original, Is.EqualTo(2f).Within(.08f));
            }
            finally
            {
                UiSound.Volume = previous;
                Object.Destroy(host);
            }
        }

        private sealed class AutoClock : Sekai.Core.Live.BaseLiveController
        {
            protected override void OnAwake() { }
            protected override void OnUpdate() { }
            protected override void OnExit() { }
            internal void Begin(FreeLiveBootData boot) => BootData = boot;
        }

        [UnityTest]
        public IEnumerator AutoplayHitsSubmittedInOneFrameReachTheListenerAtThreeKilohertz()
        {
            const int HITS = 90;
            int rate = AudioSettings.outputSampleRate;
            var click = AudioClip.Create("one-frame impulse", 4, 2, rate, false);
            click.SetData(new[] { .6f, .6f, 0f, 0f, 0f, 0f, 0f, 0f }, 0);
            var previous = UserDataManager.Instance.FreeLiveBootData;
            using var pack = new LiveMaterialAudio(null);
            var boot = new FreeLiveBootData(1, "master", 0) { MaterialAudio = pack, IsAuto = true };
            var host = new GameObject("autoplay sound timing");
            var sound = SoundManager.Instance;
            try
            {
                UserDataManager.Instance.FreeLiveBootData = boot;
                pack.Bind(LiveSoundDefine.SE_LIVE_PERFECT, false, click);
                var clock = host.AddComponent<AutoClock>();
                clock.Begin(boot);
                var view = host.AddComponent<TapEffectView>();
                view.Setup(clock);
                sound.StopSE(sound.PlayIngameSE(LiveSoundDefine.SE_LIVE_PERFECT));
                var history = new float[8192];
                AudioListener.GetOutputData(history, 0);
                yield return null;

                var note = new NoteBase();
                for (int i = 0; i < HITS; i++)
                {
                    note.MusicScoreInfo = new MusicScoreInfo { time = .04f + i / 3000f };
                    view.PlayNativeCue(note, LiveSoundDefine.SE_LIVE_PERFECT);
                }
                double deadline = Time.realtimeSinceStartupAsDouble + 2;
                int longest = 0;
                while (longest < HITS && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    yield return null;
                    AudioListener.GetOutputData(history, 0);
                    int last = -rate, run = 0;
                    for (int i = 0; i < history.Length; i++)
                    {
                        if (history[i] < .01f || (i > 0 && history[i - 1] >= .01f)) continue;
                        int gap = i - last;
                        run = gap >= rate / 3000 && gap <= (rate + 2999) / 3000 ? run + 1 : 1;
                        last = i;
                        longest = System.Math.Max(longest, run);
                    }
                }
                Assert.That(longest, Is.EqualTo(HITS), "all native cues keep their chart timing through the listener");
            }
            finally
            {
                sound.StopAll();
                UserDataManager.Instance.FreeLiveBootData = previous;
                Object.Destroy(host);
                Object.Destroy(click);
            }
        }

        [UnityTest]
        public IEnumerator HoldRepeatsPastClipEndAndTheNextOneShotEndsNormally()
        {
            var clip = AudioClip.Create("short hold", 2205, 1, 44100, false);
            var bank = CriAtomExAcb.CreateFromAudioClip("hold", clip);
            using var player = new CriAtomExPlayer();
            try
            {
                player.SetCue(bank, "hold");
                var hold = player.Start(0, loop: true);
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(hold.GetStatus(), Is.EqualTo(CriAtomExPlayback.Status.Playing));
                hold.Stop();
                Assert.That(hold.GetStatus(), Is.EqualTo(CriAtomExPlayback.Status.Stop));

                var hit = player.Start();
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(hit.GetStatus(), Is.Not.EqualTo(CriAtomExPlayback.Status.Playing));
            }
            finally
            {
                player.Stop();
                Object.Destroy(clip);
            }
        }

        [UnityTest]
        public IEnumerator PackageAudioSurvivesRetryAndReleasesBothAliasesWhenChangingSongs()
        {
            var sound = new SoundManager();
            const string FIRST_CUE = "custom_lifetime_first";
            const string SECOND_CUE = "custom_lifetime_second";
            string firstAlias = AudioCatalog.GetLiveMusicBundleNameCandidate(FIRST_CUE);
            string secondAlias = AudioCatalog.GetLiveMusicBundleNameCandidate(SECOND_CUE);
            var first = AudioClip.Create(FIRST_CUE, 22050, 1, 44100, false);
            var second = AudioClip.Create(SECOND_CUE, 22050, 1, 44100, false);
            try
            {
                sound.RegisterPackageAudioClip(FIRST_CUE, first);
                Assert.That(sound.IsLoadedSoundBundle(FIRST_CUE), Is.True);
                Assert.That(sound.IsLoadedSoundBundle(firstAlias), Is.True);
                uint original = sound.PrepareIngameBGM(FIRST_CUE, 0f);
                Assert.That(sound.GetPlayback(original).HasValue, Is.True);

                sound.StopIngame();
                Assert.That(sound.GetPlayback(original).HasValue, Is.False);
                uint retry = sound.PrepareIngameBGM(FIRST_CUE, 0f);
                Assert.That(sound.GetPlayback(retry).HasValue, Is.True);

                sound.RegisterPackageAudioClip(SECOND_CUE, second);
                Assert.That(sound.GetPlayback(retry).HasValue, Is.False);
                Assert.That(sound.IsLoadedSoundBundle(FIRST_CUE), Is.False);
                Assert.That(sound.IsLoadedSoundBundle(firstAlias), Is.False);
                Assert.That(sound.ExistsCueName(FIRST_CUE), Is.False);
                Assert.That(sound.IsLoadedSoundBundle(secondAlias), Is.True);
                uint playback = sound.PrepareIngameBGM(SECOND_CUE, 0f);
                Assert.That(sound.GetPlayback(playback).HasValue, Is.True);
                yield return null;
                Assert.That(first == null, Is.True);
                Assert.That(second != null, Is.True);

                sound.ReleasePackageAudio();
                Assert.That(sound.GetPlayback(playback).HasValue, Is.False);
                Assert.That(sound.IsLoadedSoundBundle(SECOND_CUE), Is.False);
                Assert.That(sound.IsLoadedSoundBundle(secondAlias), Is.False);
                yield return null;
                Assert.That(second == null, Is.True);
            }
            finally
            {
                sound.ReleasePackageAudio();
                if (first != null) Object.Destroy(first);
                if (second != null) Object.Destroy(second);
            }
        }
    }
}
