using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>A socket of a placed part, as it lies in the design.</summary>
    public sealed class OpenSocket
    {
        public readonly string Part;
        public readonly PartSocket Socket;
        /// <summary>At is the middle of the socket, Z points out of the part and Y is the socket's up.</summary>
        public readonly DesignPlacement Placement;

        public OpenSocket(string part, PartSocket socket, DesignPlacement placement) { Part = part; Socket = socket; Placement = placement; }
    }

    /// <summary>One part of a design with its shape and its place, ready to be drawn.</summary>
    public sealed class PlacedPart
    {
        public readonly DesignPart Part;
        public readonly PartShape Shape;
        public readonly DesignPlacement Placement;
        /// <summary>
        /// The faces of the shape, in the part's own axes, without the ones that nobody can see because a joint covers them.
        /// The owner of a side is an index in this list.
        /// </summary>
        public readonly IReadOnlyList<PartFace> Faces;
        /// <summary>The number of this part's first pad. Pads are numbered through the whole design, from 1.</summary>
        public readonly int FirstPad;
        /// <summary>
        /// The id of the turning part that carries this one round, or null. That is so for what stands on the surface of a ring
        /// or a cylinder, and for all that hangs on it. A part on a joint of a ring stands still.
        /// </summary>
        public readonly string RidesOn;

        public PlacedPart(DesignPart part, PartShape shape, DesignPlacement placement, IReadOnlyList<PartFace> faces, int firstPad, string ridesOn = null)
        {
            RidesOn = ridesOn;
            Part = part;
            Shape = shape;
            Placement = placement;
            Faces = faces;
            FirstPad = firstPad;
        }

        /// <summary>The name of the part's node in a model: its id, after ROT_Y_ and the like if it turns, which is how the game finds moving parts.</summary>
        public string NodeName { get { return Shape.Turns == null ? Part.Id : "ROT_" + Shape.Turns + "_" + Part.Id; } }

        /// <summary>The name of the node for one of the pads, in the form that the game looks for.</summary>
        public string PadName(int index) { return "SOCKET_pad_" + (FirstPad + index); }
    }

    /// <summary>The axes along which the player moves and turns a part: its own, or those of the whole design.</summary>
    public enum AdjustAxes { Part, Design }

    /// <summary>The steps that make one design out of another, and the questions about one. Nothing here changes a design.</summary>
    public static class DesignSteps
    {
        // Blocks are made a little smaller, so that parts that only touch do not count as overlapping.
        private const double BlockShare = 0.94;

        /// <summary>A design with more parts is refused, because nobody could fly near it.</summary>
        public const int MostParts = 1000;
        // Old files stay good if the shape of a part gets a little smaller some day, so only a part that is far beyond the limit is refused.
        private const double LostShare = 2.0;
        /// <summary>The number of steps in a full turn for a part that stands on a surface.</summary>
        public const int SpotTurns = 24;

        /// <summary>What is wrong with a design, to show to the player, or null.</summary>
        public static string ProblemWith(Design design)
        {
            if (design.Parts.Count > MostParts) return "This design has more than " + MostParts + " parts.";
            var shapes = new Dictionary<string, PartShape>();
            var taken = new HashSet<(string, string)>();
            foreach (DesignPart p in design.Parts)
            {
                PartType type = PartsLibrary.Find(p.Type);
                if (type == null) return "This game has no part called '" + p.Type + "'.";
                if (shapes.ContainsKey(p.Id)) return "There are two parts called " + p.Id + ".";
                PartShape shape = type.Shape(p.Options, PartsLibrary.Levels - 1);
                if ((p.At == null) != (shapes.Count == 0)) return "Part " + p.Id + (p.At == null ? " hangs on nothing." : " comes before the part it hangs on.");
                if (p.At == null && type.IsDetail) return "A design cannot start with " + type.Name + ". It stands on another part.";
                if (p.At != null)
                {
                    PartShape parent;
                    if (p.At.Part == null || !shapes.TryGetValue(p.At.Part, out parent)) return "Part " + p.Id + " hangs on a part that is not there.";
                    bool onSpot = p.At.Spot != null;
                    if (type.IsDetail ? !onSpot || p.At.Own != null : shape.Socket(p.At.Own) == null) return "Part " + p.Id + " has no such joint.";
                    if (!onSpot && parent.Socket(p.At.Socket) == null) return "Part " + p.Id + " hangs on a joint that is not there.";
                    if (!onSpot && !taken.Add((p.At.Part, p.At.Socket))) return "Two parts hang on the same joint at " + p.Id + ".";
                    if (p.At.Shift != null && !(p.At.Shift.Move.Length <= MoveLimit(shape, parent) * LostShare)) return "Part " + p.Id + " lies too far away from its joint.";
                    if (!type.IsDetail) taken.Add((p.Id, p.At.Own));
                }
                shapes[p.Id] = shape;
            }
            return null;
        }

        // ---- Changing ----

        /// <summary>Adds a part on an open socket. The first part of a design takes no joint. The new part is the last one in the list.</summary>
        public static Design Add(Design design, string type, IReadOnlyDictionary<string, double> options, DesignJoint at)
        {
            int number = design.LastNumber + 1;
            return Checked(With(design, new List<DesignPart>(design.Parts) { new DesignPart(Design.IdOf(number), type, options, at) }, number));
        }

        /// <summary>Takes a part away, with everything that hangs on it.</summary>
        public static Design Remove(Design design, string id)
        {
            HashSet<string> gone = Branch(design, id);
            return With(design, Where(design, p => !gone.Contains(p.Id)), design.LastNumber);
        }

        /// <summary>Gives a part other options. What hangs on it stays on the same sockets, or on its place on the surface, and moves along.</summary>
        public static Design Change(Design design, string id, IReadOnlyDictionary<string, double> options)
        {
            DesignPart old = Existing(design, id), changed = new DesignPart(old.Id, old.Type, WithSameJoint(design, old, options), old.At);
            PartShape before = ShapeOf(old, 0), after = ShapeOf(changed, 0);
            var parts = new List<DesignPart>();
            foreach (DesignPart p in design.Parts)
            {
                bool standsOnIt = p.At != null && p.At.Part == id && p.At.Spot != null;
                parts.Add(p.Id == id ? changed : standsOnIt ? p.WithJoint(p.At.WithSpot(p.At.Spot.Moved(before, after))) : p);
            }
            return Checked(WithinLimits(design.WithParts(parts)));
        }

        /// <summary>A joint that nobody chose grows with the part, but not while something is on it, because the two would no longer fit.</summary>
        private static IReadOnlyDictionary<string, double> WithSameJoint(Design design, DesignPart part, IReadOnlyDictionary<string, double> options)
        {
            double joint;
            if (options.ContainsKey(PartsLibrary.JointKey) || !PartsLibrary.Find(part.Type).Complete(part.Options).TryGetValue(PartsLibrary.JointKey, out joint)) return options;
            bool isUsed = part.At != null && part.At.Own != null;
            foreach (DesignPart p in design.Parts) isUsed |= p.At != null && p.At.Part == part.Id && p.At.Socket != null;
            if (!isUsed) return options;
            var kept = new Dictionary<string, double>();
            foreach (KeyValuePair<string, double> o in options) kept[o.Key] = o.Value;
            kept[PartsLibrary.JointKey] = joint;
            return kept;
        }

        /// <summary>Turns a part round its joint by a number of steps, with everything that hangs on it.</summary>
        public static Design Turn(Design design, string id, int steps)
        {
            DesignPart part = Existing(design, id);
            if (part.At == null) return design;
            int around = part.At.Spot != null ? SpotTurns
                : PartSocket.TurnsBetween(ShapeOf(Existing(design, part.At.Part)).Socket(part.At.Socket), ShapeOf(part).Socket(part.At.Own));
            return WithJoint(design, id, part.At.WithTurn(InRange(part.At.Turn + steps, around)));
        }

        private static Design WithJoint(Design design, string id, DesignJoint at)
        {
            var parts = new List<DesignPart>();
            foreach (DesignPart p in design.Parts) parts.Add(p.Id == id ? p.WithJoint(at) : p);
            return Checked(design.WithParts(parts));
        }

        // ---- Moving and turning freely ----

        /// <summary>
        /// Moves and turns a part away from where its joint puts it, with everything that hangs on it. This replaces an earlier
        /// adjustment. Move and turn are in the axes that the part would have without it, and the turn goes round the middle of
        /// the part. A move that is too long is cut off at MoveLimit. No move and no turn clears it.
        /// </summary>
        public static Design Adjust(Design design, string id, Vec3 move, DesignTurn turn)
        {
            DesignPart part = Adjustable(design, id);
            return WithJoint(design, id, part.At.WithShift(new DesignShift(move, turn).Within(MoveLimit(design, id))));
        }

        /// <summary>Puts a part back where its joint puts it.</summary>
        public static Design ClearAdjustment(Design design, string id) { return WithJoint(design, id, Adjustable(design, id).At.WithShift(null)); }

        /// <summary>
        /// Moves a part a bit further, along the axes of the whole design or along the part's own axes as they are now. While the
        /// player drags, give the design from before the drag and the whole distance each time.
        /// </summary>
        public static Design MoveBy(Design design, string id, Vec3 move, AdjustAxes axes)
        {
            Adjustable(design, id);
            DesignPlacement now = Placements(design)[id];
            Vec3 at = now.At + (axes == AdjustAxes.Part ? now.Direction(move) : move);
            return PutAt(design, id, new DesignPlacement(now.X, now.Y, now.Z, at));
        }

        /// <summary>Turns a part a bit further round its middle, anticlockwise seen from the side that the axis points to. See MoveBy for the axes and for dragging.</summary>
        public static Design TurnBy(Design design, string id, Vec3 axis, double radians, AdjustAxes axes)
        {
            DesignPart part = Adjustable(design, id);
            DesignPlacement now = Placements(design)[id];
            DesignTurn turn = DesignTurn.About(axes == AdjustAxes.Part ? now.Direction(axis) : axis, radians);
            Vec3 x = turn.Direction(now.X), y = turn.Direction(now.Y), z = turn.Direction(now.Z), centre = ShapeOf(part).Centre;
            Vec3 at = now.Point(centre) - new DesignPlacement(x, y, z, Vec3.Zero).Direction(centre);
            return PutAt(design, id, new DesignPlacement(x, y, z, at));
        }

        /// <summary>The middle of a part in the design, round which it turns.</summary>
        public static Vec3 CentreOf(Design design, string id) { return Placements(design)[id].Point(ShapeOf(Existing(design, id)).Centre); }

        /// <summary>How far a part can be moved away from its joint, in metres: as far as it and the part it hangs on reach together.</summary>
        public static double MoveLimit(Design design, string id)
        {
            DesignPart part = Adjustable(design, id);
            return MoveLimit(ShapeOf(part), ShapeOf(design.Part(part.At.Part)));
        }

        private static double MoveLimit(PartShape shape, PartShape parent) { return 2.0 * (shape.Reach + parent.Reach); }

        /// <summary>Adjusts a part so that it lies at a place in the design, or as close to it as it can be moved.</summary>
        internal static Design PutAt(Design design, string id, DesignPlacement wanted)
        {
            DesignPart part = design.Part(id);
            DesignShift shift = DesignShift.Between(Natural(part, Placements(design)[id]), wanted, ShapeOf(part).Centre);
            return Adjust(design, id, shift.Move, shift.Turn);
        }

        /// <summary>Where a part that lies at a place would lie without its adjustment.</summary>
        internal static DesignPlacement Natural(DesignPart part, DesignPlacement place)
        {
            return part.At == null || part.At.Shift == null ? place : part.At.Shift.Undone(place, ShapeOf(part).Centre);
        }

        private static DesignPart Adjustable(Design design, string id)
        {
            DesignPart part = Existing(design, id);
            if (part.At == null) throw new ArgumentException("The first part of a design stands in the middle and cannot be moved or turned.");
            return part;
        }

        /// <summary>A part that got smaller, or whose parent did, may be too far away now.</summary>
        private static Design WithinLimits(Design design)
        {
            var parts = new List<DesignPart>();
            foreach (DesignPart p in design.Parts) parts.Add(p.At == null || p.At.Shift == null ? p : p.WithJoint(p.At.WithShift(p.At.Shift.Within(MoveLimit(design, p.Id)))));
            return design.WithParts(parts);
        }

        /// <summary>The same turn as a number from 0 up to a full turn.</summary>
        internal static int InRange(int turn, int around) { return (turn % around + around) % around; }

        internal static Design With(Design design, List<DesignPart> parts, int lastNumber) { return new Design(design.Name, design.Kind, parts, design.Paint, lastNumber); }

        private static Design Checked(Design design)
        {
            string problem = ProblemWith(design);
            if (problem != null) throw new ArgumentException(problem);
            return design;
        }

        private static DesignPart Existing(Design design, string id)
        {
            DesignPart part = design.Part(id);
            if (part == null) throw new ArgumentException("The design has no part called '" + id + "'.");
            return part;
        }

        private static List<DesignPart> Where(Design design, Func<DesignPart, bool> wanted)
        {
            var parts = new List<DesignPart>();
            foreach (DesignPart p in design.Parts) if (wanted(p)) parts.Add(p);
            return parts;
        }

        /// <summary>A part and everything that hangs on it.</summary>
        public static HashSet<string> Branch(Design design, string id)
        {
            Existing(design, id);
            var branch = new HashSet<string> { id };
            foreach (DesignPart p in design.Parts) if (p.At != null && branch.Contains(p.At.Part)) branch.Add(p.Id);
            return branch;
        }

        // ---- Where everything is ----

        internal static PartShape ShapeOf(DesignPart part, int level = PartsLibrary.Levels - 1) { return PartsLibrary.Find(part.Type).Shape(part.Options, level); }

        /// <summary>The place of every part, by its id.</summary>
        public static Dictionary<string, DesignPlacement> Placements(Design design)
        {
            var places = new Dictionary<string, DesignPlacement>();
            var parts = new Dictionary<string, DesignPart>();
            foreach (DesignPart p in design.Parts)
            {
                parts[p.Id] = p;
                if (p.At == null) { places[p.Id] = DesignPlacement.Identity; continue; }
                PartShape shape = ShapeOf(p);
                DesignPlacement place = AtJoint(p.At, places[p.At.Part], ShapeOf(parts[p.At.Part]), shape);
                places[p.Id] = p.At.Shift == null ? place : p.At.Shift.On(place, shape.Centre);
            }
            return places;
        }

        private static DesignPlacement AtJoint(DesignJoint at, DesignPlacement parent, PartShape parentShape, PartShape shape)
        {
            if (at.Spot != null) return Standing(parent.Of(at.Spot.Placement), shape.Socket(at.Own), at.Turn);
            PartSocket socket = parentShape.Socket(at.Socket);
            return Meeting(parent.Of(socket.Placement), socket, shape.Socket(at.Own), at.Turn);
        }

        private static readonly DesignPlacement FaceToFace = new DesignPlacement(new Vec3(-1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, -1), Vec3.Zero);

        /// <summary>The place of a part that stands on a surface at target. A detail stands on its own origin (own is null), any other part on its socket own.</summary>
        internal static DesignPlacement Standing(DesignPlacement target, PartSocket own, int turn)
        {
            DesignPlacement turned = target.Of(DesignPlacement.TurnedRoundZ(2.0 * Math.PI * turn / SpotTurns));
            return own == null ? turned : turned.Of(FaceToFace).Of(own.Placement.Inverse());
        }

        /// <summary>The place of a part whose socket own sits on a socket that lies at target, face to face.</summary>
        internal static DesignPlacement Meeting(DesignPlacement target, PartSocket socket, PartSocket own, int turn)
        {
            double angle = 2.0 * Math.PI * turn / PartSocket.TurnsBetween(socket, own);
            return target.Of(DesignPlacement.TurnedRoundZ(angle)).Of(FaceToFace).Of(own.Placement.Inverse());
        }

        /// <summary>Every socket that nothing hangs on yet. A socket stays taken if its part was moved away from it.</summary>
        public static List<OpenSocket> OpenSockets(Design design)
        {
            HashSet<(string, string)> taken = TakenSockets(design);
            Dictionary<string, DesignPlacement> places = Placements(design);
            var open = new List<OpenSocket>();
            foreach (DesignPart p in design.Parts)
                foreach (PartSocket s in ShapeOf(p).Sockets)
                    if (!taken.Contains((p.Id, s.Name))) open.Add(new OpenSocket(p.Id, s, places[p.Id].Of(s.Placement)));
            return open;
        }

        private static HashSet<(string, string)> TakenSockets(Design design)
        {
            var taken = new HashSet<(string, string)>();
            foreach (DesignPart p in design.Parts)
                if (p.At != null) { taken.Add((p.At.Part, p.At.Socket)); taken.Add((p.Id, p.At.Own)); }   // a spot has no socket, and null is no name
            return taken;
        }

        // ---- What to draw ----

        /// <summary>Every part with its faces and its place, at a level of detail. This is what a screen or a model file is made from.</summary>
        public static List<PlacedPart> Build(Design design, int level)
        {
            Dictionary<string, DesignPlacement> places = Placements(design);
            HashSet<(string, string)> covered = CoveredSockets(design, places, level);
            var turning = new HashSet<string>();
            var built = new List<PlacedPart>();
            var rides = new Dictionary<string, string>();
            int pad = 1;
            foreach (DesignPart p in design.Parts)
            {
                PartShape shape = ShapeOf(p, level);
                rides[p.Id] = p.At == null ? null : rides[p.At.Part] ?? (p.At.Spot != null && turning.Contains(p.At.Part) ? p.At.Part : null);
                if (shape.Turns != null) turning.Add(p.Id);
                built.Add(new PlacedPart(p, shape, places[p.Id], Without(shape.Faces, s => covered.Contains((p.Id, s))), pad, rides[p.Id]));
                pad += shape.Pads.Count;
            }
            return built;
        }

        /// <summary>Two parts that meet would have two faces in the same place. A face goes if the other one covers all of it. Both stay if the part was moved or turned, so that no hole shows.</summary>
        private static HashSet<(string, string)> CoveredSockets(Design design, Dictionary<string, DesignPlacement> places, int level)
        {
            var covered = new HashSet<(string, string)>();
            foreach (DesignPart p in design.Parts)
            {
                if (p.At == null || p.At.Spot != null || p.At.Shift != null) continue;
                PartFace own = FaceOn(ShapeOf(p, level), p.At.Own), other = FaceOn(ShapeOf(design.Part(p.At.Part), level), p.At.Socket);
                Vec3[] a = Placed(own, places[p.Id]), b = Placed(other, places[p.At.Part]);
                double tolerance = 1e-6 * (a[0] - a[1]).Length;
                if (PartsOutline.Contains(b, a, tolerance)) covered.Add((p.Id, p.At.Own));
                if (PartsOutline.Contains(a, b, tolerance)) covered.Add((p.At.Part, p.At.Socket));
            }
            return covered;
        }

        private static PartFace FaceOn(PartShape shape, string socket)
        {
            foreach (PartFace f in shape.Faces) if (f.Socket == socket) return f;
            throw new InvalidOperationException("The socket " + socket + " has no face.");
        }

        private static Vec3[] Placed(PartFace face, DesignPlacement place)
        {
            var corners = new Vec3[face.Corners.Length];
            for (int i = 0; i < corners.Length; i++) corners[i] = place.Point(face.Corners[i]);
            return corners;
        }

        private static IReadOnlyList<PartFace> Without(IReadOnlyList<PartFace> faces, Func<string, bool> isCovered)
        {
            var kept = new List<PartFace>();
            var newIndex = new int[faces.Count];
            for (int i = 0; i < faces.Count; i++)
            {
                PartFace f = faces[i];
                if (f.Socket != null && isCovered(f.Socket)) { newIndex[i] = -1; continue; }
                newIndex[i] = kept.Count;
                kept.Add(f.Owner < 0 ? f : new PartFace(f.Corners, f.Material, f.Role, newIndex[f.Owner], f.Socket));
            }
            return kept;
        }

        // ---- Collisions ----

        /// <summary>The pairs of parts that run through each other, judged by simple blocks and not by every face. A part may run into the surface it stands on.</summary>
        public static List<(string, string)> Overlaps(Design design)
        {
            Dictionary<string, DesignPlacement> places = Placements(design);
            var pairs = new List<(string, string)>();
            for (int i = 0; i < design.Parts.Count; i++)
                for (int j = i + 1; j < design.Parts.Count; j++)
                {
                    DesignPart a = design.Parts[i], b = design.Parts[j];
                    bool standsOnIt = b.At.Spot != null && b.At.Part == a.Id;
                    if (!standsOnIt && Overlap(ShapeOf(a), places[a.Id], ShapeOf(b), places[b.Id])) pairs.Add((a.Id, b.Id));
                }
            return pairs;
        }

        public static bool Overlap(PartShape a, DesignPlacement placeA, PartShape b, DesignPlacement placeB)
        {
            if (Geometry.Distance(placeA.At, placeB.At) > a.Reach + b.Reach) return false;
            foreach (PartBlock p in a.Blocks)
                foreach (PartBlock q in b.Blocks)
                    if (Overlap(p, placeA.Of(p.Place), q, placeB.Of(q.Place))) return true;
            return false;
        }

        /// <summary>Whether a part lies in the way of a look from the eye to a place. A part that the eye is inside of does not count.</summary>
        internal static bool Hides(PartShape shape, DesignPlacement place, Vec3 eye, Vec3 target)
        {
            foreach (PartBlock block in shape.Blocks)
            {
                DesignPlacement inside = place.Of(block.Place).Inverse();
                Vec3 from = inside.Point(eye), way = inside.Point(target) - from, half = block.Half * BlockShare;
                double enter, leave;
                if (block.IsBall ? CutsBall(from, way, half.X, out enter, out leave) : CutsBox(from, way, half, out enter, out leave))
                    if (enter > 0.0 && enter < 1.0) return true;
            }
            return false;
        }

        private static bool CutsBall(Vec3 from, Vec3 way, double radius, out double enter, out double leave)
        {
            double a = way.SqrLength, b = from.Dot(way), under = b * b - a * (from.SqrLength - radius * radius), root = Math.Sqrt(Math.Max(0.0, under));
            enter = (-b - root) / a;
            leave = (-b + root) / a;
            return under > 0.0;
        }

        private static bool CutsBox(Vec3 from, Vec3 way, Vec3 half, out double enter, out double leave)
        {
            enter = double.NegativeInfinity;
            leave = double.PositiveInfinity;
            foreach ((double p, double d, double h) in new[] { (from.X, way.X, half.X), (from.Y, way.Y, half.Y), (from.Z, way.Z, half.Z) })
            {
                if (Math.Abs(d) < 1e-12) { if (Math.Abs(p) > h) return false; continue; }
                double a = (-h - p) / d, b = (h - p) / d;
                enter = Math.Max(enter, Math.Min(a, b));
                leave = Math.Min(leave, Math.Max(a, b));
            }
            return enter < leave;
        }

        /// <summary>Whether two blocks overlap. The places are those of the blocks themselves.</summary>
        private static bool Overlap(PartBlock p, DesignPlacement placeP, PartBlock q, DesignPlacement placeQ)
        {
            if (p.IsBall && !q.IsBall) return Overlap(q, placeQ, p, placeP);
            Vec3 half = p.Half * BlockShare, other = q.Half * BlockShare, apart = placeQ.At - placeP.At;
            if (p.IsBall) return apart.Length < half.X + other.X;
            var local = new Vec3(apart.Dot(placeP.X), apart.Dot(placeP.Y), apart.Dot(placeP.Z));
            if (q.IsBall)
            {
                double x = Math.Max(0.0, Math.Abs(local.X) - half.X), y = Math.Max(0.0, Math.Abs(local.Y) - half.Y), z = Math.Max(0.0, Math.Abs(local.Z) - half.Z);
                return new Vec3(x, y, z).Length < other.X;
            }
            // Two boxes are apart if there is a direction in which their shadows are apart.
            var mine = new[] { placeP.X, placeP.Y, placeP.Z };
            var theirs = new[] { placeQ.X, placeQ.Y, placeQ.Z };
            var directions = new List<Vec3>(mine);
            directions.AddRange(theirs);
            foreach (Vec3 u in mine) foreach (Vec3 v in theirs) directions.Add(Geometry.Cross(u, v));
            foreach (Vec3 d in directions)
                if (d.SqrLength > 1e-9 && Math.Abs(apart.Dot(d)) >= Shadow(half, mine, d) + Shadow(other, theirs, d)) return false;
            return true;
        }

        private static double Shadow(Vec3 half, Vec3[] axes, Vec3 d)
        {
            return half.X * Math.Abs(axes[0].Dot(d)) + half.Y * Math.Abs(axes[1].Dot(d)) + half.Z * Math.Abs(axes[2].Dot(d));
        }
    }
}
