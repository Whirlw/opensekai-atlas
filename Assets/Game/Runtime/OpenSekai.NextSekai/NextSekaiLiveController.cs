using System;
using System.Collections.Generic;
using CP;
using CriWare;
using OpenSekai.Shared.Live.Simulation;
using OpenSekai.Shared.Playback;
using Sekai;
using Sekai.Core.Live;
using Sekai.Live;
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
    /// apply yet. When the library sends the original live's views along (<see cref="NextSekaiBootData.Views"/>),
    /// the stage is drawn among them, over the live's background and under its score, and a completed run plays
    /// the live's result effect before it returns. The engine's sound effects are the live's hit sounds
    /// (<see cref="NextSekaiSoundOutput"/>); autoplay has the engine schedule them at the notes' times. Per frame
    /// the controller allocates nothing.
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
        private NextSekaiViewHost _views;
        private NextSekaiQuadRenderer _renderer;
        private NextSekaiSoundOutput _soundOutput;
        private SonolusSoundEffects _sounds;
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

        // A completed run's result, held while the views play the result effect.
        private PlayResult _heldResult;
        private double _returnAt;

        protected override void Start()
        {
            base.Start();
            _boot = NextSekaiBoot.Take();
            if (_boot?.Level == null)
            {
                ReleaseViews();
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
                ReleaseViews();
                ReturnToLibrary(PlayResult.FromLoadError(_boot.Title, _boot.IsAuto, _boot.PackageDirectory, "动态舞台引擎加载失败。"));
                return;
            }

            if (this == null)
            {
                ReleaseViews();
                return;
            }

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
                // Autoplay hits every note on time, so the engine schedules its sounds at the notes' times instead
                // of playing them on the frame that judges them.
                ["#EFFECT_AUTO"] = _boot.IsAuto ? 1 : 0,
            };
            double aspect = (double)Screen.width / Math.Max(1, Screen.height);
            // The views come first: they make the resource pack's sounds the live's, which the sounds look for.
            CreateViews();
            SoundManager.Instance.LoadSoundBundle(LiveConfig.LIVE_COMMON_SOUND_BUNDLE, true);
            SoundManager.Instance.LoadSoundBundle(LiveConfig.BUILTIN_HIT_SOUND_BUNDLE, true);
            _soundOutput = new NextSekaiSoundOutput(engine.EffectClipNames, _boot.IsAuto);
            _sounds = new SonolusSoundEffects(_soundOutput.Available, _soundOutput);
            _renderer = new NextSekaiQuadRenderer(engine, transform, _boot.NoteSkinIndex, _boot.LongNoteOpacity, _sounds);
            if (_views != null)
            {
                _views.Attach(_renderer.Object);
                // The views' cameras draw the whole live; the scene's camera only clears the screen under them.
                _camera.cullingMask = 0;
            }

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
            if (_views != null)
            {
                _tally.Judged += OnJudged;
                _views.StartViews(_timeline, _tally.Score);
            }
        }

        /// <summary>
        /// Sets the original live's views up around the stage. Without them, or when they cannot be set up, the
        /// stage is drawn alone by the scene's camera, as before.
        /// </summary>
        private void CreateViews()
        {
            FreeLiveBootData views = _boot.Views;
            _boot.Views = null;
            if (views == null) return;
            try
            {
                _views = NextSekaiViewHost.Create(transform, views);
            }
            catch (Exception exception)
            {
                // The host released the views' skins as it went.
                Debug.LogException(exception);
            }
        }

        /// <summary>Releases the views' skins when the views were never made.</summary>
        private void ReleaseViews()
        {
            _boot?.Views?.ReleaseMaterialAudio();
            if (_boot != null) _boot.Views = null;
        }

        private void OnJudged(int judgment, int points) => _views.Judge(judgment, points, _tally.Score);

        /// <summary>The time the engine ran its last frame at (chart seconds minus the judge offset).</summary>
        public double EngineTime => _logicTime;

        /// <summary>Particle effects on the stage now.</summary>
        internal int ParticleCount => _renderer?.ParticleCount ?? 0;

        /// <summary>The camera the stage is drawn with, in Sonolus screen units.</summary>
        public Camera StageCamera => _views != null ? _views.BaseCamera : _camera;

        private void Update()
        {
            if (_phase == Phase.Finished && _heldResult != null && Time.realtimeSinceStartupAsDouble >= _returnAt)
            {
                PlayResult result = _heldResult;
                _heldResult = null;
                SoundManager.Instance.StopIngame();
                ReturnToLibrary(result);
                return;
            }

            if (_phase == Phase.Loading || _phase == Phase.Finished) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                Finish(PlayResultKind.Retired);
                return;
            }

            AdvanceClock();
            _views?.Draw(_timeline);
            double logic = _timeline - _boot.BgmOffset - _compensation.LogicDelaySeconds;
            if (logic <= _logicTime) return;
            double delta = double.IsNegativeInfinity(_logicTime) ? 0.0 : logic - _logicTime;
            _logicTime = logic;

            try
            {
                var touches = _autoplay != null
                    ? _autoplay.Touches(logic, delta)
                    : _input.Read(logic, Time.realtimeSinceStartupAsDouble, delta);
                _renderer.BeginFrame(_runtime, logic);
                _soundOutput.BeginFrame(logic);
                _sounds.BeginFrame(logic);
                _runtime.Step(logic, delta, touches);
                _sounds.Update(logic);
                _renderer.EndFrame(logic);
                _tally.Update();
            }
            catch (Exception exception)
            {
                // A frame the interpreter cannot run would otherwise throw every frame and freeze the stage.
                Debug.LogException(exception);
                _sounds.StopAll();
                _renderer.ClearParticles();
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
                        _views?.MusicPlaybackStarted(_timeline);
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
            _sounds?.StopAll();
            // The stage stays as it was under the result effect; the hits' light goes out with the run.
            _renderer?.ClearParticles();
            LiveScore score = _tally?.Score ?? default;
            var result = new PlayResult(kind, _boot.IsAuto, _boot.PackageDirectory, _boot.Title, _boot.PlayLevel, score,
                difficulty: _boot.Difficulty).AsDynamicStage();
            float hold = kind == PlayResultKind.Completed && _views != null ? _views.PlayResultEffect(score) : 0f;
            if (hold > 0f)
            {
                // The music plays on under the result effect, as in the original live.
                _heldResult = result;
                _returnAt = Time.realtimeSinceStartupAsDouble + hold;
                return;
            }

            SoundManager.Instance.StopIngame();
            ReturnToLibrary(result);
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
            if (_phase != Phase.Finished || _heldResult != null) SoundManager.Instance.StopIngame();
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            _heldResult = null;
        }

        private void OnDestroy()
        {
            _sounds?.StopAll();
            ReleaseViews();
            if (_tally != null && _views != null) _tally.Judged -= OnJudged;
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
