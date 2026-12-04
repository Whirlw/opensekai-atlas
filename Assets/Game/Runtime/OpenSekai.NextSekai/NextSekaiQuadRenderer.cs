using System;
using Sekai;
using Sekai.Live;
using UnityEngine;

namespace OpenSekai.NextSekai.Live
{
    /// <summary>
    /// The dynamic-stage engine's host: collects a frame's draw calls as quads of the note skin's atlas
    /// (<see cref="SonolusQuadBatch"/>), sorts them by z (ties keep call order, as in Sonolus, with hold ribbons under
    /// the notes of their depth) and writes them into one mesh drawn by an orthographic camera in Sonolus screen
    /// units, with texture coordinates set up for the perspective shader. Particle effects are drawn with the live's
    /// hit effect atlas (<see cref="SonolusParticles"/>) into a second mesh over the stage, adding their light to it.
    /// Sound effects go to <see cref="SonolusSoundEffects"/>. Allocates only when a frame has more quads or effects
    /// than any frame before it. A resource pack's note art is drawn over the atlas when the run starts.
    /// </summary>
    internal sealed class NextSekaiQuadRenderer : ISonolusPlayHost, IDisposable
    {
        /// <summary>The bundle with the live's hit effect atlas; both built-in effect sets draw with it.</summary>
        private const string EFFECT_BUNDLE = "effect_asset/live/tap_effect/0";

        private const string EFFECT_ATLAS = "tex_note_common_all_v2.png";

        private readonly SonolusQuadBatch _batch;
        private readonly NextSekaiQuadMesh _stage;
        private readonly SonolusParticles _particles;
        private readonly NextSekaiQuadMesh _particleMesh;
        private readonly SonolusSoundEffects _sounds;
        private readonly NextSekaiSkinPatch _skinPatch;
        private int _nextHandle = 1;

        /// <param name="noteSkinIndex">The built-in note skin whose atlas the stage draws with, 0 or 1.</param>
        /// <param name="longNoteOpacity">The player's long-note body opacity, applied to hold ribbons.</param>
        /// <param name="sounds">Where the engine's sound effects go; null plays none.</param>
        /// <param name="particles">Whether the engine's particle effects are drawn; without them it falls back.</param>
        /// <param name="packNotes">The resource pack's note art, drawn over the atlas (<see cref="NextSekaiSkinPatch"/>); null keeps the atlas.</param>
        public NextSekaiQuadRenderer(SonolusEngine engine, Transform parent, int noteSkinIndex, float longNoteOpacity = 1f,
            SonolusSoundEffects sounds = null, bool particles = true, LiveNoteSkin packNotes = null)
        {
            _sounds = sounds;
            _batch = new SonolusQuadBatch(engine.SpriteNames, longNoteOpacity);
            Texture texture = AssetBundleUtility.LoadAsset<Texture>(LiveConfig.GetNoteBundleName(noteSkinIndex), NextSekaiSkinLayout.FILE_NAME);
            if (texture == null)
            {
                Debug.LogError($"The note skin has no {NextSekaiSkinLayout.FILE_NAME}; the dynamic stage draws without art.");
                texture = Texture2D.whiteTexture;
            }
            else
            {
                _skinPatch = NextSekaiSkinPatch.Create(texture, packNotes);
                if (_skinPatch != null) texture = _skinPatch.Texture;
            }

            _stage = new NextSekaiQuadMesh("NextSekaiQuads", parent, texture, false, _batch.Capacity);
            Texture effects = particles ? AssetBundleUtility.LoadAsset<Texture>(EFFECT_BUNDLE, EFFECT_ATLAS) : null;
            if (effects != null)
            {
                _particles = new SonolusParticles(engine.ParticleEffectNames);
                _particleMesh = new NextSekaiQuadMesh("NextSekaiParticles", _stage.Object.transform, effects, true, 256);
            }
            else if (particles)
            {
                Debug.LogError($"The live has no {EFFECT_ATLAS}; the dynamic stage plays no particle effects.");
            }
        }

        public int QuadCount => _batch.Count;

        /// <summary>The resource pack's note slots drawn over the atlas.</summary>
        public int PackSlotCount => _skinPatch?.SlotCount ?? 0;

        /// <summary>The texture the stage draws with.</summary>
        public Texture StageTexture => _stage.Texture;

        /// <summary>Particle effects alive.</summary>
        public int ParticleCount => _particles?.Count ?? 0;

        /// <summary>Quads the particle effects drew in the last frame.</summary>
        public int ParticleQuadCount => _particles?.QuadCount ?? 0;

        /// <summary>
        /// The object the stage mesh is drawn on, with the particles' as its child; the live's views take it in front
        /// of their camera.
        /// </summary>
        public GameObject Object => _stage.Object;

        /// <summary>
        /// Starts a frame at engine time <paramref name="now"/>; the stage pieces follow the runtime's stage layout
        /// (<see cref="SonolusQuadBatch.SetStageDepths(SonolusPlayRuntime)"/>).
        /// </summary>
        public void BeginFrame(SonolusPlayRuntime runtime, double now)
        {
            _skinPatch?.Restore();
            _batch.Clear();
            _batch.SetStageDepths(runtime);
            _particles?.BeginFrame(now);
        }

        /// <summary>Sorts this frame's quads and uploads them with the particle effects as they are at <paramref name="now"/>.</summary>
        public void EndFrame(double now)
        {
            _batch.Sort();
            _stage.Upload(_batch.Corners, _batch.TextureRects, _batch.Colors, _batch.Order, _batch.Count);
            if (_particles == null) return;
            _particles.Emit(now);
            _particleMesh.Upload(_particles.Corners, _particles.TextureRects, _particles.Colors, null, _particles.QuadCount);
        }

        /// <summary>Takes every particle effect off the stage: the run is over.</summary>
        public void ClearParticles()
        {
            if (_particles == null) return;
            _particles.Clear();
            _particleMesh.Upload(_particles.Corners, _particles.TextureRects, _particles.Colors, null, 0);
        }

        public bool HasSprite(int spriteId) => _batch.HasSprite(spriteId);

        public bool HasEffectClip(int clipId) => _sounds != null && _sounds.Has(clipId);

        public bool HasParticleEffect(int effectId) => _particles != null && _particles.Has(effectId);

        public void Draw(int spriteId, double x1, double y1, double x2, double y2, double x3, double y3, double x4,
            double y4, double z, double alpha) =>
            _batch.Draw(spriteId, x1, y1, x2, y2, x3, y3, x4, y4, z, alpha);

        public void PlayEffect(int clipId, double time, double minDistance) => _sounds?.Play(clipId, time, minDistance);

        public int PlayLoopedEffect(int clipId, double time) => _sounds != null ? _sounds.PlayLooped(clipId, time) : _nextHandle++;

        public void StopLoopedEffect(int handle, double time) => _sounds?.StopLooped(handle, time);

        public int SpawnParticleEffect(int effectId, double x1, double y1, double x2, double y2, double x3, double y3,
            double x4, double y4, double duration, bool loop) =>
            _particles != null ? _particles.Spawn(effectId, x1, y1, x2, y2, x3, y3, x4, y4, duration, loop) : _nextHandle++;

        public void MoveParticleEffect(int handle, double x1, double y1, double x2, double y2, double x3, double y3,
            double x4, double y4) =>
            _particles?.Move(handle, x1, y1, x2, y2, x3, y3, x4, y4);

        public void DestroyParticleEffect(int handle) => _particles?.Destroy(handle);

        public void Dispose()
        {
            _particleMesh?.Dispose();
            _stage.Dispose();
            _skinPatch?.Dispose();
            // The atlas's load took a reference to its bundle on device.
            if (_particleMesh != null) AssetBundleUtility.UnloadAssetBundle(EFFECT_BUNDLE);
        }
    }
}
