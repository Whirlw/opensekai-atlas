using System;
using System.Collections.Generic;
using CP;
using CriWare;
using OpenSekai.Shared.Live.Simulation;
using OpenSekai.Shared.Playback;
using Sekai;
using Sekai.Core.Live;
using UnityEngine;
using UnityEngine.InputSystem;
using SonolusLevel = OpenSekai.NextSekai.SonolusLevel;

namespace OpenSekai.NextSekai.Live
{
    /// <summary>
    /// The dynamic-stage live: runs one level through the upstream play mode on the music clock, feeds it the
    /// player's touches (or autoplay's), draws what it draws and hands the score back to the library.
    /// </summary>
    /// <remarks>
    /// The clock is the chart's own time (level second zero is the audio file's bgmOffset). It runs free for a
    /// run-in before the music and after it, and follows the audio clock while the music plays. The engine runs
    /// on that time minus the judge offset; it draws on the same time, so the visual latency setting does not
    /// apply yet. Per frame the controller allocates nothing.
    /// </remarks>
    public sealed class NextSekaiLiveController : SceneEntryPoint
    {
        private const double RUN_IN_SECONDS = 2.0;
        private const double END_MARGIN_SECONDS = 2.0;
        private const double LAST_NOTE_TIMEOUT_SECONDS = 10.0;
        private const double MAX_FREE_STEP_SECONDS = 0.1;

        private enum Phase
        {
            Loading,
            RunIn,
            Playing,
            Free,
            Finished,
        }

        private NextSekaiBootData _boot;
        private Camera _camera;
        private NextSekaiQuadRenderer _renderer;
        private SonolusPlayRuntime _runtime;
        private SonolusJudgmentTally _tally;
        private SonolusAutoplay _autoplay;
        private NextSekaiTouchInput _input;
        private TimingCompensation _compensation;
        private Phase _phase = Phase.Loading;
        private bool _hasMusic;

        // Seconds on the audio file's timeline (chart time + bgmOffset), as the original live keeps it.
        private double _timeline;
        private long _musicStartMs;
        private double _logicTime = double.NegativeInfinity;
        private double _lastNoteTime;
        private double _judgedAt = double.NaN;

        protected override void Start()
        {
            base.Start();
            _boot = NextSekaiBoot.Take();
            if (_boot?.Level == null)
            {
                ReturnToLibrary(null);
                return;
            }

            FramerateUtility.ApplyFrameRateLimit(_boot.FrameRateLimit);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _camera = CreateCamera();
            _compensation = new TimingCompensation(_boot.AudioLatencyMs, _boot.VisualLatencyMs, _boot.JudgeOffsetMs);
            BeginAsync();
        }

        private async void BeginAsync()
        {
            SonolusEngine engine;
            try
            {
                engine = await NextSekaiEngineCache.LoadAsync();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                ReturnToLibrary(PlayResult.FromLoadError(_boot.Title, _boot.IsAuto, _boot.PackageDirectory, "动态舞台引擎加载失败。"));
                return;
            }

            if (this == null) return;
            try
            {
                Begin(engine);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                string message = exception is System.IO.InvalidDataException or InvalidOperationException
                    ? exception.Message
                    : "动态舞台引擎无法加载这张谱面。";
                ReturnToLibrary(PlayResult.FromLoadError(_boot.Title, _boot.IsAuto, _boot.PackageDirectory, message));
            }
        }

        private void Begin(SonolusEngine engine)
        {
            var options = new Dictionary<string, double>
            {
                ["#NOTE_SPEED"] = Math.Clamp(_boot.NoteSpeed, 1.0, 12.0),
                ["#MIRROR"] = _boot.IsMirror ? 1 : 0,
            };
            double aspect = (double)Screen.width / Math.Max(1, Screen.height);
            _renderer = new NextSekaiQuadRenderer(engine, transform, _boot.NoteSkinIndex, _boot.LongNoteOpacity);
            _runtime = new SonolusPlayRuntime(engine, _boot.Level.PlayableBy(engine), _renderer, aspect, options);
            _runtime.Prepare();
            _tally = new SonolusJudgmentTally(_runtime, _boot.IsAuto);
            _autoplay = _boot.IsAuto ? new SonolusAutoplay(_runtime) : null;
            _input = _boot.IsAuto ? null : new NextSekaiTouchInput(aspect);
            _lastNoteTime = LastNoteTime(_runtime);

            double start = -RUN_IN_SECONDS;
            _timeline = start + _boot.BgmOffset;
            double musicStart = Math.Max(0.0, _timeline);
            _hasMusic = !string.IsNullOrEmpty(_boot.MusicCueName);
            if (_hasMusic)
            {
                SoundManager.Instance.PrepareIngameBGM(_boot.MusicCueName, (float)musicStart);
                _musicStartMs = _compensation.TimelineAtPlayback((long)Math.Round(musicStart * 1000.0));
                _hasMusic = SoundManager.Instance.GetIngameStatus() != CriAtomExPlayback.Status.Error;
            }

            _phase = Phase.RunIn;
        }

        /// <summary>The time the engine ran its last frame at (chart seconds minus the judge offset).</summary>
        public double EngineTime => _logicTime;

        /// <summary>The camera the stage is drawn with, in Sonolus screen units.</summary>
        public Camera StageCamera => _camera;

        private void Update()
        {
            if (_phase == Phase.Loading || _phase == Phase.Finished) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                Finish(PlayResultKind.Retired);
                return;
            }

            AdvanceClock();
            double logic = _timeline - _boot.BgmOffset - _compensation.LogicDelaySeconds;
            if (logic <= _logicTime) return;
            double delta = double.IsNegativeInfinity(_logicTime) ? 0.0 : logic - _logicTime;
            _logicTime = logic;

            try
            {
                var touches = _autoplay != null
                    ? _autoplay.Touches(logic, delta)
                    : _input.Read(logic, Time.realtimeSinceStartupAsDouble, delta);
                _renderer.BeginFrame(_runtime);
                _runtime.Step(logic, delta, touches);
                _renderer.EndFrame();
                _tally.Update();
            }
            catch (Exception exception)
            {
                // A frame the interpreter cannot run would otherwise throw every frame and freeze the stage.
                Debug.LogException(exception);
                SoundManager.Instance.StopIngame();
                ReturnToLibrary(PlayResult.FromLoadError(_boot.Title, _boot.IsAuto, _boot.PackageDirectory,
                    FormattableString.Invariant($"动态舞台引擎在 {logic:0.0} 秒处出错，已停止游玩。")));
                return;
            }

            if (_tally.Remaining == 0 && double.IsNaN(_judgedAt)) _judgedAt = logic;
            bool judged = !double.IsNaN(_judgedAt) && logic >= _judgedAt + END_MARGIN_SECONDS;
            bool stuck = logic >= _lastNoteTime + LAST_NOTE_TIMEOUT_SECONDS;
            if (judged || stuck) Finish(PlayResultKind.Completed);
        }

        private void AdvanceClock()
        {
            switch (_phase)
            {
                case Phase.RunIn:
                    AdvanceFree();
                    if (_hasMusic && _timeline * 1000.0 >= _musicStartMs)
                    {
                        SoundManager.Instance.ResumePreparedPlaybackIngame();
                        _phase = Phase.Playing;
                    }
                    else if (!_hasMusic && _timeline >= 0)
                    {
                        _phase = Phase.Free;
                    }

                    return;

                case Phase.Playing:
                    if (SoundManager.Instance.GetIngameStatus() == CriAtomExPlayback.Status.Playing)
                    {
                        long playback = SoundManager.Instance.GetAudioSyncedUnityTimer();
                        double timeline = _compensation.TimelineAtPlayback(playback) / 1000.0;
                        if (playback > 0 && timeline > _timeline) _timeline = timeline;
                        return;
                    }

                    _phase = Phase.Free;
                    AdvanceFree();
                    return;

                default:
                    AdvanceFree();
                    return;
            }
        }

        private void AdvanceFree() => _timeline += Math.Min(Time.unscaledDeltaTime, MAX_FREE_STEP_SECONDS);

        private void Finish(PlayResultKind kind)
        {
            if (_phase == Phase.Finished) return;
            _phase = Phase.Finished;
            SoundManager.Instance.StopIngame();
            LiveScore score = _tally?.Score ?? default;
            ReturnToLibrary(new PlayResult(kind, _boot.IsAuto, _boot.PackageDirectory, _boot.Title, _boot.PlayLevel, score,
                difficulty: _boot.Difficulty).AsDynamicStage());
        }

        private void ReturnToLibrary(PlayResult result)
        {
            _phase = Phase.Finished;
            if (result != null) PlayResultHandoff.Publish(result);
            var scene = _boot?.ReturnScene ?? SceneManager.Scene.Library;
            if (scene != SceneManager.Scene.None) SceneManager.Instance.RequestScene(scene);
        }

        protected override void ExitScene()
        {
            base.ExitScene();
            if (_phase != Phase.Finished) SoundManager.Instance.StopIngame();
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }

        private void OnDestroy()
        {
            _renderer?.Dispose();
            _input?.Dispose();
        }

        private Camera CreateCamera()
        {
            var camera = gameObject.GetComponent<Camera>();
            if (camera == null) camera = new GameObject("NextSekaiCamera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 1f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = -10f;
            camera.farClipPlane = 10f;
            camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.position = Vector3.zero;
            return camera;
        }

        private static double LastNoteTime(SonolusPlayRuntime runtime)
        {
            double last = 0;
            for (int e = 0; e < runtime.LevelEntityCount; e++)
            {
                if (!runtime.Engine.Archetypes[runtime.ArchetypeOf(e)].HasInput) continue;
                last = Math.Max(last, runtime.EntityData(e, SonolusAutoplay.NOTE_TARGET_TIME));
            }

            return last;
        }
    }
}
