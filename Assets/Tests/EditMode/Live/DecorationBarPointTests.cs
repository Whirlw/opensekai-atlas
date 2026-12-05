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
    /// A point the chart marks <c>judgedOnDecoration</c> on a decorative bar is a real point, played as
    /// upstream plays a tick attached to a guide: a finger anywhere on the bar's body within ±83 ms of
    /// the point. Unmarked points on such a bar stay decoration.
    /// </summary>
    /// <remarks>
    /// decoration-bar-points (120 BPM): a decoration bar from 0.5 s (lanes 1-3) to 2 s, moving to lanes
    /// 5-7 by its marked connection at 1 s, with a marked added point at 1.5 s; an unmarked control bar
    /// from 2.5 s to 3.5 s with a connection at 3 s; a guide bar from 4 s to 5 s (lanes 1-3) with a marked
    /// connection at 4.5 s.
    /// </remarks>
    [TestFixture]
    public sealed class DecorationBarPointTests
    {
        private const string FIXTURE = "decoration-bar-points";
        private const float FRAME = 1f / 60f;
        private const double INPUT_BASE = 10d;

        private MusicScore _score;
        private LiveHarness _harness;

        [SetUp]
        public void SetUp()
        {
            LiveConfig.LoadMasterConfig();
            LiveConfig.UseLegacyJudgeTiming = false;
            _score = AutoplayCompletionTests.LoadFixture(FIXTURE);
            _harness = new LiveHarness();
        }

        [TearDown]
        public void TearDown() => _harness.Dispose();

        private LongNote BarAt(float time) => _score.NoteArray.OfType<LongNote>()
            .Single(bar => Mathf.Abs(bar.MusicScoreInfo.time - time) < 0.0005f);

        private static ConnectionNote ConnectionOf(LongNote bar) => bar.NoteList.OfType<ConnectionNote>().Single();

        private static LongHoldCombo MarkedComboOf(LongNote bar) =>
            bar.NoteList.OfType<LongHoldCombo>().Single(point => point.JudgedOnDecoration);

        private void Step(float now, params LiveTouchSample[] touches) =>
            _harness.Step(now, INPUT_BASE + now, touches);

        private static LiveTouchSample Touch(int lane, float now, TouchPhase phase) =>
            LiveHarness.Touch(1, LiveConfig.JudgmentPositions[lane], INPUT_BASE + now, phase);

        /// <summary>Steps from <paramref name="from"/> to <paramref name="until"/>, a finger on <paramref name="lane"/> between <paramref name="down"/> and <paramref name="up"/>.</summary>
        private void Play(float from, float until, int lane, float down, float up)
        {
            for (float now = from; now < until; now += FRAME)
            {
                if (now < down - FRAME * 0.5f || now > up + FRAME * 0.5f)
                {
                    Step(now);
                }
                else if (now < down + FRAME * 0.5f)
                {
                    Step(now, Touch(lane, now, TouchPhase.Began));
                }
                else if (now > up - FRAME * 0.5f)
                {
                    Step(now, Touch(lane, now, TouchPhase.Ended));
                }
                else
                {
                    Step(now, Touch(lane, now, TouchPhase.Stationary));
                }
            }
        }

        [Test]
        public void AMarkedPointIsARealPointOfTheDecorativeBar()
        {
            LongNote bar = BarAt(0.5f);
            ConnectionNote connection = ConnectionOf(bar);
            LongHoldCombo added = MarkedComboOf(bar);

            Assert.That(bar.IsDecoration, Is.True);
            foreach (HoldPointNote point in new HoldPointNote[] { connection, added })
            {
                Assert.That(point.IsDecoration, Is.False, "a marked point is not decoration");
                Assert.That(point.HasJudgment, Is.True);
                Assert.That(point.JudgesByBarContact, Is.True);
                Assert.That(bar.JudgedPoints, Does.Contain(point));
            }

            Assert.That(bar.HasBarContactPoints, Is.True);
            Assert.That(bar.NoteList.OfType<LongHoldCombo>().Where(point => !point.JudgedOnDecoration),
                Has.All.Matches<NoteBase>(point => point.IsDecoration), "the generated points stay decoration");
        }

        [Test]
        public void AnUnmarkedPointOnADecorativeBarStaysDecoration()
        {
            LongNote bar = BarAt(2.5f);
            ConnectionNote connection = ConnectionOf(bar);

            Assert.That(connection.IsDecoration, Is.True);
            Assert.That(connection.HasJudgment, Is.False);
            Assert.That(bar.JudgedPoints, Has.No.Member(connection));
            Assert.That(bar.HasBarContactPoints, Is.False);
        }

        [Test]
        public void TouchingTheBarPlaysItsMarkedPoints()
        {
            LongNote bar = BarAt(0.5f);
            _harness.Arrange(_score, new NoteBase[] { bar });

            // The body sits on lanes 5-7 from 1 s on; lane 6 is inside it at both points.
            Play(0f, 2.3f, 6, 0.95f, 1.6f);

            Assert.That(ConnectionOf(bar).Result, Is.EqualTo(NoteResult.Perfect));
            Assert.That(MarkedComboOf(bar).Result, Is.EqualTo(NoteResult.Perfect));
        }

        [Test]
        public void AMarkedPointNobodyTouchesIsMissed()
        {
            LongNote bar = BarAt(0.5f);
            _harness.Arrange(_score, new NoteBase[] { bar });

            Play(0f, 2.3f, 6, 9f, 9f);

            Assert.That(ConnectionOf(bar).Result, Is.EqualTo(NoteResult.Miss));
            Assert.That(MarkedComboOf(bar).Result, Is.EqualTo(NoteResult.Miss));
        }

        [Test]
        public void TheContactFollowsTheMovingBody()
        {
            LongNote bar = BarAt(0.5f);
            _harness.Arrange(_score, new NoteBase[] { bar });

            // Lane 2 is where the bar started; by 1 s its body has moved to lanes 5-7.
            Play(0f, 1.3f, 2, 0.9f, 1.1f);

            Assert.That(ConnectionOf(bar).Result, Is.EqualTo(NoteResult.Miss));
        }

        [Test]
        public void TouchingAGuidePlaysItsMarkedPoint()
        {
            var guide = (GuideNote)BarAt(4f);
            ConnectionNote connection = ConnectionOf(guide);
            Assert.That(connection.JudgesByBarContact, Is.True);
            _harness.Arrange(_score, new NoteBase[] { guide });

            Play(3.5f, 4.8f, 2, 4.45f, 4.55f);

            Assert.That(connection.Result, Is.EqualTo(NoteResult.Perfect));
        }

        [Test]
        public void AnEarlyContactOnlyCountsWithinTheWindow()
        {
            var guide = (GuideNote)BarAt(4f);
            _harness.Arrange(_score, new NoteBase[] { guide });

            // A touch that ends 0.15 s before the point is too early to count.
            Play(3.5f, 4.8f, 2, 4.2f, 4.35f);

            Assert.That(ConnectionOf(guide).Result, Is.EqualTo(NoteResult.Miss));
        }

        [Test]
        public void AutoplayScoresAMillionWithTheMarkedPoints()
        {
            var bundle = Resources.Load<LiveBundleBuildData>("live/config/LiveBundleBuildData");
            var scoreLogic = new ScoreLogic(bundle);
            _harness.Arrange(_score, auto: true);
            _harness.Logic.scoreLogic = scoreLogic;
            scoreLogic.Setup(null, _score);
            _harness.BindViews();

            for (float now = 0f; now < 6f; now += FRAME)
            {
                _harness.OnUpdate(now, INPUT_BASE + now);
                _harness.Logic.OnAutoInput();
            }

            // Three end keys and the three marked points; the bars themselves and every other point are decoration.
            Assert.That(LiveUtility.CalculateTotalComboCount(_score), Is.EqualTo(6));
            Assert.That(scoreLogic.Score.totalComboCount, Is.EqualTo(LiveUtility.CalculateTotalComboCount(_score)));
            Assert.That(scoreLogic.Score.autoCount, Is.EqualTo(scoreLogic.Score.totalComboCount));
            Assert.That(scoreLogic.Score.totalScore, Is.EqualTo(1000000));
        }
    }
}
