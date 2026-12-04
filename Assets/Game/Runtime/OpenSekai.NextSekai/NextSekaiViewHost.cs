using System;
using OpenSekai.Shared.Live.Simulation;
using Sekai;
using Sekai.Core.Live;
using Sekai.Live;
using UnityEngine;

namespace OpenSekai.NextSekai.Live
{
    /// <summary>
    /// The original live's own views around the dynamic stage: the background (the chart's movie, the shop stage or
    /// the cover), the score, combo, life and judgement text, and the result effect, each with the resource pack's
    /// skins. The engine draws the stage itself, so the views' lane, their note-show-rate line and the pause button
    /// are left out. The views run on the controller's clock and show the tally's score; they judge nothing.
    /// </summary>
    /// <remarks>
    /// The host takes over its boot, makes it the retained live boot (UserDataManager.FreeLiveBootData) and releases
    /// its skins when it goes. Per frame it allocates nothing.
    /// </remarks>
    internal sealed class NextSekaiViewHost : BaseLiveController
    {
        /// <summary>
        /// Where the stage sits among the front view's sprites: above its lane, under its score and life (from -92),
        /// with the particles one above it.
        /// </summary>
        private const int STAGE_SORTING_ORDER = -95;

        private LiveViewBase[] _views;
        private LiveFrontView _front;
        private JudgmentView _judgment;
        private JudgmentDescriptionView _description;
        private Transform _stageRoot;
        private bool _auto;

        /// <summary>
        /// Builds the views under <paramref name="parent"/> and sets them up. On failure the host is gone and its
        /// boot released; the caller draws the stage alone.
        /// </summary>
        public static NextSekaiViewHost Create(Transform parent, FreeLiveBootData boot)
        {
            var root = new GameObject("LiveViews");
            root.transform.SetParent(parent, false);
            var host = root.AddComponent<NextSekaiViewHost>();
            try
            {
                host.Begin(boot);
            }
            catch
            {
                // Destroying it runs OnExit, which releases the boot's skins.
                Destroy(root);
                throw;
            }

            return host;
        }

        protected override void OnAwake()
        {
            // Begin does the work: the boot arrives right after AddComponent.
        }

        private void Begin(FreeLiveBootData boot)
        {
            BootData = boot ?? throw new ArgumentNullException(nameof(boot));
            // The retained boot, as for the original live: the sound manager plays the resource pack's sounds from
            // it, and going back to the library releases its skins (again; releasing twice is harmless).
            UserDataManager.Instance.FreeLiveBootData = boot;
            Settings = boot.LiveSettingData;
            _auto = boot.IsAuto;
            liveBundleBuildData = ResourceCatalog.LiveBundleConfig.Load();
            LiveConfig.LoadMasterConfig();
            LiveConfig.LoadOptionData();
            LiveConfig.CacheSpeedTime = 0f;
            ApplyBuiltinSets();
            // The controller keeps the clock and its compensation; the views draw on the time it gives them.
            timingCompensation = new TimingCompensation(0f, 0f, 0f);
            LiveConfig.ViewLeadSeconds = 0f;
            EnsureBackgroundTextureSizeForCurrentScreen();

            _views = LiveViewFactory.Create(boot, transform);
            LiveViewExt.Setup(_views, this);
            LiveViewExt.OnLoad(_views);
            _front = Array.Find(_views, view => view is LiveFrontView) as LiveFrontView;
            if (_front == null || BaseCamera == null) throw new InvalidOperationException("The live's front view could not be set up.");

            _judgment = _front.GetComponentInChildren<JudgmentView>(true);
            _description = _front.GetComponentInChildren<JudgmentDescriptionView>(true);
            Hide<LaneView>();
            Hide<NoteShowRateView>();
            // No pause yet: the button shows as unavailable, as in a 段位 song that allows none.
            _front.GetComponentInChildren<LifeView>(true)?.Setup(null, null);

            _stageRoot = new GameObject("NextSekaiStage").transform;
            _stageRoot.SetParent(BaseCamera.transform, false);
            UpdateStageScale();
        }

        private void Hide<T>() where T : Component
        {
            T view = _front.GetComponentInChildren<T>(true);
            if (view != null) view.gameObject.SetActive(false);
        }

        /// <summary>
        /// Puts the stage renderer's object in front of the views' camera, scaled from Sonolus screen units (y from
        /// -1 to 1) to the camera's, between the views' lane and their score; its children (the particles) draw over it.
        /// </summary>
        public void Attach(GameObject stage)
        {
            stage.transform.SetParent(_stageRoot, false);
            foreach (Renderer part in stage.GetComponentsInChildren<Renderer>(true))
            {
                part.gameObject.layer = gameObject.layer;
                part.sortingOrder = part.gameObject == stage ? STAGE_SORTING_ORDER : STAGE_SORTING_ORDER + 1;
            }
        }

        /// <summary>The views' intro and fade-in, at <paramref name="timeline"/> (seconds on the audio file).</summary>
        public void StartViews(double timeline, LiveScore score)
        {
            float time = (float)timeline;
            LiveViewExt.MusicStart(_views, time);
            LiveViewExt.RhythmGameStart(_views);
            LiveViewExt.SetupScore(_views, score);
            LiveViewExt.UpdateCombo(_views, score);
            state = LiveControllerState.Playing;
        }

        /// <summary>The music started: the chart's movie, if any, starts with it.</summary>
        public void MusicPlaybackStarted(double timeline) => LiveViewExt.MusicPlaybackStart(_views, (float)timeline);

        /// <summary>A note was counted (<see cref="SonolusJudgmentTally.Judged"/>): the judgement text, score and combo.</summary>
        public void Judge(int judgment, int points, LiveScore score)
        {
            var info = (ToResult(judgment), NoteResultDescription.None);
            if (_judgment == null || _judgment.Excute(info)) _description?.Excute(info);
            _front.UpdateScore(ref score, points);
            LiveViewExt.UpdateCombo(_views, score);
        }

        private NoteResult ToResult(int judgment)
        {
            switch (judgment)
            {
                case SonolusJudgmentTally.JUDGMENT_PERFECT: return _auto ? NoteResult.Auto : NoteResult.Perfect;
                case SonolusJudgmentTally.JUDGMENT_GREAT: return NoteResult.Great;
                case SonolusJudgmentTally.JUDGMENT_GOOD: return NoteResult.Good;
                default: return NoteResult.Miss;
            }
        }

        /// <summary>Draws the views at <paramref name="timeline"/> (seconds on the audio file).</summary>
        public void Draw(double timeline)
        {
            UpdateStageScale();
            LiveViewExt.OnUpdate(_views, (float)timeline);
        }

        /// <summary>The result effect for a completed run, as the original live chooses it; how long it plays.</summary>
        public float PlayResultEffect(LiveScore score)
        {
            state = LiveControllerState.Finish;
            LiveResultAnimationType type = ResultOf(score);
            if (type == LiveResultAnimationType.None) return 0f;
            LiveViewExt.Result(_views, (int)type);
            return RESULT_EFFECT_HOLD_SECONDS;
        }

        internal static LiveResultAnimationType ResultOf(LiveScore score)
        {
            if (score.totalComboCount == 0) return LiveResultAnimationType.None;
            if (score.autoCount == score.totalComboCount) return LiveResultAnimationType.Clear;
            if (score.perfectCount == score.totalComboCount) return LiveResultAnimationType.AllPerfect;
            if (score.maxCombo == score.totalComboCount) return LiveResultAnimationType.FullCombo;
            return score.life > 0 ? LiveResultAnimationType.Clear : LiveResultAnimationType.LifeZero;
        }

        private void UpdateStageScale()
        {
            float size = BaseCamera != null ? BaseCamera.orthographicSize : 1f;
            Vector3 scale = _stageRoot.localScale;
            if (scale.x != size || scale.y != size) _stageRoot.localScale = new Vector3(size, size, 1f);
        }

        // The controller has its own back key; the views have no pause yet.
        protected override void OnPause()
        {
        }

        protected override void OnBackKey()
        {
        }

        protected override void OnExit()
        {
            state = LiveControllerState.None;
            if (_views != null) LiveViewExt.OnUnload(_views);
            LiveConfig.ViewLeadSeconds = 0f;
            (BootData as FreeLiveBootData)?.ReleaseMaterialAudio();
            if (BackgroundTexture != null)
            {
                BackgroundTexture.Release();
                Destroy(BackgroundTexture);
                BackgroundTexture = null;
            }
        }
    }
}
