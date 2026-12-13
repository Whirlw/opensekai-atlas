using System;
using System.Collections.Generic;
using System.Linq;
using OpenSekai.MaterialPacks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Sekai
{
    public sealed class LiveBackgroundSkin : LiveSpriteSkin
    {
        private readonly MaterialBackgroundScene _scene;

        public LiveBackgroundSkin(MaterialBackgroundScene scene) => _scene = scene;
        internal bool PreferVideo => _scene.PreferVideo;
        internal bool UsesJacket => _scene.Layers.Any(layer => layer.Type == "jacket");

        /// <summary>
        /// Builds the pack's scene. With a <paramref name="floor"/> (a shop stage) the stage is drawn beneath
        /// everything and stands in for the pack's bottom layer when that is a picture, so the pack's cover
        /// frame and the rest stay in front of it.
        /// </summary>
        internal LiveBackgroundComposition Create(Camera reference, Transform parent, Material material, Texture2D jacket,
            LiveStageFloor floor = null)
        {
            var composition = new LiveBackgroundComposition(reference, parent, material);
            if (floor != null) composition.AddFloor(floor);
            for (int i = 0; i < _scene.Layers.Length; i++)
            {
                var layer = _scene.Layers[i];
                string key = MaterialBackgroundScene.LayerKey(i);
                var masks = layer.Masks?.Select((m, j) => Resolve(MaterialBackgroundScene.MaskKey(i, j), null)?.Sprite).ToArray();
                if (masks != null && masks.Any(mask => mask == null)) continue;
                Sprite sprite = layer.Type == "jacket" ? composition.JacketSprite(jacket, layer.Pivot) : Resolve(key, null)?.Sprite;
                if (sprite == null) continue;
                if (floor != null && i == 0 && layer.Type == "image") composition.ReplaceWithFloor();
                else composition.Add(key, i, layer, sprite, masks);
            }
            return composition;
        }
    }

    /// <summary>A shop stage drawn where the built-in scene's default background sits, so it lines up with the lanes.</summary>
    internal sealed class LiveStageFloor
    {
        internal LiveStageFloor(Sprite sprite, Material material, Transform placement)
        {
            Sprite = sprite;
            Material = material;
            Placement = placement;
        }

        internal Sprite Sprite { get; }
        internal Material Material { get; }

        /// <summary>The built-in background's transform; the stage copies its local placement.</summary>
        internal Transform Placement { get; }
    }

    internal sealed class LiveBackgroundComposition : IDisposable
    {
        private readonly GameObject _root;
        private readonly Camera _camera;
        private readonly float _baseFieldOfView;
        private readonly int _layer;
        private readonly Material _material;
        private readonly List<(Transform transform, MaterialBackgroundLayer layout, Sprite sprite)> _planes = new();
        private readonly Dictionary<Vector2, Sprite> _jackets = new();
        private bool _needsMaskWarmup;
        private bool _floorReplacesLayer;
        private Vector2Int _laidOutFor;
        internal bool HasVisibleLayers => _planes.Count > 0 || _floorReplacesLayer;

        /// <summary>The only camera that draws this scene. Off unless a moving stage keeps it on.</summary>
        internal Camera Camera => _camera;

        internal LiveBackgroundComposition(Camera reference, Transform parent, Material material)
        {
            _root = new GameObject("Background layers");
            _root.transform.SetParent(parent, false);
            _camera = Object.Instantiate(reference, _root.transform, false);
            _camera.enabled = false;
            _camera.tag = "Untagged";
            _baseFieldOfView = reference.fieldOfView;
            _layer = reference.gameObject.layer;
            _material = material;
        }

        internal Sprite JacketSprite(Texture2D texture, float[] pivot)
        {
            if (texture == null) return null;
            var anchor = pivot == null ? Vector2.one * .5f : new Vector2(pivot[0], pivot[1]);
            if (_jackets.TryGetValue(anchor, out var sprite)) return sprite;
            int side = Mathf.Min(texture.width, texture.height);
            var rect = new Rect((texture.width - side) * .5f, (texture.height - side) * .5f, side, side);
            sprite = Sprite.Create(texture, rect, anchor, MaterialGlyph.REFERENCE_PPU, 0, SpriteMeshType.FullRect);
            _jackets.Add(anchor, sprite);
            return sprite;
        }

        internal void Add(string key, int index, MaterialBackgroundLayer layer, Sprite sprite, Sprite[] masks)
        {
            var group = new GameObject(key) { layer = _layer }.AddComponent<SortingGroup>();
            group.transform.SetParent(_root.transform, false);
            group.sortingOrder = index;
            var renderer = Plane(group.transform, key, layer, sprite).AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 3 * index + 2;
            renderer.sharedMaterial = _material;
            renderer.sprite = sprite;
            renderer.flipX = layer.FlipX;
            renderer.flipY = layer.FlipY;
            if (layer.Color != null) renderer.color = new Color(layer.Color[0], layer.Color[1], layer.Color[2], layer.Color[3]);
            if (masks == null) return;
            _needsMaskWarmup = true;
            renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            for (int i = 0; i < masks.Length; i++)
            {
                var mask = Plane(group.transform, key + ".mask", layer.Masks[i], masks[i]).AddComponent<SpriteMask>();
                mask.isCustomRangeActive = true;
                mask.backSortingOrder = renderer.sortingOrder - 1;
                mask.frontSortingOrder = renderer.sortingOrder + 1;
                mask.sprite = masks[i];
                mask.alphaCutoff = layer.Masks[i].Cutoff;
            }
        }

        /// <summary>Puts the stage beneath every layer, at the built-in background's placement.</summary>
        internal void AddFloor(LiveStageFloor floor)
        {
            var group = new GameObject("background.stage") { layer = _layer }.AddComponent<SortingGroup>();
            group.transform.SetParent(_root.transform, false);
            group.sortingOrder = -1;
            Transform placement = floor.Placement;
            group.transform.localPosition = placement.localPosition;
            group.transform.localRotation = placement.localRotation;
            group.transform.localScale = placement.localScale;
            var renderer = group.gameObject.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = floor.Material;
            renderer.sprite = floor.Sprite;
        }

        /// <summary>The pack's bottom picture is left out because the stage stands in for it.</summary>
        internal void ReplaceWithFloor() => _floorReplacesLayer = true;

        private GameObject Plane(Transform parent, string name, MaterialBackgroundLayer layout, Sprite sprite)
        {
            var plane = new GameObject(name) { layer = _layer };
            plane.transform.SetParent(parent, false);
            _planes.Add((plane.transform, layout, sprite));
            return plane;
        }

        internal void Render(RenderTexture target)
        {
            _camera.targetTexture = target;
            var size = new Vector2Int(target.width, target.height);
            if (size != _laidOutFor)
            {
                LayOut(target);
                _laidOutFor = size;
            }
            if (_needsMaskWarmup)
            {
                // A cold camera draw can miss the sprite stencil masks. Prime them before
                // baking the texture that the live scene will sample.
                _camera.Render();
                _needsMaskWarmup = false;
            }
            _camera.Render();
        }

        /// <summary>Places the layers for <paramref name="target"/>'s size. A moving stage draws every frame, so this runs only when the size changes.</summary>
        private void LayOut(RenderTexture target)
        {
            _camera.aspect = (float)target.width / target.height;
            // Narrower than 16:9 the view keeps the 16:9 width, as the lanes do, and grows taller than 1080 units.
            _camera.fieldOfView = Sekai.Core.SekaiCameraAspect.CalculateVerticalFov(_baseFieldOfView, _camera.aspect);
            _camera.ResetProjectionMatrix();
            float distance = -_camera.transform.localPosition.z;
            float height = 2f * distance * Mathf.Tan(.5f * _camera.fieldOfView * Mathf.Deg2Rad);
            float units = 2f * distance * Mathf.Tan(.5f * _baseFieldOfView * Mathf.Deg2Rad) / 1080f;
            foreach (var (plane, layout, sprite) in _planes)
            {
                var box = layout.Size == null ? new Vector2(height * _camera.aspect, height) : Vector(layout.Size) * units;
                if (layout.Fit != null || layout.Size == null)
                {
                    Vector2 ratio = box / sprite.rect.size;
                    box = sprite.rect.size * (layout.Fit == "contain" ? Mathf.Min(ratio.x, ratio.y) : Mathf.Max(ratio.x, ratio.y));
                }
                if (layout.Scale != null) box *= Vector(layout.Scale);
                Vector2 scale = box * sprite.pixelsPerUnit / sprite.rect.size;
                plane.localScale = new Vector3(scale.x, scale.y, 1);
                Vector2 pos = layout.Position == null ? Vector2.zero : Vector(layout.Position);
                plane.localPosition = new Vector3(pos.x, pos.y, layout.Depth) * units;
                if (layout.Rotation != null) plane.localRotation = Quaternion.Euler(layout.Rotation[0], layout.Rotation[1], layout.Rotation[2]);
            }
            SortingGroup.UpdateAllSortingGroups();
        }

        private static Vector2 Vector(float[] pair) => new(pair[0], pair[1]);

        public void Dispose()
        {
            if (_root != null)
            {
                _root.SetActive(false);
                if (_camera != null) _camera.targetTexture = null;
                Object.Destroy(_root);
            }
            foreach (var sprite in _jackets.Values) Object.Destroy(sprite);
        }
    }
}
