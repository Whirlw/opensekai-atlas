using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using CP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sekai
{
	public class InputManager : SingletonMonoBehaviour<InputManager>
	{
		public enum IntervalUseType
		{
			None = 0,
			Use = 1
		}

		public enum ControlState
		{
			NoControl = 0,
			Press = 1,
			ClickCheck = 2
		}

		[CompilerGenerated]
		private sealed class _003CFlareRegularIntervalOnHoldPress_003Ed__30 : IEnumerator<object>, IEnumerator, IDisposable
		{
			private int _state;

			private object _current;

			public InputManager _003C_003E4__this;

			object IEnumerator<object>.Current
			{
				[DebuggerHidden]
				get
				{
					throw null;
				}
			}

			object IEnumerator.Current
			{
				[DebuggerHidden]
				get
				{
					throw null;
				}
			}

			[DebuggerHidden]
			public _003CFlareRegularIntervalOnHoldPress_003Ed__30(int _003C_003E1__state)
			{
				throw null;
			}

			[DebuggerHidden]
			void IDisposable.Dispose()
			{
				throw null;
			}

			private bool MoveNext()
			{
				throw null;
			}

			bool IEnumerator.MoveNext()
			{
				return this.MoveNext();
			}

			[DebuggerHidden]
			void IEnumerator.Reset()
			{
				throw null;
			}
		}

		[CompilerGenerated]
		private sealed class _003CUpdateLongPressCheck_003Ed__29 : IEnumerator<object>, IEnumerator, IDisposable
		{
			private int _state;

			private object _current;

			public InputManager _003C_003E4__this;

			object IEnumerator<object>.Current
			{
				[DebuggerHidden]
				get
				{
					throw null;
				}
			}

			object IEnumerator.Current
			{
				[DebuggerHidden]
				get
				{
					throw null;
				}
			}

			[DebuggerHidden]
			public _003CUpdateLongPressCheck_003Ed__29(int _003C_003E1__state)
			{
				throw null;
			}

			[DebuggerHidden]
			void IDisposable.Dispose()
			{
				throw null;
			}

			private bool MoveNext()
			{
				throw null;
			}

			bool IEnumerator.MoveNext()
			{
				return this.MoveNext();
			}

			[DebuggerHidden]
			void IEnumerator.Reset()
			{
				throw null;
			}
		}

		private const float LONG_PRESS_SEC = 0.4f;

		private Action _onLongPress;

		private Action _onHoldPress;

		private bool _enableHoldPress;

		public bool ControledSelectable
		{
			get
			{
				throw null;
			}
		}

		public Dictionary<UnityEngine.Object, int> ControlPointerIdDict
		{
			[CompilerGenerated]
			get
			{
				throw null;
			}
			[CompilerGenerated]
			set
			{
				throw null;
			}
		}

		private void Awake()
		{
			throw null;
		}

		public bool CheckAndResetIntervalTime(IntervalUseType intervalType)
		{
			throw null;
		}

		public void StartLongPressCheck(Action _onLongPress, Action _onHoldPress, bool _enableHoldPress)
		{
			throw null;
		}

		[IteratorStateMachine(typeof(_003CUpdateLongPressCheck_003Ed__29))]
		private IEnumerator UpdateLongPressCheck()
		{
			throw null;
		}

		[IteratorStateMachine(typeof(_003CFlareRegularIntervalOnHoldPress_003Ed__30))]
		private IEnumerator FlareRegularIntervalOnHoldPress()
		{
			throw null;
		}

		public InputManager()
		{
		}
	}
}
