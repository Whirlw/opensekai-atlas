using UnityEngine;
using SekaiSceneManager = Sekai.SceneManager;

namespace OpenSekai.App.Bootstrap
{
    /// <summary>
    /// Loads the library scene again, so every page is built afresh: how a new interface language takes
    /// effect. The scene opens on the home page without the startup animation.
    /// </summary>
    internal static class LibraryRestart
    {
        private static bool _pending;

        internal static void Request()
        {
            _pending = true;
            SekaiSceneManager.Instance.RequestScene(SekaiSceneManager.Scene.Library);
        }

        /// <summary>True once after <see cref="Request"/>; the library's entry point asks as it starts.</summary>
        internal static bool Take()
        {
            bool pending = _pending;
            _pending = false;
            return pending;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlayMode() => _pending = false;
    }
}
