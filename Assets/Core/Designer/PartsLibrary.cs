using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RelativisticTrader.Core
{
    /// <summary>One of the named values of an option.</summary>
    public sealed class PartChoice
    {
        /// <summary>What is saved in a design file. It never changes, and no other choice ever gets it.</summary>
        public readonly int Number;
        public readonly string Name;

        public PartChoice(int number, string name) { Number = number; Name = name; }
    }

    /// <summary>Something about a part that the player can change, such as its length. Sizes are in metres.</summary>
    public sealed class PartOption
    {
        public readonly string Key, Name;
        public readonly double Min, Max, Step, Start;
        /// <summary>The values to choose from by name, in the order to show them, or null if the value is a plain number.</summary>
        public readonly IReadOnlyList<PartChoice> Choices;

        public PartOption(string key, string name, double min, double max, double step, double start)
        {
            Key = key;
            Name = name;
            Min = min;
            Max = max;
            Step = step;
            Start = start;
        }

        public PartOption(string key, string name, IReadOnlyList<PartChoice> choices, int start) : this(key, name, choices.Min(c => c.Number), choices.Max(c => c.Number), 1, start) { Choices = choices; }

        /// <summary>The closest value that is allowed. For a named choice that is not there, the one it starts with.</summary>
        public double Nearest(double value)
        {
            if (Choices != null) return Choices.Any(c => c.Number == value) ? value : Start;
            if (double.IsNaN(value)) return Start;
            double stepped = Min + Math.Round((Math.Max(Min, Math.Min(Max, value)) - Min) / Step) * Step;
            return Math.Min(Max, stepped);
        }
    }

    /// <summary>What a part tries to keep when it is turned to fit: its top up, its nose forward, or its length along the long side of a face.</summary>
    public enum PartKeeps { Up, Forward, Lengthwise }

    /// <summary>A kind of part in the library.</summary>
    public sealed class PartType
    {
        public readonly string Id, Name, Group;
        public readonly IReadOnlyList<PartOption> Options;
        public readonly PartKeeps Keeps;
        /// <summary>The option that holds the full width of the part's couplings, and the kind of coupling it is for.</summary>
        public readonly string FitOption;
        /// <summary>A detail stands anywhere on a surface and has no sockets.</summary>
        public bool IsDetail { get { return Group == PartsLibrary.DetailsGroup; } }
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
                bool isChosen = given != null && given.ContainsKey(o.Key);
                all[o.Key] = isChosen ? o.Nearest(given[o.Key]) : o.Key == PartsLibrary.JointKey ? GrownJoint(o, all) : o.Start;
            }
            return all;
        }

        /// <summary>A joint that the player did not choose grows with the main size, but slower. The main size is the first option.</summary>
        private double GrownJoint(PartOption joint, Dictionary<string, double> sofar)
        {
            PartOption main = Options[0];
            return main == joint ? joint.Start : joint.Nearest(joint.Start * Math.Sqrt(Math.Max(1.0, sofar[main.Key] / main.Start)));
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
        public const string DetailsGroup = "Details";
        internal const string JointKey = "joint";

        private static PartOption Metres(string key, string name, double min, double max, double step, double start) { return new PartOption(key, name, min, max, step, start); }

        private static PartOption Joint(double start = 48) { return Metres(JointKey, "Joint", 2, 400, 1, start); }

        // ---- Skins ----

        private const string PlatesKey = "plates", TilingKey = "tiling";
        private const double UsualPlates = 3.0;

        // Flat hexagons cannot close round a cylinder, because its sides only bend one way.
        private static readonly PartTiling[] OnRounds = { PartTiling.Squares, PartTiling.Bricks, PartTiling.Planks, PartTiling.Bands, PartTiling.Triangles, PartTiling.Diamonds, PartTiling.Scales, PartTiling.Smooth };
        private static readonly PartTiling[] OnWalls = OnRounds.Concat(new[] { PartTiling.Hexagons }).OrderBy(t => t).ToArray();
        private static readonly PartTiling[] OnBalls = OnWalls;

        private static readonly PartOption Plates = new PartOption(PlatesKey, "Plates", 1, 5, 1, UsualPlates);

        private static PartOption Tiling(PartTiling start, PartTiling[] tilings)
        {
            return new PartOption(TilingKey, "Tiling", tilings.Select(t => new PartChoice((int)t, t.ToString())).ToArray(), (int)start);
        }

        /// <summary>A part with a skin that the player can divide in different ways.</summary>
        private static Func<IReadOnlyDictionary<string, double>, int, PartShape> Skinned(Action<PartsSolid, IReadOnlyDictionary<string, double>> build, char? turns = null, bool isBounded = false)
        {
            return (o, level) => PartsSolid.Make(level, new PartSkin((PartTiling)(int)o[TilingKey], Math.Pow(2.0, (o[PlatesKey] - UsualPlates) / 2.0)), s => build(s, o), turns, isBounded);
        }

        private static PartType Port(string id, string name, string group, Func<IReadOnlyDictionary<string, double>, int, PartShape> build, params PartOption[] options)
        {
            return new PartType(id, name, group, JointKey, SocketKind.Port, PartKeeps.Up, build, options);
        }

        private static PartType Hull(string id, string name, Func<IReadOnlyDictionary<string, double>, int, PartShape> build, PartOption length)
        {
            return new PartType(id, name, "Ship", "width", SocketKind.Hull, PartKeeps.Up, build, Metres("width", "Width", 20, 300, 2, 60), length, Plates, Tiling(PartTiling.Squares, OnWalls));
        }

        private static PartType Detail(string id, string name, PartKeeps keeps, Func<IReadOnlyDictionary<string, double>, int, PartShape> build, double start, params PartOption[] more)
        {
            var options = new List<PartOption> { Metres("size", "Size", 0.5, 200, 0.5, start) };
            options.AddRange(more);
            return new PartType(id, name, DetailsGroup, "size", SocketKind.Port, keeps, build, options.ToArray());
        }

        public static readonly IReadOnlyList<PartType> All = new[]
        {
            Port("ball", "Armoured ball", "Structure", Skinned((s, o) => PartsStation.Ball(s, o["size"], o["joint"], (int)o["plates"]), isBounded: true),
                 Metres("size", "Size", 4, 5000, 1, 200), Joint(), new PartOption("plates", "Plates", 4, 8, 2, 6), Tiling(PartTiling.Hexagons, OnBalls)),
            Port("pole", "Beam", "Structure", Skinned((s, o) => PartsStation.Pole(s, o["length"], o["joint"])), Metres("length", "Length", 5, 5000, 1, 300), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("collar", "Adapter", "Structure", (o, l) => PartsStation.Collar(o["joint"], o["end"], l), Joint(), Metres("end", "Far joint", 2, 400, 1, 72)),
            Port("hub", "Hexagon hub", "Structure", Skinned((s, o) => PartsStation.Hub(s, o["size"], o["joint"])), Metres("size", "Size", 5, 2000, 1, 150), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("frame", "Hexagon frame", "Structure", Skinned((s, o) => PartsStation.Frame(s, o["size"], o["joint"])), Metres("size", "Size", 15, 5000, 1, 420), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("ring", "Living ring", "Living", Skinned((s, o) => PartsStation.Ring(s, o["size"], o["joint"]), 'Y'), Metres("size", "Size", 15, 5000, 1, 360), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("drum", "O'Neill cylinder", "Living", Skinned((s, o) => PartsStation.Drum(s, o["size"], o["length"], o["joint"]), 'Z'),
                 Metres("size", "Size", 8, 5000, 1, 180), Metres("length", "Length", 10, 8000, 1, 320), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("deck", "Landing deck", "Industry", Skinned((s, o) => PartsStation.Deck(s, o["size"], o["reach"], o["joint"])),
                 Metres("size", "Pad size", 40, 300, 5, 100), Metres("reach", "Arm", 10, 200, 5, 30), Joint(24), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Port("rack", "Container rack", "Industry", (o, l) => PartsStation.Rack(o["size"], (int)o["bays"], o["joint"], l),
                 Metres("size", "Size", 10, 300, 5, 110), new PartOption("bays", "Bays", 1, 8, 1, 4), Joint()),
            Port("tank", "Tank", "Industry", Skinned((s, o) => PartsStation.Tank(s, o["size"], o["length"], o["joint"])),
                 Metres("size", "Size", 5, 400, 1, 110), Metres("length", "Length", 10, 800, 2, 220), Joint(), Plates, Tiling(PartTiling.Squares, OnRounds)),
            Port("fins", "Heat fins", "Industry", (o, l) => PartsStation.Fins(o["size"], o["length"], o["joint"], l),
                 Metres("size", "Size", 10, 600, 5, 200), Metres("length", "Length", 10, 800, 5, 180), Joint()),
            Port("dish", "Dish", "Industry", (o, l) => PartsStation.Dish(o["size"], o["joint"], l), Metres("size", "Size", 10, 500, 5, 140), Joint(24)),
            Port("spire", "Spire", "Industry", Skinned((s, o) => PartsStation.Spire(s, o["height"], o["joint"])), Metres("height", "Height", 10, 1000, 5, 300), Joint(), Plates, Tiling(PartTiling.Squares, OnWalls)),
            Hull("nose", "Nose", Skinned((s, o) => PartsShip.Nose(s, o["width"], o["length"])), Metres("length", "Length", 20, 400, 5, 85)),
            Hull("hull", "Hull section", Skinned((s, o) => PartsShip.Hull(s, o["width"], o["length"])), Metres("length", "Length", 30, 400, 5, 80)),
            Hull("engine", "Engine block", Skinned((s, o) => PartsShip.Engine(s, o["width"], o["length"])), Metres("length", "Length", 20, 300, 5, 60)),
            new PartType("bridge", "Bridge", "Ship", JointKey, SocketKind.Port, PartKeeps.Up, (o, l) => PartsShip.Bridge(o["size"], o["joint"], l),
                         Metres("size", "Size", 10, 200, 2, 34), Joint(12)),
            new PartType("wing", "Wing", "Ship", JointKey, SocketKind.Port, PartKeeps.Forward, Skinned((s, o) => PartsShip.Wing(s, o["span"], o["chord"], o["joint"])),
                         Metres("span", "Span", 10, 400, 5, 60), Metres("chord", "Depth", 10, 300, 5, 60), Joint(12), Plates, Tiling(PartTiling.Squares, OnWalls)),

            Detail("mast", "Antenna mast", PartKeeps.Up, (o, l) => PartsDetails.Mast(o["size"], l), 30),
            Detail("scanner", "Dish on an arm", PartKeeps.Up, (o, l) => PartsDetails.Scanner(o["size"], l), 18),
            Detail("dome", "Sensor dome", PartKeeps.Up, (o, l) => PartsDetails.Dome(o["size"], l), 16),
            Detail("solar", "Solar wing", PartKeeps.Lengthwise, (o, l) => PartsDetails.SolarWing(o["size"], (int)o["panels"], l), 60, new PartOption("panels", "Panels", 2, 8, 1, 5)),
            Detail("radiator", "Radiator panel", PartKeeps.Lengthwise, (o, l) => PartsDetails.Radiator(o["size"], l), 24),
            Detail("pipes", "Pipes", PartKeeps.Lengthwise, (o, l) => PartsDetails.Pipes(o["size"], l), 24),
            Detail("bottles", "Gas bottles", PartKeeps.Lengthwise, (o, l) => PartsDetails.Bottles(o["size"], l), 14),
            Detail("vent", "Vent", PartKeeps.Up, (o, l) => PartsDetails.Vent(o["size"], l), 10),
            Detail("hatch", "Airlock", PartKeeps.Up, (o, l) => PartsDetails.Hatch(o["size"], l), 8),
            Detail("ladder", "Ladder", PartKeeps.Lengthwise, (o, l) => PartsDetails.Ladder(o["size"], l), 16),
            Detail("crane", "Crane arm", PartKeeps.Lengthwise, (o, l) => PartsDetails.Crane(o["size"], l), 34),
            Detail("clamp", "Docking clamp", PartKeeps.Up, (o, l) => PartsDetails.Clamp(o["size"], l), 18),
            Detail("thruster", "Steering thrusters", PartKeeps.Up, (o, l) => PartsDetails.Thruster(o["size"], l), 8),
            Detail("lamp", "Navigation light", PartKeeps.Up, (o, l) => PartsDetails.Lamp(o["size"], (int)o["colour"], l), 4, new PartOption("colour", "Colour", 1, 5, 1, 1)),
            Detail("boxes", "Equipment", PartKeeps.Lengthwise, (o, l) => PartsDetails.Boxes(o["size"], (int)o["pattern"], l), 14, new PartOption("pattern", "Pattern", 1, 4, 1, 1)),
        };

        private static readonly Dictionary<string, PartType> ById = All.ToDictionary(t => t.Id);

        /// <summary>The part with this id, or null.</summary>
        public static PartType Find(string id)
        {
            PartType type;
            return id != null && ById.TryGetValue(id, out type) ? type : null;
        }

        // ---- Memory ----

        // The shapes that were asked for lately, and all shapes that somebody still uses. Other code keeps what it found out about
        // a shape together with it, so the same options must give the same object for as long as it is in use anywhere.
        private const int MostRecentFaces = 200000;   // about 60 MB
        private static int _recentFaces;
        private static readonly Dictionary<string, PartShape> Recent = new Dictionary<string, PartShape>();
        private static readonly Dictionary<string, WeakReference<PartShape>> InUse = new Dictionary<string, WeakReference<PartShape>>();

        /// <summary>Building a ball takes a while, and the same shapes are asked for every frame while snapping, so they are kept.</summary>
        internal static PartShape Remembered(PartType type, Dictionary<string, double> options, int level, Func<IReadOnlyDictionary<string, double>, int, PartShape> build)
        {
            if (level < 0 || level >= Levels) throw new ArgumentOutOfRangeException(nameof(level));
            var key = new StringBuilder(type.Id).Append(level);
            foreach (PartOption o in type.Options) key.Append(' ').Append(options[o.Key].ToString("R", CultureInfo.InvariantCulture));
            string name = key.ToString();
            lock (Recent)
            {
                PartShape shape;
                WeakReference<PartShape> used;
                if (Recent.TryGetValue(name, out shape)) return shape;
                if (_recentFaces > MostRecentFaces) Forget();
                if (!InUse.TryGetValue(name, out used) || !used.TryGetTarget(out shape))
                {
                    shape = build(options, level);
                    InUse[name] = new WeakReference<PartShape>(shape);
                }
                _recentFaces += shape.Faces.Count;
                return Recent[name] = shape;
            }
        }

        private static void Forget()
        {
            Recent.Clear();
            _recentFaces = 0;
            PartShape shape;
            foreach (string name in InUse.Where(s => !s.Value.TryGetTarget(out shape)).Select(s => s.Key).ToList()) InUse.Remove(name);
        }
    }
}
