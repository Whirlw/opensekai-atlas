using OpenSekai.Shared.Diagnostics;
using Sekai.Live;
using System.Collections.Generic;
using UnityEngine;

namespace Sekai
{
	public class LongTapEffectView : MonoBehaviour
	{
		public class EffectPair
		{
						private ParticleSystemController _aura;
			public ParticleSystemController Aura
			{
			    get => _aura;
			    set => _aura = value;
			}

						private ParticleSystemController _gen;
			public ParticleSystemController Gen
			{
			    get => _gen;
			    set => _gen = value;
			}

			internal bool SoundRequested;
			internal readonly bool UsesBuiltInBeam;
			private uint _playbackId;
			public uint PlaybackId
			{
			    get => _playbackId;
			    set => _playbackId = value;
			}

						private bool _isUsed;
			public bool IsUsed
			{
			    get => _isUsed;
			    set => _isUsed = value;
			}

			internal void StopSound()
			{
				SoundManager.Instance.StopSE(PlaybackId);
				PlaybackId = 0;
				SoundRequested = false;
			}

			public EffectPair(string bundleName, string genPath, string auraPath, Transform parent, LiveHitEffectSkin skin = null)
			{
				Gen = LoadTapEffect(bundleName, genPath, parent, skin);
				Aura = LoadTapEffect(bundleName, auraPath, parent, skin);
				if (Aura != null && Aura.Sequence == null)
				{
					UsesBuiltInBeam = skin?.HasTemplateTexture(auraPath) != true;
					// RenderPair stretches this sheet by the live lane count. Its base width is one effect lane.
					var sheet = Aura.GetComponentInChildren<ParticleSystem>(true);
					if (sheet != null)
					{
						var main = sheet.main;
						main.startSizeX = LiveUtility.EFFECT_LANE_WIDTH;
					}
				}
			}

			private ParticleSystemController LoadTapEffect(string bundleName, string name, Transform parent, LiveHitEffectSkin skin)
			{
				GameObject prefab = LiveHitEffectSkin.LoadPrefab(bundleName, name, skin);
				if (prefab == null)
				{
					return null;
				}

				return ParticleSystemController.Create(prefab, parent, skin, varyBurst: true);
			}
		}

		private EffectPair[] _tapKeeps;

		private EffectPair[] _criticalTapKeeps;

		private Dictionary<INote, EffectPair> _longNotes;

		private sealed class NativeHold
		{
			internal EffectPair Pair;
			internal bool Critical;
			internal float HeldSince = float.PositiveInfinity;
		}

		private readonly Dictionary<LongNote, NativeHold> _nativeHolds = new Dictionary<LongNote, NativeHold>();

		private bool _autoplay;
		private Vector3 _beamOrigin;

		internal void AlignBeamToLine(Camera front, Camera effect, Vector3 judgmentPoint)
		{
			// The note ribbon is orthographic. Preserve the beam's depth and width in the effect camera.
			Vector3 point = effect.WorldToViewportPoint(transform.position);
			point.y = front.WorldToViewportPoint(judgmentPoint).y;
			_beamOrigin = transform.InverseTransformPoint(effect.ViewportToWorldPoint(point));
		}

		public void Setup(LiveHitEffectSkin skin = null, bool autoplay = false)
		{
			foreach (var step in BuildEffects(skin, autoplay, LiveConfig.EffectBundleName)) { }
		}

		/// <summary>The prefabs <see cref="BuildEffects"/> loads.</summary>
		internal static IReadOnlyList<string> PrefabNames { get; } = new[]
		{
			LivePrefabDefine.FX_LONG_HOLD_GEN,
			LivePrefabDefine.FX_LONG_HOLD_AURA,
			LivePrefabDefine.FX_CRITICAL_LONG_HOLD_GEN,
			LivePrefabDefine.FX_CRITICAL_LONG_HOLD_AURA,
		};

		internal IEnumerable<object> BuildEffects(LiveHitEffectSkin skin, bool autoplay, string effectBundle)
		{
			_autoplay = autoplay;
			_tapKeeps = new EffectPair[10];
			_criticalTapKeeps = new EffectPair[10];
			for (int i = 0; i < _tapKeeps.Length; i++)
			{
				_tapKeeps[i] = new EffectPair(effectBundle, LivePrefabDefine.FX_LONG_HOLD_GEN, LivePrefabDefine.FX_LONG_HOLD_AURA, transform, skin);
				_criticalTapKeeps[i] = new EffectPair(effectBundle, LivePrefabDefine.FX_CRITICAL_LONG_HOLD_GEN, LivePrefabDefine.FX_CRITICAL_LONG_HOLD_AURA, transform, skin);
				yield return null;
			}

			using (FrameSpans.Measure("fx.warmup")) Warmup(_tapKeeps);
			yield return null;
			using (FrameSpans.Measure("fx.warmup")) Warmup(_criticalTapKeeps);
		}

		public void Add(INote note)
		{
			if (note is LongNote { NativeConnector: not null } native)
			{
				if (native.NativeConnector.HasActiveInterval && !_nativeHolds.ContainsKey(native))
					_nativeHolds.Add(native, new NativeHold());
				return;
			}

			if (note == null || note.IsSkip || _longNotes.ContainsKey(note))
			{
				return;
			}

			var pair = Reserve(note.Type == NoteType.Critical);
			if (pair != null) _longNotes.Add(note, pair);
		}

		private EffectPair Reserve(bool critical)
		{
			var pairs = critical ? _criticalTapKeeps : _tapKeeps;
			if (pairs == null) return null;
			for (int i = 0; i < pairs.Length; i++)
			{
				EffectPair pair = pairs[i];
				if (pair == null || pair.IsUsed)
				{
					continue;
				}

				pair.IsUsed = true;
				return pair;
			}
			return null;
		}

		public void Remove(INote note)
		{
			if (note is LongNote native && _nativeHolds.Remove(native, out var hold))
				ReleaseNativePair(hold);
			if (note == null || !_longNotes.TryGetValue(note, out EffectPair pair))
			{
				return;
			}

			_longNotes.Remove(note);
			pair.Gen?.ReleaseHold();
			pair.Aura?.ReleaseHold();
			pair.IsUsed = false;
			pair.StopSound();
		}

		public void Clear()
		{
			foreach (EffectPair pair in _longNotes.Values)
			{
				if (pair == null)
				{
					continue;
				}

				pair.Gen?.Stop();
				pair.Aura?.Stop();
				pair.IsUsed = false;
				pair.StopSound();
			}

			_longNotes.Clear();
			foreach (var hold in _nativeHolds.Values) ReleaseNativePair(hold);
			_nativeHolds.Clear();
		}

		internal void Silence()
		{
			foreach (var pair in _longNotes.Values)
			{
				pair.StopSound();
			}
		}

		// A new output device makes the note bus stop every voice, the hold loops too. A bar still held
		// asks for its loop again on the next frame instead of staying silent until it is let go (R-B-g6).
		private int _audioGeneration = NoteAudioBus.Generation;

		private void OnDisable() => Silence();

		internal void RequestLoopsAgain()
		{
			foreach (var pair in _longNotes.Values)
			{
				if (pair == null || !pair.SoundRequested) continue;
				pair.PlaybackId = 0;
				pair.SoundRequested = false;
			}
		}

		public void Excute(float time)
		{
			if (_audioGeneration != NoteAudioBus.Generation)
			{
				_audioGeneration = NoteAudioBus.Generation;
				if (_longNotes != null) RequestLoopsAgain();
			}
			foreach (var entry in _nativeHolds)
				UpdateNativeHold(entry.Key, entry.Value, time);
			foreach (var entry in _longNotes)
			{
				INote note = entry.Key;
				EffectPair pair = entry.Value;
				if (note == null || pair == null)
				{
					continue;
				}

				bool held = IsHeldForVisuals(note, time);
				if (held)
				{
					Vector2 lanes = note is LongNote bar ? bar.ViewLanes(time) : new Vector2(note.LaneStartF, note.LaneEndF);
					RenderPair(pair, lanes.x, lanes.y, note is NoteBase styled ? styled.NativeStyle : 0);

					// Bars here never carry a NativeConnector (those are _nativeHolds, voiced by
					// NextRushConnectorAudio), so autoplay voices them too (R-I9).
					if (note.State != NoteState.Done && !pair.SoundRequested)
					{
						pair.SoundRequested = true;
						string cue = HoldCueName(note);
						if (cue != null) pair.PlaybackId = SoundManager.Instance.PlayHoldLoop(cue);
						if (OpenSekai.Shared.Diagnostics.LiveTrace.IsOn(OpenSekai.Shared.Diagnostics.LiveTraceCategory.Hold))
							OpenSekai.Shared.Diagnostics.LiveTrace.Write(OpenSekai.Shared.Diagnostics.LiveTraceCategory.Hold,
								"holdLoop cat=" + note.Category + " type=" + note.Type + " cue=" + (cue ?? "-") + " id=" + note.Id
								+ " sound=" + (cue == null ? "none" : "start"));
					}
				}
				else if (note.ShowsAsReleased || (_autoplay || LiveConfig.HasVisualLatency && note is LongNote ended && time >= ended.VisualTailTime) && (pair.Gen?.IsPlaying == true || pair.Aura?.IsPlaying == true))
				{
					pair.Gen?.ReleaseHold();
					pair.Aura?.ReleaseHold();
				}

				if (StopsHoldSound(note, held, pair.SoundRequested, _autoplay))
				{
					pair.StopSound();
				}
			}
		}

		/// <summary>
		/// The sound only stops once the bar is really let go: the grey window is grace, and a finger
		/// coming back inside it should not restart the hold from silence. Release alone is not let go
		/// either: past its head window a bar taken late stays Release with the finger on it, and stopping
		/// on the state restarted its loop on every frame (device trace 2026-12-04). Autoplay never lets
		/// go: its bar ends when its picture leaves the hold.
		/// </summary>
		internal static bool StopsHoldSound(INote note, bool held, bool soundRequested, bool autoplay) =>
			note.State == NoteState.Release && !held
			|| LiveConfig.HasVisualLatency && note.State == NoteState.Done && soundRequested
			|| autoplay && !held && soundRequested;

		internal bool IsHeldForVisuals(INote note, float time)
		{
			if (LiveConfig.HasVisualLatency && note is LongNote held && held.TailNote != null)
			{
				if (time >= held.VisualTailTime) return false;
				if (time < held.VisualTargetTime && held.Category is NoteCategory.Friction or NoteCategory.FrictionLong) return false;
				if (_autoplay) return time >= held.VisualTargetTime && (held.NativeConnector != null || !held.IsDecorativeBar);
				if (held.State == NoteState.Done) return time >= held.VisualTargetTime && held.WasHoldingWhenTerminated;
			}
			if (!_autoplay) return LiveUtility.IsBeingHeldForEffect(note, time);
			// Native guide carriers can contain playable segments. Their segment decides visibility.
			return note is LongNote bar && bar.State != NoteState.Done
				&& (bar.NativeConnector != null || !bar.IsDecorativeBar)
				&& time >= bar.MusicScoreInfo.time && bar.TailNote is NoteBase tail && time < tail.MusicScoreInfo.time;
		}

		private void UpdateNativeHold(LongNote note, NativeHold hold, float time)
		{
			if (note.State == NoteState.Done && !note.KeepsBarVisual(time)
				|| !note.TryConnectorPresentation(time, out var segment, out float left, out float right)
				|| segment.IsDamage || !segment.HasActiveInterval
				|| !segment.IsFake && !IsHeldForVisuals(note, time))
			{
				ReleaseNativePair(hold);
				hold.HeldSince = float.PositiveInfinity;
				return;
			}

			if (segment.IsFake && time < note.MusicScoreInfo.time) return;
			if (float.IsPositiveInfinity(hold.HeldSince))
				hold.HeldSince = Mathf.Max(time, note.MusicScoreInfo.time);
			if (segment.IsFake && time < hold.HeldSince + 0.05f) return;
			if (hold.Pair == null || hold.Critical != segment.IsCritical)
			{
				ReleaseNativePair(hold);
				hold.Critical = segment.IsCritical;
				hold.Pair = Reserve(hold.Critical);
			}
			if (hold.Pair == null) return;
			int style = segment.HeadStyle(0);
			RenderPair(hold.Pair, left, right, style);
		}

		/// <summary>A dynamic stage's hold (OpenSekai.NextSekai) takes a pair of hold effects; null when none is free.</summary>
		internal EffectPair ReserveDynamicHold(bool critical) => Reserve(critical);

		/// <summary>
		/// Draws a dynamic stage's held hold over lanes <paramref name="left"/> to <paramref name="right"/>, carried by
		/// <paramref name="map"/> to where the stage put it. The engine plays its own hold sound.
		/// </summary>
		internal void RenderDynamicHold(EffectPair pair, float left, float right, int style, in HitFxScreenMap map)
		{
			pair.Gen?.SetScreenMap(map);
			pair.Aura?.SetScreenMap(map);
			RenderPair(pair, left, right, style);
		}

		/// <summary>A dynamic stage's hold is let go: its effects fade out and the pair is free again.</summary>
		internal static void ReleaseDynamicHold(EffectPair pair)
		{
			if (pair == null) return;
			pair.Gen?.ReleaseHold();
			pair.Aura?.ReleaseHold();
			pair.IsUsed = false;
		}

		private static void ReleaseNativePair(NativeHold hold)
		{
			if (hold.Pair == null) return;
			hold.Pair.Gen?.ReleaseHold();
			hold.Pair.Aura?.ReleaseHold();
			hold.Pair.IsUsed = false;
			hold.Pair = null;
		}

		private void RenderPair(EffectPair pair, float left, float right, int style)
		{
			float x = LiveUtility.CalcLaneTransformX((left + right) * 0.5f);
			if (pair.Gen != null)
			{
				pair.Gen.Place(new Vector3(x, 0f, 0f));
				if (pair.Gen.IsPlaying) pair.Gen.SetStyle(style);
				else pair.Gen.Play(style);
			}
			if (pair.Aura != null)
			{
				Vector3 origin = pair.UsesBuiltInBeam ? _beamOrigin : Vector3.zero;
				pair.Aura.Place(origin + Vector3.right * x);
				pair.Aura.transform.localScale = new Vector3(right - left + 1f, 1f, 1f);
				if (pair.Aura.IsPlaying) pair.Aura.SetStyle(style);
				else pair.Aura.Play(style);
			}
		}

		public LongTapEffectView()
		{
			_longNotes = new Dictionary<INote, EffectPair>();
		}

		/// <summary>
		/// The loop a held bar plays. Like the original game, every bar plays the hold loop whatever its
		/// start: a bar that starts with a friction note (its head still sounds the trace hit) and a bar
		/// whose start is hidden play it too. Only a note that is not a bar keeps its own cue.
		/// </summary>
		internal static string HoldCueName(INote note)
		{
			if (note is LongNote || note.Category is NoteCategory.Long or NoteCategory.FrictionLong or NoteCategory.FrictionHideLong)
				return note.Type == NoteType.Critical ? LiveSoundDefine.SE_LIVE_LONG_CRITICAL : LiveSoundDefine.SE_LIVE_LONG;

			switch (note.Category)
			{
				case NoteCategory.Friction:
					return note.Type == NoteType.Critical ? LiveSoundDefine.SE_LIVE_FRICTION_CRITICAL : LiveSoundDefine.SE_LIVE_TRACE;
				case NoteCategory.FrictionHide:
					return null;
				default:
					return note.Type == NoteType.Critical ? LiveSoundDefine.SE_LIVE_LONG_CRITICAL : LiveSoundDefine.SE_LIVE_LONG;
			}
		}

		private static void Warmup(EffectPair[] pairs)
		{
			if (pairs == null || pairs.Length == 0 || pairs[0] == null)
			{
				return;
			}

			pairs[0].Aura?.Play();
			pairs[0].Gen?.Play();
			pairs[0].Aura?.Stop();
			pairs[0].Gen?.Stop();
		}
	}
}
