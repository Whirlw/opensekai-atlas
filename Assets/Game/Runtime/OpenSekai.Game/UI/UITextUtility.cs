using Sekai.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Sekai
{
	public class UITextUtility
	{
		public static string ChangeNonBreakingSpace(string str)
		{
			return string.IsNullOrEmpty(str) ? str : str.Replace(" ", "\u00A0");
		}

		public UITextUtility()
		{
		}
	}
}
