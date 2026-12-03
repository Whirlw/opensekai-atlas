using System;
using System.Collections.Generic;

namespace OpenSekai.Shared.Scoring
{
    /// <summary>
    /// The signed input offsets of one run as they are judged, in milliseconds; positive means late.
    /// Sized once when the run starts, so recording a hit allocates nothing.
    /// </summary>
    public sealed class HitTimingLog
    {
        private float[] _offsets = Array.Empty<float>();
        private byte[] _grades = Array.Empty<byte>();
        private int _count;

        public int Count => _count;

        /// <summary>Forgets every hit and makes room for <paramref name="capacity"/> of them.</summary>
        public void Reset(int capacity)
        {
            _count = 0;
            if (_offsets.Length >= capacity) return;
            _offsets = new float[capacity];
            _grades = new byte[capacity];
        }

        /// <param name="grade">0 PERFECT, 1 GREAT, 2 GOOD, 3 BAD.</param>
        public void Add(float offsetMs, int grade)
        {
            if (_count == _offsets.Length)
            {
                int size = Math.Max(64, _count * 2);
                Array.Resize(ref _offsets, size);
                Array.Resize(ref _grades, size);
            }

            _offsets[_count] = offsetMs;
            _grades[_count] = (byte)Math.Max(0, Math.Min(HitTimingSummary.GRADES - 1, grade));
            _count++;
        }

        /// <param name="justHalfMs">Offsets this close to the note count as neither early nor late.</param>
        public HitTimingSummary Summarize(float justHalfMs)
        {
            var offsets = new float[_count];
            var grades = new byte[_count];
            Array.Copy(_offsets, offsets, _count);
            Array.Copy(_grades, grades, _count);
            return new HitTimingSummary(offsets, grades, justHalfMs);
        }
    }

    /// <summary>
    /// What a finished run's hits say about the player's timing: how many came early or late, their
    /// mean and spread, and a histogram of them. Only presses, releases and flicks that earned a
    /// grade between PERFECT and BAD are in it; a Miss or an autoplayed note has no input time.
    /// </summary>
    public sealed class HitTimingSummary
    {
        /// <summary>The grades a hit can have, PERFECT to BAD.</summary>
        public const int GRADES = 4;

        public static readonly HitTimingSummary Empty = new HitTimingSummary(Array.Empty<float>(), Array.Empty<byte>(), 0f);

        private readonly float[] _offsets;
        private readonly byte[] _grades;

        public HitTimingSummary(float[] offsets, byte[] grades, float justHalfMs)
        {
            _offsets = offsets ?? Array.Empty<float>();
            _grades = grades ?? Array.Empty<byte>();
            if (_grades.Length != _offsets.Length) throw new ArgumentException("Every offset needs a grade.", nameof(grades));
            double sum = 0d;
            float largest = 0f;
            foreach (float offset in _offsets)
            {
                sum += offset;
                largest = Math.Max(largest, Math.Abs(offset));
                if (offset < -justHalfMs) Early++;
                else if (offset > justHalfMs) Late++;
            }

            LargestMs = largest;
            if (_offsets.Length == 0) return;
            Mean = (float)(sum / _offsets.Length);
            double squares = 0d;
            foreach (float offset in _offsets) squares += (offset - Mean) * (double)(offset - Mean);
            StandardDeviation = (float)Math.Sqrt(squares / _offsets.Length);
        }

        public int Count => _offsets.Length;

        public bool IsEmpty => _offsets.Length == 0;

        public IReadOnlyList<float> Offsets => _offsets;

        /// <summary>Hits before the note by more than the on-time band.</summary>
        public int Early { get; }

        /// <summary>Hits after the note by more than the on-time band.</summary>
        public int Late { get; }

        /// <summary>Average offset in milliseconds; positive means the run leaned late. Zero without hits.</summary>
        public float Mean { get; }

        /// <summary>Spread of the offsets around their mean, in milliseconds. Zero under two hits.</summary>
        public float StandardDeviation { get; }

        /// <summary>The offset farthest from the note, either side, in milliseconds.</summary>
        public float LargestMs { get; }

        /// <summary>
        /// How many bins each side of the centre one a histogram of <paramref name="binMs"/>-wide bins needs
        /// to show every hit, kept between <paramref name="least"/> and <paramref name="most"/>.
        /// </summary>
        public int HalfBins(float binMs, int least, int most)
        {
            // The same rounding Fill uses, so the farthest hit lands in the end bin and not past it.
            int needed = (int)Math.Floor(LargestMs / binMs + 0.5f);
            return Math.Max(least, Math.Min(most, needed));
        }

        /// <summary>
        /// Counts the hits into <paramref name="counts"/>: bin i is centred on (i - half) × binMs, where half is
        /// the middle index. A hit past either end is counted in the end bin. <paramref name="grades"/>, as long
        /// as <paramref name="counts"/>, gets each bin's most common grade (0 for an empty bin).
        /// </summary>
        public void Fill(float binMs, int[] counts, int[] grades)
        {
            if (counts == null) throw new ArgumentNullException(nameof(counts));
            if (grades == null || grades.Length < counts.Length) throw new ArgumentException("A grade per bin.", nameof(grades));
            if (counts.Length % 2 == 0) throw new ArgumentException("A histogram has a centre bin.", nameof(counts));
            int bins = counts.Length;
            int half = bins / 2;
            var byGrade = new int[bins * GRADES];
            Array.Clear(counts, 0, bins);
            for (int i = 0; i < _offsets.Length; i++)
            {
                int bin = (int)Math.Floor(_offsets[i] / binMs + 0.5f) + half;
                bin = Math.Max(0, Math.Min(bins - 1, bin));
                counts[bin]++;
                byGrade[bin * GRADES + _grades[i]]++;
            }

            for (int bin = 0; bin < bins; bin++)
            {
                int best = 0;
                for (int grade = 1; grade < GRADES; grade++)
                {
                    if (byGrade[bin * GRADES + grade] > byGrade[bin * GRADES + best]) best = grade;
                }

                grades[bin] = best;
            }
        }
    }
}
