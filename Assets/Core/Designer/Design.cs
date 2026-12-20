using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    public enum DesignKind { Station, Ship }

    /// <summary>
    /// How a part hangs on another one. Either its own socket Own sits on the socket Socket of the part Part, or it stands
    /// anywhere on the surface of that part, at Spot.
    /// </summary>
    public sealed class DesignJoint
    {
        public readonly string Part;
        /// <summary>The socket it sits on, or null if it stands on a spot.</summary>
        public readonly string Socket;
        /// <summary>The place on the surface, or null if it sits on a socket.</summary>
        public readonly DesignSpot Spot;
        /// <summary>The socket of the part itself. Details have none, because they always stand on their foot.</summary>
        public readonly string Own;
        /// <summary>How many steps the part is turned round the joint. The sockets decide how big one step is.</summary>
        public readonly int Turn;
        /// <summary>How the player moved and turned the part from there, or null.</summary>
        public readonly DesignShift Shift;

        private DesignJoint(string part, string socket, DesignSpot spot, string own, int turn, DesignShift shift)
        {
            Part = part;
            Socket = socket;
            Spot = spot;
            Own = own;
            Turn = turn;
            Shift = shift != null && shift.IsNone ? null : shift;
        }

        public DesignJoint(string part, string socket, string own, int turn = 0) : this(part, socket, null, own, turn, null) { }

        public DesignJoint(string part, DesignSpot spot, string own = null, int turn = 0) : this(part, null, spot, own, turn, null) { }

        public DesignJoint WithTurn(int turn) { return new DesignJoint(Part, Socket, Spot, Own, turn, Shift); }
        public DesignJoint WithSpot(DesignSpot spot) { return new DesignJoint(Part, null, spot, Own, Turn, Shift); }
        public DesignJoint WithShift(DesignShift shift) { return new DesignJoint(Part, Socket, Spot, Own, Turn, shift); }
    }

    /// <summary>One part of a design.</summary>
    public sealed class DesignPart
    {
        /// <summary>p1, p2 and so on. A part keeps its id for good, because paint is saved under it.</summary>
        public readonly string Id;
        /// <summary>The kind of part, as the id of a <see cref="PartType"/>.</summary>
        public readonly string Type;
        /// <summary>Sizes and counts by the key of the option. What is missing has its starting value.</summary>
        public readonly IReadOnlyDictionary<string, double> Options;
        /// <summary>What it hangs on, or null for the first part, which stands in the middle.</summary>
        public readonly DesignJoint At;

        // The shapes at each level, once somebody asked for them. They are kept here, so that a part in use never gets another one.
        private readonly PartShape[] _shapes;

        /// <summary>The shape at a level of detail. The same object every time, also after the part was moved.</summary>
        internal PartShape Shape(int level) { return _shapes[level] ?? (_shapes[level] = PartsLibrary.Find(Type).Shape(Options, level)); }

        internal DesignPart WithJoint(DesignJoint at) { return new DesignPart(Id, Type, Options, at, _shapes); }

        public DesignPart(string id, string type, IReadOnlyDictionary<string, double> options, DesignJoint at) : this(id, type, options, at, new PartShape[PartsLibrary.Levels]) { }

        private DesignPart(string id, string type, IReadOnlyDictionary<string, double> options, DesignJoint at, PartShape[] shapes)
        {
            _shapes = shapes;
            Id = id;
            Type = type;
            Options = options ?? new Dictionary<string, double>();
            At = at;
        }
    }

    /// <summary>
    /// A station or a ship, as parts that hang on each other. It is never changed: every step gives a new design, so undo is a
    /// list of designs. A part always comes after the part it hangs on. The steps themselves are in <see cref="DesignSteps"/>.
    /// </summary>
    public sealed class Design
    {
        public readonly string Name;
        public readonly DesignKind Kind;
        public readonly IReadOnlyList<DesignPart> Parts;
        /// <summary>The paint, in the plain form that <see cref="Json"/> reads and writes. A design only carries it along.</summary>
        public readonly IDictionary<string, object> Paint;
        /// <summary>The highest number ever given to a part, so that a new part never gets the paint of one that was removed.</summary>
        public readonly int LastNumber;
        /// <summary>The decals, from the lowest to the one on top. The steps for them are in <see cref="DecalSteps"/>.</summary>
        public readonly IReadOnlyList<Decal> Decals;

        public Design(string name, DesignKind kind, IReadOnlyList<DesignPart> parts = null, IDictionary<string, object> paint = null, int lastNumber = 0, IReadOnlyList<Decal> decals = null)
        {
            Name = name;
            Kind = kind;
            Parts = parts ?? new DesignPart[0];
            Paint = paint ?? new Dictionary<string, object>();
            LastNumber = lastNumber;
            Decals = decals ?? new Decal[0];
            foreach (DesignPart p in Parts) LastNumber = Math.Max(LastNumber, NumberOf(p.Id));
        }

        public Design WithParts(IReadOnlyList<DesignPart> parts) { return new Design(Name, Kind, parts, Paint, LastNumber, Decals); }
        public Design WithPaint(IDictionary<string, object> paint) { return new Design(Name, Kind, Parts, paint, LastNumber, Decals); }
        public Design WithName(string name) { return new Design(name, Kind, Parts, Paint, LastNumber, Decals); }
        public Design WithDecals(IReadOnlyList<Decal> decals) { return new Design(Name, Kind, Parts, Paint, LastNumber, decals); }

        /// <summary>The part with this id, or null.</summary>
        public DesignPart Part(string id)
        {
            foreach (DesignPart p in Parts) if (p.Id == id) return p;
            return null;
        }

        public static string IdOf(int number) { return "p" + number; }

        private static int NumberOf(string id)
        {
            int number;
            return id != null && id.Length > 1 && id[0] == 'p' && int.TryParse(id.Substring(1), out number) ? number : 0;
        }
    }
}
