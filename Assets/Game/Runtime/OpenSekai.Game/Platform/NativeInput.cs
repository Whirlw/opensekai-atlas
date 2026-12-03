using UnityEngine;
using UnityEngine.InputSystem;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Sekai
{
	public static partial class NativeInput
	{
		private static readonly UnityEngine.Touch[] _noTouches = System.Array.Empty<UnityEngine.Touch>();
		private static UnityEngine.Touch[] _touches = _noTouches;

		public static bool BackPressedThisFrame => Keyboard.current?.escapeKey.wasPressedThisFrame ?? false;
		public static Vector3 PointerPosition => Mouse.current?.position.ReadValue() ?? Vector2.zero;
		public static bool PointerPressedThisFrame => Mouse.current?.leftButton.wasPressedThisFrame ?? false;
		public static bool PointerReleasedThisFrame => Mouse.current?.leftButton.wasReleasedThisFrame ?? false;
		public static bool PointerPressed => Mouse.current?.leftButton.isPressed ?? false;
		public static int TouchCount => ActiveTouches.Count;

		public static UnityEngine.Touch[] Touches
		{
			get
			{
				var activeTouches = ActiveTouches;
				// EnhancedTouch already provides a snapshot for the current input update.
				if (_touches.Length != activeTouches.Count) _touches = activeTouches.Count == 0 ? _noTouches : new UnityEngine.Touch[activeTouches.Count];
				for (int i = 0; i < activeTouches.Count; i++)
				{
					_touches[i] = ToLegacyTouch(activeTouches[i]);
				}
				return _touches;
			}
		}

		public static UnityEngine.Touch GetTouch(int index) => ToLegacyTouch(ActiveTouches[index]);

		private static UnityEngine.Touch ToLegacyTouch(EnhancedTouch touch)
		{
			Vector2 position = touch.screenPosition;
			return new UnityEngine.Touch
			{
				fingerId = touch.touchId,
				position = position,
				rawPosition = position,
				deltaPosition = touch.delta,
				phase = touch.phase switch
				{
					UnityEngine.InputSystem.TouchPhase.Began => UnityEngine.TouchPhase.Began,
					UnityEngine.InputSystem.TouchPhase.Moved => UnityEngine.TouchPhase.Moved,
					UnityEngine.InputSystem.TouchPhase.Stationary => UnityEngine.TouchPhase.Stationary,
					UnityEngine.InputSystem.TouchPhase.Ended => UnityEngine.TouchPhase.Ended,
					_ => UnityEngine.TouchPhase.Canceled
				}
			};
		}

		public static void ResetPointerButtons()
		{
			if (Mouse.current != null) UnityEngine.InputSystem.InputSystem.ResetDevice(Mouse.current, false);
			if (Keyboard.current != null) UnityEngine.InputSystem.InputSystem.ResetDevice(Keyboard.current, false);
		}

		public static void ConfigureEventSystem(UnityEngine.EventSystems.EventSystem eventSystem)
		{
			if (eventSystem == null) return;
			foreach (var legacy in eventSystem.GetComponents<UnityEngine.EventSystems.StandaloneInputModule>())
			{
				legacy.enabled = false;
				UnityEngine.Object.Destroy(legacy);
			}
			if (eventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() == null)
			{
				var module = eventSystem.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
				module.AssignDefaultActions();
			}
		}
	}
}
