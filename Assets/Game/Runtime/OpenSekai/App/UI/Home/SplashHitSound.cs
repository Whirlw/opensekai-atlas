using System;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using OpenSekai.Infrastructure.Packages;
using OpenSekai.MaterialPacks;
using Sekai;
using UnityEngine;
using UnityEngine.Networking;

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
        private const string BUILTIN_FILE = "sound/live/tap_se/live_se_key/se_live_perfect.wav";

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
                AudioClip clip = await LoadFromPackAsync() ?? await LoadBuiltinAsync();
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

        /// <summary>The pack's sound, or null when the configuration has none or it cannot be read.</summary>
        private async UniTask<AudioClip> LoadFromPackAsync()
        {
            MaterialPackStore store = null;
            bool captured = false;
            try
            {
                store = await MaterialPackStore.OpenSharedAsync();
                if (_disposed) return null;
                // Held while the file is read, as a live holds it: no write can change it meanwhile.
                MaterialPackBindings bindings = store.Capture();
                captured = true;
                MaterialAudioBinding binding = bindings.Audio.FirstOrDefault(b => b.Slot == SLOT && b.Source != null);
                if (binding == null) return null;

                string path = binding.Path;
                MaterialAudioSlot media = binding.Media;
                var (wave, samples) = await Task.Run(() =>
                {
                    byte[] bytes = MaterialPackArchive.ReadVerified(path, media.Hash);
                    MaterialPackWave read = MaterialPackWave.Read(bytes);
                    return (read, read.Decode(bytes, media.Start, media.End));
                });
                if (_disposed) return null;
                AudioClip clip = AudioClip.Create(media.File, samples.Length / wave.Channels, wave.Channels, wave.Rate, false);
                if (!clip.SetData(samples, 0))
                {
                    UnityEngine.Object.Destroy(clip);
                    throw new InvalidOperationException("无法写入音效采样。");
                }

                return clip;
            }
            catch (Exception e)
            {
                // Nothing awaits this load, so every failure ends here rather than going unseen.
                Debug.LogWarning("[HomeSplash] 无法读取资源包的 Perfect 音效，改用内置音效：" + e.Message);
                return null;
            }
            finally
            {
                if (captured) store.Release();
            }
        }

        private async UniTask<AudioClip> LoadBuiltinAsync()
        {
            if (_disposed) return null;
            string path = Application.streamingAssetsPath.TrimEnd('/', '\\') + "/" + BUILTIN_FILE;
            // On Android the file sits inside the package and is read through its jar: URL.
            string url = path.Contains("://") ? path : new Uri(path).AbsoluteUri;
            try
            {
                using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.WAV))
                {
                    UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                    while (!operation.isDone)
                    {
                        await UniTask.Yield(PlayerLoopTiming.Update);
                    }

                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        throw new InvalidOperationException(request.error);
                    }

                    return DownloadHandlerAudioClip.GetContent(request);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HomeSplash] 无法读取内置 Perfect 音效：" + e.Message);
                return null;
            }
        }

        private static void Release(AudioClip clip)
        {
            if (clip != null) UnityEngine.Object.Destroy(clip);
        }
    }
}
