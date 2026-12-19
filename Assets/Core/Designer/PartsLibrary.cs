using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RelativisticTrader.Core
{
    /// <summary>Something about a part that the player can change, such as its length. Sizes are in metres.</summary>
    public sealed class PartOption
    {
        public readonly string Key, Name;
        public readonly double Min, Max, Step, Start;

        public PartOption(string key, string name, double min, double max, double step, double start)
        {
            Key = key;
            Name = name;
            Min = min;
            Max = max;
            Step = step;
            Start = start;
        }

        /// <summary>The closest value that is allowed.</summary>
        public double Nearest(double value)
        {
            if (double.IsNaN(value)) return Start;
            double stepped = Min + Math.Round((Math.Max(Min, Math.Min(Max, value)) - Min) / Step) * Step;
            return Math.Min(Max, stepped);
        }
    }

    /// <summary>What a part tries to keep when it is turned to fit: its top up, or its nose forward.</summary>
    public enum PartKeeps { Up, Forward }

    /// <summary>A kind of part in the library.</summary>
    public sealed class PartType
    {
        public readonly string Id, Name, Group;
        public readonly IReadOnlyList<PartOption> Options;
        public readonly PartKeeps Keeps;
        /// <summary>The option that holds the full width of the part's couplings, and the kind of coupling it is for.</summary>
        public readonly string FitOption;
        public readonly SocketKind FitKind;
        private readonly Func<IReadOnlyDictionary<string, double>, int, PartShape> _build;

        internal PartType(string id, string name, string group, string fitOption, SocketKind fitKind, PartKeeps keeps,
                          Func<IReadOnlyDictionary<string, double>, int, PartShape> build, params PartOption[] options)
        {
            Id = id;
            Name = name;
            Group = group;
            FitOption = fitOption;
            FitKind = fitKind;
            Keeps = keeps;
            _build = build;
            Options = options;
        }

        /// <summary>A value for every option: the given ones where they are allowed, and the starting ones for the rest.</summary>
        public Dictionary<string, double> Complete(IReadOnlyDictionary<string, double> given)
        {
            var all = new Dictionary<string, double>();
            foreach (PartOption o in Options)
            {
                double value;
                all[o.Key] = given != null && given.TryGetValue(o.Key, out value) ? o.Nearest(value) : o.Start;
            }
            return all;
        }

        /// <summary>The same options with the coupling made as wide as the socket it goes on, unless its width was chosen already.</summary>
        public Dictionary<string, double> Fitted(IReadOnlyDictionary<string, double> given, PartSocket socket)
        {
            Dictionary<string, double> all = Complete(given);
            bool chosen = given != null && given.ContainsKey(FitOption);
            if (chosen || socket.Kind != FitKind) return all;
            foreach (PartOption o in Options) if (o.Key == FitOption) all[FitOption] = o.Nearest(2.0 * socket.Size);
            return all;
        }

        /// <summary>The shape at a level of detail: 0 for close by, 1 for further away and 2 for very far.</summary>
        public PartShape Shape(IReadOnlyDictionary<string, double> options, int level) { return PartsLibrary.Remembered(this, Complete(options), level, _build); }
    }

    /// <summary>Every kind of part that stations and ships are built from.</summary>
    public static class PartsLibrary
    {
        public const int Levels = 3;
        private const int MostRemembered = 400;
        private static readonly Dictionary<string, PartShape> Memory = new Dictionary<string, PartShape>();

        private static PartOption Metres(string key, string name, double min, double max, double step, double start) { return new PartOption(key, name, min, max, step, start); }

        private static PartOption Joint(double start = 48) { return Metres("joint", "Joint", 4, 160, 1, start); }

        private static PartType Port(string id, string name, string group, Func<IReadOnlyDictionary<string, double>, int, PartShape> build, params PartOption[] options)
        {
            return new PartType(id, name, group, "joint", SocketKind.Port, PartKeeps.Up, build, options);
        }

        private static PartType Hull(string id, string name, Func<IReadOnlyDictionary<string, double>, int, PartShape> build, PartOption length)
        {
            return new PartType(id, name, "Ship", "width", SocketKind.Hull, PartKeeps.Up, build, Metres("width", "Width", 20, 300, 2, 60), length);
        }

        public static readonly IReadOnlyList<PartType> All = new[]
        {
            Port("ball", "Armoured ball", "Structure", (o, l) => PartsStation.Ball(o["size"], o["joint"], (int)o["plates"], l),
                 Metres("size", "Size", 10, 600, 5, 200), Joint(), new PartOption("plates", "Plates", 4, 8, 2, 6)),
            Port("pole", "Beam", "Structure", (o, l) => PartsStation.Pole(o["length"], o["joint"], l), Metres("length", "Length", 20, 1200, 5, 300), Joint()),
            Port("collar", "Adapter", "Structure", (o, l) => PartsStation.Collar(o["joint"], o["end"], l), Joint(), Metres("end", "Far joint", 4, 160, 1, 72)),
            Port("hub", "Hexagon hub", "Structure", (o, l) => PartsStation.Hub(o["size"], o["joint"], l), Metres("size", "Size", 10, 500, 5, 150), Joint()),
            Port("frame", "Hexagon frame", "Structure", (o, l) => PartsStation.Frame(o["size"], o["joint"], l), Metres("size", "Size", 40, 1200, 10, 420), Joint()),
            Port("ring", "Living ring", "Living", (o, l) => PartsStation.Ring(o["size"], o["joint"], l), Metres("size", "Size", 40, 1200, 10, 360), Joint()),
            Port("drum", "O'Neill cylinder", "Living", (o, l) => PartsStation.Drum(o["size"], o["length"], o["joint"], l),
                 Metres("size", "Size", 20, 600, 5, 180), Metres("length", "Length", 30, 1200, 5, 320), Joint()),
            Port("deck", "Landing deck", "Industry", (o, l) => PartsStation.Deck(o["size"], o["reach"], o["joint"], l),
                 Metres("size", "Pad size", 40, 300, 5, 100), Metres("reach", "Arm", 10, 200, 5, 30), Joint(24)),
            Port("rack", "Container rack", "Industry", (o, l) => PartsStation.Rack(o["size"], (int)o["bays"], o["joint"], l),
                 Metres("size", "Size", 10, 300, 5, 110), new PartOption("bays", "Bays", 1, 8, 1, 4), Joint()),
            Port("tank", "Tank", "Industry", (o, l) => PartsStation.Tank(o["size"], o["length"], o["joint"], l),
                 Metres("size", "Size", 5, 400, 1, 110), Metres("length", "Length", 10, 800, 2, 220), Joint()),
            Port("fins", "Heat fins", "Industry", (o, l) => PartsStation.Fins(o["size"], o["length"], o["joint"], l),
                 Metres("size", "Size", 10, 600, 5, 200), Metres("length", "Length", 10, 800, 5, 180), Joint()),
            Port("dish", "Dish", "Industry", (o, l) => PartsStation.Dish(o["size"], o["joint"], l), Metres("size", "Size", 10, 500, 5, 140), Joint(24)),
            Port("spire", "Spire", "Industry", (o, l) => PartsStation.Spire(o["height"], o["joint"], l), Metres("height", "Height", 10, 1000, 5, 300), Joint()),
            Hull("nose", "Nose", (o, l) => PartsShip.Nose(o["width"], o["length"], l), Metres("length", "Length", 20, 400, 5, 85)),
            Hull("hull", "Hull section", (o, l) => PartsShip.Hull(o["width"], o["length"], l), Metres("length", "Length", 30, 400, 5, 80)),
            Hull("engine", "Engine block", (o, l) => PartsShip.Engine(o["width"], o["length"], l), Metres("length", "Length", 20, 300, 5, 60)),
            new PartType("bridge", "Bridge", "Ship", "joint", SocketKind.Port, PartKeeps.Up, (o, l) => PartsShip.Bridge(o["size"], o["joint"], l),
                         Metres("size", "Size", 10, 200, 2, 34), Joint(12)),
            new PartType("wing", "Wing", "Ship", "joint", SocketKind.Port, PartKeeps.Forward, (o, l) => PartsShip.Wing(o["span"], o["chord"], o["joint"], l),
                         Metres("span", "Span", 10, 400, 5, 60), Metres("chord", "Depth", 10, 300, 5, 60), Joint(12)),
        };

        /// <summary>The part with this id, or null.</summary>
        public static PartType Find(string id)
        {
            foreach (PartType t in All) if (t.Id == id) return t;
            return null;
        }

        /// <summary>Building a ball takes a while, and the same shapes are asked for every frame while snapping, so they are kept.</summary>
        internal static PartShape Remembered(PartType type, Dictionary<string, double> options, int level, Func<IReadOnlyDictionary<string, double>, int, PartShape> build)
        {
            if (level < 0 || level >= Levels) throw new ArgumentOutOfRangeException(nameof(level));
            var key = new StringBuilder(type.Id).Append(level);
            foreach (PartOption o in type.Options) key.Append(' ').Append(options[o.Key].ToString("R", CultureInfo.InvariantCulture));
            string name = key.ToString();
            lock (Memory)
            {
                PartShape shape;
                if (Memory.TryGetValue(name, out shape)) return shape;
                if (Memory.Count >= MostRemembered) Memory.Clear();
                return Memory[name] = build(options, level);
            }
        }
    }
}
