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
            Engine("bell", "Large rocket", PartsEngines.SingleBell, 20, 400, 70),
            Engine("tribells", "Three rockets", PartsEngines.Trio, 20, 300, 60),
            Engine("quadbells", "Four rockets", PartsEngines.Quad, 20, 300, 60),
            Engine("sevenbells", "Seven rockets", PartsEngines.Seven, 20, 300, 60),
            Engine("aerospike", "Aerospike", PartsEngines.Aerospike, 20, 300, 60),
            Engine("wedge", "Wedge rocket", PartsEngines.Wedge, 20, 300, 60),
            Engine("slits", "Flat nozzles", PartsEngines.Slits, 20, 300, 60),
            Engine("tankdrive", "Rocket with tanks", PartsEngines.TankDrive, 20, 400, 90),
            Engine("iongrid", "Ion engine", PartsEngines.IonGrid, 20, 300, 50),
            Engine("plasmaring", "Plasma ring", PartsEngines.PlasmaRing, 20, 300, 50),
            Engine("torch", "Fusion torch", PartsEngines.Torch, 30, 600, 120),
            Engine("photonmirror", "Photon mirror", PartsEngines.Mirror, 20, 400, 90),
            Engine("ramscoop", "Ram scoop", PartsEngines.RamScoop, 20, 400, 100),
            Engine("openreactor", "Open reactor", PartsEngines.Reactor, 30, 500, 120),
            Engine("pulse", "Pulse drive", PartsEngines.Pulse, 30, 400, 90),
            Engine("petals", "Magnetic nozzle", PartsEngines.Petals, 20, 400, 80),
            Engine("ringdrive", "Engine ring", PartsEngines.RingDrive, 30, 400, 70),
            Pod("nacelle", "Engine pod", PartsEngines.Nacelle, 40, 75),
            Pod("boosters", "Side boosters", PartsEngines.Boosters, 26, 75),
            Port("lightsail", "Light sail", PartGroups.Engines, (o, l) => PartsEngines.Sail(o["size"], o["joint"], l), Metres("size", "Size", 20, 2000, 5, 200), Joint(12)),
            Detail("gimbal", "Turning rocket", PartGroups.Engines, PartKeeps.Up, (o, l) => PartsEngines.Gimbal(o["size"], l), 12),
        };

        private static PartType Engine(string id, string name, Action<PartsSolid, double, double> build, double least, double most, double start)
        {
            return Hull(id, name, PartGroups.Engines, Skinned((s, o) => build(s, o["width"], o["length"])), Metres("length", "Length", least, most, 5, start));
        }

        /// <summary>An engine that hangs beside a ship. It is the same above and below, so it fits on both sides.</summary>
        private static PartType Pod(string id, string name, Action<PartsSolid, double, double, double> build, double span, double length)
        {
            return new PartType(id, name, PartGroups.Engines, PartsLibrary.JointKey, SocketKind.Port, PartKeeps.Forward, false, Skinned((s, o) => build(s, o["span"], o["length"], o["joint"])),
                                Metres("span", "Span", 10, 300, 2, span), Metres("length", "Length", 15, 400, 5, length), Joint(12), Plates, Tiling(PartTiling.Squares, OnRounds));
        }
    }
}
