using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CriWare;
using OpenSekai.Shared.Diagnostics;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Sekai
{
    internal sealed class NoteAudioBus : MonoBehaviour
    {
        private struct Active
        {
            internal NoteSampleMixer.Playback Playback;
            internal CriAtomExAcb.CueAudioClip[] Clips;
        }

        private readonly NoteSampleMixer _mixer = new();
        private readonly Stack<NoteSampleMixer.Playback> _free = new();
        private readonly Dictionary<uint, Active> _active = new();
        private ConditionalWeakTable<AudioClip, float[]> _pcm = new();
        private AudioSource _source;
        private AudioClip _carrier;
        private volatile int _rate;
        private volatile float _volume = 1f;

        internal void Initialize()
        {
            _rate = AudioSettings.outputSampleRate;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.priority = SoundManager.NOTE_PRIORITY;
            _source.loop = true;
            _carrier = AudioClip.Create("Note mix", 64, 2, _rate, false);
            _source.clip = _carrier;
            _source.Play();
            AudioSettings.OnAudioConfigurationChanged += AudioChanged;
        }

        /// <summary>
        /// Counts the times a new output configuration stopped every voice. A loop's owner that sees it
        /// change asks for its loop again instead of staying silent (R-B-g6).
        /// </summary>
        internal static int Generation { get; set; }

        private void AudioChanged(bool deviceChanged)
        {
            StopAll();
            Generation++;
            _pcm = new();
            _rate = AudioSettings.outputSampleRate;
            if (_source != null && !_source.isPlaying) _source.Play();
        }

        private void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= AudioChanged;
            if (_carrier != null) Destroy(_carrier);
        }

        internal void SetVolume(float volume)
        {
            _volume = volume;
        }

        /// <summary>
        /// Reads and resamples the cue's PCM now, at load time, so its first hit does not pay for it on
        /// the judgment frame (R-B-g2).
        /// </summary>
        internal void Prewarm(CriAtomExAcb.CueAudioClip[] clips)
        {
            if (clips == null) return;
            foreach (var layer in clips)
                if (layer.Clip != null) StereoOf(layer.Clip);
        }

        private float[] StereoOf(AudioClip clip)
        {
            if (!_pcm.TryGetValue(clip, out var pcm))
            {
                pcm = ReadStereo(clip);
                _pcm.Add(clip, pcm);
            }
            return pcm;
        }

        internal uint Play(CriAtomExAcb.CueAudioClip[] clips, bool loop, double dspTime, int sequence)
        {
            // Validate every layer before publishing any part of a multi-waveform cue.
            int layers = 0;
            foreach (var layer in clips)
            {
                if (layer.Clip == null) continue;
                if (StereoOf(layer.Clip) == null) return 0;
                layers++;
            }
            if (layers == 0) return 0;
            uint id = CriAtomAudioRuntime.AllocatePlaybackId();
            var playback = _free.Count > 0 ? _free.Pop() : new NoteSampleMixer.Playback();
            playback.Id = id;
            playback.Remaining = layers;
            playback.Stopped = false;
            _active.Add(id, new Active { Playback = playback, Clips = clips });
            var probe = sequence != 0 && layers == 1 ? LatencyCapture.ReserveMixProbe(sequence) : null;
            if (sequence != 0) LatencyCapture.Record("note_se_play", value: id, requestSequence: sequence);
            if (probe != null) probe.PlayTicks = Stopwatch.GetTimestamp();
            long start = (long)Math.Round(dspTime * _rate);
            NoteSampleMixer.Voice first = default;
            var additional = layers > 1 ? new NoteSampleMixer.Voice[layers - 1] : null;
            int index = 0;
            foreach (var layer in clips)
            {
                if (layer.Clip == null) continue;
                _pcm.TryGetValue(layer.Clip, out var stereo);
                var voice = new NoteSampleMixer.Voice { Playback = playback, Stereo = stereo,
                    Gain = layer.VolumeScale, Loop = loop, StartFrame = start, Probe = probe };
                if (index == 0) first = voice;
                else additional[index - 1] = voice;
                index++;
            }
            _mixer.Submit(first, additional);
            return id;
        }

        private float[] ReadStereo(AudioClip clip)
        {
            int channels = clip.channels;
            int frames = clip.samples;
            if (frames <= 0 || channels <= 0 || clip.loadType == AudioClipLoadType.Streaming) return null;
            var raw = new float[frames * channels];
            if (!clip.GetData(raw, 0)) return null;
            int hz = clip.frequency;
            if (hz == _rate && channels == 2) return raw;
            int outputFrames = Math.Max(1, (int)Math.Round((double)frames * _rate / hz));
            var stereo = new float[outputFrames * 2];
            int right = channels > 1 ? 1 : 0;
            for (int i = 0; i < outputFrames; i++)
            {
                double pos = (double)i * hz / _rate;
                int frame = Math.Min((int)pos, frames - 1);
                float t = (float)(pos - frame);
                int a = frame * channels;
                int b = Math.Min(frame + 1, frames - 1) * channels;
                stereo[2 * i] = raw[a] + (raw[b] - raw[a]) * t;
                stereo[2 * i + 1] = raw[a + right] + (raw[b + right] - raw[a + right]) * t;
            }
            return stereo;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            int rate = _rate;
            if (rate > 0) _mixer.Render(data, channels, rate, (long)Math.Round(AudioSettings.dspTime * rate), _volume);
        }

        private void LateUpdate()
        {
            while (_mixer.Finished.TryDequeue(out uint id))
                if (_active.Remove(id, out var item)) _free.Push(item.Playback);
        }

        internal bool TryGetClip(uint id, out AudioClip clip)
        {
            clip = null;
            if (!_active.TryGetValue(id, out var item) || item.Playback.Stopped) return false;
            foreach (var layer in item.Clips)
                if (layer.Clip != null) { clip = layer.Clip; return true; }
            return false;
        }

        internal void Stop(uint id)
        {
            if (_active.TryGetValue(id, out var item)) item.Playback.Stopped = true;
        }

        internal void StopAll()
        {
            foreach (var item in _active.Values) item.Playback.Stopped = true;
        }

        internal void StopUsingClips(HashSet<AudioClip> clips)
        {
            foreach (var item in _active.Values)
                foreach (var layer in item.Clips)
                    if (clips.Contains(layer.Clip)) { item.Playback.Stopped = true; break; }
        }
    }
}
