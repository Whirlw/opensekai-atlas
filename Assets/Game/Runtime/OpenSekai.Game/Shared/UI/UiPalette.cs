using System;
using UnityEngine;

namespace OpenSekai.Shared.UI
{
    /// <summary>The colors of a <see cref="UiPalette"/> a prefab graphic can follow by name (<see cref="UiPaletteTint"/>).</summary>
    public enum UiColorToken
    {
        Ground,
        Surface,
        SurfaceSelected,
        SurfaceRaised,
        Card,
        CardGlass,
        CoverPlaceholder,
        Scrim,
        Overlay,
        Shade,
        TextPrimary,
        TextSecondary,
        TextMuted,
        TextOnAccent,
        Warning,
        Danger,
        Success,
        Accent,
        AccentGlow,
        NeutralAccent,
        NeutralGlow,
        Periwinkle,
        Violet,
        Rose,
        Gold,
        WordmarkAccent
    }

    /// <summary>
    /// One color preset of the interface: every color a theme may change. The library, the home
    /// page and the pages before and after a live all read <see cref="UiTheme.Current"/>, so a
    /// recolor is one of these and nothing else.
    /// <para>
    /// Not here, on purpose: colors that mean something by themselves and stay the same under every
    /// theme. Difficulty, ALL PERFECT and FULL COMBO, ranking tiers, judgments, medals, achievements
    /// and avatars keep their own tables; notes, effects and the live HUD belong to resource packs.
    /// </para>
    /// </summary>
    public sealed class UiPalette
    {
        /// <summary>The look the game ships with.</summary>
        public static UiPalette Default => new UiPalette();

        // Ground and the faces stacked on it, darkest first.
        public Color32 Ground { get; set; } = new Color32(12, 15, 20, 255);
        public Color32 Surface { get; set; } = new Color32(21, 26, 34, 255);
        public Color32 SurfaceSelected { get; set; } = new Color32(34, 42, 54, 255);
        public Color32 SurfaceRaised { get; set; } = new Color32(27, 34, 44, 255);

        /// <summary>Body of the home cards and of the large content cards.</summary>
        public Color32 Card { get; set; } = new Color32(23, 28, 39, 255);

        /// <summary>A card that lets the page's glow through: the record card, the chart details.</summary>
        public Color32 CardGlass { get; set; } = new Color32(16, 20, 27, 184);

        public Color32 CoverPlaceholder { get; set; } = new Color32(37, 44, 56, 255);

        /// <summary>Dims the page under a modal card.</summary>
        public Color32 Scrim { get; set; } = new Color32(6, 8, 12, 196);

        /// <summary>
        /// What is laid thinly over a face to lift it: controls, hairlines and chips are this color
        /// at a low alpha (<see cref="OverlayAt"/>). White on a dark ground.
        /// </summary>
        public Color32 Overlay { get; set; } = new Color32(255, 255, 255, 255);

        /// <summary>The opposite of <see cref="Overlay"/>: shadows and the dimming over pictures (<see cref="ShadeAt"/>).</summary>
        public Color32 Shade { get; set; } = new Color32(0, 0, 0, 255);

        public Color32 TextPrimary { get; set; } = new Color32(242, 244, 247, 255);
        public Color32 TextSecondary { get; set; } = new Color32(197, 206, 218, 255);
        public Color32 TextMuted { get; set; } = new Color32(154, 166, 181, 255);

        /// <summary>Text on an accent-colored or <see cref="TextPrimary"/>-colored button.</summary>
        public Color32 TextOnAccent { get; set; } = new Color32(12, 15, 20, 255);

        public Color32 Warning { get; set; } = new Color32(245, 196, 81, 255);
        public Color32 Danger { get; set; } = new Color32(245, 128, 128, 255);
        public Color32 Success { get; set; } = new Color32(123, 216, 143, 255);

        /// <summary>Accent and background glow used until a jacket supplies its own.</summary>
        public Color32 Accent { get; set; } = new Color32(157, 184, 255, 255);
        public Color32 AccentGlow { get; set; } = new Color32(37, 52, 92, 255);

        /// <summary>Accent and glow for a jacket with no hue worth borrowing.</summary>
        public Color32 NeutralAccent { get; set; } = new Color32(196, 204, 216, 255);
        public Color32 NeutralGlow { get; set; } = new Color32(52, 58, 68, 255);

        // The four section colors; the default ones are the brand's.
        public Color32 Periwinkle { get; set; } = new Color32(120, 156, 255, 255);
        public Color32 Violet { get; set; } = new Color32(172, 146, 255, 255);
        public Color32 Rose { get; set; } = new Color32(255, 150, 210, 255);
        public Color32 Gold { get; set; } = new Color32(255, 198, 112, 255);

        /// <summary>The "ATLAS" in the wordmark.</summary>
        public Color32 WordmarkAccent { get; set; } = new Color32(194, 174, 255, 255);

        // Derived: the same few alphas everywhere, so a preset only sets Overlay.
        public Color32 Control => OverlayAt(15);
        public Color32 ControlActive => OverlayAt(41);
        public Color32 Hairline => OverlayAt(20);
        public Color32 Chip => OverlayAt(18);
        public Color32 CardHighlight => OverlayAt(16);
        public Color32 DangerSurface => WithAlpha(Danger, 36);

        /// <summary>Selected text in an input field.</summary>
        public Color32 Selection => WithAlpha(Accent, 96);

        public Color32 OverlayAt(byte alpha) => WithAlpha(Overlay, alpha);

        public Color32 ShadeAt(byte alpha) => WithAlpha(Shade, alpha);

        public Color32 Get(UiColorToken token)
        {
            switch (token)
            {
                case UiColorToken.Ground: return Ground;
                case UiColorToken.Surface: return Surface;
                case UiColorToken.SurfaceSelected: return SurfaceSelected;
                case UiColorToken.SurfaceRaised: return SurfaceRaised;
                case UiColorToken.Card: return Card;
                case UiColorToken.CardGlass: return CardGlass;
                case UiColorToken.CoverPlaceholder: return CoverPlaceholder;
                case UiColorToken.Scrim: return Scrim;
                case UiColorToken.Overlay: return Overlay;
                case UiColorToken.Shade: return Shade;
                case UiColorToken.TextPrimary: return TextPrimary;
                case UiColorToken.TextSecondary: return TextSecondary;
                case UiColorToken.TextMuted: return TextMuted;
                case UiColorToken.TextOnAccent: return TextOnAccent;
                case UiColorToken.Warning: return Warning;
                case UiColorToken.Danger: return Danger;
                case UiColorToken.Success: return Success;
                case UiColorToken.Accent: return Accent;
                case UiColorToken.AccentGlow: return AccentGlow;
                case UiColorToken.NeutralAccent: return NeutralAccent;
                case UiColorToken.NeutralGlow: return NeutralGlow;
                case UiColorToken.Periwinkle: return Periwinkle;
                case UiColorToken.Violet: return Violet;
                case UiColorToken.Rose: return Rose;
                case UiColorToken.Gold: return Gold;
                case UiColorToken.WordmarkAccent: return WordmarkAccent;
                default: throw new ArgumentOutOfRangeException(nameof(token), token, "Unknown palette color.");
            }
        }

        public UiPalette Clone() => (UiPalette)MemberwiseClone();

        public static Color32 WithAlpha(Color32 color, byte alpha) => new Color32(color.r, color.g, color.b, alpha);

        private static readonly Color32 _difficultyEasy = new Color32(123, 216, 143, 255);
        private static readonly Color32 _difficultyNormal = new Color32(124, 200, 245, 255);
        private static readonly Color32 _difficultyHard = new Color32(245, 196, 81, 255);
        private static readonly Color32 _difficultyExpert = new Color32(245, 154, 154, 255);
        private static readonly Color32 _difficultyMaster = new Color32(205, 166, 245, 255);
        private static readonly Color32 _difficultyAppend = new Color32(242, 176, 222, 255);

        /// <summary>
        /// Label color of a manifest <c>musicDifficultyType</c>, the same under every theme; null
        /// for a type the game does not know, which reads as plain secondary text.
        /// </summary>
        public static Color32? Difficulty(string difficultyType)
        {
            if (string.Equals(difficultyType, "easy", StringComparison.OrdinalIgnoreCase)) return _difficultyEasy;
            if (string.Equals(difficultyType, "normal", StringComparison.OrdinalIgnoreCase)) return _difficultyNormal;
            if (string.Equals(difficultyType, "hard", StringComparison.OrdinalIgnoreCase)) return _difficultyHard;
            if (string.Equals(difficultyType, "expert", StringComparison.OrdinalIgnoreCase)) return _difficultyExpert;
            if (string.Equals(difficultyType, "master", StringComparison.OrdinalIgnoreCase)) return _difficultyMaster;
            if (string.Equals(difficultyType, "append", StringComparison.OrdinalIgnoreCase)) return _difficultyAppend;
            return null;
        }
    }

    /// <summary>
    /// The preset in use. Code-built pages read <see cref="Current"/> while they build, so a page
    /// built before <see cref="Apply"/> keeps the old colors until it is rebuilt; whoever applies a
    /// preset listens to <see cref="Changed"/> for that. Prefab graphics follow through
    /// <see cref="UiPaletteTint"/>.
    /// </summary>
    public static class UiTheme
    {
        private static UiPalette _current = UiPalette.Default;

        public static UiPalette Current => _current;

        /// <summary>Raised on the main thread after <see cref="Apply"/> swapped the preset.</summary>
        public static event Action Changed;

        /// <summary>Takes a copy of <paramref name="palette"/>; null goes back to the default look.</summary>
        public static void Apply(UiPalette palette)
        {
            _current = palette != null ? palette.Clone() : UiPalette.Default;
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            // Play mode without a domain reload keeps statics; start every session from the default.
            _current = UiPalette.Default;
            Changed = null;
        }
    }
}
