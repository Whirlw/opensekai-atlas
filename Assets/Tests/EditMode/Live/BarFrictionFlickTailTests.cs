using NUnit.Framework;
using Sekai;
using Sekai.Core.Live;
using Sekai.Live;
using UnityEngine;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace OpenSekai.Tests.EditMode.Live
{
    /// <summary>
    /// A bar that ends in a friction flick, held or decorative, through the real OnUpdate / OnInput loop.
    /// The original game grades this end by the mechanism of a flick end (FlickTailJudge): no press, an
    /// early swipe recorded and graded 50 ms after the finger leaves (or at the end time). Its window is
    /// a friction flick's own: Perfect from 108.3 ms early to 125 ms late, Great for a swipe the wrong
    /// way instead of running out as a Miss, nothing else.
    /// </summary>
    [TestFixture]
    public sealed class BarFrictionFlickTailTests
    {
        private const float FRAME = 1f / 60f;
        private const double INPUT_BASE = 10d;
        // Any movement is a swipe: the editor's frame time would otherwise decide whether one counts.
        private const float FLICK_PIXELS = 0f;

        private LiveHarness _harness;

        [SetUp]
        public void SetUp()
        {
            LiveConfig.LoadMasterConfig();
            LiveConfig.UseLegacyJudgeTiming = false;
            _harness = new LiveHarness();
        }

        [TearDown]
        public void TearDown() => _harness.Dispose();

        private static MusicScoreInfo Info(float time) => new MusicScoreInfo(0, time / 2, time, 120, 4, 1, 1);

        private static Vector3 Position =>
            Vector3.Lerp(LiveConfig.JudgmentPositions[4], LiveConfig.JudgmentPositions[5], 0.5f);

        private void Step(float now, params LiveTouchSample[] touches) => _harness.Step(now, INPUT_BASE + now, touches);

        private static readonly Vector2 _screen = new Vector2(800f, 600f);

        // The harness derives a touch's delta from its screen positions, so a swipe moves the screen point.
        private static LiveTouchSample Sample(TouchPhase phase, float now, Vector2 screenOffset = default) =>
            new LiveTouchSample(1, _screen + screenOffset, Position, INPUT_BASE + now, phase, Vector2.zero);

        private FrictionFlickNote ArrangeBar(NoteDirection direction, bool decorative = false)
        {
            var bar = new LongNote(Info(0.5f), 10, 4, 5, NoteCategory.Long, NoteType.Default, 1f, 0f);
            if (decorative) bar.SetDecoration(true);
            var tail = new FrictionFlickNote(Info(1f), 11, 4, 5, NoteCategory.FrictionFlick, 1f,
                NoteType.Default, direction, FLICK_PIXELS, 0f);
            bar.AddNoteListAndSetupChildNote(tail);
            _harness.Arrange(new MusicScore(new[] { bar.MusicScoreInfo }, System.Array.Empty<EventBase>(), new NoteBase[] { bar }));
            return tail;
        }

        private static Vector2 SwipeFor(NoteDirection direction, bool reverse)
        {
            Vector2 swipe = direction switch
            {
                NoteDirection.Left => new Vector2(-120f, 30f),
                NoteDirection.Right => new Vector2(120f, 30f),
                _ => new Vector2(0f, 120f),
            };
            return reverse ? -swipe : swipe;
        }

        /// <summary>A finger lands at 0.5 s (the held bar's head) and rests until just before <paramref name="end"/>.</summary>
        private void HoldUntil(float end)
        {
            for (float now = 0f; now < 0.5f - FRAME * 0.5f; now += FRAME) Step(now);
            Step(0.5f, Sample(TouchPhase.Began, 0.5f));
            for (float now = 0.5f + FRAME; now < end - FRAME * 0.5f; now += FRAME)
                Step(now, Sample(TouchPhase.Stationary, now));
        }

        [TestCase(NoteDirection.Default, false, true, NoteResult.Perfect)]
        [TestCase(NoteDirection.Left, false, true, NoteResult.Perfect)]
        [TestCase(NoteDirection.Right, false, true, NoteResult.Perfect)]
        [TestCase(NoteDirection.Default, false, false, NoteResult.Perfect)]
        [TestCase(NoteDirection.Left, false, false, NoteResult.Perfect)]
        [TestCase(NoteDirection.Right, false, false, NoteResult.Perfect)]
        [TestCase(NoteDirection.Left, true, true, NoteResult.Great)]
        [TestCase(NoteDirection.Right, true, true, NoteResult.Great)]
        [TestCase(NoteDirection.Left, true, false, NoteResult.Great)]
        [TestCase(NoteDirection.Right, true, false, NoteResult.Great)]
        public void TheHoldingFingerSwipesTheEnd(NoteDirection direction, bool reverse, bool lift, NoteResult expected)
        {
            FrictionFlickNote tail = ArrangeBar(direction);
            HoldUntil(1f);

            Vector2 swipe = SwipeFor(direction, reverse);
            Step(1f, Sample(TouchPhase.Moved, 1f, swipe));
            Step(1f + FRAME, Sample(TouchPhase.Moved, 1f + FRAME, swipe * 2));
            if (lift) Step(1f + 2 * FRAME, Sample(TouchPhase.Ended, 1f + 2 * FRAME, swipe * 2));
            else Step(1f + 2 * FRAME, Sample(TouchPhase.Stationary, 1f + 2 * FRAME, swipe * 2));
            for (float now = 1f + 3 * FRAME; now < 1.4f; now += FRAME)
                Step(now, lift ? System.Array.Empty<LiveTouchSample>() : new[] { Sample(TouchPhase.Stationary, now, swipe * 2) });

            // A swipe the wrong way is still a swipe: graded down to Great, never left to run out as a Miss.
            Assert.That(tail.Result, Is.EqualTo(expected));
        }

        [TestCase(false, NoteDirection.Left)]
        [TestCase(true, NoteDirection.Left)]
        [TestCase(false, NoteDirection.Default)]
        [TestCase(true, NoteDirection.Default)]
        public void TheEndIsAFlickTailOnTheFrictionFlickWindow(bool decorative, NoteDirection direction)
        {
            FrictionFlickNote tail = ArrangeBar(direction, decorative);

            Assert.That(tail.JudgesAsFlickTail, Is.True);
            Assert.That(LiveUtility.GetINoteToJudgeFrameType(tail), Is.EqualTo(JudgeFrameType.Friction_Flick));
        }

        [TestCase(false, NoteDirection.Left)]
        [TestCase(true, NoteDirection.Left)]
        [TestCase(false, NoteDirection.Default)]
        [TestCase(true, NoteDirection.Default)]
        public void AFingerThatNeverHeldTheBarSwipesTheEnd(bool decorative, NoteDirection direction)
        {
            FrictionFlickNote tail = ArrangeBar(direction, decorative);
            for (float now = 0f; now < 0.97f; now += FRAME) Step(now);

            // No press: a finger that lands just before the end and swipes is enough, like a flick end.
            Step(0.97f, Sample(TouchPhase.Began, 0.97f));
            Step(1f, Sample(TouchPhase.Moved, 1f, SwipeFor(direction, false)));
            for (float now = 1f + FRAME; now < 1.2f; now += FRAME)
                Step(now, Sample(TouchPhase.Stationary, now, SwipeFor(direction, false)));

            Assert.That(tail.Result, Is.EqualTo(NoteResult.Perfect));
        }

        [TestCase(false, NoteDirection.Left)]
        [TestCase(true, NoteDirection.Left)]
        [TestCase(false, NoteDirection.Default)]
        [TestCase(true, NoteDirection.Default)]
        public void AnEarlySwipeThatKeepsHoldingIsGradedAtTheEnd(bool decorative, NoteDirection direction)
        {
            FrictionFlickNote tail = ArrangeBar(direction, decorative);
            Vector2 swipe = SwipeFor(direction, false);
            HoldUntil(0.9f);

            // Recorded 100 ms early; held on, it is graded at the end itself.
            Step(0.9f, Sample(TouchPhase.Moved, 0.9f, swipe));
            float now = 0.9f + FRAME;
            for (; now < 1f - FRAME * 0.5f; now += FRAME)
            {
                Step(now, Sample(TouchPhase.Stationary, now, swipe));
                Assert.That(tail.State, Is.Not.EqualTo(NoteState.Done), $"graded before the end at {now:F3}");
            }

            for (; now < 1.2f; now += FRAME) Step(now, Sample(TouchPhase.Stationary, now, swipe));

            Assert.That(tail.Result, Is.EqualTo(NoteResult.Perfect));
        }

        [TestCase(false, NoteDirection.Left)]
        [TestCase(true, NoteDirection.Left)]
        [TestCase(false, NoteDirection.Default)]
        [TestCase(true, NoteDirection.Default)]
        public void AnEarlySwipeThatLiftsIsGradedFiftyMillisecondsLater(bool decorative, NoteDirection direction)
        {
            FrictionFlickNote tail = ArrangeBar(direction, decorative);
            Vector2 swipe = SwipeFor(direction, false);
            HoldUntil(0.9f);

            Step(0.9f, Sample(TouchPhase.Moved, 0.9f, swipe));
            float liftAt = 0.9f + FRAME;
            Step(liftAt, Sample(TouchPhase.Ended, liftAt, swipe));

            float now = liftAt + FRAME;
            for (; now < liftAt + FlickTailJudge.ReleaseDelaySeconds - 1e-3f; now += FRAME)
            {
                Step(now);
                Assert.That(tail.State, Is.Not.EqualTo(NoteState.Done), $"graded before the delay at {now:F3}");
            }

            // Lift + 50 ms lands on this frame; float rounding may leave it to the next one.
            Step(now);
            Step(now + FRAME);
            Assert.That(tail.State, Is.EqualTo(NoteState.Done), "due 50 ms after the lift");
            Assert.That(tail.Result, Is.EqualTo(NoteResult.Perfect));
        }

        /// <summary>A friction flick's own window: Perfect from 108.3 ms early to 125 ms late, nothing outside.</summary>
        [TestCase(false, -0.100f, NoteResult.Perfect)]
        [TestCase(false, -0.115f, NoteResult.Miss)]
        [TestCase(false, 0.120f, NoteResult.Perfect)]
        [TestCase(false, 0.130f, NoteResult.Miss)]
        [TestCase(true, -0.100f, NoteResult.Perfect)]
        [TestCase(true, -0.115f, NoteResult.Miss)]
        [TestCase(true, 0.120f, NoteResult.Perfect)]
        [TestCase(true, 0.130f, NoteResult.Miss)]
        [TestCase(false, -0.100f, NoteResult.Perfect, NoteDirection.Default)]
        [TestCase(false, -0.115f, NoteResult.Miss, NoteDirection.Default)]
        [TestCase(false, 0.120f, NoteResult.Perfect, NoteDirection.Default)]
        [TestCase(false, 0.130f, NoteResult.Miss, NoteDirection.Default)]
        public void TheSwipeIsGradedOnTheFrictionFlickWindow(bool decorative, float offset, NoteResult expected, NoteDirection direction = NoteDirection.Left)
        {
            FrictionFlickNote tail = ArrangeBar(direction, decorative);
            Vector2 swipe = SwipeFor(direction, false);
            float swipeAt = 1f + offset;
            float landAt = swipeAt - 2 * FRAME;
            for (float now = 0f; now < landAt - FRAME * 0.5f; now += FRAME) Step(now);
            Step(landAt, Sample(TouchPhase.Began, landAt));
            Step(landAt + FRAME, Sample(TouchPhase.Stationary, landAt + FRAME));
            Step(swipeAt, Sample(TouchPhase.Moved, swipeAt, swipe));
            for (float now = swipeAt + FRAME; now < 1.4f; now += FRAME)
                Step(now, Sample(TouchPhase.Stationary, now, swipe));

            Assert.That(tail.Result, Is.EqualTo(expected));
        }
    }
}
