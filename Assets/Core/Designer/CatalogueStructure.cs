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
            Port("cube", "Armoured cube", PartGroups.Structure, Skinned((s, o) => PartsBodies.Cube(s, o["size"], o["joint"])),
                 Metres("size", "Size", 6, 5000, 1, 200), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("octahedron", "Octahedron", PartGroups.Structure, Skinned((s, o) => PartsBodies.Octahedron(s, o["size"], o["joint"])),
                 Metres("size", "Size", 8, 5000, 1, 260), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("dodecahedron", "Dodecahedron", PartGroups.Structure, Plain((s, o) => PartsBodies.Dodecahedron(s, o["size"], o["joint"])), Metres("size", "Size", 8, 5000, 1, 220), Joint()),
            Port("pyramid", "Pyramid", PartGroups.Structure, Skinned((s, o) => PartsBodies.Pyramid(s, o["size"], o["joint"])),
                 Metres("size", "Size", 10, 4000, 1, 240), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("slab", "Building plate", PartGroups.Structure, Skinned((s, o) => PartsBodies.Slab(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 5000, 1, 320), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("halfball", "Half ball", PartGroups.Structure, Skinned((s, o) => PartsBodies.HalfBall(s, o["size"], o["joint"])),
                 Metres("size", "Size", 8, 5000, 1, 240), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("hexprism", "Hexagonal prism", PartGroups.Structure, Skinned((s, o) => PartsBodies.Prism(s, 6, o["size"], o["length"], o["joint"])),
                 Metres("size", "Size", 6, 3000, 1, 120), Metres("length", "Length", 10, 6000, 1, 260), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("triprism", "Triangular prism", PartGroups.Structure, Skinned((s, o) => PartsBodies.Prism(s, 3, o["size"], o["length"], o["joint"])),
                 Metres("size", "Size", 8, 3000, 1, 150), Metres("length", "Length", 10, 6000, 1, 260), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("shield", "Curved shield", PartGroups.Structure, Skinned((s, o) => PartsBodies.Shield(s, o["size"], o["joint"])),
                 Metres("size", "Size", 10, 5000, 1, 260), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("elbow", "Elbow", PartGroups.Structure, Skinned((s, o) => PartsBodies.Elbow(s, o["size"], o["joint"])),
                 Metres("size", "Size", 8, 3000, 1, 160), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("tee", "T piece", PartGroups.Structure, Skinned((s, o) => PartsBodies.Tee(s, o["size"], o["joint"])),
                 Metres("size", "Size", 8, 3000, 1, 200), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("cross", "Cross piece", PartGroups.Structure, Skinned((s, o) => PartsBodies.Cross(s, o["size"], o["joint"])),
                 Metres("size", "Size", 8, 3000, 1, 220), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("arch", "Arch", PartGroups.Structure, Skinned((s, o) => PartsBodies.Arch(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 5000, 1, 360), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("truss", "Open beam", PartGroups.Structure, Plain((s, o) => PartsFrames.Truss(s, o["length"], o["joint"])), Metres("length", "Length", 8, 8000, 1, 300), Joint()),
            Port("trianglebeam", "Triangular beam", PartGroups.Structure, Plain((s, o) => PartsFrames.Triangle(s, o["length"], o["joint"])), Metres("length", "Length", 8, 8000, 1, 300), Joint()),
            Port("backbone", "Backbone", PartGroups.Structure, Skinned((s, o) => PartsFrames.Spine(s, o["length"], o["joint"])),
                 Metres("length", "Length", 8, 8000, 1, 300), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("lattice", "Lattice tower", PartGroups.Structure, Plain((s, o) => PartsFrames.Tower(s, o["size"], o["joint"])), Metres("size", "Size", 20, 5000, 1, 360), Joint()),
            Port("cage", "Cage", PartGroups.Structure, Skinned((s, o) => PartsFrames.Cage(s, o["size"], o["joint"])),
                 Metres("size", "Size", 10, 5000, 1, 260), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("geodesic", "Ball of struts", PartGroups.Structure, Plain((s, o) => PartsFrames.Geodesic(s, o["size"], o["joint"])), Metres("size", "Size", 10, 5000, 1, 260), Joint()),
            Port("dockingring", "Docking ring", PartGroups.Structure, Skinned((s, o) => PartsFrames.DockingRing(s, o["size"], o["joint"])),
                 Metres("size", "Size", 15, 5000, 1, 320), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
        };
    }
}
