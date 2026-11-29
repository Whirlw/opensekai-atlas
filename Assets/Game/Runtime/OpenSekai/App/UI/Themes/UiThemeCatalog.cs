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
    /// are turned to the theme's hue (<see cref="Tinted"/>), so every theme keeps the same steps of
    /// lightness between its layers, and only the accent and the section colors are picked by hand.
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
                    return Recolor(id, Tinted(335f, 0.9f), C(255, 170, 205), C(255, 150, 190), C(226, 150, 255), C(255, 128, 160), C(255, 184, 216));
                case UiThemes.MINT:
                    return Recolor(id, Tinted(168f, 0.95f), C(140, 236, 210), C(110, 214, 200), C(130, 200, 255), C(160, 240, 170), C(150, 240, 216));
                case UiThemes.AMBER:
                    return Recolor(id, Tinted(32f, 0.9f), C(255, 206, 140), C(255, 180, 110), C(255, 150, 120), C(255, 222, 130), C(255, 214, 150));
                case UiThemes.ABYSS:
                    return Recolor(id, Tinted(205f, 1.35f, 0.9f), C(120, 214, 255), C(90, 170, 255), C(110, 130, 255), C(110, 230, 235), C(140, 220, 255));
                case UiThemes.DUSK:
                    return Recolor(id, Tinted(268f, 1.1f), C(200, 170, 255), C(150, 150, 255), C(196, 140, 255), C(255, 150, 230), C(214, 186, 255));
                case UiThemes.CRIMSON:
                    return Recolor(id, Tinted(352f, 1f), C(255, 150, 150), C(255, 140, 120), C(255, 120, 160), C(255, 110, 130), C(255, 164, 164));
                case UiThemes.GRAPHITE:
                    return Recolor(id, Tinted(220f, 0.12f), C(226, 230, 236), C(176, 190, 210), C(196, 196, 214), C(214, 196, 204), C(236, 238, 242));
                case UiThemes.MIDNIGHT:
                    return Recolor(id, Tinted(225f, 0.6f, 0.5f), C(150, 200, 255), C(120, 156, 255), C(172, 146, 255), C(255, 150, 210), C(176, 206, 255));
                case UiThemes.FACET:
                    return new UiThemeLook(id,
                        Finish(Tinted(195f, 0.7f), C(130, 232, 255), C(100, 190, 255), C(150, 170, 255), C(120, 240, 220), C(160, 236, 255)),
                        new UiSkin { Corner = UiCorner.Cut, RadiusScale = 0.6f, PillRatio = 0.3f });
                case UiThemes.BLOCK:
                    return new UiThemeLook(id,
                        Finish(Tinted(240f, 0.15f, 0.75f), C(255, 222, 89), C(120, 170, 255), C(190, 150, 255), C(255, 130, 170), C(255, 230, 120)),
                        new UiSkin { RadiusMax = 6f, PillMax = 6f, OutlineWidth = 2f });
                case UiThemes.TICKET:
                    return new UiThemeLook(id,
                        Finish(Tinted(28f, 0.6f), C(255, 186, 150), C(255, 170, 130), C(240, 150, 190), C(255, 140, 150), C(255, 200, 170)),
                        new UiSkin { Corner = UiCorner.Scoop, RadiusScale = 0.55f, PillRatio = 0.28f });
                case UiThemes.LEAF:
                    return new UiThemeLook(id,
                        Finish(Tinted(140f, 0.8f), C(170, 236, 150), C(120, 220, 170), C(120, 200, 240), C(220, 236, 130), C(186, 240, 170)),
                        new UiSkin { Corner = UiCorner.Leaf, RadiusScale = 1.25f });
                default:
                    throw new ArgumentOutOfRangeException(nameof(id), id, "A theme on sale has no look.");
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

        /// <summary>
        /// The default palette with its grounds, faces and text turned to <paramref name="hue"/> (degrees).
        /// <paramref name="saturation"/> scales how much color they carry; <paramref name="value"/> scales the
        /// lightness of the dark layers only, so text keeps its contrast.
        /// </summary>
        private static UiPalette Tinted(float hue, float saturation, float value = 1f)
        {
            UiPalette source = UiPalette.Default;
            float h = Mathf.Repeat(hue / 360f, 1f);
            UiPalette palette = UiPalette.Default;
            palette.Ground = Turn(source.Ground, h, saturation, value);
            palette.Surface = Turn(source.Surface, h, saturation, value);
            palette.SurfaceSelected = Turn(source.SurfaceSelected, h, saturation, value);
            palette.SurfaceRaised = Turn(source.SurfaceRaised, h, saturation, value);
            palette.Card = Turn(source.Card, h, saturation, value);
            palette.CardGlass = Turn(source.CardGlass, h, saturation, value);
            palette.CoverPlaceholder = Turn(source.CoverPlaceholder, h, saturation, value);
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
            Color turned = Color.HSVToRGB(hue, Mathf.Clamp01(s * saturation), Mathf.Clamp01(v * value));
            turned.a = color.a / 255f;
            return turned;
        }

        private static Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);
    }
}
