using NUnit.Framework;
using Sekai;
using Sekai.Live;

namespace OpenSekai.Tests.EditMode.Live
{
    /// <summary>
    /// The loop a held bar plays. Like the original game, a bar plays the hold loop whatever its start:
    /// one that starts with a friction note used to play the trace loop, and one whose start is hidden
    /// played nothing.
    /// </summary>
    public sealed class HoldLoopCueTests
    {
        private static MusicScoreInfo Info => new MusicScoreInfo(0, 0f, 0f, 120, 4, 1, 1);

        [TestCase(NoteType.Default, LiveSoundDefine.SE_LIVE_LONG)]
        [TestCase(NoteType.Critical, LiveSoundDefine.SE_LIVE_LONG_CRITICAL)]
        public void EveryBarPlaysTheHoldLoop(NoteType type, string cue)
        {
            Assert.That(LongTapEffectView.HoldCueName(
                new LongNote(Info, 1, 4, 5, NoteCategory.Long, type, 1f, 0f)), Is.EqualTo(cue));
            Assert.That(LongTapEffectView.HoldCueName(
                new FrictionLongNote(Info, 2, 4, 5, NoteCategory.FrictionLong, type, 0f, 1f)), Is.EqualTo(cue));
            Assert.That(LongTapEffectView.HoldCueName(
                new FrictionHideLongNote(Info, 3, 4, 5, NoteCategory.FrictionHideLong, type, 0f, 1f)), Is.EqualTo(cue));
        }
    }
}
