using System.Collections.Generic;
using Sekai.Core.Live;
using UnityEngine;
using Sekai;

namespace Sekai.Live
{
	public class NotesViewManager
	{
		private static readonly int _defaultNoteDictCapacity;

		private static readonly int _noteShowRateId = Shader.PropertyToID("_NoteShowRate");

		private Dictionary<INote, BaseNoteView> _spawnNoteDict;

		private Transform _noteRoot;
		private LiveNoteSkin _skin;

		private Dictionary<NoteCategory, Dictionary<NoteType, NotePool>> _notePoolDict;

		private NoteLineView _noteLineView;

		private NoteLineView _guideLineView;

		private PairNoteLineView _pairNoteLineView;

		private bool _isEnablePairNotesLine;

		/// <summary>What <see cref="CreateNotePool"/> loads from the note bundle: the note prefabs and the line textures.</summary>
		private static readonly string[] _noteAssetNames =
		{
			"NormalNote", "NormalCrtNote", "LongNote", "LongCrtNote", "ConnectionNote", "ConnectionCrtNote",
			"FlickNote", "FlickCrtNote", "FrictionNote", "FrictionCrtNote", "FrictionLongNote", "FrictionLongCrtNote",
			"FrictionFlickNote", "FrictionFlickCrtNote", "longNoteLine.png", "traceLine_eff.png", "simultaneousLine.png"
		};

		/// <summary>
		/// Reads what <see cref="CreateNotePool"/> loads in the background ahead of it. Keep the returned list
		/// until the pools are built.
		/// </summary>
		internal static Awaitable<List<Object>> PreloadNoteAssetsAsync(string bundleName, System.Threading.CancellationToken token) =>
			AssetBundleUtility.PreloadFromResourcesAsync(bundleName, _noteAssetNames, token);

		public void Setup(Transform liveRoot)
		{
			_spawnNoteDict = new Dictionary<INote, BaseNoteView>(_defaultNoteDictCapacity);
			GameObject root = new GameObject("NoteRoot");
			_noteRoot = root.transform;
			_noteRoot.SetParent(liveRoot, false);
		}

		public void CreateNotePool(BaseLiveController baseController, Dictionary<(NoteCategory, NoteType), int> noteCountDictionary)
		{
			foreach (object _ in CreateNotePoolSteps(baseController, noteCountDictionary)) { }
		}

		/// <summary><see cref="CreateNotePool"/> a kind of note per step, then each line view in a step of its own.</summary>
		internal IEnumerable<object> CreateNotePoolSteps(BaseLiveController baseController, Dictionary<(NoteCategory, NoteType), int> noteCountDictionary)
		{
			if (baseController == null || _notePoolDict != null)
			{
				yield break;
			}

			_skin = (baseController.BootData as FreeLiveBootData)?.NoteSkin;
			float noteShowRate = 1f;
			if (baseController.Settings != null && !baseController.Settings.NoteShowRate.Equals(1f))
			{
				noteShowRate = LiveUtility.CalcNoteShowRate(baseController.Settings.NoteShowRate);
			}

			_isEnablePairNotesLine = baseController.Settings?.UseSimultaneousPushingLine ?? true;
			_notePoolDict = new Dictionary<NoteCategory, Dictionary<NoteType, NotePool>>(7);
			_notePoolDict[NoteCategory.Normal] = CreateTypedPools(noteCountDictionary, NoteCategory.Normal, "NormalNotePool", "NormalNote", "NormalCriticalNotePool", "NormalCrtNote", noteShowRate);
			yield return null;
			_notePoolDict[NoteCategory.Long] = CreateTypedPools(noteCountDictionary, NoteCategory.Long, "LongNotePool", "LongNote", "LongCriticalPool", "LongCrtNote", noteShowRate);
			yield return null;
			_notePoolDict[NoteCategory.Connection] = CreateTypedPools(noteCountDictionary, NoteCategory.Connection, "ConnectionNotePool", "ConnectionNote", "ConnectionCriticalPool", "ConnectionCrtNote", noteShowRate);
			yield return null;
			_notePoolDict[NoteCategory.Flick] = CreateTypedPools(noteCountDictionary, NoteCategory.Flick, "FlickNotePool", "FlickNote", "FlickCriticalPool", "FlickCrtNote", noteShowRate);
			yield return null;
			_notePoolDict[NoteCategory.Friction] = CreateTypedPools(noteCountDictionary, NoteCategory.Friction, "FrictionNotePool", "FrictionNote", "FrictionCriticalNotePool", "FrictionCrtNote", noteShowRate);
			yield return null;
			_notePoolDict[NoteCategory.FrictionLong] = CreateTypedPools(noteCountDictionary, NoteCategory.FrictionLong, "FrictionLongNotePool", "FrictionLongNote", "FrictionLongCriticalNotePool", "FrictionLongCrtNote", noteShowRate);
			yield return null;
			_notePoolDict[NoteCategory.FrictionFlick] = CreateTypedPools(noteCountDictionary, NoteCategory.FrictionFlick, "FrictionFlickNotePool", "FrictionFlickNote", "FrictionFlickCriticalNotePool", "FrictionFlickCrtNote", noteShowRate);
			yield return null;

			bool isCustomMusicScore = baseController.BootData?.IsCustomMusicScore ?? false;
			LiveBundleBuildData bundleBuildData = baseController.BootData?.BundleBuildData;
			_noteLineView = CreateLineView<NoteLineView>("NoteLineView");
			_noteLineView.Setup(bundleBuildData, "longNoteLine.png", LiveConfig.LongNoteAlpha, isCustomMusicScore,
				baseController.BaseCamera, skin: _skin);
			yield return null;
			_guideLineView = CreateLineView<NoteLineView>("GuideLineView");
			_guideLineView.Setup(bundleBuildData, "traceLine_eff.png", LiveConfig.GuideAlpha, isCustomMusicScore,
				baseController.BaseCamera, guide: true, skin: _skin);
			if (_isEnablePairNotesLine)
			{
				yield return null;
				_pairNoteLineView = CreateLineView<PairNoteLineView>("PairNoteLineView");
				_pairNoteLineView.Setup(baseController.BootData?.MusicData?.MusicScore,
					LiveConfig.GetNoteDisplayOffsetTime(baseController.BootData?.LiveSettingData?.NoteSpeed ?? 6f)
					* LiveConfig.PracticeScrollScale, _skin);
			}

			SetupNoteMask(noteShowRate);
		}

		private void SetupNoteMask(float NoteShowRate)
		{
			ApplyNoteMask(_noteLineView?.Material, NoteShowRate);
			ApplyNoteMask(_guideLineView?.Material, NoteShowRate);
			ApplyNoteMask(_pairNoteLineView?.Material, NoteShowRate);

			if (_notePoolDict == null)
			{
				return;
			}

			foreach (Dictionary<NoteType, NotePool> typedPools in _notePoolDict.Values)
			{
				if (typedPools == null)
				{
					continue;
				}

				foreach (NotePool pool in typedPools.Values)
				{
					pool?.SetupNoteMask(NoteShowRate);
				}
			}
		}

		private static void ApplyNoteMask(Material material, float NoteShowRate)
		{
			if (material != null)
			{
				material.SetFloat(_noteShowRateId, NoteShowRate);
			}
		}

		public void OnUpdate(float time)
		{
			try
			{
				_noteLineView?.PrepareMesh(time);
				_guideLineView?.PrepareMesh(time);
				if (_spawnNoteDict != null)
					foreach (BaseNoteView noteView in _spawnNoteDict.Values)
						noteView?.MoveWithSkin(time);
			}
			finally
			{
				_noteLineView?.CompleteMesh();
				_guideLineView?.CompleteMesh();
			}
			if (_isEnablePairNotesLine)
			{
				_pairNoteLineView?.Execute(time);
			}
		}

		internal void SchedulePracticeLines(MusicScore score, float lead) => _pairNoteLineView?.ScheduleLines(score, lead);

		public void Clear()
		{
			if (_spawnNoteDict != null)
			{
				foreach (BaseNoteView noteView in _spawnNoteDict.Values)
				{
					noteView?.Unspawn();
				}
				_spawnNoteDict.Clear();
			}
			_noteLineView?.Clear();
			_guideLineView?.Clear();
			_pairNoteLineView?.Clear();
		}

		public void SpawnNote(INote note)
		{
			if (note == null || _spawnNoteDict == null || _spawnNoteDict.ContainsKey(note))
			{
				return;
			}

			if (note is LongNote longNote)
			{
				if (longNote.NativeScroll != null)
				{
					if (longNote.NativeConnectorLayers(false) != 0) _noteLineView?.Add(longNote);
					if (longNote.NativeConnectorLayers(true) != 0) _guideLineView?.Add(longNote);
				}
				else if (longNote is GuideNote) _guideLineView?.Add(longNote);
				else _noteLineView?.Add(longNote);

				if (longNote is GuideNote || longNote.State == NoteState.Done && !longNote.KeepsBarVisual(MusicScore.CurrentFrameInfo.time + LiveConfig.ViewLeadSeconds)) return;
			}

			NotePool pool = FindPool(note.Category, note.Type);
			BaseNoteView noteView = pool?.Spawn(note);
			if (noteView != null)
			{
				_spawnNoteDict[note] = noteView;
			}

			if (_isEnablePairNotesLine)
			{
				_pairNoteLineView?.Add(note);
			}
		}

		public void UnspawnNote(INote note)
		{
			if (note == null)
			{
				return;
			}

			if (note is LongNote longNote)
			{
				if (longNote.NativeScroll != null)
				{
					if (longNote.NativeConnectorLayers(false) != 0) _noteLineView?.Remove(longNote);
					if (longNote.NativeConnectorLayers(true) != 0) _guideLineView?.Remove(longNote);
				}
				else if (longNote is GuideNote) _guideLineView?.Remove(longNote);
				else _noteLineView?.Remove(longNote);

				if (longNote.ConnectorHeadViewNote is NoteBase marker)
					UnspawnNote(marker);
				if (longNote is GuideNote) return;
				// Unspawn all child notes for decoration long notes
				if (longNote.IsDecoration && longNote.NoteList != null)
				{
					foreach (NoteBase child in longNote.NoteList)
					{
						if (child != null && child != longNote
							&& !((longNote.HasIndependentTail || longNote.HasManagedTail) && ReferenceEquals(child, longNote.TailNote))
							&& _spawnNoteDict != null && _spawnNoteDict.TryGetValue(child, out BaseNoteView childView))
						{
							childView?.Unspawn();
							_spawnNoteDict.Remove(child);
						}
					}
				}
			}

			if (_spawnNoteDict != null && _spawnNoteDict.TryGetValue(note, out BaseNoteView noteView))
			{
				noteView?.Unspawn();
				_spawnNoteDict.Remove(note);
			}
		}

		private NotePool CreateNotePool(int poolCount, string poolName, string noteResourceName, float noteShowRate)
		{
			GameObject poolObject = new GameObject(poolName);
			poolObject.transform.SetParent(_noteRoot, false);
			NotePool pool = poolObject.AddComponent<NotePool>();
			GameObject notePrefab = AssetBundleUtility.LoadAsset<GameObject>(LiveConfig.NoteBundleName, noteResourceName, false);
			pool.Setup(Mathf.Max(poolCount, 1), notePrefab, noteShowRate, _skin);
			return pool;
		}

		public NotesViewManager()
		{
		}

		static NotesViewManager()
		{
			_defaultNoteDictCapacity = 100;
		}

		private Dictionary<NoteType, NotePool> CreateTypedPools(
			Dictionary<(NoteCategory, NoteType), int> counts,
			NoteCategory category,
			string defaultPoolName,
			string defaultResourceName,
			string criticalPoolName,
			string criticalResourceName,
			float noteShowRate)
		{
			return new Dictionary<NoteType, NotePool>(2)
			{
				[NoteType.Default] = CreateNotePool(GetPoolCount(counts, category, NoteType.Default), defaultPoolName, defaultResourceName, noteShowRate),
				[NoteType.Critical] = CreateNotePool(GetPoolCount(counts, category, NoteType.Critical), criticalPoolName, criticalResourceName, noteShowRate)
			};
		}

		private static int GetPoolCount(Dictionary<(NoteCategory, NoteType), int> counts, NoteCategory category, NoteType type)
		{
			if (counts != null && counts.TryGetValue((category, type), out int count))
			{
				return Mathf.Max(count + 1, 1);
			}

			return 4;
		}

		private NotePool FindPool(NoteCategory category, NoteType type)
		{
			if (_notePoolDict == null)
			{
				return null;
			}

			if (!_notePoolDict.TryGetValue(category, out Dictionary<NoteType, NotePool> typedPools))
			{
				return null;
			}

			if (typedPools.TryGetValue(type, out NotePool pool))
			{
				return pool;
			}

			return null;
		}

		private T CreateLineView<T>(string viewName) where T : Component
		{
			GameObject viewObject = new GameObject(viewName, typeof(T));
			viewObject.transform.SetParent(_noteRoot, false);
			return viewObject.GetComponent<T>();
		}
	}
}
