using System.Collections.Generic;

namespace OpenSekai.NextSekai
{
    /// <summary>
    /// A resource-pack note slot (<c>MaterialNoteSlots</c>) and the region of the dynamic-stage atlas it replaces.
    /// </summary>
    public readonly struct NextSekaiSkinSlot
    {
        /// <summary>The slot's key, e.g. <c>notes.notes_2</c> or <c>notes.line.long</c>.</summary>
        public readonly string Key;

        /// <summary>The atlas region, an index for <see cref="NextSekaiSkinLayout.RegionAt"/>.</summary>
        public readonly int Region;

        /// <summary>
        /// Whether the region is a note cell. A note sprite leaves out the cell's first and last rows, which stay
        /// clear, so its art goes to the rows between (<see cref="NextSekaiSkinSlots.CELL_INSET"/>).
        /// </summary>
        public readonly bool Cell;

        public NextSekaiSkinSlot(string key, int region, bool cell)
        {
            Key = key;
            Region = region;
            Cell = cell;
        }
    }

    /// <summary>
    /// Which resource-pack note slots the dynamic stage draws: the note cells, the slide and trace nodes, the upward
    /// flick arrows and the hold and simultaneous lines. A pack's art for one of them is drawn over its region of the
    /// atlas at the start of a run. The rest have no region of their own: downward arrows are the upward ones turned
    /// over, the damage trace node has no slot, and guide lines are tinted white shapes.
    /// </summary>
    public static class NextSekaiSkinSlots
    {
        /// <summary>The clear rows at the top and the bottom of a note cell that a note sprite leaves out.</summary>
        public const int CELL_INSET = 1;

        private static readonly NextSekaiSkinSlot[] _all = Build();

        public static IReadOnlyList<NextSekaiSkinSlot> All => _all;

        private static NextSekaiSkinSlot[] Build()
        {
            var slots = new List<NextSekaiSkinSlot>();
            for (int row = 0; row < 7; row++)
            {
                slots.Add(new NextSekaiSkinSlot("notes.notes_" + row, (int)SkinPiece.CriticalNote + row, true));
            }

            slots.Add(new NextSekaiSkinSlot("notes.notes_damage", (int)SkinPiece.DamageNote, true));
            Add(slots, "notes.notes_long_among", SkinPiece.Node);
            Add(slots, "notes.notes_long_among_crtcl", SkinPiece.CriticalNode);
            Add(slots, "notes.notes_friction_among_long", SkinPiece.TraceNode);
            Add(slots, "notes.notes_friction_among_flick", SkinPiece.FlickTraceNode);
            Add(slots, "notes.notes_friction_among_crtcl", SkinPiece.CriticalTraceNode);
            Add(slots, "notes.line.long", SkinPiece.HoldLine);
            Add(slots, "notes.line.simultaneous", SkinPiece.SimultaneousLine);
            foreach (bool critical in new[] { false, true })
            {
                foreach (bool diagonal in new[] { false, true })
                {
                    for (int size = 1; size <= NextSekaiSkinLayout.ARROW_SIZES; size++)
                    {
                        string key = "notes.notes_flick_arrow_" + (critical ? "crtcl_" : "") + "0" + size + (diagonal ? "_diagonal" : "");
                        slots.Add(new NextSekaiSkinSlot(key, NextSekaiSkinLayout.ArrowIndex(size, diagonal, critical), false));
                    }
                }
            }

            return slots.ToArray();
        }

        private static void Add(List<NextSekaiSkinSlot> slots, string key, SkinPiece piece) =>
            slots.Add(new NextSekaiSkinSlot(key, (int)piece, false));
    }
}
