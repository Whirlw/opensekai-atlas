using System;

namespace OpenSekai.NextSekai
{
    /// <summary>What an upstream particle effect is, by the quad the engine gives it (sekai/lib/note.py, connector.py).</summary>
    public enum SonolusParticleKind : byte
    {
        /// <summary>Not an effect this host draws; the engine falls back or skips it.</summary>
        None,

        /// <summary>A column of light up the lane, on the stage, from the judgement line.</summary>
        Lane,

        /// <summary>A hit lying on the stage around the note.</summary>
        Circular,

        /// <summary>A hit standing up from the note, facing the screen.</summary>
        Linear,

        /// <summary>A flick's streak standing up from the note, turned to its direction.</summary>
        Directional,

        /// <summary>A small hit on a hold's tick or a trace, facing the screen.</summary>
        Tick,

        /// <summary>Light standing up from one lane of a note.</summary>
        Slot,

        /// <summary>A hold's trail, standing up from it.</summary>
        Trail,

        /// <summary>A hold's glow lying on the stage while it is held; looped.</summary>
        HoldCircular,

        /// <summary>A hold's sparks standing up while it is held; looped.</summary>
        HoldLinear,
    }

    /// <summary>The live's hit effect colour sets, as the hit effect atlas draws them.</summary>
    public enum SonolusParticlePalette : byte
    {
        Tap,
        Hold,
        Flick,
        Critical,
    }

    /// <summary>
    /// How an upstream particle effect is drawn with the live's hit effect atlas (tex_note_common_all_v2.png,
    /// ArtSource/Tools/Effects.cs): its kind, from the effect's name, and its colour set, from the note it belongs to
    /// or the colour the name gives. Colours the atlas has no set for are the tap set, tinted.
    /// </summary>
    public readonly struct SonolusParticleStyle
    {
        private static readonly string[] _colorNames = { "Neutral", "Red", "Green", "Blue", "Yellow", "Purple", "Cyan", "Black" };

        public SonolusParticleStyle(SonolusParticleKind kind, SonolusParticlePalette palette, uint tint, bool plain)
        {
            Kind = kind;
            Palette = palette;
            Tint = tint;
            Plain = plain;
        }

        public SonolusParticleKind Kind { get; }

        public SonolusParticlePalette Palette { get; }

        /// <summary>RGB multiplied into the effect, 0xRRGGBB.</summary>
        public uint Tint { get; }

        /// <summary>The empty-lane tap's plain white light (#LANE_LINEAR).</summary>
        public bool Plain { get; }

        public bool IsDrawn => Kind != SonolusParticleKind.None;

        public static SonolusParticleStyle For(string name)
        {
            if (string.IsNullOrEmpty(name)) return default;
            SonolusParticleKind kind = KindOf(name);
            if (kind == SonolusParticleKind.None) return default;
            if (name == "#LANE_LINEAR") return new SonolusParticleStyle(kind, SonolusParticlePalette.Tap, 0xFFFFFF, true);

            uint tint = 0xFFFFFF;
            SonolusParticlePalette palette;
            string color = ColorOf(name);
            if (color != null)
            {
                switch (color)
                {
                    case "RED":
                        palette = SonolusParticlePalette.Flick;
                        break;
                    case "GREEN":
                        palette = SonolusParticlePalette.Hold;
                        break;
                    case "YELLOW":
                        palette = SonolusParticlePalette.Critical;
                        break;
                    case "PURPLE":
                        palette = SonolusParticlePalette.Tap;
                        tint = 0xD8A8FF;
                        break;
                    case "BLACK":
                        palette = SonolusParticlePalette.Tap;
                        tint = 0x707070;
                        break;
                    default:
                        palette = SonolusParticlePalette.Tap;
                        break;
                }
            }
            else if (Has(name, "Damage"))
            {
                palette = SonolusParticlePalette.Tap;
                tint = 0xD8A8FF;
            }
            else if (Has(name, "Critical"))
            {
                palette = SonolusParticlePalette.Critical;
            }
            else if (Has(name, "Flick"))
            {
                palette = SonolusParticlePalette.Flick;
            }
            else if (Has(name, "Slide") || Has(name, "Trace") || Has(name, "Tick") || Has(name, "Hold"))
            {
                palette = SonolusParticlePalette.Hold;
            }
            else
            {
                palette = SonolusParticlePalette.Tap;
            }

            return new SonolusParticleStyle(kind, palette, tint, false);
        }

        private static SonolusParticleKind KindOf(string name)
        {
            string upper = name.ToUpperInvariant();
            if (upper.Contains("LANE LINEAR") || upper == "#LANE_LINEAR") return SonolusParticleKind.Lane;
            if (upper.Contains("TRAIL LINEAR")) return SonolusParticleKind.Trail;
            if (upper.Contains("SLOT LINEAR")) return SonolusParticleKind.Slot;
            if (upper.Contains("DIRECTIONAL") || upper.Contains("LINEAR_ALTERNATIVE")) return SonolusParticleKind.Directional;
            if (upper.Contains("CONNECTOR CIRCULAR") || upper.Contains("CIRCULAR_HOLD")) return SonolusParticleKind.HoldCircular;
            if (upper.Contains("CONNECTOR LINEAR") || upper.Contains("LINEAR_HOLD")) return SonolusParticleKind.HoldLinear;
            if (upper.Contains("TICK NOTE") || upper.Contains("CIRCULAR_ALTERNATIVE")) return SonolusParticleKind.Tick;
            if (upper.Contains("TRACE") && upper.Contains("CIRCULAR")) return SonolusParticleKind.Tick;
            if (upper.Contains("CIRCULAR")) return SonolusParticleKind.Circular;
            if (upper.Contains("LINEAR")) return SonolusParticleKind.Linear;
            return SonolusParticleKind.None;
        }

        // The colour a name ends with: "Sekai Normal Note Circular Red", "#NOTE_CIRCULAR_TAP_CYAN".
        private static string ColorOf(string name)
        {
            int cut = Math.Max(name.LastIndexOf(' '), name.LastIndexOf('_'));
            string last = (cut >= 0 ? name.Substring(cut + 1) : name).ToUpperInvariant();
            foreach (string color in _colorNames)
            {
                if (string.Equals(last, color, StringComparison.OrdinalIgnoreCase)) return last;
            }

            return null;
        }

        private static bool Has(string name, string word) => name.IndexOf(word, StringComparison.Ordinal) >= 0;
    }
}
