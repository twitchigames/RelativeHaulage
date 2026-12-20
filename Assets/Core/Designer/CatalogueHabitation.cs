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
            Port("twinring", "Double ring", PartGroups.Habitation, Skinned((s, o) => PartsRings.Twin(s, o["size"], o["joint"]), 'Y'),
                 Metres("size", "Size", 15, 5000, 1, 320), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("gardenwheel", "Garden wheel", PartGroups.Habitation, Skinned((s, o) => PartsRings.Garden(s, o["size"], o["joint"]), 'Y'),
                 Metres("size", "Size", 15, 5000, 1, 380), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("stanford", "Stanford torus", PartGroups.Habitation, Skinned((s, o) => PartsRings.Stanford(s, o["size"], o["joint"]), 'Y'),
                 Metres("size", "Size", 15, 5000, 1, 460), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("bernal", "Bernal sphere", PartGroups.Habitation, Skinned((s, o) => PartsRings.Bernal(s, o["size"], o["joint"]), 'Z'),
                 Metres("size", "Size", 15, 3000, 1, 220), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("swingarm", "Rotating arm", PartGroups.Habitation, Skinned((s, o) => PartsRings.Arm(s, o["size"], o["joint"]), 'Y'),
                 Metres("size", "Size", 20, 4000, 1, 420), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("sunflower", "Mirror flower", PartGroups.Habitation, Skinned((s, o) => PartsRings.Sunflower(s, o["size"], o["length"], o["joint"]), 'Z'),
                 Metres("size", "Size", 20, 4000, 1, 360), Metres("length", "Length", 20, 6000, 1, 300), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("domes", "Greenhouse domes", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Domes(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 3000, 1, 260), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("terraces", "Terraced tower", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Terraces(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 2000, 1, 200), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("blocks", "Apartment blocks", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Blocks(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 2000, 1, 260), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("capsules", "Capsule tower", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Capsules(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 1500, 1, 160), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("hotel", "Grand hotel", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Hotel(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 3000, 1, 320), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("stadium", "Stadium", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Stadium(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 3000, 1, 300), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("park", "Park deck", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Park(s, o["length"], o["width"], o["joint"])),
                 Metres("length", "Length", 20, 5000, 1, 360), Metres("width", "Width", 10, 1500, 1, 120), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("hive", "Hexagonal hive", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Hive(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 3000, 1, 220), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("trio", "Three cylinders", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Trio(s, o["size"], o["length"], o["joint"])),
                 Metres("size", "Size", 15, 3000, 1, 200), Metres("length", "Length", 20, 5000, 1, 280), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("bubbles", "Bubble cluster", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Bubbles(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 3000, 1, 240), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("arcology", "Arcology", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Arcology(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 4000, 1, 260), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("saucer", "Saucer town", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Saucer(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 5000, 1, 360), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("crossed", "Crossed tower", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Crossed(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 3000, 1, 320), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("star", "Star residence", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Star(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 2000, 1, 280), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("valley", "Open valley", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Valley(s, o["size"], o["length"], o["joint"])),
                 Metres("size", "Size", 15, 4000, 1, 240), Metres("length", "Length", 20, 8000, 1, 360), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("gate", "Gate towers", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Gate(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 3000, 1, 260), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("farm", "Vertical farm", PartGroups.Habitation, Skinned((s, o) => PartsHabitats.Farm(s, o["size"], o["joint"])),
                 Metres("size", "Size", 20, 3000, 1, 300), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
        };
    }
}
