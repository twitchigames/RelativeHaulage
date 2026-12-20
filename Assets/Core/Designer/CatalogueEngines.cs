using System;
using System.Collections.Generic;
using static RelativisticTrader.Core.CatalogueEntry;

namespace RelativisticTrader.Core
{
    /// <summary>What pushes a ship or a station.</summary>
    internal static class CatalogueEngines
    {
        public static readonly IReadOnlyList<PartType> Types = new[]
        {
            Hull("engine", "Engine block", PartGroups.Engines, Skinned((s, o) => PartsShip.Engine(s, o["width"], o["length"])), Metres("length", "Length", 20, 300, 5, 60)),
            Detail("thruster", "Steering thrusters", PartGroups.Engines, PartKeeps.Up, (o, l) => PartsDetails.Thruster(o["size"], l), 8),
        };
    }
}
