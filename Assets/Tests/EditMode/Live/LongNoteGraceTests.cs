using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenSekai.Charts.Serialization;
using OpenSekai.Live.Conversion;
using Sekai;
using Sekai.Core.Live;
using Sekai.Live;
using UnityEngine;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace OpenSekai.Tests.EditMode.Live
{
	/// <summary>
	/// Hold recovery, grace expiry, and finger presence.
	/// </summary>
	public class LongNoteGraceTests
	{
		internal static void AssertHeldBody(LongNote bar, string message = null)
		{
			Assert.That(bar.HasFinger, Is.True, message);
			Assert.That(bar.ShowsAsReleased, Is.False, message);
			// Scrolling means the bar has not reached the line; a bar whose hold has begun is Input.
			Assert.That(bar.State, Is.EqualTo(NoteState.Input), message);
		}

		private static MusicScoreInfo Info(float time)
		{
			return new MusicScoreInfo(0, time / 2f, time, 120, 4, 1, 1);
		}

		private static LiveLogic.InputTmp Input(int finger, float lane)
		{
			return new LiveLogic.InputTmp
			{
				Lane = lane,
				Touch = new LiveTouch
				{
					fingerId = finger,
					touchId = finger,
					musicTime = 0f,
					phase = TouchPhase.Stationary
				}
			};
		}

		/// <summary>A bar of lanes 4..5 that is already being held by <paramref name="finger"/>.</summary>
		private static LongNote HeldBar(int finger)
		{
			var bar = new LongNote(Info(0f), finger, 4, 5, NoteCategory.Long, NoteType.Default, 1f, 0f);
			bar.SetStateUnnotice(NoteState.Scrolling);
			bar.RecordHoldingInput(0f);
			return bar;
		}

		[Test]
		public void AFingerReturningInsideTheGraceTakesTheBarBack()
		{
			using var harness = new LiveHarness();
			var chart = ChartJson.Read(File.ReadAllText("Tools/fixtures/deco-tail-test10/score.json"));
			var score = RuntimeChartConverter.Convert(chart, Resources.Load<LiveBundleBuildData>("live/config/LiveBundleBuildData"));
			var bar = score.NoteArray.OfType<LongNote>().First(note => note.ChildNote is NormalNote && note.HasJudgment);
			var tail = (NoteBase)bar.ChildNote;
			harness.Arrange(score, new NoteBase[] { bar });

			float headTime = bar.MusicScoreInfo.time;
			float tailTime = tail.MusicScoreInfo.time;
			int lane = Mathf.Clamp(Mathf.RoundToInt(bar.JudgeLaneStart), 0, LiveConfig.JudgmentPositions.Length - 1);
			Vector3 position = LiveConfig.JudgmentPositions[lane];
			const float FRAME = 1f / 60f;

			void Step(float time, int finger, TouchPhase phase)
			{
				harness.Step(time, 10d + time, LiveHarness.Touch(finger, position, 10d + time, phase));
			}

			harness.Step(headTime - FRAME, 10d + headTime - FRAME);
			Step(headTime, 1, TouchPhase.Began);
			AssertHeldBody(bar);

			float lossTime = headTime + Mathf.Max(0.25f, LiveConfig.JudgeTime + FRAME);
			Assert.That(tailTime - lossTime, Is.GreaterThan(0.15f), "the fixture must leave time to resume before the tail");
			for (float now = headTime + FRAME; now < lossTime; now += FRAME)
				Step(now, 1, TouchPhase.Stationary);

			Step(lossTime, 1, TouchPhase.Ended);
			float greyTime = lossTime + FRAME;
			harness.Step(greyTime, 10d + greyTime);
			Assert.That(bar.State, Is.EqualTo(NoteState.Last), "the uncovered body entered its grace period");
			Assert.That(bar.ShowsAsReleased, Is.True);

			float returnTime = greyTime + FRAME;
			Step(returnTime, 3, TouchPhase.Began);
			AssertHeldBody(bar, "a new finger lights the body while the grace is still open");
			for (float now = returnTime + FRAME; now < tailTime - FRAME * 0.5f; now += FRAME)
			{
				Step(now, 3, TouchPhase.Stationary);
				AssertHeldBody(bar);
				Assert.That(bar.State, Is.EqualTo(NoteState.Input),
					"a finger back inside the grace takes the bar out of Last: it is held again, not back to Scrolling");
			}

			Assert.That(tail.Result, Is.EqualTo(NoteResult.None));
			Step(tailTime, 3, TouchPhase.Ended);
			Assert.That(tail.Result, Is.EqualTo(NoteResult.Perfect), "the returning finger can finish the tail on time");
			Assert.That(bar.State, Is.EqualTo(NoteState.Done));
		}

		[TestCase(60)]
		[TestCase(165)]
		public void AnUncoveredBarExpiresOnTheSameClockAtEitherRefreshRate(int refreshRate)
		{
			using var harness = new LiveHarness();
			var chart = ChartJson.Read(File.ReadAllText("Tools/fixtures/deco-tail-test10/score.json"));
			var score = RuntimeChartConverter.Convert(chart, Resources.Load<LiveBundleBuildData>("live/config/LiveBundleBuildData"));
			var bar = score.NoteArray.OfType<LongNote>().First(note => note.ChildNote is NormalNote && note.HasJudgment);
			harness.Arrange(score, new NoteBase[] { bar });

			float step = 1f / refreshRate;
			float headTime = bar.MusicScoreInfo.time;
			int lane = Mathf.Clamp(Mathf.RoundToInt(bar.JudgeLaneStart), 0, LiveConfig.JudgmentPositions.Length - 1);
			Vector3 position = LiveConfig.JudgmentPositions[lane];
			harness.Step(headTime - step, 10d + headTime - step);
			harness.Step(headTime, 10d + headTime, LiveHarness.Touch(1, position, 10d + headTime));
			AssertHeldBody(bar);
			float releaseTime = headTime + Mathf.Max(0.25f, LiveConfig.JudgeTime + step);
			for (float now = headTime + step; now < releaseTime; now += step)
			{
				harness.Step(now, 10d + now, LiveHarness.Touch(1, position, 10d + now, TouchPhase.Stationary));
			}

			harness.Step(releaseTime, 10d + releaseTime, LiveHarness.Touch(1, position, 10d + releaseTime, TouchPhase.Ended));
			float greyTime = releaseTime + step;
			harness.Step(greyTime, 10d + greyTime);
			Assert.That(bar.State, Is.EqualTo(NoteState.Last));
			Assert.That(bar.ShowsAsReleased, Is.True);

			float beforeExpiry = greyTime + 0.05f - 0.001f;
			float afterExpiry = greyTime + 0.05f + 0.001f;
			harness.Step(beforeExpiry, 10d + beforeExpiry);
			Assert.That(bar.State, Is.EqualTo(NoteState.Last));
			harness.Step(afterExpiry, 10d + afterExpiry);
			Assert.That(bar.State, Is.EqualTo(NoteState.Release));
			Assert.That(bar.ChildNote.Result, Is.EqualTo(NoteResult.None), "grace expiry does not judge a tail that is still ahead");
		}

		[Test]
		public void HasFingerFollowsTheTouchIdOnly()
		{
			var bar = HeldBar(1);

			Assert.That(bar.HasFinger, Is.True, "a held bar has a finger by definition");

			bar.ClearFinger();

			Assert.That(bar.HasFinger, Is.False, "no touch id means no finger, whatever the state says");
		}

		[Test]
		public void AHeldLaneBeforeTheHeadIsNotAHoldForTheEffect()
		{
			// "到那个点仍然会出现长条特效": the hold veil and its SE started for a finger merely resting in the
			// lane before an ordinary bar's head - empty track, no press, no note. The effect belongs to a
			// hold that has begun: the head was taken, or its own moment has arrived.
			var bar = new LongNote(Info(1f), 1, 4, 5, NoteCategory.Long, NoteType.Default, 1f, 0f);
			bar.SetStateUnnotice(NoteState.Scrolling);
			bar.RecordHoldingInput(0.75f);

			Assert.That(bar.HasFinger, Is.True, "the finger is on it");
			Assert.That(Sekai.LiveUtility.IsBeingHeldForEffect(bar, 0.75f), Is.False,
				"but the head has not been taken and is not even due: no hold effect");
			Assert.That(Sekai.LiveUtility.IsBeingHeldForEffect(bar, 1f), Is.True,
				"from the head's own moment the same finger is a hold");
		}

		[Test]
		public void AHeldBodyIsInputAndAFingerRestingBeforeTheHeadLeavesItScrolling()
		{
			MusicScoreInfo previous = MusicScore.CurrentFrameInfo;
			try
			{
				var bar = new LongNote(Info(1f), 1, 4, 5, NoteCategory.Long, NoteType.Default, 1f, 0f);
				bar.SetStateUnnotice(NoteState.Scrolling);

				MusicScore.CurrentFrameInfo = Info(0.75f);
				bar.RecordHoldingInput(0.75f);
				bar.RestoreHeldState();
				Assert.That(bar.State, Is.EqualTo(NoteState.Scrolling),
					"a finger resting in the lane before an unanswered head has not reached the line: nothing is held");

				MusicScore.CurrentFrameInfo = Info(1f);
				bar.RestoreHeldState();
				Assert.That(bar.State, Is.EqualTo(NoteState.Input), "from the head's own moment the same finger holds the bar");
			}
			finally
			{
				MusicScore.CurrentFrameInfo = previous;
			}
		}

		[Test]
		public void EveryUncoveredFrameOfAHeldBarIsAGraceAndEveryReturnIsInput()
		{
			// Device trace 2026-11-15, bar 65.407: a zigzag bar's judge span jumps lanes between frames, so a
			// following finger is outside it now and then. The held bar was Scrolling, each uncovered frame went
			// through the first-crossing branch (Scrolling to Last), and every return restarted the hold SE.
			const float FRAME = 1f / 60f;
			const double INPUT_BASE = 10d;
			using var harness = new LiveHarness();
			var bar = new LongNote(Info(0.5f), 1, 4, 5, NoteCategory.Long, NoteType.Default, 1f, 0f);
			bar.AddNoteListAndSetupChildNote(new NormalNote(Info(2f), 2, 4, 5, NoteCategory.Normal, 1f, NoteType.Default, 0f));
			harness.Arrange(new MusicScore(new[] { Info(0f) }, System.Array.Empty<EventBase>(), new NoteBase[] { bar }));
			Vector3 onTheBar = LiveConfig.JudgmentPositions[4];
			Vector3 offTheBar = LiveConfig.JudgmentPositions[11];

			int f = 0;
			for (; f * FRAME < 0.5f; f++) harness.Step(f * FRAME, INPUT_BASE + f * FRAME);
			harness.Step(f * FRAME, INPUT_BASE + f * FRAME, LiveHarness.Touch(1, onTheBar, INPUT_BASE + f * FRAME, TouchPhase.Began));
			f++;
			Assert.That(bar.State, Is.EqualTo(NoteState.Input), "the pressed head starts the hold");

			for (int round = 0; round < 6; round++, f += 3)
			{
				harness.Step(f * FRAME, INPUT_BASE + f * FRAME, LiveHarness.Touch(1, onTheBar, INPUT_BASE + f * FRAME, TouchPhase.Moved));
				harness.Step((f + 1) * FRAME, INPUT_BASE + (f + 1) * FRAME, LiveHarness.Touch(1, offTheBar, INPUT_BASE + (f + 1) * FRAME, TouchPhase.Moved));
				harness.OnUpdate((f + 2) * FRAME, INPUT_BASE + (f + 2) * FRAME);
				Assert.That(bar.State, Is.EqualTo(NoteState.Last), $"round {round}: one uncovered frame is a grace");
				harness.AddTouch(1, onTheBar, INPUT_BASE + (f + 2) * FRAME, TouchPhase.Moved);
				harness.OnInput();
				harness.OnView();
				Assert.That(bar.State, Is.EqualTo(NoteState.Input), $"round {round}: the return is a hold, never Scrolling");
			}
		}

		[Test]
		public void FingerPresenceTracksAssignmentAndReset()
		{
			var bar = HeldBar(1);
			foreach (int finger in new[] { 2, -1, 0 })
			{
				bar.RecordHoldingInput(0f);
				Assert.That(bar.HasFinger, Is.True);
				Assert.That(bar.HasFinger, Is.True);
			}
			bar.ResetNote();
			Assert.That(bar.HasFinger, Is.False);
			Assert.That(bar.HasFinger, Is.False);
		}

		[Test]
		public void AHeldRubCarrierStaysHeldThroughTheUpdatePassAndStillLetsGoWhenLifted()
		{
			// Device trace 2026-11-14: a held FrictionHideLongNote went Input -> Last on every update pass and
			// back to Input on the next input pass (292 of 319 recorded state changes). The rub path recorded
			// the finger but never marked the frame, so the body's freshness check read it as a lift.
			const float FRAME = 1f / 60f;
			const double INPUT_BASE = 10d;
			using var harness = new LiveHarness();
			var carrier = new FrictionHideLongNote(Info(0.5f), 1, 4, 5, NoteCategory.FrictionHideLong, NoteType.Default, null, 1f);
			carrier.AddNoteListAndSetupChildNote(new FrictionHideNote(Info(1.5f), 2, 4, 5, NoteCategory.Hidden, null, NoteType.Default, 1f, 0));
			harness.Arrange(new MusicScore(new[] { Info(0f) }, System.Array.Empty<EventBase>(), new NoteBase[] { carrier }));
			Vector3 onTheBar = LiveConfig.JudgmentPositions[4];

			int f = 0;
			for (; f * FRAME < 0.48f; f++) harness.Step(f * FRAME, INPUT_BASE + f * FRAME);

			TouchPhase phase = TouchPhase.Began;
			for (; f * FRAME < 1.0f; f++)
			{
				harness.OnUpdate(f * FRAME, INPUT_BASE + f * FRAME);
				if (f * FRAME > 0.6f)
				{
					Assert.That(carrier.State, Is.Not.EqualTo(NoteState.Last).And.Not.EqualTo(NoteState.Release),
						$"held carrier after the update pass at t={f * FRAME:F3}");
				}

				harness.AddTouch(1, onTheBar, INPUT_BASE + f * FRAME, phase);
				harness.OnInput();
				harness.OnView();
				phase = TouchPhase.Moved;
			}

			harness.Step(f * FRAME, INPUT_BASE + f * FRAME,
				LiveHarness.Touch(1, onTheBar, INPUT_BASE + f * FRAME, TouchPhase.Ended));
			float lifted = f * FRAME;
			for (f++; f * FRAME < lifted + 0.2f; f++) harness.Step(f * FRAME, INPUT_BASE + f * FRAME);

			Assert.That(carrier.State, Is.EqualTo(NoteState.Release), "a lifted carrier still runs out its grace");
		}

		[Test]
		public void AHandOffWithOneUncoveredFrameLeavesTheBarHeldAndAFinalLiftStillReleasesIt()
		{
			// Device trace 2026-11-14, bar 34.105: two hands took turns on a long bar. Finger 1 lifted at
			// 35.507, finger 0 landed at 35.519, and the one update in between saw no finger: the bar went
			// Last and stayed there, held, until its end.
			const float FRAME = 1f / 60f;
			const double INPUT_BASE = 10d;
			using var harness = new LiveHarness();
			var bar = new LongNote(Info(0.5f), 1, 4, 5, NoteCategory.Long, NoteType.Default, 1f, 0f);
			bar.AddNoteListAndSetupChildNote(new NormalNote(Info(2f), 2, 4, 5, NoteCategory.Normal, 1f, NoteType.Default, 0f));
			harness.Arrange(new MusicScore(new[] { Info(0f) }, System.Array.Empty<EventBase>(), new NoteBase[] { bar }));
			Vector3 onTheBar = LiveConfig.JudgmentPositions[4];
			void Touch(int finger, int at, TouchPhase phase) =>
				harness.Step(at * FRAME, INPUT_BASE + at * FRAME, LiveHarness.Touch(finger, onTheBar, INPUT_BASE + at * FRAME, phase));

			int f = 0;
			for (; f * FRAME < 0.5f; f++) harness.Step(f * FRAME, INPUT_BASE + f * FRAME);
			Touch(1, f++, TouchPhase.Began);
			for (; f * FRAME < 0.9f; f++) Touch(1, f, TouchPhase.Moved);
			Touch(1, f++, TouchPhase.Ended);
			harness.Step(f * FRAME, INPUT_BASE + f * FRAME);
			f++;
			Assert.That(bar.State, Is.EqualTo(NoteState.Last), "one frame with no finger starts the grace");

			Touch(2, f++, TouchPhase.Began);
			for (; f * FRAME < 1.5f; f++)
			{
				harness.OnUpdate(f * FRAME, INPUT_BASE + f * FRAME);
				Assert.That(bar.State, Is.Not.EqualTo(NoteState.Last).And.Not.EqualTo(NoteState.Release),
					$"the second finger holds the bar, after the update pass at t={f * FRAME:F3}");
				harness.AddTouch(2, onTheBar, INPUT_BASE + f * FRAME, TouchPhase.Moved);
				harness.OnInput();
				harness.OnView();
			}

			Touch(2, f++, TouchPhase.Ended);
			float lifted = f * FRAME;
			for (; f * FRAME < lifted + 0.2f; f++) harness.Step(f * FRAME, INPUT_BASE + f * FRAME);
			Assert.That(bar.State, Is.EqualTo(NoteState.Release), "with no finger left the grace runs out");
		}

		[Test]
		public void ABarTakenAfterItsHeadWindowKeepsOneHoldLoop()
		{
			using var harness = new LiveHarness();
			var chart = ChartJson.Read(File.ReadAllText("Tools/fixtures/head-settlement/score.json"));
			var score = RuntimeChartConverter.Convert(chart, Resources.Load<LiveBundleBuildData>("live/config/LiveBundleBuildData"));
			var bar = score.NoteArray.OfType<LongNote>().OrderBy(note => note.LaneStartF).First();
			harness.Arrange(score, new NoteBase[] { bar });
			Vector3 onTheBar = LiveConfig.JudgmentPositions[2];
			const float FRAME = 1f / 60f;
			const double INPUT_BASE = 10d;
			var host = new GameObject("holds");
			try
			{
				var view = host.AddComponent<LongTapEffectView>();
				// Nobody presses the head: its window closes and the uncovered bar is let go.
				int f = Mathf.FloorToInt(bar.MusicScoreInfo.time / FRAME) - 1;
				for (; f * FRAME < bar.MusicScoreInfo.time + 0.5f; f++) harness.Step(f * FRAME, INPUT_BASE + f * FRAME);
				Assert.That(bar.State, Is.EqualTo(NoteState.Release));

				// A finger taken onto the body later lights the bar while the bar stays Release. Its loop
				// must keep playing instead of being stopped and started again on every frame.
				for (int i = 0; i < 30; i++, f++)
				{
					harness.Step(f * FRAME, INPUT_BASE + f * FRAME,
						LiveHarness.Touch(1, onTheBar, INPUT_BASE + f * FRAME, i == 0 ? TouchPhase.Began : TouchPhase.Moved));
					bool held = view.IsHeldForVisuals(bar, f * FRAME);
					Assert.That(bar.State, Is.EqualTo(NoteState.Release), $"frame {i}");
					Assert.That(held, Is.True, $"frame {i}");
					Assert.That(LongTapEffectView.StopsHoldSound(bar, held, soundRequested: true, autoplay: false), Is.False, $"frame {i}");
				}

				harness.Step(f * FRAME, INPUT_BASE + f * FRAME, LiveHarness.Touch(1, onTheBar, INPUT_BASE + f * FRAME, TouchPhase.Ended));
				f++;
				harness.Step(f * FRAME, INPUT_BASE + f * FRAME);
				bool letGo = view.IsHeldForVisuals(bar, f * FRAME);
				Assert.That(letGo, Is.False);
				Assert.That(LongTapEffectView.StopsHoldSound(bar, letGo, soundRequested: true, autoplay: false), Is.True,
					"lifting the finger stops the loop");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(host);
			}
		}
	}
}
