using System;
using System.Collections.Generic;
using static RelativisticTrader.Core.CatalogueEntry;

namespace RelativisticTrader.Core
{
    /// <summary>Small things that stand anywhere on a surface.</summary>
    internal static class CatalogueDetails
    {
        public static readonly IReadOnlyList<PartType> Types = new[]
        {
            Detail("mast", "Antenna mast", PartGroups.Details, PartKeeps.Up, (o, l) => PartsDetails.Mast(o["size"], l), 30),
            Detail("scanner", "Dish on an arm", PartGroups.Details, PartKeeps.Up, (o, l) => PartsDetails.Scanner(o["size"], l), 18),
            Detail("dome", "Sensor dome", PartGroups.Details, PartKeeps.Up, (o, l) => PartsDetails.Dome(o["size"], l), 16),
            Detail("solar", "Solar wing", PartGroups.Details, PartKeeps.Lengthwise, (o, l) => PartsDetails.SolarWing(o["size"], (int)o["panels"], l), 60, new PartOption("panels", "Panels", 2, 8, 1, 5)),
            Detail("radiator", "Radiator panel", PartGroups.Details, PartKeeps.Lengthwise, (o, l) => PartsDetails.Radiator(o["size"], l), 24),
            Detail("pipes", "Pipes", PartGroups.Details, PartKeeps.Lengthwise, (o, l) => PartsDetails.Pipes(o["size"], l), 24),
            Detail("bottles", "Gas bottles", PartGroups.Details, PartKeeps.Lengthwise, (o, l) => PartsDetails.Bottles(o["size"], l), 14),
            Detail("vent", "Vent", PartGroups.Details, PartKeeps.Up, (o, l) => PartsDetails.Vent(o["size"], l), 10),
            Detail("hatch", "Airlock", PartGroups.Details, PartKeeps.Up, (o, l) => PartsDetails.Hatch(o["size"], l), 8),
            Detail("ladder", "Ladder", PartGroups.Details, PartKeeps.Lengthwise, (o, l) => PartsDetails.Ladder(o["size"], l), 16),
            Detail("crane", "Crane arm", PartGroups.Details, PartKeeps.Lengthwise, (o, l) => PartsDetails.Crane(o["size"], l), 34),
            Detail("clamp", "Docking clamp", PartGroups.Details, PartKeeps.Up, (o, l) => PartsDetails.Clamp(o["size"], l), 18),
            Detail("lamp", "Navigation light", PartGroups.Details, PartKeeps.Up, (o, l) => PartsDetails.Lamp(o["size"], (int)o["colour"], l), 4, new PartOption("colour", "Colour", 1, 5, 1, 1)),
            Detail("boxes", "Equipment", PartGroups.Details, PartKeeps.Lengthwise, (o, l) => PartsDetails.Boxes(o["size"], (int)o["pattern"], l), 14, new PartOption("pattern", "Pattern", 1, 4, 1, 1)),
        };
    }
}
