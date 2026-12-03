using System;
using System.Collections;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace CP
{
	public static class SystemUtility
	{
		public static void SafeCallback(Action action)
		{
			action?.Invoke();
		}

		public static void SafeCallback<T>(Action<T> action, T param1)
		{
			action?.Invoke(param1);
		}

		public static void SafeCallback<T, T2>(Action<T, T2> action, T param1, T2 param2)
		{
			action?.Invoke(param1, param2);
		}

		public static void SafeCallback<T, T2, T3>(Action<T, T2, T3> action, T param1, T2 param2, T3 param3)
		{
			action?.Invoke(param1, param2, param3);
		}

		public static void SafeCallback<T, T2, T3, T4>(Action<T, T2, T3, T4> action, T param1, T2 param2, T3 param3, T4 param4)
		{
			action?.Invoke(param1, param2, param3, param4);
		}

		public static T2 SafeCallback<T, T2>(Func<T, T2> action, T param1)
		{
			return action != null ? action(param1) : default;
		}

		public static void StopCoroutine(MonoBehaviour executor, IEnumerator coroutine)
		{
			if (executor != null && coroutine != null)
			{
				executor.StopCoroutine(coroutine);
			}
		}

		public static IEnumerator WaitForSeconds(float duration)
		{
			yield return new UnityEngine.WaitForSeconds(duration);
		}

		public static IEnumerator DelayCall(MonoBehaviour executer, Action callback, float delay)
		{
			var coroutine = DelayCallCore(callback, delay);
			if (executer != null)
			{
				executer.StartCoroutine(coroutine);
			}

			return coroutine;
		}

		private static IEnumerator DelayCallCore(Action callback, float delay)
		{
			if (delay > 0f)
			{
				yield return new UnityEngine.WaitForSeconds(delay);
			}

			callback?.Invoke();
		}

		public static string ToDebugString<T>(this T target, BindingFlags bindingFlags = BindingFlags.Instance | BindingFlags.Public)
		{
			if (target == null)
			{
				return "null";
			}

			var builder = new StringBuilder();
			var type = target.GetType();
			builder.Append(type.Name).Append(" { ");
			foreach (var field in type.GetFields(bindingFlags))
			{
				builder.Append(field.Name).Append('=').Append(field.GetValue(target)).Append(", ");
			}

			builder.Append('}');
			return builder.ToString();
		}
	}
}
