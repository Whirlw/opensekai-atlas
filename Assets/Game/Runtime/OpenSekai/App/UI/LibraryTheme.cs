using System;
using LitMotion;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// Design tokens of the library page: every color, size, radius and animation timing the page
    /// uses comes from here, so the look is tuned in one place. Sizes are in canvas units at the
    /// 1920×1080 reference resolution.
    /// </summary>
    internal static class LibraryTheme
    {
        internal static class Colors
        {
            internal static readonly Color32 Ground = new Color32(12, 15, 20, 255);
            internal static readonly Color32 Surface = new Color32(21, 26, 34, 255);
            internal static readonly Color32 SurfaceSelected = new Color32(34, 42, 54, 255);
            internal static readonly Color32 SurfaceRaised = new Color32(27, 34, 44, 255);
            internal static readonly Color32 Control = new Color32(255, 255, 255, 15);
            internal static readonly Color32 ControlActive = new Color32(255, 255, 255, 41);
            internal static readonly Color32 Hairline = new Color32(255, 255, 255, 20);
            internal static readonly Color32 CoverPlaceholder = new Color32(37, 44, 56, 255);

            internal static readonly Color32 TextPrimary = new Color32(242, 244, 247, 255);
            internal static readonly Color32 TextSecondary = new Color32(197, 206, 218, 255);
            internal static readonly Color32 TextMuted = new Color32(154, 166, 181, 255);
            internal static readonly Color32 TextOnAccent = new Color32(12, 15, 20, 255);
            internal static readonly Color32 Warning = new Color32(245, 196, 81, 255);
            internal static readonly Color32 Danger = new Color32(245, 128, 128, 255);
            internal static readonly Color32 DangerSurface = new Color32(245, 128, 128, 36);

            /// <summary>Dims the page under a modal card.</summary>
            internal static readonly Color32 Scrim = new Color32(6, 8, 12, 196);

            /// <summary>Accent used until a jacket supplies its own.</summary>
            internal static readonly Color32 DefaultAccent = new Color32(157, 184, 255, 255);

            /// <summary>ALL PERFECT runs pink to violet to cyan. The result page and the library badges share it.</summary>
            internal static readonly Color32[] AllPerfectStops =
            {
                new Color32(255, 146, 214, 255),
                new Color32(186, 158, 255, 255),
                new Color32(112, 224, 255, 255)
            };
            internal static readonly Color32 AllPerfectGlow = new Color32(206, 150, 255, 100);
            internal static readonly Color32 AllPerfectInk = new Color32(36, 18, 58, 255);

            /// <summary>FULL COMBO is a gold ramp, light at the top.</summary>
            internal static readonly Color32 FullComboTop = new Color32(255, 238, 176, 255);
            internal static readonly Color32 FullComboBottom = new Color32(255, 176, 84, 255);
            internal static readonly Color32 FullComboGlow = new Color32(255, 190, 96, 90);
            internal static readonly Color32 FullComboInk = new Color32(74, 38, 4, 255);

            /// <summary>Ranked charts: the 详情 banner and the RANKED tag on list cells.</summary>
            internal static readonly Color32 Ranked = new Color32(255, 210, 122, 255);
            internal static readonly Color32 RankedLight = new Color32(255, 247, 222, 255);

            /// <summary>Each play mode owns one color: its square icon, and its whole row once it is on.</summary>
            internal static readonly Color32 ModeAuto = new Color32(112, 196, 255, 255);
            internal static readonly Color32 ModePractice = new Color32(126, 222, 150, 255);
            internal static readonly Color32 ModeConstantScroll = new Color32(190, 162, 255, 255);
            internal static readonly Color32 ModeDeath = new Color32(255, 112, 138, 255);
            internal static readonly Color32 ModePerfect = new Color32(255, 208, 96, 255);

            /// <summary>A solid color sampled along <see cref="AllPerfectStops"/>, 0 at pink and 1 at cyan.</summary>
            internal static Color AllPerfectAt(float position)
            {
                float scaled = Mathf.Clamp01(position) * (AllPerfectStops.Length - 1);
                int stop = Mathf.Min((int)scaled, AllPerfectStops.Length - 2);
                return Color.Lerp(AllPerfectStops[stop], AllPerfectStops[stop + 1], scaled - stop);
            }

            private static readonly Color32 _difficultyEasy = new Color32(123, 216, 143, 255);
            private static readonly Color32 _difficultyNormal = new Color32(124, 200, 245, 255);
            private static readonly Color32 _difficultyHard = new Color32(245, 196, 81, 255);
            private static readonly Color32 _difficultyExpert = new Color32(245, 154, 154, 255);
            private static readonly Color32 _difficultyMaster = new Color32(205, 166, 245, 255);
            private static readonly Color32 _difficultyAppend = new Color32(242, 176, 222, 255);

            /// <summary>Label color of a manifest <c>musicDifficultyType</c>; unknown types read as plain text.</summary>
            internal static Color32 Difficulty(string difficultyType)
            {
                if (string.Equals(difficultyType, "easy", StringComparison.OrdinalIgnoreCase)) return _difficultyEasy;
                if (string.Equals(difficultyType, "normal", StringComparison.OrdinalIgnoreCase)) return _difficultyNormal;
                if (string.Equals(difficultyType, "hard", StringComparison.OrdinalIgnoreCase)) return _difficultyHard;
                if (string.Equals(difficultyType, "expert", StringComparison.OrdinalIgnoreCase)) return _difficultyExpert;
                if (string.Equals(difficultyType, "master", StringComparison.OrdinalIgnoreCase)) return _difficultyMaster;
                if (string.Equals(difficultyType, "append", StringComparison.OrdinalIgnoreCase)) return _difficultyAppend;
                return TextSecondary;
            }
        }

        internal static class Spacing
        {
            internal const float XS = 4f;
            internal const float S = 8f;
            internal const float M = 16f;
            internal const float L = 24f;
            internal const float XL = 32f;
            internal const float PAGE_MARGIN = 64f;
        }

        internal static class Radius
        {
            internal const float CHIP = 8f;
            internal const float COVER_SMALL = 12f;
            internal const float ROW = 18f;
            internal const float PANEL = 24f;
        }

        /// <summary>
        /// The soft drop shadow under a jacket. Home cards use the same values so a card and a
        /// cover cast the same shadow, with the same thickness on every side.
        /// </summary>
        internal static class CoverShadow
        {
            internal const float BLUR = 28f;
            internal const float DROP = 4f;
            internal const byte OPACITY = 65;
        }

        internal static class FontSize
        {
            internal const float CAPTION = 18f;
            internal const float BODY = 20f;
            internal const float ROW_TITLE = 26f;
            internal const float PAGE_TITLE = 40f;
            internal const float DETAIL_TITLE = 46f;
            internal const float SCORE = 60f;
        }

        internal static class Layout
        {
            internal const float TOP_BAR_HEIGHT = 120f;
            internal const float CONTROL_HEIGHT = 72f;
            internal const float LIST_WIDTH = 860f;
            internal const float ROW_HEIGHT = 100f;
            internal const float ROW_SPACING = 8f;
            internal const float ROW_COVER_SIZE = 72f;
            internal const int GRID_COLUMNS = 4;
            internal const float GRID_SPACING_X = 20f;
            internal const float GRID_SPACING_Y = 24f;

            /// <summary>Height under a grid cover that holds the title line.</summary>
            internal const float GRID_TITLE_HEIGHT = 38f;

            internal const float DETAIL_COVER_SIZE = 380f;
            internal const float PRIMARY_BUTTON_HEIGHT = 88f;

            /// <summary>Height of a modal card's title area.</summary>
            internal const float MODAL_HEADER_HEIGHT = 112f;
            internal const float MODAL_PADDING = 40f;
            internal const float MODAL_BUTTON_HEIGHT = 76f;

            /// <summary>One line of a grouped settings section.</summary>
            internal const float SETTING_ROW_HEIGHT = 72f;
            internal const float SECTION_CAPTION_HEIGHT = 40f;
            internal const float SECTION_GAP = 24f;
        }

        /// <summary>
        /// Timings and easings for library animations. Cell binding during scroll applies its
        /// visual state directly; entrance animations are reserved for a new list.
        /// </summary>
        internal static class Motion
        {
            internal const float FAST = 0.15f;
            internal const float STANDARD = 0.22f;
            internal const float SLOW = 0.4f;

            /// <summary>Delay between consecutive rows when a list animates in.</summary>
            internal const float STAGGER = 0.025f;

            internal const float PRESS_SCALE = 0.97f;
            internal const float SELECTED_TILE_SCALE = 1.02f;
            internal const float SELECTED_ROW_SHIFT = 14f;

            /// <summary>Seconds the old preview takes to fade out and the new one to fade in.</summary>
            internal const float PREVIEW_FADE = 0.5f;

            internal const Ease ENTER_EASE = Ease.OutCubic;
            internal const Ease EXIT_EASE = Ease.InCubic;
            internal const Ease SELECT_EASE = Ease.OutBack;
            internal const Ease FADE_EASE = Ease.OutQuad;
        }
    }
}
