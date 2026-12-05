using System.Collections.Generic;
using NUnit.Framework;
using OpenSekai.MaterialPacks;
using OpenSekai.NextSekai;
using OpenSekai.NextSekai.Live;
using Sekai;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OpenSekai.Tests.PlayMode
{
    /// <summary>
    /// A resource pack's note art and stage art drawn over the dynamic stage's atlas on the GPU
    /// (<see cref="NextSekaiSkinPatch"/>), read back pixel by pixel.
    /// </summary>
    public sealed class NextSekaiSkinPatchTests
    {
        private static readonly Color32 _atlasColor = new Color32(40, 120, 200, 255);
        private static readonly Color32 _tapArt = new Color32(200, 90, 30, 255);
        private static readonly Color32 _arrowArt = new Color32(60, 180, 90, 255);
        private static readonly Color32 _lineArt = new Color32(230, 230, 160, 255);

        private readonly List<Object> _objects = new List<Object>();
        private LiveNoteSkin _skin;
        private LiveSpriteSkin _lane;

        [TearDown]
        public void TearDown()
        {
            _skin?.Dispose();
            _skin = null;
            _lane?.Dispose();
            _lane = null;
            foreach (Object item in _objects) Object.Destroy(item);
            _objects.Clear();
        }

        [Test]
        public void PackArtReplacesItsRegionsAndLeavesTheRestOfTheAtlas()
        {
            Texture2D atlas = Solid(NextSekaiSkinLayout.WIDTH, NextSekaiSkinLayout.HEIGHT, _atlasColor, owned: true);
            _skin = new LiveNoteSkin();
            _skin.Bind("notes.notes_2", Solid(64, 32, _tapArt), new MaterialSpriteSlot { Width = 64, Height = 32 });
            // The arrow art over the tap art; the slice, measured from the top as a pack writes it, takes the arrow half.
            Texture2D split = Solid(40, 40, _tapArt);
            for (int y = 20; y < 40; y++)
                for (int x = 0; x < 40; x++) split.SetPixel(x, y, _arrowArt);
            split.Apply();
            _skin.Bind("notes.notes_flick_arrow_03_diagonal", split,
                new MaterialSpriteSlot { Width = 40, Height = 40, NoteSlice = new float[] { 0, 0, 40, 20 } });
            _skin.Bind("notes.line.long", Solid(8, 8, _lineArt), new MaterialSpriteSlot { Width = 8, Height = 8 });
            // Not a slot the stage draws.
            _skin.Bind("notes.line.guide", Solid(8, 8, _lineArt), new MaterialSpriteSlot { Width = 8, Height = 8 });

            using NextSekaiSkinPatch patch = NextSekaiSkinPatch.Create(atlas, _skin);
            Assert.That(patch, Is.Not.Null);
            Assert.That(patch.SlotCount, Is.EqualTo(3));
            Texture2D pixels = Read(patch.Texture);

            SkinRegion tap = NextSekaiSkinLayout.Of(SkinPiece.TapNote);
            AssertPixel(pixels, tap.X + tap.Width / 2, tap.Y + tap.Height / 2, _tapArt, "the tap cell");
            AssertPixel(pixels, tap.X + 1, tap.Y + 1, _tapArt, "the tap cell's first row of art");
            AssertPixel(pixels, tap.X + tap.Width - 2, tap.Y + tap.Height - 2, _tapArt, "the tap cell's last row of art");
            Assert.That(Alpha(pixels, tap.X + tap.Width / 2, tap.Y), Is.LessThan(0.02f), "the tap cell's clear first row");
            Assert.That(Alpha(pixels, tap.X + tap.Width / 2, tap.Y + tap.Height - 1), Is.LessThan(0.02f), "the clear last row");
            Assert.That(Alpha(pixels, tap.X - 2, tap.Y + tap.Height / 2), Is.LessThan(0.02f), "the gutter");

            SkinRegion arrow = NextSekaiSkinLayout.Arrow(3, true, false);
            AssertPixel(pixels, arrow.X + arrow.Width / 2, arrow.Y + 2, _arrowArt, "the arrow's top");
            AssertPixel(pixels, arrow.X + arrow.Width / 2, arrow.Y + arrow.Height - 3, _arrowArt, "the arrow's bottom");

            SkinRegion line = NextSekaiSkinLayout.Of(SkinPiece.HoldLine);
            AssertPixel(pixels, line.X + line.Width / 2, line.Y + line.Height / 2, _lineArt, "the hold line");

            SkinRegion critical = NextSekaiSkinLayout.Of(SkinPiece.CriticalNote);
            AssertPixel(pixels, critical.X + critical.Width / 2, critical.Y + critical.Height / 2, _atlasColor, "the critical cell");
            SkinRegion simultaneous = NextSekaiSkinLayout.Of(SkinPiece.SimultaneousLine);
            AssertPixel(pixels, simultaneous.X + simultaneous.Width / 2, simultaneous.Y + simultaneous.Height / 2, _atlasColor,
                "the simultaneous line");
        }

        [Test]
        public void ThePackLanesStageSlotsReplaceTheirPiecesAndTheLiveViewsLayersDoNot()
        {
            Texture2D atlas = Solid(NextSekaiSkinLayout.WIDTH, NextSekaiSkinLayout.HEIGHT, _atlasColor, owned: true);
            _lane = new LiveSpriteSkin();
            _lane.Bind(MaterialLaneSlots.STAGE_FLOOR, Solid(32, 64, _tapArt), new MaterialSpriteSlot { Width = 32, Height = 64 });
            // The bar in the lower half of a taller image, taken by its rect, measured from the top as a pack writes it.
            Texture2D bar = Solid(40, 40, _tapArt);
            for (int y = 0; y < 20; y++)
                for (int x = 0; x < 40; x++) bar.SetPixel(x, y, _lineArt);
            bar.Apply();
            _lane.Bind(MaterialLaneSlots.STAGE_JUDGE_LINE, bar,
                new MaterialSpriteSlot { Width = 40, Height = 40, Rect = new[] { 0, 20, 40, 20 } });
            // The live view's own layers are in its perspective, not the stage's.
            _lane.Bind(MaterialLaneSlots.BASE, Solid(8, 8, _arrowArt), new MaterialSpriteSlot { Width = 8, Height = 8 });
            _lane.Bind(MaterialLaneSlots.JUDGE_LINE, Solid(8, 8, _arrowArt), new MaterialSpriteSlot { Width = 8, Height = 8 });

            using NextSekaiSkinPatch patch = NextSekaiSkinPatch.Create(atlas, null, _lane);
            Assert.That(patch, Is.Not.Null);
            Assert.That(patch.SlotCount, Is.EqualTo(2));
            Texture2D pixels = Read(patch.Texture);

            SkinRegion floor = NextSekaiSkinLayout.Of(SkinPiece.StageFloor);
            AssertPixel(pixels, floor.X + floor.Width / 2, floor.Y + 1, _tapArt, "the floor's top");
            AssertPixel(pixels, floor.X + floor.Width / 2, floor.Y + floor.Height - 2, _tapArt, "the floor's bottom");
            SkinRegion judge = NextSekaiSkinLayout.Of(SkinPiece.JudgeBar);
            AssertPixel(pixels, judge.X + judge.Width / 2, judge.Y + 2, _lineArt, "the judgement line's top");
            AssertPixel(pixels, judge.X + judge.Width / 2, judge.Y + judge.Height - 3, _lineArt, "the judgement line's bottom");
            foreach (SkinPiece kept in new[] { SkinPiece.StageDivider, SkinPiece.StageBorder, SkinPiece.JudgeTick })
            {
                SkinRegion region = NextSekaiSkinLayout.Of(kept);
                AssertPixel(pixels, region.X + region.Width / 2, region.Y + region.Height / 2, _atlasColor, kept.ToString());
            }
        }

        [Test]
        public void APackWithoutTheStagesSlotsLeavesTheAtlasAsItIs()
        {
            Texture2D atlas = Solid(8, 8, _atlasColor, owned: true);
            Assert.That(NextSekaiSkinPatch.Create(atlas, null), Is.Null);
            _skin = new LiveNoteSkin();
            _skin.Bind("notes.line.guide", Solid(8, 8, _lineArt), new MaterialSpriteSlot { Width = 8, Height = 8 });
            Assert.That(NextSekaiSkinPatch.Create(atlas, _skin), Is.Null);
            _lane = new LiveSpriteSkin();
            _lane.Bind(MaterialLaneSlots.BASE, Solid(8, 8, _lineArt), new MaterialSpriteSlot { Width = 8, Height = 8 });
            Assert.That(NextSekaiSkinPatch.Create(atlas, null, _lane), Is.Null);
        }

        /// <param name="owned">Whether the test destroys it; the textures bound to the skin are the skin's.</param>
        private Texture2D Solid(int width, int height, Color32 color, bool owned = false)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
            texture.SetPixels32(pixels);
            texture.Apply();
            if (owned) _objects.Add(texture);
            return texture;
        }

        private Texture2D Read(Texture texture)
        {
            var target = (RenderTexture)texture;
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            pixels.Apply();
            RenderTexture.active = previous;
            _objects.Add(pixels);
            return pixels;
        }

        /// <summary>The pixel <paramref name="y"/> rows from the top, as the atlas regions are measured.</summary>
        private static Color Pixel(Texture2D pixels, int x, int y) => pixels.GetPixel(x, pixels.height - 1 - y);

        private static float Alpha(Texture2D pixels, int x, int y) => Pixel(pixels, x, y).a;

        private static void AssertPixel(Texture2D pixels, int x, int y, Color32 expected, string where)
        {
            Color actual = Pixel(pixels, x, y);
            Color want = expected;
            Assert.That(Mathf.Abs(actual.r - want.r) + Mathf.Abs(actual.g - want.g) + Mathf.Abs(actual.b - want.b)
                + Mathf.Abs(actual.a - want.a), Is.LessThan(0.04f), $"{where} at ({x}, {y}) is {actual}");
        }
    }
}
