using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using CP;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Sekai.Core.Live;

namespace Sekai
{
	public class AssetManager : SingletonMonoBehaviour<AssetManager>
	{
		private Dictionary<string, AssetLoader> _loadAssets;
		private Dictionary<string, int> _referenceCountTable;
		private readonly Dictionary<string, List<string>> _ownedDependencies = new Dictionary<string, List<string>>();
		private HashSet<string> _protectedAssetBundleNames;

		public bool IsDownloading => false;

		public bool IsActive => true;

		public AssetLoader this[string assetName] => LoadAssets(assetName);

		public AssetLoader LoadAssets(string assetName)
		{
			EnsureInitialized();
			_loadAssets.TryGetValue(assetName, out AssetLoader loader);
			return loader;
		}

		protected override void OnInitialize()
		{
			EnsureInitialized();
		}

		public AssetBundleLoader LoadAssetBundleAsync(string bundleName, Action<AssetBundleLoader> onFinish, uint readBufferSize = 65536u)
		{
			AssetBundleLoader loader = LoadAssetBundle(bundleName, true);
			onFinish?.Invoke(loader);
			return loader;
		}

		public AssetBundleLoader LoadAssetBundle(string bundleName, bool loadDependencies = true)
		{
			EnsureInitialized();
			if (string.IsNullOrEmpty(bundleName))
			{
				return null;
			}

			if (_loadAssets.TryGetValue(bundleName, out AssetLoader cachedLoader))
			{
				SafeIncrementReferenceCountOf(bundleName);
				return cachedLoader as AssetBundleLoader;
			}

			var acquired = new List<string>();
			var loader = new AssetBundleLoader();
			try
			{
				if (loadDependencies && AssetBundleManager.Instance.ExistsDependencies(bundleName))
				{
					CheckCircularReferenceAssetBundleDependencies(bundleName);
					foreach (string dependency in AssetBundleManager.Instance.GetDependencies(bundleName))
					{
						if (LoadAssetBundle(dependency)?.AssetBundleLoadState != AssetLoader.LoadState.Done)
							return null;
						acquired.Add(dependency);
					}
				}
				loader.LoadAssetBundle(bundleName);
				if (loader.AssetBundleLoadState == AssetLoader.LoadState.Done)
				{
					_loadAssets.Add(bundleName, loader);
					SafeIncrementReferenceCountOf(bundleName);
					_ownedDependencies.Add(bundleName, acquired);
				}
				return loader;
			}
			finally
			{
				if (!_loadAssets.ContainsKey(bundleName))
					foreach (string dependency in acquired) DisposeImmediate(dependency);
			}
		}

		public T LoadAssetBundle<T>(string bundleName, string fileName) where T : UnityEngine.Object
		{
			AssetBundleLoader loader = LoadAssetBundle(bundleName, true);
			return loader != null ? loader.LoadResource<T>(fileName) : null;
		}

		[Obsolete]
		public IEnumerator LoadAssetBundleAsync<T>(string bundleName, string fileName, Action<T> onFinish) where T : UnityEngine.Object
		{
			onFinish?.Invoke(LoadAssetBundle<T>(bundleName, fileName));
			yield break;
		}

		public bool Exists(string assetName)
		{
			EnsureInitialized();
			return _loadAssets.ContainsKey(assetName);
		}

		public int GetAssetBundleReferenceCount(string assetBundle)
		{
			EnsureInitialized();
			return _referenceCountTable.TryGetValue(assetBundle, out int count) ? count : 0;
		}

		public void Dispose(string assetName, bool unloadLoadedAssets = true)
		{
			DisposeCore(assetName, unloadLoadedAssets, false, false);
		}

		public void Dispose(AssetLoader al, bool unloadLoadedAssets = true)
		{
			if (al != null)
			{
				Dispose(al.AssetName, unloadLoadedAssets);
			}
		}

		public bool IsProtectedAssetBundle(string assetName)
		{
			EnsureInitialized();
			return !string.IsNullOrEmpty(assetName) && _protectedAssetBundleNames.Contains(assetName);
		}

		public void DisposeImmediate(string assetName, bool unloadLoadedAssets = false)
		{
			DisposeCore(assetName, unloadLoadedAssets, true, false);
		}

		public void ForceDispose(string assetName, bool unloadLoadedAssets = false)
		{
			DisposeCore(assetName, unloadLoadedAssets, true, true);
		}

		public void ForceDisposeAll(string[] ignoreAsserBundleNames = null)
		{
			EnsureInitialized();
			HashSet<string> ignore = ignoreAsserBundleNames != null ? new HashSet<string>(ignoreAsserBundleNames) : new HashSet<string>();
			List<string> keys = new List<string>(_loadAssets.Keys);
			foreach (string key in keys)
			{
				if (!ignore.Contains(key))
				{
					DisposeCore(key, false, true, true);
				}
			}
		}

		public void OnDestroyUnload(string assetName)
		{
			ForceDispose(assetName, false);
		}

		public new void OnDestroy()
		{
			ForceDisposeAll();
		}

		public void OnApplicationQuit()
		{
			ForceDisposeAll();
		}

		private void SafeIncrementReferenceCountOf(string assetName)
		{
			EnsureInitialized();
			_referenceCountTable.TryGetValue(assetName, out int count);
			_referenceCountTable[assetName] = count + 1;
		}

		private bool SafeDecrementReferenceCountOf(string assetName)
		{
			EnsureInitialized();
			if (!_referenceCountTable.TryGetValue(assetName, out int count))
			{
				return true;
			}

			count--;
			if (count <= 0)
			{
				_referenceCountTable.Remove(assetName);
				return true;
			}

			_referenceCountTable[assetName] = count;
			return false;
		}

		private void SafeClearReferenceCountOf(string assetName)
		{
			EnsureInitialized();
			_referenceCountTable.Remove(assetName);
		}

		private void DisposeCore(string assetName, bool unloadLoadedAssets, bool immediate, bool force)
		{
			EnsureInitialized();
			if (string.IsNullOrEmpty(assetName))
			{
				return;
			}

			if (!force && IsProtectedAssetBundle(assetName))
			{
				return;
			}

			bool shouldUnload = force || SafeDecrementReferenceCountOf(assetName);
			if (!shouldUnload)
			{
				return;
			}

			if (_loadAssets.TryGetValue(assetName, out AssetLoader loader))
			{
				if (immediate)
				{
					loader.UnloadImmediate(unloadLoadedAssets);
				}
				else
				{
					loader.Unload(unloadLoadedAssets);
				}
				_loadAssets.Remove(assetName);
			}

			SafeClearReferenceCountOf(assetName);
			if (_ownedDependencies.TryGetValue(assetName, out var acquired))
			{
				_ownedDependencies.Remove(assetName);
				foreach (string dependency in acquired)
					DisposeCore(dependency, unloadLoadedAssets, immediate, false);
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

		private void EnsureInitialized()
		{
			if (_loadAssets != null)
			{
				return;
			}

			_loadAssets = new Dictionary<string, AssetLoader>();
			_referenceCountTable = new Dictionary<string, int>();
			_protectedAssetBundleNames = new HashSet<string>();
		}

		public AssetManager()
		{
		}
	}
}
