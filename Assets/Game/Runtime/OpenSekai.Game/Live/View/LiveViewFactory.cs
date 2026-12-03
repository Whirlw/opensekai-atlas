using OpenSekai.Shared.Diagnostics;
using Sekai.Core.Live;
using System.Threading;
using UnityEngine;
using Sekai;

namespace Sekai.Live
{
	public static class LiveViewFactory
	{
		private static readonly string[] _paths = { "Live/View/FrontUIView", "Live/View/Background2DView" };

		public static LiveViewBase[] Create(LiveBootDataBase bootData, Transform root)
		{
			var views = new LiveViewBase[_paths.Length];
			for (int i = 0; i < views.Length; i++)
			{
				string path = _paths[i];
				GameObject prefab;
				using (FrameSpans.Measure("views.load", path)) prefab = Resources.Load<GameObject>(path);
				GameObject instance;
				using (FrameSpans.Measure("views.instantiate", path)) instance = prefab == null ? null : Object.Instantiate(prefab, root, false);
				views[i] = GetView(path, instance, root);
			}
			return views;
		}

		internal static async Awaitable<LiveViewBase[]> CreateDemoViewsAsync(Transform staging, CancellationToken token)
		{
			var views = new LiveViewBase[_paths.Length];
			for (int i = 0; i < views.Length; i++)
			{
				string path = _paths[i];
				var request = Resources.LoadAsync<GameObject>(path);
				await request;
				token.ThrowIfCancellationRequested();
				GameObject instance = null;
				if (request.asset is GameObject prefab)
				{
					// Let Unity finish integrating its objects before the hidden hierarchy is destroyed.
					var operation = Object.InstantiateAsync(prefab, new InstantiateParameters { parent = staging, worldSpace = false });
					await operation;
					token.ThrowIfCancellationRequested();
					instance = operation.Result[0];
				}
				views[i] = GetView(path, instance, staging);
			}
			return views;
		}

		/// <summary>
		/// The lane of the live's front view, read from the prefab without placing it, for a page that draws the
		/// lane itself; null when the prefab cannot be loaded.
		/// </summary>
		public static async Awaitable<LaneView> LoadLaneAsync(CancellationToken token)
		{
			var request = Resources.LoadAsync<GameObject>(_paths[0]);
			await request;
			token.ThrowIfCancellationRequested();
			return request.asset is GameObject prefab ? prefab.GetComponentInChildren<LaneView>(true) : null;
		}

		private static LiveViewBase GetView(string path, GameObject instance, Transform root)
		{
			if (instance == null)
			{
				Debug.LogWarning($"Live view prefab was not found. path: {path}");
				return CreateFallbackView(path, root);
			}

			LiveViewBase view = instance.GetComponent<LiveViewBase>();
			if (view != null)
			{
				return view;
			}

			// Keep the view chain alive when a prefab has no LiveViewBase component.
			// The fallback component is added below.
			Debug.LogWarning($"Live view prefab has no LiveViewBase component. path: {path}");
			return instance.AddComponent<LiveViewBase>();
		}

		private static LiveViewBase CreateFallbackView(string path, Transform root)
		{
			GameObject liveViewObject = new GameObject(path.Substring(path.LastIndexOf('/') + 1));
			liveViewObject.transform.SetParent(root, false);
			return liveViewObject.AddComponent<LiveViewBase>();
		}
	}
}
