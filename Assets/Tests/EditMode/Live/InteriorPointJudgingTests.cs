using System.Linq;
using NUnit.Framework;
using Sekai;
using Sekai.Core.Live;
using Sekai.Live;
using UnityEngine;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace OpenSekai.Tests.EditMode.Live
{
	/// <summary>
	/// A long note has four kinds of interior point, and only three of them are judged:
	/// the generated ones, the preset ones the chart draws, and the ones added without changing the
	/// shape. A hidden point changes the shape and nothing else. As upstream, every 8th strictly
	/// inside a bar carries a generated point even when one of the bar's own notes sits on it, and
	/// points on one position are judged and counted each for itself.
	/// </summary>
	public sealed class InteriorPointJudgingTests
	{
		private static MusicScoreInfo Info(float time) => new MusicScoreInfo(0, time / 2, time, 120, 4, 1, 1);

		private static LongNote Bar()
		{
			var bar = new LongNote(Info(0f), 1, 4, 5, NoteCategory.Long, NoteType.Default, 1f, 0f);
			var tail = new NormalNote(Info(2f), 2, 4, 5, NoteCategory.Normal, 1f, NoteType.Default, 0f);
			bar.AddNoteListAndSetupChildNote(tail);
			return bar;
		}

		private static ConnectionNote Preset(float time) =>
			new ConnectionNote(Info(time), 10, 4, 5, NoteCategory.Connection, NoteType.Default, 1f, 0f);

		private static HiddenConnectionNote Hidden(float time) =>
			new HiddenConnectionNote(Info(time), 11, 4, 5, NoteCategory.Hidden, NoteType.Default, 1f, 0f);

		private static LongHoldCombo Auto(float time, bool skip)
		{
			var point = new LongHoldCombo(Info(time), NoteType.Default, 1f, 0f);
			point.SetSkip(skip);
			return point;
		}

		[Test]
		public void TheThreeDrawnOrGeneratedKindsAreJudged()
		{
			LongNote bar = Bar();
			LongHoldCombo auto = Auto(0.5f, skip: true);
			ConnectionNote preset = Preset(1f);
			LongHoldCombo added = Auto(1.5f, skip: false);
			bar.AddHoldCombo(auto);
			bar.AddConnectionNote(preset);
			bar.AddHoldCombo(added);
			bar.SortNoteList();

			Assert.That(bar.JudgedPoints, Does.Contain(auto), "a generated point is judged");
			Assert.That(bar.JudgedPoints, Does.Contain(preset), "a drawn preset point is judged");
			Assert.That(bar.JudgedPoints, Does.Contain(added), "a point added without reshaping is judged");
		}

		[Test]
		public void AHiddenPointIsNotJudged()
		{
			LongNote bar = Bar();
			HiddenConnectionNote hidden = Hidden(1f);
			bar.AddConnectionNote(hidden);
			bar.SortNoteList();

			Assert.That(bar.JudgedPoints, Has.No.Member(hidden),
				"a hidden point changes the shape only");
		}

		[Test]
		public void TwoPointsOnOnePositionAreJudgedEachForItself()
		{
			LongNote bar = Bar();
			ConnectionNote preset = Preset(1f);
			LongHoldCombo added = Auto(1f, skip: false);
			bar.AddConnectionNote(preset);
			bar.AddHoldCombo(added);
			bar.SortNoteList();

			Assert.That(bar.JudgedPoints, Is.EquivalentTo(new NoteBase[] { preset, added }),
				"one position, two points, two judgements");
		}

		[Test]
		public void TwoBarsOnOnePositionJudgeTwice()
		{
			LongNote first = Bar();
			first.AddConnectionNote(Preset(1f));
			first.SortNoteList();

			LongNote second = Bar();
			second.AddHoldCombo(Auto(1f, skip: true));
			second.SortNoteList();

			Assert.That(first.JudgedPoints, Has.Count.EqualTo(1));
			Assert.That(second.JudgedPoints, Has.Count.EqualTo(1),
				"each bar judges its own point at that position");
		}

		[Test]
		public void AutoplayAnswersOnlyTheJudgedPoints()
		{
			LongNote bar = Bar();
			LongHoldCombo auto = Auto(0.5f, skip: true);
			HiddenConnectionNote hidden = Hidden(1f);
			bar.AddHoldCombo(auto);
			bar.AddConnectionNote(hidden);
			bar.SortNoteList();

			bar.AutoJudgment(Info(1.2f));

			Assert.That(auto.Result, Is.EqualTo(NoteResult.Auto));
			Assert.That(hidden.Result, Is.EqualTo(NoteResult.None), "the hidden point is never answered");
		}

		// grid-connections: two bars from 480 to 1920 ticks (0.5 s to 2 s). The left one has a visible
		// connection on 960, the right one a hidden connection on 1200; both are 8ths of the grid.
		private const string GRID_FIXTURE = "grid-connections";
		private const int GRID_POINTS_PER_BAR = 5;

		private static LongNote BarWith<T>(MusicScore score) where T : NoteBase =>
			score.NoteArray.OfType<LongNote>().Single(bar => bar.NoteList.OfType<T>().Any());

		private static LongHoldCombo AutoPointAt(LongNote bar, NoteBase note) =>
			bar.NoteList.OfType<LongHoldCombo>().SingleOrDefault(point => point.IsSkip
				&& Mathf.Abs(point.MusicScoreInfo.time - note.MusicScoreInfo.time) < 0.0005f);

		[Test]
		public void AHiddenConnectionOnTheGridKeepsItsAutoPointAndItCounts()
		{
			MusicScore score = AutoplayCompletionTests.LoadFixture(GRID_FIXTURE);
			LongNote bar = BarWith<HiddenConnectionNote>(score);
			HiddenConnectionNote hidden = bar.NoteList.OfType<HiddenConnectionNote>().Single();

			LongHoldCombo point = AutoPointAt(bar, hidden);
			Assert.That(point, Is.Not.Null, "the 8th under a hidden connection still carries a point");
			Assert.That(bar.JudgedPoints, Does.Contain(point));
			Assert.That(bar.JudgedPoints, Has.No.Member(hidden), "the hidden connection itself is not judged");
			Assert.That(bar.JudgedPoints, Has.Count.EqualTo(GRID_POINTS_PER_BAR));

			// Two heads, two ends, five points on each bar and the visible connection.
			Assert.That(LiveUtility.CalculateTotalComboCount(score), Is.EqualTo(4 + 2 * GRID_POINTS_PER_BAR + 1));
		}

		[Test]
		public void AVisibleConnectionAndTheAutoPointOnItAreJudgedAndCountedOnceEach()
		{
			MusicScore score = AutoplayCompletionTests.LoadFixture(GRID_FIXTURE);
			LongNote bar = BarWith<ConnectionNote>(score);
			ConnectionNote connection = bar.NoteList.OfType<ConnectionNote>().Single();
			LongHoldCombo point = AutoPointAt(bar, connection);
			Assert.That(point, Is.Not.Null, "the 8th under a visible connection still carries a point");
			Assert.That(bar.JudgedPoints, Does.Contain(point));
			Assert.That(bar.JudgedPoints, Does.Contain(connection));

			var bundle = Resources.Load<LiveBundleBuildData>("live/config/LiveBundleBuildData");
			using var harness = new LiveHarness();
			var scoreLogic = new ScoreLogic(bundle);
			harness.Arrange(score, new NoteBase[] { bar });
			harness.Logic.scoreLogic = scoreLogic;
			scoreLogic.Setup(null, score);
			harness.BindViews();

			Vector3 lane = LiveConfig.JudgmentPositions[(bar.LaneStart + bar.LaneEnd) / 2];
			float head = bar.MusicScoreInfo.time;
			float tail = bar.NoteList[bar.NoteList.Count - 1].MusicScoreInfo.time;
			const float FRAME = 1f / 60f;
			harness.Step(head - 0.02f, 10d + head - 0.02f);
			harness.Step(head, 10d + head, LiveHarness.Touch(1, lane, 10d + head, TouchPhase.Began));
			for (float now = head + FRAME; now < tail - FRAME * 0.5f; now += FRAME)
			{
				harness.Step(now, 10d + now, LiveHarness.Touch(1, lane, 10d + now, TouchPhase.Stationary));
			}
			harness.Step(tail, 10d + tail, LiveHarness.Touch(1, lane, 10d + tail, TouchPhase.Ended));
			for (float now = tail + FRAME; now < tail + 0.5f; now += FRAME)
			{
				harness.Step(now, 10d + now);
			}

			Assert.That(connection.Result, Is.EqualTo(NoteResult.Perfect), "the connection is judged");
			Assert.That(point.Result, Is.EqualTo(NoteResult.Perfect), "and so is the point on it");
			// Head, five points, the connection and the end: every one published once, none merged.
			int judged = 1 + GRID_POINTS_PER_BAR + 1 + 1;
			Assert.That(scoreLogic.Score.perfectCount, Is.EqualTo(judged));
			Assert.That(scoreLogic.Score.combo, Is.EqualTo(judged));
		}

		[Test]
		public void TheTotalIsEveryJudgedPointAndAutoplayScoresAMillion()
		{
			MusicScore score = AutoplayCompletionTests.LoadFixture(GRID_FIXTURE);
			var bundle = Resources.Load<LiveBundleBuildData>("live/config/LiveBundleBuildData");
			using var harness = new LiveHarness();
			var scoreLogic = new ScoreLogic(bundle);
			harness.Arrange(score, auto: true);
			harness.Logic.scoreLogic = scoreLogic;
			scoreLogic.Setup(null, score);
			harness.BindViews();

			for (float now = 0f; now < 3f; now += 1f / 60f)
			{
				harness.OnUpdate(now, 10d + now);
				harness.Logic.OnAutoInput();
			}

			Assert.That(scoreLogic.Score.totalComboCount, Is.EqualTo(LiveUtility.CalculateTotalComboCount(score)));
			Assert.That(scoreLogic.Score.autoCount, Is.EqualTo(scoreLogic.Score.totalComboCount),
				"every counted note is answered exactly once, and nothing else is");
			Assert.That(scoreLogic.Score.totalScore, Is.EqualTo(1000000));
		}
	}
}
