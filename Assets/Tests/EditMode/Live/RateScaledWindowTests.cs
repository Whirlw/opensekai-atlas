using NUnit.Framework;
using OpenSekai.Shared.Live;
using Sekai.Live;

namespace OpenSekai.Tests.EditMode.Live
{
	/// <summary>
	/// At a song rate other than 1× (段位变速, practice with 判定跟随倍速 off) every window is the same in real
	/// time, so on the music clock it stretches with the rate - release and tail windows included, not only
	/// the press windows (code review 2026-12-02 S1).
	/// </summary>
	public sealed class RateScaledWindowTests
	{
		private float _previousScale;

		[SetUp]
		public void SetUp() => _previousScale = LiveConfig.PracticeWindowScale;

		[TearDown]
		public void TearDown() => LiveConfig.PracticeWindowScale = _previousScale;

		[Test]
		public void ReleaseWindowStretchesWithTheRate()
		{
			LiveConfig.PracticeWindowScale = 1f;
			Assert.That(LongEndJudgement.IsPast(0.15f), Is.True);
			Assert.That(LongEndJudgement.Evaluate(0.09f), Is.EqualTo(NoteResult.Great));

			LiveConfig.PracticeWindowScale = 1.5f;
			Assert.That(LongEndJudgement.IsPast(0.15f), Is.False, "141.7 ms real time is 212.5 ms of music at 1.5×");
			Assert.That(LongEndJudgement.Accepts(0.21f), Is.True);
			Assert.That(LongEndJudgement.IsPast(0.22f), Is.True);
			Assert.That(LongEndJudgement.Evaluate(0.09f), Is.EqualTo(NoteResult.Perfect), "90 ms of music is 60 ms real time");
			Assert.That(LongEndJudgement.EarlyGoodSeconds, Is.EqualTo(0.1875f).Within(1e-5f));
		}

		[Test]
		public void SlowRateNarrowsTheReleaseWindow()
		{
			LiveConfig.PracticeWindowScale = 0.5f;
			Assert.That(LongEndJudgement.IsPast(0.08f), Is.True, "141.7 ms real time is 70.85 ms of music at 0.5×");
			Assert.That(LongEndJudgement.Evaluate(-0.05f), Is.EqualTo(NoteResult.Great));
		}

		[Test]
		public void BodyCrossingTimeStretchesWithTheRate()
		{
			LiveConfig.PracticeWindowScale = 1.5f;
			Assert.That(LiveConfig.ScaledJudgeTime, Is.EqualTo(LiveConfig.JudgeTime * 1.5f).Within(1e-6f));
		}
	}
}
