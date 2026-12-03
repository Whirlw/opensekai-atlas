using Sekai.Live;

namespace OpenSekai.Shared.Live
{
    /// <summary>
    /// The grade a long note's end point gets from how early or late the finger was lifted.
    ///
    /// The end point has its own table (milliseconds): it is generous early and slightly less
    /// generous late, and it has no "bad" band at all - a release inside the outer window always
    /// scores at least good. Reusing the head's symmetric window here was wrong: the end is graded,
    /// not just accepted or rejected.
    /// </summary>
    public static class LongEndJudgement
    {
        // Early side: perfect 58.3 ms, great 108.3 ms, good 125 ms.
        public const float EARLY_PERFECT_MS = 58.3f;
        public const float EARLY_GREAT_MS = 108.3f;
        public const float EARLY_GOOD_MS = 125f;

        // Late side: perfect 66.7 ms, great 133.3 ms, good 141.7 ms.
        public const float LATE_PERFECT_MS = 66.7f;
        public const float LATE_GREAT_MS = 133.3f;
        public const float LATE_GOOD_MS = 141.7f;

        /// <summary>The early edge of the window on the music clock, 125 ms at 1×.</summary>
        public static float EarlyGoodSeconds => EARLY_GOOD_MS / 1000f * LiveConfig.PracticeWindowScale;

        /// <summary>The late edge of the window on the music clock, 141.7 ms at 1×.</summary>
        public static float LateGoodSeconds => LATE_GOOD_MS / 1000f * LiveConfig.PracticeWindowScale;

        public static bool Accepts(float offsetSeconds)
        {
            float ms = RealMilliseconds(offsetSeconds);
            return ms >= -EARLY_GOOD_MS && ms <= LATE_GOOD_MS;
        }

        /// <summary>Whether a release at this offset lands in the Perfect band.</summary>
        public static bool IsPerfect(float offsetSeconds)
        {
            float ms = RealMilliseconds(offsetSeconds);
            return ms >= -EARLY_PERFECT_MS && ms <= LATE_PERFECT_MS;
        }

        public static bool IsPast(float offsetSeconds) => RealMilliseconds(offsetSeconds) > LATE_GOOD_MS;

        /// <summary>
        /// The offset on the music clock turned into milliseconds of real time. The table is in real time, so
        /// at a song rate other than 1× (段位变速, practice with 判定跟随倍速 off) it stretches with the rate
        /// exactly like the press windows in <see cref="LiveConfig.GetJudgeWindow"/>.
        /// </summary>
        private static float RealMilliseconds(float offsetSeconds) => offsetSeconds * 1000f / LiveConfig.PracticeWindowScale;

        public static (NoteResult result, NoteResultDescription description) EvaluateHit(float offsetSeconds)
        {
            var result = Evaluate(offsetSeconds);
            if (result is NoteResult.Great or NoteResult.Good)
                return (result, offsetSeconds < 0f ? NoteResultDescription.Fast : NoteResultDescription.Late);
            return (result, NoteResultDescription.None);
        }

        /// <summary>
        /// Grades a release at <paramref name="offsetSeconds"/> (negative = early). Returns null-ish
        /// <see cref="NoteResult.None"/> when the release is outside both windows.
        /// </summary>
        public static NoteResult Evaluate(float offsetSeconds)
        {
            if (!Accepts(offsetSeconds))
            {
                return NoteResult.None;
            }

            float ms = RealMilliseconds(offsetSeconds);
            bool early = ms < 0f;
            float magnitude = early ? -ms : ms;

            if (early)
            {
                if (magnitude <= EARLY_PERFECT_MS) return NoteResult.Perfect;
                if (magnitude <= EARLY_GREAT_MS) return NoteResult.Great;
                return NoteResult.Good;
            }

            if (magnitude <= LATE_PERFECT_MS) return NoteResult.Perfect;
            if (magnitude <= LATE_GREAT_MS) return NoteResult.Great;
            return NoteResult.Good;
        }
    }
}
