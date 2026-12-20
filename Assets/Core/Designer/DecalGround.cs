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

        /// <summary>The parts it lies on, and the corners of the box round it.</summary>
        internal readonly IReadOnlyList<string> Parts;
        internal readonly Vec3 Low, High;

        internal DecalPatch(Decal decal, DesignPlacement place, List<(SurfaceFace, Vec3[])> ground)
        {
            Decal = decal;
            _place = place;
            _ground = ground;
            Pieces = Print(DecalSheet.StampsOf(decal));
            var parts = new List<string>();
            var box = new Box3(Vec3.Zero, Vec3.Zero);
            bool isFirst = true;
            foreach (DecalPiece piece in Pieces)
            {
                if (!parts.Contains(piece.Face.Part)) parts.Add(piece.Face.Part);
                foreach (Vec3 c in piece.Corners) { box = isFirst ? new Box3(c, c) : box.With(c); isFirst = false; }
            }
            Parts = parts;
            Low = box.Low;
            High = box.High;
        }

        internal bool MayTouch(DecalPatch other) { return new Box3(Low, High).Touches(new Box3(other.Low, other.High)); }

        /// <summary>How much of the decal has a surface under it, from 0 to 1.</summary>
        internal double Cover
        {
            get
            {
                double area = 0.0, margin = 2.0 * Margin * Decal.Size;
                foreach ((SurfaceFace face, Vec3[] corners) in _ground) if (face.Owner == null) area += Math.Abs(Geometry.AreaVector(corners).Dot(_place.Z));
                return area / ((Decal.Width + margin) * (Decal.Size + margin));
            }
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

        /// <summary>One part of the surface with the box round it.</summary>
        private sealed class Host
        {
            public SurfacePart Part;
            public Box3 Box;
            /// <summary>The turning part that it goes round with, or null.</summary>
            public string TurnsWith;

            public bool IsSame(Host o) { return Part == o.Part && TurnsWith == o.TurnsWith; }
        }

        /// <summary>A decal that was cut, with the parts that were in its reach. As long as those are the same, it need not be cut again.</summary>
        private sealed class Cutting
        {
            public DecalPatch Patch;
            public List<Host> Near;
        }

        private readonly Dictionary<string, Host> _hosts = new Dictionary<string, Host>();
        private readonly List<Host> _order = new List<Host>();
        private readonly Dictionary<Decal, Cutting> _cuttings = new Dictionary<Decal, Cutting>();

        /// <summary>The ground for a design. Give the one from before a change, and decals with nothing new in their reach stay as they were cut.</summary>
        public DecalGround(IEnumerable<PlacedPart> parts, Surface surface, DecalGround before = null)
        {
            var turnsWith = new Dictionary<string, string>();
            foreach (PlacedPart part in parts) turnsWith[part.Part.Id] = part.Shape.Turns != null ? part.Part.Id : part.RidesOn;
            foreach (SurfacePart part in surface.Parts)
            {
                Host old = null;
                bool isKnown = before != null && before._hosts.TryGetValue(part.Id, out old) && old.Part == part;
                var host = new Host { Part = part, Box = isKnown ? old.Box : Box3.Around(part.Faces), TurnsWith = turnsWith[part.Id] };
                _hosts[part.Id] = host;
                _order.Add(host);
            }
            if (before == null) return;
            foreach (KeyValuePair<Decal, Cutting> old in before._cuttings)
                if (_hosts.ContainsKey(old.Key.Part) && IsStillRight(old.Key, old.Value)) _cuttings[old.Key] = old.Value;
        }

        private bool IsStillRight(Decal decal, Cutting cutting)
        {
            List<Host> near = Near(decal);
            if (near.Count != cutting.Near.Count) return false;
            for (int i = 0; i < near.Count; i++) if (!near[i].IsSame(cutting.Near[i])) return false;
            return true;
        }

        /// <summary>The parts that a decal could touch. One that turns shares nothing with one that does not, because the decal would be torn.</summary>
        private List<Host> Near(Decal decal)
        {
            Host home = _hosts[decal.Part];
            double wide = decal.Width * 0.5 + decal.Size * DecalPatch.Margin, high = decal.Size * (0.5 + DecalPatch.Margin), deep = Math.Max(wide, high), reach = Math.Sqrt(wide * wide + high * high + deep * deep);
            Vec3 at = home.Part.Placement.Point(decal.Spot.At), around = new Vec3(reach, reach, reach);
            var box = new Box3(at - around, at + around);
            return _order.FindAll(h => h.TurnsWith == home.TurnsWith && h.Box.Touches(box));
        }

        /// <summary>These decals as they lie on the surface. Others are forgotten.</summary>
        public List<DecalPatch> Cut(IReadOnlyList<Decal> decals)
        {
            var patches = new List<DecalPatch>();
            foreach (Decal d in decals)
            {
                Cutting cutting;
                if (!_cuttings.TryGetValue(d, out cutting))
                {
                    List<Host> near = Near(d);
                    _cuttings[d] = cutting = new Cutting { Near = near, Patch = Cut(d, near) };
                }
                patches.Add(cutting.Patch);
            }
            if (_cuttings.Count > decals.Count)
            {
                var wanted = new HashSet<Decal>(decals);
                foreach (Decal d in new List<Decal>(_cuttings.Keys)) if (!wanted.Contains(d)) _cuttings.Remove(d);
            }
            return patches;
        }

        // ---- Finding a good place ----

        private const double EnoughCover = 0.35, ClearlyMore = 1.5;
        private const double SearchShare = 0.5;    // how far round the place to look for a better face, as a share of the height of the decal
        private const int MostTries = 6;
        private const double SameWay = 0.98, SeenEnough = 0.15;

        /// <summary>
        /// Puts a decal on a place of a face that somebody at eye points to. If that is only a narrow ledge or the edge of a step,
        /// almost nothing of the decal would lie on it. Then it goes on the face beside it that holds the most of it.
        /// </summary>
        public Decal Put(Decal decal, SurfaceFace face, Vec3 place, Vec3 eye, Vec3 eyeUp)
        {
            Decal best = On(decal, face, place, eyeUp);
            double most = Cut(best).Cover;
            if (most >= EnoughCover) return best;
            foreach ((SurfaceFace other, Vec3 at) in Beside(face, place, eye, decal.Size * SearchShare))
            {
                Decal tried = On(decal, other, at, eyeUp);
                double cover = Cut(tried).Cover;
                if (cover > most * ClearlyMore) { most = cover; best = tried; }
            }
            return best;
        }

        /// <summary>The largest faces round a place that can be seen, one for every way they look.</summary>
        private List<(SurfaceFace face, Vec3 at)> Beside(SurfaceFace face, Vec3 place, Vec3 eye, double reach)
        {
            var found = new List<(SurfaceFace face, Vec3 at)>();
            var around = new Vec3(reach, reach, reach);
            var box = new Box3(place - around, place + around);
            foreach (Host host in _order)
            {
                if (!host.Box.Touches(box)) continue;
                foreach (SurfaceFace other in host.Part.Faces)
                {
                    if (other == face || !Surface.IsMain(other)) continue;
                    Vec3 at = DesignSpot.ClosestOn(other.Corners, place);
                    if (Geometry.Distance(at, place) < reach && (eye - at).Normalized().Dot(other.Normal) > SeenEnough) found.Add((other, at));
                }
            }
            found.Sort((a, b) => b.face.Area.CompareTo(a.face.Area));
            var kept = new List<(SurfaceFace face, Vec3 at)>();
            foreach ((SurfaceFace other, Vec3 at) in found)
                if (kept.Count < MostTries && !kept.Exists(k => k.face.Normal.Dot(other.Normal) > SameWay)) kept.Add((other, at));
            return kept;
        }

        private Decal On(Decal decal, SurfaceFace face, Vec3 place, Vec3 eyeUp) { return decal.WithSpot(face.Part, SpotOn(face, place, eyeUp)); }

        /// <summary>
        /// The spot for a decal on a place of a face. Its top points up. On a face that looks up or down it points along the design
        /// or across it, whichever is upright for somebody whose own up is eyeUp.
        /// </summary>
        public DesignSpot SpotOn(SurfaceFace face, Vec3 place, Vec3 eyeUp)
        {
            const double Level = 0.97;   // even on the slope of a roof a text should run along it, not across
            Vec3 up = Math.Abs(face.Normal.Y) < Level ? new Vec3(0, 1, 0) : UprightOnLevel(eyeUp);
            return new DesignSpot(place, face.Normal, up).Seen(_hosts[face.Part].Part.Placement.Inverse());
        }

        private static Vec3 UprightOnLevel(Vec3 eyeUp)
        {
            return Math.Abs(eyeUp.X) > Math.Abs(eyeUp.Z) ? new Vec3(Math.Sign(eyeUp.X), 0, 0) : new Vec3(0, 0, eyeUp.Z < 0.0 ? -1 : 1);
        }

        // ---- Cutting ----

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
        public DecalPatch Cut(Decal decal) { return Cut(decal, Near(decal)); }

        private DecalPatch Cut(Decal decal, List<Host> near)
        {
            DesignPlacement place = _hosts[decal.Part].Part.Placement.Of(decal.Placement);
            double halfWide = decal.Width * 0.5 + decal.Size * DecalPatch.Margin, halfHigh = decal.Size * (0.5 + DecalPatch.Margin), depth = Math.Max(halfWide, halfHigh);
            Func<Vec3[], Vec3[]> inReach = corners => Polygons.Deep(Polygons.Box(corners, place, -halfWide, halfWide, -halfHigh, halfHigh), place, depth);

            var candidates = new List<Candidate>();
            foreach (Host host in near)
                foreach (SurfaceFace face in host.Part.Faces)
                {
                    if (face.Owner != null || face.Normal.Dot(place.Z) < SteepestFacing) continue;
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
            foreach (Host host in near)
                foreach (SurfaceFace side in host.Part.Faces)
                {
                    if (side.Owner == null || !plates.Contains(side.Owner)) continue;
                    Vec3[] corners = inReach(side.Corners);
                    if (corners != null) ground.Add((side, corners));
                }
            return new DecalPatch(decal, place, ground);
        }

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

    /// <summary>A box along the axes of the design.</summary>
    internal readonly struct Box3
    {
        public readonly Vec3 Low, High;
        public Box3(Vec3 low, Vec3 high) { Low = low; High = high; }

        public static Box3 Around(IEnumerable<SurfaceFace> faces)
        {
            var box = new Box3(new Vec3(double.MaxValue, double.MaxValue, double.MaxValue), new Vec3(double.MinValue, double.MinValue, double.MinValue));
            foreach (SurfaceFace face in faces) foreach (Vec3 c in face.Corners) box = box.With(c);
            return box;
        }

        public Box3 With(Vec3 p)
        {
            return new Box3(new Vec3(Math.Min(Low.X, p.X), Math.Min(Low.Y, p.Y), Math.Min(Low.Z, p.Z)), new Vec3(Math.Max(High.X, p.X), Math.Max(High.Y, p.Y), Math.Max(High.Z, p.Z)));
        }

        public bool Touches(Box3 o)
        {
            return Low.X <= o.High.X && o.Low.X <= High.X && Low.Y <= o.High.Y && o.Low.Y <= High.Y && Low.Z <= o.High.Z && o.Low.Z <= High.Z;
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
