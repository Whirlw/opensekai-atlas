using NUnit.Framework;
using OpenSekai.App.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.Tests.EditMode
{
    public sealed class RowButtonShapeTests
    {
        [Test]
        public void ARowsPressLightTakesTheCornersOfTheBackgroundUnderIt()
        {
            var root = new GameObject("Rows", typeof(RectTransform));
            try
            {
                RectTransform row = LibraryUi.CreateRect("Row", root.transform);
                Image background = LibraryWidgets.Panel("Background", row, LibraryTheme.Radius.ROW, LibraryTheme.Colors.Control);
                LibraryUi.Stretch(background.rectTransform);
                Button button = PackWidgets.RowButton(row, null);
                var hit = (Image)button.targetGraphic;
                Assert.That((hit.sprite, hit.type), Is.EqualTo((background.sprite, Image.Type.Sliced)));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ASurfaceRowsPressLightTakesTheSurfacesOwnCorners()
        {
            var root = new GameObject("Rows", typeof(RectTransform));
            try
            {
                Image surface = LibraryWidgets.Panel("Surface", root.transform, 24f, Color.white);
                LibraryWidgets.Outline(surface, 24f);
                var hit = (Image)PackWidgets.RowButton(surface.rectTransform, null).targetGraphic;
                Assert.That((hit.sprite, hit.type), Is.EqualTo((surface.sprite, Image.Type.Sliced)));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ARowWithNothingRoundUnderItStillLightsWholly()
        {
            var root = new GameObject("Rows", typeof(RectTransform));
            try
            {
                RectTransform row = LibraryUi.CreateRect("Row", root.transform);
                var hit = (Image)PackWidgets.RowButton(row, null).targetGraphic;
                Assert.That(hit.sprite, Is.Null);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
