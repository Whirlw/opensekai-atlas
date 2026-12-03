using System;
using Cysharp.Threading.Tasks;
using Sekai;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The splash's hit: the live's Perfect tap sound, from the resource pack configuration a live
    /// would get now, or else the game's own (<c>StreamingAssets/sound</c>, which a delivered sound
    /// pack replaces). Read into a clip of its own when the splash starts, which waits for it, so
    /// the sound is ready on the hit. It is a sound of the menu pages, so it plays at the interface
    /// volume (<see cref="UiSound.Volume"/>): the live's note volume sits far under the menu music.
    /// </summary>
    internal sealed class SplashHitSound : IDisposable
    {
        private const string SLOT = "audio.perfect";
        private const string CUE = "se_live_perfect";

        private readonly AudioSource _source;
        private AudioClip _clip;
        private bool _loading;
        private bool _disposed;

        internal SplashHitSound(Transform parent)
        {
            var host = new GameObject("SplashHitSound");
            host.transform.SetParent(parent, false);
            _source = host.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.priority = SoundManager.UI_PRIORITY;
            _source.spatialBlend = 0f;
        }

        /// <summary>True once the sound is loaded, or once loading it gave up.</summary>
        internal bool IsReady => !_loading;

        /// <summary>Starts loading the sound, unless it is loaded or loading already.</summary>
        internal void Prepare()
        {
            if (_clip != null || _loading || _disposed) return;
            _loading = true;
            LoadAsync().Forget();
        }

        internal void Play()
        {
            float volume = UiSound.Volume;
            if (_clip != null && volume > 0f)
            {
                _source.PlayOneShot(_clip, volume);
            }
        }

        public void Dispose()
        {
            _disposed = true;
            if (_source != null) UnityEngine.Object.Destroy(_source.gameObject);
            Release(_clip);
            _clip = null;
        }

        private async UniTaskVoid LoadAsync()
        {
            try
            {
                AudioClip clip = await LiveHitClip.LoadAsync(SLOT, CUE, "[HomeSplash]", () => _disposed);
                if (_disposed)
                {
                    Release(clip);
                    return;
                }

                _clip = clip;
            }
            finally
            {
                _loading = false;
            }
        }

        private static void Release(AudioClip clip)
        {
            if (clip != null) UnityEngine.Object.Destroy(clip);
        }
    }
}
