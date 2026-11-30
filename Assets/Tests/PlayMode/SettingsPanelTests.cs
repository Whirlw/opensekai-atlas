using System;
using System.Collections;
using NUnit.Framework;
using OpenSekai.App.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OpenSekai.Tests.PlayMode
{
    /// <summary>The settings dialog while it is on screen.</summary>
    public sealed class SettingsPanelTests
    {
        [UnityTest]
        public IEnumerator ATabBuiltWhileShowingDoesNotFlashItsRows()
        {
            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            LibrarySettingsPanel panel = LibrarySettingsPanel.Create(canvas.transform, null);
            try
            {
                panel.Show();
                yield return null;
                int rows = 0;
                foreach (LibrarySettingsPanel.SettingsTab tab in Enum.GetValues(typeof(LibrarySettingsPanel.SettingsTab)))
                {
                    // A fade steps by the frame's length, so a hitch from the previous page would hide one.
                    for (int i = 0; i < 120 && Time.unscaledDeltaTime > 0.05f; i++) yield return null;
                    Assert.That(Time.unscaledDeltaTime, Is.LessThanOrEqualTo(0.05f));
                    // Each page is built by the tap that first opens it, with the dialog already drawn.
                    panel.SelectTab(tab, true);
                    foreach (Button button in panel.GetComponentsInChildren<Button>())
                    {
                        if (button.transition != Selectable.Transition.ColorTint || !button.name.StartsWith("Row-")) continue;
                        rows++;
                        Assert.That(button.targetGraphic.canvasRenderer.GetColor().a, Is.Zero, tab + " / " + button.name);
                    }
                }

                Assert.That(rows, Is.GreaterThan(0));
            }
            finally
            {
                UnityEngine.Object.Destroy(canvas);
            }
        }
    }
}
