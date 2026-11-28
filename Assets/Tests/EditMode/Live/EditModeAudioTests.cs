using System.IO;
using System.Threading;
using CriWare;
using NUnit.Framework;
using OpenSekai.Shared.Audio;
using Sekai;
using UnityEngine;

namespace OpenSekai.Tests.EditMode.Live
{
    public sealed class EditModeAudioTests
    {
        [Test]
        public void MissingAudioHasAPlayerReadablePreparationFailure()
        {
            var failure = Assert.Throws<InvalidDataException>(() =>
                PracticeAudioBank.PrepareAsync(null, CancellationToken.None).GetAwaiter().GetResult());
            Assert.That(failure.Message, Does.Contain("音频"));
        }

        [Test]
        public void CancelledPreparationCreatesNoProxy()
        {
            Assert.Catch<System.OperationCanceledException>(() =>
                PracticeAudioBank.PrepareAsync(null, new CancellationToken(true)).GetAwaiter().GetResult());
        }

        [Test]
        public void ARegisteredHoldCueCannotStartAnAudioRuntimeOutsidePlayMode()
        {
            var sound = new SoundManager();
            var clip = AudioClip.Create("edit-mode-hold", 64, 1, 48000, false);
            try
            {
                sound.RegisterExternalAudioClip("test", clip.name, clip);
                Assert.That(sound.ExistsCueName(clip.name), Is.True);
                Assert.That(sound.PlayHoldLoop(clip.name), Is.Zero);
                Assert.That(CriAtomAudioRuntime.Play(clip, 1f, 0f).id, Is.Zero);
                Assert.That(CriAtomPlugin.IsLibraryInitialized(), Is.False);
                Assert.That(GameObject.Find("CriAtomAudioRuntime"), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(clip);
            }
        }
    }
}
