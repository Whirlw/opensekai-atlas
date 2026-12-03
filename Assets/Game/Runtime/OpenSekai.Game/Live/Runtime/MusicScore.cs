using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Sekai.Live
{
	public class MusicScore
	{
		public static MusicScoreInfo CurrentFrameInfo = new MusicScoreInfo { speedRatio = 1f };

		public int? InitialLife { get; }
		internal NoteBase[][] ScoringHoldChains { get; }
		internal bool UseExtendedLanes { get; }
		internal NextRushConnectorSound[] ConnectorSounds { get; } = Array.Empty<NextRushConnectorSound>();
		internal (NoteBase left, NoteBase right)[] HiddenSimLines { get; }
		internal float FirstHiddenLineTime { get; } = float.PositiveInfinity;
		internal float LastHiddenLineTime { get; } = float.NegativeInfinity;
		public bool HasVisualNotes => HiddenSimLines?.Length > 0
			|| (NoteArray != null && Array.Exists(NoteArray, note => note?.IsVisible == true));

		public MusicScoreInfo[] musicScoreInfoArray
		{
			[CompilerGenerated]
			get;
			[CompilerGenerated]
			private set;
		}

		public EventBase[] EventArray
		{
			[CompilerGenerated]
			get;
			[CompilerGenerated]
			private set;
		}

		public float? FilterBeforeTimeSec
		{
			[CompilerGenerated]
			get;
			[CompilerGenerated]
			set;
		}

		public NoteBase[] NoteArray
		{
			[CompilerGenerated]
			get;
			[CompilerGenerated]
			private set;
		}

		public MusicScore()
		{
		}

		public MusicScore(MusicScoreInfo[] musicScoreInfoArray, EventBase[] eventArray, NoteBase[] noteArray,
			int? initialLife = null, bool useExtendedLanes = false, NextRushConnectorSound[] connectorSounds = null,
			(NoteBase left, NoteBase right)[] hiddenSimLines = null, NoteBase[][] scoringHoldChains = null)
			: this()
		{
			this.musicScoreInfoArray = musicScoreInfoArray;
			EventArray = eventArray;
			NoteArray = noteArray;
			InitialLife = initialLife;
			ScoringHoldChains = scoringHoldChains;
			UseExtendedLanes = useExtendedLanes;
			ConnectorSounds = connectorSounds ?? Array.Empty<NextRushConnectorSound>();
			HiddenSimLines = hiddenSimLines;
			if (hiddenSimLines != null)
			{
				foreach (var (left, right) in hiddenSimLines)
				{
					float a = left.MusicScoreInfo.time, b = right.MusicScoreInfo.time;
					FirstHiddenLineTime = Math.Min(FirstHiddenLineTime, Math.Min(a, b));
					LastHiddenLineTime = Math.Max(LastHiddenLineTime, Math.Max(a, b));
				}
			}
		}

		public void SetMusicScoreInfo(MusicScoreInfo[] musicScoreInfo)
		{
			musicScoreInfoArray = musicScoreInfo;
		}

		public void AddEventArray(EventBase[] eventArray)
		{
			EventArray = eventArray;
		}

		public void AddNoteArray(NoteBase[] noteArray)
		{
			NoteArray = noteArray;
		}

		public void Update(float time)
		{
			GetMusicScoreInfoFromTime(time, out CurrentFrameInfo);
		}

		public float GetTimeFromBar(int bar, float barProgress)
		{
			if (musicScoreInfoArray == null || musicScoreInfoArray.Length == 0)
			{
				return 0f;
			}

			int index = FindScoreInfoIndexForBar(bar, barProgress, musicScoreInfoArray);
			MusicScoreInfo info = musicScoreInfoArray[index];
			float barDuration = GetBarDuration(info);
			return info.time + barDuration * (bar - info.bar) + barDuration * (barProgress - info.barProgress);
		}

		public static MusicScoreInfo GenerateNoteMusicScoreInfo(int bar, float barProgress, MusicScoreInfo[] musicScoreInfos)
		{
			if (musicScoreInfos == null || musicScoreInfos.Length == 0)
			{
				return new MusicScoreInfo(bar, barProgress, 0f, 120f, 4f, 1f, 1f);
			}

			int index = FindScoreInfoIndexForBar(bar, barProgress, musicScoreInfos);
			MusicScoreInfo info = musicScoreInfos[index];
			float barDuration = GetBarDuration(info);
			float time = info.time + barDuration * (bar - info.bar) + barDuration * (barProgress - info.barProgress);
			return new MusicScoreInfo(bar, barProgress, time, info.bpm, info.timeSignature, info.speedRatio, info.seVolume);
		}

		public void GetMusicScoreInfoFromTime(float time, out MusicScoreInfo scoreInfo)
		{
			if (musicScoreInfoArray == null || musicScoreInfoArray.Length == 0)
			{
				scoreInfo = new MusicScoreInfo(0, 0f, time, 120f, 4f, 1f, 1f);
				return;
			}

			int index = FindScoreInfoIndexForTime(time);
			GenerateScoreInfo(out scoreInfo, ref index, ref time);
		}

		private void GenerateScoreInfo(out MusicScoreInfo scoreInfo, ref int index, ref float time)
		{
			MusicScoreInfo info = musicScoreInfoArray[index];
			float barDuration = GetBarDuration(info);
			float progress = barDuration <= 0f ? 0f : info.barProgress + (time - info.time) / barDuration;
			int barOffset = (int)Math.Floor(progress);

			scoreInfo = new MusicScoreInfo(
				info.bar + barOffset,
				progress - barOffset,
				time,
				info.bpm,
				info.timeSignature,
				info.speedRatio,
				info.seVolume);
		}

		public void ResetNote()
		{
			if (NoteArray == null)
			{
				return;
			}

			foreach (NoteBase note in NoteArray)
			{
				if (note == null)
				{
					continue;
				}

				note.ResetNote();
				if (note.NoteList == null)
				{
					continue;
				}

				foreach (NoteBase child in note.NoteList)
				{
					child?.ResetNote();
				}
			}
		}

		public void InjectSkillFeverForCreatorScore(int musicId)
		{
			// TODO: support creator-score skill/fever injection.
			ResetEvent();
		}

		public void ResetEvent()
		{
			if (EventArray == null)
			{
				return;
			}

			foreach (EventBase eventBase in EventArray)
			{
				eventBase?.ResetEvent();
			}
		}

		private static int FindScoreInfoIndexForBar(int bar, float barProgress, MusicScoreInfo[] infos)
		{
			for (int i = 0; i < infos.Length; i++)
			{
				if (i + 1 == infos.Length || IsGreaterOrEqual(bar, barProgress, infos[i + 1]))
				{
					return i;
				}
			}

			return 0;
		}

		private int FindScoreInfoIndexForTime(float time)
		{
			for (int i = musicScoreInfoArray.Length - 1; i >= 0; i--)
			{
				if (musicScoreInfoArray[i].time <= time)
				{
					return i;
				}
			}

			return 0;
		}

		private static bool IsGreaterOrEqual(int bar, float barProgress, MusicScoreInfo info)
		{
			return info.bar > bar || (info.bar == bar && info.barProgress >= barProgress);
		}

		private static float GetBarDuration(MusicScoreInfo info)
		{
			if (info.bpm == 0f)
			{
				return 0f;
			}

			return info.timeSignature * 60f / info.bpm;
		}
	}
}
