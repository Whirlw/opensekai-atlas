using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Sekai
{
	public static class AssetBundleUtility
	{
		// Note prefabs are the one thing that changes with almost every rendering fix, and a
		// bundle that silently lags behind the sources is far more expensive than the few
		// megabytes they add to the player. They live in Assets/Game/Resources/note and are
		// loaded through the same path in the editor and on device.
		private const string RESOURCES_NOTE_BUNDLE_PREFIX = "live/note/custom";

		private static T LoadFromResources<T>(string bundleName, string resourceName) where T : UnityEngine.Object
		{
			if (string.IsNullOrEmpty(bundleName) || string.IsNullOrEmpty(resourceName))
			{
				return null;
			}

			if (!bundleName.StartsWith(RESOURCES_NOTE_BUNDLE_PREFIX, StringComparison.Ordinal))
			{
				return null;
			}

			// The callers pass the flat names the bundles used ("FlickNote", "longNoteLine.png"),
			// while a Resources folder keeps the on-disk layout, so strip the extension and try
			// the sub folders the prefabs and textures actually live in.
			string name = StripExtension(resourceName);
			for (int i = 0; i < _resourcesSubFolderCandidates.Length; i++)
			{
				T asset = Resources.Load<T>(bundleName + "/" + _resourcesSubFolderCandidates[i] + name);
				if (asset != null)
				{
					return asset;
				}
			}

			return null;
		}

		/// <summary>
		/// Reads the named note assets in the background, so that a later <see cref="LoadAsset{T}"/> of them
		/// returns at once instead of reading them in its frame. Every folder <see cref="LoadAsset{T}"/> would
		/// try is asked at the same time; the ones without the asset finish empty. Keep the returned assets
		/// referenced until those loads have run, or an asset unload in between undoes the work.
		/// </summary>
		internal static async Awaitable<List<UnityEngine.Object>> PreloadFromResourcesAsync(string bundleName,
			IReadOnlyList<string> resourceNames, CancellationToken token)
		{
			var loaded = new List<UnityEngine.Object>();
			if (string.IsNullOrEmpty(bundleName) || !bundleName.StartsWith(RESOURCES_NOTE_BUNDLE_PREFIX, StringComparison.Ordinal))
			{
				return loaded;
			}

			var requests = new List<ResourceRequest>();
			foreach (string resourceName in resourceNames)
			{
				string name = StripExtension(resourceName);
				foreach (string folder in _resourcesSubFolderCandidates)
					requests.Add(Resources.LoadAsync(bundleName + "/" + folder + name));
			}

			foreach (ResourceRequest request in requests)
			{
				await request;
				token.ThrowIfCancellationRequested();
				if (request.asset != null) loaded.Add(request.asset);
			}

			return loaded;
		}

		/// <summary>
		/// Reads the named assets of a bundle on Unity's loading thread, so that a later <see cref="LoadAsset{T}"/>
		/// of them returns at once. Opening the bundle stays on the main thread; it reads only the bundle's
		/// header. In the editor the assets come from their sources and nothing is read ahead.
		/// </summary>
		internal static async Awaitable PreloadAssetsAsync<T>(string bundleName, IReadOnlyList<string> resourceNames,
			CancellationToken token) where T : UnityEngine.Object
		{
			AssetBundleLoader loader = OpenForPreload(bundleName);
			if (loader != null) await loader.PreloadResourcesAsync<T>(resourceNames, token);
		}

		private static AssetBundleLoader OpenForPreload(string bundleName)
		{
#if UNITY_EDITOR
			return null;
#else
			if (string.IsNullOrEmpty(bundleName) || bundleName.StartsWith(RESOURCES_NOTE_BUNDLE_PREFIX, StringComparison.Ordinal))
			{
				return null;
			}

			return LoadAssetBundle(bundleName);
#endif
		}

		private static readonly string[] _resourcesSubFolderCandidates =
		{
			string.Empty,
			"textures/",
			"materials/",
			"textures/noteskin/",
			"noteskin/"
		};

		private static string StripExtension(string name)
		{
			int dot = name.LastIndexOf('.');
			int slash = name.LastIndexOf('/');
			return dot > slash && dot >= 0 ? name.Substring(0, dot) : name;
		}

		/// <summary>
		/// Note assets come from Resources everywhere. Other bundle assets come from their sources in the editor and
		/// from the packaged bundle on device, where each call adds a reference to the bundle.
		/// </summary>
		public static T LoadAsset<T>(string bundleName, string resourceName) where T : UnityEngine.Object
		{
			T resourceAsset = LoadFromResources<T>(bundleName, resourceName);
			if (resourceAsset != null)
			{
				return resourceAsset;
			}

#if UNITY_EDITOR
			return TryLoadAssetFromEditorSource<T>(bundleName, resourceName);
#else
			return LoadAssetBundle(bundleName)?.LoadResource<T>(resourceName);
#endif
		}

		public static void UnloadAssetBundle(string bundleName)
		{
			if (!string.IsNullOrEmpty(bundleName) && AssetManager.ExistsInstance)
			{
				AssetManager.Instance.DisposeImmediate(bundleName, false);
			}
		}

		private static AssetBundleLoader LoadAssetBundle(string bundleName)
		{
			if (string.IsNullOrEmpty(bundleName))
			{
				return null;
			}

			return AssetManager.Instance.LoadAssetBundle(bundleName);
		}

#if UNITY_EDITOR
		private static T TryLoadAssetFromEditorSource<T>(string bundleName, string resourceName) where T : UnityEngine.Object
		{
			if (string.IsNullOrEmpty(bundleName) || string.IsNullOrEmpty(resourceName))
			{
				return null;
			}

			foreach (string assetPath in GetEditorCandidateAssetPaths(bundleName, resourceName))
			{
				T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
				if (asset != null)
				{
					return asset;
				}

				UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
				for (int i = 0; i < subAssets.Length; i++)
				{
					if (subAssets[i] is T typedAsset)
					{
						return typedAsset;
					}
				}
			}

			return null;
		}

		private static IEnumerable<string> GetEditorCandidateAssetPaths(string bundleName, string resourceName)
		{
			string normalizedResource = NormalizeEditorPathPart(resourceName);
			string[] candidateNames = GetEditorCandidateNames(normalizedResource);
			HashSet<string> yieldedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string assetPath in GetEditorAssetPathsForBundle(bundleName))
			{
				if (IsEditorCandidateAssetPath(assetPath, candidateNames) && yieldedPaths.Add(assetPath))
				{
					yield return assetPath;
				}
			}
		}

		private static IEnumerable<string> GetEditorAssetPathsForBundle(string bundleName)
		{
			AssetBundleElement element = AssetBundleManager.Instance.GetAssetBundleElement(bundleName);
			if (element?.paths == null)
			{
				yield break;
			}

			for (int i = 0; i < element.paths.Length; i++)
			{
				if (!string.IsNullOrEmpty(element.paths[i]))
				{
					yield return element.paths[i];
				}
			}
		}

		private static bool IsEditorCandidateAssetPath(string assetPath, string[] candidateNames)
		{
			string normalizedPath = NormalizeEditorPathPart(assetPath);
			string fileName = Path.GetFileName(normalizedPath);
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(normalizedPath);

			for (int i = 0; i < candidateNames.Length; i++)
			{
				string candidateName = NormalizeEditorPathPart(candidateNames[i]);
				if (normalizedPath.EndsWith("/" + candidateName, StringComparison.OrdinalIgnoreCase)
					|| string.Equals(normalizedPath, candidateName, StringComparison.OrdinalIgnoreCase)
					|| string.Equals(fileName, Path.GetFileName(candidateName), StringComparison.OrdinalIgnoreCase)
					|| string.Equals(fileNameWithoutExtension, Path.GetFileNameWithoutExtension(candidateName), StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}

			return false;
		}

		private static string[] GetEditorCandidateNames(string resourceName)
		{
			if (resourceName.Contains("."))
			{
				return resourceName.EndsWith(".bytes", StringComparison.OrdinalIgnoreCase)
					? new[] { resourceName }
					: new[] { resourceName, resourceName + ".bytes" };
			}

			return new[]
			{
				resourceName,
				resourceName + ".prefab",
				resourceName + ".asset",
				resourceName + ".mat",
				resourceName + ".png",
				resourceName + ".jpg",
				resourceName + ".jpeg",
				resourceName + ".txt",
				resourceName + ".json",
				resourceName + ".acb",
				resourceName + ".awb",
				resourceName + ".bytes"
			};
		}

		private static string NormalizeEditorPathPart(string value)
		{
			return value.Replace('\\', '/').Trim('/');
		}
#endif
	}
}
