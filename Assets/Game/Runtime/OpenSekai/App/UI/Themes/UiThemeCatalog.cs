using System;
using System.Collections.Generic;
using OpenSekai.Shared.UI;
using Sekai;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// One theme as the interface uses it: the colors of a <see cref="UiPalette"/> and the shapes of
    /// a <see cref="UiSkin"/>, under the id the shop sells it by (<see cref="UiThemes"/>).
    /// </summary>
    internal sealed class UiThemeLook
    {
        internal UiThemeLook(string id, UiPalette palette, UiSkin skin)
        {
            Id = id;
            Palette = palette;
            Skin = skin ?? UiSkin.Default;
        }

        internal string Id { get; }
        internal UiPalette Palette { get; }
        internal UiSkin Skin { get; }

        /// <summary>True for a theme that changes shapes as well as colors.</summary>
        internal bool Reshapes => Skin != UiSkin.Default;
    }

    /// <summary>
    /// The looks of the themes on sale, and the one in use. Eight are recolors: the default shapes in
    /// another palette. Four also swap the stock templates (corners, pills, hairlines) through a skin.
    /// A palette is not written out color by color: the grounds, faces and text of the default look
    /// are turned to the theme's hue (<see cref="Tinted"/>), with the steps of lightness between
    /// its layers widened by one rule, and only the accent and the section colors are picked by hand.
    /// </summary>
    internal static class UiThemeCatalog
    {
        private static readonly Dictionary<string, UiThemeLook> _looks = new Dictionary<string, UiThemeLook>(StringComparer.Ordinal);

        /// <summary>The id of the theme in use; null for the default look.</summary>
        internal static string CurrentId { get; private set; }

        /// <summary>The look of <paramref name="id"/>; null for the default look and for an id no longer on sale.</summary>
        internal static UiThemeLook Find(string id)
        {
            if (UiThemes.Find(id) == null) return null;
            if (!_looks.TryGetValue(id, out UiThemeLook look))
            {
                look = Build(id);
                _looks[id] = look;
            }

            return look;
        }

        /// <summary>
        /// Puts the theme <paramref name="id"/> in use: colors and shapes. Pages already built keep the old
        /// look until they are rebuilt, so call this before building, or rebuild after it.
        /// </summary>
        internal static void Apply(string id)
        {
            UiThemeLook look = Find(id);
            CurrentId = look?.Id;
            UiSkin.Current = look?.Skin;
            UiTheme.Apply(look?.Palette);
        }

        /// <summary>
        /// True while a tool holds the theme (<see cref="Pin"/>): the saved choice is not applied over it, so
        /// screenshots of a theme never read or change the player's own setting.
        /// </summary>
        internal static bool IsPinned { get; private set; }

        /// <summary>Applies <paramref name="id"/> and keeps it until play mode ends, whatever is saved.</summary>
        internal static void Pin(string id)
        {
            IsPinned = true;
            Apply(id);
        }

        /// <summary>Applies the saved choice at startup and on the way back from a live; nothing while pinned.</summary>
        internal static void ApplySaved(string id)
        {
            if (!IsPinned) Apply(id);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            CurrentId = null;
            IsPinned = false;
        }

        private static UiThemeLook Build(string id)
        {
            switch (id)
            {
                case UiThemes.SAKURA:
                    return Recolor(id, Tinted(335f, 1.4f, 1.1f), C(255, 150, 196), C(255, 170, 150), C(214, 150, 255), C(255, 120, 170), C(255, 184, 216));
                case UiThemes.MINT:
                    return Recolor(id, Tinted(165f, 1.4f), C(110, 236, 200), C(110, 200, 255), C(150, 170, 255), C(190, 240, 130), C(150, 240, 216));
                case UiThemes.AMBER:
                    return Recolor(id, Tinted(32f, 1.5f, 1.05f), C(255, 196, 110), C(255, 150, 96), C(255, 128, 150), C(240, 226, 110), C(255, 214, 150));
                case UiThemes.ABYSS:
                    return Recolor(id, Tinted(208f, 1.9f, 1.1f), C(96, 200, 255), C(90, 140, 255), C(150, 130, 255), C(90, 236, 220), C(140, 220, 255));
                case UiThemes.DUSK:
                    return Recolor(id, Tinted(268f, 1.6f, 1.15f), C(196, 160, 255), C(130, 160, 255), C(240, 140, 255), C(255, 150, 200), C(214, 186, 255));
                case UiThemes.CRIMSON:
                    return Recolor(id, Tinted(352f, 1.7f, 1.12f), C(255, 128, 128), C(255, 160, 110), C(240, 130, 220), C(255, 100, 150), C(255, 164, 164));
                case UiThemes.GRAPHITE:
                    return Recolor(id, Tinted(220f, 0.12f, 1.05f), C(226, 230, 236), C(150, 190, 236), C(190, 176, 236), C(236, 176, 200), C(236, 238, 242));
                case UiThemes.MIDNIGHT:
                    return Recolor(id, Tinted(228f, 1.2f, 0.6f, 2.2f), C(150, 200, 255), C(120, 156, 255), C(172, 146, 255), C(255, 150, 210), C(176, 206, 255));
                case UiThemes.FACET:
                    return new UiThemeLook(id,
                        Finish(Tinted(195f, 1.3f, 1.05f), C(110, 226, 255), C(100, 170, 255), C(170, 150, 255), C(110, 240, 200), C(160, 236, 255)),
                        new UiSkin { Corner = UiCorner.Cut, RadiusScale = 0.6f, PillRatio = 0.3f });
                case UiThemes.BLOCK:
                    return new UiThemeLook(id,
                        Finish(Tinted(240f, 0.2f, 0.85f, 1.7f), C(255, 222, 89), C(110, 170, 255), C(190, 140, 255), C(255, 120, 160), C(255, 230, 120)),
                        new UiSkin { RadiusMax = 6f, PillMax = 6f, OutlineWidth = 2f });
                case UiThemes.TICKET:
                    return new UiThemeLook(id,
                        Finish(Tinted(22f, 1.2f, 1.05f), C(255, 176, 136), C(255, 206, 120), C(236, 140, 196), C(255, 124, 130), C(255, 200, 170)),
                        new UiSkin { Corner = UiCorner.Scoop, RadiusScale = 0.55f, PillRatio = 0.28f });
                case UiThemes.LEAF:
                    return new UiThemeLook(id,
                        Finish(Tinted(135f, 1.3f), C(160, 236, 130), C(100, 220, 180), C(110, 196, 246), C(226, 236, 110), C(186, 240, 170)),
                        new UiSkin { Corner = UiCorner.Leaf, RadiusScale = 1.25f });
                default:
                    // A theme listed for sale with no look: null, which callers treat as the default look and the
                    // shop leaves off its shelf. Throwing here broke the shop's static catalog (X-E6).
                    return null;
            }
        }

        private static UiThemeLook Recolor(string id, UiPalette neutrals, Color32 accent, Color32 periwinkle, Color32 violet, Color32 rose,
            Color32 wordmark)
        {
            return new UiThemeLook(id, Finish(neutrals, accent, periwinkle, violet, rose, wordmark), null);
        }

        /// <summary>Adds the hand-picked colors to a tinted palette. Gold stays the coin's gold in every theme.</summary>
        private static UiPalette Finish(UiPalette palette, Color32 accent, Color32 periwinkle, Color32 violet, Color32 rose, Color32 wordmark)
        {
            palette.Accent = accent;
            Color.RGBToHSV(accent, out float hue, out float _, out float _);
            // The same recipe a jacket's glow follows (JacketPalette.From), a little deeper.
            palette.AccentGlow = Color.HSVToRGB(hue, 0.6f, 0.36f);
            palette.Periwinkle = periwinkle;
            palette.Violet = violet;
            palette.Rose = rose;
            palette.WordmarkAccent = wordmark;
            return palette;
        }

        /// <summary>How far a theme's faces stand above its ground, against the default look's steps.</summary>
        private const float SPREAD = 1.3f;

        /// <summary>
        /// The default palette with its grounds, faces and text turned to <paramref name="hue"/> (degrees).
        /// <paramref name="saturation"/> scales how much color they carry; <paramref name="value"/> scales the
        /// lightness of the dark layers only, so text keeps its contrast. <paramref name="spread"/> widens the
        /// steps of lightness from the ground up to each face, so cards and rows stand clear of the ground.
        /// </summary>
        private static UiPalette Tinted(float hue, float saturation, float value = 1f, float spread = SPREAD)
        {
            UiPalette source = UiPalette.Default;
            float h = Mathf.Repeat(hue / 360f, 1f);
            Color.RGBToHSV(source.Ground, out float _, out float _, out float floor);
            UiPalette palette = UiPalette.Default;
            palette.Ground = Turn(source.Ground, h, saturation, value);
            palette.Surface = Lift(source.Surface, h, saturation, value, floor, spread);
            palette.SurfaceSelected = Lift(source.SurfaceSelected, h, saturation, value, floor, spread);
            palette.SurfaceRaised = Lift(source.SurfaceRaised, h, saturation, value, floor, spread);
            palette.Card = Lift(source.Card, h, saturation, value, floor, spread);
            palette.CardGlass = Lift(source.CardGlass, h, saturation, value, floor, spread);
            palette.CoverPlaceholder = Lift(source.CoverPlaceholder, h, saturation, value, floor, spread);
            palette.Scrim = Turn(source.Scrim, h, saturation, value);
            palette.TextOnAccent = Turn(source.TextOnAccent, h, saturation, value);
            palette.NeutralGlow = Turn(source.NeutralGlow, h, saturation, 1f);
            palette.TextPrimary = Turn(source.TextPrimary, h, saturation, 1f);
            palette.TextSecondary = Turn(source.TextSecondary, h, saturation, 1f);
            palette.TextMuted = Turn(source.TextMuted, h, saturation, 1f);
            palette.NeutralAccent = Turn(source.NeutralAccent, h, saturation, 1f);
            return palette;
        }

        private static Color32 Turn(Color32 color, float hue, float saturation, float value)
        {
            Color.RGBToHSV(color, out float _, out float s, out float v);
            return Hsv(hue, s * saturation, v * value, color.a);
        }

        /// <summary>A face: turned like the ground, with its step of lightness above <paramref name="floor"/> scaled by <paramref name="spread"/>.</summary>
        private static Color32 Lift(Color32 color, float hue, float saturation, float value, float floor, float spread)
        {
            Color.RGBToHSV(color, out float _, out float s, out float v);
            return Hsv(hue, s * saturation, (floor + (v - floor) * spread) * value, color.a);
        }

        private static Color32 Hsv(float hue, float saturation, float value, byte alpha)
        {
            Color color = Color.HSVToRGB(hue, Mathf.Clamp01(saturation), Mathf.Clamp01(value));
            color.a = alpha / 255f;
            return color;
        }

        private static Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);
    }
}
