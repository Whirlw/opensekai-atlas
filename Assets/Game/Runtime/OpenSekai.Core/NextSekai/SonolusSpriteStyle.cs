using System;

namespace OpenSekai.NextSekai
{
    /// <summary>The drawn shapes the dynamic-stage renderer has; each is one region of its generated atlas.</summary>
    public enum SonolusSpriteShape
    {
        /// <summary>The skin does not have this sprite; the engine falls back to another or draws nothing.</summary>
        None,
        Solid,
        NoteLeft,
        NoteMiddle,
        NoteRight,
        Diamond,
        Arrow,
        GradientUp,
        Glow,
    }

    /// <summary>How one upstream skin sprite is drawn: a shape of the atlas and a colour (straight alpha).</summary>
    public readonly struct SonolusSpriteStyle
    {
        public SonolusSpriteShape Shape { get; }
        public float R { get; }
        public float G { get; }
        public float B { get; }
        public float A { get; }

        public SonolusSpriteStyle(SonolusSpriteShape shape, float r, float g, float b, float a)
        {
            Shape = shape;
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public bool IsDrawn => Shape != SonolusSpriteShape.None;

        public static readonly SonolusSpriteStyle Missing = new SonolusSpriteStyle(SonolusSpriteShape.None, 0, 0, 0, 0);

        /// <summary>
        /// Maps an upstream sprite name (the Next SEKAI extended skin, "Sekai Critical Flick Note Left", or a
        /// standard Sonolus name such as "#NOTE_HEAD_RED") to a shape and colour. Preview-mode sprites and anything
        /// unrecognised are reported missing, so the engine uses its fallback.
        /// </summary>
        public static SonolusSpriteStyle For(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Contains("Preview")) return Missing;
            var color = ColorWord(name, out bool named);
            var kind = KindColor(name);
            if (!named) color = kind;

            if (name == "#STAGE_COVER") return new SonolusSpriteStyle(SonolusSpriteShape.Solid, 0, 0, 0, 1);
            if (name == "#LANE" || name == "#STAGE_MIDDLE" || name == "Sekai Stage" || name.StartsWith("Sekai Lane Background", StringComparison.Ordinal))
            {
                return Tinted(SonolusSpriteShape.Solid, named ? color : _lane, named ? 0.35f : 1, 0.9f);
            }

            if (name.StartsWith("Sekai Lane Divider", StringComparison.Ordinal) || name.StartsWith("#GRID", StringComparison.Ordinal))
            {
                return new SonolusSpriteStyle(SonolusSpriteShape.Solid, 1, 1, 1, 0.22f);
            }

            if (name.StartsWith("Sekai Stage Border", StringComparison.Ordinal) || name.EndsWith("_BORDER", StringComparison.Ordinal))
            {
                return new SonolusSpriteStyle(SonolusSpriteShape.Solid, 0.92f, 0.94f, 1, 0.85f);
            }

            if (name.StartsWith("Sekai Judgment Gradient", StringComparison.Ordinal)) return Tinted(SonolusSpriteShape.GradientUp, named ? color : _white, 1, 0.45f);
            if (name.StartsWith("Sekai Judgment Background", StringComparison.Ordinal)) return Tinted(SonolusSpriteShape.Solid, named ? color : _white, 1, 0.25f);
            if (name.StartsWith("Sekai Judgment", StringComparison.Ordinal) || name == "#JUDGMENT_LINE")
            {
                return Tinted(SonolusSpriteShape.Solid, named ? color : _white, 1, 0.95f);
            }

            if (name.StartsWith("#SIMULTANEOUS_CONNECTION", StringComparison.Ordinal)) return new SonolusSpriteStyle(SonolusSpriteShape.Solid, 1, 1, 1, 0.7f);
            if (name.StartsWith("Sekai Guide", StringComparison.Ordinal)) return Tinted(SonolusSpriteShape.Solid, color, 1, 0.4f);
            if (name.Contains("Slot Glow")) return Tinted(SonolusSpriteShape.Glow, color, 1, 0.8f);
            if (name.StartsWith("Sekai Slot", StringComparison.Ordinal)) return Tinted(SonolusSpriteShape.Glow, color, 1, 0.5f);
            if (name.Contains("Connection"))
            {
                // "... Connection Active" is the held part of a slide; brighter than the waiting part.
                bool active = name.Contains("Connection Active");
                return Tinted(SonolusSpriteShape.Solid, color, 1, active ? 0.75f : 0.5f);
            }

            if (name.Contains("Arrow")) return Tinted(SonolusSpriteShape.Arrow, color, 1, 1);
            if (name.Contains("Diamond") || name.StartsWith("#NOTE_TICK", StringComparison.Ordinal)) return Tinted(SonolusSpriteShape.Diamond, color, 1, 1);
            if (name.StartsWith("#NOTE_HEAD", StringComparison.Ordinal)) return Tinted(SonolusSpriteShape.NoteMiddle, color, 1, 1);
            if (name.Contains("Note") || name.StartsWith("Sekai Critical", StringComparison.Ordinal))
            {
                if (name.Contains(" Left")) return Tinted(SonolusSpriteShape.NoteLeft, color, 1, 1);
                if (name.Contains(" Right")) return Tinted(SonolusSpriteShape.NoteRight, color, 1, 1);
                return Tinted(SonolusSpriteShape.NoteMiddle, color, 1, 1);
            }

            return Missing;
        }

        private static readonly float[] _white = { 1, 1, 1 };
        private static readonly float[] _lane = { 0.07f, 0.08f, 0.12f };

        private static SonolusSpriteStyle Tinted(SonolusSpriteShape shape, float[] color, float strength, float alpha)
        {
            return new SonolusSpriteStyle(shape, color[0] * strength, color[1] * strength, color[2] * strength, alpha);
        }

        /// <summary>The colour a colour word in the name asks for.</summary>
        private static float[] ColorWord(string name, out bool named)
        {
            named = true;
            if (Has(name, "Red", "RED")) return new[] { 1f, 0.33f, 0.4f };
            if (Has(name, "Green", "GREEN")) return new[] { 0.35f, 0.92f, 0.5f };
            if (Has(name, "Blue", "BLUE")) return new[] { 0.35f, 0.55f, 1f };
            if (Has(name, "Yellow", "YELLOW")) return new[] { 1f, 0.84f, 0.3f };
            if (Has(name, "Purple", "PURPLE")) return new[] { 0.72f, 0.42f, 1f };
            if (Has(name, "Cyan", "CYAN")) return new[] { 0.35f, 0.9f, 1f };
            if (Has(name, "Black", "BLACK")) return new[] { 0.12f, 0.12f, 0.16f };
            if (Has(name, "Neutral", "NEUTRAL")) return new[] { 0.88f, 0.9f, 0.95f };
            named = false;
            return _white;
        }

        /// <summary>The colour a note kind has when the name gives no colour word.</summary>
        private static float[] KindColor(string name)
        {
            if (name.Contains("Damage")) return new[] { 0.55f, 0.3f, 0.75f };
            if (name.Contains("Critical")) return new[] { 1f, 0.82f, 0.3f };
            if (name.Contains("Flick")) return new[] { 1f, 0.38f, 0.55f };
            if (name.Contains("Slide") || name.Contains("Trace") || name.Contains("Connection")) return new[] { 0.4f, 0.95f, 0.6f };
            return new[] { 0.36f, 0.85f, 1f };
        }

        private static bool Has(string name, string word, string upper) =>
            name.Contains(" " + word) || name.Contains("_" + upper);
    }
}
