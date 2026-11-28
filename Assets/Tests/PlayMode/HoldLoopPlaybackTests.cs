using System.Collections;
using System.Linq;
using CriWare;
using NUnit.Framework;
using Sekai;
using Sekai.Live;
using UnityEngine;
using UnityEngine.TestTools;

namespace OpenSekai.Tests.PlayMode
{
    public class HoldLoopPlaybackTests
    {
        [UnityTest]
        public IEnumerator DenseNoteSoundsShareLimitsAcrossPacksAndRecoverWithoutQueuing()
        {
            var sound = new SoundManager();
            var previous = UserDataManager.Instance.FreeLiveBootData;
            using var pack = new LiveMaterialAudio(null);
            var clip = AudioClip.Create("voice limit test", 44100, 1, 44100, false);
            uint announcement = 0;
            int Voices() => Resources.FindObjectsOfTypeAll<AudioSource>().Count(s => s.clip == clip && s.isPlaying);
            try
            {
                UserDataManager.Instance.FreeLiveBootData = new FreeLiveBootData(1, "master", 0) { MaterialAudio = pack };
                pack.Bind(LiveSoundDefine.SE_LIVE_FLICK, false, clip);
                pack.Bind(LiveSoundDefine.SE_LIVE_LONG, true, clip);
                sound.RegisterExternalAudioClip("test-tap", LiveSoundDefine.SE_LIVE_TAP, clip);
                sound.RegisterExternalAudioClip("test-countdown", LiveSoundDefine.SE_LIVE_COUNT_DOWN, clip);

                uint firstHit = sound.PlayIngameSE(LiveSoundDefine.SE_LIVE_TAP);
                Assert.That(firstHit, Is.Not.Zero);
                for (int i = 1; i < 1000; i++)
                    sound.PlayIngameSEOneShot(i % 2 == 0 ? LiveSoundDefine.SE_LIVE_TAP : LiveSoundDefine.SE_LIVE_FLICK, 0);
                Assert.That(Voices(), Is.EqualTo(80));
                Assert.That(sound.PlayIngameSE(LiveSoundDefine.SE_LIVE_TAP), Is.Zero);
                sound.StopSE(firstHit);
                Assert.That(sound.PlayIngameSE(LiveSoundDefine.SE_LIVE_FLICK), Is.Not.Zero);

                uint firstLoop = sound.PlayHoldLoop(LiveSoundDefine.SE_LIVE_LONG);
                Assert.That(firstLoop, Is.Not.Zero);
                for (int i = 1; i < 20; i++)
                    Assert.That(sound.PlayHoldLoop(LiveSoundDefine.SE_LIVE_LONG), Is.Not.Zero);
                Assert.That(sound.PlayHoldLoop(LiveSoundDefine.SE_LIVE_LONG), Is.Zero);
                sound.StopSE(firstLoop);
                Assert.That(sound.PlayHoldLoop(LiveSoundDefine.SE_LIVE_LONG), Is.Not.Zero);
                announcement = sound.PlayIngameSE(LiveSoundDefine.SE_LIVE_COUNT_DOWN);
                Assert.That(announcement, Is.Not.Zero);
                Assert.That(Voices(), Is.EqualTo(101));
                Assert.That(AudioSettings.GetConfiguration().numRealVoices, Is.GreaterThanOrEqualTo(101));

                yield return new WaitForSecondsRealtime(1.25f);
                Assert.That(Voices(), Is.EqualTo(20));
                Assert.That(sound.PlayIngameSE(LiveSoundDefine.SE_LIVE_TAP), Is.Not.Zero);
                sound.StopAll();
                Assert.That(Voices(), Is.Zero);
                Assert.That(sound.PlayHoldLoop(LiveSoundDefine.SE_LIVE_LONG), Is.Not.Zero);
            }
            finally
            {
                sound.StopSE(announcement);
                sound.StopAll();
                UserDataManager.Instance.FreeLiveBootData = previous;
                Object.Destroy(clip);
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
