using System;
using System.Collections.Generic;
using System.Linq;
using static RelativisticTrader.Core.PartsLibrary;

namespace RelativisticTrader.Core
{
    /// <summary>What the catalogues write their entries with: the usual options, and the usual kinds of parts.</summary>
    internal static class CatalogueEntry
    {
        internal static PartOption Metres(string key, string name, double min, double max, double step, double start) { return new PartOption(key, name, min, max, step, start); }

        internal static PartOption Joint(double start = 48) { return Metres(JointKey, "Joint", 2, 400, 1, start); }

        // ---- Skins ----

        private const double UsualPlates = 3.0;

        // Flat hexagons cannot close round a cylinder, because its sides only bend one way.
        internal static readonly PartTiling[] OnRounds = { PartTiling.Squares, PartTiling.Bricks, PartTiling.Planks, PartTiling.Bands, PartTiling.Triangles, PartTiling.Diamonds, PartTiling.Scales, PartTiling.Smooth };
        internal static readonly PartTiling[] OnWalls = OnRounds.Concat(new[] { PartTiling.Hexagons }).OrderBy(t => t).ToArray();
        internal static readonly PartTiling[] OnBalls = OnWalls;

        internal static readonly PartOption Plates = new PartOption(PlatesKey, "Plates", 1, 5, 1, UsualPlates);

        internal static PartOption Tiling(PartTiling start, PartTiling[] tilings)
        {
            return new PartOption(TilingKey, "Tiling", tilings.Select(t => new PartChoice((int)t, t.ToString())).ToArray(), (int)start);
        }

        /// <summary>A part with a skin that the player can divide in different ways.</summary>
        internal static Func<IReadOnlyDictionary<string, double>, int, PartShape> Skinned(Action<PartsSolid, IReadOnlyDictionary<string, double>> build, char? turns = null, bool isBounded = false)
        {
            return (o, level) => PartsSolid.Make(level, new PartSkin((PartTiling)(int)o[TilingKey], Math.Pow(2.0, (o[PlatesKey] - UsualPlates) / 2.0)), s => build(s, o), turns, isBounded);
        }

        /// <summary>A part without bare armour, so there is nothing to divide.</summary>
        internal static Func<IReadOnlyDictionary<string, double>, int, PartShape> Plain(Action<PartsSolid, IReadOnlyDictionary<string, double>> build, char? turns = null)
        {
            return (o, level) =>
            {
                var solid = new PartsSolid(level);
                build(solid, o);
                return solid.Finish(turns);
            };
        }

        internal static PartType Port(string id, string name, string group, Func<IReadOnlyDictionary<string, double>, int, PartShape> build, params PartOption[] options)
        {
            return new PartType(id, name, group, JointKey, SocketKind.Port, PartKeeps.Up, false, build, options);
        }

        internal static PartType Hull(string id, string name, string group, Func<IReadOnlyDictionary<string, double>, int, PartShape> build, PartOption length)
        {
            return new PartType(id, name, group, "width", SocketKind.Hull, PartKeeps.Up, false, build, Metres("width", "Width", 20, 300, 2, 60), length, Plates, Tiling(PartTiling.Squares, OnWalls));
        }

        internal static PartType Detail(string id, string name, string group, PartKeeps keeps, Func<IReadOnlyDictionary<string, double>, int, PartShape> build, double start, params PartOption[] more)
        {
            var options = new List<PartOption> { Metres("size", "Size", 0.5, 200, 0.5, start) };
            options.AddRange(more);
            return new PartType(id, name, group, "size", SocketKind.Port, keeps, true, build, options.ToArray());
        }
    }
}
