using System;
using System.Collections.Generic;

namespace Sekai
{
	/// <summary>
	/// One moving stage the shop sells for the space behind the lane. <see cref="Id"/> is what
	/// <see cref="LiveSettingData.LiveBackgroundId"/> stores and what the shop item is named after, so it is
	/// never renamed or reused. How each one is drawn is in <c>Resources/live/background/LiveStage.shader</c>.
	/// </summary>
	public sealed class LiveStage
	{
		internal LiveStage(string id, int mode, int price)
		{
			Id = id;
			Mode = mode;
			Price = price;
		}

		public string Id { get; }

		/// <summary>The shader's <c>_StageMode</c>, 1 to 4.</summary>
		public int Mode { get; }

		/// <summary>Its price in coins.</summary>
		public int Price { get; }
	}

	/// <summary>The stages on sale, cheapest first. The default stage is not one of them: it is what no choice gives.</summary>
	public static class LiveStages
	{
		public const string DEEP_SPACE = "deep-space";
		public const string AURORA_PLAIN = "aurora-plain";
		public const string ORBIT_TUNNEL = "orbit-tunnel";
		public const string PRISM_CORRIDOR = "prism-corridor";

		/// <summary>The music time a moving stage is held at when motion is switched off, and in the shop's pictures.</summary>
		public const float STILL_TIME = 4f;

		private static readonly LiveStage[] _all =
		{
			new LiveStage(DEEP_SPACE, 1, 3000),
			new LiveStage(ORBIT_TUNNEL, 3, 3000),
			new LiveStage(PRISM_CORRIDOR, 4, 3000),
			new LiveStage(AURORA_PLAIN, 2, 10000)
		};

		public static IReadOnlyList<LiveStage> All => _all;

		public static string ItemId(string stageId) => "background-" + stageId;

		/// <summary>The stage with <paramref name="id"/>; null for the default stage and for an id no longer on sale.</summary>
		public static LiveStage Find(string id)
		{
			if (string.IsNullOrEmpty(id)) return null;
			foreach (LiveStage stage in _all)
			{
				if (string.Equals(stage.Id, id, StringComparison.Ordinal)) return stage;
			}

			return null;
		}
	}
}
