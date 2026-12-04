using System;
using System.Collections.Generic;
using Sekai;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenSekai.NextSekai.Live
{
    /// <summary>
    /// The dynamic-stage engine's host: collects a frame's draw calls, sorts them by z (ties keep call order, as
    /// in Sonolus) and writes them into one mesh drawn by an orthographic camera in Sonolus screen units.
    /// Sound effects and particles are not played yet (plan S4). Allocates only when a frame has more quads
    /// than any frame before it.
    /// </summary>
    internal sealed class NextSekaiQuadRenderer : ISonolusPlayHost, IDisposable
    {
        private const int INITIAL_QUADS = 2048;

        private readonly SonolusSpriteStyle[] _styles;
        private readonly Rect[] _uvs;
        private readonly Color[] _colors;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly GameObject _object;
        private readonly DepthOrder _depthOrder = new DepthOrder();
        private int _nextHandle = 1;

        private int _count;
        private int[] _order = new int[INITIAL_QUADS];
        private int[] _sprites = new int[INITIAL_QUADS];
        private float[] _corners = new float[INITIAL_QUADS * 8];
        private float[] _alphas = new float[INITIAL_QUADS];
        private double[] _depths = new double[INITIAL_QUADS];
        private Vector3[] _vertices = new Vector3[INITIAL_QUADS * 4];
        private Vector2[] _uvBuffer = new Vector2[INITIAL_QUADS * 4];
        private Color32[] _colorBuffer = new Color32[INITIAL_QUADS * 4];
        private int[] _triangles = new int[INITIAL_QUADS * 6];

        public NextSekaiQuadRenderer(SonolusEngine engine, Transform parent)
        {
            var names = engine.SpriteNames;
            _styles = new SonolusSpriteStyle[names.Count];
            _uvs = new Rect[names.Count];
            _colors = new Color[names.Count];
            for (int i = 0; i < names.Count; i++)
            {
                var style = SonolusSpriteStyle.For(names[i]);
                _styles[i] = style;
                _uvs[i] = NextSekaiAtlas.UvOf(style.Shape);
                _colors[i] = new Color(style.R, style.G, style.B, style.A);
            }

            FillTriangles(0);
            _mesh = new Mesh { name = "NextSekaiQuads", indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(1000, 1000, 10));
            var shader = ResourceCatalog.AlphaBlendedParticleShader.Load();
            _material = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { mainTexture = NextSekaiAtlas.Texture };
            _object = new GameObject("NextSekaiQuads");
            _object.transform.SetParent(parent, false);
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var meshRenderer = _object.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = _material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        public int QuadCount => _count;

        public void BeginFrame() => _count = 0;

        /// <summary>Sorts this frame's quads and uploads them.</summary>
        public void EndFrame()
        {
            for (int i = 0; i < _count; i++) _order[i] = i;
            _depthOrder.Depths = _depths;
            Array.Sort(_order, 0, _count, _depthOrder);
            for (int i = 0; i < _count; i++)
            {
                int quad = _order[i];
                int sprite = _sprites[quad];
                var uv = _uvs[sprite];
                var color = _colors[sprite];
                color.a *= Mathf.Clamp01(_alphas[quad]);
                var color32 = (Color32)color;
                int c = quad * 8;
                int v = i * 4;
                _vertices[v] = new Vector3(_corners[c], _corners[c + 1], 0);
                _vertices[v + 1] = new Vector3(_corners[c + 2], _corners[c + 3], 0);
                _vertices[v + 2] = new Vector3(_corners[c + 4], _corners[c + 5], 0);
                _vertices[v + 3] = new Vector3(_corners[c + 6], _corners[c + 7], 0);
                _uvBuffer[v] = new Vector2(uv.xMin, uv.yMin);
                _uvBuffer[v + 1] = new Vector2(uv.xMin, uv.yMax);
                _uvBuffer[v + 2] = new Vector2(uv.xMax, uv.yMax);
                _uvBuffer[v + 3] = new Vector2(uv.xMax, uv.yMin);
                _colorBuffer[v] = color32;
                _colorBuffer[v + 1] = color32;
                _colorBuffer[v + 2] = color32;
                _colorBuffer[v + 3] = color32;
            }

            _mesh.Clear(true);
            _mesh.SetVertices(_vertices, 0, _count * 4);
            _mesh.SetUVs(0, _uvBuffer, 0, _count * 4);
            _mesh.SetColors(_colorBuffer, 0, _count * 4);
            _mesh.SetTriangles(_triangles, 0, _count * 6, 0, false);
        }

        public bool HasSprite(int spriteId) => spriteId >= 0 && spriteId < _styles.Length && _styles[spriteId].IsDrawn;

        public bool HasEffectClip(int clipId) => false;

        public bool HasParticleEffect(int effectId) => false;

        public void Draw(int spriteId, double x1, double y1, double x2, double y2, double x3, double y3, double x4,
            double y4, double z, double alpha)
        {
            if (!HasSprite(spriteId) || alpha <= 0) return;
            if (_count == _sprites.Length) Grow();
            int i = _count++;
            _sprites[i] = spriteId;
            _depths[i] = z;
            _alphas[i] = (float)alpha;
            int c = i * 8;
            _corners[c] = (float)x1;
            _corners[c + 1] = (float)y1;
            _corners[c + 2] = (float)x2;
            _corners[c + 3] = (float)y2;
            _corners[c + 4] = (float)x3;
            _corners[c + 5] = (float)y3;
            _corners[c + 6] = (float)x4;
            _corners[c + 7] = (float)y4;
        }

        public void PlayEffect(int clipId, double time, double minDistance)
        {
        }

        public int PlayLoopedEffect(int clipId, double time) => _nextHandle++;

        public void StopLoopedEffect(int handle, double time)
        {
        }

        public int SpawnParticleEffect(int effectId, double x1, double y1, double x2, double y2, double x3, double y3,
            double x4, double y4, double duration, bool loop) => _nextHandle++;

        public void MoveParticleEffect(int handle, double x1, double y1, double x2, double y2, double x3, double y3,
            double x4, double y4)
        {
        }

        public void DestroyParticleEffect(int handle)
        {
        }

        public void Dispose()
        {
            if (_object != null) UnityEngine.Object.Destroy(_object);
            if (_mesh != null) UnityEngine.Object.Destroy(_mesh);
            if (_material != null) UnityEngine.Object.Destroy(_material);
        }

        private void Grow()
        {
            int size = _sprites.Length * 2;
            Array.Resize(ref _order, size);
            Array.Resize(ref _sprites, size);
            Array.Resize(ref _corners, size * 8);
            Array.Resize(ref _alphas, size);
            Array.Resize(ref _depths, size);
            Array.Resize(ref _vertices, size * 4);
            Array.Resize(ref _uvBuffer, size * 4);
            Array.Resize(ref _colorBuffer, size * 4);
            int filled = _triangles.Length / 6;
            Array.Resize(ref _triangles, size * 6);
            FillTriangles(filled);
        }

        private void FillTriangles(int from)
        {
            for (int q = from; q < _triangles.Length / 6; q++)
            {
                int t = q * 6;
                int v = q * 4;
                _triangles[t] = v;
                _triangles[t + 1] = v + 1;
                _triangles[t + 2] = v + 2;
                _triangles[t + 3] = v;
                _triangles[t + 4] = v + 2;
                _triangles[t + 5] = v + 3;
            }
        }

        /// <summary>Ascending z; equal z keeps the order the engine drew in.</summary>
        private sealed class DepthOrder : IComparer<int>
        {
            public double[] Depths { get; set; }

            public int Compare(int a, int b)
            {
                int byDepth = Depths[a].CompareTo(Depths[b]);
                return byDepth != 0 ? byDepth : a.CompareTo(b);
            }
        }
    }
}
