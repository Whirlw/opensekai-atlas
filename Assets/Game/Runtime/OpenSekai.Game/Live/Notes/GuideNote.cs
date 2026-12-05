using UnityEngine;

namespace Sekai.Live
{
	public class GuideNote : LongNote
	{
		internal bool TracksDamageContact => NativeConnector?.TracksDamageContact == true;
		public bool IsFakeHold => NativeConnector is { IsFake: true, IsDamage: false };
		internal bool DamageContact { get; private set; }
		internal bool TryDamageBounds(float time, out float left, out float right)
		{
			left = right = 0;
			if (!TryNativeEdge(time, out var start, out var end)) return false;
			float progress = start.NativeConnector.Interpolate(
				Mathf.InverseLerp(start.MusicScoreInfo.time, end.MusicScoreInfo.time, time));
			float laneLeft = Mathf.LerpUnclamped(start.NativeLeft, end.NativeLeft, progress) - 0.5f;
			float laneRight = Mathf.LerpUnclamped(start.NativeRight, end.NativeRight, progress) + 0.5f;
			if (laneRight < laneLeft) laneLeft = laneRight = (laneLeft + laneRight) * 0.5f;
			left = LiveConfig.NativeLanePosition(laneLeft).x;
			right = LiveConfig.NativeLanePosition(laneRight).x;
			return true;
		}

		internal void SetDamageContact(bool touched) => DamageContact = touched;

		public override void ResetNote()
		{
			base.ResetNote();
			DamageContact = false;
		}

		/// <summary>
		/// A decorative bar never grades the note at its end: that note belongs to the player.
		/// </summary>
		protected override bool SkipsTailJudgement => childNote != null && childNote.HasJudgment;

		public override bool HasJudgment
		{
			get
			{
				return false;
			}
		}

		public override NoteState State
		{
			get
			{
				return state;
			}
			protected set
			{
				if (value == NoteState.Done && state == NoteState.Done) return;
				state = value;
				if (value == NoteState.Done)
				{
					OnUnSpawnNote();
				}
				else if (value == NoteState.Scrolling)
				{
					OnSpawnNote();
				}
			}
		}

		public GuideNote()
		{
			Category = NoteCategory.Guide;
		}

		public GuideNote(MusicScoreInfo info, int id, int laneStart, int laneEnd, NoteCategory category, NoteType type, LiveBundleBuildData bundleBuildData, float speedRatio, NoteLineType lineType = NoteLineType.Linear)
			: this(info, id, laneStart, laneEnd, category, type, LiveUtility.GetLaneOffset(category, bundleBuildData), speedRatio, lineType) { }

		public GuideNote(MusicScoreInfo info, int id, int laneStart, int laneEnd, NoteCategory category, NoteType type, float laneOffset, float speedRatio, NoteLineType lineType = NoteLineType.Linear)
			: base(info, id, laneStart, laneEnd, category, type, speedRatio, laneOffset, lineType)
		{
		}

		public override void Excute(MusicScoreInfo currentFrameInfo, float offsetTime)
		{
			this.offsetTime = offsetTime;
			if (State == NoteState.Wait)
			{
				State = NoteState.Scrolling;
			}

			Progress = CalcProgress(currentFrameInfo, offsetTime);
			if (NoteList != null)
			{
				for (var i = 1; i < NoteList.Count; i++)
				{
					var note = NoteList[i];
					if (HasIndependentTail && ReferenceEquals(note, TailNote))
					{
						continue;
					}

					var childOffsetTime = CalcTimeOffset?.Invoke(note) ?? offsetTime;
					// Same boundary as LongNote.Excute: a note becomes live on the frame its lead time
					// is consumed, not one frame later. The tail key is spawned from here, and a bar
					// that waits an extra frame shows its key an extra frame late.
					if (currentFrameInfo.time >= note.MusicScoreInfo.time - childOffsetTime)
					{
						note.Excute(currentFrameInfo, childOffsetTime);
					}
				}
			}

			var currentNote = (INote)this;
			var nextNote = (INote)childNote;
			LiveUtility.CalcExcuteNoteLane(this, ref currentNote, ref nextNote, ref currentFrameInfo, MusicScoreInfo, childNote);

			// A guide bar is never held, so it never goes Last: that state is the grace of a bar that lost
			// its finger, and it is what greyed every guide bar the moment its head reached the line. Its
			// head is passed silently and the bar stays Scrolling, lit, until its last point; the body
			// mesh already stops at the judgement line.
			if (Result == NoteResult.None && currentFrameInfo.time >= MusicScoreInfo.time)
			{
				JudgeInfo = (NoteResult.Pass, NoteResultDescription.None);
			}

			// Nothing else ends a guide bar outside autoplay: it takes no input, so it never joins the
			// judgement list and the tail pass never sees it. It ends once its last point has passed - and
			// when it ends on a key the player plays, once that key has its verdict too, so the key keeps
			// its late window (ending the bar stops the scan that registers that key).
			if (currentFrameInfo.time > BodyEndTime
				&& (childNote == null || !childNote.HasJudgment || childNote.State == NoteState.Done))
			{
				State = NoteState.Done;
			}
		}

		/// <summary>A guide bar is drawn lit for its whole life: nobody holds it, so nobody can let go.</summary>
		public override bool ShowsAsReleased => false;

		public override bool IsJudgment(ref LiveTouch touch, float lane)
		{
			return false;
		}

		public override bool Judgment(ref LiveTouch touch, float lane)
		{
			return false;
		}

		protected override void OnSpawnNote()
		{
			onSpawn?.Invoke(this);
		}

		protected override void OnUnSpawnNote()
		{
			ConnectionNoteTerminate();
			RemoveView();
		}

		/// <summary>
		/// The time of the bar's last point: the place its body is drawn to. A guide bar owns no
		/// verdict, so this is the only fact that says how long the bar is on screen.
		/// </summary>
		private float BodyEndTime
		{
			get
			{
				if (NoteList == null || NoteList.Count == 0)
				{
					return MusicScoreInfo.time;
				}

				return NoteList[NoteList.Count - 1].MusicScoreInfo.time;
			}
		}

		public override bool AutoJudgment(MusicScoreInfo currentFrameInfo)
		{
			if (MusicScoreInfo.time > currentFrameInfo.time)
			{
				return false;
			}

			// Points the chart plays on the guide are answered by autoplay like any bar's points.
			if (HasBarContactPoints)
			{
				ConnectionNoteAutoJudgment(currentFrameInfo);
			}

			// A guide note is not scored, but a bar that starts with one can still end with a real key.
			// Autoplay has no finger to swipe with, so the tail has to be judged here or that key is
			// the only note in the chart which autoplay can never hit.
			if (childNote == null || !childNote.HasJudgment)
			{
				// Nothing at the end can be played, so there is no verdict to wait for: the bar simply
				// ends where it ends. Without this the note stayed alive forever and the session's cursor
				// never walked past it - autoplay scored full marks and then never settled.
				//
				// "Where it ends" is the bar's last point, not its head. Ending the bar the frame its
				// head crossed the line took the whole body off the screen at once: on Test16 the
				// decorative bars vanished on the judgement line while their tails were still up to a
				// second away. The bar is drawn until that last point passes, so it now ends there.
				IsAutoPlaying = true;
				if (currentFrameInfo.time < BodyEndTime)
				{
					return false;
				}

				State = NoteState.Done;
				return true;
			}

			// The end key may have settled itself already (a rub, a hidden carrier): a second
			// AutoJudgment on it answers "no", and waiting for a "yes" left the bar alive forever.
			if (childNote.State != NoteState.Done && !childNote.AutoJudgment(currentFrameInfo))
			{
				return false;
			}

			IsAutoPlaying = true;
			State = NoteState.Done;
			return true;
		}
	}
}
