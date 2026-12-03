using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Sekai
{
	/// <summary>
	/// One open AssetBundle and the assets already read from it. <see cref="AssetManager"/> creates these and counts
	/// their references.
	/// </summary>
	public class AssetBundleLoader
	{
		private readonly Dictionary<string, UnityEngine.Object> _resourceCacheMap = new Dictionary<string, UnityEngine.Object>();
		private AssetBundle _bundle;

		public AssetBundleLoader(AssetBundle bundle)
		{
			_bundle = bundle;
		}

		public T LoadResource<T>(string name) where T : UnityEngine.Object
		{
			if (_bundle == null)
			{
				return null;
			}

			UnityEngine.Object cached = GetResourceCache(name);
			if (cached != null)
			{
				return cached as T;
			}

			string fullName = GetFullAssetName(name);
			T asset = _bundle.LoadAsset<T>(fullName);
			if (asset == null && !string.Equals(fullName, name, StringComparison.Ordinal))
			{
				asset = _bundle.LoadAsset<T>(name);
			}

			AddResourceCache(name, asset);
			return asset;
		}

		/// <summary>
		/// Reads the named assets on Unity's loading thread, all at once, and keeps them in this loader's cache, so a
		/// later <see cref="LoadResource{T}"/> of a name returns at once instead of reading the asset in its frame.
		/// A name that does not read is left to <see cref="LoadResource{T}"/>.
		/// </summary>
		internal async Awaitable PreloadResourcesAsync<T>(IReadOnlyList<string> names, CancellationToken token) where T : UnityEngine.Object
		{
			if (_bundle == null) return;
			var requests = new List<(string name, AssetBundleRequest request)>();
			foreach (string name in names)
			{
				if (string.IsNullOrEmpty(name) || GetResourceCache(name) != null) continue;
				requests.Add((name, _bundle.LoadAssetAsync<T>(GetFullAssetName(name))));
			}

			foreach ((string name, AssetBundleRequest request) in requests)
			{
				await request;
				token.ThrowIfCancellationRequested();
				if (request.asset is T asset) AddResourceCache(name, asset);
			}
		}

		public void Unload(bool unloadLoadedAssets)
		{
			_resourceCacheMap.Clear();
			if (_bundle != null)
			{
				_bundle.Unload(unloadLoadedAssets);
				_bundle = null;
			}
		}

		/// <summary>
		/// Callers pass the short names the original bundles used ("FlickNote", "longNoteLine.png"); a bundle
		/// stores full lower-case asset paths.
		/// </summary>
		private string GetFullAssetName(string abbreviatedAssetName)
		{
			if (string.IsNullOrEmpty(abbreviatedAssetName) || _bundle.Contains(abbreviatedAssetName))
			{
				return abbreviatedAssetName;
			}

			string lowerName = abbreviatedAssetName.ToLowerInvariant();
			foreach (string assetName in _bundle.GetAllAssetNames())
			{
				string fileName = Path.GetFileNameWithoutExtension(assetName);
				if (string.Equals(assetName, lowerName, StringComparison.OrdinalIgnoreCase)
					|| string.Equals(fileName, abbreviatedAssetName, StringComparison.OrdinalIgnoreCase))
				{
					return assetName;
				}
			}

			return abbreviatedAssetName;
		}

		private UnityEngine.Object GetResourceCache(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}

			_resourceCacheMap.TryGetValue(name, out UnityEngine.Object cache);
			return cache;
		}

		private void AddResourceCache(string name, UnityEngine.Object cache)
		{
			if (!string.IsNullOrEmpty(name) && cache != null)
			{
				_resourceCacheMap[name] = cache;
			}
		}
	}
}
