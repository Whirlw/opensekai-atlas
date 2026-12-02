using Sekai.Live;
using System.Collections.Generic;
using Sekai;

namespace Sekai.Core.Live
{
	public static class LiveViewExt
	{
		public static void Setup(LiveViewBase[] views, BaseLiveController controller)
		{
			ForEach(views, view => view.Setup(controller));
		}

		public static void OnLoad(LiveViewBase[] views)
		{
			ForEach(views, view => view.OnLoad());
		}

		public static void OnUnload(LiveViewBase[] views)
		{
			ForEach(views, view => view.OnUnload());
		}

		public static void MusicStart(LiveViewBase[] views, float musicTime)
		{
			ForEach(views, view => view.MusicStart(musicTime));
		}

		public static void RhythmGameStart(LiveViewBase[] views)
		{
			ForEach(views, view => view.RhythmGameStart());
		}

		public static bool IsIntroFinished(LiveViewBase[] views)
		{
			if (views == null)
			{
				return true;
			}

			foreach (LiveViewBase view in views)
			{
				if (view != null && !view.IsIntroFinished)
				{
					return false;
				}
			}

			return true;
		}

		public static float IntroDurationSeconds(LiveViewBase[] views)
		{
			float longest = 0f;
			if (views != null)
			{
				foreach (LiveViewBase view in views)
				{
					if (view != null && view.IntroDurationSeconds > longest)
					{
						longest = view.IntroDurationSeconds;
					}
				}
			}

			return longest;
		}

		public static void MusicPlaybackStart(LiveViewBase[] views, float musicTime)
		{
			ForEach(views, view => view.MusicPlaybackStart(musicTime));
		}

		public static void MusicSeek(LiveViewBase[] views, float musicTime)
		{
			ForEach(views, view => view.MusicSeek(musicTime));
		}

		public static void ShowSkip(LiveViewBase[] views, System.Action onSkip)
		{
			ForEach(views, view => view.ShowSkip(onSkip));
		}

		public static void HideSkip(LiveViewBase[] views)
		{
			ForEach(views, view => view.HideSkip());
		}

		public static void OnUpdate(LiveViewBase[] views, float musicTime)
		{
			// Per frame or per judgment: a plain loop, no closure (R-B-g1).
			if (views == null) return;
			foreach (LiveViewBase view in views)
				if (view != null) view.OnUpdate(musicTime);
		}

		internal static void OnUpdate(LiveViewBase[] views, float musicTime, float chartTime)
		{
			// Per frame or per judgment: a plain loop, no closure (R-B-g1).
			if (views == null) return;
			foreach (LiveViewBase view in views)
				if (view != null) view.OnUpdateFrame(musicTime, chartTime);
		}

		public static void CreateNotePool(LiveViewBase[] views, Dictionary<(NoteCategory, NoteType), int> notePoolCount)
		{
			ForEach(views, view => view.CreateNotePool(notePoolCount));
		}

		/// <summary>Each view's <see cref="LiveViewBase.SetupSteps"/> in turn, a piece per step.</summary>
		public static IEnumerable<object> SetupSteps(LiveViewBase[] views, BaseLiveController controller)
		{
			if (views == null) yield break;
			foreach (LiveViewBase view in views)
			{
				if (view == null) continue;
				foreach (object step in view.SetupSteps(controller)) yield return step;
			}
		}

		/// <summary>Each view's <see cref="LiveViewBase.CreateNotePoolSteps"/> in turn, a piece per step.</summary>
		public static IEnumerable<object> CreateNotePoolSteps(LiveViewBase[] views, Dictionary<(NoteCategory, NoteType), int> notePoolCount)
		{
			if (views == null) yield break;
			foreach (LiveViewBase view in views)
			{
				if (view == null) continue;
				foreach (object step in view.CreateNotePoolSteps(notePoolCount)) yield return step;
			}
		}

		public static void SpawnNote(LiveViewBase[] views, NoteBase note)
		{
			// Per frame or per judgment: a plain loop, no closure (R-B-g1).
			if (views == null) return;
			foreach (LiveViewBase view in views)
				if (view != null) view.SpawnNote(note);
		}

		public static void UnspawnNote(LiveViewBase[] views, NoteBase note)
		{
			// Per frame or per judgment: a plain loop, no closure (R-B-g1).
			if (views == null) return;
			foreach (LiveViewBase view in views)
				if (view != null) view.UnspawnNote(note);
		}

		public static void JudgmentNote(LiveViewBase[] views, NoteBase note)
		{
			// Per frame or per judgment: a plain loop, no closure (R-B-g1).
			if (views == null) return;
			foreach (LiveViewBase view in views)
				if (view != null) view.JudgmentNote(note);
		}

		public static void JudgmentText(LiveViewBase[] views, NoteBase note)
		{
			// Per frame or per judgment: a plain loop, no closure (R-B-g1).
			if (views == null) return;
			foreach (LiveViewBase view in views)
				if (view != null) view.JudgmentText(note);
		}

		public static void InputLane(LiveViewBase[] views, int lane)
		{
			// Per frame or per judgment: a plain loop, no closure (R-B-g1).
			if (views == null) return;
			foreach (LiveViewBase view in views)
				if (view != null) view.InputLane(lane);
		}

		public static void Unpicked(LiveViewBase[] views, int lane, ref LiveTouch touch)
		{
			if (views == null)
			{
				return;
			}

			foreach (LiveViewBase view in views)
			{
				if (view != null)
				{
					view.Unpicked(lane, ref touch);
				}
			}
		}

		public static void UpdateCombo(LiveViewBase[] views, LiveScore score)
		{
			// Per frame or per judgment: a plain loop, no closure (R-B-g1).
			if (views == null) return;
			foreach (LiveViewBase view in views)
				if (view != null) view.UpdateCombo(score);
		}

		public static void SetupScore(LiveViewBase[] views, LiveScore score)
		{
			ForEach(views, view => view.SetupScore(score));
		}

		public static void UpdateScore(LiveViewBase[] views, LiveScore score)
		{
			UpdateScore(views, ref score, 0);
		}

		public static void UpdateScore(LiveViewBase[] views, ref LiveScore score, int addScore)
		{
			if (views == null)
			{
				return;
			}

			foreach (LiveViewBase view in views)
			{
				if (view != null)
				{
					view.UpdateScore(ref score, addScore);
				}
			}
		}

		public static void UpdateLife(LiveViewBase[] views, LiveScore score)
		{
			// Per frame or per judgment: a plain loop, no closure (R-B-g1).
			if (views == null) return;
			foreach (LiveViewBase view in views)
				if (view != null) view.UpdateLife(score);
		}

		public static void Result(LiveViewBase[] views, int result)
		{
			ForEach(views, view => view.Result(result));
		}

		public static void Pause(LiveViewBase[] views)
		{
			ForEach(views, view => view.Pause());
		}

		public static void Countdown(LiveViewBase[] views)
		{
			ForEach(views, view => view.Countdown());
		}

		public static void Resume(LiveViewBase[] views)
		{
			ForEach(views, view => view.Resume());
		}

		public static void Resume(LiveViewBase[] views, float musicTime)
		{
			ForEach(views, view => view.Resume(musicTime));
		}

		public static void Retry(LiveViewBase[] views)
		{
			ForEach(views, view => view.Retry());
		}

		public static void Finish(LiveViewBase[] views)
		{
			ForEach(views, view => view.Finish());
		}

		public static void Finish(LiveViewBase[] views, float duration)
		{
			ForEach(views, view => view.Finish(duration));
		}

		public static void Finish3D(LiveViewBase[] views)
		{
			ForEach(views, view => view.Finish3D());
		}

		private static void ForEach(LiveViewBase[] views, System.Action<LiveViewBase> action)
		{
			if (views == null || action == null)
			{
				return;
			}

			foreach (LiveViewBase view in views)
			{
				if (view != null)
				{
					action(view);
				}
			}
		}
	}
}
