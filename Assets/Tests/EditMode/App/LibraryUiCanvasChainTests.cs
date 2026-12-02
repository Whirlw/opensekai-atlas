using NUnit.Framework;
using OpenSekai.App.UI;
using UnityEngine;

namespace OpenSekai.Tests.EditMode
{
    public sealed class LibraryUiCanvasChainTests
    {
        [Test]
        public void AClosedNestedCanvasHidesWhatIsInsideItThoughTheRootIsShown()
        {
            var page = new GameObject("Page", typeof(RectTransform), typeof(Canvas));
            var loose = new GameObject("Loose");
            try
            {
                var picker = new GameObject("Picker", typeof(RectTransform), typeof(Canvas));
                picker.transform.SetParent(page.transform, false);
                var medal = new GameObject("Medal", typeof(RectTransform));
                medal.transform.SetParent(picker.transform, false);

                Canvas[] chain = LibraryUi.CanvasChainOf(medal.transform);
                Assert.That(chain.Length, Is.EqualTo(2));
                Assert.That(LibraryUi.IsChainShown(chain), Is.True);

                // MedalPicker's stayAwake closes by switching only its own canvas off (R-I8).
                picker.GetComponent<Canvas>().enabled = false;
                Assert.That(LibraryUi.IsChainShown(chain), Is.False);
                Assert.That(LibraryUi.IsShown(page.GetComponent<Canvas>()), Is.True, "the root alone still reads as shown");

                picker.GetComponent<Canvas>().enabled = true;
                page.GetComponent<Canvas>().enabled = false;
                Assert.That(LibraryUi.IsChainShown(chain), Is.False);
                Assert.That(LibraryUi.IsChainShown(LibraryUi.CanvasChainOf(loose.transform)), Is.True,
                    "no canvas at all is not a hidden page");
            }
            finally
            {
                Object.DestroyImmediate(page);
                Object.DestroyImmediate(loose);
            }
        }
    }
}
