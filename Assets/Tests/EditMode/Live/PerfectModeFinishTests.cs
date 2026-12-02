using System;
using NUnit.Framework;
using Sekai;
using Sekai.Core.Live;
using Sekai.Live;

namespace OpenSekai.Tests.EditMode.Live
{
	/// <summary>
	/// 完美 mode: the walk settles the last point (here a note that times out) below PERFECT on the frame the
	/// notes run out. The run must not finish as cleared; the controller restarts it after the frame
	/// (code review 2026-12-02 I1).
	/// </summary>
	public sealed class PerfectModeFinishTests
	{
		private const int LANE = 4;
		private LiveHarness _harness;

		[SetUp]
		public void SetUp() => _harness = new LiveHarness();

		[TearDown]
		public void TearDown() => _harness.Dispose();

		[TestCase(true, 0)]
		[TestCase(false, 3)]
		public void ALastMissSettledByTheWalkDoesNotFinishAPerfectRun(bool perfectMode, int expectedResult)
		{
			var info = new MusicScoreInfo(0, 0f, 0f, 120f, 4f, 1f, 1f);
			var note = new NormalNote(info, 1, LANE, LANE, NoteCategory.Normal, 1f, NoteType.Default, 0f);
			var score = new MusicScore(new[] { info }, Array.Empty<EventBase>(), new NoteBase[] { note });
			_harness.Arrange(score);
			// Only the boot data is set this way: scanning and judging still run through OnUpdate / OnInput.
			typeof(LiveSessionState).GetProperty(nameof(LiveSessionState.BootData),
					System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
				.SetValue(_harness.Logic.Session, new FreeLiveBootData(0, "master", 0) { Perfect = perfectMode });
			_harness.BindViews();

			for (float now = -0.5f; now < 1f && !_harness.Logic.IsNotesAllFinished; now += 1f / 60f)
				_harness.Step(now, 10d + now);

			Assert.That(note.Result, Is.EqualTo(NoteResult.Miss));
			Assert.That(_harness.Logic.IsNotesAllFinished, Is.True);
			Assert.That(_harness.Logic.Session.PerfectBroken, Is.EqualTo(perfectMode));
			Assert.That(_harness.Logic.Result, Is.EqualTo(expectedResult));
		}
	}
}
