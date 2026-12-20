using System;
using System.Collections.Generic;
using static RelativisticTrader.Core.CatalogueEntry;

namespace RelativisticTrader.Core
{
    /// <summary>What holds a station together.</summary>
    internal static class CatalogueStructure
    {
        public static readonly IReadOnlyList<PartType> Types = new[]
        {
            Port("ball", "Armoured ball", PartGroups.Structure, Skinned((s, o) => PartsStation.Ball(s, o["size"], o["joint"], (int)o["plates"]), isBounded: true),
                 Metres("size", "Size", 4, 5000, 1, 200), Joint(), new PartOption("plates", "Plates", 4, 8, 2, 6), Tiling(PartTiling.Hexagons, OnBalls)),
            Port("pole", "Beam", PartGroups.Structure, Skinned((s, o) => PartsStation.Pole(s, o["length"], o["joint"])), Metres("length", "Length", 5, 5000, 1, 300), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("collar", "Adapter", PartGroups.Structure, (o, l) => PartsStation.Collar(o["joint"], o["end"], l), Joint(), Metres("end", "Far joint", 2, 400, 1, 72)),
            Port("hub", "Hexagon hub", PartGroups.Structure, Skinned((s, o) => PartsStation.Hub(s, o["size"], o["joint"])), Metres("size", "Size", 5, 2000, 1, 150), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("frame", "Hexagon frame", PartGroups.Structure, Skinned((s, o) => PartsStation.Frame(s, o["size"], o["joint"])), Metres("size", "Size", 15, 5000, 1, 420), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("spire", "Spire", PartGroups.Structure, Skinned((s, o) => PartsStation.Spire(s, o["height"], o["joint"])), Metres("height", "Height", 10, 1000, 5, 300), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
        };
    }
}
