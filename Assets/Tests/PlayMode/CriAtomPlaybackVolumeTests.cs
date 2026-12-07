using System.Linq;
using CriWare;
using NUnit.Framework;
using Sekai;
using UnityEngine;

namespace OpenSekai.Tests.PlayMode
{
    /// <summary>
    /// The audio runtime's pooled playbacks: the filter that carries volume past 100% is on the object before any
    /// play asks for it, and a playback's volume keeps each layer's share of its cue.
    /// </summary>
    public sealed class CriAtomPlaybackVolumeTests
    {
        private const float TOLERANCE = .0001f;

        [Test]
        public void APooledPlaybackCarriesAnIdleGainBeforeAnyPlayGoesPastFullVolume()
        {
            AudioClip clip = AudioClip.Create("idle gain", 4410, 1, 44100, false);
            uint id = 0;
            try
            {
                id = CriAtomAudioRuntime.Play(new[] { new CriAtomExAcb.CueAudioClip(clip, 1f) }, .5f, 0f).id;
                Assert.That(id, Is.Not.Zero);
                AudioSource source = SourceOf(clip);
                Assert.That(source.TryGetComponent(out AudioSourceGain gain), Is.True,
                    "the filter comes with the pooled object, not with the first play above 100%");
                Assert.That(gain.enabled, Is.False, "at or under 100% the filter stays out of the audio thread");
                Assert.That(gain.Boost, Is.EqualTo(1f));
                Assert.That(source.volume, Is.EqualTo(.5f).Within(TOLERANCE));
            }
            finally
            {
                if (id != 0) CriAtomAudioRuntime.Stop(id);
                Object.Destroy(clip);
            }
        }

        [Test]
        public void SetVolumeKeepsEachLayersShareAndBoostsLikePlay()
        {
            AudioClip loud = AudioClip.Create("layer loud", 4410, 1, 44100, false);
            AudioClip quiet = AudioClip.Create("layer quiet", 4410, 1, 44100, false);
            uint id = 0;
            try
            {
                var clips = new[] { new CriAtomExAcb.CueAudioClip(loud, 1f), new CriAtomExAcb.CueAudioClip(quiet, .5f) };
                id = CriAtomAudioRuntime.Play(clips, 1.6f, 0f).id;
                Assert.That(id, Is.Not.Zero);
                AudioSource first = SourceOf(loud);
                AudioSource second = SourceOf(quiet);
                AudioSourceGain gain = first.GetComponent<AudioSourceGain>();
                AudioSourceGain secondGain = second.GetComponent<AudioSourceGain>();
                // Unity runs a script filter for one source only, so each layer has its own object and filter.
                Assert.That(second.transform.parent, Is.SameAs(first.transform.parent), "one playback, one object");
                Assert.That(second.gameObject, Is.Not.SameAs(first.gameObject));
                Assert.That(first.GetComponents<AudioSource>(), Has.Length.EqualTo(1));
                Assert.That(gain.enabled && secondGain.enabled, Is.True);
                Assert.That(gain.Boost, Is.EqualTo(1.6f).Within(TOLERANCE));
                Assert.That(secondGain.Boost, Is.EqualTo(1.6f).Within(TOLERANCE));
                Assert.That(first.volume, Is.EqualTo(1f).Within(TOLERANCE));
                Assert.That(second.volume, Is.EqualTo(.5f).Within(TOLERANCE));

                CriAtomAudioRuntime.SetVolume(id, .8f);
                Assert.That(gain.enabled || secondGain.enabled, Is.False);
                Assert.That(gain.Boost, Is.EqualTo(1f));
                Assert.That(first.volume, Is.EqualTo(.8f).Within(TOLERANCE));
                Assert.That(second.volume, Is.EqualTo(.4f).Within(TOLERANCE), "the quiet layer keeps its half");

                CriAtomAudioRuntime.SetVolume(id, 2f);
                Assert.That(gain.enabled && secondGain.enabled, Is.True);
                Assert.That(gain.Boost, Is.EqualTo(2f).Within(TOLERANCE));
                Assert.That(first.volume, Is.EqualTo(1f).Within(TOLERANCE));
                Assert.That(second.volume, Is.EqualTo(.5f).Within(TOLERANCE));
            }
            finally
            {
                if (id != 0) CriAtomAudioRuntime.Stop(id);
                Object.Destroy(loud);
                Object.Destroy(quiet);
            }
        }

        private static AudioSource SourceOf(AudioClip clip) =>
            Resources.FindObjectsOfTypeAll<AudioSource>().Single(source => source.clip == clip);
    }
}
