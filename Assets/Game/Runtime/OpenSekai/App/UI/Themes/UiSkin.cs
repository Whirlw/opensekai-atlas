using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>How the corner of a frame is cut.</summary>
    internal enum UiCorner
    {
        /// <summary>A quarter circle: the default look.</summary>
        Round,

        /// <summary>A straight 45° cut.</summary>
        Cut,

        /// <summary>A quarter circle bitten out of the corner, like a ticket stub.</summary>
        Scoop,

        /// <summary>Round at the top left and the bottom right, nearly square at the other two.</summary>
        Leaf
    }

    /// <summary>
    /// The shapes of the interface's stock parts: what a theme changes beyond its colors. Only the
    /// named templates follow it: the radii of <see cref="LibraryTheme.Radius"/> and of
    /// <see cref="HomeTheme.Layout"/>, the pill of buttons, fields and tags, and the hairline around
    /// them. A shape drawn with a literal radius (illustrations, medals, avatars, dots and discs) is
    /// left as it is.
    /// <para>
    /// A radius that went through <see cref="Frame"/> or <see cref="Pill"/> is negative when the skin
    /// does not round its corners; <see cref="LibraryShapes"/> reads the sign as "cut this corner the
    /// skin's way". The default skin returns the radius unchanged, so the default look is untouched.
    /// </para>
    /// </summary>
    internal sealed class UiSkin
    {
        internal static readonly UiSkin Default = new UiSkin();

        private static UiSkin _current = Default;

        /// <summary>The skin in use; set by <see cref="UiThemeCatalog.Apply"/> before pages are built.</summary>
        internal static UiSkin Current
        {
            get => _current;
            set => _current = value ?? Default;
        }

        internal UiCorner Corner { get; set; } = UiCorner.Round;

        /// <summary>Multiplies every named radius.</summary>
        internal float RadiusScale { get; set; } = 1f;

        /// <summary>The largest corner a named radius may have, after scaling.</summary>
        internal float RadiusMax { get; set; } = float.MaxValue;

        /// <summary>A pill's corner as a share of its height: 0.5 is a true pill.</summary>
        internal float PillRatio { get; set; } = 0.5f;

        /// <summary>The largest corner a pill may have.</summary>
        internal float PillMax { get; set; } = float.MaxValue;

        /// <summary>Thickness of the hairline <see cref="LibraryWidgets.Outline"/> draws.</summary>
        internal float OutlineWidth { get; set; } = 1f;

        /// <summary>A named corner radius the way this skin draws it.</summary>
        internal float Frame(float radius) => Signed(Mathf.Min(radius * RadiusScale, RadiusMax));

        /// <summary>The corner of a pill-shaped control <paramref name="height"/> tall.</summary>
        internal float Pill(float height) => Signed(Mathf.Min(height * PillRatio, PillMax));

        private float Signed(float radius) => Corner == UiCorner.Round ? radius : -Mathf.Max(radius, 0.5f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => _current = Default;
    }
}
