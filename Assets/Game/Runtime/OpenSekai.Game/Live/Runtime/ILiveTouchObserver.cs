using UnityEngine;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Sekai.Core.Live
{
	/// <summary>
	/// Sees every touch sample the judging side receives, exactly as judging sees it: the position after
	/// the live camera turned it into world space, and the lane that position resolved to. A diagnostic
	/// listener only; it must not feed anything back into judging.
	/// </summary>
	internal interface ILiveTouchObserver
	{
		/// <param name="lane">The fractional judgment lane, or <see cref="OpenSekai.Shared.Live.TouchLane.OUTSIDE"/>.</param>
		/// <param name="aboveLine">The sample lies above the accepted height, which is why its lane is outside.</param>
		void Observe(int touchId, Vector3 worldPosition, InputTouchPhase phase, float lane, bool aboveLine);
	}
}
