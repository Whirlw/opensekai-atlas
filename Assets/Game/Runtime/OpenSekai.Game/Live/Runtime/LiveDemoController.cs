using System.Collections;
using System.Collections.Generic;
using System.Threading;
using OpenSekai.Shared.Diagnostics;
using OpenSekai.Shared.Live.Simulation;
using OpenSekai.Shared.Settings;
using Sekai.Live;
using UnityEngine;

namespace Sekai.Core.Live
{
	/// <summary>
	/// The resource pack page's demo: the live's own views and logic playing a short chart on
	/// autoplay, drawn into a texture instead of the screen. After a round the five result effects
	/// play one after another, then the round starts again.
	///
	/// It shows what a live shows (the judgment text and combo as a PERFECT hand would get them, no
	/// AUTO label) but leaves the rest of a live out: no music, no input, no pause, no history, and
	/// none of the screen-wide changes (resolution, frame rate, sleep, garbage collector) a live makes.
	/// The views lay themselves out for the screen, so the target has the screen's aspect. The root
	/// sits far from the page cameras, whose culling masks take every layer.
	///
	/// The shop shows a stage the same way with <c>stageOnly</c>: one round that never ends, so a chart
	/// with no notes leaves the lanes empty under the moving background and no result effect plays.
	/// </summary>
	public sealed class LiveDemoController : BaseLiveController
	{
		/// <summary>The order the result effects play in after each round.</summary>
		private static readonly LiveResultAnimationType[] _resultTypes =
		{
			LiveResultAnimationType.AllPerfect,
			LiveResultAnimationType.FullCombo,
			LiveResultAnimationType.Clear,
			LiveResultAnimationType.LifeZero,
			LiveResultAnimationType.Failure,
		};

		/// <summary>The round starts this long before the first note, with notes already on the lanes.</summary>
		private const float LEAD_IN_SECONDS = 0.5f;

		/// <summary>The pause between the last note and the first result effect.</summary>
		private const float AFTER_NOTES_SECONDS = 0.9f;

		/// <summary>How long each result effect stays before the next.</summary>
		private const float RESULT_SECONDS = 3.2f;

		/// <summary>The current demo, if any: its sounds go through <see cref="SoundManager"/> while it runs.</summary>
		internal static LiveDemoController Current { get; private set; }

		private LiveViewBase[] _views;
		private LiveLogic _logic;
		private LiveLogic _preparedLogic;
		private RenderTexture _target;
		private Coroutine _results;
		private bool _roundOver;
		private bool _stageOnly;
		private bool _audible;
		private bool _held;
		private double _clockRemainderMs;

		/// <summary>The demo this one paused while it got ready; it plays on once this one goes (X-A1).</summary>
		private LiveDemoController _paused;

		/// <summary>
		/// Builds the views under a new object at <paramref name="position"/> and starts the first
		/// round. The demo owns <paramref name="boot"/> and its skins from here on, and releases them
		/// when destroyed; <paramref name="target"/> stays the caller's. With <paramref name="stageOnly"/> the
		/// round is never ended: no result effects, no restart.
		/// </summary>
		public static LiveDemoController Create(Transform parent, Vector3 position, FreeLiveBootData boot, RenderTexture target,
			bool stageOnly = false)
		{
			var demo = CreateRoot(parent, position, boot);
			demo._stageOnly = stageOnly;
			try
			{
				demo.Begin(boot, target);
			}
			catch
			{
				// Destroying it runs OnExit, which releases what it took over.
				Destroy(demo.gameObject);
				throw;
			}

			return demo;
		}

		/// <summary>
		/// Builds the demo under an inactive parent so its cameras stay off until the views are ready,
		/// then sets the views up over a few frames (<see cref="BeginAsync"/>). The resource pack page and
		/// the shop's stage preview (<paramref name="stageOnly"/>, as in <see cref="Create"/>) start this way.
		/// </summary>
		public static async Awaitable<LiveDemoController> CreateAsync(Transform parent, Vector3 position,
			FreeLiveBootData boot, RenderTexture target, CancellationToken token, bool stageOnly = false)
		{
			LiveDemoController previous = Current;
			var demo = CreateRoot(parent, position, boot);
			demo._stageOnly = stageOnly;
			CapLoadingTime();
			try
			{
				var staging = new GameObject("PreparingViews");
				staging.SetActive(false);
				staging.transform.SetParent(demo.transform, false);
				var views = await LiveViewFactory.CreateDemoViewsAsync(staging.transform, token);
				foreach (var view in views)
					if (view is LiveFrontView front) await front.PrepareDemoEffectsAsync(demo, boot, token);
				// The round's note pools would otherwise read their prefabs and sprites in the frame it starts.
				int skin = Mathf.Clamp(boot.LiveSettingData?.NoteSkinIndex ?? 0, 0, 1);
				var noteAssets = await NotesViewManager.PreloadNoteAssetsAsync(LiveConfig.GetNoteBundleName(skin), token);
				token.ThrowIfCancellationRequested();
				await Background2DView.WarmDefaultBackgroundAsync(token);
				token.ThrowIfCancellationRequested();
				await demo.BeginAsync(boot, target, views, staging, token);
				System.GC.KeepAlive(noteAssets);
				return demo;
			}
			catch
			{
				if (demo != null) Destroy(demo.gameObject);
				// The demo that was playing took a pause for this one; it plays on.
				if (previous != null && previous != demo)
				{
					previous._held = false;
					if (Current == null || Current == demo) Current = previous;
				}
				throw;
			}
			finally
			{
				RestoreLoadingTime();
			}
		}

		private static int _loadingCaps;
		private static UnityEngine.ThreadPriority _loadingPriority;
		private static float _instantiateMs;

		/// <summary>
		/// While a demo prepares, Unity finishes its asynchronous loads and instantiations on the main thread
		/// at the start of a frame, up to a budget per frame; the page under the demo keeps moving, so the
		/// budget is kept small (2 ms) until the demo is ready. Nested preparations share one cap.
		/// </summary>
		private static void CapLoadingTime()
		{
			if (_loadingCaps++ > 0) return;
			_loadingPriority = Application.backgroundLoadingPriority;
			_instantiateMs = AsyncInstantiateOperation.GetIntegrationTimeMS();
			Application.backgroundLoadingPriority = UnityEngine.ThreadPriority.Low;
			AsyncInstantiateOperation.SetIntegrationTimeMS(2f);
		}

		private static void RestoreLoadingTime()
		{
			if (--_loadingCaps > 0) return;
			// A live that started meanwhile set its own priority; that one stands.
			if (Application.backgroundLoadingPriority == UnityEngine.ThreadPriority.Low) Application.backgroundLoadingPriority = _loadingPriority;
			AsyncInstantiateOperation.SetIntegrationTimeMS(_instantiateMs);
		}

		private static LiveDemoController CreateRoot(Transform parent, Vector3 position, FreeLiveBootData boot)
		{
			var root = new GameObject("LiveDemo");
			root.transform.SetParent(parent, false);
			root.transform.position = position;
			var demo = root.AddComponent<LiveDemoController>();
			demo.BootData = boot;
			demo.Settings = boot.LiveSettingData;
			return demo;
		}

		/// <summary>Whether the demo's hit sounds and result voices are heard. Off at first.</summary>
		public bool Audible
		{
			get => _audible;
			set
			{
				if (_audible == value) return;
				if (value) LoadSounds();
				_audible = value;
				if (!value) Silence();
			}
		}

		/// <summary>The pack sounds of this demo, played instead of the built-in cue when bound.</summary>
		internal LiveMaterialAudio MaterialAudio => (BootData as FreeLiveBootData)?.MaterialAudio;

		protected override void OnAwake()
		{
			// Begin does the work: the boot data arrives right after AddComponent.
		}

		private void Begin(FreeLiveBootData boot, RenderTexture target)
		{
			Configure(target);
			_views = LiveViewFactory.Create(boot, transform);
			LiveViewExt.Setup(_views, this);
			LiveViewExt.OnLoad(_views);
			RouteCameras();
			StartRound();
		}

		/// <summary>
		/// <see cref="Begin"/> for views made ahead, a frame for each of its heavy steps (switching the
		/// views on and setting them up, loading them, making the first round's logic, setting that
		/// logic up, starting the round) so the page
		/// under the demo keeps moving. Until the last step the cameras draw into a spare texture
		/// instead of the screen, and a demo that is already playing waits: both read the same
		/// static live configuration.
		/// </summary>
		private async Awaitable BeginAsync(FreeLiveBootData boot, RenderTexture target, LiveViewBase[] views, GameObject staging,
			CancellationToken token)
		{
			LiveDemoController previous = Current;
			if (previous != null)
			{
				previous._held = true;
				_paused = previous;
			}
			// Resumed by a finished load, at the start of a frame that already integrates it: start afresh.
			await Awaitable.NextFrameAsync(token);
			using (FrameSpans.Measure("demo.configure")) Configure(target);
			RenderTexture spare = RenderTexture.GetTemporary(target.width, target.height, 24);
			var parked = new List<(Camera Camera, int Mask)>();
			try
			{
				await Awaitable.NextFrameAsync(token);
				FrameSpans.Scope setup = FrameSpans.Measure("demo.setup");
				// Parked before they wake: a camera switched on here would draw this frame. Until the views are
				// set up the cameras draw nothing either: a half-made view drawn every frame costs more than the
				// setup step it shares the frame with.
				foreach (var view in views)
				{
					foreach (Camera camera in view.GetComponentsInChildren<Camera>(true))
					{
						if (camera.targetTexture != null) continue;
						camera.targetTexture = spare;
						parked.Add((camera, camera.cullingMask));
						camera.cullingMask = 0;
					}
				}
				using (FrameSpans.Measure("demo.attach"))
				{
					foreach (var view in views) view.transform.SetParent(transform, false);
				}
				Destroy(staging);
				_views = views;
				MuteListeners();
				setup.Dispose();
				// The views' setup a piece per frame, the first in the frame that wakes them.
				await RunSteps(LiveViewExt.SetupSteps(_views, this), "demo.viewSetup", token);
				// The views' first full draw, into the spare texture, in a frame of its own.
				foreach ((Camera camera, int mask) in parked)
					if (camera != null) camera.cullingMask = mask;
				await Awaitable.NextFrameAsync(token);
				using (FrameSpans.Measure("demo.load")) LiveViewExt.OnLoad(_views);
				await Awaitable.NextFrameAsync(token);
				// The first round's logic: its first construction and its note pools each take a frame of their own.
				LiveLogic logic;
				using (FrameSpans.Measure("demo.newLogic")) logic = new LiveLogic(liveBundleBuildData);
				await Awaitable.NextFrameAsync(token);
				await RunSteps(logic.SetupSteps(BootData, _views), "demo.logic", token);
				using (FrameSpans.Measure("demo.logic")) SetUpScoring(logic);
				_preparedLogic = logic;
				await Awaitable.NextFrameAsync(token);
			}
			finally
			{
				foreach ((Camera camera, int mask) in parked)
				{
					if (camera == null) continue;
					if (camera.targetTexture == spare) camera.targetTexture = null;
					if (camera.cullingMask == 0) camera.cullingMask = mask;
				}
				RenderTexture.ReleaseTemporary(spare);
			}

			using (FrameSpans.Measure("demo.start"))
			{
				RouteCameras();
				StartRound();
			}
		}

		/// <summary>
		/// A demo paused for another plays on once that one goes. Its page may have let the texture go
		/// meanwhile: a released one is made again before it is drawn into, and a destroyed one leaves
		/// the demo nothing to draw on, so it stays held with its camera off rather than drawing over
		/// the whole screen (a camera whose texture is gone renders to the display).
		/// </summary>
		internal void PlayOn()
		{
			if (_target == null)
			{
				_held = true;
				if (BaseCamera != null)
				{
					BaseCamera.targetTexture = null;
					BaseCamera.enabled = false;
				}
				return;
			}
			if (!_target.IsCreated()) _target.Create();
			Configure(_target);
			RouteCameras();
		}

		/// <summary>True while another demo has this one paused, or it has nothing left to draw into.</summary>
		internal bool IsHeld => _held;

		private void Configure(RenderTexture target)
		{
			_target = target;
			Current = this;
			liveBundleBuildData = ResourceCatalog.LiveBundleConfig.Load();
			LiveConfig.LoadMasterConfig();
			LiveConfig.LoadOptionData();
			LiveConfig.CacheSpeedTime = 0f;
			ApplyBuiltinSets();
			timingCompensation = new TimingCompensation(0f, 0f, 0f);
			LiveConfig.HasVisualLatency = false;
			LiveConfig.ViewLeadSeconds = 0f;
			// A demo plays at 1×, whatever a 段位 or practice live before it left behind (X-A9).
			LiveConfig.PracticeWindowScale = LiveConfig.PracticeScrollScale = 1f;
			EnsureBackgroundTextureSizeForCurrentScreen();
		}
		private void LoadSounds()
		{
			SoundManager.Instance.LoadSoundBundle(LiveConfig.LIVE_COMMON_SOUND_BUNDLE, true);
			SoundManager.Instance.LoadSoundBundle(LiveConfig.BUILTIN_HIT_SOUND_BUNDLE, true);
		}

		/// <summary>
		/// The front camera draws the whole live (the effect camera is only stacked on it, and the
		/// background cameras render once into their own texture). Point it at the target, and keep
		/// the prefab's audio listener off: the page already has one.
		/// </summary>
		private void RouteCameras()
		{
			if (BaseCamera != null)
			{
				BaseCamera.targetTexture = _target;
				BaseCamera.forceIntoRenderTexture = true;
			}

			MuteListeners();
		}

		private void MuteListeners()
		{
			foreach (AudioListener listener in GetComponentsInChildren<AudioListener>(true))
			{
				listener.enabled = false;
			}

			SoundManager.NotifySceneAudioListenersChanged();
		}

		private void StartRound()
		{
			if (_results != null)
			{
				StopCoroutine(_results);
				_results = null;
			}

			if (_logic != null)
			{
				_logic.ConnectorAudio.Reset();
				LiveViewExt.Result(_views, (int)LiveResultAnimationType.None);
				LiveViewExt.Retry(_views);
			}

			if (_preparedLogic != null)
			{
				_logic = _preparedLogic;
				_preparedLogic = null;
			}
			else
			{
				using (FrameSpans.Measure("demo.logic"))
				{
					_logic = new LiveLogic(liveBundleBuildData);
					SetUpLogic(_logic);
				}
			}

			_roundOver = false;
			_clockRemainderMs = 0d;
			currentMusicTimeMs = (long)(-LEAD_IN_SECONDS * 1000f);
			float viewTime = CurrentViewTimeSeconds;
			LiveViewExt.MusicStart(_views, viewTime);
			LiveViewExt.MusicPlaybackStart(_views, viewTime);
			LiveViewExt.RhythmGameStart(_views);
			_logic.RefreshInput();
			state = LiveControllerState.Playing;
		}

		private void SetUpLogic(LiveLogic logic)
		{
			logic.Setup(BootData, _views);
			SetUpScoring(logic);
		}

		private void SetUpScoring(LiveLogic logic)
		{
			logic.SetSkillLogic(new SkillLogic());
			logic.SetScoreLogic(new ScoreLogic(liveBundleBuildData));
		}

		/// <summary>Runs <paramref name="steps"/> a step per frame, each under <paramref name="label"/>, then waits a frame.</summary>
		private static async Awaitable RunSteps(IEnumerable<object> steps, string label, CancellationToken token)
		{
			using (IEnumerator<object> walk = steps.GetEnumerator())
			{
				while (true)
				{
					bool more;
					using (FrameSpans.Measure(label)) more = walk.MoveNext();
					await Awaitable.NextFrameAsync(token);
					if (!more) break;
				}
			}
		}

		protected override void OnUpdate()
		{
			currentGameTime = Time.realtimeSinceStartupAsDouble;
			if (_held || state != LiveControllerState.Playing || _logic == null)
			{
				return;
			}

			// The clock runs on its own, as a live's does before its music starts.
			double stepMs = Mathf.Min(Time.unscaledDeltaTime, 0.1f) * 1000d + _clockRemainderMs;
			long wholeMs = (long)stepMs;
			currentMusicTimeMs += wholeMs;
			_clockRemainderMs = stepMs - wholeMs;

			float viewChartTime = CurrentViewChartTime;
			_logic.OnUpdate(CurrentLogicChartTime, currentGameTime, viewChartTime);
			_logic.OnAutoInput();
			if (!_stageOnly && !_roundOver && _logic.IsNotesAllFinished)
			{
				_roundOver = true;
				_results = StartCoroutine(PlayResults());
			}

			_logic.OnView();
			LiveViewExt.OnUpdate(_views, CurrentViewTimeSeconds, viewChartTime);
		}

		private IEnumerator PlayResults()
		{
			_logic.ConnectorAudio.Silence();
			yield return new WaitForSecondsRealtime(AFTER_NOTES_SECONDS);
			foreach (LiveResultAnimationType result in _resultTypes)
			{
				LiveViewExt.Result(_views, (int)result);
				yield return new WaitForSecondsRealtime(RESULT_SECONDS);
			}

			_results = null;
			StartRound();
		}

		/// <summary>Stops what is sounding now: the hold loops and the pack clips.</summary>
		private void Silence()
		{
			_logic?.ConnectorAudio.Silence();
			LiveViewExt.Pause(_views);
			LiveViewExt.Resume(_views, CurrentViewTimeSeconds);
			MaterialAudio?.Stop();
		}

		// The page has no pause, retry or back key for the demo.
		protected override void OnPause()
		{
		}

		protected override void OnBackKey()
		{
		}

		protected override void OnExit()
		{
			if (_results != null)
			{
				StopCoroutine(_results);
				_results = null;
			}

			state = LiveControllerState.None;
			_logic?.ConnectorAudio.Reset();
			MaterialAudio?.Stop();
			if (_views != null)
			{
				LiveViewExt.OnUnload(_views);
			}

			if (BaseCamera != null)
			{
				BaseCamera.targetTexture = null;
			}

			bool wasCurrent = Current == this;
			if (wasCurrent)
			{
				Current = null;
			}

			LiveConfig.HasVisualLatency = false;
			LiveConfig.ViewLeadSeconds = 0f;
			LiveDemoController paused = _paused;
			_paused = null;
			if (paused != null && paused != this && paused._held)
			{
				// Before, only a failed start handed the demo back; one that finished and later went left
				// the paused demo frozen on its last frame. It takes the shared configuration back too.
				paused._held = false;
				if (wasCurrent || Current == null) paused.PlayOn();
			}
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
