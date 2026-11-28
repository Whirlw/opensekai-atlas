using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>The plain buttons and anchor placement the practice controls and the library's mode card share.</summary>
    internal static class PracticeWidgets
    {
        internal static void Place(Transform control, float left, float bottom, float right, float top)
        {
            var rect = (RectTransform)control;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = new Vector2(4f, 4f);
            rect.offsetMax = new Vector2(-4f, -4f);
        }

        internal static Button Button(Transform parent, string id, string text, UnityEngine.Events.UnityAction action) =>
            LibraryWidgets.PillButton(id, parent, text, action, 160f, 54f, LibraryTheme.Colors.Control,
                LibraryTheme.Colors.TextPrimary, 22f);
    }
}
