using UnityEngine;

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

		public static void Lock(bool enabled)
		{
			if (!enabled || _locked)
			{
				return;
			}

			// The getter reports the side the screen is on now, even while auto-rotation is requested.
			Screen.orientation = Screen.orientation == ScreenOrientation.LandscapeRight
				? ScreenOrientation.LandscapeRight
				: ScreenOrientation.LandscapeLeft;
			_locked = true;
		}

		public static void Release()
		{
			if (!_locked)
			{
				return;
			}

			_locked = false;
			Screen.orientation = ScreenOrientation.AutoRotation;
		}
	}
}
