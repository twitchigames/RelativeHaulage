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

        /// <summary>Whether a part lies between the eye and a socket. Only a ray has an eye.</summary>
        internal bool IsHiddenBy(PartShape shape, DesignPlacement place, OpenSocket socket) { return _direction.SqrLength > 0.0 && DesignSteps.Hides(shape, place, _from, socket.Placement.At); }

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
            if (part.IsDetail || design.Parts.Count >= DesignSteps.MostParts) return null;   // details go on a surface, see DesignDetail
            if (design.Parts.Count == 0) return new Snap(null, part.Complete(options), DesignPlacement.Identity, false, 0.0);

            double least;
            OpenSocket best = InSight(design, aim, out least);
            if (best == null) return null;

            Dictionary<string, double> fitted = part.Fitted(options, best.Socket);
            PartShape shape = part.Shape(fitted, PartsLibrary.Levels - 1);
            DesignJoint joint = BestWay(part, shape, best, aim);
            DesignPlacement place = DesignSteps.Meeting(best.Placement, best.Socket, shape.Socket(joint.Own), joint.Turn);
            return new Snap(joint, fitted, place, Collides(design, DesignSteps.Placements(design), shape, place), least);
        }

        /// <summary>The socket that the aim misses by the least, of those that no other part hides.</summary>
        private static OpenSocket InSight(Design design, SnapAim aim, out double least)
        {
            var byMiss = new List<(double miss, OpenSocket socket)>();
            foreach (OpenSocket socket in DesignSteps.OpenSockets(design))
            {
                double miss = aim.Miss(socket);
                if (miss < double.PositiveInfinity) byMiss.Add((miss, socket));
            }
            byMiss.Sort((a, b) => a.miss.CompareTo(b.miss));
            Dictionary<string, DesignPlacement> places = DesignSteps.Placements(design);
            foreach ((double miss, OpenSocket socket) in byMiss)
            {
                bool hidden = false;
                foreach (DesignPart p in design.Parts) hidden = hidden || (p.Id != socket.Part && aim.IsHiddenBy(DesignSteps.ShapeOf(p), places[p.Id], socket));
                if (!hidden) { least = miss; return socket; }
            }
            least = double.PositiveInfinity;
            return null;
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
                    best = new DesignJoint(target.Part, target.Socket.Name, own.Name, DesignSteps.InRange(turn + aim.ExtraTurn, around));
                }
            }
            if (best == null) throw new ArgumentException("The part " + part.Id + " has no socket called '" + aim.Own + "'.");
            return best;
        }

        internal static double Score(PartKeeps keeps, DesignPlacement place)
        {
            const double Matters = 4.0;
            double forward = place.Z.Z, up = place.Y.Y;
            return place.X.X + (keeps == PartKeeps.Forward ? Matters * forward + up : Matters * up + forward);
        }

        /// <summary>Whether a new part would run through one that is there. standsOn is the part it stands on, which does not count.</summary>
        internal static bool Collides(Design design, Dictionary<string, DesignPlacement> places, PartShape shape, DesignPlacement place, string standsOn = null)
        {
            foreach (DesignPart p in design.Parts)
                if (p.Id != standsOn && DesignSteps.Overlap(DesignSteps.ShapeOf(p), places[p.Id], shape, place)) return true;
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
            if (first == null || first.Joint == null || first.Joint.Spot != null) return found;   // DesignDetail.Fill does that for surfaces
            List<OpenSocket> open = DesignSteps.OpenSockets(design);
            OpenSocket taken = open.Find(s => s.Part == first.Joint.Part && s.Socket.Name == first.Joint.Socket);
            PartType part = PartsLibrary.Find(type);
            PartShape shape = part.Shape(first.Options, PartsLibrary.Levels - 1);
            Dictionary<string, DesignPlacement> places = DesignSteps.Placements(design);
            foreach (OpenSocket socket in open)
            {
                bool isLike = socket != taken && socket.Part == taken.Part && socket.Socket.Kind == taken.Socket.Kind
                    && Math.Abs(socket.Socket.Size - taken.Socket.Size) < 1e-6 && Math.Abs(socket.Placement.Z.Y - taken.Placement.Z.Y) < Near;
                if (!isLike) continue;
                DesignJoint joint = BestWay(part, shape, socket, SnapAim.Near(socket.Placement.At, first.Joint.Own)).WithShift(first.Joint.Shift);
                DesignPlacement place = DesignSteps.Meeting(socket.Placement, socket.Socket, shape.Socket(joint.Own), joint.Turn);
                if (joint.Shift != null) place = joint.Shift.On(place, shape.Centre);
                if (!Collides(design, places, shape, place)) found.Add(new Snap(joint, first.Options, place, false, 0.0));
            }
            return found;
        }

        // ---- Mirroring ----

        /// <summary>
        /// Puts a copy of a part, with everything that hangs on it, on the other side: across one of the middle planes of the
        /// design if there is an open socket or a surface there, or else across one of the part it hangs on. Doing it again takes
        /// the next plane. Returns the same design if there is no such place left.
        /// </summary>
        public static Design Mirror(Design design, string id) { return Mirror(design, id, out _); }

        /// <summary>The same, with the decals of the parts, and tells which new part (the value) is the copy of which part (the key).</summary>
        public static Design Mirror(Design design, string id, out IReadOnlyDictionary<string, string> copies)
        {
            copies = new Dictionary<string, string>();
            DesignPart part = design.Part(id);
            if (part == null) throw new ArgumentException("The design has no part called '" + id + "'.");
            if (part.At == null) return design;
            Dictionary<string, DesignPlacement> places = DesignSteps.Placements(design);
            DesignPlacement parent = places[part.At.Part];
            double size = part.At.Spot != null ? DesignSteps.ShapeOf(part).Reach : DesignSteps.ShapeOf(design.Part(part.At.Part)).Socket(part.At.Socket).Size;
            Vec3 at = parent.Point(part.At.Spot != null ? part.At.Spot.At : DesignSteps.ShapeOf(design.Part(part.At.Part)).Socket(part.At.Socket).At);
            foreach (DesignPlacement middle in new[] { DesignPlacement.Identity, parent })
                foreach (Vec3 normal in new[] { middle.X, middle.Z, middle.Y })
                {
                    var across = new Reflection(middle.At, normal);
                    if (Geometry.Distance(across.Point(at), at) < size * Near) continue;   // it lies on the plane itself
                    DesignJoint target = JointAcross(design, part, places, across, null);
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
        internal readonly struct Reflection
        {
            private readonly Vec3 _on, _normal;
            public Reflection(Vec3 on, Vec3 normal) { _on = on; _normal = normal; }
            public Vec3 Direction(Vec3 d) { return d - _normal * (2.0 * d.Dot(_normal)); }
            public Vec3 Point(Vec3 p) { return _on + Direction(p - _on); }
        }

        /// <summary>
        /// The joint for the mirror image of a part: the open socket, or the place on a surface, on the other side. Null if there
        /// is none. With onlyOn it has to be on that part.
        /// </summary>
        private static DesignJoint JointAcross(Design design, DesignPart part, Dictionary<string, DesignPlacement> places, Reflection across, string onlyOn)
        {
            DesignPlacement wanted = MirroredPlace(part, DesignSteps.Natural(part, places[part.Id]), across), parent = places[part.At.Part];
            if (part.At.Spot != null) return SpotAcross(design, part, part.At.Spot.Seen(parent), wanted, across, onlyOn);
            PartSocket socket = DesignSteps.ShapeOf(design.Part(part.At.Part)).Socket(part.At.Socket);
            List<OpenSocket> open = DesignSteps.OpenSockets(design);
            if (onlyOn != null) open = open.FindAll(s => s.Part == onlyOn);
            OpenSocket target = SocketAt(open, across, parent.Of(socket.Placement), socket.Size);
            return target != null ? ClosestWay(part, target, wanted) : null;
        }

        private static DesignJoint SpotAcross(Design design, DesignPart part, DesignSpot spot, DesignPlacement wanted, Reflection across, string onlyOn)
        {
            var mirrored = new DesignSpot(across.Point(spot.At), across.Direction(spot.Out), across.Direction(spot.Up), spot.Sink);
            double near = DesignSteps.ShapeOf(part).Reach * Near;
            Dictionary<string, DesignPlacement> places = DesignSteps.Placements(design);
            foreach (DesignPart p in design.Parts)   // something may stand there already, like the copy of an earlier time
                if (p.At != null && p.At.Spot != null && Geometry.Distance(p.At.Spot.Seen(places[p.At.Part]).At, mirrored.At) < near) return null;
            foreach (DesignPart p in design.Parts)
            {
                if (onlyOn != null && p.Id != onlyOn) continue;
                DesignSpot local = mirrored.Seen(places[p.Id].Inverse());
                if (!local.IsOn(DesignSteps.ShapeOf(p, 0), near)) continue;
                return ClosestTurn(part, p.Id, local, places[p.Id], wanted);
            }
            return null;
        }

        /// <summary>The joint on a spot, with the turn that puts a part closest to a wanted place.</summary>
        private static DesignJoint ClosestTurn(DesignPart part, string on, DesignSpot spot, DesignPlacement onPlace, DesignPlacement wanted)
        {
            PartSocket own = DesignSteps.ShapeOf(part).Socket(part.At.Own);
            int best = 0;
            double highest = double.NegativeInfinity;
            for (int turn = 0; turn < DesignSteps.SpotTurns; turn++)
            {
                double alike = DesignSteps.Standing(onPlace.Of(spot.Placement), own, turn).Alignment(wanted);
                if (alike > highest + 1e-9) { highest = alike; best = turn; }
            }
            return new DesignJoint(on, spot, part.At.Own, best);
        }

        private static Design CopyBranch(Design design, DesignPart top, DesignJoint target, Dictionary<string, DesignPlacement> places, Reflection across, out IReadOnlyDictionary<string, string> madeCopies)
        {
            var copies = new Dictionary<string, string>();
            madeCopies = copies;
            HashSet<string> branch = DesignSteps.Branch(design, top.Id);
            Design grown = design;
            foreach (DesignPart p in design.Parts)
            {
                if (!branch.Contains(p.Id) || grown.Parts.Count >= DesignSteps.MostParts) continue;
                string parent;
                DesignJoint on = p.Id == top.Id ? target : copies.TryGetValue(p.At.Part, out parent) ? JointAcross(grown, p, places, across, parent) : null;
                if (on == null) continue;   // its mirror image has no place to hang, and then neither has what hangs on it
                int number = grown.LastNumber + 1;
                grown = DesignSteps.With(grown, new List<DesignPart>(grown.Parts) { new DesignPart(Design.IdOf(number), p.Type, p.Options, on) }, number);
                if (p.At.Shift != null) grown = DesignSteps.PutAt(grown, Design.IdOf(number), MirroredPlace(p, places[p.Id], across));
                copies[p.Id] = Design.IdOf(number);
            }
            return DecalSteps.CopyAcross(design, grown, copies, places, across);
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
