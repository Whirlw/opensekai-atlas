using NUnit.Framework;
using OpenSekai.Shared.Scoring;

namespace OpenSekai.Tests.Core
{
    public sealed class HitTimingTests
    {
        private static HitTimingSummary Summary(params float[] offsets)
        {
            var log = new HitTimingLog();
            log.Reset(2);
            foreach (float offset in offsets) log.Add(offset, 0);
            return log.Summarize(8f);
        }

        [Test]
        public void TheOnTimeBandIsNeitherEarlyNorLate()
        {
            HitTimingSummary summary = Summary(-20f, -8f, 0f, 8f, 8.5f, 30f);

            Assert.That(summary.Count, Is.EqualTo(6));
            Assert.That(summary.Early, Is.EqualTo(1));
            Assert.That(summary.Late, Is.EqualTo(2));
            Assert.That(summary.LargestMs, Is.EqualTo(30f));
        }

        [Test]
        public void MeanAndSpreadDescribeTheLean()
        {
            HitTimingSummary summary = Summary(10f, 20f, 30f, 40f);

            Assert.That(summary.Mean, Is.EqualTo(25f).Within(1e-4f));
            Assert.That(summary.StandardDeviation, Is.EqualTo(11.1803f).Within(1e-3f));
        }

        [Test]
        public void ARunWithoutHitsIsEmpty()
        {
            HitTimingSummary summary = new HitTimingLog().Summarize(8f);

            Assert.That(summary.IsEmpty, Is.True);
            Assert.That(summary.Mean, Is.Zero);
            Assert.That(summary.StandardDeviation, Is.Zero);
            Assert.That(HitTimingSummary.Empty.IsEmpty, Is.True);
        }

        [Test]
        public void TheLogGrowsPastItsFirstSizeAndAResetForgetsIt()
        {
            var log = new HitTimingLog();
            log.Reset(1);
            for (int i = 0; i < 100; i++) log.Add(i, 1);
            Assert.That(log.Summarize(0f).Count, Is.EqualTo(100));

            log.Reset(10);
            Assert.That(log.Count, Is.Zero);
            Assert.That(log.Summarize(0f).IsEmpty, Is.True);
        }

        [Test]
        public void TheFarthestHitLandsInTheEndBin()
        {
            foreach (float largest in new[] { 72f, 75.9f, 76f, 79.9f })
            {
                HitTimingSummary summary = Summary(0f, largest);
                int half = summary.HalfBins(8f, 0, 100);
                var counts = new int[half * 2 + 1];
                summary.Fill(8f, counts, new int[counts.Length]);
                Assert.That(counts[counts.Length - 1], Is.EqualTo(1), $"{largest} ms with {half} bins a side");
            }

            Assert.That(Summary(1f).HalfBins(8f, 6, 18), Is.EqualTo(6), "a tight run still shows some room");
            Assert.That(Summary(400f).HalfBins(8f, 6, 18), Is.EqualTo(18), "an outlier does not spread the chart forever");
        }

        [Test]
        public void BinsCountTheirHitsAndTakeTheirMostCommonGrade()
        {
            var log = new HitTimingLog();
            log.Reset(8);
            log.Add(-3f, 0);
            log.Add(3.9f, 0);
            log.Add(4f, 0);
            log.Add(5f, 1);
            log.Add(6f, 1);
            log.Add(-500f, 3);
            HitTimingSummary summary = log.Summarize(8f);
            var counts = new int[5];
            var grades = new int[5];

            summary.Fill(8f, counts, grades);

            Assert.That(counts, Is.EqualTo(new[] { 1, 0, 2, 3, 0 }), "-16, -8, 0, +8, +16; a hit past the end is in the end bin");
            Assert.That(grades, Is.EqualTo(new[] { 3, 0, 0, 1, 0 }));
        }
    }
}
