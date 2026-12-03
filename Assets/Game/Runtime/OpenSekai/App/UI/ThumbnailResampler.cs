using System.Collections.Generic;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>Pixels of an image, rows bottom-up as <c>Texture2D.GetPixels32</c> returns them.</summary>
    internal readonly struct PixelImage
    {
        internal PixelImage(Color32[] pixels, int width, int height)
        {
            Pixels = pixels;
            Width = width;
            Height = height;
        }

        internal Color32[] Pixels { get; }
        internal int Width { get; }
        internal int Height { get; }
    }

    /// <summary>
    /// Full-size pixel arrays of decoded jackets, kept for the next one. A 740 px cover is 2.2 MB, and a page of
    /// them each made fresh outran the incremental collector, so a blocking collection stopped the main thread
    /// for 50–70 ms. Covers from one site are mostly one size, so most rentals find an array of the right length.
    /// Any thread.
    /// </summary>
    internal static class PixelArrays
    {
        private const int KEPT = 4;
        private static readonly List<Color32[]> _kept = new List<Color32[]>();

        /// <summary>An array of exactly <paramref name="length"/> pixels; its contents are left over.</summary>
        internal static Color32[] Rent(int length)
        {
            lock (_kept)
            {
                for (int i = _kept.Count - 1; i >= 0; i--)
                {
                    Color32[] array = _kept[i];
                    if (array.Length != length) continue;
                    _kept.RemoveAt(i);
                    return array;
                }
            }

            return new Color32[length];
        }

        /// <summary>Gives back an array nothing reads any more; past the limit the oldest is dropped.</summary>
        internal static void Return(Color32[] array)
        {
            if (array == null) return;
            lock (_kept)
            {
                if (_kept.Count == KEPT) _kept.RemoveAt(0);
                _kept.Add(array);
            }
        }
    }

    /// <summary>
    /// Shrinks an image on the CPU by averaging the source pixels under each target pixel. It
    /// touches no Unity object, so it runs on a worker thread and keeps the downscale of a
    /// full-size jacket off the main thread.
    /// </summary>
    internal static class ThumbnailResampler
    {
        /// <summary>
        /// Fits the image inside a <paramref name="maxSize"/> square, keeping its aspect ratio.
        /// An image that already fits is returned as is.
        /// </summary>
        internal static PixelImage Downscale(PixelImage source, int maxSize)
        {
            int longest = Mathf.Max(source.Width, source.Height);
            if (maxSize <= 0 || longest <= maxSize)
            {
                return source;
            }

            int width = Mathf.Max(1, Mathf.RoundToInt((float)source.Width * maxSize / longest));
            int height = Mathf.Max(1, Mathf.RoundToInt((float)source.Height * maxSize / longest));
            var pixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                int sourceTop = y * source.Height / height;
                int sourceBottom = Mathf.Max(sourceTop + 1, (y + 1) * source.Height / height);
                for (int x = 0; x < width; x++)
                {
                    int sourceLeft = x * source.Width / width;
                    int sourceRight = Mathf.Max(sourceLeft + 1, (x + 1) * source.Width / width);
                    pixels[y * width + x] = Average(source, sourceLeft, sourceRight, sourceTop, sourceBottom);
                }
            }

            return new PixelImage(pixels, width, height);
        }

        private static Color32 Average(PixelImage source, int left, int right, int top, int bottom)
        {
            int r = 0;
            int g = 0;
            int b = 0;
            int a = 0;
            for (int y = top; y < bottom; y++)
            {
                int row = y * source.Width;
                for (int x = left; x < right; x++)
                {
                    Color32 pixel = source.Pixels[row + x];
                    r += pixel.r;
                    g += pixel.g;
                    b += pixel.b;
                    a += pixel.a;
                }
            }

            int count = (right - left) * (bottom - top);
            int half = count / 2;
            return new Color32(
                (byte)((r + half) / count), (byte)((g + half) / count), (byte)((b + half) / count), (byte)((a + half) / count));
        }
    }
}
