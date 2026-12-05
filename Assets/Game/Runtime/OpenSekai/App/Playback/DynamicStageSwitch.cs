using OpenSekai.Charts;

namespace OpenSekai.App.Playback
{
    /// <summary>
    /// Whether charts with a dynamic stage go to the dynamic-stage engine. On since the device acceptance of
    /// 2026-12-04 (docs/plans/next-sekai-stage-engine.md). Turned off, those charts are refused as before, with the
    /// original engine's message, and the server installer checks them with its compiler again. Tests that depend on
    /// either state set it and restore it.
    /// </summary>
    public static class DynamicStageSwitch
    {
        public static bool Enabled { get; set; } = true;

        /// <summary>The chart goes to the dynamic-stage engine.</summary>
        public static bool Plays(NextRushCompatibilityReport report) => Enabled && report.IsDynamicStagePlayable;
    }
}
