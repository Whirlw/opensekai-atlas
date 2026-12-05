using System;
using Sekai.Live;
using UnityEngine;

namespace OpenSekai.Shared.Live
{
    /// <summary>
    /// Average scroll speed a note travels through between the current frame and its own position.
    /// Speed events split the chart into segments, so the answer is the length-weighted average of
    /// the segment speeds inside [currentProgress, noteProgress].
    /// </summary>
    /// <remarks>
    /// Extracted from <c>LiveLogic.CalcNoteSpeedRatio</c> so the segment walk can be tested without a
    /// live session. The behaviour, including every fallback, is intended to be identical: when the
    /// note is at or behind the playhead, when the chart carries no speed events, and when the span is
    /// zero, the frame's own speed ratio is returned.
    /// </remarks>
    public static class NoteSpeedRatio
    {
        /// <summary>
        /// An edge the key goes through faster than this - the whole display window in under 50 ms - is
        /// a jump, not scrolling: a spike such as DEINOS PHAINEIN's 10 ms of -325 moves keys three
        /// windows in one frame.
        /// </summary>
        internal const double JUMP_SECONDS = 0.05;

        // Seconds of travel below which a key counts as sitting on the line.
        private const double LINE_EPSILON = 1e-6;

        private enum Zone { Line, Above, Below, OffTop, OffBottom }

        private enum Pass { Final, Gap, Earlier }

        /// <summary>
        /// The time from which a key may be drawn in a chart that reverses its scroll. Before it the key
        /// is hidden whatever its progress says.
        /// </summary>
        /// <remarks>
        /// A reversal can put a key on screen more than once. The walk goes back from the hit through the
        /// same travel the view draws (the window over the bar-weighted average speed, see
        /// <see cref="Resolve"/>), one pass at a time:
        /// <list type="bullet">
        /// <item>The pass that ends at the hit is always drawn.</item>
        /// <item>An earlier pass is drawn when the key scrolls in at the top and back out at the top at a
        /// speed the eye can follow - a chart stopping its notes and pushing them back up, which the
        /// Community build draws (IF = Infinity, issue #22). A key that comes down to the line and stops
        /// there has touched the line, not crossed it.</item>
        /// <item>Nothing before a crossing of the line is drawn, and nothing before a pass that leaves the
        /// screen in a jump (<see cref="JUMP_SECONDS"/>). Those passes read as keys that are not in the
        /// chart: DEINOS PHAINEIN bars 32-42 showed keys falling through the line seconds early and
        /// vanishing when its -325 spike threw them off the screen.</item>
        /// <item>A jump that puts a key on the screen starts a pass, drawn from the jump whatever came
        /// before it. The same spike lands keys just above the line and its slow reversal pushes them
        /// back out at the top; the Community build draws them, and hiding all but the three that stay
        /// on screen left a gap in the stream.</item>
        /// </list>
        /// The answer does not stop at the first off-screen stretch: it used to, which hid the stopped
        /// keys of IF = Infinity and drew them only once they came back in, from the top or in mid-air.
        /// </remarks>
        internal static float FindApproachStart(MusicScoreInfo[] events, MusicScoreInfo target,
            float displayWindow, float noteSpeed)
        {
            if (events == null || events.Length == 0 || noteSpeed == 0f || !(displayWindow > 0f))
                return float.NegativeInfinity;

            int lo = 0, hi = events.Length;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (events[mid].time < target.time) lo = mid + 1;
                else hi = mid;
            }

            double window = displayWindow;
            double targetBar = (double)target.bar + target.barProgress;
            double endBar = targetBar, endTime = target.time, distance = 0d, endTravel = 0d;
            var walk = new ApproachWalk();
            for (int i = lo - 1; i >= 0; i--)
            {
                var start = events[i];
                double startBar = (double)start.bar + start.barProgress;
                distance += (endBar - startBar) * start.speedRatio;
                // The travel the view draws at this instant: bar-weighted speed times seconds to the hit,
                // signed (negative is under the line).
                double bars = targetBar - startBar;
                double startTravel = bars > 0d ? distance / bars * (target.time - start.time) * noteSpeed : 0d;
                double span = endTime - start.time;
                if (span > 0d)
                {
                    bool jump = Math.Abs(endTravel - startTravel) * JUMP_SECONDS > window * span;
                    double step = startTravel > endTravel ? 2d * LINE_EPSILON : startTravel < endTravel ? -2d * LINE_EPSILON : 0d;
                    // A key on the line leaves it towards wherever the segment takes it; asking a point a
                    // hair away instead would read rounding noise at a stop as a crossing.
                    Zone leaving = ZoneOf(endTravel, window) != Zone.Line ? ZoneOf(endTravel + step, window)
                        : startTravel > LINE_EPSILON ? Zone.Above
                        : startTravel < -LINE_EPSILON ? Zone.Below
                        : Zone.Line;
                    // Zones in walking order: just before the segment's end, at each threshold the travel
                    // strictly crosses inside it, then at its start.
                    if (walk.Enter(leaving, endTime, jump, out double found)
                        || CrossInside(ref walk, endTravel, startTravel, endTime, start.time, step, window, jump, out found))
                    {
                        return (float)found;
                    }
                    if (walk.Enter(ZoneOf(startTravel, window), start.time, jump, out found))
                        return (float)found;
                }

                endBar = startBar;
                endTime = start.time;
                endTravel = startTravel;
            }
            return float.NegativeInfinity;
        }

        private static bool CrossInside(ref ApproachWalk walk, double endTravel, double startTravel, double endTime,
            double startTime, double step, double window, bool jump, out double found)
        {
            // The travel is linear inside a segment, so the thresholds are met in order of value.
            double first = step < 0d ? window : -window, last = -first;
            return Cross(ref walk, first, endTravel, startTravel, endTime, startTime, step, window, jump, out found)
                || Cross(ref walk, 0d, endTravel, startTravel, endTime, startTime, step, window, jump, out found)
                || Cross(ref walk, last, endTravel, startTravel, endTime, startTime, step, window, jump, out found);
        }

        private static bool Cross(ref ApproachWalk walk, double threshold, double endTravel, double startTravel,
            double endTime, double startTime, double step, double window, bool jump, out double found)
        {
            found = double.NegativeInfinity;
            if ((endTravel - threshold) * (startTravel - threshold) >= 0d)
                return false;
            // A key that only reaches the line, give or take rounding, touches it; it does not cross it.
            if (threshold == 0d && (Math.Abs(endTravel) <= LINE_EPSILON || Math.Abs(startTravel) <= LINE_EPSILON))
                return false;
            double u = (threshold - endTravel) / (startTravel - endTravel);
            return walk.Enter(ZoneOf(threshold + step, window), endTime + (startTime - endTime) * u, jump, out found);
        }

        private static Zone ZoneOf(double travel, double window) =>
            travel >= window ? Zone.OffTop
            : travel <= -window ? Zone.OffBottom
            : travel > LINE_EPSILON ? Zone.Above
            : travel < -LINE_EPSILON ? Zone.Below
            : Zone.Line;

        /// <summary>Where the backward walk is: which zone the key is in, and which pass it is on.</summary>
        private struct ApproachWalk
        {
            private Zone _zone;
            private Pass _pass;
            private int _side;
            private double _passEnd;

            /// <summary>
            /// Moves the walk into the zone the key was in just before <paramref name="at"/>. True when that
            /// decides the answer, in <paramref name="found"/>.
            /// </summary>
            internal bool Enter(Zone next, double at, bool jump, out double found)
            {
                found = double.NegativeInfinity;
                if (next == _zone)
                    return false;
                _zone = next;
                int side = next == Zone.Above ? 1 : next == Zone.Below ? -1 : 0;
                bool onScreen = next is Zone.Line or Zone.Above or Zone.Below;
                switch (_pass)
                {
                    case Pass.Final:
                        if (onScreen)
                        {
                            if (side != 0 && _side != 0 && side != _side)
                            {
                                found = at; // the key crossed the line here
                                return true;
                            }
                            if (side != 0) _side = side;
                            return false;
                        }
                        if (jump)
                        {
                            found = at; // the final pass came on screen in a jump
                            return true;
                        }
                        _pass = Pass.Gap;
                        return false;
                    case Pass.Gap:
                        if (next == Zone.Above)
                        {
                            if (jump)
                            {
                                found = at; // an earlier pass left the screen in a jump
                                return true;
                            }
                            _pass = Pass.Earlier;
                            _passEnd = at;
                            _side = 1;
                            return false;
                        }
                        if (onScreen)
                        {
                            found = at; // an earlier pass under the line
                            return true;
                        }
                        return false;
                    default:
                        if (jump && next is Zone.OffTop or Zone.Below or Zone.OffBottom)
                        {
                            found = at; // a jump put this pass on the screen: it is drawn from the jump
                            return true;
                        }
                        if (next == Zone.OffTop)
                        {
                            _pass = Pass.Gap;
                            return false;
                        }
                        if (next is Zone.Below or Zone.OffBottom)
                        {
                            found = _passEnd; // it came up through the line
                            return true;
                        }
                        return false;
                }
            }
        }

        /// <summary>
        /// Length-weighted average of the speed events between the current playhead and the note.
        /// </summary>
        /// <param name="scoreInfos">Speed events in chart order; may be null or empty.</param>
        /// <param name="currentProgress">Playhead position in bars (bar + barProgress).</param>
        /// <param name="noteProgress">Note position in bars.</param>
        /// <param name="fallbackSpeedRatio">Speed ratio to use when no averaging applies.</param>
        public static float Resolve(MusicScoreInfo[] scoreInfos, float currentProgress, float noteProgress, float fallbackSpeedRatio)
        {
            if (noteProgress <= currentProgress)
            {
                return fallbackSpeedRatio;
            }

            if (scoreInfos == null || scoreInfos.Length == 0)
            {
                return fallbackSpeedRatio;
            }

            float accumulated = 0f;
            bool hasRange = false;
            float previousProgress = scoreInfos[0].bar + scoreInfos[0].barProgress;
            float previousSpeedRatio = scoreInfos[0].speedRatio;

            for (int i = 0; i <= scoreInfos.Length; i++)
            {
                float segmentProgress = i < scoreInfos.Length
                    ? scoreInfos[i].bar + scoreInfos[i].barProgress
                    : noteProgress;
                float segmentSpeedRatio = i < scoreInfos.Length ? scoreInfos[i].speedRatio : previousSpeedRatio;

                if (segmentProgress >= currentProgress)
                {
                    if (hasRange)
                    {
                        if (segmentProgress > noteProgress)
                        {
                            accumulated += (noteProgress - previousProgress) * previousSpeedRatio;
                            break;
                        }

                        accumulated += (segmentProgress - previousProgress) * previousSpeedRatio;
                    }
                    else if (i > 0)
                    {
                        if (segmentProgress > noteProgress)
                        {
                            // The note sits inside the segment that starts at scoreInfos[i - 1]: the walk never
                            // opened a range, but the span is non-zero, so it must still be covered at that
                            // segment's speed instead of falling back to the frame's own ratio.
                            accumulated += (noteProgress - currentProgress) * scoreInfos[i - 1].speedRatio;
                            hasRange = true;
                            break;
                        }

                        accumulated += (segmentProgress - currentProgress) * scoreInfos[i - 1].speedRatio;
                    }
                    else
                    {
                        accumulated += segmentProgress - currentProgress;
                    }

                    hasRange = true;
                }

                if (segmentProgress >= noteProgress)
                {
                    break;
                }

                previousProgress = segmentProgress;
                previousSpeedRatio = segmentSpeedRatio;
            }

            if (!hasRange)
            {
                return previousSpeedRatio;
            }

            float range = noteProgress - currentProgress;
            return Mathf.Approximately(range, 0f) ? fallbackSpeedRatio : accumulated / range;
        }
    }
}
