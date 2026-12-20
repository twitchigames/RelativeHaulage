using System;
using System.Collections.Generic;
using static RelativisticTrader.Core.CatalogueEntry;

namespace RelativisticTrader.Core
{
    /// <summary>The pieces of a ship.</summary>
    internal static class CatalogueShipModules
    {
        public static readonly IReadOnlyList<PartType> Types = new[]
        {
            Hull("nose", "Nose", PartGroups.ShipModules, Skinned((s, o) => PartsShip.Nose(s, o["width"], o["length"])), Metres("length", "Length", 20, 400, 5, 85)),
            Hull("hull", "Hull section", PartGroups.ShipModules, Skinned((s, o) => PartsShip.Hull(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 80)),
            new PartType("bridge", "Bridge", PartGroups.ShipModules, PartsLibrary.JointKey, SocketKind.Port, PartKeeps.Up, false, (o, l) => PartsShip.Bridge(o["size"], o["joint"], l),
                         Metres("size", "Size", 10, 200, 2, 34), Joint(12)),
            new PartType("wing", "Wing", PartGroups.ShipModules, PartsLibrary.JointKey, SocketKind.Port, PartKeeps.Forward, false, Skinned((s, o) => PartsShip.Wing(s, o["span"], o["chord"], o["joint"])),
                         Metres("span", "Span", 10, 400, 5, 60), Metres("chord", "Depth", 10, 300, 5, 60), Joint(12), Plates, Tiling(PartTiling.Squares, OnWalls)),
        };
    }
}
