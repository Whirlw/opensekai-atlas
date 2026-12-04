using OpenSekai.Charts;

namespace OpenSekai.App.Playback
{
    /// <summary>
    /// Whether charts with a dynamic stage go to the dynamic-stage engine. Off for now: most charts from the servers
    /// do not run on it yet (docs/plans/next-sekai-stage-engine.md), so they are refused as before, with the original
    /// engine's message, and the server installer checks them with its compiler again. Tests turn it on and restore it.
    /// </summary>
    public static class DynamicStageSwitch
    {
        public static bool Enabled { get; set; }

        /// <summary>The chart goes to the dynamic-stage engine.</summary>
        public static bool Plays(NextRushCompatibilityReport report) => Enabled && report.IsDynamicStagePlayable;
    }
}
