using System;
using Sekai;
using Sekai.Live;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpenSekai.NextSekai.Live
{
    /// <summary>
    /// The dynamic-stage engine's host: collects a frame's draw calls as quads of the note skin's atlas
    /// (<see cref="SonolusQuadBatch"/>), sorts them by z (ties keep call order, as in Sonolus, with hold ribbons under
    /// the notes of their depth) and writes them into
    /// one mesh drawn by an orthographic camera in Sonolus screen units, with texture coordinates set up for the
    /// perspective shader. Sound effects go to <see cref="SonolusSoundEffects"/>; particles are not played yet (plan
    /// S4). Allocates only when a frame has more quads than any frame before it.
    /// </summary>
    internal sealed class NextSekaiQuadRenderer : ISonolusPlayHost, IDisposable
    {
        private readonly SonolusQuadBatch _batch;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly GameObject _object;
        private readonly SonolusSoundEffects _sounds;
        private int _nextHandle = 1;

        private Vector3[] _vertices;
        private Vector3[] _uvBuffer;
        private Color32[] _colorBuffer;
        private int[] _triangles;

        /// <param name="noteSkinIndex">The built-in note skin whose atlas the stage draws with, 0 or 1.</param>
        /// <param name="longNoteOpacity">The player's long-note body opacity, applied to hold ribbons.</param>
        /// <param name="sounds">Where the engine's sound effects go; null plays none.</param>
        public NextSekaiQuadRenderer(SonolusEngine engine, Transform parent, int noteSkinIndex, float longNoteOpacity = 1f,
            SonolusSoundEffects sounds = null)
        {
            _sounds = sounds;
            _batch = new SonolusQuadBatch(engine.SpriteNames, longNoteOpacity);
            Texture texture = AssetBundleUtility.LoadAsset<Texture>(LiveConfig.GetNoteBundleName(noteSkinIndex), NextSekaiSkinLayout.FILE_NAME);
            if (texture == null)
            {
                Debug.LogError($"The note skin has no {NextSekaiSkinLayout.FILE_NAME}; the dynamic stage draws without art.");
                texture = Texture2D.whiteTexture;
            }

            Resize(_batch.Capacity);
            _mesh = new Mesh { name = "NextSekaiQuads", indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(1000, 1000, 10));
            var shader = ResourceCatalog.NextSekaiQuadShader.Load();
            _material = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { mainTexture = texture };
            _object = new GameObject("NextSekaiQuads");
            _object.transform.SetParent(parent, false);
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var meshRenderer = _object.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = _material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        public int QuadCount => _batch.Count;

        /// <summary>The object the stage mesh is drawn on; the live's views take it in front of their camera.</summary>
        public GameObject Object => _object;

        /// <summary>Starts a frame; the stage pieces follow the runtime's stage layout (<see cref="SonolusQuadBatch.SetStageDepths(SonolusPlayRuntime)"/>).</summary>
        public void BeginFrame(SonolusPlayRuntime runtime)
        {
            _batch.Clear();
            _batch.SetStageDepths(runtime);
        }

        /// <summary>Sorts this frame's quads and uploads them.</summary>
        public void EndFrame()
        {
            _batch.Sort();
            int count = _batch.Count;
            if (_vertices.Length < _batch.Capacity * 4) Resize(_batch.Capacity);
            float[] corners = _batch.Corners, rects = _batch.TextureRects;
            byte[] colors = _batch.Colors;
            int[] order = _batch.Order;
            for (int i = 0; i < count; i++)
            {
                int quad = order[i];
                int c = quad * 8;
                int r = quad * 4;
                int v = i * 4;
                float x0 = corners[c], y0 = corners[c + 1], x1 = corners[c + 2], y1 = corners[c + 3];
                float x2 = corners[c + 4], y2 = corners[c + 5], x3 = corners[c + 6], y3 = corners[c + 7];
                _vertices[v] = new Vector3(x0, y0, 0);
                _vertices[v + 1] = new Vector3(x1, y1, 0);
                _vertices[v + 2] = new Vector3(x2, y2, 0);
                _vertices[v + 3] = new Vector3(x3, y3, 0);
                SonolusQuadBatch.Weights(x0, y0, x1, y1, x2, y2, x3, y3, out float q0, out float q1, out float q2, out float q3);
                float left = rects[r], bottom = rects[r + 1], right = rects[r + 2], top = rects[r + 3];
                _uvBuffer[v] = new Vector3(left * q0, bottom * q0, q0);
                _uvBuffer[v + 1] = new Vector3(left * q1, top * q1, q1);
                _uvBuffer[v + 2] = new Vector3(right * q2, top * q2, q2);
                _uvBuffer[v + 3] = new Vector3(right * q3, bottom * q3, q3);
                var color = new Color32(colors[r], colors[r + 1], colors[r + 2], colors[r + 3]);
                _colorBuffer[v] = color;
                _colorBuffer[v + 1] = color;
                _colorBuffer[v + 2] = color;
                _colorBuffer[v + 3] = color;
            }

            _mesh.Clear(true);
            _mesh.SetVertices(_vertices, 0, count * 4);
            _mesh.SetUVs(0, _uvBuffer, 0, count * 4);
            _mesh.SetColors(_colorBuffer, 0, count * 4);
            _mesh.SetTriangles(_triangles, 0, count * 6, 0, false);
        }

        public bool HasSprite(int spriteId) => _batch.HasSprite(spriteId);

        public bool HasEffectClip(int clipId) => _sounds != null && _sounds.Has(clipId);

        public bool HasParticleEffect(int effectId) => false;

        public void Draw(int spriteId, double x1, double y1, double x2, double y2, double x3, double y3, double x4,
            double y4, double z, double alpha) =>
            _batch.Draw(spriteId, x1, y1, x2, y2, x3, y3, x4, y4, z, alpha);

        public void PlayEffect(int clipId, double time, double minDistance) => _sounds?.Play(clipId, time, minDistance);

        public int PlayLoopedEffect(int clipId, double time) => _sounds != null ? _sounds.PlayLooped(clipId, time) : _nextHandle++;

        public void StopLoopedEffect(int handle, double time) => _sounds?.StopLooped(handle, time);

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

        private void Resize(int quads)
        {
            _vertices = new Vector3[quads * 4];
            _uvBuffer = new Vector3[quads * 4];
            _colorBuffer = new Color32[quads * 4];
            _triangles = new int[quads * 6];
            for (int q = 0; q < quads; q++)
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
    }
}
