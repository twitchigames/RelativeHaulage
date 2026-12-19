using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>A flat piece of a decal, cut to the face it lies on.</summary>
    public sealed class DecalPiece
    {
        public readonly SurfaceFace Face;
        public readonly Vec3[] Corners;
        public readonly PicturePoint[] PicturePoints;

        public DecalPiece(SurfaceFace face, Vec3[] corners, PicturePoint[] picturePoints) { Face = face; Corners = corners; PicturePoints = picturePoints; }
    }

    /// <summary>A decal as it lies on the surface of a design, in the axes of the design.</summary>
    public sealed class DecalPatch
    {
        private const double FrameAway = 0.04, FrameWide = 0.02;   // shares of the height
        internal const double Margin = FrameAway + FrameWide;

        public readonly Decal Decal;
        /// <summary>What to draw.</summary>
        public readonly IReadOnlyList<DecalPiece> Pieces;
        private readonly DesignPlacement _place;
        private readonly List<(SurfaceFace face, Vec3[] corners)> _ground;

        internal DecalPatch(Decal decal, DesignPlacement place, List<(SurfaceFace, Vec3[])> ground)
        {
            Decal = decal;
            _place = place;
            _ground = ground;
            Pieces = Print(DecalSheet.StampsOf(decal));
        }

        /// <summary>Whether a place on a face is inside the decal.</summary>
        public bool Holds(SurfaceFace face, Vec3 p)
        {
            Vec3 d = p - _place.At;
            if (Math.Abs(d.Dot(_place.X)) > Decal.Width * 0.5 || Math.Abs(d.Dot(_place.Y)) > Decal.Size * 0.5) return false;
            foreach (DecalPiece piece in Pieces) if (piece.Face == face || piece.Face.Owner == face) return true;
            return false;
        }

        /// <summary>A thin frame round the decal, to show that it is chosen.</summary>
        public List<DecalPiece> Frame()
        {
            double line = Decal.Size * FrameWide, x = Decal.Width * 0.5 + Decal.Size * FrameAway, y = Decal.Size * (0.5 + FrameAway);
            var none = new PicturePoint(0.0, 0.0);
            return Print(new List<DecalStamp>
            {
                new DecalStamp(-x - line, y, x + line, y + line, none, none), new DecalStamp(-x - line, -y - line, x + line, -y, none, none),
                new DecalStamp(-x - line, -y, -x, y, none, none), new DecalStamp(x, -y, x + line, y, none, none)
            });
        }

        private List<DecalPiece> Print(List<DecalStamp> stamps)
        {
            var pieces = new List<DecalPiece>();
            foreach (DecalStamp stamp in stamps)
                foreach ((SurfaceFace face, Vec3[] corners) in _ground)
                {
                    Vec3[] cut = Polygons.Box(corners, _place, stamp.Left, stamp.Right, stamp.Bottom, stamp.Top);
                    if (cut == null) continue;
                    pieces.Add(new DecalPiece(face, cut, Array.ConvertAll(cut, c => stamp.At((c - _place.At).Dot(_place.X), (c - _place.At).Dot(_place.Y)))));
                }
            return pieces;
        }
    }

    /// <summary>
    /// The surface that decals lie on. A decal is thrown on it straight from the front, like a picture from a projector, and cut
    /// to the faces it meets. It reaches the neighbouring plates and parts, but only what hangs together with the place it was
    /// put on, and only what can be seen from the front. So it never floats and never shows on something behind.
    /// </summary>
    public sealed class DecalGround
    {
        private const double SteepestFacing = 0.3;     // how much a face must look at the decal. On a steeper one the picture would be drawn out
        private const double GapShare = 0.35;          // how far apart two faces may be to hang together, as a share of the inner radius of the smaller one
        private const double SmallestGap = 0.05, WidestGap = 0.2;   // but at least and at most this share of the height of the decal
        private const double HiddenShare = 1e-3;       // how much lower something must lie to count as hidden, as a share of the size of the decal

        private readonly Dictionary<string, PlacedPart> _parts = new Dictionary<string, PlacedPart>();
        private readonly Surface _surface;

        public DecalGround(IEnumerable<PlacedPart> parts, Surface surface)
        {
            foreach (PlacedPart part in parts) _parts[part.Part.Id] = part;
            _surface = surface;
        }

        /// <summary>One face under a decal, or the piece of it that is in reach.</summary>
        private sealed class Candidate
        {
            public SurfaceFace Face;
            public Vec3[] Corners;
            public Vec3 Middle;
            public double Reach, Inner;
            public bool Connected;

            public Candidate(SurfaceFace face, Vec3[] corners)
            {
                Face = face;
                Corners = corners;
                Middle = Geometry.Mean(corners);
                foreach (Vec3 c in corners) Reach = Math.Max(Reach, Geometry.Distance(c, Middle));
                Inner = face.InnerRadius;
            }
        }

        /// <summary>The decal cut to the surface. It has no pieces if there is nothing under it any more.</summary>
        public DecalPatch Cut(Decal decal)
        {
            DesignPlacement place = _parts[decal.Part].Placement.Of(decal.Placement);
            double halfWide = decal.Width * 0.5 + decal.Size * DecalPatch.Margin, halfHigh = decal.Size * (0.5 + DecalPatch.Margin), depth = Math.Max(halfWide, halfHigh);
            Func<Vec3[], Vec3[]> inReach = corners => Polygons.Deep(Polygons.Box(corners, place, -halfWide, halfWide, -halfHigh, halfHigh), place, depth);

            var candidates = new List<Candidate>();
            foreach (SurfaceFace face in _surface.Faces)
            {
                if (face.Owner != null || face.Normal.Dot(place.Z) < SteepestFacing || !MovesWith(decal.Part, face.Part)) continue;
                Vec3[] corners = inReach(face.Corners);
                if (corners != null) candidates.Add(new Candidate(face, corners));
            }
            List<Candidate> connected = ConnectedTo(place.At, decal, candidates);
            var ground = new List<(SurfaceFace, Vec3[])>();
            var plates = new HashSet<SurfaceFace>();
            foreach (Candidate c in connected)
            {
                if (c.Face.IsFloor) continue;   // the bottom of a groove stays dark, so that the plates still show
                foreach (Vec3[] visible in Visible(c, connected, place.Z, depth * HiddenShare)) { ground.Add((c.Face, visible)); plates.Add(c.Face); }
            }
            foreach (SurfaceFace side in _surface.Faces)
            {
                if (side.Owner == null || !plates.Contains(side.Owner)) continue;
                Vec3[] corners = inReach(side.Corners);
                if (corners != null) ground.Add((side, corners));
            }
            return new DecalPatch(decal, place, ground);
        }

        /// <summary>A decal does not run from a part that turns on to one that does not, because it would be torn.</summary>
        private bool MovesWith(string part, string other) { return part == other || TurnsWith(part) == TurnsWith(other); }
        private string TurnsWith(string part) { return _parts[part].Shape.Turns != null ? part : _parts[part].RidesOn; }

        // ---- What hangs together ----

        private static List<Candidate> ConnectedTo(Vec3 at, Decal decal, List<Candidate> candidates)
        {
            var connected = new List<Candidate>();
            Candidate first = null;
            double least = double.PositiveInfinity;
            foreach (Candidate c in candidates)
            {
                double away = Geometry.Distance(DesignSpot.ClosestOn(c.Corners, at), at);
                if (c.Face.Part != decal.Part || away >= least) continue;
                least = away;
                first = c;
            }
            if (first == null) return connected;
            first.Connected = true;
            connected.Add(first);
            for (int i = 0; i < connected.Count; i++)
                foreach (Candidate c in candidates)
                    if (!c.Connected && HangTogether(connected[i], c, decal.Size)) { c.Connected = true; connected.Add(c); }
            return connected;
        }

        private static bool HangTogether(Candidate a, Candidate b, double size)
        {
            foreach (Neighbour n in a.Face.Beside) if (n != null && n.Face == b.Face) return true;
            double gap = Math.Max(size * SmallestGap, Math.Min(size * WidestGap, GapShare * Math.Min(a.Inner, b.Inner)));
            if (Geometry.Distance(a.Middle, b.Middle) > a.Reach + b.Reach + gap) return false;
            foreach (Vec3 c in a.Corners) if (Geometry.Distance(c, DesignSpot.ClosestOn(b.Corners, c)) < gap) return true;
            foreach (Vec3 c in b.Corners) if (Geometry.Distance(c, DesignSpot.ClosestOn(a.Corners, c)) < gap) return true;
            return false;
        }

        // ---- What lies in front ----

        /// <summary>What is left of a face after everything is cut away that lies under another face of the same surface, seen from the front.</summary>
        private static List<Vec3[]> Visible(Candidate face, List<Candidate> all, Vec3 front, double margin)
        {
            var left = new List<Vec3[]> { face.Corners };
            bool isLater = false;   // of two faces in the same place, only the first one gets the picture
            foreach (Candidate other in all)
            {
                if (other == face) { isLater = true; continue; }
                if (other.Face.IsFloor || Math.Abs((other.Middle - face.Middle).Dot(front)) > other.Reach + face.Reach) continue;
                Vec3 between = other.Middle - face.Middle;
                if ((between - front * between.Dot(front)).Length > other.Reach + face.Reach) continue;
                var still = new List<Vec3[]>();
                foreach (Vec3[] piece in left) Polygons.CutAway(piece, ShadowOf(other, front, isLater ? -margin : margin, margin), still);
                left = still;
            }
            return left;
        }

        /// <summary>The space behind a face, as half spaces that a place in it is inside of.</summary>
        private static List<HalfSpace> ShadowOf(Candidate face, Vec3 front, double lower, double inset)
        {
            var shadow = new List<HalfSpace> { new HalfSpace(-face.Face.Normal, face.Corners[0] - face.Face.Normal * lower) };
            for (int i = 0; i < face.Corners.Length; i++)
            {
                Vec3 a = face.Corners[i], inward = Geometry.Cross(front, face.Corners[(i + 1) % face.Corners.Length] - a).Normalized();
                shadow.Add(new HalfSpace(inward, a + inward * inset));
            }
            return shadow;
        }
    }

    /// <summary>One side of a plane: everything on the side that its normal points to.</summary>
    internal readonly struct HalfSpace
    {
        private readonly Vec3 _normal;
        private readonly double _from;
        public HalfSpace(Vec3 normal, Vec3 on) { _normal = normal; _from = normal.Dot(on); }
        private HalfSpace(Vec3 normal, double from) { _normal = normal; _from = from; }
        public HalfSpace Other { get { return new HalfSpace(-_normal, -_from); } }
        public double Inside(Vec3 p) { return p.Dot(_normal) - _from; }
    }

    /// <summary>Cuts flat, convex polygons. A polygon of which nothing is left is null.</summary>
    internal static class Polygons
    {
        private const double SmallestArea = 1e-10;   // as a share of the square of the length

        public static Vec3[] Box(Vec3[] corners, DesignPlacement place, double left, double right, double bottom, double top)
        {
            corners = Cut(corners, new HalfSpace(place.X, place.At + place.X * left));
            corners = Cut(corners, new HalfSpace(-place.X, place.At + place.X * right));
            corners = Cut(corners, new HalfSpace(place.Y, place.At + place.Y * bottom));
            return Cut(corners, new HalfSpace(-place.Y, place.At + place.Y * top));
        }

        public static Vec3[] Deep(Vec3[] corners, DesignPlacement place, double depth)
        {
            return Cut(Cut(corners, new HalfSpace(place.Z, place.At - place.Z * depth)), new HalfSpace(-place.Z, place.At + place.Z * depth));
        }

        public static Vec3[] Cut(Vec3[] corners, HalfSpace kept)
        {
            if (corners == null) return null;
            int inside = 0;
            foreach (Vec3 c in corners) if (kept.Inside(c) >= 0.0) inside++;
            if (inside == corners.Length) return corners;
            if (inside == 0) return null;
            var cut = new List<Vec3>(corners.Length + 1);
            for (int i = 0; i < corners.Length; i++)
            {
                Vec3 a = corners[i], b = corners[(i + 1) % corners.Length];
                double da = kept.Inside(a), db = kept.Inside(b);
                if (da >= 0.0) cut.Add(a);
                if (da >= 0.0 != db >= 0.0) cut.Add(a + (b - a) * (da / (da - db)));
            }
            return cut.Count < 3 || IsEmpty(cut) ? null : cut.ToArray();
        }

        private static bool IsEmpty(List<Vec3> corners)
        {
            double around = 0.0;
            for (int i = 0; i < corners.Count; i++) around += Geometry.Distance(corners[i], corners[(i + 1) % corners.Count]);
            return Geometry.AreaVector(corners).Length < around * around * SmallestArea;
        }

        /// <summary>Adds to left what remains of a polygon outside a convex space.</summary>
        public static void CutAway(Vec3[] corners, List<HalfSpace> space, List<Vec3[]> left)
        {
            Vec3[] inside = corners;
            foreach (HalfSpace half in space) inside = Cut(inside, half);
            if (inside == null) { left.Add(corners); return; }   // it stays whole, instead of in needless pieces
            inside = corners;
            foreach (HalfSpace half in space)
            {
                Vec3[] outside = Cut(inside, half.Other);
                if (outside != null) left.Add(outside);
                inside = Cut(inside, half);
            }
        }
    }
}
