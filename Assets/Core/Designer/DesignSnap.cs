using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>Where the player points, and what they asked for, when looking for a socket for a new part.</summary>
    public sealed class SnapAim
    {
        private readonly Vec3 _from;
        /// <summary>The way the ray goes, with length 1, or zero if only a place is given.</summary>
        private readonly Vec3 _direction;

        /// <summary>The socket of the new part to use, or null for the one that fits best.</summary>
        public readonly string Own;
        /// <summary>Extra steps to turn the part, from the way that fits best.</summary>
        public readonly int ExtraTurn;

        // How much worse a socket counts that is further away, or that looks away from the player, in shares of the distance and of its size.
        private const double DepthWeight = 0.03, HiddenWeight = 2.0;

        private SnapAim(Vec3 from, Vec3 direction, string own, int extraTurn)
        {
            _from = from;
            _direction = direction;
            Own = own;
            ExtraTurn = extraTurn;
        }

        /// <summary>Along the mouse pointer: from the eye into the scene.</summary>
        public static SnapAim Along(Vec3 eye, Vec3 direction, string own = null, int extraTurn = 0) { return new SnapAim(eye, direction.Normalized(), own, extraTurn); }

        public static SnapAim Near(Vec3 place, string own = null, int extraTurn = 0) { return new SnapAim(place, Vec3.Zero, own, extraTurn); }

        /// <summary>How far off a socket is, in metres. Infinite if it lies behind the eye.</summary>
        internal double Miss(OpenSocket socket)
        {
            Vec3 to = socket.Placement.At - _from;
            if (_direction.SqrLength == 0.0) return to.Length;
            double depth = to.Dot(_direction);
            if (depth <= 0.0) return double.PositiveInfinity;
            double away = Math.Max(0.0, socket.Placement.Z.Dot(_direction));
            return (to - _direction * depth).Length + depth * DepthWeight + away * HiddenWeight * socket.Socket.Size;
        }
    }

    /// <summary>Where a new part would go.</summary>
    public sealed class Snap
    {
        /// <summary>What to give to DesignSteps.Add. Null for the first part of a design.</summary>
        public readonly DesignJoint Joint;
        /// <summary>The options for the part, with its coupling made to fit the socket.</summary>
        public readonly IReadOnlyDictionary<string, double> Options;
        public readonly DesignPlacement Placement;
        /// <summary>Whether the part would run through another one. The player may still want it.</summary>
        public readonly bool Collides;
        /// <summary>How far the aim was from the socket, in metres.</summary>
        public readonly double Distance;

        public Snap(DesignJoint joint, IReadOnlyDictionary<string, double> options, DesignPlacement placement, bool collides, double distance)
        {
            Joint = joint;
            Options = options;
            Placement = placement;
            Collides = collides;
            Distance = distance;
        }
    }

    /// <summary>Finds the socket the player means, and the way to put a part on it. Also copies a branch to the other side.</summary>
    public static class DesignSnap
    {
        /// <summary>The best open socket for a part, or null if there is none. Options that are not given get their best value.</summary>
        public static Snap Find(Design design, string type, IReadOnlyDictionary<string, double> options, SnapAim aim)
        {
            PartType part = PartsLibrary.Find(type);
            if (part == null) throw new ArgumentException("There is no part called '" + type + "'.");
            if (design.Parts.Count == 0) return new Snap(null, part.Complete(options), DesignPlacement.Identity, false, 0.0);

            OpenSocket best = null;
            double least = double.PositiveInfinity;
            foreach (OpenSocket socket in DesignSteps.OpenSockets(design))
            {
                double miss = aim.Miss(socket);
                if (miss < least) { least = miss; best = socket; }
            }
            if (best == null) return null;

            Dictionary<string, double> fitted = part.Fitted(options, best.Socket);
            PartShape shape = part.Shape(fitted, PartsLibrary.Levels - 1);
            DesignJoint joint = BestWay(part, shape, best, aim);
            DesignPlacement place = DesignSteps.Meeting(best.Placement, best.Socket, shape.Socket(joint.Own), joint.Turn);
            return new Snap(joint, fitted, place, Collides(design, shape, place), least);
        }

        /// <summary>Of all sockets and turns, the one that keeps the part most upright, or most forward if that is what matters for it.</summary>
        private static DesignJoint BestWay(PartType part, PartShape shape, OpenSocket target, SnapAim aim)
        {
            bool sameKind = false;
            foreach (PartSocket s in shape.Sockets) sameKind |= s.Kind == target.Socket.Kind;
            DesignJoint best = null;
            double highest = double.MinValue;
            foreach (PartSocket own in shape.Sockets)
            {
                if (aim.Own != null ? own.Name != aim.Own : own.OnlyCarries || (sameKind && own.Kind != target.Socket.Kind)) continue;
                int around = PartSocket.TurnsBetween(target.Socket, own);
                for (int turn = 0; turn < around; turn++)
                {
                    double score = Score(part.Keeps, DesignSteps.Meeting(target.Placement, target.Socket, own, turn));
                    if (score <= highest + 1e-9) continue;
                    highest = score;
                    best = new DesignJoint(target.Part, target.Socket.Name, own.Name, ((turn + aim.ExtraTurn) % around + around) % around);
                }
            }
            if (best == null) throw new ArgumentException("The part " + part.Id + " has no socket called '" + aim.Own + "'.");
            return best;
        }

        private static double Score(PartKeeps keeps, DesignPlacement place)
        {
            const double Matters = 4.0;
            double forward = place.Z.Z, up = place.Y.Y;
            return place.X.X + (keeps == PartKeeps.Forward ? Matters * forward + up : Matters * up + forward);
        }

        private static bool Collides(Design design, PartShape shape, DesignPlacement place)
        {
            Dictionary<string, DesignPlacement> places = DesignSteps.Placements(design);
            foreach (DesignPart p in design.Parts)
                if (DesignSteps.Overlap(DesignSteps.ShapeOf(p), places[p.Id], shape, place)) return true;
            return false;
        }

        // ---- Filling ----

        /// <summary>
        /// The snaps for the same part on every other open joint like this one: on the same part, as wide, and looking up or
        /// down as much. With them one click puts landing decks all round a hub. Joints where the part would collide are left out.
        /// </summary>
        public static List<Snap> Alike(Design design, string type, Snap first)
        {
            var found = new List<Snap>();
            if (first == null || first.Joint == null) return found;
            List<OpenSocket> open = DesignSteps.OpenSockets(design);
            OpenSocket taken = open.Find(s => s.Part == first.Joint.Part && s.Socket.Name == first.Joint.Socket);
            PartType part = PartsLibrary.Find(type);
            PartShape shape = part.Shape(first.Options, PartsLibrary.Levels - 1);
            foreach (OpenSocket socket in open)
            {
                bool isLike = socket != taken && socket.Part == taken.Part && socket.Socket.Kind == taken.Socket.Kind
                    && Math.Abs(socket.Socket.Size - taken.Socket.Size) < 1e-6 && Math.Abs(socket.Placement.Z.Y - taken.Placement.Z.Y) < Near;
                if (!isLike) continue;
                DesignJoint joint = BestWay(part, shape, socket, SnapAim.Near(socket.Placement.At, first.Joint.Own));
                DesignPlacement place = DesignSteps.Meeting(socket.Placement, socket.Socket, shape.Socket(joint.Own), joint.Turn);
                if (!Collides(design, shape, place)) found.Add(new Snap(joint, first.Options, place, false, 0.0));
            }
            return found;
        }

        // ---- Mirroring ----

        /// <summary>
        /// Puts a copy of a part, with everything that hangs on it, on the socket on the other side: across one of the middle
        /// planes of the design if there is an open socket there, or else across one of the part it hangs on. Returns the same
        /// design if no such socket is open.
        /// </summary>
        public static Design Mirror(Design design, string id) { return Mirror(design, id, out _); }

        /// <summary>The same, and tells which new part (the value) is the copy of which part (the key).</summary>
        public static Design Mirror(Design design, string id, out IReadOnlyDictionary<string, string> copies)
        {
            copies = new Dictionary<string, string>();
            DesignPart part = design.Part(id);
            if (part == null) throw new ArgumentException("The design has no part called '" + id + "'.");
            if (part.At == null) return design;
            Dictionary<string, DesignPlacement> places = DesignSteps.Placements(design);
            DesignPlacement parent = places[part.At.Part];
            PartSocket socket = DesignSteps.ShapeOf(design.Part(part.At.Part)).Socket(part.At.Socket);
            DesignPlacement joint = parent.Of(socket.Placement);
            foreach (DesignPlacement middle in new[] { DesignPlacement.Identity, parent })
                foreach (Vec3 normal in new[] { middle.X, middle.Z, middle.Y })
                {
                    var across = new Reflection(middle.At, normal);
                    if (Geometry.Distance(across.Point(joint.At), joint.At) < socket.Size * Near) continue;   // it lies on the plane itself
                    OpenSocket target = SocketAt(DesignSteps.OpenSockets(design), across, joint, socket.Size);
                    if (target != null) return CopyBranch(design, part, target, places, across, out copies);
                }
            return design;
        }

        private const double Near = 0.05;   // how exactly two sockets must mirror each other, in socket sizes

        private static OpenSocket SocketAt(List<OpenSocket> open, Reflection across, DesignPlacement joint, double size)
        {
            foreach (OpenSocket s in open)
                if (Geometry.Distance(s.Placement.At, across.Point(joint.At)) < size * Near && s.Placement.Z.Dot(across.Direction(joint.Z)) > 1.0 - Near) return s;
            return null;
        }

        /// <summary>A mirror in space.</summary>
        private readonly struct Reflection
        {
            private readonly Vec3 _on, _normal;
            public Reflection(Vec3 on, Vec3 normal) { _on = on; _normal = normal; }
            public Vec3 Direction(Vec3 d) { return d - _normal * (2.0 * d.Dot(_normal)); }
            public Vec3 Point(Vec3 p) { return _on + Direction(p - _on); }
        }

        private static Design CopyBranch(Design design, DesignPart top, OpenSocket target, Dictionary<string, DesignPlacement> places, Reflection across, out IReadOnlyDictionary<string, string> madeCopies)
        {
            var parts = new List<DesignPart>(design.Parts);
            var copies = new Dictionary<string, string>();
            madeCopies = copies;
            int number = design.LastNumber;
            HashSet<string> branch = DesignSteps.Branch(design, top.Id);
            foreach (DesignPart p in design.Parts)
            {
                if (!branch.Contains(p.Id)) continue;
                OpenSocket on = p.Id == top.Id ? target : MirroredSocket(design, p, copies, parts, places, across);
                if (on == null) continue;   // its mirror image has no place to hang, and then neither has what hangs on it
                string id = Design.IdOf(++number);
                parts.Add(new DesignPart(id, p.Type, p.Options, ClosestWay(p, on, MirroredPlace(p, places[p.Id], across))));
                copies[p.Id] = id;
            }
            return DesignSteps.With(design, parts, number);
        }

        private static OpenSocket MirroredSocket(Design design, DesignPart p, Dictionary<string, string> copies, List<DesignPart> parts, Dictionary<string, DesignPlacement> places, Reflection across)
        {
            string copy;
            if (!copies.TryGetValue(p.At.Part, out copy)) return null;
            PartSocket socket = DesignSteps.ShapeOf(design.Part(p.At.Part)).Socket(p.At.Socket);
            List<OpenSocket> open = DesignSteps.OpenSockets(design.WithParts(parts));
            return SocketAt(open.FindAll(s => s.Part == copy), across, places[p.At.Part].Of(socket.Placement), socket.Size);
        }

        /// <summary>
        /// The place where a part looks like its own mirror image. A part itself cannot be mirrored, only turned and moved, so
        /// this uses that every part is the same on both sides of at least one of its own middle planes.
        /// </summary>
        private static DesignPlacement MirroredPlace(DesignPart part, DesignPlacement place, Reflection across)
        {
            Vec3 x = across.Direction(place.X), y = across.Direction(place.Y), z = across.Direction(place.Z), at = across.Point(place.At);
            PartShape shape = DesignSteps.ShapeOf(part);
            if (IsSymmetric(shape, new Vec3(1, 0, 0))) x = -x;
            else if (IsSymmetric(shape, new Vec3(0, 1, 0))) y = -y;
            else z = -z;
            return new DesignPlacement(x, y, z, at);
        }

        /// <summary>Whether a part is the same on both sides of the plane through its middle that this normal stands on.</summary>
        public static bool IsSymmetric(PartShape shape, Vec3 normal)
        {
            var across = new Reflection(Vec3.Zero, normal);
            var middles = new HashSet<(long, long, long)>();
            Func<Vec3, (long, long, long)> key = v => ((long)Math.Round(v.X * 100.0), (long)Math.Round(v.Y * 100.0), (long)Math.Round(v.Z * 100.0));
            foreach (PartFace f in shape.Faces) middles.Add(key(f.Centre));
            foreach (PartFace f in shape.Faces)
            {
                (long x, long y, long z) = key(across.Point(f.Centre));
                bool found = false;   // a middle can lie right between two steps of the grid
                for (long i = -1; i <= 1 && !found; i++)
                    for (long j = -1; j <= 1 && !found; j++)
                        for (long k = -1; k <= 1 && !found; k++) found = middles.Contains((x + i, y + j, z + k));
                if (!found) return false;
            }
            return true;
        }

        /// <summary>The joint on a socket that puts a part closest to a wanted place.</summary>
        private static DesignJoint ClosestWay(DesignPart part, OpenSocket target, DesignPlacement wanted)
        {
            DesignJoint best = null;
            double least = double.PositiveInfinity;
            foreach (PartSocket own in DesignSteps.ShapeOf(part).Sockets)
                for (int turn = 0; turn < PartSocket.TurnsBetween(target.Socket, own); turn++)
                {
                    DesignPlacement place = DesignSteps.Meeting(target.Placement, target.Socket, own, turn);
                    double miss = Geometry.Distance(place.At, wanted.At) + own.Size * (3.0 - place.Alignment(wanted));
                    if (miss < least - 1e-9) { least = miss; best = new DesignJoint(target.Part, target.Socket.Name, own.Name, turn); }
                }
            return best;
        }
    }
}
