using System.Collections.Generic;
using OpenSekai.MaterialPacks;
using Sekai.Live;
using UnityEngine;

namespace Sekai
{
    /// <summary>Keep the prefab's emitters, UV animation and blend modes. Replace only selected material textures.</summary>
    public sealed class LiveHitEffectSkin : LiveEffectSkin
    {
        private readonly List<ParticleSystemController> _controllers = new();
        internal bool Paused { get; private set; }

        internal bool HasTemplateTexture(string prefabName) =>
            MaterialHitFxSlots.TryGetTemplate(prefabName, out string slot) &&
            TryGetBinding(slot, out var binding) && binding.texture != null;

        /// <summary>
        /// The pack's whole hit effect atlas for <paramref name="slot"/> (its template file, laid out like the built-in
        /// one), or false when the pack keeps the built-in atlas or draws the slot as a sequence.
        /// </summary>
        public bool TryGetAtlas(string slot, out Texture2D texture)
        {
            texture = null;
            if (_sequences.ContainsKey(slot) || !TryGetBinding(slot, out var binding)) return false;
            texture = binding.texture;
            return texture != null;
        }

        internal static GameObject LoadPrefab(string fallbackBundle, string prefabName, LiveHitEffectSkin skin) =>
            AssetBundleUtility.LoadAsset<GameObject>(BundleOf(fallbackBundle, prefabName, skin), prefabName);

        /// <summary>
        /// Reads the prefabs <see cref="LoadPrefab"/> would read on Unity's loading thread, a bundle at a time, so
        /// building the effect pools afterwards does not read them, and the textures they use, in its frames.
        /// </summary>
        internal static async Awaitable PreloadPrefabsAsync(string fallbackBundle, IEnumerable<string> prefabNames,
            LiveHitEffectSkin skin, System.Threading.CancellationToken token)
        {
            var byBundle = new Dictionary<string, List<string>>();
            foreach (string name in prefabNames)
            {
                string bundle = BundleOf(fallbackBundle, name, skin);
                if (bundle == null) continue;
                if (!byBundle.TryGetValue(bundle, out var names)) byBundle[bundle] = names = new List<string>();
                if (!names.Contains(name)) names.Add(name);
            }

            foreach (var pair in byBundle)
                await AssetBundleUtility.PreloadAssetsAsync<GameObject>(pair.Key, pair.Value, token);
        }

        private static string BundleOf(string fallbackBundle, string prefabName, LiveHitEffectSkin skin)
        {
            if (skin == null || !MaterialHitFxSlots.TryGetTemplate(prefabName, out string slot)) return fallbackBundle;
            int? templateSet = null;
            if (skin._sequences.TryGetValue(slot, out var sequence)) templateSet = sequence.slot.TemplateSet;
            else if (skin.TryGetBinding(slot, out var binding)) templateSet = binding.slot.TemplateSet;
            return templateSet.HasValue ? LiveConfig.GetEffectBundleName(templateSet.Value - 1) : fallbackBundle;
        }

        internal void SetPaused(bool paused)
        {
            if (Paused == paused) return;
            Paused = paused;
            foreach (var controller in _controllers)
                if (controller != null) controller.SetPackPaused(paused);
        }

        internal void ResetPlayback()
        {
            Paused = false;
            foreach (var controller in _controllers)
                if (controller != null) controller.ResetPackPlayback();
        }

        internal void Apply(ParticleSystemController controller, string prefabName)
        {
            if (!MaterialHitFxSlots.TryGetTemplate(prefabName, out string key)) return;
            if (_sequences.TryGetValue(key, out var sequence))
            {
                var particles = controller.GetComponentsInChildren<ParticleSystemRenderer>(true);
                var reference = System.Array.Find(particles, r => r.sharedMaterial != null && r.sharedMaterial.name != "mat_note_tail_01_v2");
                if (reference != null)
                {
                    var materials = System.Array.ConvertAll(sequence.textures, texture => MaterialFor(reference.sharedMaterial, texture));
                    controller.SetHitLayout(sequence.slot, key == "hitFx.screen.damage");
                    _controllers.Add(controller);
                    controller.Sequence = new HitEffectSequence(this, controller.transform, sequence.layers, materials, reference, key.Contains(".hold."));
                    foreach (var particle in particles) particle.enabled = false;
                    return;
                }
            }
            TryGetBinding(key, out var primary);
            TryGetBinding(key + ".trail", out var trail);
            if (primary.texture == null && trail.texture == null) return;

            _controllers.Add(controller);
            controller.SetHitLayout(primary.slot, key == "hitFx.screen.damage");
            foreach (var renderer in controller.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var original = materials[i];
                    if (original == null) continue;
                    var texture = original.name switch
                    {
                        "mat_note_common_all_v2" or "mat_ove_damage_add_01" => primary.texture,
                        "mat_note_tail_01_v2" => trail.texture,
                        _ => null
                    };
                    if (texture == null) continue;
                    materials[i] = MaterialFor(original, texture);
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        public override void Dispose()
        {
            _controllers.Clear();
            base.Dispose();
        }
    }
}
