using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Sekai
{
	/// <summary>
	/// 游玩期间关闭自动旋转: while a live plays, holds the screen on the landscape side it is on, so tilting the
	/// phone does not flip the lane mid-song. Outside a live the screen follows the player settings' auto-rotation
	/// between the two landscape sides.
	/// </summary>
	public static class LiveOrientationLock
	{
		private static bool _locked;
#if UNITY_ANDROID && !UNITY_EDITOR
		private const int ANDROID_ORIENTATION_LOCKED = 14;
		private static int _previousRequestedOrientation;
#elif UNITY_IOS && !UNITY_EDITOR
		private static ScreenOrientation _previousOrientation;

		[DllImport("__Internal")]
		private static extern int _OpenSekai_CurrentLandscapeSide();
#endif

		public static void Lock(bool enabled)
		{
			if (!enabled)
			{
				Release();
				return;
			}
			if (_locked) return;

#if UNITY_ANDROID && !UNITY_EDITOR
			var activity = UnityEngine.Android.AndroidApplication.currentActivity;
			if (activity == null) return;
			_previousRequestedOrientation = activity.Call<int>("getRequestedOrientation");
			activity.Call("setRequestedOrientation", ANDROID_ORIENTATION_LOCKED);
			_locked = true;
#elif UNITY_IOS && !UNITY_EDITOR
			_previousOrientation = Screen.orientation;
			ScreenOrientation orientation = _OpenSekai_CurrentLandscapeSide() switch
			{
				1 => ScreenOrientation.LandscapeLeft,
				2 => ScreenOrientation.LandscapeRight,
				_ => ScreenOrientation.AutoRotation,
			};
			if (orientation == ScreenOrientation.AutoRotation) return;
			Screen.orientation = orientation;
			_locked = true;
#endif
		}

		public static void Release()
		{
			if (!_locked)
			{
				return;
			}

			_locked = false;
#if UNITY_ANDROID && !UNITY_EDITOR
			UnityEngine.Android.AndroidApplication.currentActivity?.Call("setRequestedOrientation", _previousRequestedOrientation);
#elif UNITY_IOS && !UNITY_EDITOR
			Screen.orientation = _previousOrientation;
#endif
		}
	}
}
