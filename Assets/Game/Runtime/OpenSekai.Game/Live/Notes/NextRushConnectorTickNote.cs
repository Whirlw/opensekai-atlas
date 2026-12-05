using System.Collections.Generic;

namespace Sekai.Live
{
	// With an explicit owner, the head gates input while geometry supplies the touch position. Upstream
	// checks the tick on the frame it crosses the line only; this engine gives it the contact window
	// around its time instead (a contact anywhere in the window plays it), on purpose.
	public class NextRushConnectorTickNote : ConnectionNote
	{
		private NoteBase _owner;
		private bool _isAttached;
		private List<LongNote> _outgoingHolds;

		public NextRushConnectorTickNote(MusicScoreInfo info, int id, int left, int right, NoteType type, float laneOffset)
			: base(info, id, left, right, NoteCategory.Connection, type, 1, laneOffset) { }

		public void SetConnectorOwner(NoteBase owner, bool isAttached)
		{
			_owner = owner;
			_isAttached = isAttached;
			SetNextRushContactWindow();
		}

		public void AddOutgoingHold(LongNote bar) => (_outgoingHolds ??= new List<LongNote>()).Add(bar);

		public override void Excute(MusicScoreInfo frame, float offset)
		{
			if (State == NoteState.Done) return;
			if (frame.time >= MusicScoreInfo.time && _outgoingHolds != null)
			{
				foreach (var bar in _outgoingHolds)
				{
					if (bar is GuideNote { IsFakeHold: true } || _owner == null && bar.HasFinger)
					{
						FinishContact(NoteResult.Perfect);
						return;
					}
				}
			}
			if (_owner == null)
			{
				base.Excute(frame, offset);
				return;
			}
			OffsetJudgeTime = frame.time - MusicScoreInfo.time;
			if (State == NoteState.Wait) State = NoteState.Scrolling;
			Progress = CalcProgress(frame, offset);
			if (OffsetJudgeTime < 0) return;
			if (HasRecordedContact)
			{
				// An early contact plays the tick when its time comes.
				OffsetJudgeTime = 0f;
				FinishContact(NoteResult.Perfect);
			}
			else if (OffsetJudgeTime >= LateContactSeconds) FinishContact(NoteResult.Miss);
		}

		public override bool IsJudgment(ref LiveTouch touch, float lane)
		{
			if (_owner == null) return base.IsJudgment(ref touch, lane);
			float now = MusicScoreInfo.time + OffsetJudgeTime;
			if (State is NoteState.Done or NoteState.Wait || !AcceptsContactAt(now, MusicScoreInfo.time)
				|| touch.phase == UnityEngine.InputSystem.TouchPhase.Canceled
				|| _owner is LongNote bar && bar.PublishesHeadMiss && !bar.Head.IsSettled
				|| _owner is NormalNote { TakesPress: true, HasJudgment: true, Result: NoteResult.None }
				|| _owner is FrictionFlickNote { IsTailFlickOwner: true, CanStartNextRushHold: false }
				|| _owner is FlickNote { HasJudgment: true } flick && (_isAttached || flick.IsNextRushHead)
					&& !flick.CanStartNextRushHold) return false;
			return ContainsConnectorInput(ref touch, lane, now);
		}

	}
}
