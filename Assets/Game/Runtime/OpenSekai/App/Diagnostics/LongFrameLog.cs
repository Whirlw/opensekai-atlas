using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using OpenSekai.App.UI;
using OpenSekai.Shared.Diagnostics;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;
using UnityEngine.Rendering;

namespace OpenSekai.Diagnostics
{
    /// <summary>
    /// Says where each long frame went, one line per frame, while the performance HUD is on. A
    /// release player has no profiler, so the engine's share comes from time stamps planted in
    /// the player loop, the game's own share from <see cref="FrameSpans"/>, and glyph additions
    /// from the growth of the page fonts.
    /// </summary>
    internal static class LongFrameLog
    {
        /// <summary>Three frames at 120 Hz; the figure the device measurements count from.</summary>
        internal const double THRESHOLD_MS = 25d;

        private const double MINIMUM_PART_MS = 1d;

        // Each stamp opens the stretch named here; the next stamp, or the next frame, closes it.
        private static readonly string[] _phases =
        {
            "init", "early", "fixed", "preUpdate", "update", "preLate", "lateUpdate", "afterLateUpdate", "postLate",
            "canvases", "afterCanvases", "render", "afterRender",
        };

        /// <summary>How often the average of the ordinary frames is written.</summary>
        private const double WINDOW_SECONDS = 5d;

        private static readonly long[] _stamps = new long[_phases.Length];
        private static readonly double[] _sums = new double[_phases.Length];
        private static readonly StringBuilder _text = new StringBuilder(256);
        private static bool _installed;
        private static bool _frameOpen;
        private static int _glyphs;
        private static int _collections;
        private static int _frames;
        private static long _windowStart;
        private static FrameSpans.Scope _camera;
        private static readonly Dictionary<Camera, string> _cameraLabels = new Dictionary<Camera, string>();

        internal static void Install()
        {
            if (_installed) return;
            _installed = true;
            _frameOpen = false;
            _frames = 0;
            Array.Clear(_sums, 0, _sums.Length);
            _windowStart = Stopwatch.GetTimestamp();
            _glyphs = LibraryUi.LoadedGlyphCount;
            _collections = GC.CollectionCount(0);
            FrameSpans.Drain(null, 0d);
            FrameSpans.Active = true;

            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            PlayerLoopSystem[] systems = loop.subSystemList;
            for (int i = 0; i < systems.Length; i++)
            {
                Type type = systems[i].type;
                if (type == typeof(Initialization)) systems[i] = WithStampAtStart(systems[i], 0);
                else if (type == typeof(EarlyUpdate)) systems[i] = WithStampAtStart(systems[i], 1);
                else if (type == typeof(FixedUpdate)) systems[i] = WithStampAtStart(systems[i], 2);
                else if (type == typeof(PreUpdate)) systems[i] = WithStampAtStart(systems[i], 3);
                else if (type == typeof(Update)) systems[i] = WithStampAtStart(systems[i], 4);
                else if (type == typeof(PreLateUpdate))
                {
                    systems[i] = WithStampsAround(WithStampAtStart(systems[i], 5), typeof(PreLateUpdate.ScriptRunBehaviourLateUpdate), 6);
                }
                else if (type == typeof(PostLateUpdate))
                {
                    PlayerLoopSystem late = WithStampAtStart(systems[i], 8);
                    late = WithStampsAround(late, typeof(PostLateUpdate.PlayerUpdateCanvases), 9);
                    systems[i] = WithStampsAround(late, typeof(PostLateUpdate.FinishFrameRendering), 11);
                }
            }

            loop.subSystemList = systems;
            PlayerLoop.SetPlayerLoop(loop);
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        internal static void Remove()
        {
            if (!_installed) return;
            _installed = false;
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            _camera.Dispose();
            _camera = default;
            _cameraLabels.Clear();
            FrameSpans.Active = false;
            FrameSpans.Drain(null, 0d);

            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            PlayerLoopSystem[] systems = loop.subSystemList;
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i].subSystemList == null) continue;
                var kept = new List<PlayerLoopSystem>(systems[i].subSystemList);
                kept.RemoveAll(system => system.type == typeof(LongFrameLog));
                systems[i].subSystemList = kept.ToArray();
            }

            loop.subSystemList = systems;
            PlayerLoop.SetPlayerLoop(loop);
        }

        /// <summary>
        /// The line for one frame: its length, each stretch and span of a millisecond or more, how
        /// many glyphs the fonts gained and how many collections ran. A stamp of zero is a stretch
        /// the player loop did not have.
        /// </summary>
        internal static string Describe(long[] stamps, long end, int glyphsAdded, int collections, StringBuilder text)
        {
            double perTick = 1000d / Stopwatch.Frequency;
            text.Clear();
            text.Append("[LongFrame] ms=").Append(((end - stamps[0]) * perTick).ToString("F1", CultureInfo.InvariantCulture));
            if (glyphsAdded > 0) text.Append(" glyphs=+").Append(glyphsAdded);
            if (collections > 0) text.Append(" gc=").Append(collections);
            text.Append(" |");
            for (int i = 0; i < stamps.Length; i++)
            {
                double ms = PartMs(stamps, i, end);
                if (ms >= MINIMUM_PART_MS) text.Append(' ').Append(_phases[i]).Append('=').Append(ms.ToString("F1", CultureInfo.InvariantCulture));
            }

            text.Append(" |");
            FrameSpans.Drain(text, MINIMUM_PART_MS);
            return text.ToString();
        }

        /// <summary>
        /// The line for a window of ordinary frames: how many there were and each stretch's mean, to a
        /// hundredth of a millisecond. It shows the steady cost a long frame does not, such as the
        /// scripts of pages that stay built while hidden.
        /// </summary>
        internal static string DescribeWindow(double[] sums, int frames, StringBuilder text)
        {
            text.Clear();
            text.Append("[FrameWork] frames=").Append(frames).Append(" |");
            for (int i = 0; i < sums.Length; i++)
            {
                double mean = sums[i] / frames;
                if (mean >= 0.01d) text.Append(' ').Append(_phases[i]).Append('=').Append(mean.ToString("F2", CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }

        /// <summary>The length of stretch <paramref name="index"/> in milliseconds, or −1 when the loop did not have it.</summary>
        private static double PartMs(long[] stamps, int index, long end)
        {
            if (stamps[index] == 0L) return -1d;
            long next = end;
            for (int n = index + 1; n < stamps.Length; n++)
            {
                if (stamps[n] == 0L) continue;
                next = stamps[n];
                break;
            }

            return (next - stamps[index]) * 1000d / Stopwatch.Frequency;
        }

        private static void Stamp(int index)
        {
            long now = Stopwatch.GetTimestamp();
            if (index == 0)
            {
                CloseFrame(now);
                Array.Clear(_stamps, 0, _stamps.Length);
                _frameOpen = true;
            }

            _stamps[index] = now;
        }

        private static void CloseFrame(long now)
        {
            int glyphs = LibraryUi.LoadedGlyphCount;
            int collections = GC.CollectionCount(0);
            if (_frameOpen && (now - _stamps[0]) * 1000d / Stopwatch.Frequency >= THRESHOLD_MS)
            {
                LiveTrace.WritePerformance(Describe(_stamps, now, glyphs - _glyphs, collections - _collections, _text));
            }
            else
            {
                FrameSpans.Drain(null, 0d);
                if (_frameOpen) Accumulate(now);
            }

            _glyphs = glyphs;
            _collections = collections;
            if ((now - _windowStart) < WINDOW_SECONDS * Stopwatch.Frequency) return;
            if (_frames > 0) LiveTrace.WritePerformance(DescribeWindow(_sums, _frames, _text));
            Array.Clear(_sums, 0, _sums.Length);
            _frames = 0;
            _windowStart = now;
        }

        private static void Accumulate(long end)
        {
            for (int i = 0; i < _stamps.Length; i++)
            {
                double ms = PartMs(_stamps, i, end);
                if (ms > 0d) _sums[i] += ms;
            }

            _frames++;
        }

        private static PlayerLoopSystem WithStampAtStart(PlayerLoopSystem parent, int index)
        {
            var children = new List<PlayerLoopSystem>(parent.subSystemList ?? Array.Empty<PlayerLoopSystem>());
            children.Insert(0, StampSystem(index));
            parent.subSystemList = children.ToArray();
            return parent;
        }

        private static PlayerLoopSystem WithStampsAround(PlayerLoopSystem parent, Type target, int index)
        {
            var children = new List<PlayerLoopSystem>(parent.subSystemList);
            int at = children.FindIndex(system => system.type == target);
            if (at < 0) return parent;
            children.Insert(at + 1, StampSystem(index + 1));
            children.Insert(at, StampSystem(index));
            parent.subSystemList = children.ToArray();
            return parent;
        }

        // The render stretch is every camera's turn in one; a span per camera says whose turn a stall was.
        private static void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!_cameraLabels.TryGetValue(camera, out string label))
            {
                label = "camera:" + camera.name;
                _cameraLabels[camera] = label;
            }

            _camera = FrameSpans.Measure(label);
        }

        private static void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            _camera.Dispose();
            _camera = default;
        }

        private static PlayerLoopSystem StampSystem(int index) => new PlayerLoopSystem
        {
            type = typeof(LongFrameLog),
            updateDelegate = () => Stamp(index),
        };
    }
}
