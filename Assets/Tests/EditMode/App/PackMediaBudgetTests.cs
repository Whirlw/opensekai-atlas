using System.IO;
using NUnit.Framework;
using OpenSekai.App.UI;
using UnityEngine;

namespace OpenSekai.Tests.EditMode
{
    public sealed class PackMediaBudgetTests
    {
        [Test]
        public void APreviewCardStopsDecodingPastItsBudgetUntilItCloses()
        {
            var host = new GameObject("PackMediaBudget");
            var media = new PackMedia(host);
            try
            {
                // 2048² RGBA is 16 MB: four fit in 64 MB, the fifth does not.
                long fit = PackMedia.PREVIEW_DECODE_BUDGET / (2048L * 2048 * 4);
                for (int i = 0; i < fit; i++) media.ReservePreview(2048, 2048);
                Assert.Throws<InvalidDataException>(() => media.ReservePreview(2048, 2048));
                Assert.Throws<InvalidDataException>(() => media.ReservePreview(2048, 2048), "a refused tile reserves nothing");
                media.ReleasePreview();
                Assert.DoesNotThrow(() => media.ReservePreview(2048, 2048), "closing the card frees its budget");
            }
            finally
            {
                media.Dispose();
                Object.DestroyImmediate(host);
            }
        }
    }
}
