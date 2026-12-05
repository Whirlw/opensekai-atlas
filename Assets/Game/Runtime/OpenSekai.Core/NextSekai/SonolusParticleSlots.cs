namespace OpenSekai.NextSekai
{
    /// <summary>
    /// Which resource-pack hit effect slot (<c>MaterialHitFxSlots</c>) an upstream particle effect draws with. A pack's
    /// template file for a slot is a whole hit effect atlas in the layout of tex_note_common_all_v2.png, so the effect
    /// keeps its cells and draws them from the pack's atlas. Upstream plays the same effect whatever the judgement, so
    /// the taps take the Perfect slots. The lanes' slot light and the hold trails have no slot of the same layout: they
    /// stay on the built-in atlas.
    /// </summary>
    public static class SonolusParticleSlots
    {
        /// <summary>The slot key, e.g. <c>hitFx.normal.perfect.aura</c>, or null for the built-in atlas.</summary>
        public static string SlotOf(string effectName)
        {
            SonolusParticleStyle style = SonolusParticleStyle.For(effectName);
            if (!style.IsDrawn) return null;
            bool critical = style.Palette == SonolusParticlePalette.Critical;
            bool flick = style.Palette == SonolusParticlePalette.Flick || effectName.Contains("Flick");
            bool hold = style.Palette == SonolusParticlePalette.Hold;
            switch (style.Kind)
            {
                case SonolusParticleKind.Lane:
                    if (style.Plain) return "hitFx.lane.tap";
                    if (critical) return flick ? "hitFx.lane.critical.flick" : "hitFx.lane.critical";
                    return flick ? "hitFx.lane.normal.flick" : "hitFx.lane.normal";
                case SonolusParticleKind.Circular:
                    return Hit(critical, flick, hold || IsHold(effectName), "aura");
                case SonolusParticleKind.Linear:
                    return Hit(critical, flick, hold || IsHold(effectName), "particles");
                case SonolusParticleKind.Directional:
                    return critical ? "hitFx.critical.flick.flash" : "hitFx.flick.flash";
                case SonolusParticleKind.Tick:
                    if (effectName.Contains("Trace")) return critical ? "hitFx.critical.trace.aura" : "hitFx.trace.aura";
                    return critical ? "hitFx.critical.tick.aura" : "hitFx.tick.aura";
                case SonolusParticleKind.HoldCircular:
                    return critical ? "hitFx.critical.long.hold.aura" : "hitFx.long.hold.aura";
                case SonolusParticleKind.HoldLinear:
                    return critical ? "hitFx.critical.long.hold.particles" : "hitFx.long.hold.particles";
                default:
                    return null;
            }
        }

        private static string Hit(bool critical, bool flick, bool hold, string part)
        {
            if (critical)
            {
                if (flick) return "hitFx.critical.flick." + part;
                return hold ? "hitFx.critical.long." + part : "hitFx.critical." + part;
            }

            if (flick) return "hitFx.flick." + part;
            return hold ? "hitFx.long." + part : "hitFx.normal.perfect." + part;
        }

        private static bool IsHold(string name) => name.Contains("Slide") || name.Contains("Hold");
    }
}
