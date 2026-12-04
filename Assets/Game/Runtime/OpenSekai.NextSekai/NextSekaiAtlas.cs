using UnityEngine;

namespace OpenSekai.NextSekai.Live
{
    /// <summary>
    /// The dynamic-stage renderer's shapes, drawn in code into one texture: a row of square cells, one per
    /// <see cref="SonolusSpriteShape"/>, white with the shape in alpha so a vertex colour tints it.
    /// </summary>
    internal static class NextSekaiAtlas
    {
        private const int CELL = 64;
        private const int CELLS = 9;

        private static Texture2D _texture;

        public static Texture2D Texture => _texture != null ? _texture : _texture = Build();

        /// <summary>The cell's UV rectangle, inset half a texel so bilinear sampling stays inside it.</summary>
        public static Rect UvOf(SonolusSpriteShape shape)
        {
            float width = CELL * CELLS;
            float inset = 0.5f;
            return new Rect(((int)shape * CELL + inset) / width, inset / CELL, (CELL - 2 * inset) / width, (CELL - 2 * inset) / CELL);
        }

        private static Texture2D Build()
        {
            var texture = new Texture2D(CELL * CELLS, CELL, TextureFormat.RGBA32, false)
            {
                name = "NextSekaiAtlas",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[CELL * CELLS * CELL];
            for (int cell = 0; cell < CELLS; cell++)
            {
                for (int y = 0; y < CELL; y++)
                {
                    for (int x = 0; x < CELL; x++)
                    {
                        float u = (x + 0.5f) / CELL;
                        float v = (y + 0.5f) / CELL;
                        float alpha;
                        float shade = 1f;
                        switch ((SonolusSpriteShape)cell)
                        {
                            case SonolusSpriteShape.Solid:
                                alpha = 1f;
                                break;
                            case SonolusSpriteShape.NoteLeft:
                                alpha = Capsule(u, v);
                                shade = NoteShade(v);
                                break;
                            case SonolusSpriteShape.NoteRight:
                                alpha = Capsule(1 - u, v);
                                shade = NoteShade(v);
                                break;
                            case SonolusSpriteShape.NoteMiddle:
                                alpha = Edge(Mathf.Min(v, 1 - v) * CELL - 4);
                                shade = NoteShade(v);
                                break;
                            case SonolusSpriteShape.Diamond:
                                alpha = Edge((0.5f - Mathf.Abs(u - 0.5f) - Mathf.Abs(v - 0.5f)) * CELL);
                                break;
                            case SonolusSpriteShape.Arrow:
                                // An upward triangle: full width at the bottom, a point at the top.
                                alpha = Edge((0.5f * (1 - v) - Mathf.Abs(u - 0.5f)) * CELL) * Edge(v * CELL);
                                break;
                            case SonolusSpriteShape.GradientUp:
                                alpha = 1 - v;
                                break;
                            case SonolusSpriteShape.Glow:
                                float across = 1 - Mathf.Abs(2 * u - 1);
                                alpha = (1 - v) * Mathf.Sqrt(Mathf.Clamp01(across * 2));
                                break;
                            default:
                                alpha = 0f;
                                break;
                        }

                        byte level = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(shade));
                        pixels[y * CELL * CELLS + cell * CELL + x] =
                            new Color32(level, level, level, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(alpha)));
                    }
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>The left end of a note, rounded on the left and open towards the middle part.</summary>
        private static float Capsule(float u, float v)
        {
            float radius = 0.5f;
            float dy = Mathf.Abs(v - 0.5f);
            float inside = u < radius
                ? radius - Mathf.Sqrt((radius - u) * (radius - u) + dy * dy)
                : 0.5f - dy;
            return Edge(inside * CELL - 4);
        }

        /// <summary>Notes are lighter along the top and darker along the bottom.</summary>
        private static float NoteShade(float v) => Mathf.Lerp(0.78f, 1f, v);

        private static float Edge(float distance) => Mathf.Clamp01(distance + 0.5f);
    }
}
