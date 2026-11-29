using System;
using System.Collections.Generic;

namespace Sekai
{
	/// <summary>
	/// One interface theme the shop sells. <see cref="Id"/> is what <see cref="LiveSettingData.UiThemeId"/>
	/// stores and what the shop item is named after, so it is never renamed or reused. What a theme
	/// looks like (its colors and its shapes) is the app's business; this is only the price list.
	/// </summary>
	public sealed class UiThemeListing
	{
		internal UiThemeListing(string id, int price, bool reshapes)
		{
			Id = id;
			Price = price;
			Reshapes = reshapes;
		}

		public string Id { get; }

		/// <summary>Its price in coins.</summary>
		public int Price { get; }

		/// <summary>True for a theme that also changes the shapes of the interface, not only its colors.</summary>
		public bool Reshapes { get; }
	}

	/// <summary>The themes on sale, cheapest first. The default look is not one of them: it is what no choice gives.</summary>
	public static class UiThemes
	{
		public const string SAKURA = "sakura";
		public const string MINT = "mint";
		public const string AMBER = "amber";
		public const string ABYSS = "abyss";
		public const string DUSK = "dusk";
		public const string CRIMSON = "crimson";
		public const string GRAPHITE = "graphite";
		public const string MIDNIGHT = "midnight";
		public const string FACET = "facet";
		public const string BLOCK = "block";
		public const string TICKET = "ticket";
		public const string LEAF = "leaf";

		public const int RECOLOR_PRICE = 3000;
		public const int RESHAPE_PRICE = 10000;

		private static readonly UiThemeListing[] _all =
		{
			new UiThemeListing(SAKURA, RECOLOR_PRICE, false),
			new UiThemeListing(MINT, RECOLOR_PRICE, false),
			new UiThemeListing(AMBER, RECOLOR_PRICE, false),
			new UiThemeListing(ABYSS, RECOLOR_PRICE, false),
			new UiThemeListing(DUSK, RECOLOR_PRICE, false),
			new UiThemeListing(CRIMSON, RECOLOR_PRICE, false),
			new UiThemeListing(GRAPHITE, RECOLOR_PRICE, false),
			new UiThemeListing(MIDNIGHT, RECOLOR_PRICE, false),
			new UiThemeListing(FACET, RESHAPE_PRICE, true),
			new UiThemeListing(BLOCK, RESHAPE_PRICE, true),
			new UiThemeListing(TICKET, RESHAPE_PRICE, true),
			new UiThemeListing(LEAF, RESHAPE_PRICE, true)
		};

		public static IReadOnlyList<UiThemeListing> All => _all;

		public static string ItemId(string themeId) => "theme-" + themeId;

		/// <summary>The theme with <paramref name="id"/>; null for the default look and for an id no longer on sale.</summary>
		public static UiThemeListing Find(string id)
		{
			if (string.IsNullOrEmpty(id)) return null;
			foreach (UiThemeListing theme in _all)
			{
				if (string.Equals(theme.Id, id, StringComparison.Ordinal)) return theme;
			}

			return null;
		}
	}
}
