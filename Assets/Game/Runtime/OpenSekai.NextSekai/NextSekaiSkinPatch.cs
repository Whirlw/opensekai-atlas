using System;
using System.Collections.Generic;
using Sekai;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OpenSekai.NextSekai.Live
{
    /// <summary>
    /// The note skin's dynamic-stage atlas with a resource pack's art drawn over it: a render texture holding the atlas,
    /// where every note slot and stage slot the pack replaces (<see cref="NextSekaiSkinSlots"/>) has the pack's art in
    /// its region, scaled to the region's size. Drawn once when the run starts, again only if the GPU loses the texture.
    /// </summary>
    internal sealed class NextSekaiSkinPatch : IDisposable
    {
        private static readonly int _sourceProperty = Shader.PropertyToID("_Source");

        private readonly Texture _atlas;
        private readonly LiveNoteSkin _notes;
        private readonly LiveSpriteSkin _lane;
        private readonly Material _material;
        private readonly RenderTexture _texture;

        private NextSekaiSkinPatch(Texture atlas, LiveNoteSkin notes, LiveSpriteSkin lane, Shader shader, int slots)
        {
            _atlas = atlas;
            _notes = notes;
            _lane = lane;
            SlotCount = slots;
            _material = new Material(shader) { name = "NextSekaiSkinPatch" };
            _texture = new RenderTexture(NextSekaiSkinLayout.WIDTH, NextSekaiSkinLayout.HEIGHT, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Default)
            {
                name = "NextSekaiSkin",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
            };
            Draw();
        }

        /// <summary>The atlas with the pack's art; the stage draws with it.</summary>
        public Texture Texture => _texture;

        /// <summary>The note and stage slots the pack replaces.</summary>
        public int SlotCount { get; }

        /// <summary>
        /// The atlas with the note art of <paramref name="notes"/> and the stage art of <paramref name="lane"/> drawn
        /// over it, or null when they replace none of the stage's slots and the stage draws the atlas as it is.
        /// </summary>
        public static NextSekaiSkinPatch Create(Texture atlas, LiveNoteSkin notes, LiveSpriteSkin lane = null)
        {
            int slots = Count(notes, NextSekaiSkinSlots.All) + Count(lane, NextSekaiSkinSlots.Stage);

            if (slots == 0) return null;
            Shader shader = ResourceCatalog.NextSekaiSkinPatchShader.Load();
            if (shader == null)
            {
                Debug.LogError("The skin patch shader is missing; the dynamic stage draws the built-in art.");
                return null;
            }

            return new NextSekaiSkinPatch(atlas, notes, lane, shader, slots);
        }

        private static int Count(LiveSpriteSkin skin, IReadOnlyList<NextSekaiSkinSlot> slots)
        {
            if (skin == null) return 0;
            int count = 0;
            foreach (NextSekaiSkinSlot slot in slots)
            {
                if (skin.TryGetArt(slot.Key, out _, out _)) count++;
            }

            return count;
        }

        /// <summary>Draws the atlas again when the GPU lost the texture; true when it did.</summary>
        public bool Restore()
        {
            if (_texture.IsCreated()) return false;
            Draw();
            return true;
        }

        private void Draw()
        {
            if (!_texture.IsCreated()) _texture.Create();
            Graphics.Blit(_atlas, _texture);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _texture;
            GL.PushMatrix();
            // Pixels from the bottom-left corner, like texture coordinates; the regions are measured from the top.
            GL.LoadPixelMatrix(0, NextSekaiSkinLayout.WIDTH, 0, NextSekaiSkinLayout.HEIGHT);
            Patch(_notes, NextSekaiSkinSlots.All);
            Patch(_lane, NextSekaiSkinSlots.Stage);
            GL.PopMatrix();
            RenderTexture.active = previous;
        }

        private void Patch(LiveSpriteSkin skin, IReadOnlyList<NextSekaiSkinSlot> slots)
        {
            if (skin == null) return;
            foreach (NextSekaiSkinSlot slot in slots)
            {
                if (skin.TryGetArt(slot.Key, out Texture2D art, out Rect rect) && art != null) Patch(slot, art, rect);
            }
        }

        /// <summary>
        /// Puts the art's <paramref name="rect"/> on the slot's region (for a note cell, the rows between its clear
        /// first and last), with the region's gutter around it.
        /// </summary>
        private void Patch(NextSekaiSkinSlot slot, Texture2D art, Rect rect)
        {
            SkinRegion region = NextSekaiSkinLayout.RegionAt(slot.Region);
            int inset = slot.Cell ? NextSekaiSkinSlots.CELL_INSET : 0;
            float top = region.Y + inset, height = region.Height - 2 * inset;
            float width = region.Width;
            float u0 = rect.xMin / art.width, u1 = rect.xMax / art.width;
            float v0 = rect.yMin / art.height, v1 = rect.yMax / art.height;
            _material.mainTexture = art;
            _material.SetVector(_sourceProperty, new Vector4(u0, v0, u1, v1));
            _material.SetPass(0);

            const int GUTTER = NextSekaiSkinLayout.GUTTER;
            float left = region.X - GUTTER, right = region.X + region.Width + GUTTER;
            float above = region.Y - GUTTER, below = region.Y + region.Height + GUTTER;
            // The texture coordinate runs on past the art's rectangle into the gutter at the same rate.
            float uLeft = u0 + (left - region.X) / width * (u1 - u0);
            float uRight = u0 + (right - region.X) / width * (u1 - u0);
            float vAbove = v1 - (above - top) / height * (v1 - v0);
            float vBelow = v1 - (below - top) / height * (v1 - v0);
            float yAbove = NextSekaiSkinLayout.HEIGHT - above, yBelow = NextSekaiSkinLayout.HEIGHT - below;

            GL.Begin(GL.QUADS);
            GL.TexCoord2(uLeft, vBelow);
            GL.Vertex3(left, yBelow, 0);
            GL.TexCoord2(uLeft, vAbove);
            GL.Vertex3(left, yAbove, 0);
            GL.TexCoord2(uRight, vAbove);
            GL.Vertex3(right, yAbove, 0);
            GL.TexCoord2(uRight, vBelow);
            GL.Vertex3(right, yBelow, 0);
            GL.End();
        }

        public void Dispose()
        {
            if (RenderTexture.active == _texture) RenderTexture.active = null;
            _texture.Release();
            Object.Destroy(_texture);
            Object.Destroy(_material);
        }
    }
}
