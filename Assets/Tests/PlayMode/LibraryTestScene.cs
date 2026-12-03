using System;
using System.Collections;
using System.Collections.Generic;
using OpenSekai.App.UI;
using Sekai;
using UnityEngine;
using SceneLoader = UnityEngine.SceneManagement.SceneManager;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace OpenSekai.Tests.PlayMode
{
    /// <summary>Takes the test runner back out of the Library scene after a fixture that booted it.</summary>
    internal static class LibraryTestScene
    {
        /// <summary>
        /// Swaps every loaded scene for an empty one and removes the persistent objects the Library leaves
        /// behind, so the fixtures that run next start as they do on their own. Left running, the menu music
        /// fades back in under the audio tests' measurements, and a loaded scene named Library stops a test
        /// from creating one.
        /// </summary>
        internal static IEnumerator Leave()
        {
            if (ScreenManager.ExistsInstance) ScreenManager.Instance.ExitScene();
            var manager = UnityEngine.Object.FindFirstObjectByType<Sekai.SceneManager>();
            if (manager != null) UnityEngine.Object.Destroy(manager.gameObject);

            var loaded = new List<UnityScene>();
            for (int i = 0; i < SceneLoader.sceneCount; i++) loaded.Add(SceneLoader.GetSceneAt(i));
            UnityScene empty = SceneLoader.CreateScene("PlayModeTests-" + Guid.NewGuid().ToString("N"));
            SceneLoader.SetActiveScene(empty);
            foreach (UnityScene scene in loaded)
            {
                if (scene.isLoaded) yield return SceneLoader.UnloadSceneAsync(scene);
            }

            MenuMusic.Shutdown();
            // The audio runtime's own listener takes over again once the Library's cameras are gone.
            yield return null;
            yield return null;
        }
    }
}
