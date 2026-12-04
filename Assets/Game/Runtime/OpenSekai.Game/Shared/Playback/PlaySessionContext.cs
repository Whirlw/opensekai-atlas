using System;
using UnityEngine;

namespace OpenSekai.Shared.Playback
{
    /// <summary>
    /// Per-session facts that are decided when the chart is loaded and consumed when the result is
    /// written: a session id for correlating logs/history, the hash of the chart file that was read,
    /// and the rules version that produced the score.
    /// </summary>
    public static class PlaySessionContext
    {
        /// <summary>
        /// Bump when judgement windows or scoring coefficients change.
        /// 5 = 旧格式谱面的长条自动连击点按上游生成：格点上有本条自己的节点也照样生成，同一时刻的点各判各的、各计一次。
        /// 4 = 抬手、尾划、擦滑的窗口随倍速缩放；画面延迟不再改变擦滑的判定；同拍候选归属与扣血缩放（11-26 之后的改动）。
        /// 3 = Great 得 85% 基分，Bad 得 20% 基分。
        /// 2 = 1,000,000 改为按音符累积摊分（满判严格等于 1,000,000）；1 = 旧的 floor(1e6/n) 取整。
        /// </summary>
        public const int RULES_VERSION = 5;

        public static string SessionId { get; private set; } = string.Empty;
        public static string ChartHash { get; private set; } = string.Empty;

        public static void Begin(string chartHash)
        {
            SessionId = Guid.NewGuid().ToString("N").Substring(0, 12);
            ChartHash = chartHash ?? string.Empty;
        }

        public static void Clear()
        {
            SessionId = string.Empty;
            ChartHash = string.Empty;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForNewRun()
        {
            Clear();
        }
    }
}
