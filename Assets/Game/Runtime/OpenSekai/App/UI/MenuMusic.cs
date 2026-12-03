using System;
using System.Collections.Generic;
using Sekai;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// Loops the menu music on every page of the library scene while nothing else is playing. A song
    /// preview, a pack audition or the start of a live holds it: it fades out under them and, a moment
    /// after the last one lets go, fades back in from where it paused, so quick switches between
    /// previews never let it pop in between. It outlives the scene, so leaving for a live fades it out
    /// instead of cutting it. On a cold start with the splash it waits for the splash's hit and comes in
    /// on it at once (<see cref="PlayNow"/>). Volume is <see cref="ApplicationLocalSettings.MenuMusicVolume"/>, apart
    /// from the songs' own music.
    /// </summary>
    internal sealed class MenuMusic : MonoBehaviour
    {
        internal const float FADE_OUT = 0.5f;
        internal const float FADE_IN = 2f;

        /// <summary>How long nothing must hold the music before it comes back.</summary>
        internal const float RETURN_DELAY = 0.8f;

        private static readonly List<UnityEngine.Object> _holders = new List<UnityEngine.Object>();
        private static MenuMusic _instance;

        private AudioSource _source;
        private GameObject _scene;
        private Func<bool> _isStarting;
        private float _gain;
        private float _heldAt = float.NegativeInfinity;
        private bool _resumable;
        private bool _applicationPaused;

        internal static MenuMusic Current => _instance;

        /// <summary>Fade level from 0 (silent) to 1, before the volume setting.</summary>
        internal float Gain => _gain;

        internal AudioSource Source => _source;

        /// <summary>
        /// Plays <paramref name="clip"/> for the library scene that <paramref name="scene"/> belongs to;
        /// the music fades out once that object is destroyed. <paramref name="isStarting"/> says a
        /// live is being prepared, which silences the music too.
        /// </summary>
        internal static MenuMusic Attach(GameObject scene, Func<bool> isStarting, AudioClip clip)
        {
            if (_instance == null)
            {
                var host = new GameObject("MenuMusic");
                DontDestroyOnLoad(host);
                _instance = host.AddComponent<MenuMusic>();
            }

            _instance._scene = scene;
            _instance._isStarting = isStarting;
            _instance.UseClip(clip);
            return _instance;
        }

        /// <summary>Holds the music down while <paramref name="held"/>; a destroyed holder lets go by itself.</summary>
        internal static void Hold(UnityEngine.Object holder, bool held)
        {
            if (ReferenceEquals(holder, null))
            {
                return;
            }

            int index = _holders.IndexOf(holder);
            if (held && index < 0 && holder != null)
            {
                _holders.Add(holder);
            }
            else if (!held && index >= 0)
            {
                _holders.RemoveAt(index);
            }
        }

        internal static bool IsHeldBy(UnityEngine.Object holder) => _holders.Contains(holder);

        /// <summary>
        /// Starts the music this frame at full level, with no delay and no fade: from the start of the
        /// loop the first time, otherwise from where it paused. The splash calls it on its hit, so the
        /// loop comes in on the note. Does nothing while anything still silences the music.
        /// </summary>
        internal static void PlayNow()
        {
            MenuMusic music = _instance;
            DropDestroyedHolders();
            if (music == null || music._source.clip == null || music.IsSilenced())
            {
                return;
            }

            music._heldAt = float.NegativeInfinity;
            music._gain = 1f;
            music.StartSource();
            AudioSourceGain.Apply(music._source, Volume());
        }

        /// <summary>Removes the player and every hold; for tests.</summary>
        internal static void Shutdown()
        {
            _holders.Clear();
            if (_instance != null)
            {
                Destroy(_instance.gameObject);
            }

            _instance = null;
        }

        private void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.priority = SoundManager.MUSIC_PRIORITY;
            _source.spatialBlend = 0f;
            _source.volume = 0f;
        }

        private void UseClip(AudioClip clip)
        {
            if (_source.clip == clip)
            {
                return;
            }

            _source.Stop();
            _source.clip = clip;
            _resumable = false;
            _gain = 0f;
            _source.volume = 0f;
        }

        private void Update()
        {
            DropDestroyedHolders();
            if (_source.clip == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            bool silenced = IsSilenced();
            if (silenced)
            {
                _heldAt = now;
            }

            if (!silenced && now - _heldAt >= RETURN_DELAY)
            {
                StartSource();
                _gain = Mathf.MoveTowards(_gain, 1f, Time.unscaledDeltaTime / FADE_IN);
            }
            else
            {
                _gain = Mathf.MoveTowards(_gain, 0f, Time.unscaledDeltaTime / FADE_OUT);
                if (_gain <= 0f && _source.isPlaying)
                {
                    // Paused, not stopped: the music comes back where it left off.
                    _source.Pause();
                }
            }

            // Squared gain, like the previews, so the fade sounds even.
            AudioSourceGain.Apply(_source, Volume(), _gain * _gain);
        }

        private static void DropDestroyedHolders()
        {
            for (int i = _holders.Count - 1; i >= 0; i--)
            {
                if (_holders[i] == null)
                {
                    _holders.RemoveAt(i);
                }
            }
        }

        private bool IsSilenced() =>
            _scene == null || _applicationPaused || _holders.Count > 0 || (_isStarting?.Invoke() ?? false);

        private void StartSource()
        {
            if (_source.isPlaying)
            {
                return;
            }

            if (_resumable)
            {
                _source.UnPause();
            }
            else
            {
                _source.Play();
            }

            _resumable = true;
        }

        private void OnApplicationPause(bool paused)
        {
            _applicationPaused = paused;
            if (paused && _source != null && _source.isPlaying)
            {
                _gain = 0f;
                _source.volume = 0f;
                _source.Pause();
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private static float Volume() => Mathf.Clamp(ApplicationLocalSettings.LoadFromStorage().MenuMusicVolume, 0f, AudioSourceGain.MAX_VOLUME);
    }
}
