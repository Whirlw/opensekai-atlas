using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenSekai.Shared.Playback;

namespace OpenSekai.App.UI
{
    internal static class PracticeForm
    {
        /// <summary>Chart seconds written as "62.5", or as minutes and seconds, "1:02.5".</summary>
        internal static double Seconds(string value)
        {
            string text = (value ?? string.Empty).Trim().Replace('：', ':');
            int colon = text.IndexOf(':');
            if (colon < 0)
            {
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
                    && !double.IsInfinity(seconds) && !double.IsNaN(seconds)) return seconds;
            }
            else if (colon > 0 && colon < text.Length - 1 && colon == text.LastIndexOf(':')
                && int.TryParse(text.Substring(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out int minutes)
                && double.TryParse(text.Substring(colon + 1), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double rest)
                && rest < 60d)
            {
                return minutes * 60d + rest;
            }

            throw new FormatException("请输入有效的时间，例如 62.5 或 1:02.5。");
        }

        /// <summary>
        /// "1:02.437" for 62.437 seconds: minutes, then seconds with only the decimals they need (up
        /// to three, so <see cref="Seconds"/> reads back what was saved). A time before the chart's
        /// zero stays in plain seconds.
        /// </summary>
        internal static string Time(double seconds)
        {
            if (seconds < 0d) return seconds.ToString("0.###", CultureInfo.InvariantCulture);
            double rounded = Math.Round(seconds, 3);
            int minutes = (int)(rounded / 60d);
            double rest = rounded - minutes * 60d;
            return minutes.ToString(CultureInfo.InvariantCulture) + ":" + rest.ToString("00.###", CultureInfo.InvariantCulture);
        }

        /// <summary>A clip's range for a line of text: "1:02.4 – 1:15.8", or "– 谱尾" when it plays to the end.</summary>
        internal static string Range(double from, double? to) => Time(from) + " – " + (to.HasValue ? Time(to.Value) : "谱尾");

        /// <summary>How long a range lasts, "13.4 秒"; null when it plays to the end.</summary>
        internal static string Length(double from, double? to) =>
            to.HasValue ? (to.Value - from).ToString("0.#", CultureInfo.InvariantCulture) + " 秒" : null;

        /// <summary>A template's steps for a line of text: "0.5x → 休息 2s → 1x".</summary>
        internal static string Describe(PracticeTemplate template) =>
            string.Join(" → ", template.Steps.Select(step => step.Kind == PracticeStepKind.Play
                ? step.Speed.ToString("0.###", CultureInfo.InvariantCulture) + "x"
                : "休息 " + step.RestSeconds.ToString("0.###", CultureInfo.InvariantCulture) + "s"));

        internal static (double start, double? end) ReadRange(string from, string to)
        {
            double start = string.IsNullOrWhiteSpace(from) ? 0d : Seconds(from);
            double? end = string.IsNullOrWhiteSpace(to) ? null : Seconds(to);
            if (end.HasValue && end.Value <= start) throw new FormatException("结束时间必须晚于开始时间。");
            return (start, end);
        }

        internal static float Speed(string value)
        {
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float speed)
                && speed >= PracticeStep.MIN_SPEED && speed <= PracticeStep.MAX_SPEED) return speed;
            throw new FormatException($"倍速范围为 {PracticeStep.MIN_SPEED} 至 {PracticeStep.MAX_SPEED}。");
        }

        internal static PracticeTemplate ReadSequence(string name, string sequence)
        {
            var steps = new List<PracticeStep>();
            foreach (string field in sequence.Split(',', '，'))
            {
                string token = field.Trim();
                if (token.Length < 2) throw new FormatException("请用逗号分隔步骤，例如 0.5x, 2s, 0.7x。");
                string value = token.Substring(0, token.Length - 1);
                switch (char.ToLowerInvariant(token[token.Length - 1]))
                {
                    case 'x':
                    case '×':
                        steps.Add(PracticeStep.Play(Speed(value)));
                        break;
                    case 's':
                        double rest = Seconds(value);
                        if (rest <= 0d) throw new FormatException("休息时长必须大于零。");
                        steps.Add(PracticeStep.Rest(rest));
                        break;
                    default:
                        throw new FormatException("播放倍速以 x 结尾，休息秒数以 s 结尾。");
                }
            }
            if (!steps.Any(step => step.Kind == PracticeStepKind.Play))
                throw new FormatException("序列需要至少一个播放步骤。");
            return new PracticeTemplate(name, steps);
        }

        internal static string FormatSequence(PracticeTemplate template) =>
            string.Join(", ", template.Steps.Select(step => step.Kind == PracticeStepKind.Play
                ? step.Speed.ToString("R", CultureInfo.InvariantCulture) + "x"
                : step.RestSeconds.ToString("R", CultureInfo.InvariantCulture) + "s"));
    }
}
