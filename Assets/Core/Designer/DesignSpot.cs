using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>A place on the surface of a part, in the part's own axes, where another part stands without a joint.</summary>
    public sealed class DesignSpot
    {
        public readonly Vec3 At;
        /// <summary>The way the surface looks there, with length 1.</summary>
        public readonly Vec3 Out;
        /// <summary>The way the top of the part points, with length 1 and at right angles to Out.</summary>
        public readonly Vec3 Up;
        /// <summary>How deep the part is pushed into the surface, in metres, so that its rim does not float where the surface curves away.</summary>
        public readonly double Sink;

        public DesignSpot(Vec3 at, Vec3 outward, Vec3 up, double sink = 0.0)
        {
            At = at;
            Out = outward.Normalized();
            Vec3 flat = up - Out * up.Dot(Out);
            if (flat.Length < 1e-6) flat = Geometry.Cross(Out, Math.Abs(Out.X) < 0.9 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0));
            Up = flat.Normalized();
            Sink = sink;
        }

        /// <summary>Z looks out of the surface and Y is up, as for a socket.</summary>
        public DesignPlacement Placement { get { return DesignPlacement.Facing(At - Out * Sink, Out, Up); } }

        /// <summary>The same spot after a move and a turn, or as seen from outside the part that lies at place.</summary>
        internal DesignSpot Seen(DesignPlacement place) { return new DesignSpot(place.Point(At), place.Direction(Out), place.Direction(Up), Sink); }

        // ---- Staying on a surface that changes ----

        private const double GrooveShare = 0.15;   // the widest groove, as a share of the plate beside it
        private const double SameWay = 0.9;   // how much a face must look the same way to be the one a spot is on

        /// <summary>
        /// Where the spot goes when its part gets another shape of the same kind. If the shapes have the same faces, it keeps its
        /// place on its own face. If not, for example because a longer beam has more plates, it moves along in proportion and is
        /// then put on the closest face that looks the same way.
        /// </summary>
        internal DesignSpot Moved(PartShape from, PartShape to)
        {
            int old = ClosestFace(from, At);
            if (old < 0) return this;
            bool sameFaces = from.Faces.Count == to.Faces.Count && to.Faces[old].Corners.Length == from.Faces[old].Corners.Length;
            int now = old;
            Vec3 at;
            if (sameFaces) at = SamePlace(At, from.Faces[old].Corners, to.Faces[old].Corners);
            else
            {
                Vec3 a = Reach(from), b = Reach(to), moved = new Vec3(At.X * b.X / a.X, At.Y * b.Y / a.Y, At.Z * b.Z / a.Z);
                now = ClosestFace(to, moved);
                if (now < 0) return new DesignSpot(moved, Out, Up, Sink);
                at = ClosestOn(to.Faces[now].Corners, moved);
            }
            return new DesignSpot(at, to.Faces[now].Normal, Up, Sink);
        }

        /// <summary>The face of a shape that a place lies on, or that is closest and looks the way of this spot. -1 if there is none.</summary>
        private int ClosestFace(PartShape shape, Vec3 place)
        {
            int best = -1;
            double least = double.PositiveInfinity;
            for (int i = 0; i < shape.Faces.Count; i++)
            {
                PartFace f = shape.Faces[i];
                if (f.Role != PartFaceRole.Surface || f.Normal.Dot(Out) < SameWay) continue;
                double away = Geometry.Distance(ClosestOn(f.Corners, place), place);
                if (away < least) { least = away; best = i; }
            }
            return best;
        }

        /// <summary>Whether a shape has a face here that looks this way. A groove between two plates counts as their surface.</summary>
        public bool IsOn(PartShape shape, double tolerance)
        {
            int closest = ClosestFace(shape, At);
            if (closest < 0) return false;
            PartFace face = shape.Faces[closest];
            return face.Normal.Dot(Out) > 0.99 && Math.Abs((At - face.Centre).Dot(face.Normal)) < tolerance
                   && Geometry.Distance(ClosestOn(face.Corners, At), At) < tolerance + Geometry.Distance(face.Corners[0], face.Centre) * GrooveShare;
        }

        /// <summary>The same spot level with the closest plate, if it was down in a groove.</summary>
        internal DesignSpot Lifted(PartShape shape)
        {
            int closest = ClosestFace(shape, At);
            if (closest < 0 || shape.Faces[closest].Normal.Dot(Out) < 0.99) return this;
            return new DesignSpot(At + Out * (shape.Faces[closest].Centre - At).Dot(Out), Out, Up, Sink);
        }

        internal static Vec3 ClosestOn(Vec3[] corners, Vec3 p)
        {
            Vec3 normal = PartsOutline.Normal(corners), flat = p - normal * (p - corners[0]).Dot(normal), best = flat;
            double least = double.PositiveInfinity;
            bool inside = true;
            for (int i = 0; i < corners.Length; i++)
            {
                Vec3 a = corners[i], b = corners[(i + 1) % corners.Length], c = Geometry.ClosestOnLine(flat, a, b);
                inside &= Geometry.Cross(b - a, flat - a).Dot(normal) >= 0.0;
                if (Geometry.Distance(c, flat) < least) { least = Geometry.Distance(c, flat); best = c; }
            }
            return inside ? flat : best;
        }

        /// <summary>The place on one face that a point has on another: in the same triangle between the middle and two corners, with the same shares.</summary>
        private static Vec3 SamePlace(Vec3 p, Vec3[] from, Vec3[] to)
        {
            Vec3 m = Geometry.Mean(from), n = Geometry.Mean(to), normal = PartsOutline.Normal(from);
            for (int i = 0; i < from.Length; i++)
            {
                int j = (i + 1) % from.Length;
                Vec3 a = from[i] - m, b = from[j] - m, q = p - m;
                double whole = Geometry.Cross(a, b).Dot(normal), u = Geometry.Cross(q, b).Dot(normal) / whole, v = Geometry.Cross(a, q).Dot(normal) / whole;
                if (u >= -1e-9 && v >= -1e-9) return n + (to[i] - n) * u + (to[j] - n) * v;
            }
            return n;
        }

        /// <summary>How far a shape reaches along each axis.</summary>
        private static Vec3 Reach(PartShape shape)
        {
            double x = 1e-6, y = 1e-6, z = 1e-6;
            foreach (PartFace f in shape.Faces)
                foreach (Vec3 c in f.Corners) { x = Math.Max(x, Math.Abs(c.X)); y = Math.Max(y, Math.Abs(c.Y)); z = Math.Max(z, Math.Abs(c.Z)); }
            return new Vec3(x, y, z);
        }
    }
}
