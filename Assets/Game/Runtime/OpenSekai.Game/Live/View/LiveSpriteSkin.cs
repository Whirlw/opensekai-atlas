using System;
using System.Collections.Generic;
using OpenSekai.MaterialPacks;
using UnityEngine;

namespace Sekai
{
    /// <summary>Textures belong to the live session. Bind each slot once against its prefab reference box.</summary>
    public class LiveSpriteSkin : IDisposable
    {
        private readonly HashSet<Texture2D> _textures = new();
        private readonly Dictionary<string, (Texture2D texture, MaterialSpriteSlot slot)> _slots = new();
        private readonly Dictionary<(string key, Sprite reference), MaterialGlyph> _glyphs = new();

        public void Bind(string key, Texture2D texture, MaterialSpriteSlot slot)
        {
            _textures.Add(texture);
            // A key bound twice keeps the later binding; the texture is still owned and disposed (X-B10).
            _slots[key] = (texture, slot);
        }

        protected bool TryGetBinding(string key, out (Texture2D texture, MaterialSpriteSlot slot) binding) => _slots.TryGetValue(key, out binding);

        /// <summary>
        /// The pack's texture for the slot <paramref name="key"/> and the pixels of it the slot takes (its <c>rect</c>),
        /// measured from the bottom-left corner. False when the pack keeps the built-in art.
        /// </summary>
        public virtual bool TryGetArt(string key, out Texture2D texture, out Rect rect)
        {
            if (!_slots.TryGetValue(key, out var binding))
            {
                texture = null;
                rect = default;
                return false;
            }

            MaterialSpriteSlot slot = binding.slot;
            int[] r = slot.Rect;
            texture = binding.texture;
            rect = r == null ? new Rect(0, 0, slot.Width, slot.Height) : new Rect(r[0], slot.Height - r[1] - r[3], r[2], r[3]);
            return true;
        }

        internal MaterialGlyph Resolve(string key, Sprite reference)
        {
            if (!_slots.TryGetValue(key, out var binding)) return null;
            if (_glyphs.TryGetValue((key, reference), out var cached)) return cached;
            var slot = binding.slot;
            var r = slot.Rect;
            var rect = new Rect(r[0], slot.Height - r[1] - r[3], r[2], r[3]);
            var pivot = reference != null ? reference.pivot / reference.rect.size : Vector2.one * .5f;
            if (slot.Pivot != null) pivot = new Vector2(slot.Pivot[0], slot.Pivot[1]);
            var border = slot.Border;
            var sprite = Sprite.Create(binding.texture, rect, pivot, MaterialGlyph.REFERENCE_PPU, 0, SpriteMeshType.FullRect,
                border == null ? Vector4.zero : new Vector4(border[0], border[1], border[2], border[3]));
            sprite.name = key;
            var size = reference != null ? reference.rect.size / reference.pixelsPerUnit : rect.size / MaterialGlyph.REFERENCE_PPU;
            if (slot.Size != null) size = MaterialGlyph.Point(slot.Size);
            if (slot.Scale != null) size *= new Vector2(slot.Scale[0], slot.Scale[1]);
            var offset = slot.Offset == null ? Vector2.zero : new Vector2(slot.Offset[0], slot.Offset[1]) / MaterialGlyph.REFERENCE_PPU;
            Vector2? position = slot.Position == null ? (Vector2?)null : MaterialGlyph.Point(slot.Position);
            var glyph = new MaterialGlyph(sprite, size, offset, slot.Advance / MaterialGlyph.REFERENCE_PPU, position, slot.Opacity ?? 1f);
            _glyphs.Add((key, reference), glyph);
            return glyph;
        }

        public virtual void Dispose()
        {
            foreach (var glyph in _glyphs.Values) UnityEngine.Object.Destroy(glyph.Sprite);
            foreach (var texture in _textures) UnityEngine.Object.Destroy(texture);
            _glyphs.Clear();
            _textures.Clear();
            _slots.Clear();
        }
    }

    internal sealed class MaterialGlyph
    {
        internal const float REFERENCE_PPU = 108f;
        internal readonly Sprite Sprite;
        internal readonly Vector2 Size;
        internal readonly Vector2 Offset;
        internal readonly float? Advance;
        internal readonly float Opacity;
        private readonly Vector2? _position;

        internal static Vector2 Point(float[] pair) => new Vector2(pair[0], pair[1]) / REFERENCE_PPU;

        internal MaterialGlyph(Sprite sprite, Vector2 size, Vector2 offset, float? advance, Vector2? position, float opacity)
        {
            Sprite = sprite;
            Size = size;
            Offset = offset;
            Advance = advance;
            _position = position;
            Opacity = opacity;
        }

        internal void Draw(SpriteRenderer renderer, Vector3 anchor, bool relativePosition = false)
        {
            renderer.sprite = Sprite;
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = Size;
            renderer.transform.localPosition = Place(anchor, relativePosition);
        }

        /// <summary>The local position <see cref="Draw"/> gives a renderer the prefab puts at <paramref name="anchor"/>.</summary>
        internal Vector3 Place(Vector3 anchor, bool relativePosition = false)
        {
            if (_position.HasValue)
                anchor = relativePosition ? anchor + (Vector3)_position.Value : new Vector3(_position.Value.x, _position.Value.y, anchor.z);
            return anchor + (Vector3)Offset;
        }
    }
    internal sealed class SpriteRendererBaseline
    {
        private readonly Sprite _sprite;
        private readonly Vector3 _position;
        private readonly SpriteDrawMode _mode;
        private readonly Vector2 _size;
        private readonly Vector3 _scale;

        internal SpriteRendererBaseline(SpriteRenderer renderer)
        {
            _sprite = renderer.sprite;
            _position = renderer.transform.localPosition;
            _mode = renderer.drawMode;
            _size = renderer.size;
            _scale = renderer.transform.localScale;
        }

        internal Sprite Sprite => _sprite;
        internal SpriteDrawMode Mode => _mode;
        internal Vector2 Size => _size;
        internal Vector3 Position => _position;
        internal Vector3 Scale => _scale;

        internal void Draw(SpriteRenderer renderer, MaterialGlyph glyph, Sprite fallback, bool preservePrefabScale = false)
        {
            if (glyph != null) glyph.Draw(renderer, _position);
            else
            {
                renderer.sprite = fallback;
                renderer.drawMode = _mode;
                if (_mode != SpriteDrawMode.Simple) renderer.size = _size;
                renderer.transform.localPosition = _position;
            }
            // Switching Simple/Sliced can rescale the transform using the prefab's inactive size.
            if (preservePrefabScale) renderer.transform.localScale = _scale;
        }
    }

}
