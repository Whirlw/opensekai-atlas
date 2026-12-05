using System;
using System.Collections.Generic;
using CP;
using CriWare;
using OpenSekai.Shared.Live.Simulation;
using OpenSekai.Shared.Playback;
using OpenSekai.Shared.UI;
using Sekai;
using Sekai.Core.Live;
using Sekai.Live;
using UnityEngine;
using SonolusLevel = OpenSekai.NextSekai.SonolusLevel;

namespace OpenSekai.NextSekai.Live
{
    /// <summary>
    /// The dynamic-stage live: runs one level through the upstream play mode on the music clock, feeds it the
    /// player's touches (or autoplay's), draws what it draws and hands the score back to the library.
    /// </summary>
    /// <remarks>
    /// The clock is the chart's own time (level second zero is the audio file's bgmOffset). With the original live's
    /// views it waits at the start while the song's info page is up; then it runs free for a run-in before the music
    /// and after it, and follows the audio clock while the music plays. A pause (the views' pause button, the back
    /// key, or the system taking the screen) stops the clock, the music and the hold loops and opens the original
    /// live's pause card: resuming counts down three seconds first, a retry starts the level over in the same
    /// scene, and quitting counts as retired. The engine runs
    /// on that time minus the judge offset; it draws on the same time, so the visual latency setting does not
    /// apply yet. When the library sends the original live's views along (<see cref="NextSekaiBootData.Views"/>),
    /// the stage is drawn among them, over the live's background and under its score, and a completed run plays
    /// the live's result effect before it returns; every run leaves as the live does, fading to black. The engine's
    /// sound effects are the live's hit sounds (<see cref="NextSekaiSoundOutput"/>); autoplay has the engine schedule
    /// them at the notes' times. Per frame the controller allocates nothing.
    /// </remarks>
    public sealed class NextSekaiLiveController : SceneEntryPoint
    {
        private const double RUN_IN_SECONDS = 2.0;
        private const double END_MARGIN_SECONDS = 2.0;
        private const double LAST_NOTE_TIMEOUT_SECONDS = 10.0;
        private const double MAX_FREE_STEP_SECONDS = 0.1;
        private const double RESUME_COUNTDOWN_SECONDS = 3.0;

        // The original live's way out: the views fade to black over this long before the scene goes (and with it
        // the resource pack's skins, which the library releases as it is asked for).
        private const double FINISH_FADE_SECONDS = 2.0;

        // The fade runs on the frame clock; the scene goes a little after it is surely black.
        private const double FINISH_FADE_SLACK_SECONDS = 0.1;

        // How long the info page may hold the start at most, as in the original live (LiveStart's wait).
        private const double INTRO_WAIT_SECONDS = 6.0;
        private const double INTRO_WAIT_SLACK_SECONDS = 1.0;

        private enum Phase
        {
            Loading,

            /// <summary>The song's info page is up; the clock waits at the start.</summary>
            Intro,
            RunIn,
            Playing,
            Free,
            Paused,

            /// <summary>The resume countdown; the clock still waits.</summary>
            CountDown,
            Finished,
        }

        private NextSekaiBootData _boot;
        private SonolusEngine _engine;
        private SonolusLevel _level;
        private Dictionary<string, double> _options;
        private double _aspect;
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
        private ILivePauseMenu _pauseMenu;

        // The phase a pause interrupted, and when the countdown back to it ends (real time).
        private Phase _resumePhase;
        private double _countdownEnd;
        private double _introEnd;

        // Seconds on the audio file's timeline (chart time + bgmOffset), as the original live keeps it.
        private double _timeline;

        /// <summary>The views' boot, kept after the views take it over: the history record reads the run's facts from it.</summary>
        private FreeLiveBootData _historyBoot;
        private string _playId = string.Empty;
        private long _musicStartMs;
        private double _logicTime = double.NegativeInfinity;
        private double _lastNoteTime;
        private double _judgedAt = double.NaN;

        // A run's result, held while the views play the result effect and then fade out (real time).
        private PlayResult _heldResult;
        private double _fadeAt;
        private double _returnAt;
        private bool _fading;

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
            _engine = engine;
            _options = new Dictionary<string, double>
            {
                ["#NOTE_SPEED"] = Math.Clamp(_boot.NoteSpeed, 1.0, 12.0),
                ["#MIRROR"] = _boot.IsMirror ? 1 : 0,
                // Autoplay hits every note on time, so the engine schedules its sounds at the notes' times instead
                // of playing them on the frame that judges them.
                ["#EFFECT_AUTO"] = _boot.IsAuto ? 1 : 0,
            };
            _aspect = (double)Screen.width / Math.Max(1, Screen.height);
            _level = _boot.Level.PlayableBy(engine);
            // The views come first: they make the resource pack's sounds the live's, which the sounds look for. They take
            // the pack's note art and hit effects too, which the stage draws with while they last (a failed start
            // released them), and the settings' hit effect set. The pack's lane gives the stage's own slots, if any.
            LiveNoteSkin packNotes = _boot.Views?.NoteSkin;
            LiveSpriteSkin packLane = _boot.Views?.LaneSkin;
            LiveHitEffectSkin packEffects = _boot.Views?.HitFxSkin;
            int effectSet = _boot.Views?.LiveSettingData?.NoteEffect ?? 0;
            CreateViews();
            if (_views == null)
            {
                packNotes = null;
                packLane = null;
                packEffects = null;
            }
            SoundManager.Instance.LoadSoundBundle(LiveConfig.LIVE_COMMON_SOUND_BUNDLE, true);
            SoundManager.Instance.LoadSoundBundle(LiveConfig.BUILTIN_HIT_SOUND_BUNDLE, true);
            _soundOutput = new NextSekaiSoundOutput(engine.EffectClipNames, _boot.IsAuto);
            _sounds = new SonolusSoundEffects(_soundOutput.Available, _soundOutput);
            NextSekaiHitEffects hitEffects = _views?.CreateHitEffects(engine, _aspect, _boot.IsMirror);
            _renderer = new NextSekaiQuadRenderer(engine, transform, _boot.NoteSkinIndex, _boot.LongNoteOpacity, _sounds,
                packNotes: packNotes, packEffects: packEffects, effectSet: effectSet, hitEffects: hitEffects,
                defaultStage: !_level.HasStages, packLane: packLane);
            if (_views != null)
            {
                _views.Attach(_renderer.Object);
                // The views' cameras draw the whole live; the scene's camera only clears the screen under them.
                _camera.cullingMask = 0;
                _views.PauseRequested += Pause;
            }

            _input = _boot.IsAuto ? null : new NextSekaiTouchInput(_aspect);
            StartRun();
        }

        /// <summary>Runs the level from the start: at the beginning, and again for each retry.</summary>
        private void StartRun()
        {
            if (_tally != null && _views != null) _tally.Judged -= OnJudged;
            _playId = Guid.NewGuid().ToString("N");
            _runtime = new SonolusPlayRuntime(_engine, _level, _renderer, _aspect, _options);
            _runtime.Prepare();
            _tally = new SonolusJudgmentTally(_runtime, _boot.IsAuto);
            _autoplay = _boot.IsAuto ? new SonolusAutoplay(_runtime) : null;
            _input?.Reset();
            _lastNoteTime = LastNoteTime(_runtime);
            _logicTime = double.NegativeInfinity;
            _judgedAt = double.NaN;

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

            if (_views == null)
            {
                // No info page to fade the library's loading screen into: it goes now, over the stage.
                LiveEntryCurtain.Release();
                _phase = Phase.RunIn;
                return;
            }

            _tally.Judged += OnJudged;
            _views.BeginIntro(_timeline, _tally.Score);
            _introEnd = Time.realtimeSinceStartupAsDouble + Math.Max(INTRO_WAIT_SECONDS, _views.IntroDurationSeconds) +
                INTRO_WAIT_SLACK_SECONDS;
            _phase = Phase.Intro;
        }

        /// <summary>
        /// Sets the original live's views up around the stage. Without them, or when they cannot be set up, the
        /// stage is drawn alone by the scene's camera, as before.
        /// </summary>
        private void CreateViews()
        {
            FreeLiveBootData views = _boot.Views;
            _boot.Views = null;
            _historyBoot = views;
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

        /// <summary>Hits the live's own effects played for the engine.</summary>
        internal int HitCount => _renderer?.HitCount ?? 0;

        /// <summary>Holds whose effect is on now.</summary>
        internal int HeldCount => _renderer?.HeldCount ?? 0;

        /// <summary>The resource pack's note and stage slots drawn over the stage's atlas.</summary>
        internal int PackSlotCount => _renderer?.PackSlotCount ?? 0;

        /// <summary>The resource pack's hit effect atlases the particles draw with besides the built-in one.</summary>
        internal int PackEffectAtlasCount => _renderer?.PackEffectAtlasCount ?? 0;

        /// <summary>The camera the stage is drawn with, in Sonolus screen units.</summary>
        public Camera StageCamera => _views != null ? _views.BaseCamera : _camera;

        private void Update()
        {
            if (_phase == Phase.Finished && _heldResult != null)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (!_fading && now >= _fadeAt)
                {
                    FadeOut();
                    _returnAt = now + FINISH_FADE_SECONDS + FINISH_FADE_SLACK_SECONDS;
                }

                if (now < _returnAt) return;
                PlayResult result = _heldResult;
                _heldResult = null;
                SoundManager.Instance.StopIngame();
                ReturnToLibrary(result);
                return;
            }

            if (_phase == Phase.Loading || _phase == Phase.Finished) return;
            if (NativeInput.BackPressedThisFrame && !DialogBase.OwnsHardwareBack) OnBackKey();
            switch (_phase)
            {
                case Phase.Paused:
                    return;

                case Phase.CountDown:
                    if (Time.realtimeSinceStartupAsDouble < _countdownEnd) return;
                    ResumeRun();
                    break;

                case Phase.Intro:
                    // The stage's first frame goes up under the page, which fades out over it.
                    if (double.IsNegativeInfinity(_logicTime)) Step();
                    if (_phase == Phase.Intro && (_views.IsIntroFinished || Time.realtimeSinceStartupAsDouble >= _introEnd))
                    {
                        _phase = Phase.RunIn;
                        _views.StartRhythmGame();
                    }

                    return;
            }

            AdvanceClock();
            _views?.Draw(_timeline);
            Step();
        }

        /// <summary>Runs the engine for the frame at the clock's time, and ends the run once it is over.</summary>
        private void Step()
        {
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
                _pauseMenu?.Hide();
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

        /// <summary>Whether the run is paused or counting down back to play.</summary>
        internal bool IsPaused => _phase == Phase.Paused || _phase == Phase.CountDown;

        /// <summary>Whether the song's info page holds the start.</summary>
        internal bool IsInIntro => _phase == Phase.Intro;

        // The back key, as in the original live: it pauses, and resumes from the pause card. The info page waits.
        private void OnBackKey()
        {
            if (_phase == Phase.Paused) ResumeFromPause();
            else Pause();
        }

        /// <summary>
        /// Pauses the run and opens the pause card. Only while it plays (from the run-in to the end) or counts down
        /// back to it; otherwise nothing happens.
        /// </summary>
        internal void Pause()
        {
            if (_phase != Phase.RunIn && _phase != Phase.Playing && _phase != Phase.Free && _phase != Phase.CountDown) return;
            if (_phase != Phase.CountDown) _resumePhase = _phase;
            _phase = Phase.Paused;
            // Before the music the prepared playback waits on its own; resuming it would start it early.
            if (_resumePhase == Phase.Playing) SoundManager.Instance.Pause();
            _sounds.Pause();
            _views?.PauseViews();
            _pauseMenu ??= LivePauseMenus.Create(transform);
            LivePauseInfo info = _views != null ? _views.PauseInfo() : new LivePauseInfo { Title = _boot.Title, IsAuto = _boot.IsAuto };
            _pauseMenu.Show(info, ResumeFromPause, Retry, Quit);
        }

        /// <summary>Closes the pause card and counts down back to play.</summary>
        internal void ResumeFromPause()
        {
            if (_phase != Phase.Paused) return;
            _pauseMenu?.Hide();
            _phase = Phase.CountDown;
            _countdownEnd = Time.realtimeSinceStartupAsDouble + RESUME_COUNTDOWN_SECONDS;
            _views?.CountDown();
        }

        private void ResumeRun()
        {
            _phase = _resumePhase;
            if (_phase == Phase.Playing) SoundManager.Instance.Resume();
            _sounds.Resume();
            _views?.ResumeViews(_timeline);
        }

        /// <summary>Starts the level over, from the pause card.</summary>
        internal void Retry()
        {
            if (_phase == Phase.Loading || _phase == Phase.Finished) return;
            _pauseMenu?.Hide();
            _sounds.Reset();
            _renderer.ClearParticles();
            SoundManager.Instance.StopIngame();
            _views?.RetryViews();
            StartRun();
        }

        private void Quit()
        {
            _pauseMenu?.Hide();
            Finish(PlayResultKind.Retired);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Pause();
        }

        // The notification shade or a call overlay takes the focus without pausing the app; the live stops for them
        // too, as the original does. Not in the editor, where clicking another window would pause every test play.
        private void OnApplicationFocus(bool focused)
        {
            if (!focused && !Application.isEditor) Pause();
        }

        private void Finish(PlayResultKind kind)
        {
            if (_phase == Phase.Finished) return;
            _phase = Phase.Finished;
            _pauseMenu?.Hide();
            _sounds?.StopAll();
            // The stage stays as it was under the result effect; the hits' light goes out with the run.
            _renderer?.ClearParticles();
            LiveScore score = _tally?.Score ?? default;
            RankingSettlement settlement = RecordHistory(kind, score);
            var result = new PlayResult(kind, _boot.IsAuto, _boot.PackageDirectory, _boot.Title, _boot.PlayLevel, score,
                settlement: settlement, difficulty: _boot.Difficulty).AsDynamicStage();
            if (_views == null)
            {
                SoundManager.Instance.StopIngame();
                ReturnToLibrary(result);
                return;
            }

            // As in the original live: a completed run plays the result effect with the music on under it, then the
            // views fade to black (a retired run fades at once) and the scene goes behind the black.
            float hold = kind == PlayResultKind.Completed ? _views.PlayResultEffect(score) : 0f;
            _heldResult = result;
            _fading = false;
            _fadeAt = Time.realtimeSinceStartupAsDouble + hold;
            _returnAt = _fadeAt + FINISH_FADE_SECONDS + FINISH_FADE_SLACK_SECONDS;
            if (hold <= 0f) FadeOut();
        }

        /// <summary>
        /// Writes the run down through the library's recorder, like the original live. A failure leaves the result
        /// without a settlement, which the result page shows as not recorded, instead of losing the way back.
        /// </summary>
        private RankingSettlement RecordHistory(PlayResultKind kind, LiveScore score)
        {
            IPlayHistoryRecorder recorder = PlayHistoryRecorder.Current;
            if (recorder == null || _historyBoot == null) return null;
            try
            {
                return recorder.Finish(_historyBoot, score, kind, (long)Math.Round(Math.Max(0.0, _timeline) * 1000.0),
                    MusicLengthMs(), _playId, _boot.ChartHash, PlaySessionContext.RULES_VERSION);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                return null;
            }
        }

        /// <summary>The length of the registered BGM, 0 when the level plays without music.</summary>
        private long MusicLengthMs()
        {
            if (string.IsNullOrEmpty(_boot.MusicCueName)) return 0L;
            foreach (CriAtomEx.CueInfo cue in SoundManager.Instance.GetCueInfos(_boot.MusicCueName))
            {
                if ((string.IsNullOrEmpty(cue.name) || cue.name == _boot.MusicCueName) && cue.length > 0) return cue.length;
            }

            return 0L;
        }

        private void FadeOut()
        {
            _fading = true;
            _views.FadeOut((float)FINISH_FADE_SECONDS);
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
            if (_views != null) _views.PauseRequested -= Pause;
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
