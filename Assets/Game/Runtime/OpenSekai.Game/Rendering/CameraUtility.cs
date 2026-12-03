using UnityEngine;

namespace Sekai.Core
{
	public class CameraUtility
	{
		private const string FRONT_CAMERA_TAG = "FrontCamera";

		private static readonly string _pvPath;

		private static readonly string _renderCanvasPath;

		private static readonly string _mainCameraVLPath;

		private static readonly string _mainCameraMVPath;

		private static readonly string _subCameraPath;

		public static Camera GetFrontCamera()
		{
			GameObject frontCamera = GameObject.FindGameObjectWithTag(FRONT_CAMERA_TAG);
			return frontCamera != null ? frontCamera.GetComponent<Camera>() : null;
		}

		public CameraUtility()
		{
		}

		static CameraUtility()
		{
			_pvPath = "live/camera/pv";
			_renderCanvasPath = "live/camera/RenderCanvas";
			_mainCameraVLPath = "live/camera/MainCameraVL";
			_mainCameraMVPath = "live/camera/MainCameraMV";
			_subCameraPath = "live/camera/SubCamera";
		}
	}
}
