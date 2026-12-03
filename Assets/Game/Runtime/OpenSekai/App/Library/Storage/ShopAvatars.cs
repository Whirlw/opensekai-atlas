using System;
using System.Collections.Generic;

namespace OpenSekai.App.Library
{
    /// <summary>
    /// The avatars sold in the 商店, at their prices: six of the built-in ones at 1000 coins, and the
    /// ones drawn for the shop at 3000 and 10000. Each is one shop item, <see cref="ItemId"/>; a
    /// purchase of that item is what owning the avatar means (<see cref="PlayerProfileStore.OwnsAvatar"/>).
    /// An item's id is never renamed or reused, since purchases record it. The other built-in avatars
    /// are free, or given by achievements.
    /// </summary>
    internal static class ShopAvatars
    {
        private const string ITEM_PREFIX = "avatar-";

        internal readonly struct Listing
        {
            internal Listing(string avatarId, int price)
            {
                AvatarId = avatarId;
                Price = price;
            }

            internal string AvatarId { get; }
            internal int Price { get; }
            internal string ItemId => ShopAvatars.ItemId(AvatarId);
        }

        private static readonly Listing[] _all =
        {
            new Listing("note", 1000),
            new Listing("flick", 1000),
            new Listing("hexagon", 1000),
            new Listing("diamond", 1000),
            new Listing("halo", 1000),
            new Listing("orbit", 1000),
            new Listing("headphones", 3000),
            new Listing("microphone", 3000),
            new Listing("metronome", 3000),
            new Listing("cassette", 3000),
            new Listing("penlights", 3000),
            new Listing("snare_drum", 3000),
            new Listing("star_crown", 10000),
            new Listing("crystal_note", 10000),
            new Listing("galaxy_record", 10000),
            new Listing("corona", 10000),
            new Listing("star_whale", 10000),
            new Listing("phoenix_feather", 10000)
        };

        /// <summary>In shelf order: cheapest first.</summary>
        internal static IReadOnlyList<Listing> All => _all;

        /// <summary>The shop item that sells <paramref name="avatarId"/>.</summary>
        internal static string ItemId(string avatarId) => ITEM_PREFIX + avatarId;

        /// <summary>True when <paramref name="avatarId"/> has to be bought before it can be worn.</summary>
        internal static bool Sells(string avatarId) => PriceOf(avatarId) > 0;

        /// <summary>What <paramref name="avatarId"/> costs; 0 for one the shop does not sell.</summary>
        internal static int PriceOf(string avatarId)
        {
            foreach (Listing listing in _all)
            {
                if (string.Equals(listing.AvatarId, avatarId, StringComparison.Ordinal)) return listing.Price;
            }

            return 0;
        }
    }
}
