using System;
using System.Collections.Generic;

namespace OpenSekai.NextSekai
{
    /// <summary>
    /// A frame's draw calls turned into textured quads of the skin atlas (<see cref="SonolusSpriteStyle"/>), in call
    /// order. A note body arrives as three slices; they are held until the last one and cut again at the skin's end
    /// width (<see cref="SonolusSkinGeometry.Reslice"/>). Each quad keeps its corners (bl, tl, tr, br in Sonolus screen
    /// units), its texture rectangle (left, bottom, right, top, 0 to 1 from the image's bottom-left), its colour
    /// (RGBA bytes, alpha included) and its z. The renderer sorts and uploads them; this class has no engine
    /// dependency, so tests and offline previews run the same code. Allocates only when a frame has more quads than
    /// any frame before it.
    /// </summary>
    public sealed class SonolusQuadBatch
    {
        private const int INITIAL_QUADS = 2048;
        private const float TEXEL_WIDTH = 1f / NextSekaiSkinLayout.WIDTH;
        private const float TEXEL_HEIGHT = 1f / NextSekaiSkinLayout.HEIGHT;

        private readonly SonolusSpriteStyle[] _styles;
        private readonly byte[] _spriteColors;

        // The body slices waiting for the rest of their note: left, then middle.
        private readonly double[] _pendingCorners = new double[16];
        private readonly int[] _pendingSprites = new int[2];
        private readonly double[] _pendingDepths = new double[2];
        private readonly double[] _pendingAlphas = new double[2];
        private int _pending;
        private readonly double[] _quad = new double[8];
        private readonly double[] _placed = new double[8];
        private readonly double[] _slices = new double[24];

        private float[] _corners = new float[INITIAL_QUADS * 8];
        private float[] _texture = new float[INITIAL_QUADS * 4];
        private byte[] _colors = new byte[INITIAL_QUADS * 4];
        private double[] _depths = new double[INITIAL_QUADS];
        private int[] _order = new int[INITIAL_QUADS];
        private int[] _merge = new int[INITIAL_QUADS];

        public SonolusQuadBatch(IReadOnlyList<string> spriteNames)
        {
            _styles = new SonolusSpriteStyle[spriteNames.Count];
            _spriteColors = new byte[spriteNames.Count * 4];
            for (int i = 0; i < spriteNames.Count; i++)
            {
                var style = SonolusSpriteStyle.For(spriteNames[i]);
                _styles[i] = style;
                _spriteColors[i * 4] = Byte(style.R);
                _spriteColors[i * 4 + 1] = Byte(style.G);
                _spriteColors[i * 4 + 2] = Byte(style.B);
                _spriteColors[i * 4 + 3] = Byte(style.A);
            }
        }

        /// <summary>Quads stored since <see cref="Clear"/>; call <see cref="Flush"/> first so held slices count.</summary>
        public int Count { get; private set; }

        /// <summary>How many quads the arrays hold before they grow.</summary>
        public int Capacity => _depths.Length;

        public float[] Corners => _corners;

        public float[] TextureRects => _texture;

        public byte[] Colors => _colors;

        public double[] Depths => _depths;

        /// <summary>The quads in drawing order after <see cref="Sort"/>: ascending z, equal z in call order.</summary>
        public int[] Order => _order;

        public ref readonly SonolusSpriteStyle StyleOf(int spriteId) => ref _styles[spriteId];

        public bool HasSprite(int spriteId) => spriteId >= 0 && spriteId < _styles.Length && _styles[spriteId].IsDrawn;

        public void Clear()
        {
            Count = 0;
            _pending = 0;
        }

        /// <summary>Stores slices still waiting for the rest of their body; call before reading the quads.</summary>
        public void Flush()
        {
            for (int slot = 0; slot < _pending; slot++)
            {
                AddBodySlice(_pendingSprites[slot], new ReadOnlySpan<double>(_pendingCorners, slot * 8, 8), _pendingDepths[slot],
                    _pendingAlphas[slot], slot, 1);
            }

            _pending = 0;
        }

        /// <summary>Stores held slices and fills <see cref="Order"/>, with a stable merge sort that does not allocate.</summary>
        public void Sort()
        {
            Flush();
            int count = Count;
            int[] from = _order, to = _merge;
            for (int i = 0; i < count; i++) from[i] = i;
            for (int width = 1; width < count; width *= 2)
            {
                for (int start = 0; start < count; start += 2 * width)
                {
                    int middle = Math.Min(start + width, count), end = Math.Min(start + 2 * width, count);
                    int a = start, b = middle, k = start;
                    while (a < middle && b < end) to[k++] = _depths[from[b]] < _depths[from[a]] ? from[b++] : from[a++];
                    while (a < middle) to[k++] = from[a++];
                    while (b < end) to[k++] = from[b++];
                }

                int[] swap = from;
                from = to;
                to = swap;
            }

            _order = from;
            _merge = to;
        }

        public void Draw(int spriteId, double x1, double y1, double x2, double y2, double x3, double y3, double x4, double y4,
            double z, double alpha)
        {
            if (!HasSprite(spriteId) || alpha <= 0) return;
            var quad = _quad;
            quad[0] = x1;
            quad[1] = y1;
            quad[2] = x2;
            quad[3] = y2;
            quad[4] = x3;
            quad[5] = y3;
            quad[6] = x4;
            quad[7] = y4;
            double a = Math.Min(alpha, 1.0);
            ref readonly SonolusSpriteStyle style = ref _styles[spriteId];
            switch (style.Kind)
            {
                case SonolusSpriteKind.BodyLeft:
                    Flush();
                    Hold(0, spriteId, z, a);
                    return;
                case SonolusSpriteKind.BodyMiddle:
                    if (_pending == 1 && Matches(0, spriteId, z))
                    {
                        Hold(1, spriteId, z, a);
                        return;
                    }

                    Flush();
                    AddBodySlice(spriteId, quad, z, a, 1, 1);
                    return;
                case SonolusSpriteKind.BodyRight:
                    if (_pending == 2 && Matches(0, spriteId, z) && Matches(1, spriteId, z))
                    {
                        AddBody(spriteId, quad, z, a);
                        return;
                    }

                    Flush();
                    AddBodySlice(spriteId, quad, z, a, 2, 1);
                    return;
                default:
                    Flush();
                    SonolusSkinGeometry.Place(quad, style, _placed);
                    Add(_placed, spriteId, style.X0, style.Y0, style.X1, style.Y1, a, z);
                    return;
            }
        }

        /// <summary>
        /// Weights for drawing a quad's texture in perspective: interpolating (u q, v q, q) across the quad's two
        /// triangles and dividing by q per pixel maps the texture as onto a plane seen in perspective, so a trapezoid
        /// does not kink along its diagonal. Each corner's weight is how far the diagonals' crossing is from the
        /// opposite corner over how far from it; a quad whose diagonals do not cross inside it gets ones.
        /// </summary>
        public static void Weights(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3,
            out float q0, out float q1, out float q2, out float q3)
        {
            // The diagonals run corner 0 to 2 and 1 to 3; they cross at 0 + t (2 - 0) = 1 + s (3 - 1).
            float ax = x2 - x0, ay = y2 - y0, bx = x3 - x1, by = y3 - y1;
            float denominator = ax * by - ay * bx;
            q0 = q1 = q2 = q3 = 1f;
            if (Math.Abs(denominator) < 1e-12f) return;
            float t = ((x1 - x0) * by - (y1 - y0) * bx) / denominator;
            float s = ((x1 - x0) * ay - (y1 - y0) * ax) / denominator;
            if (t <= 0f || t >= 1f || s <= 0f || s >= 1f) return;
            q0 = 1f / (1f - t);
            q2 = 1f / t;
            q1 = 1f / (1f - s);
            q3 = 1f / s;
        }

        private void Hold(int slot, int spriteId, double z, double alpha)
        {
            Array.Copy(_quad, 0, _pendingCorners, slot * 8, 8);
            _pendingSprites[slot] = spriteId;
            _pendingDepths[slot] = z;
            _pendingAlphas[slot] = alpha;
            _pending = slot + 1;
        }

        /// <summary>The same note: the same cell of the atlas at the same depth.</summary>
        private bool Matches(int slot, int spriteId, double z) =>
            _pendingDepths[slot] == z && _styles[_pendingSprites[slot]].Region == _styles[spriteId].Region;

        private void AddBody(int rightSprite, double[] right, double z, double alpha)
        {
            ref readonly SonolusSpriteStyle style = ref _styles[rightSprite];
            SonolusSkinGeometry.Reslice(new ReadOnlySpan<double>(_pendingCorners, 0, 8), right, style.Slim, _slices, out double endShare);
            _pending = 0;
            for (int part = 0; part < 3; part++)
            {
                // A body no wider than its two ends has no middle.
                if (part == 1 && endShare < 1) continue;
                AddBodySlice(rightSprite, new ReadOnlySpan<double>(_slices, part * 8, 8), z, alpha, part, endShare);
            }
        }

        private void AddBodySlice(int spriteId, ReadOnlySpan<double> slice, double z, double alpha, int part, double endShare)
        {
            ref readonly SonolusSpriteStyle style = ref _styles[spriteId];
            SonolusSkinGeometry.BodySlice(part, endShare, out float x0, out float x1, out float u0, out float u1);
            var placed = new SonolusSpriteStyle(SonolusSpriteKind.Plain, style.Region, x0, style.Y0, x1, style.Y1, u0, u1,
                style.V0, style.V1, style.Slim, 1, 1, 1, 1);
            SonolusSkinGeometry.Place(slice, placed, _placed);
            Add(_placed, spriteId, x0, style.Y0, x1, style.Y1, alpha, z);
        }

        private void Add(double[] corners, int spriteId, float x0, float y0, float x1, float y1, double alpha, double z)
        {
            if (Count == _depths.Length) Grow();
            int i = Count++;
            int c = i * 8;
            for (int k = 0; k < 8; k++) _corners[c + k] = (float)corners[k];

            // Pixel rectangle to texture coordinates: x across, and v up from the bottom of the image.
            SkinRegion area = NextSekaiSkinLayout.RegionAt(_styles[spriteId].Region);
            int r = i * 4;
            _texture[r] = (area.X + x0) * TEXEL_WIDTH;
            _texture[r + 1] = 1f - (area.Y + y1) * TEXEL_HEIGHT;
            _texture[r + 2] = (area.X + x1) * TEXEL_WIDTH;
            _texture[r + 3] = 1f - (area.Y + y0) * TEXEL_HEIGHT;
            int s = spriteId * 4;
            _colors[r] = _spriteColors[s];
            _colors[r + 1] = _spriteColors[s + 1];
            _colors[r + 2] = _spriteColors[s + 2];
            _colors[r + 3] = (byte)Math.Round(_spriteColors[s + 3] * alpha);
            _depths[i] = z;
        }

        private void Grow()
        {
            int size = _depths.Length * 2;
            Array.Resize(ref _corners, size * 8);
            Array.Resize(ref _texture, size * 4);
            Array.Resize(ref _colors, size * 4);
            Array.Resize(ref _depths, size);
            _order = new int[size];
            _merge = new int[size];
        }

        private static byte Byte(float value) => (byte)Math.Round(Math.Max(0f, Math.Min(1f, value)) * 255f);
    }
}
