using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenSekai.Infrastructure.Packages;
using OpenSekai.MaterialPacks;
using Sekai;
using Sekai.Live;
using UnityEngine;

namespace OpenSekai.App.UI
{
    /// <summary>
    /// The lane a live would draw with the current resource packs: the live's own base, dividers and
    /// judgement line (<see cref="LaneView"/>), each replaced by a pack's <c>lane.*</c> slot where there is one.
    /// Owns the packs' textures.
    /// </summary>
    internal sealed class PreviewLaneLook : IDisposable
    {
        private LiveSpriteSkin _skin;

        private PreviewLaneLook(IReadOnlyList<LanePart> parts, LiveSpriteSkin skin)
        {
            Parts = parts;
            _skin = skin;
        }

        /// <summary>Base, dividers and judgement line, bottom first.</summary>
        internal IReadOnlyList<LanePart> Parts { get; }

        /// <summary>
        /// Null when the live's lane cannot be loaded. A pack file that fails leaves the built-in layer, as in a live.
        /// </summary>
        internal static async Task<PreviewLaneLook> LoadAsync(float laneAlpha, float lineAlpha, CancellationToken token)
        {
            LaneView lane = await LiveViewFactory.LoadLaneAsync(token);
            if (lane == null) return null;
            MaterialPackStore store = await MaterialPackStore.OpenSharedAsync();
            token.ThrowIfCancellationRequested();
            MaterialPackBindings bindings = store.Capture();
            LiveSpriteSkin skin = null;
            try
            {
                foreach (MaterialSpriteBinding binding in bindings.Lane)
                {
                    if (binding.Source == null) continue;
                    try
                    {
                        byte[] bytes = await Task.Run(() => MaterialPackArchive.ReadVerified(binding.Path, binding.Media.Hash), token);
                        token.ThrowIfCancellationRequested();
                        skin ??= new LiveSpriteSkin();
                        skin.Bind(binding.Slot, MaterialPackTexture.Decode(bytes, binding.Media.File), binding.Media);
                    }
                    catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or UnityException)
                    {
                        Debug.LogWarning("[TimingPreview] " + binding.Slot + " (" + binding.Media.File + "): " + e.Message);
                    }
                }

                var look = new PreviewLaneLook(lane.Describe(skin, laneAlpha, lineAlpha), skin);
                skin = null;
                return look;
            }
            finally
            {
                skin?.Dispose();
                store.Release();
            }
        }

        public void Dispose()
        {
            _skin?.Dispose();
            _skin = null;
        }
    }
}
