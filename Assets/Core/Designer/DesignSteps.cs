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

        public PlacedPart(DesignPart part, PartShape shape, DesignPlacement placement, IReadOnlyList<PartFace> faces, int firstPad)
        {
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

    /// <summary>The steps that make one design out of another, and the questions about one. Nothing here changes a design.</summary>
    public static class DesignSteps
    {
        // Blocks are made a little smaller, so that parts that only touch do not count as overlapping.
        private const double BlockShare = 0.94;

        /// <summary>What is wrong with a design, to show to the player, or null.</summary>
        public static string ProblemWith(Design design)
        {
            var shapes = new Dictionary<string, PartShape>();
            var taken = new HashSet<(string, string)>();
            foreach (DesignPart p in design.Parts)
            {
                PartType type = PartsLibrary.Find(p.Type);
                if (type == null) return "This game has no part called '" + p.Type + "'.";
                if (shapes.ContainsKey(p.Id)) return "There are two parts called " + p.Id + ".";
                PartShape shape = type.Shape(p.Options, PartsLibrary.Levels - 1);
                if ((p.At == null) != (shapes.Count == 0)) return "Part " + p.Id + (p.At == null ? " hangs on nothing." : " comes before the part it hangs on.");
                if (p.At != null)
                {
                    PartShape parent;
                    if (p.At.Part == null || !shapes.TryGetValue(p.At.Part, out parent)) return "Part " + p.Id + " hangs on a part that is not there.";
                    if (parent.Socket(p.At.Socket) == null || shape.Socket(p.At.Own) == null) return "Part " + p.Id + " hangs on a joint that is not there.";
                    if (!taken.Add((p.At.Part, p.At.Socket)) || !taken.Add((p.Id, p.At.Own))) return "Two parts hang on the same joint at " + p.Id + ".";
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

        /// <summary>Gives a part other options. What hangs on it stays on the same sockets and moves along.</summary>
        public static Design Change(Design design, string id, IReadOnlyDictionary<string, double> options)
        {
            return Replace(design, id, p => new DesignPart(p.Id, p.Type, options, p.At));
        }

        /// <summary>Turns a part round its joint by a number of steps, with everything that hangs on it.</summary>
        public static Design Turn(Design design, string id, int steps)
        {
            DesignPart part = Existing(design, id);
            if (part.At == null) return design;
            int around = PartSocket.TurnsBetween(ShapeOf(Existing(design, part.At.Part)).Socket(part.At.Socket), ShapeOf(part).Socket(part.At.Own));
            int turn = ((part.At.Turn + steps) % around + around) % around;
            return Replace(design, id, p => new DesignPart(p.Id, p.Type, p.Options, new DesignJoint(p.At.Part, p.At.Socket, p.At.Own, turn)));
        }

        private static Design Replace(Design design, string id, Func<DesignPart, DesignPart> change)
        {
            Existing(design, id);
            var parts = new List<DesignPart>();
            foreach (DesignPart p in design.Parts) parts.Add(p.Id == id ? change(p) : p);
            return Checked(design.WithParts(parts));
        }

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
            foreach (DesignPart p in design.Parts)
            {
                if (p.At == null) { places[p.Id] = DesignPlacement.Identity; continue; }
                PartSocket socket = ShapeOf(design.Part(p.At.Part)).Socket(p.At.Socket);
                places[p.Id] = Meeting(places[p.At.Part].Of(socket.Placement), socket, ShapeOf(p).Socket(p.At.Own), p.At.Turn);
            }
            return places;
        }

        /// <summary>The place of a part whose socket own sits on a socket that lies at target, face to face.</summary>
        internal static DesignPlacement Meeting(DesignPlacement target, PartSocket socket, PartSocket own, int turn)
        {
            var faceToFace = new DesignPlacement(new Vec3(-1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, -1), Vec3.Zero);
            double angle = 2.0 * Math.PI * turn / PartSocket.TurnsBetween(socket, own);
            return target.Of(DesignPlacement.TurnedRoundZ(angle)).Of(faceToFace).Of(own.Placement.Inverse());
        }

        /// <summary>Every socket that nothing hangs on yet.</summary>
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
                if (p.At != null) { taken.Add((p.At.Part, p.At.Socket)); taken.Add((p.Id, p.At.Own)); }
            return taken;
        }

        // ---- What to draw ----

        /// <summary>Every part with its faces and its place, at a level of detail. This is what a screen or a model file is made from.</summary>
        public static List<PlacedPart> Build(Design design, int level)
        {
            Dictionary<string, DesignPlacement> places = Placements(design);
            HashSet<(string, string)> covered = CoveredSockets(design, places, level);
            var built = new List<PlacedPart>();
            int pad = 1;
            foreach (DesignPart p in design.Parts)
            {
                PartShape shape = ShapeOf(p, level);
                built.Add(new PlacedPart(p, shape, places[p.Id], Without(shape.Faces, s => covered.Contains((p.Id, s))), pad));
                pad += shape.Pads.Count;
            }
            return built;
        }

        /// <summary>Two parts that meet would have two faces in the same place. A face goes if the other one covers all of it.</summary>
        private static HashSet<(string, string)> CoveredSockets(Design design, Dictionary<string, DesignPlacement> places, int level)
        {
            var covered = new HashSet<(string, string)>();
            foreach (DesignPart p in design.Parts)
            {
                if (p.At == null) continue;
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

        /// <summary>The pairs of parts that run through each other, judged by simple blocks and not by every face.</summary>
        public static List<(string, string)> Overlaps(Design design)
        {
            Dictionary<string, DesignPlacement> places = Placements(design);
            var pairs = new List<(string, string)>();
            for (int i = 0; i < design.Parts.Count; i++)
                for (int j = i + 1; j < design.Parts.Count; j++)
                {
                    DesignPart a = design.Parts[i], b = design.Parts[j];
                    if (Overlap(ShapeOf(a), places[a.Id], ShapeOf(b), places[b.Id])) pairs.Add((a.Id, b.Id));
                }
            return pairs;
        }

        internal static bool Overlap(PartShape a, DesignPlacement placeA, PartShape b, DesignPlacement placeB)
        {
            foreach (PartBlock p in a.Blocks)
                foreach (PartBlock q in b.Blocks)
                    if (Overlap(p, placeA, q, placeB)) return true;
            return false;
        }

        private static bool Overlap(PartBlock p, DesignPlacement placeP, PartBlock q, DesignPlacement placeQ)
        {
            if (p.IsBall && !q.IsBall) return Overlap(q, placeQ, p, placeP);
            Vec3 half = p.Half * BlockShare, other = q.Half * BlockShare, apart = placeQ.Point(q.At) - placeP.Point(p.At);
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
