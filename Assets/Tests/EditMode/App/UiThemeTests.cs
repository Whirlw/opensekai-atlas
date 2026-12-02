using System.Linq;
using NUnit.Framework;
using OpenSekai.App.UI;
using OpenSekai.Shared.UI;
using Sekai;
using UnityEngine;

namespace OpenSekai.Tests.EditMode
{
    /// <summary>The themes on sale: each has a look, a shelf item and readable text, and taking one off leaves no trace.</summary>
    public sealed class UiThemeTests
    {
        [TearDown]
        public void TearDown() => UiThemeCatalog.Apply(null);

        [Test]
        public void EveryThemeOnSaleHasALookAndAShelfItem()
        {
            Assert.That(UiThemes.All.Count, Is.EqualTo(12));
            Assert.That(UiThemes.All.Select(theme => theme.Id).Distinct().Count(), Is.EqualTo(12));
            Assert.That(UiThemes.All.Count(theme => theme.Reshapes), Is.EqualTo(4));
            foreach (UiThemeListing theme in UiThemes.All)
            {
                UiThemeLook look = UiThemeCatalog.Find(theme.Id);
                Assert.That(look, Is.Not.Null, theme.Id);
                Assert.That(look.Reshapes, Is.EqualTo(theme.Reshapes), theme.Id + " reshapes exactly when its listing says so");
                Assert.That(theme.Price, Is.EqualTo(theme.Reshapes ? UiThemes.RESHAPE_PRICE : UiThemes.RECOLOR_PRICE), theme.Id);

                ShopItem item = ShopCatalog.Listed.Find(UiThemes.ItemId(theme.Id));
                Assert.That(item, Is.Not.Null, theme.Id);
                Assert.That(item.Category, Is.EqualTo(ShopCategory.Theme));
                Assert.That(item.ThemeId, Is.EqualTo(theme.Id));
                Assert.That(item.Price, Is.EqualTo(theme.Price));
                Assert.That(item.Title, Is.Not.EqualTo(theme.Id), theme.Id + " has a name of its own");
                Assert.That(item.Description, Is.Not.Empty, theme.Id);
            }

            Assert.That(ShopCatalog.Listed.Count(ShopCategory.Theme), Is.EqualTo(12));
            Assert.That(UiThemeCatalog.Find(null), Is.Null);
            Assert.That(UiThemeCatalog.Find("no-such-theme"), Is.Null);
        }

        [Test]
        public void AThemeWithNoLookIsTheDefaultLookRatherThanAnError()
        {
            // The shop's catalog is built in a static list: a theme listed for sale without a look used to throw
            // there and take the whole shop down; now it is left off the shelf (X-E6).
            var build = typeof(UiThemeCatalog).GetMethod("Build",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(build.Invoke(null, new object[] { "no-such-theme" }), Is.Null);
        }

        [Test]
        public void EveryThemeKeepsItsTextReadable()
        {
            foreach (UiThemeListing theme in UiThemes.All)
            {
                UiPalette colors = UiThemeCatalog.Find(theme.Id).Palette;
                Assert.That(Contrast(colors.TextPrimary, colors.Ground), Is.GreaterThan(12f), theme.Id + ": titles on the ground");
                Assert.That(Contrast(colors.TextSecondary, colors.Card), Is.GreaterThan(7f), theme.Id + ": body text on a card");
                Assert.That(Contrast(colors.TextMuted, colors.SurfaceSelected), Is.GreaterThan(4.5f), theme.Id + ": captions on a selected row");
                Assert.That(Contrast(colors.TextOnAccent, colors.Accent), Is.GreaterThan(7f), theme.Id + ": the label of an accent button");
                Assert.That(Contrast(colors.TextOnAccent, colors.TextPrimary), Is.GreaterThan(12f), theme.Id + ": the label of a white button");
                Assert.That(Contrast(colors.Card, colors.Ground), Is.GreaterThan(1.1f), theme.Id + ": a card lifts off the ground");
                Assert.That(Contrast(colors.SurfaceSelected, colors.Surface), Is.GreaterThan(1.2f), theme.Id + ": a selected row stands out of its list");
            }
        }

        [Test]
        public void ApplyingAThemeChangesTheTokensAndTakingItOffRestoresThem()
        {
            Color32 ground = LibraryTheme.Colors.Ground;
            Color32 accent = LibraryTheme.Colors.DefaultAccent;
            Color32 rose = HomeTheme.Colors.Rose;
            float row = LibraryTheme.Radius.ROW;
            int changes = 0;
            void Count() => changes++;
            UiTheme.Changed += Count;
            try
            {
                UiThemeCatalog.Apply(UiThemes.AMBER);
                Assert.That(UiThemeCatalog.CurrentId, Is.EqualTo(UiThemes.AMBER));
                Assert.That(LibraryTheme.Colors.Ground, Is.Not.EqualTo(ground));
                Assert.That(LibraryTheme.Colors.DefaultAccent, Is.Not.EqualTo(accent));
                Assert.That(HomeTheme.Colors.Rose, Is.Not.EqualTo(rose));
                Assert.That(JacketPalette.Default.Accent, Is.EqualTo(LibraryTheme.Colors.DefaultAccent), "a page without a jacket takes the theme's accent");
                Assert.That(HomeTheme.Colors.Gold, Is.EqualTo(UiPalette.Default.Gold), "gold is the coin's in every theme");
                Assert.That(LibraryTheme.Colors.Difficulty("master"), Is.EqualTo(UiPalette.Difficulty("master").Value), "difficulty colors are not a theme's");
                Assert.That(LibraryTheme.Radius.ROW, Is.EqualTo(row), "a recolor leaves the shapes alone");
                Assert.That(changes, Is.EqualTo(1));

                UiThemeCatalog.Apply("no-such-theme");
                Assert.That(UiThemeCatalog.CurrentId, Is.Null, "an id no longer on sale is the default look");
                Assert.That(LibraryTheme.Colors.Ground, Is.EqualTo(ground));
                Assert.That(LibraryTheme.Colors.DefaultAccent, Is.EqualTo(accent));
                Assert.That(HomeTheme.Colors.Rose, Is.EqualTo(rose));
            }
            finally
            {
                UiTheme.Changed -= Count;
            }
        }

        [Test]
        public void AReshapingThemeCutsTheNamedCornersAndOnlyThose()
        {
            Sprite round = LibraryShapes.RoundedRect(LibraryTheme.Radius.ROW);
            Assert.That(LibraryTheme.Radius.ROW, Is.EqualTo(18f));
            Assert.That(LibraryTheme.Radius.Pill(72f), Is.EqualTo(36f));

            UiThemeCatalog.Apply(UiThemes.FACET);
            Assert.That(UiSkin.Current.Corner, Is.EqualTo(UiCorner.Cut));
            Assert.That(LibraryTheme.Radius.ROW, Is.LessThan(0f), "a cut corner travels as a negative radius");
            Assert.That(LibraryTheme.Radius.Pill(72f), Is.EqualTo(-72f * 0.3f).Within(0.001f));
            Assert.That(LibraryTheme.Radius.Grow(LibraryTheme.Radius.ROW, 3f), Is.EqualTo(LibraryTheme.Radius.ROW - 3f), "growing keeps the sign");
            Sprite cut = LibraryShapes.RoundedRect(LibraryTheme.Radius.ROW);
            Assert.That(cut, Is.Not.SameAs(round));
            Assert.That(LibraryShapes.TryGetFrameRadius(cut, out float framed), Is.True);
            Assert.That(framed, Is.EqualTo(LibraryTheme.Radius.ROW));
            Assert.That(LibraryShapes.RoundedRect(18f), Is.SameAs(round), "a literal radius is still a round corner: illustrations do not change");
            Assert.That(Corner(cut), Is.EqualTo(0), "the very corner of a cut frame is empty");
            Assert.That(Corner(LibraryShapes.Ring(LibraryTheme.Radius.ROW, 1f)), Is.EqualTo(0));

            UiThemeCatalog.Apply(UiThemes.BLOCK);
            Assert.That(LibraryTheme.Radius.CARD, Is.EqualTo(6f), "the block theme caps every corner");
            Assert.That(LibraryTheme.Radius.Pill(72f), Is.EqualTo(6f));
            Assert.That(UiSkin.Current.OutlineWidth, Is.EqualTo(2f));

            UiThemeCatalog.Apply(null);
            Assert.That(UiSkin.Current, Is.SameAs(UiSkin.Default));
            Assert.That(LibraryShapes.RoundedRect(LibraryTheme.Radius.ROW), Is.SameAs(round));
        }

        [Test]
        public void EveryCornerKindDrawsAFrameThatIsSolidInTheMiddle()
        {
            foreach (UiCorner corner in new[] { UiCorner.Round, UiCorner.Cut, UiCorner.Scoop, UiCorner.Leaf })
            {
                Sprite frame = LibraryShapes.Frame(corner, 12f);
                Texture2D texture = Readable(frame);
                Assert.That(texture.GetPixel(texture.width / 2, texture.height / 2).a, Is.EqualTo(1f).Within(0.01f), corner + ": the middle is filled");
                Assert.That(texture.GetPixel(texture.width / 2, 0).a, Is.GreaterThan(0.4f), corner + ": the edge between two corners is filled");
                Assert.That(frame.border.x, Is.EqualTo(texture.width / 2 - 1), corner + ": the nine-slice border is the corner");

                Sprite ring = LibraryShapes.FrameRing(corner, 12f, 1f);
                Assert.That(Readable(ring).GetPixel(ring.texture.width / 2, ring.texture.height / 2).a, Is.EqualTo(0f).Within(0.01f), corner + ": a ring is hollow");
                Assert.That(Readable(ring).GetPixel(ring.texture.width / 2, 0).a, Is.GreaterThan(0.4f), corner + ": a ring has its edge");
            }

            // A leaf keeps the top left round and the top right nearly square. Texture rows run bottom to top.
            Texture2D leaf = Readable(LibraryShapes.Frame(UiCorner.Leaf, 12f));
            Assert.That(leaf.GetPixel(2, leaf.height - 3).a, Is.LessThan(0.1f), "top left: rounded away");
            Assert.That(leaf.GetPixel(leaf.width - 3, leaf.height - 3).a, Is.GreaterThan(0.9f), "top right: filled nearly to the corner");
        }

        private static int Corner(Sprite sprite) => Mathf.RoundToInt(Readable(sprite).GetPixel(0, 0).a * 255f);

        /// <summary>Shape textures are uploaded and dropped from memory; this reads one back from the GPU.</summary>
        private static Texture2D Readable(Sprite sprite)
        {
            Texture2D source = sprite.texture;
            RenderTexture target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            UnityEngine.Graphics.Blit(source, target);
            RenderTexture.active = target;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point };
            copy.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            return copy;
        }

        /// <summary>WCAG contrast ratio of two opaque colors.</summary>
        private static float Contrast(Color32 a, Color32 b)
        {
            float first = Luminance(a);
            float second = Luminance(b);
            return (Mathf.Max(first, second) + 0.05f) / (Mathf.Min(first, second) + 0.05f);
        }

        private static float Luminance(Color32 color)
        {
            float Channel(byte value)
            {
                float c = value / 255f;
                return c <= 0.03928f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
            }

            return 0.2126f * Channel(color.r) + 0.7152f * Channel(color.g) + 0.0722f * Channel(color.b);
        }
    }
}
