using System;
using System.Collections.Generic;

namespace OpenSekai.NextSekai
{
    /// <summary>
    /// An engine's particle effects drawn with the live's hit effect atlas: each effect the engine spawns lives for its
    /// duration (or until destroyed, when looped) in the quad the engine gave it, and every frame
    /// <see cref="Emit"/> turns the live ones into textured quads of the atlas, animated over the effect's progress
    /// as <see cref="SonolusParticleStyle"/> says. Places inside an effect's quad are mapped bilinearly from its
    /// corners, so an effect lying on a tilted stage lies on it too. The output has the layout of
    /// <see cref="SonolusQuadBatch"/>: corners (bl, tl, tr, br), texture rectangles (left, bottom, right, top) and RGBA
    /// colours. Allocates only when more effects are alive at once than ever before.
    /// </summary>
    public sealed class SonolusParticles
    {
        /// <summary>The hit effect atlas's size in texels (tex_note_common_all_v2.png).</summary>
        public const int ATLAS_SIZE = 1024;

        private const int INITIAL_EFFECTS = 64;
        private const int MAX_QUADS_PER_EFFECT = 10;
        private const float TAU = (float)(Math.PI * 2.0);

        private readonly SonolusParticleStyle[] _styles;
        private readonly Dictionary<int, int> _slots = new Dictionary<int, int>(INITIAL_EFFECTS);
        private int _nextHandle = 1;
        private double _now;

        // The live effects, packed: a destroyed effect's place is taken by the last one.
        private Effect[] _effects = new Effect[INITIAL_EFFECTS];
        private int _count;

        private float[] _corners = new float[INITIAL_EFFECTS * MAX_QUADS_PER_EFFECT * 8];
        private float[] _texture = new float[INITIAL_EFFECTS * MAX_QUADS_PER_EFFECT * 4];
        private byte[] _colors = new byte[INITIAL_EFFECTS * MAX_QUADS_PER_EFFECT * 4];
        private byte[] _layers = new byte[INITIAL_EFFECTS * MAX_QUADS_PER_EFFECT];
        private readonly byte[] _layerOf;
        private byte _layer;

        private struct Effect
        {
            internal int Handle;
            internal int Id;
            internal double Start;
            internal double Duration;
            internal bool Loop;
            internal uint Seed;
            internal float X1, Y1, X2, Y2, X3, Y3, X4, Y4;
        }

        private struct Cell
        {
            internal readonly float Left, Bottom, Right, Top;

            // x, y, w, h in texels from the image's top-left, as Effects.cs places them.
            internal Cell(int x, int y, int w, int h)
            {
                const float INSET = 0.5f;
                Left = (x + INSET) / ATLAS_SIZE;
                Right = (x + w - INSET) / ATLAS_SIZE;
                Top = 1f - (y + INSET) / ATLAS_SIZE;
                Bottom = 1f - (y + h - INSET) / ATLAS_SIZE;
            }
        }

        // Per colour set (tap, hold, flick, critical): the cells of ArtSource/Tools/Effects.cs's atlas.
        private static readonly Cell[] _star = { new Cell(512, 0, 128, 128), new Cell(0, 512, 128, 128), new Cell(512, 512, 128, 128), new Cell(512, 256, 128, 128) };
        private static readonly Cell[] _ring = { new Cell(640, 0, 128, 128), new Cell(128, 512, 128, 128), new Cell(512, 640, 128, 128), new Cell(640, 256, 128, 128) };
        private static readonly Cell[] _studRing = { new Cell(512, 128, 128, 128), new Cell(0, 640, 128, 128), new Cell(512, 640, 128, 128), new Cell(512, 384, 128, 128) };
        private static readonly Cell[] _ripple = { new Cell(640, 128, 128, 128), new Cell(128, 640, 128, 128), new Cell(640, 128, 128, 128), new Cell(640, 384, 128, 128) };
        private static readonly Cell[] _beam = { new Cell(896, 128, 64, 128), new Cell(384, 640, 64, 128), new Cell(704, 640, 64, 128), new Cell(256, 384, 64, 128) };
        private static readonly Cell[] _smallRing = { new Cell(256, 896, 128, 128), new Cell(256, 640, 128, 128), new Cell(256, 896, 128, 128), new Cell(128, 896, 128, 128) };
        private static readonly Cell[] _twinkle = { new Cell(64, 64, 64, 64), new Cell(192, 64, 64, 64), new Cell(64, 64, 64, 64), new Cell(128, 64, 64, 64) };
        private static readonly Cell[] _sparkle = { new Cell(64, 0, 64, 64), new Cell(0, 0, 64, 64), new Cell(128, 128, 64, 64), new Cell(64, 128, 64, 64) };
        private static readonly Cell[] _glow = { new Cell(896, 0, 128, 128), new Cell(384, 512, 128, 128), new Cell(768, 512, 128, 128), new Cell(384, 768, 128, 128) };
        private static readonly Cell[] _pulse = { new Cell(896, 0, 128, 128), new Cell(256, 512, 128, 128), new Cell(768, 512, 128, 128), new Cell(256, 768, 128, 128) };
        private static readonly Cell[] _streak = { new Cell(896, 512, 128, 256), new Cell(896, 512, 128, 256), new Cell(896, 512, 128, 256), new Cell(896, 768, 128, 256) };
        private static readonly Cell[] _column = { new Cell(0, 256, 32, 128), new Cell(32, 256, 32, 128), new Cell(64, 256, 32, 128), new Cell(96, 256, 32, 128) };
        private static readonly Cell _plainBeam = new Cell(256, 256, 64, 128);
        private static readonly Cell _core = new Cell(192, 0, 64, 64);

        // The effect being emitted.
        private Effect _effect;
        private uint _tint;

        /// <param name="effectNames">The engine's particle effects, in id order.</param>
        public SonolusParticles(IReadOnlyList<string> effectNames)
        {
            _styles = new SonolusParticleStyle[effectNames.Count];
            for (int i = 0; i < _styles.Length; i++) _styles[i] = SonolusParticleStyle.For(effectNames[i]);
            _layerOf = new byte[_styles.Length];
        }

        /// <summary>Effects alive.</summary>
        public int Count => _count;

        /// <summary>Quads <see cref="Emit"/> wrote.</summary>
        public int QuadCount { get; private set; }

        public float[] Corners => _corners;

        public float[] TextureRects => _texture;

        public byte[] Colors => _colors;

        /// <summary>Which texture each quad draws with, by <see cref="SetLayer"/>; 0 is the built-in atlas.</summary>
        public byte[] Layers => _layers;

        /// <summary>Draws effect <paramref name="effectId"/> with texture <paramref name="layer"/> from now on.</summary>
        public void SetLayer(int effectId, byte layer) => _layerOf[effectId] = layer;

        public bool Has(int effectId) => effectId >= 0 && effectId < _styles.Length && _styles[effectId].IsDrawn;

        public SonolusParticleStyle StyleOf(int effectId) => _styles[effectId];

        /// <summary>The engine time of the frame about to run: effects spawned in it start then.</summary>
        public void BeginFrame(double now) => _now = now;

        public int Spawn(int effectId, double x1, double y1, double x2, double y2, double x3, double y3, double x4, double y4,
            double duration, bool loop)
        {
            int handle = _nextHandle++;
            if (!Has(effectId) || !(duration > 0)) return handle;
            if (_count == _effects.Length) Array.Resize(ref _effects, _count * 2);
            uint seed = (uint)handle * 2654435761u;
            _effects[_count] = new Effect
            {
                Handle = handle, Id = effectId, Start = _now, Duration = duration, Loop = loop, Seed = seed,
                X1 = (float)x1, Y1 = (float)y1, X2 = (float)x2, Y2 = (float)y2,
                X3 = (float)x3, Y3 = (float)y3, X4 = (float)x4, Y4 = (float)y4,
            };
            _slots[handle] = _count;
            _count++;
            return handle;
        }

        public void Move(int handle, double x1, double y1, double x2, double y2, double x3, double y3, double x4, double y4)
        {
            if (!_slots.TryGetValue(handle, out int slot)) return;
            ref Effect e = ref _effects[slot];
            e.X1 = (float)x1;
            e.Y1 = (float)y1;
            e.X2 = (float)x2;
            e.Y2 = (float)y2;
            e.X3 = (float)x3;
            e.Y3 = (float)y3;
            e.X4 = (float)x4;
            e.Y4 = (float)y4;
        }

        public void Destroy(int handle)
        {
            if (_slots.TryGetValue(handle, out int slot)) RemoveAt(slot);
        }

        /// <summary>Drops every effect: the run is over.</summary>
        public void Clear()
        {
            _count = 0;
            _slots.Clear();
            QuadCount = 0;
        }

        /// <summary>Ends the effects that ran their course by <paramref name="now"/> and writes the rest as quads.</summary>
        public void Emit(double now)
        {
            QuadCount = 0;
            int needed = _count * MAX_QUADS_PER_EFFECT;
            if (_colors.Length < needed * 4)
            {
                int quads = Math.Max(needed, _colors.Length / 2);
                _corners = new float[quads * 8];
                _texture = new float[quads * 4];
                _colors = new byte[quads * 4];
                _layers = new byte[quads];
            }

            for (int i = 0; i < _count;)
            {
                Effect e = _effects[i];
                double elapsed = (now - e.Start) / e.Duration;
                if (!e.Loop && elapsed >= 1.0)
                {
                    RemoveAt(i);
                    continue;
                }

                float progress = e.Loop ? (float)(elapsed - Math.Floor(elapsed)) : (float)Math.Max(0.0, elapsed);
                _effect = e;
                _layer = _layerOf[e.Id];
                Draw(_styles[e.Id], progress);
                i++;
            }
        }

        private void RemoveAt(int slot)
        {
            _slots.Remove(_effects[slot].Handle);
            _count--;
            if (slot == _count) return;
            _effects[slot] = _effects[_count];
            _slots[_effects[slot].Handle] = slot;
        }

        private void Draw(SonolusParticleStyle style, float p)
        {
            int set = (int)style.Palette;
            _tint = style.Tint;
            float fade = 1f - p;
            switch (style.Kind)
            {
                case SonolusParticleKind.Lane:
                {
                    // Up the lane from the line; a note's column rises, the empty tap's only flashes.
                    float height = style.Plain ? 1f : Math.Min(1f, 0.25f + p / 0.12f);
                    Put(style.Plain ? _plainBeam : _beam[set], 0.5f, height * 0.5f, 0.5f, height * 0.5f,
                        (style.Plain ? 0.55f : 0.9f) * Pow(fade, 1.6f));
                    break;
                }

                case SonolusParticleKind.Circular:
                {
                    float spread = EaseOut(p);
                    Square(_ring[set], 0.5f, 0.5f, 0.2f + 0.3f * spread, fade);
                    Square(_ripple[set], 0.5f, 0.5f, 0.1f + 0.4f * spread, 0.7f * fade * fade);
                    Square(_star[set], 0.5f, 0.5f, 0.22f + 0.08f * spread, Math.Max(0f, 1f - p / 0.45f));
                    if (style.Palette == SonolusParticlePalette.Critical) Square(_studRing[set], 0.5f, 0.5f, 0.3f + 0.2f * spread, 0.8f * fade);
                    break;
                }

                case SonolusParticleKind.Linear:
                {
                    Dome(_glow[set], 0.3f + 0.1f * p, 0.36f + 0.12f * p, fade);
                    Dome(_core, 0.16f * (1f + 0.5f * p), 0.2f * (1f + 0.5f * p), Math.Max(0f, 1f - p / 0.6f));
                    float rise = EaseOut(p), appear = Math.Min(1f, p / 0.08f);
                    for (int i = 0; i < 6; i++)
                    {
                        float u = 0.18f + 0.64f * Random(i * 3), v = 0.1f + (0.3f + 0.5f * Random(i * 3 + 1)) * rise;
                        Square(_sparkle[set], u, v, 0.05f + 0.03f * Random(i * 3 + 2), appear * fade);
                    }

                    Square(_twinkle[set], 0.32f + 0.36f * Random(20), 0.2f + 0.4f * rise, 0.09f * fade, fade);
                    break;
                }

                case SonolusParticleKind.Directional:
                {
                    float rise = EaseOut(p);
                    Put(_streak[set], 0.5f, 0.05f + 0.45f * (0.45f + 0.55f * rise), 0.24f, 0.45f * (0.45f + 0.55f * rise), fade);
                    break;
                }

                case SonolusParticleKind.Tick:
                {
                    float spread = EaseOut(p);
                    Square(_smallRing[set], 0.5f, 0.5f, 0.18f + 0.32f * spread, fade);
                    Square(_twinkle[set], 0.5f, 0.5f, 0.22f * (1f - 0.6f * p), fade * fade);
                    break;
                }

                case SonolusParticleKind.Slot:
                {
                    float height = 0.45f + 0.35f * EaseOut(p);
                    Put(_column[set], 0.5f, height * 0.5f, 0.16f, height * 0.5f, 0.8f * Pow(fade, 1.5f));
                    break;
                }

                case SonolusParticleKind.Trail:
                {
                    float height = 0.3f + 0.5f * EaseOut(p);
                    Put(_column[set], 0.5f, height * 0.5f, 0.12f, height * 0.5f, 0.7f * fade);
                    break;
                }

                case SonolusParticleKind.HoldCircular:
                {
                    float pulse = (float)Math.Sin(p * TAU);
                    Square(_pulse[set], 0.5f, 0.5f, 0.3f + 0.03f * pulse, 0.75f + 0.2f * pulse);
                    Square(_ring[set], 0.5f, 0.5f, 0.12f + 0.3f * p, 0.6f * fade);
                    break;
                }

                case SonolusParticleKind.HoldLinear:
                {
                    float pulse = (float)Math.Sin(p * TAU);
                    Dome(_glow[set], 0.28f + 0.03f * pulse, 0.34f + 0.04f * pulse, 0.7f + 0.2f * pulse);
                    for (int i = 0; i < 4; i++)
                    {
                        float phase = p + i * 0.25f;
                        phase -= (float)Math.Floor(phase);
                        float u = 0.25f + 0.5f * Random(i);
                        Square(_sparkle[set], u, 0.08f + 0.65f * phase, 0.05f, 0.9f * (float)Math.Sin(phase * Math.PI));
                    }

                    break;
                }
            }
        }

        // A square in the quad's units: the effect quads are square where the engine means a round shape.
        private void Square(Cell cell, float u, float v, float half, float alpha) => Put(cell, u, v, half, half, alpha);

        // The upper half of a round cell, standing on the middle of the quad's bottom edge (the note): the standing
        // effects' quads start at the note, so the light around it shows only above.
        private void Dome(Cell cell, float halfU, float height, float alpha)
        {
            if (!Put(cell, 0.5f, height * 0.5f, halfU, height * 0.5f, alpha)) return;
            _texture[(QuadCount - 1) * 4 + 1] = (cell.Bottom + cell.Top) * 0.5f;
        }

        // A cell centred at (u, v) of the effect's quad (0 to 1 from its bottom-left), half-sizes in the same units.
        // False when it would not show.
        private bool Put(Cell cell, float u, float v, float halfU, float halfV, float alpha)
        {
            if (alpha <= 0.002f || halfU <= 0f || halfV <= 0f) return false;
            int q = QuadCount++;
            int c = q * 8;
            Map(u - halfU, v - halfV, out _corners[c], out _corners[c + 1]);
            Map(u - halfU, v + halfV, out _corners[c + 2], out _corners[c + 3]);
            Map(u + halfU, v + halfV, out _corners[c + 4], out _corners[c + 5]);
            Map(u + halfU, v - halfV, out _corners[c + 6], out _corners[c + 7]);
            int r = q * 4;
            _texture[r] = cell.Left;
            _texture[r + 1] = cell.Bottom;
            _texture[r + 2] = cell.Right;
            _texture[r + 3] = cell.Top;
            _colors[r] = (byte)(_tint >> 16);
            _colors[r + 1] = (byte)(_tint >> 8);
            _colors[r + 2] = (byte)_tint;
            _colors[r + 3] = (byte)(Math.Min(1f, alpha) * 255f + 0.5f);
            _layers[q] = _layer;
            return true;
        }

        // Bilinear from the quad's corners: bl (1), tl (2), tr (3), br (4).
        private void Map(float u, float v, out float x, out float y)
        {
            ref readonly Effect e = ref _effect;
            float bottomX = e.X1 + (e.X4 - e.X1) * u, bottomY = e.Y1 + (e.Y4 - e.Y1) * u;
            float topX = e.X2 + (e.X3 - e.X2) * u, topY = e.Y2 + (e.Y3 - e.Y2) * u;
            x = bottomX + (topX - bottomX) * v;
            y = bottomY + (topY - bottomY) * v;
        }

        // A number from 0 to 1, fixed for the effect and the index.
        private float Random(int index)
        {
            uint h = _effect.Seed ^ ((uint)index * 0x9E3779B9u);
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }

        private static float EaseOut(float p) => 1f - (1f - p) * (1f - p);

        private static float Pow(float x, float y) => (float)Math.Pow(x, y);
    }
}
