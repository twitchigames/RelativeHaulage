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
            Hull("needle", "Needle nose", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Needle(s, o["width"], o["length"])), Metres("length", "Length", 20, 600, 5, 130)),
            Hull("ram", "Blunt nose", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Ram(s, o["width"], o["length"])), Metres("length", "Length", 20, 300, 5, 45)),
            Hull("hammerhead", "Hammerhead", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Hammerhead(s, o["width"], o["length"])), Metres("length", "Length", 20, 400, 5, 80)),
            Hull("fork", "Forked nose", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Fork(s, o["width"], o["length"])), Metres("length", "Length", 20, 400, 5, 90)),
            Hull("scoop", "Open scoop", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Scoop(s, o["width"], o["length"])), Metres("length", "Length", 20, 400, 5, 65)),
            Hull("cockpit", "Cockpit", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Cockpit(s, o["width"], o["length"])), Metres("length", "Length", 20, 300, 5, 60)),
            Hull("cargobay", "Cargo bay", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.CargoBay(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 90)),
            Hull("windowdeck", "Window deck", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.WindowDeck(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 90)),
            Hull("taper", "Tapered hull", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Taper(s, o["width"], o["length"])), Metres("length", "Length", 20, 400, 5, 70)),
            Hull("bulge", "Bulging hull", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Bulge(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 90)),
            Hull("hangar", "Hangar", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Hangar(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 85)),
            Hull("ringhull", "Ring hull", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.RingHull(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 80)),
            Hull("spine", "Armoured spine", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Spine(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 90)),
            Hull("split", "Split hull", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Split(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 90)),
            Hull("cabins", "Passenger module", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Cabins(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 80)),
            Hull("tanks", "Fuel tanks", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Tanks(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 90)),
            Wing("delta", "Delta wing", PartsShipModules.Delta, 50, 105, 12),
            Wing("gull", "Folded wing", PartsShipModules.Gull, 75, 50, 12, PartKeeps.Up),
            Wing("boxwing", "Box wing", PartsShipModules.BoxWing, 65, 60, 12),
            Wing("pylon", "Stub wing with pod", PartsShipModules.Pylon, 42, 60, 12, PartKeeps.Up),
            Wing("radiatorwing", "Radiator wing", PartsShipModules.RadiatorWing, 80, 55, 12),
            new PartType("fin", "Tail fin", PartGroups.ShipModules, PartsLibrary.JointKey, SocketKind.Port, PartKeeps.Up, false, Skinned((s, o) => PartsShipModules.Fin(s, o["height"], o["chord"], o["joint"])),
                         Metres("height", "Height", 5, 300, 1, 42), Metres("chord", "Depth", 5, 300, 1, 40), Joint(12), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("tower", "Command tower", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Tower(s, o["size"], o["joint"])), Metres("size", "Size", 10, 300, 2, 56), Joint(12), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("lab", "Science module", PartGroups.ShipModules, Skinned((s, o) => PartsShipModules.Lab(s, o["size"], o["joint"])), Metres("size", "Size", 10, 300, 2, 44), Joint(12), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("tunnel", "Docking tunnel", PartGroups.ShipModules, (o, l) => PartsShipModules.Tunnel(o["length"], o["joint"], l), Metres("length", "Length", 5, 400, 1, 45), Joint(16)),
            Detail("leg", "Landing leg", PartGroups.ShipModules, PartKeeps.Lengthwise, (o, l) => PartsShipModules.Leg(o["size"], l), 22),
        };

        private static PartType Wing(string id, string name, Action<PartsSolid, double, double, double> build, double span, double depth, double joint, PartKeeps keeps = PartKeeps.Forward)
        {
            return new PartType(id, name, PartGroups.ShipModules, PartsLibrary.JointKey, SocketKind.Port, keeps, false, Skinned((s, o) => build(s, o["span"], o["chord"], o["joint"])),
                                Metres("span", "Span", 10, 400, 5, span), Metres("chord", "Depth", 10, 300, 5, depth), Joint(joint), Plates, Tiling(PartTiling.Squares, OnWalls));
        }
    }
}
