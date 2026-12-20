using System;
using System.Collections.Generic;
using static RelativisticTrader.Core.CatalogueEntry;

namespace RelativisticTrader.Core
{
    /// <summary>Where people live.</summary>
    internal static class CatalogueHabitation
    {
        public static readonly IReadOnlyList<PartType> Types = new[]
        {
            Port("ring", "Living ring", PartGroups.Habitation, Skinned((s, o) => PartsStation.Ring(s, o["size"], o["joint"]), 'Y'), Metres("size", "Size", 15, 5000, 1, 360), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("drum", "O'Neill cylinder", PartGroups.Habitation, Skinned((s, o) => PartsStation.Drum(s, o["size"], o["length"], o["joint"]), 'Z'),
                 Metres("size", "Size", 8, 5000, 1, 180), Metres("length", "Length", 10, 8000, 1, 320), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
        };
    }
}
