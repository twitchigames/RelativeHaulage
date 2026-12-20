using System;
using System.Collections.Generic;
using System.Text;

namespace RelativisticTrader.Core
{
    public enum PartFaceRole
    {
        /// <summary>A face to look at and to paint.</summary>
        Surface,
        /// <summary>The narrow edge of a raised plate. It belongs to the face called Owner.</summary>
        Side,
        /// <summary>The dark layer under a raised plate, of which only the groove shows.</summary>
        Floor
    }

    /// <summary>One flat, convex face. The corners run anticlockwise seen from outside, in metres and right-handed.</summary>
    public sealed class PartFace
    {
        public readonly Vec3[] Corners;
        /// <summary>A name from <see cref="PartsMaterials"/>.</summary>
        public readonly string Material;
        public readonly PartFaceRole Role;
        /// <summary>For a side, the index of its plate in the list of faces. Otherwise -1.</summary>
        public readonly int Owner;
        /// <summary>The socket that this face closes off, or null. It is left out once something covers it.</summary>
        public readonly string Socket;

        public PartFace(Vec3[] corners, string material, PartFaceRole role = PartFaceRole.Surface, int owner = -1, string socket = null)
        {
            Corners = corners;
            Material = material;
            Role = role;
            Owner = owner;
            Socket = socket;
            Centre = PartsOutline.Middle(corners);
            Normal = PartsOutline.Normal(corners);
        }

        public readonly Vec3 Centre;

        /// <summary>The way the face looks, with length 1.</summary>
        public readonly Vec3 Normal;
    }

    /// <summary>What can meet what. A port is an eight-sided coupling. A hull end is the cross-section of a ship.</summary>
    public enum SocketKind { Port, Hull }

    /// <summary>A place where another part can be attached.</summary>
    public sealed class PartSocket
    {
        private const int PortTurns = 8, HullTurns = 2;

        public readonly string Name;
        /// <summary>The middle of the face that meets the other part.</summary>
        public readonly Vec3 At;
        /// <summary>Points away from the part.</summary>
        public readonly Vec3 Out;
        public readonly Vec3 Up;
        /// <summary>Half the width of the coupling, in metres.</summary>
        public readonly double Size;
        public readonly SocketKind Kind;
        /// <summary>Whether this is only meant to carry other parts. The part itself hangs on it only if the player asks for that.</summary>
        public readonly bool OnlyCarries;

        public PartSocket(string name, Vec3 at, Vec3 outward, Vec3 up, double size, SocketKind kind, bool onlyCarries)
        {
            Name = name;
            At = at;
            Out = outward;
            Up = up;
            Size = size;
            Kind = kind;
            OnlyCarries = onlyCarries;
        }

        public DesignPlacement Placement { get { return DesignPlacement.Facing(At, Out, Up); } }

        /// <summary>In how many ways two sockets fit on each other, in equal steps of a full turn.</summary>
        public static int TurnsBetween(PartSocket a, PartSocket b)
        {
            return a.Kind == SocketKind.Hull && b.Kind == SocketKind.Hull ? HullTurns : PortTurns;
        }
    }

    /// <summary>A place where a ship can land.</summary>
    public sealed class PartPad
    {
        public readonly Vec3 At;
        /// <summary>Points up, away from the pad.</summary>
        public readonly Vec3 Out;
        public readonly Vec3 Forward;

        public PartPad(Vec3 at, Vec3 outward, Vec3 forward) { At = at; Out = outward; Forward = forward; }
    }

    /// <summary>A simple body that stands for a piece of a part when looking for collisions: a ball or a box.</summary>
    public sealed class PartBlock
    {
        /// <summary>The middle of the block and the way it is turned, in the part.</summary>
        public readonly DesignPlacement Place;
        /// <summary>Half the size along each axis. All three are the radius if it is a ball.</summary>
        public readonly Vec3 Half;
        public readonly bool IsBall;

        public PartBlock(DesignPlacement place, Vec3 half, bool isBall) { Place = place; Half = half; IsBall = isBall; }
    }

    /// <summary>Everything about the shape of one part at one level of detail. The sockets and pads are the same at every level.</summary>
    public sealed class PartShape
    {
        public readonly IReadOnlyList<PartFace> Faces;
        public readonly IReadOnlyList<PartSocket> Sockets;
        public readonly IReadOnlyList<PartPad> Pads;
        public readonly IReadOnlyList<PartBlock> Blocks;
        /// <summary>The axis the part turns round in the game: 'X', 'Y' or 'Z', or null if it stands still.</summary>
        public readonly char? Turns;

        public PartShape(IReadOnlyList<PartFace> faces, IReadOnlyList<PartSocket> sockets, IReadOnlyList<PartPad> pads, IReadOnlyList<PartBlock> blocks, char? turns)
        {
            Faces = faces;
            Sockets = sockets;
            Pads = pads;
            Blocks = blocks;
            Turns = turns;
            foreach (PartFace f in faces) if (f.Socket != null) _socketFaces[f.Socket] = f;
            Vec3 low, high;
            PartsOutline.Bounds(faces, out low, out high);
            Centre = (low + high) * 0.5;
            foreach (PartBlock b in blocks) Reach = Math.Max(Reach, b.Place.At.Length + (b.IsBall ? b.Half.X : b.Half.Length));
        }

        /// <summary>The middle of the space that the faces take up.</summary>
        public readonly Vec3 Centre;

        /// <summary>No block reaches further from the part's own origin than this.</summary>
        public double Reach { get; }

        // ---- What shows ----

        private readonly Dictionary<string, PartFace> _socketFaces = new Dictionary<string, PartFace>();
        private readonly Dictionary<string, IReadOnlyList<PartFace>> _without = new Dictionary<string, IReadOnlyList<PartFace>>();

        /// <summary>The face that closes off a socket.</summary>
        internal PartFace FaceOn(string socket)
        {
            PartFace face;
            if (!_socketFaces.TryGetValue(socket, out face)) throw new InvalidOperationException("The socket " + socket + " has no face.");
            return face;
        }

        /// <summary>
        /// The faces without those of covered sockets. covered is null if there are none. The owners of the sides are places in
        /// the new list. The same sockets always give the same list, so nothing is made again for a part that did not change.
        /// </summary>
        internal IReadOnlyList<PartFace> Without(ICollection<string> covered)
        {
            if (covered == null) return Faces;
            var key = new StringBuilder();
            foreach (PartSocket s in Sockets) if (covered.Contains(s.Name)) key.Append(s.Name).Append('|');
            lock (_without)
            {
                IReadOnlyList<PartFace> faces;
                string name = key.ToString();
                if (!_without.TryGetValue(name, out faces)) _without[name] = faces = Left(covered);
                return faces;
            }
        }

        private List<PartFace> Left(ICollection<string> covered)
        {
            var kept = new List<PartFace>(Faces.Count);
            var newIndex = new int[Faces.Count];
            for (int i = 0; i < newIndex.Length; i++)
            {
                PartFace f = Faces[i];
                if (f.Socket != null && covered.Contains(f.Socket)) { newIndex[i] = -1; continue; }
                newIndex[i] = kept.Count;
                kept.Add(f.Owner < 0 || newIndex[f.Owner] == f.Owner ? f : new PartFace(f.Corners, f.Material, f.Role, newIndex[f.Owner], f.Socket));
            }
            return kept;
        }

        /// <summary>The socket with this name, or null.</summary>
        public PartSocket Socket(string name)
        {
            foreach (PartSocket s in Sockets) if (s.Name == name) return s;
            return null;
        }

        public int TriangleCount
        {
            get
            {
                int count = 0;
                foreach (PartFace f in Faces) count += f.Corners.Length - 2;
                return count;
            }
        }
    }
}
