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
            Port("refinery", "Refinery", PartGroups.Industry, Skinned((s, o) => PartsWorks.Refinery(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 3000, 1, 240), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("smelter", "Smelter", PartGroups.Industry, Skinned((s, o) => PartsWorks.Smelter(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 2000, 1, 200), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("crusher", "Ore crusher", PartGroups.Industry, Skinned((s, o) => PartsWorks.Crusher(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 2000, 1, 180), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("drill", "Rock drill", PartGroups.Industry, Skinned((s, o) => PartsWorks.Drill(s, o["size"], o["joint"])),
                 Metres("size", "Size", 10, 2000, 1, 140), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("grabber", "Asteroid grabber", PartGroups.Industry, Skinned((s, o) => PartsWorks.Grabber(s, o["size"], o["joint"])),
                 Metres("size", "Size", 10, 3000, 1, 200), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("reactor", "Reactor", PartGroups.Industry, Skinned((s, o) => PartsWorks.Reactor(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 3000, 1, 280), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("separator", "Gas separator", PartGroups.Industry, Skinned((s, o) => PartsWorks.Separator(s, o["size"], o["joint"])),
                 Metres("size", "Size", 10, 2000, 1, 160), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("silos", "Silos", PartGroups.Industry, Skinned((s, o) => PartsWorks.Silos(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 2000, 1, 220), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("laboratory", "Laboratory", PartGroups.Industry, Skinned((s, o) => PartsWorks.Laboratory(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 2000, 1, 220), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("accelerator", "Particle ring", PartGroups.Industry, Skinned((s, o) => PartsWorks.Accelerator(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 5000, 1, 420), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("tankfarm", "Spherical tanks", PartGroups.Industry, Skinned((s, o) => PartsYards.TankFarm(s, o["size"], (int)o["rows"], o["joint"])),
                 Metres("size", "Size", 15, 1500, 1, 180), new PartOption("rows", "Rows", 1, 6, 1, 3), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("fueldepot", "Fuel depot", PartGroups.Industry, Skinned((s, o) => PartsYards.FuelDepot(s, o["size"], (int)o["tanks"], o["joint"])),
                 Metres("size", "Size", 10, 2000, 1, 160), new PartOption("tanks", "Tanks", 1, 6, 1, 3), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("containerport", "Container port", PartGroups.Industry, Skinned((s, o) => PartsYards.ContainerPort(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 3000, 1, 300), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("shipyard", "Shipyard frame", PartGroups.Industry, Skinned((s, o) => PartsYards.Shipyard(s, o["size"], o["length"], o["joint"])),
                 Metres("size", "Size", 20, 3000, 1, 260), Metres("length", "Length", 20, 6000, 1, 420), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("drydock", "Dry dock", PartGroups.Industry, Skinned((s, o) => PartsYards.DryDock(s, o["size"], o["length"], o["joint"])),
                 Metres("size", "Size", 20, 3000, 1, 220), Metres("length", "Length", 20, 6000, 1, 320), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("hall", "Assembly hall", PartGroups.Industry, Skinned((s, o) => PartsYards.Hall(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 3000, 1, 260), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("warehouse", "Warehouse", PartGroups.Industry, Skinned((s, o) => PartsYards.Warehouse(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 3000, 1, 200), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("cranemast", "Mast with cranes", PartGroups.Industry, Plain((s, o) => PartsYards.CraneMast(s, o["size"], o["joint"])), Metres("size", "Size", 15, 2000, 1, 300), Joint()),
            Port("solarfarm", "Solar farm", PartGroups.Industry, Plain((s, o) => PartsYards.SolarFarm(s, o["size"], o["joint"])), Metres("size", "Size", 20, 5000, 1, 480), Joint()),
            Port("radiatorfarm", "Radiator farm", PartGroups.Industry, Plain((s, o) => PartsYards.Radiators(s, o["size"], o["joint"])), Metres("size", "Size", 10, 2000, 1, 240), Joint()),
            Port("relay", "Relay station", PartGroups.Industry, Plain((s, o) => PartsYards.Relay(s, o["size"], o["joint"])), Metres("size", "Size", 15, 2000, 1, 240), Joint()),
        };
    }
}
