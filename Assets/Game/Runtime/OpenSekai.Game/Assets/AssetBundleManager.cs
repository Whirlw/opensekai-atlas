using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using OpenSekai.Shared.Storage;
using CP;
using UnityEngine;
using UnityEngine.Networking;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Sekai
{
	/// <summary>
	/// Reads the packaged bundle catalog and opens bundle files. On Android the bundles sit inside the APK, so
	/// <see cref="PrepareStreamingAssetsAsync"/> first copies them to the temporary cache.
	/// </summary>
	public class AssetBundleManager
	{
		private const string ASSET_BUNDLE_INFO_FILE_NAME = "AssetBundleInfo.bytes";
		private const string CACHE_DIRECTORY_NAME = "data";

		private static readonly AssetBundleManager _instance = new AssetBundleManager();

		private AssetBundleInfo _clientAssetBundleInfo;
		private bool _initialized;
		private string _preparedCache;
		private AsyncLazy<bool> _preparation;

		private CancellationTokenSource _preparationLifetime;

		public UniTask<bool> PrepareStreamingAssetsAsync(CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();
			if (_initialized) return UniTask.FromResult(true);
			if (IsDirectFilePath(Application.streamingAssetsPath)) return UniTask.FromResult(Initialize());
			if (_preparation == null)
			{
				var lifetime = CancellationTokenSource.CreateLinkedTokenSource(Application.exitCancellationToken);
				_preparationLifetime = lifetime;
				_preparation = new AsyncLazy<bool>(() => PrepareUriCacheAsync(lifetime));
			}
			// Leaving one scene stops that waiter. Other scenes can still use the same download.
			return _preparation.Task.AttachExternalCancellation(cancellationToken);
		}

		private async UniTask<bool> PrepareUriCacheAsync(CancellationTokenSource lifetime)
		{
			try { return await PrepareUriCacheAsync(lifetime.Token); }
			finally
			{
				if (ReferenceEquals(_preparationLifetime, lifetime))
				{
					_preparation = null;
					_preparationLifetime = null;
				}
				lifetime.Dispose();
			}
		}

		private async UniTask<bool> PrepareUriCacheAsync(CancellationToken token)
		{
			string catalogUri = CombineStreamingAssetsPath(CACHE_DIRECTORY_NAME, ASSET_BUNDLE_INFO_FILE_NAME);
			byte[] catalog = await ReadUriAsync(catalogUri, token);
			var info = BinarySerializer.Deserialize<AssetBundleInfo>(catalog);
			if (info?.bundles == null || info.bundles.Count == 0) return false;
			string cache = Path.Combine(Application.temporaryCachePath, "OpenSekaiBundles");
			foreach (var element in info.bundles.Values)
			{
				token.ThrowIfCancellationRequested();
				string destination = CachedBundlePath(cache, element);
				if (File.Exists(destination) && new FileInfo(destination).Length == element.fileSize) continue;
				string uri = CombineStreamingAssetsPath(CACHE_DIRECTORY_NAME, element.cacheDirectoryName, element.cacheFileName);
				byte[] bytes = await ReadUriAsync(uri, token);
				if (bytes.LongLength != element.fileSize) throw new IOException("Incomplete AssetBundle: " + element.bundleName);
				AtomicFile.Write(destination, temp => File.WriteAllBytes(temp, bytes));
			}
			_preparedCache = cache;
			_clientAssetBundleInfo = info;
			return _initialized = true;
		}

		private static string CachedBundlePath(string cache, AssetBundleElement element) =>
			Path.Combine(cache, element.cacheFileName + "-" + element.hash);

		internal static async UniTask<byte[]> ReadUriAsync(string uri, CancellationToken token, int timeoutSeconds = 30)
		{
			token.ThrowIfCancellationRequested();
			using var request = UnityWebRequest.Get(uri);
			request.timeout = timeoutSeconds;
			using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
			using var timer = deadline.CancelAfterSlim(TimeSpan.FromSeconds(timeoutSeconds), DelayType.Realtime);
			try
			{
				// Await the underlying operation so protocol failures are reported with the requested URI.
				AsyncOperation operation = request.SendWebRequest();
				await operation.ToUniTask(cancellationToken: deadline.Token);
			}
			catch (OperationCanceledException)
			{
				request.Abort();
				token.ThrowIfCancellationRequested();
				throw new TimeoutException("Timed out reading packaged asset: " + uri);
			}
			token.ThrowIfCancellationRequested();
			if (request.result != UnityWebRequest.Result.Success)
				throw new IOException($"Could not read packaged asset {uri} ({request.responseCode}): {request.error}");
			return request.downloadHandler.data;
		}

		public static AssetBundleManager Instance => _instance;

		public bool Initialize()
		{
			if (!IsDirectFilePath(Application.streamingAssetsPath)) return _initialized;
			LoadClientAssetBundleInfo();
			_initialized = _clientAssetBundleInfo?.bundles != null && _clientAssetBundleInfo.bundles.Count > 0;
			return _initialized;
		}

		public bool HasBundle(string bundleName)
		{
			EnsureInitialized();
			return _clientAssetBundleInfo?.bundles != null && _clientAssetBundleInfo.bundles.ContainsKey(bundleName);
		}

		public AssetBundleElement GetAssetBundleElement(string bundleName)
		{
			EnsureInitialized();
			if (_clientAssetBundleInfo?.bundles == null || string.IsNullOrEmpty(bundleName))
			{
				return null;
			}

			_clientAssetBundleInfo.bundles.TryGetValue(bundleName, out AssetBundleElement element);
			return element;
		}

		private string GetBundlePath(AssetBundleElement element)
		{
			return _preparedCache == null
				? CombineStreamingAssetsPath(CACHE_DIRECTORY_NAME, element.cacheDirectoryName, element.cacheFileName)
				: CachedBundlePath(_preparedCache, element);
		}

		public AssetBundle LoadAssetBundle(string bundleName)
		{
			AssetBundleElement element = GetAssetBundleElement(bundleName);
			if (element == null)
			{
				LogUtility.LogError("AssetBundleInfo does not contain bundle: {0}", bundleName);
				return null;
			}

			string path = GetBundlePath(element);
			if (!ExistsPackagedAssetBundle(element, path))
			{
				LogUtility.LogError("AssetBundle file not found. bundle:{0} streamingPath:{1}", bundleName, path);
				return null;
			}

			try
			{
				AssetBundle bundle = AssetBundle.LoadFromFile(path);
				if (bundle == null)
				{
					LogUtility.LogError("Failed to load AssetBundle. bundle:{0} path:{1}", bundleName, path);
				}

				return bundle;
			}
			catch (Exception ex)
			{
				LogUtility.LogException(ex);
				return null;
			}
		}

		public string[] GetDependencies(string bundleName)
		{
			return GetAssetBundleElement(bundleName)?.dependencies;
		}

		private void EnsureInitialized()
		{
			if (!_initialized)
			{
				Initialize();
			}
		}

		private static bool ExistsPackagedAssetBundle(AssetBundleElement element, string streamingPath)
		{
			if (element == null || string.IsNullOrEmpty(streamingPath))
			{
				return false;
			}

			return !IsDirectFilePath(streamingPath) || File.Exists(streamingPath);
		}

		private static string CombineStreamingAssetsPath(params string[] parts)
		{
			string path = Application.streamingAssetsPath.TrimEnd('/', '\\');
			foreach (string part in parts)
			{
				if (!string.IsNullOrEmpty(part))
				{
					path += "/" + part.Trim('/', '\\');
				}
			}

			return path;
		}

		private static bool IsDirectFilePath(string path)
		{
			return !string.IsNullOrEmpty(path)
				&& path.IndexOf("://", StringComparison.Ordinal) < 0
				&& !path.StartsWith("jar:", StringComparison.OrdinalIgnoreCase);
		}

		private void LoadClientAssetBundleInfo()
		{
#if UNITY_EDITOR
			_clientAssetBundleInfo = CreateEditorAssetBundleInfo();
			if (_clientAssetBundleInfo?.bundles == null || _clientAssetBundleInfo.bundles.Count == 0)
			{
				Debug.LogWarning("No AssetBundle names are configured in the Editor AssetDatabase.");
				_clientAssetBundleInfo = new AssetBundleInfo();
			}
			return;
#else
			byte[] assetBundleInfoBytes = LoadClientAssetBundleInfoBytes();
			if (assetBundleInfoBytes == null || assetBundleInfoBytes.Length == 0)
			{
				LogUtility.LogError("AssetBundleInfo.bytes was not found.");
				_clientAssetBundleInfo = new AssetBundleInfo();
				return;
			}

			try
			{
				_clientAssetBundleInfo = BinarySerializer.Deserialize<AssetBundleInfo>(assetBundleInfoBytes);
				if (_clientAssetBundleInfo == null)
				{
					_clientAssetBundleInfo = new AssetBundleInfo();
				}
			}
			catch (Exception ex)
			{
				_clientAssetBundleInfo = new AssetBundleInfo();
				LogUtility.LogException(ex);
			}
#endif
		}

		private byte[] LoadClientAssetBundleInfoBytes()
		{
			string streamingPath = CombineStreamingAssetsPath(CACHE_DIRECTORY_NAME, ASSET_BUNDLE_INFO_FILE_NAME);
			if (IsDirectFilePath(streamingPath))
			{
				if (File.Exists(streamingPath))
				{
					return File.ReadAllBytes(streamingPath);
				}
			}

			return null;
		}

#if UNITY_EDITOR
		private static AssetBundleInfo CreateEditorAssetBundleInfo()
		{
			AssetBundleInfo info = new AssetBundleInfo
			{
				version = Application.version,
				bundles = new Dictionary<string, AssetBundleElement>()
			};

			string[] bundleNames = AssetDatabase.GetAllAssetBundleNames();
			if (bundleNames == null)
			{
				return info;
			}

			Array.Sort(bundleNames, StringComparer.Ordinal);
			for (int i = 0; i < bundleNames.Length; i++)
			{
				string bundleName = NormalizeBundleName(bundleNames[i]);
				if (string.IsNullOrEmpty(bundleName))
				{
					continue;
				}

				info.bundles[bundleName] = new AssetBundleElement
				{
					bundleName = bundleName,
					cacheFileName = bundleName,
					cacheDirectoryName = string.Empty,
					hash = string.Empty,
					crc = 0u,
					fileSize = 0L,
					dependencies = GetEditorAssetBundleDependencies(bundleName),
					paths = AssetDatabase.GetAssetPathsFromAssetBundle(bundleName),
					isBuiltin = false,
					isRelocate = true
				};
			}

			return info;
		}

		private static string[] GetEditorAssetBundleDependencies(string bundleName)
		{
			string[] dependencies = AssetDatabase.GetAssetBundleDependencies(bundleName, true);
			if (dependencies == null || dependencies.Length == 0)
			{
				return Array.Empty<string>();
			}

			for (int i = 0; i < dependencies.Length; i++)
			{
				dependencies[i] = NormalizeBundleName(dependencies[i]);
			}

			Array.Sort(dependencies, StringComparer.Ordinal);
			return dependencies;
		}

		private static string NormalizeBundleName(string bundleName)
		{
			return (bundleName ?? string.Empty).Replace('\\', '/').Trim('/');
		}
#endif
	}
}
