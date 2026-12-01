using System.Collections.Generic;
using OpenSekai.Shared.Live;
using Sekai.Live;

namespace Sekai.Core.Live
{
	/// <summary>
	/// The views the live loop keeps an eye on after they are spawned: the key a bar ends with, and
	/// the keys that have been judged or that nobody judged and now slide away.
	///
	/// It owns only view bookkeeping. Whether a touch judged a note, and what the result was, is
	/// decided elsewhere; this class reads the verdict and decides when the key leaves the screen.
	/// </summary>
	internal sealed class LivePresentationBridge
	{
		private readonly HashSet<NoteBase> _tailKeys = new HashSet<NoteBase>();

		private readonly List<NoteBase> _retiring = new List<NoteBase>();

		private enum ViewEvent { NativeTraceSound, Judgment, Text, Unspawn, Combo, Score, Life }
		private struct Pending
		{
			internal double Time;
			internal ViewEvent Kind;
			internal NoteBase Note;
			internal LiveScore Score;
			internal int AddScore;
			internal string Cue;
		}

		private readonly List<Pending> _pending = new();
		internal bool HasPendingVisuals => _pending.Count != 0;
		internal double ViewTime { get; private set; }
		private double _logicTime;
		private double _lastHudTime = double.NegativeInfinity;

		internal void BeginFrame(double logicTime, double viewTime, LiveViewBase[] views)
		{
			_logicTime = logicTime;
			ViewTime = viewTime;
			// Deliver older snapshots before an already-due verdict from the new input frame.
			PresentDue(views);
		}

		internal void AdvanceAfterStop(double elapsedChartSeconds, LiveViewBase[] views)
		{
			ViewTime += elapsedChartSeconds;
			PresentDue(views);
		}

		private double FeedbackTime(NoteBase note)
		{
			if (!LiveConfig.HasVisualLatency) return ViewTime;
			// Early traces already wait for their authored visual endpoint. Applying the
			// clock difference again would delay their feedback twice.
			if (note.HasTimedTraceFeedback) return note.VisualTargetTime;
			// A hitch may deliver a buffered press or several autoplay verdicts in one frame.
			// Only wait for the part of their display delay the view has yet to cover.
			if (note.Result == NoteResult.Auto) return System.Math.Min(_logicTime, note.MusicScoreInfo.time);
			if (note.Result != NoteResult.Miss && note.TimingSample.HasValue)
				return System.Math.Min(_logicTime, note.TimingSample.Value);
			return _logicTime;
		}

		private void Queue(Pending item)
		{
			int index = _pending.Count;
			while (index > 0 && _pending[index - 1].Time > item.Time) index--;
			_pending.Insert(index, item);
		}

		internal void PresentDue(LiveViewBase[] views)
		{
			int count = 0;
			while (count < _pending.Count && _pending[count].Time <= ViewTime)
			{
				Dispatch(views, _pending[count++]);
			}
			if (count > 0) _pending.RemoveRange(0, count);
		}

		private static void Dispatch(LiveViewBase[] views, Pending item)
		{
			switch (item.Kind)
			{
				case ViewEvent.NativeTraceSound:
					if (views != null)
						foreach (var view in views) view?.NativeHitSound(item.Note, item.Cue);
					break;
				case ViewEvent.Judgment:
					if (views != null)
						foreach (var view in views) view?.JudgmentVisualFeedback(item.Note);
					break;
				case ViewEvent.Text: LiveViewExt.JudgmentText(views, item.Note); break;
				case ViewEvent.Unspawn: LiveViewExt.UnspawnNote(views, item.Note); break;
				case ViewEvent.Combo: LiveViewExt.UpdateCombo(views, item.Score); break;
				case ViewEvent.Score: LiveViewExt.UpdateScore(views, ref item.Score, item.AddScore); break;
				case ViewEvent.Life: LiveViewExt.UpdateLife(views, item.Score); break;
			}
		}

		/// <summary>Forgets every tracked key; the views themselves are reset by a new score.</summary>
		public void Reset()
		{
			_pending.Clear();
			_lastHudTime = double.NegativeInfinity;
			_tailKeys.Clear();
			_retiring.Clear();
		}

		/// <summary>
		/// Spawns the view for a note that just came due. A bar's ending key is additionally tracked
		/// so it can be asked to leave once it is judged or has slid past the line.
		/// </summary>
		public void Spawn(LiveViewBase[] views, NoteBase note, float now)
		{
			if (note == null)
			{
				return;
			}

			if (note.ParentRole == NoteParentRole.Tail && !LongNote.IsIndependentTail(note))
			{
				LongNote bar = note.ParentNote as LongNote;
				// Every key a bar ends with is tracked, whatever phase it was in when its view was built.
				// Tracking only the ones that happened to be "Following" at spawn left the others with no
				// owner: a settled note never removes its own view (a tail's Done skips RemoveView, because
				// the bar used to own that key), so the sprite stayed on the judgement line for good - the
				// "friction tail sticks to the line after it is caught" report.
				if (bar != null && !bar.HasManagedTail && bar.ViewNoteList.Contains(note))
				{
					_tailKeys.Add(note);
				}
			}

			LiveViewExt.SpawnNote(views, note);
		}

		public void Unspawn(LiveViewBase[] views, NoteBase note)
		{
			if (note == null)
			{
				return;
			}

			double time = note is LongNote bar && bar.KeepsBarVisual(ViewTime)
				? bar.VisualTailTime : note.JudgmentViewTime;
			if (ViewTime < time)
				Queue(new Pending { Time = time, Note = note, Kind = ViewEvent.Unspawn });
			else LiveViewExt.UnspawnNote(views, note);
		}

		/// <summary>Hands the views the pool sizes the score needs before the first note spawns.</summary>
		public void CreatePool(LiveViewBase[] views, Dictionary<(NoteCategory, NoteType), int> notePoolCount)
		{
			LiveViewExt.CreateNotePool(views, notePoolCount);
		}

		public IEnumerable<object> CreatePoolSteps(LiveViewBase[] views, Dictionary<(NoteCategory, NoteType), int> notePoolCount) =>
			LiveViewExt.CreateNotePoolSteps(views, notePoolCount);

		/// <summary>The bar of the score bar and rank plate start empty.</summary>
		public void SetupScore(LiveViewBase[] views, LiveScore score)
		{
			LiveViewExt.SetupScore(views, score);
		}

		internal void NativeTraceSound(LiveViewBase[] views, NoteBase note, string cue)
		{
			if (views == null) return;
			var item = new Pending { Time = note.VisualTargetTime, Kind = ViewEvent.NativeTraceSound, Note = note, Cue = cue };
			if (ViewTime < item.Time)
			{
				if (note is LongNote bar) item.Note = bar.CaptureHeadFeedback();
				Queue(item);
			}
			else Dispatch(views, item);
		}

		/// <summary>A note was graded; its view plays the judgement effect.</summary>
		public void Judged(LiveViewBase[] views, NoteBase note)
		{
			if (note == null)
			{
				return;
			}

			double time = FeedbackTime(note);
			if (ViewTime < time)
			{
				note.JudgmentViewTime = time;
				if (views != null)
					foreach (var view in views) view?.JudgmentInputFeedback(note);
				Queue(new Pending { Time = time, Note = note is LongNote bar ? bar.CaptureHeadFeedback() : note,
					Kind = ViewEvent.Judgment });
			}
			else LiveViewExt.JudgmentNote(views, note);
		}

		/// <summary>A silent marker was graded; only the judgement text updates.</summary>
		public void JudgmentText(LiveViewBase[] views, NoteBase note)
		{
			if (note == null)
			{
				return;
			}

			double time = FeedbackTime(note);
			if (ViewTime < time)
				Queue(new Pending { Time = time, Note = note, Kind = ViewEvent.Text });
			else LiveViewExt.JudgmentText(views, note);
		}

		/// <summary>A finger touched the lane without picking any note up.</summary>
		public void Unpicked(LiveViewBase[] views, int lane, ref LiveTouch touch)
		{
			LiveViewExt.Unpicked(views, lane, ref touch);
		}

		public void UpdateCombo(LiveViewBase[] views, NoteBase note, LiveScore score) =>
			PresentHud(views, note, ViewEvent.Combo, score);

		/// <summary>The score went up by <paramref name="addScore"/>; the counter animates the delta.</summary>
		public void UpdateScore(LiveViewBase[] views, LiveScore score, int addScore, NoteBase note = null) =>
			PresentHud(views, note, ViewEvent.Score, score, addScore);

		/// <summary>Life moved; the gauge animates to the new value.</summary>
		public void UpdateLife(LiveViewBase[] views, NoteBase note, LiveScore score) =>
			PresentHud(views, note, ViewEvent.Life, score);

		private void PresentHud(LiveViewBase[] views, NoteBase note, ViewEvent kind, LiveScore score, int addScore = 0)
		{
			// Cumulative counters must not go backwards if a trace and a regular key present out of order.
			// The subtractive score arrives at end of frame without a note. It belongs
			// to the latest combo snapshot, including a late trace already at the line.
			if (note != null) _lastHudTime = System.Math.Max(_lastHudTime, FeedbackTime(note));
			var item = new Pending { Time = _lastHudTime, Kind = kind, Score = score, AddScore = addScore };
			if (ViewTime < item.Time) Queue(item);
			else Dispatch(views, item);
		}

		/// <summary>
		/// A bar's ending key leaves when the bar is done, or when the key's own time arrives - whichever
		/// comes first. Those are the only two conditions: a key that has a verdict always belongs to a bar
		/// that is already done, so asking about the verdict as well said nothing new. A key nobody judged
		/// is not slid out below the line any more, which is what kept it on screen after its bar was gone.
		/// </summary>
		public void TickTailKeys(float now)
		{
			List<NoteBase> leaving = null;
			foreach (NoteBase tail in _tailKeys)
			{
				LongNote bar = tail.ParentNote as LongNote;
				double target = LiveConfig.HasVisualLatency ? tail.VisualTargetTime : tail.MusicScoreInfo.time;
				if (bar == null || bar.State == NoteState.Done && !bar.KeepsBarVisual(now) || now >= target)
				{
					(leaving ??= new List<NoteBase>()).Add(tail);
					continue;
				}

				TailKeyPhase phase = bar.GetTailKeyPhase(now);
				if (phase == TailKeyPhase.Retired && !_retiring.Contains(tail))
				{
					_retiring.Add(tail);
				}
			}

			if (leaving == null)
			{
				return;
			}

			for (int index = 0; index < leaving.Count; index++)
			{
				NoteBase tail = leaving[index];
				tail.RemoveView();
				_tailKeys.Remove(tail);
				_retiring.Remove(tail);
			}
		}

		/// <summary>
		/// SlidingOut and Retired keys keep moving past the line until Progress reaches 1.35.
		/// </summary>
		public void TickRetiring(MusicScoreInfo currentFrameInfo)
		{
			for (int index = _retiring.Count - 1; index >= 0; index--)
			{
				NoteBase retiring = _retiring[index];
				if (retiring == null)
				{
					_retiring.RemoveAt(index);
					continue;
				}

				retiring.TickRetire(currentFrameInfo.time);
				if (retiring.Progress >= 1.35f)
				{
					retiring.RemoveView();
					_tailKeys.Remove(retiring);
					_retiring.RemoveAt(index);
				}
			}
		}
	}
}
