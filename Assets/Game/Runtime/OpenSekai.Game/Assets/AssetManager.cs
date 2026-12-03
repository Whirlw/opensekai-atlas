using System;
using System.Collections.Generic;
using CP;
using UnityEngine;

namespace Sekai
{
	/// <summary>
	/// Opens packaged AssetBundles on device, together with the bundles they depend on, and counts the references
	/// to each one. Callers go through <see cref="AssetBundleUtility"/>. The editor reads bundle assets from their
	/// sources, so outside tests this is only ever created in a player.
	/// </summary>
	public class AssetManager : SingletonMonoBehaviour<AssetManager>
	{
		private readonly Dictionary<string, AssetBundleLoader> _loaders = new Dictionary<string, AssetBundleLoader>();
		private readonly Dictionary<string, int> _referenceCounts = new Dictionary<string, int>();
		private readonly Dictionary<string, List<string>> _ownedDependencies = new Dictionary<string, List<string>>();

		/// <summary>
		/// Opens the bundle and its dependencies, or adds a reference to it if it is already open. Returns null when
		/// it or one of its dependencies cannot be opened; no reference is left behind then.
		/// </summary>
		public AssetBundleLoader LoadAssetBundle(string bundleName)
		{
			if (string.IsNullOrEmpty(bundleName))
			{
				return null;
			}

			if (_loaders.TryGetValue(bundleName, out AssetBundleLoader cachedLoader))
			{
				AddReference(bundleName);
				return cachedLoader;
			}

			var acquired = new List<string>();
			try
			{
				string[] dependencies = AssetBundleManager.Instance.GetDependencies(bundleName);
				if (dependencies != null && dependencies.Length > 0)
				{
					CheckCircularReferenceAssetBundleDependencies(bundleName);
					foreach (string dependency in dependencies)
					{
						if (LoadAssetBundle(dependency) == null)
							return null;
						acquired.Add(dependency);
					}
				}

				AssetBundle bundle = AssetBundleManager.Instance.LoadAssetBundle(bundleName);
				if (bundle == null)
				{
					return null;
				}

				var loader = new AssetBundleLoader(bundle);
				_loaders.Add(bundleName, loader);
				AddReference(bundleName);
				_ownedDependencies.Add(bundleName, acquired);
				return loader;
			}
			finally
			{
				if (!_loaders.ContainsKey(bundleName))
					foreach (string dependency in acquired) DisposeImmediate(dependency);
			}
		}

		public int GetAssetBundleReferenceCount(string bundleName)
		{
			return _referenceCounts.TryGetValue(bundleName, out int count) ? count : 0;
		}

		/// <summary>
		/// Drops one reference. The last one closes the bundle and drops its references to its dependencies.
		/// </summary>
		public void DisposeImmediate(string bundleName, bool unloadLoadedAssets = false)
		{
			Release(bundleName, unloadLoadedAssets, false);
		}

		/// <summary>
		/// Closes the bundle whatever its count, and drops its references to its dependencies.
		/// </summary>
		public void ForceDispose(string bundleName, bool unloadLoadedAssets = false)
		{
			Release(bundleName, unloadLoadedAssets, true);
		}

		protected override void OnDestroy()
		{
			foreach (string bundleName in new List<string>(_loaders.Keys))
			{
				ForceDispose(bundleName);
			}
			base.OnDestroy();
		}

		private void AddReference(string bundleName)
		{
			_referenceCounts.TryGetValue(bundleName, out int count);
			_referenceCounts[bundleName] = count + 1;
		}

		/// <returns>Whether that was the last reference.</returns>
		private bool DropReference(string bundleName)
		{
			if (!_referenceCounts.TryGetValue(bundleName, out int count) || count <= 1)
			{
				return true;
			}

			_referenceCounts[bundleName] = count - 1;
			return false;
		}

		private void Release(string bundleName, bool unloadLoadedAssets, bool force)
		{
			if (string.IsNullOrEmpty(bundleName))
			{
				return;
			}

			if (!force && !DropReference(bundleName))
			{
				return;
			}

			if (_loaders.TryGetValue(bundleName, out AssetBundleLoader loader))
			{
				loader.Unload(unloadLoadedAssets);
				_loaders.Remove(bundleName);
			}

			_referenceCounts.Remove(bundleName);
			if (_ownedDependencies.TryGetValue(bundleName, out List<string> acquired))
			{
				_ownedDependencies.Remove(bundleName);
				foreach (string dependency in acquired)
					Release(dependency, unloadLoadedAssets, false);
			}
		}

		private void CheckCircularReferenceAssetBundleDependencies(string bundleName, string[] parents = null)
		{
			string[] dependencies = AssetBundleManager.Instance.GetDependencies(bundleName);
			if (dependencies == null || dependencies.Length == 0)
			{
				return;
			}

			List<string> parentList = parents != null ? new List<string>(parents) : new List<string>();
			if (parentList.Contains(bundleName))
			{
				throw new InvalidOperationException("Circular AssetBundle dependency: " + bundleName);
			}

			parentList.Add(bundleName);
			foreach (string dependency in dependencies)
			{
				CheckCircularReferenceAssetBundleDependencies(dependency, parentList.ToArray());
			}
		}
	}
}
