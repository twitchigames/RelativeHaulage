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

    /// <summary>The sections that the parts are sorted in.</summary>
    public static class PartGroups
    {
        public const string Structure = "Structure", Habitation = "Habitation", Industry = "Industry", ShipModules = "Ship modules", Engines = "Engines", Details = "Details";
        public static readonly IReadOnlyList<string> All = new[] { Structure, Habitation, Industry, ShipModules, Engines, Details };
    }

    /// <summary>A kind of part in the library.</summary>
    public sealed class PartType
    {
        public readonly string Id, Name, Group;
        public readonly IReadOnlyList<PartOption> Options;
        public readonly PartKeeps Keeps;
        /// <summary>The option that holds the full width of the part's couplings, and the kind of coupling it is for.</summary>
        public readonly string FitOption;
        /// <summary>A detail stands anywhere on a surface and has no sockets.</summary>
        public readonly bool IsDetail;
        public readonly SocketKind FitKind;
        private readonly Func<IReadOnlyDictionary<string, double>, int, PartShape> _build;

        internal PartType(string id, string name, string group, string fitOption, SocketKind fitKind, PartKeeps keeps, bool isDetail,
                          Func<IReadOnlyDictionary<string, double>, int, PartShape> build, params PartOption[] options)
        {
            Id = id;
            Name = name;
            Group = group;
            FitOption = fitOption;
            FitKind = fitKind;
            Keeps = keeps;
            IsDetail = isDetail;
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
        internal const string JointKey = "joint";
        /// <summary>The options for what tiles a part has and how fine they are.</summary>
        public const string TilingKey = "tiling", PlatesKey = "plates";

        /// <summary>Every part, in the order of the sections and as it is shown.</summary>
        public static readonly IReadOnlyList<PartType> All = new[]
        {
            CatalogueStructure.Types, CatalogueHabitation.Types, CatalogueIndustry.Types, CatalogueShipModules.Types, CatalogueEngines.Types, CatalogueDetails.Types
        }.SelectMany(types => types).ToArray();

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
