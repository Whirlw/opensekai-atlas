using System;

namespace OpenSekai.NextSekai
{
    /// <summary>
    /// The numeric semantics of Sonolus runtime functions, transcribed from sonolus.py's reference interpreter
    /// (<c>sonolus/backend/interpret.py</c>, sonolus-py 1.3.0) so results match it bit for bit where the platform's
    /// math library allows. Keep the operation order of each formula; reordering changes the rounding.
    /// </summary>
    public static class SonolusMath
    {
        private const double DEGREES_TO_RADIANS = Math.PI / 180.0;

        /// <summary>Python's float <c>%</c>: the result takes the divisor's sign.</summary>
        public static double Mod(double a, double b)
        {
            double mod = a % b;
            if (mod != 0)
            {
                if (b < 0 != mod < 0) mod += b;
            }
            else
            {
                // copysign(0, b)
                mod = BitConverter.DoubleToInt64Bits(b) < 0 ? -0.0 : 0.0;
            }

            return mod;
        }

        /// <summary>Truncated remainder with the dividend's sign (JavaScript <c>%</c>).</summary>
        public static double Rem(double a, double b) => a % b;

        public static double Frac(double x)
        {
            double result = Mod(x, 1);
            return result >= 0 ? result : result + 1;
        }

        /// <summary>JavaScript <c>Math.sign</c>: zero and NaN map to themselves.</summary>
        public static double Sign(double x)
        {
            if (double.IsNaN(x)) return x;
            if (x > 0) return 1.0;
            if (x < 0) return -1.0;
            return x;
        }

        // Python's floor, ceil, trunc and round return integers, so a negative zero comes back as +0.
        public static double Floor(double x) => Math.Floor(x) + 0.0;

        public static double Ceil(double x) => Math.Ceiling(x) + 0.0;

        public static double Trunc(double x) => Math.Truncate(x) + 0.0;

        /// <summary>Python's <c>round</c>: halves go to the even neighbour.</summary>
        public static double Round(double x) => Math.Round(x, MidpointRounding.ToEven) + 0.0;

        public static double Degrees(double x) => x / DEGREES_TO_RADIANS;

        public static double Radians(double x) => x * DEGREES_TO_RADIANS;

        /// <summary>Python's <c>max(a, b)</c>: the first argument unless the second is larger.</summary>
        public static double Max(double a, double b) => b > a ? b : a;

        /// <summary>Python's <c>min(a, b)</c>: the first argument unless the second is smaller.</summary>
        public static double Min(double a, double b) => b < a ? b : a;

        /// <summary><c>max(0, min(1, x))</c>.</summary>
        public static double Clamp01(double x) => Max(0, Min(1, x));

        public static double Clamp(double x, double a, double b) => Max(a, Min(b, x));

        /// <summary>1 PERFECT, 2 GREAT, 3 GOOD, 0 none; <paramref name="diff"/> is source minus target.</summary>
        public static double Judge(double diff, double perfectMin, double perfectMax, double greatMin, double greatMax,
            double goodMin, double goodMax)
        {
            if (perfectMin <= diff && diff <= perfectMax) return 1.0;
            if (greatMin <= diff && diff <= greatMax) return 2.0;
            if (goodMin <= diff && diff <= goodMax) return 3.0;
            return 0.0;
        }

        public static bool IsEase(SonolusOp op) => op >= SonolusOp.EaseInBack && op <= SonolusOp.EaseOutSine;

        public static double Ease(SonolusOp op, double x)
        {
            x = Clamp01(x);
            switch (op)
            {
                case SonolusOp.EaseInBack:
                {
                    const double C1 = 1.70158;
                    const double C3 = C1 + 1;
                    return C3 * Math.Pow(x, 3) - C1 * Math.Pow(x, 2);
                }
                case SonolusOp.EaseOutBack:
                {
                    const double C1 = 1.70158;
                    const double C3 = C1 + 1;
                    return 1 + C3 * Math.Pow(x - 1, 3) + C1 * Math.Pow(x - 1, 2);
                }
                case SonolusOp.EaseInOutBack:
                {
                    const double C1 = 1.70158;
                    const double C2 = C1 * 1.525;
                    if (x < 0.5) return Math.Pow(2 * x, 2) * ((C2 + 1) * 2 * x - C2) / 2;
                    return (Math.Pow(2 * x - 2, 2) * ((C2 + 1) * (2 * x - 2) + C2) + 2) / 2;
                }
                case SonolusOp.EaseOutInBack:
                {
                    const double C1 = 1.70158;
                    const double C3 = C1 + 1;
                    if (x < 0.5) return (1 + C3 * Math.Pow(2 * x - 1, 3) + C1 * Math.Pow(2 * x - 1, 2)) / 2;
                    return (C3 * Math.Pow(2 * x - 1, 3) - C1 * Math.Pow(2 * x - 1, 2)) / 2 + 0.5;
                }
                case SonolusOp.EaseInCirc:
                    return 1 - Math.Sqrt(1 - Math.Pow(x, 2));
                case SonolusOp.EaseOutCirc:
                    return Math.Sqrt(1 - Math.Pow(x - 1, 2));
                case SonolusOp.EaseInOutCirc:
                    if (x < 0.5) return (1 - Math.Sqrt(1 - Math.Pow(2 * x, 2))) / 2;
                    return (Math.Sqrt(1 - Math.Pow(2 * x - 2, 2)) + 1) / 2;
                case SonolusOp.EaseOutInCirc:
                    if (x < 0.5) return Math.Sqrt(1 - Math.Pow(2 * x - 1, 2)) / 2;
                    return (1 - Math.Sqrt(1 - Math.Pow(2 * x - 1, 2))) / 2 + 0.5;
                case SonolusOp.EaseInCubic:
                    return Math.Pow(x, 3);
                case SonolusOp.EaseOutCubic:
                    return 1 - Math.Pow(1 - x, 3);
                case SonolusOp.EaseInOutCubic:
                    if (x < 0.5) return 4 * Math.Pow(x, 3);
                    return 1 - Math.Pow(-2 * x + 2, 3) / 2;
                case SonolusOp.EaseOutInCubic:
                    if (x < 0.5) return (1 - Math.Pow(1 - 2 * x, 3)) / 2;
                    return Math.Pow(2 * x - 1, 3) / 2 + 0.5;
                case SonolusOp.EaseInElastic:
                {
                    const double C4 = 2 * Math.PI / 3;
                    if (x == 0 || x == 1) return x;
                    return -Math.Pow(2, 10 * x - 10) * Math.Sin((x * 10 - 10.75) * C4);
                }
                case SonolusOp.EaseOutElastic:
                {
                    const double C4 = 2 * Math.PI / 3;
                    if (x == 0 || x == 1) return x;
                    return Math.Pow(2, -10 * x) * Math.Sin((x * 10 - 0.75) * C4) + 1;
                }
                case SonolusOp.EaseInOutElastic:
                {
                    const double C5 = 2 * Math.PI / 4.5;
                    if (x == 0 || x == 1) return x;
                    if (x < 0.5) return -(Math.Pow(2, 20 * x - 10) * Math.Sin((20 * x - 11.125) * C5)) / 2;
                    return Math.Pow(2, -20 * x + 10) * Math.Sin((20 * x - 11.125) * C5) / 2 + 1;
                }
                case SonolusOp.EaseOutInElastic:
                {
                    const double C4 = 2 * Math.PI / 3;
                    if (x < 0.5)
                    {
                        if (x == 0) return 0;
                        return Math.Pow(2, -20 * x) * Math.Sin((20 * x - 0.75) * C4) / 2 + 0.5;
                    }

                    if (x == 1) return 1;
                    return -Math.Pow(2, 10 * (2 * x - 1) - 10) * Math.Sin((20 * x - 20.75) * C4) / 2 + 0.5;
                }
                case SonolusOp.EaseInExpo:
                    return x == 0 ? 0 : Math.Pow(2, 10 * x - 10);
                case SonolusOp.EaseOutExpo:
                    return x == 1 ? 1 : 1 - Math.Pow(2, -10 * x);
                case SonolusOp.EaseInOutExpo:
                    if (x == 0 || x == 1) return x;
                    if (x < 0.5) return Math.Pow(2, 20 * x - 10) / 2;
                    return (2 - Math.Pow(2, -20 * x + 10)) / 2;
                case SonolusOp.EaseOutInExpo:
                    if (x == 0 || x == 1) return x;
                    if (x < 0.5) return (1 - Math.Pow(2, -20 * x)) / 2;
                    return Math.Pow(2, 20 * x - 20) / 2 + 0.5;
                case SonolusOp.EaseInQuad:
                    return Math.Pow(x, 2);
                case SonolusOp.EaseOutQuad:
                    return 1 - Math.Pow(1 - x, 2);
                case SonolusOp.EaseInOutQuad:
                    if (x < 0.5) return 2 * Math.Pow(x, 2);
                    return 1 - Math.Pow(-2 * x + 2, 2) / 2;
                case SonolusOp.EaseOutInQuad:
                    if (x < 0.5) return (1 - Math.Pow(1 - 2 * x, 2)) / 2;
                    return Math.Pow(2 * x - 1, 2) / 2 + 0.5;
                case SonolusOp.EaseInQuart:
                    return Math.Pow(x, 4);
                case SonolusOp.EaseOutQuart:
                    return 1 - Math.Pow(1 - x, 4);
                case SonolusOp.EaseInOutQuart:
                    if (x < 0.5) return 8 * Math.Pow(x, 4);
                    return 1 - Math.Pow(-2 * x + 2, 4) / 2;
                case SonolusOp.EaseOutInQuart:
                    if (x < 0.5) return (1 - Math.Pow(1 - 2 * x, 4)) / 2;
                    return Math.Pow(2 * x - 1, 4) / 2 + 0.5;
                case SonolusOp.EaseInQuint:
                    return Math.Pow(x, 5);
                case SonolusOp.EaseOutQuint:
                    return 1 - Math.Pow(1 - x, 5);
                case SonolusOp.EaseInOutQuint:
                    if (x < 0.5) return 16 * Math.Pow(x, 5);
                    return 1 - Math.Pow(-2 * x + 2, 5) / 2;
                case SonolusOp.EaseOutInQuint:
                    if (x < 0.5) return (1 - Math.Pow(1 - 2 * x, 5)) / 2;
                    return Math.Pow(2 * x - 1, 5) / 2 + 0.5;
                case SonolusOp.EaseInSine:
                    return 1 - Math.Cos(x * Math.PI / 2);
                case SonolusOp.EaseOutSine:
                    return Math.Sin(x * Math.PI / 2);
                case SonolusOp.EaseInOutSine:
                    return -(Math.Cos(Math.PI * x) - 1) / 2;
                case SonolusOp.EaseOutInSine:
                    if (x < 0.5) return Math.Sin(Math.PI * x) / 2;
                    return 1 - Math.Sin(Math.PI * x) / 2;
                default:
                    throw new ArgumentOutOfRangeException(nameof(op), op, "Not an easing function.");
            }
        }
    }
}
