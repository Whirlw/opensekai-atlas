using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using OpenSekai.Shared.Diagnostics;
using Unity.Burst;

namespace Sekai
{
    // The producer submits immutable PCM and absolute output-frame positions. Only the audio
    // thread advances cursors. Stops never have to wait for a busy mix block.
    [BurstCompile]
    internal sealed class NoteSampleMixer
    {
        internal sealed class Playback
        {
            internal volatile bool Stopped;
            internal int Remaining;
            internal uint Id;
        }

        internal struct Voice
        {
            internal Playback Playback;
            internal float[] Stereo;
            internal long StartFrame;
            internal int Cursor;
            internal float Gain;
            internal bool Loop;
            internal AudioMixProbe.Ticket Probe;
        }

        private readonly ConcurrentQueue<(Voice first, Voice[] additional)> _pending = new();
        private readonly List<Voice> _voices = new();
        internal readonly ConcurrentQueue<uint> Finished = new();
        private float _gain = 1f;

        internal void Submit(Voice voice, Voice[] additional = null) => _pending.Enqueue((voice, additional));

        internal void Render(float[] output, int channels, int rate, long blockStart, float outputVolume = 1f)
        {
            Array.Clear(output, 0, output.Length);
            while (_pending.TryDequeue(out var cue))
            {
                _voices.Add(cue.first);
                if (cue.additional != null) _voices.AddRange(cue.additional);
            }
            int frames = output.Length / channels;
            int kept = 0;
            for (int i = 0; i < _voices.Count; i++)
            {
                var voice = _voices[i];
                int offset = (int)Math.Clamp(voice.StartFrame - blockStart, 0L, frames);
                if (!voice.Playback.Stopped)
                {
                    while (offset < frames)
                    {
                        int count = Math.Min(frames - offset, (voice.Stereo.Length - voice.Cursor) / 2);
                        AddSamples(ref voice, output, channels, offset, count);
                        offset += count;
                        voice.Cursor += count * 2;
                        if (voice.Cursor != voice.Stereo.Length) break;
                        if (!voice.Loop) break;
                        voice.Cursor = 0;
                    }
                }
                if (voice.Playback.Stopped || voice.Cursor == voice.Stereo.Length)
                {
                    if (--voice.Playback.Remaining == 0) Finished.Enqueue(voice.Playback.Id);
                }
                else _voices[kept++] = voice;
            }
            _voices.RemoveRange(kept, _voices.Count - kept);

            // A stereo-linked block peak limiter with immediate attack and 60 ms release.
            float peak = 0f;
            foreach (float sample in output) peak = Math.Max(peak, Math.Abs(sample));
            float target = peak > .8f ? .8f / peak : 1f;
            float startGain = Math.Min(_gain, target);
            _gain = target + (startGain - target) * (float)Math.Exp(-frames / (.06 * rate));
            if (startGain == 1f && _gain == 1f && outputVolume == 1f) return;
            float step = (_gain - startGain) * outputVolume / frames;
            startGain *= outputVolume;
            for (int frame = 0, index = 0; frame < frames; frame++)
            {
                float gain = startGain + frame * step;
                for (int ch = 0; ch < channels; ch++) output[index++] *= gain;
            }
        }

        private static unsafe void AddSamples(ref Voice voice, float[] output, int channels, int offset, int frames)
        {
            float[] pcm = voice.Stereo;
            int src = voice.Cursor;
            int end = src + frames * 2;
            int dst = offset * channels;
            if (voice.Probe != null && voice.Probe.ObserveSamples(pcm, src, end)) voice.Probe = null;
            if (channels == 2)
            {
                fixed (float* source = pcm, destination = output)
                    Accumulate(destination + dst, source + src, frames * 2, voice.Gain);
                return;
            }
            while (src < end)
            {
                float left = pcm[src++] * voice.Gain;
                float right = pcm[src++] * voice.Gain;
                if (channels == 1) output[dst] += (left + right) * .5f;
                else { output[dst] += left; output[dst + 1] += right; }
                dst += channels;
            }
        }

        // Contiguous, disjoint buffers let Burst vectorize the hot loop on ARM and x86. Burst compiles a
        // direct call from managed code only for an internal or public static method (X-B3).
        [BurstCompile]
        internal static unsafe void Accumulate([NoAlias] float* destination, [NoAlias] float* source, int count, float gain)
        {
            for (int i = 0; i < count; i++) destination[i] += source[i] * gain;
        }
    }
}
