using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>The plain pieces the practice controls are built from.</summary>
    internal static class PracticeWidgets
    {
        /// <summary>
        /// A filled shape over its own drop shadow. The shadow is a child and children draw over
        /// their parent, so the two are siblings under the rect the caller places.
        /// </summary>
        internal static RectTransform Raised(string id, Transform parent, float radius, Color32 color,
            float blur, float drop, byte opacity)
        {
            RectTransform root = LibraryUi.CreateRect(id, parent);
            LibraryWidgets.Shadow(root, radius, blur, drop, opacity);
            Image back = LibraryWidgets.Panel("Back", root, radius, color);
            back.raycastTarget = true;
            LibraryUi.Stretch(back.rectTransform);
            return root;
        }

        /// <summary>A button led by an icon; with no text the icon sits in the middle.</summary>
        internal static Button IconButton(Transform parent, string id, LibraryIcon icon, string text,
            UnityEngine.Events.UnityAction action, Color32 background, Color32 foreground, bool bold = false)
        {
            Button button = LibraryWidgets.PillButton(id, parent, text, action, 160f, 54f, background, foreground, 22f,
                bold ? TMPro.FontStyles.Bold : TMPro.FontStyles.Normal);
            Image image = LibraryWidgets.Icon(button.transform, icon, foreground, 24f);
            if (string.IsNullOrEmpty(text)) return button;
            LibraryWidgets.Place(image.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(34f, 0f), new Vector2(24f, 24f));
            var label = (RectTransform)button.transform.Find("Label");
            label.offsetMin = new Vector2(40f, 0f);
            label.offsetMax = new Vector2(-10f, 0f);
            return button;
        }
    }
}
