using NUnit.Framework;
using OpenSekai.Shared.Live;
using Sekai.Live;

namespace OpenSekai.Tests.EditMode.Live
{
    public sealed class NoteSpeedRatioTests
    {
        private static MusicScoreInfo Speed(float barProgress, float speedRatio)
        {
            // bar, barProgress, time, bpm, timeSignature, speedRatio, seVolume
            return new MusicScoreInfo(0, barProgress, barProgress * 2f, 120f, 4f, speedRatio, 1f);
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void ReturnAcrossTheLineStartsANewApproach(float direction)
        {
            var events = new[] { Speed(0f, -2f * direction), Speed(2f, direction) };
            // The target at 6 seconds also crosses the line at 3 seconds on the earlier pass.
            Assert.That(NoteSpeedRatio.FindApproachStart(events, Speed(3f, direction), 4f, 1f),
                Is.EqualTo(3f).Within(1e-5f));
        }

        // IF = Infinity (issue #22): stop at 8 s, run backwards from 10 s, forward again from 12 s.
        private static MusicScoreInfo[] StopAndPushBack() => new[]
        {
            Speed(0f, 1f), Speed(4f, 0f), Speed(5f, -1f), Speed(6f, 1f)
        };

        [Test]
        public void AKeyThatStopsOnTheLineHasNotCrossedIt()
        {
            // The key at 14 s comes down to the line at 8 s, waits there, is pushed back up and comes down
            // again. It never goes under the line, so all of it is drawn.
            Assert.That(NoteSpeedRatio.FindApproachStart(StopAndPushBack(), Speed(7f, 1f), 4f, 1f),
                Is.EqualTo(float.NegativeInfinity));
        }

        [Test]
        public void ARoundingHairUnderTheLineIsNotACrossing()
        {
            // IF = Infinity around 134 s: the push-back brings the key back to exactly where it stopped, but the
            // sum lands a rounding error under the line. That is still a touch, not a crossing.
            var events = new[] { Speed(0f, 1f), Speed(4f, 0f), Speed(5f, -1.0000001f), Speed(6f, 1f) };
            Assert.That(NoteSpeedRatio.FindApproachStart(events, Speed(7f, 1f), 4f, 1f),
                Is.EqualTo(float.NegativeInfinity));
        }

        [Test]
        public void AKeyPushedBackOffTheTopIsDrawnWhileItWaits()
        {
            // The key at 16 s waits 2 s above the line during the stop, is pushed off the top at 11 s and
            // comes back in at 13 s. Both passes scroll through the top edge, so both are drawn.
            Assert.That(NoteSpeedRatio.FindApproachStart(StopAndPushBack(), Speed(8f, 1f), 3f, 1f),
                Is.EqualTo(float.NegativeInfinity));
        }

        [Test]
        public void AnEarlierPassThrownOffTheScreenByAJumpIsHidden()
        {
            // DEINOS PHAINEIN: 10 ms of -100 throws the key at 11.51 s a whole second up, out of the window.
            // Its earlier pass ends in that jump, so the key appears only on its final approach.
            var events = new[] { Speed(0f, 1f), Speed(4f, -100f), Speed(4.005f, 1f) };
            Assert.That(NoteSpeedRatio.FindApproachStart(events, Speed(5.755f, 1f), 3f, 1f),
                Is.EqualTo(8.005f).Within(1e-3f));
        }

        [Test]
        public void AnEarlierPassThatAJumpPutsOnTheScreenIsDrawnFromTheJump()
        {
            // DEINOS PHAINEIN at speed 10.6: the key at 11.51 s falls through the line at 7.5 s, 10 ms of -100
            // lifts it from half a second under the line to half a second above it at 8.005 s, a slow
            // reversal pushes it out at the top at 8.51 s, and it comes back in at 10.51 s. The pass the
            // jump starts is drawn; the fall through the line before it is not.
            var events = new[] { Speed(0f, 1f), Speed(4f, -100f), Speed(4.005f, -1f), Speed(4.755f, 1f) };
            Assert.That(NoteSpeedRatio.FindApproachStart(events, Speed(5.755f, 1f), 1f, 1f),
                Is.EqualTo(8.005f).Within(1e-3f));
        }

        [Test]
        public void AnEarlierPassThatCameUpThroughTheLineIsHidden()
        {
            // Running backwards from 4 s to 12 s takes the key at 16 s up through the line at 8 s and off
            // the top at 11 s; it comes back in at 13 s. Only the final pass is drawn.
            var events = new[] { Speed(0f, 1f), Speed(2f, -1f), Speed(6f, 1f) };
            Assert.That(NoteSpeedRatio.FindApproachStart(events, Speed(8f, 1f), 3f, 1f),
                Is.EqualTo(11f).Within(1e-4f));
        }
        [Test]
        public void NoteBehindThePlayheadUsesTheFallback()
        {
            Assert.That(NoteSpeedRatio.Resolve(new[] { Speed(0f, 4f) }, 5f, 3f, 1.5f), Is.EqualTo(1.5f));
        }

        [Test]
        public void MissingSpeedEventsUseTheFallback()
        {
            Assert.That(NoteSpeedRatio.Resolve(null, 0f, 4f, 2f), Is.EqualTo(2f));
            Assert.That(NoteSpeedRatio.Resolve(new MusicScoreInfo[0], 0f, 4f, 2f), Is.EqualTo(2f));
        }

        [Test]
        public void SingleEventAppliesForTheWholeSpan()
        {
            Assert.That(NoteSpeedRatio.Resolve(new[] { Speed(0f, 2f) }, 0f, 1f, 9f), Is.EqualTo(2f));
        }

        [Test]
        public void SegmentsAreAveragedByLength()
        {
            MusicScoreInfo[] events = { Speed(0f, 1f), Speed(2f, 3f) };

            Assert.That(NoteSpeedRatio.Resolve(events, 0f, 4f, 9f), Is.EqualTo(2f).Within(1e-5f));
        }

        [Test]
        public void PlayheadInsideASegmentOnlyAveragesTheRemainder()
        {
            MusicScoreInfo[] events = { Speed(0f, 1f), Speed(2f, 3f) };

            // 1 bar of speed 1 (from 1 to 2) and 1 bar of speed 3 (from 2 to 3).
            Assert.That(NoteSpeedRatio.Resolve(events, 1f, 3f, 9f), Is.EqualTo(2f).Within(1e-5f));
        }

        [Test]
        public void NotePastTheLastEventKeepsTheLastSpeed()
        {
            Assert.That(NoteSpeedRatio.Resolve(new[] { Speed(0f, 5f) }, 0f, 10f, 1f), Is.EqualTo(5f).Within(1e-5f));
        }

        [Test]
        public void NoteOnAnEventBoundaryUsesTheSegmentBeforeIt()
        {
            MusicScoreInfo[] events = { Speed(0f, 1f), Speed(2f, 3f) };

            Assert.That(NoteSpeedRatio.Resolve(events, 0f, 2f, 9f), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void NegativeSpeedIsAveragedWithoutBeingFlipped()
        {
            Assert.That(NoteSpeedRatio.Resolve(new[] { Speed(0f, -2f) }, 0f, 1f, 1f), Is.EqualTo(-2f).Within(1e-5f));
        }

        [Test]
        public void ZeroLengthSpanFallsBack()
        {
            Assert.That(NoteSpeedRatio.Resolve(new[] { Speed(0f, 3f) }, 1f, 1f, 4f), Is.EqualTo(4f));
        }

        private static MusicScoreInfo[] ThreeSpeeds() => new[]
        {
            Speed(0f, 1f), Speed(2f, 2f), Speed(4f, 0.5f)
        };

        [TestCase(2f, 1f)]
        [TestCase(4f, 1.5f)]
        public void ThreeSegmentBoundaryUsesTheWeightedTravel(float noteProgress, float expected)
        {
            // At 2: (2 * 1) / 2 = 1; at 4: (2 * 1 + 2 * 2) / 4 = 1.5.
            Assert.That(NoteSpeedRatio.Resolve(ThreeSpeeds(), 0f, noteProgress, 9f),
                Is.EqualTo(expected).Within(1e-5f));
        }

        [Test]
        public void TravelAcrossTheSecondAndThirdSegmentsIsWeighted()
        {
            // [3,4] at 2 plus [4,6] at 0.5: (1 * 2 + 2 * 0.5) / 3 = 1.
            Assert.That(NoteSpeedRatio.Resolve(ThreeSpeeds(), 3f, 6f, 9f),
                Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void TravelWhollyInsideTheSecondSegmentUsesItsSpeed()
        {
            // [2.25,3.75] is entirely at 2: (1.5 * 2) / 1.5 = 2.
            Assert.That(NoteSpeedRatio.Resolve(ThreeSpeeds(), 2.25f, 3.75f, 9f),
                Is.EqualTo(2f).Within(1e-5f));
        }

        [Test]
        public void EmptyThreeSegmentInputUsesTheGivenFallback()
        {
            // No segment lengths exist to weight, so the supplied fallback is 9.
            Assert.That(NoteSpeedRatio.Resolve(new MusicScoreInfo[0], 2.25f, 3.75f, 9f),
                Is.EqualTo(9f));
        }
    }
}
