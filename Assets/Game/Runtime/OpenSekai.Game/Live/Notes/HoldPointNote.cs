namespace Sekai.Live
{
	public abstract class HoldPointNote : NoteBase
	{
		private bool _hasContact;
		private readonly bool _alwaysHeld;
		private float _dueAt = -1f;

		internal abstract bool UsesHoldPointJudgment { get; }
		private bool CanJudge => UsesHoldPointJudgment && !JudgesByBarContact && State != NoteState.Done
			&& !IsDecoration && parentNote?.IsDecoration != true;

		private bool _barContactOpen;

		/// <summary>
		/// A point the chart plays on a decorative bar (a guide or a decoration-flagged bar). Nobody holds
		/// such a bar, so the point is judged by contact alone, like an upstream tick attached to a guide:
		/// a touch on the moving bar inside the contact window plays it.
		/// </summary>
		internal bool JudgesByBarContact => JudgedOnDecoration && !IsDecoration && parentNote is { IsDecorativeBar: true };

		/// <summary>Whether the point takes a touch this frame: its contact window is open.</summary>
		internal bool AcceptsBarContact => _barContactOpen && State != NoteState.Done && JudgesByBarContact;

		/// <summary>
		/// Advances a <see cref="JudgesByBarContact"/> point: a contact before its time plays it when the
		/// time comes, and none by the window's late edge is a Miss.
		/// </summary>
		protected void AdvanceBarContact(MusicScoreInfo frame, float offsetTime)
		{
			if (State == NoteState.Done) return;

			float now = frame.time;
			float target = MusicScoreInfo.time;
			OffsetJudgeTime = now - target;
			if (State == NoteState.Wait && now >= target - offsetTime) State = NoteState.Scrolling;
			if (State != NoteState.Wait) Progress = CalcProgress(frame, offsetTime);
			if (_hasContact && now >= target)
			{
				Finish(NoteResult.Perfect, "barContactHit", now);
				return;
			}

			if (now >= target + ConnectionNote.CONTACT_WINDOW_SECONDS)
			{
				Finish(NoteResult.Miss, "barContactMiss", now);
				return;
			}

			_barContactOpen = ConnectionNote.InContactWindow(now, target);
		}

		/// <summary>A touch on the bar's body as it is this frame: where the bar is, not where the point was written.</summary>
		protected bool TouchesBar(ref LiveTouch touch, float lane) =>
			AcceptsBarContact && touch.phase != UnityEngine.InputSystem.TouchPhase.Canceled
			&& !float.IsNegativeInfinity(lane) && parentNote.ContainsLane(lane);

		/// <summary>Records a touch on the bar; one at or after the point's time plays it at once.</summary>
		protected bool TakeBarContact(ref LiveTouch touch, float lane)
		{
			if (!TouchesBar(ref touch, lane)) return false;

			_hasContact = true;
			float now = MusicScoreInfo.time + OffsetJudgeTime;
			if (OffsetJudgeTime < 0f) return false;
			OffsetJudgeTime = 0f;
			Finish(NoteResult.Perfect, "barContactHit", now);
			return true;
		}

		protected HoldPointNote() { }

		protected HoldPointNote(MusicScoreInfo info, int id, int laneStart, int laneEnd, NoteCategory category,
			float speedRatio, float laneOffset, NoteType type, bool alwaysHeld = false)
			: base(info, id, laneStart, laneEnd, category, speedRatio, laneOffset, type)
		{
			_alwaysHeld = alwaysHeld;
		}

		public override void Excute(MusicScoreInfo currentFrameInfo, float offsetTime)
		{
			if (JudgesByBarContact)
			{
				AdvanceBarContact(currentFrameInfo, offsetTime);
				return;
			}

			if (!CanJudge) return;

			float now = currentFrameInfo.time;
			float target = MusicScoreInfo.time;
			if (now >= target && State != NoteState.Last)
			{
				_dueAt = now;
				State = NoteState.Last;
				Trace("pointDue", now, withCaller: true);
			}

			ObserveBarContact(now);
			if (State != NoteState.Done && now >= target + ConnectionNote.CONTACT_WINDOW_SECONDS)
				Finish(NoteResult.Miss, "pointMiss", now);
		}

		// Called both after advancing the body and when this frame's input changes its hold state.
		// An early contact is retained even if the bar leaves its grace period before the point arrives.
		internal void ObserveBarContact(float now)
		{
			if (!CanJudge) return;

			float target = MusicScoreInfo.time;
			if (ConnectionNote.InContactWindow(now, target)
				&& parentNote is LongNote bar
				&& (bar.State is NoteState.InputBegan or NoteState.Input or NoteState.Last
					|| (bar.State == NoteState.Release && bar.HasFinger)))
			{
				_hasContact = true;
			}

			if ((_hasContact || _alwaysHeld) && now >= target)
				Finish(NoteResult.Perfect, "pointHit", now);
		}

		public override void ResetNote()
		{
			base.ResetNote();
			_dueAt = -1f;
			_hasContact = false;
			_barContactOpen = false;
		}

		private void Trace(string what, float now, bool withCaller = false)
		{
			if (!OpenSekai.Shared.Diagnostics.LiveTrace.IsOn(OpenSekai.Shared.Diagnostics.LiveTraceCategory.Judge))
			{
				return;
			}

			var bar = parentNote as LongNote;
			string caller = withCaller ? " by=" + CallerOf(3) : string.Empty;
			OpenSekai.Shared.Diagnostics.LiveTrace.Write(OpenSekai.Shared.Diagnostics.LiveTraceCategory.Judge,
				$"{what} id={Id} t={MusicScoreInfo.time:F3} now={now:F3} frame={MusicScore.CurrentFrameInfo.time:F3} dueAt={_dueAt:F3}"
				+ $" bar={(bar == null ? -1 : bar.Id)}@{(bar == null ? -1f : bar.MusicScoreInfo.time):F3} barState={bar?.State} barFinger={bar?.HasFinger}"
				+ $" barLanes={(bar == null ? 0f : bar.BodyLaneStart):F2}..{(bar == null ? 0f : bar.BodyLaneEnd):F2} inPlay={_hasContact}{caller}");
		}

		private static string CallerOf(int depth)
		{
			System.Diagnostics.StackFrame frame = new System.Diagnostics.StackTrace().GetFrame(depth);
			System.Reflection.MethodBase method = frame?.GetMethod();
			return method == null ? "?" : method.DeclaringType?.Name + "." + method.Name;
		}

		internal void SettleFromTail(NoteBase tail, float now)
		{
			if (!CanJudge || Result != NoteResult.None) return;

			bool tailHasInput = tail.HasSlideEndInputAt(now);
			if (tail.State != NoteState.Done && (!tailHasInput || now < MusicScoreInfo.time)) return;

			if (_hasContact || _alwaysHeld)
				Finish(NoteResult.Perfect, "pointTerminateHit", now);
			else if (tailHasInput)
				Finish(NoteResult.Perfect, "pointTailHit", now);
			else
				Finish(NoteResult.Miss, "pointTerminateMiss", now);
		}

		public override void Terminate()
		{
			if (JudgesByBarContact)
			{
				// The bar left while the window was still open: only a contact it already had counts.
				if (State != NoteState.Done)
				{
					float time = MusicScore.CurrentFrameInfo.time;
					Finish(_hasContact ? NoteResult.Perfect : NoteResult.Miss,
						_hasContact ? "barContactHit" : "barContactMiss", time);
				}
				return;
			}

			if (!CanJudge) return;

			float now = MusicScore.CurrentFrameInfo.time;
			ObserveBarContact(now);
			if (State != NoteState.Done)
			{
				bool hit = _hasContact || _alwaysHeld;
				Finish(hit ? NoteResult.Perfect : NoteResult.Miss, hit ? "pointTerminateHit" : "pointTerminateMiss", now);
			}
		}

		private void Finish(NoteResult result, string trace, float now)
		{
			Trace(trace, now);
			FinishHoldPoint(result);
		}

		protected virtual void FinishHoldPoint(NoteResult result) => FinishWith(result);

	}
}
