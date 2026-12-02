using NUnit.Framework;
using Sekai;
using Sekai.Live;
using UnityEngine;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace OpenSekai.Tests.EditMode.Live
{
	/// <summary>
	/// Trace flicks have distinct hand registration and grading windows.
	/// </summary>
	public sealed class FrictionFlickTailArmingTests
	{
		private static MusicScoreInfo Info(float time) => new MusicScoreInfo(0, time / 2f, time, 120, 4, 1, 1);

		private static LiveTouch Touch(float musicTime, Vector2 delta, TouchPhase phase) => new LiveTouch
		{
			fingerId = 1,
			touchId = 1,
			musicTime = musicTime,
			phase = phase,
			worldPosition = LiveConfig.JudgmentPositions[5],
			delta = delta
		};

		[TestCase(false, -0.110f, false)]
		[TestCase(true, -0.120f, true)]
		[TestCase(false, 0.124f, true)]
		[TestCase(false, 0.126f, false)]
		[TestCase(true, 0.138f, true)]
		[TestCase(true, 0.142f, false)]
		public void TraceFlickRegistersWithinItsOwnWindow(bool tail, float offset, bool accepts)
		{
			var note = new FrictionFlickNote(Info(1f), 1, 4, 5, NoteCategory.FrictionFlick, 1f,
				NoteType.Default, NoteDirection.Left, 0.0833f, 0f);
			if (tail) new LongNote().AddNoteListAndSetupChildNote(note);
			note.Excute(Info(0.9f), 0.5f);
			var swipe = Touch(1f + offset, new Vector2(-240f, 0f), TouchPhase.Moved);
			Assert.That(note.ReadNextRushHeadSample(ref swipe, 5f, swipe.musicTime), Is.EqualTo(accepts));
			if (!accepts) return;
			note.SettleNextRushHead(swipe.musicTime, true);
			note.Excute(Info(System.Math.Max(1f, swipe.musicTime)), 0.5f);
			Assert.That(note.Result, Is.EqualTo(offset > 0.125f ? NoteResult.Miss : NoteResult.Perfect));
		}

		[TestCase(-0.120f, true)]
		[TestCase(0.138f, true)]
		[TestCase(-0.126f, false)]
		[TestCase(0.142f, false)]
		public void CompensatedTraceTailUsesItsOwnSwipeWindow(float offset, bool accepted)
		{
			bool previous = LiveConfig.HasVisualLatency;
			try
			{
				LiveConfig.HasVisualLatency = true;
				var tail = new FrictionFlickNote(Info(1f), 1, 4, 5, NoteCategory.FrictionFlick, 1f,
					NoteType.Critical, NoteDirection.Left, 0.0833f, 0f, isTraceTail: true);
				tail.Excute(Info(0.8f), 0.5f);
				var swipe = Touch(1f + offset, new Vector2(-240f, 0f), TouchPhase.Moved);
				Assert.That(tail.ReadNextRushHeadSample(ref swipe, 5f, swipe.musicTime), Is.EqualTo(accepted));
			}
			finally { LiveConfig.HasVisualLatency = previous; }
		}

		/// <summary>
		/// Visual latency only moves the effect; the grade of a trace flick comes from its own window
		/// (code review 2026-12-02 S2). The same swipe must end with the same result either way.
		/// </summary>
		[TestCase(false, -0.100f)]
		[TestCase(false, 0.030f)]
		[TestCase(false, 0.124f)]
		[TestCase(true, -0.120f)]
		[TestCase(true, 0.120f)]
		[TestCase(true, 0.130f)]
		[TestCase(true, 0.138f)]
		public void VisualLatencyDoesNotChangeATraceFlickGrade(bool traceTail, float offset)
		{
			Assert.That(GradeSwipe(traceTail, offset, latency: true), Is.EqualTo(GradeSwipe(traceTail, offset, latency: false)));
		}

		/// <summary>
		/// The first frame past the target may come late after a hitch. An early correct swipe is still
		/// graded at the target, so it stays Perfect with or without visual latency (recheck of S2).
		/// </summary>
		[TestCase(false, -0.100f, 0.130f)]
		[TestCase(false, -0.050f, 0.200f)]
		[TestCase(true, -0.120f, 0.150f)]
		public void AHitchAfterAnEarlySwipeKeepsItsGrade(bool traceTail, float offset, float hitch)
		{
			Assert.That(GradeSwipe(traceTail, offset, latency: false, hitch), Is.EqualTo(NoteResult.Perfect));
			Assert.That(GradeSwipe(traceTail, offset, latency: true, hitch), Is.EqualTo(NoteResult.Perfect));
		}

		/// <summary>At 1.5× the windows are 1.5 times as wide on the music clock (S1).</summary>
		[TestCase(0.180f, NoteResult.Perfect)]
		[TestCase(0.195f, NoteResult.Miss)]
		public void TraceFlickWindowStretchesWithTheSongRate(float offset, NoteResult expected)
		{
			float previous = LiveConfig.PracticeWindowScale;
			try
			{
				LiveConfig.PracticeWindowScale = 1.5f;
				Assert.That(GradeSwipe(false, offset, latency: false), Is.EqualTo(expected));
			}
			finally { LiveConfig.PracticeWindowScale = previous; }
		}

		/// <param name="hitch">How far past the target the first frame after the swipe lands.</param>
		private static NoteResult GradeSwipe(bool traceTail, float offset, bool latency, float hitch = 0f)
		{
			bool previous = LiveConfig.HasVisualLatency;
			try
			{
				LiveConfig.HasVisualLatency = latency;
				var note = new FrictionFlickNote(Info(1f), 1, 4, 5, NoteCategory.FrictionFlick, 1f,
					NoteType.Default, NoteDirection.Left, 0.0833f, 0f, isTraceTail: traceTail);
				note.Excute(Info(0.8f), 0.5f);
				var swipe = Touch(1f + offset, new Vector2(-240f, 0f), TouchPhase.Moved);
				note.ReadNextRushHeadSample(ref swipe, 5f, swipe.musicTime);
				note.SettleNextRushHead(swipe.musicTime, true);
				for (float t = System.Math.Max(1f + hitch, swipe.musicTime); note.State != NoteState.Done && t < 1.5f; t += 1f / 60f)
					note.Excute(Info(t), 0.5f);
				return note.Result;
			}
			finally { LiveConfig.HasVisualLatency = previous; }
		}

		[Test]
		public void ACaughtNoteWithNoFlickAtAllStillMisses()
		{
			// The counterpart: catching alone is not a flick. With nothing recorded the note must still miss.
			var note = new FrictionFlickNote(Info(1f), 2, 4, 5, NoteCategory.FrictionFlick, 1f,
				NoteType.Default, NoteDirection.Left, 0.0833f, 0f);
			// A note only answers input once it is on screen: the state machine starts at Wait.
			note.Excute(Info(0.9f), 0.5f);
			LiveTouch hold = Touch(1.118f, Vector2.zero, TouchPhase.Stationary);
			note.Judgment(ref hold, 5f);

			note.Excute(Info(1.145f), 0.5f);
			note.Excute(Info(1.30f), 0.5f);

			Assert.That(note.Result, Is.EqualTo(NoteResult.Miss), "no flick is still a miss");
		}
	}
}
