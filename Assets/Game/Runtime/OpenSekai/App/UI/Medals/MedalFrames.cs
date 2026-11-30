using System.Threading.Tasks;
using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The <see cref="MedalArt"/> frames and the 段位 pattern as sprites. A frame depends on its tier
    /// and the plate's size, never on the medal's color, so the pages share a handful of textures;
    /// they are kept for the app's life. Call from the main thread.
    /// </summary>
    internal static class MedalFrames
    {
        /// <summary>Device pixels per canvas unit on the largest phone screens, as for the Ranking Score crests.</summary>
        private const float DEVICE_SCALE = 1.5f;

        private static readonly Dictionary<(int Tier, int Width, int Height), Task<Frame>> _frames = new();

        private static readonly Dictionary<(int Tier, int Width, int Height), Task<Sprite>> _compact = new();

        private static readonly Dictionary<int, Sprite> _patterns = new Dictionary<int, Sprite>();

        /// <summary>The frame of <paramref name="tier"/> for a plate of <paramref name="size"/> canvas units.</summary>
        internal static Task<Frame> GetAsync(int tier, Vector2 size)
        {
            var key = (tier, Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y));
            if (_frames.TryGetValue(key, out Task<Frame> existing) &&
                (!existing.IsCompleted || (existing.IsCompletedSuccessfully && existing.Result.Strokes != null)))
                return existing;

            var frame = DrawFrameAsync(tier, size);
            _frames[key] = frame;
            return frame;
        }

        private static async Task<Frame> DrawFrameAsync(int tier, Vector2 size)
        {
            (byte[] strokes, byte[] lights, int width, int height) Render()
            {
                MedalArt.RenderFrame(tier, size.x / size.y, size.y * DEVICE_SCALE, out var strokes, out var lights,
                    out int width, out int height);
                return (strokes, lights, width, height);
            }

            var lifetime = Application.isPlaying ? Application.exitCancellationToken : default;
            var pixels = Application.isPlaying ? await Task.Run(Render, lifetime) : Render();
            lifetime.ThrowIfCancellationRequested();
            string name = "Medal" + tier + "-" + Mathf.RoundToInt(size.x) + "x" + Mathf.RoundToInt(size.y);
            return new Frame(
                CreateSprite(CreateTexture(name, pixels.width, pixels.height, pixels.strokes, TextureWrapMode.Clamp), 100f),
                CreateSprite(CreateTexture(name + "Lights", pixels.width, pixels.height, pixels.lights, TextureWrapMode.Clamp), 100f));
        }

        /// <summary>The frame of <paramref name="tier"/> for a medal drawn small, <paramref name="size"/> canvas units large.</summary>
        private static Task<Sprite> CompactAsync(int tier, Vector2 size)
        {
            var key = (tier, Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y));
            if (_compact.TryGetValue(key, out var job) &&
                (!job.IsCompleted || (job.IsCompletedSuccessfully && job.Result != null))) return job;
            return _compact[key] = DrawCompactAsync(tier, size);
        }

        private static async Task<Sprite> DrawCompactAsync(int tier, Vector2 size)
        {
            (byte[] pixels, int width, int height) Render()
            {
                var bytes = MedalArt.RenderCompactFrame(tier, size.x / size.y, size.y * DEVICE_SCALE, out int w, out int h);
                return (bytes, w, h);
            }
            var lifetime = Application.isPlaying ? Application.exitCancellationToken : default;
            var data = Application.isPlaying ? await Task.Run(Render, lifetime) : Render();
            lifetime.ThrowIfCancellationRequested();
            string name = "MedalChip" + tier + "-" + Mathf.RoundToInt(size.x) + "x" + Mathf.RoundToInt(size.y);
            return CreateSprite(CreateTexture(name, data.width, data.height, data.pixels, TextureWrapMode.Clamp), 100f);
        }

        internal sealed class CompactFrame
        {
            private Task<Sprite> _current;

            internal async void Show(Image image, bool visible, int tier, Vector2 size)
            {
                var job = visible ? CompactAsync(tier, size) : null;
                _current = job;
                image.enabled = job != null && job.IsCompletedSuccessfully;
                if (job == null) return;
                try
                {
                    Sprite sprite = await job;
                    if (_current != job || image == null) return;
                    image.sprite = sprite;
                    image.enabled = true;
                }
                catch (OperationCanceledException) { }
                catch (Exception error) { Debug.LogException(error); }
            }
        }

        /// <summary>One tile of the 段位 pattern for a plate face <paramref name="faceHeight"/> units high; draw it tiled.</summary>
        internal static Sprite Pattern(float faceHeight)
        {
            int key = Mathf.RoundToInt(faceHeight * 4f);
            if (_patterns.TryGetValue(key, out Sprite pattern) && pattern != null && pattern.texture != null)
            {
                return pattern;
            }

            int width = Mathf.Max(8, Mathf.RoundToInt(MedalArt.PATTERN_TILE_X * faceHeight * DEVICE_SCALE));
            int height = Mathf.Max(8, Mathf.RoundToInt(MedalArt.PATTERN_TILE_Y * faceHeight * DEVICE_SCALE));
            Texture2D texture = CreateTexture("Pattern" + key, width, height, MedalArt.RenderPattern(width, height), TextureWrapMode.Repeat);
            // The tile's height in canvas units follows from its pixels per unit, against the canvas's 100.
            pattern = CreateSprite(texture, 100f * height / (MedalArt.PATTERN_TILE_Y * faceHeight));
            _patterns[key] = pattern;
            return pattern;
        }

        private static Sprite CreateSprite(Texture2D texture, float pixelsPerUnit) => Sprite.Create(texture,
            new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);

        private static Texture2D CreateTexture(string name, int width, int height, byte[] pixels, TextureWrapMode wrap)
        {
            // Uncompressed on purpose: block compression bands soft alpha ramps.
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixelData(pixels, 0);
            texture.Apply(false, true);
            return texture;
        }

        internal readonly struct Frame
        {
            internal Frame(Sprite strokes, Sprite lights)
            {
                Strokes = strokes;
                Lights = lights;
            }

            /// <summary>The lines and ornaments, white (or in the prism); tint with the medal's color.</summary>
            internal Sprite Strokes { get; }

            /// <summary>The hearts of the ornaments, white.</summary>
            internal Sprite Lights { get; }
        }
    }
}
