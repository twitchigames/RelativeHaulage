using System;
using System.Collections.Generic;
using static RelativisticTrader.Core.CatalogueEntry;

namespace RelativisticTrader.Core
{
    /// <summary>What a station does for a living.</summary>
    internal static class CatalogueIndustry
    {
        public static readonly IReadOnlyList<PartType> Types = new[]
        {
            Port("deck", "Landing deck", PartGroups.Industry, Skinned((s, o) => PartsStation.Deck(s, o["size"], o["reach"], o["joint"])),
                 Metres("size", "Pad size", 40, 300, 5, 100), Metres("reach", "Arm", 10, 200, 5, 30), Joint(24), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("rack", "Container rack", PartGroups.Industry, (o, l) => PartsStation.Rack(o["size"], (int)o["bays"], o["joint"], l),
                 Metres("size", "Size", 10, 300, 5, 110), new PartOption("bays", "Bays", 1, 8, 1, 4), Joint()),
            Port("tank", "Tank", PartGroups.Industry, Skinned((s, o) => PartsStation.Tank(s, o["size"], o["length"], o["joint"])),
                 Metres("size", "Size", 5, 400, 1, 110), Metres("length", "Length", 10, 800, 2, 220), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("fins", "Heat fins", PartGroups.Industry, (o, l) => PartsStation.Fins(o["size"], o["length"], o["joint"], l),
                 Metres("size", "Size", 10, 600, 5, 200), Metres("length", "Length", 10, 800, 5, 180), Joint()),
            Port("dish", "Dish", PartGroups.Industry, (o, l) => PartsStation.Dish(o["size"], o["joint"], l), Metres("size", "Size", 10, 500, 5, 140), Joint(24)),
        };
    }
}
