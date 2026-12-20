using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    public enum FaceKind { Panel, Plate, Other }
    public enum Bend { Flat, Ridge, Valley }

    /// <summary>What lies across an edge of a face.</summary>
    public sealed class Neighbour
    {
        public readonly SurfaceFace Face;
        public readonly Bend Bend;
        /// <summary>Whether a real gap already keeps the two faces apart.</summary>
        public readonly bool Groove;

        public Neighbour(SurfaceFace face, Bend bend, bool groove) { Face = face; Bend = bend; Groove = groove; }
    }

    /// <summary>One flat, convex face of a design.</summary>
    public sealed class SurfaceFace
    {
        /// <summary>The number of this face among the faces of its part.</summary>
        public readonly int Id;
        /// <summary>The part of the design this face belongs to.</summary>
        public readonly string Part;
        /// <summary>The material the part itself gives this face, until it is painted.</summary>
        public readonly string Material;
        /// <summary>The corners in the design, anticlockwise seen from outside.</summary>
        public readonly Vec3[] Corners;
        public readonly Vec3 Centre;
        public readonly Vec3 Normal;
        public readonly double Area;
        public readonly FaceKind Kind;
        /// <summary>Names this face by its place on its own part, so that paint stays on it when the part moves.</summary>
        public readonly string Key;

        /// <summary>The plate that this face is only the side of, or null.</summary>
        public readonly SurfaceFace Owner;
        /// <summary>Whether this is the dark layer under a raised plate, which a player cannot paint.</summary>
        public readonly bool IsFloor;
        /// <summary>For every edge (from corner i to the next) what lies across it, or null at an open edge.</summary>
        public Neighbour[] Beside { get; internal set; }

        public SurfaceFace(int id, string part, string material, Vec3[] corners, string key, SurfaceFace owner = null, bool isFloor = false)
        {
            Owner = owner;
            IsFloor = isFloor;
            Id = id;
            Part = part;
            Material = material;
            Corners = corners;
            Key = key;
            Centre = Geometry.Mean(corners);
            Vec3 area = Geometry.AreaVector(corners);
            Area = area.Length;
            Normal = area.Normalized();
            Kind = corners.Length == 4 ? FaceKind.Panel : corners.Length == 3 || corners.Length == 5 || corners.Length == 6 || corners.Length == 8 ? FaceKind.Plate : FaceKind.Other;
            Beside = new Neighbour[corners.Length];
        }

        public Vec3 Corner(int i) { return Corners[(i + Corners.Length) % Corners.Length]; }

        /// <summary>Whether a point in the plane of the face lies on it.</summary>
        public bool Holds(Vec3 p)
        {
            for (int i = 0; i < Corners.Length; i++)
                if (Geometry.Cross(Corner(i + 1) - Corner(i), p - Corner(i)).Dot(Normal) < 0.0) return false;
            return true;
        }

        /// <summary>The distance from the middle to the closest edge.</summary>
        public double InnerRadius
        {
            get
            {
                double best = double.MaxValue;
                for (int i = 0; i < Corners.Length; i++) best = Math.Min(best, Geometry.Distance(Centre, Geometry.ClosestOnLine(Centre, Corner(i), Corner(i + 1))));
                return best;
            }
        }

        /// <summary>The radius of a circle with the same area.</summary>
        public double Radius { get { return Math.Sqrt(Area / Math.PI); } }
    }

    /// <summary>
    /// All faces of a design, and what can be told from their shape: which face lies across every edge, and which faces form
    /// one whole, such as all plates of a ball.
    /// </summary>
    public sealed class Surface
    {
        private const double EdgeCellShare = 0.4;   // edges are looked for much closer by than faces
        private const double FlatBend = 0.97;
        private const double SameLine = 0.9;
        private const double FacingAway = -0.2;
        private const double Reach = 0.6;           // how far across a gap a neighbour may lie, as a share of the inner radius
        private const double GrooveShare = 0.04;    // a gap wider than this share is a real groove
        private const double WholeBend = 0.4;       // the sharpest bend inside one whole, such as a beam with six sides
        private const double AlikeArea = 2.2;

        public readonly IReadOnlyList<SurfaceFace> Faces;
        /// <summary>The parts these faces belong to. Empty for a surface that was not made from a design.</summary>
        public readonly IReadOnlyList<SurfacePart> Parts;
        private readonly double _cell;   // about the size of a usual face
        private PlaceIndex<SurfaceFace> _places;
        private Dictionary<SurfaceFace, List<SurfaceFace>> _around;

        /// <summary>A surface of loose faces. It finds out which of them are neighbours.</summary>
        public Surface(IReadOnlyList<SurfaceFace> faces) : this(faces, new SurfacePart[0]) { FindNeighbours(); }

        /// <summary>A surface of loose faces that is only asked what lies where.</summary>
        internal static Surface WithoutNeighbours(IReadOnlyList<SurfaceFace> faces) { return new Surface(faces, new SurfacePart[0]); }

        /// <summary>A surface of parts that know the neighbours of their faces already.</summary>
        internal Surface(IReadOnlyList<SurfacePart> parts) : this(AllFaces(parts), parts) { }

        private Surface(IReadOnlyList<SurfaceFace> faces, IReadOnlyList<SurfacePart> parts)
        {
            Faces = faces;
            Parts = parts;
            double size = 0.0;
            foreach (SurfaceFace face in faces) size += face.Radius;
            _cell = Math.Max(1e-6, faces.Count > 0 ? 4.0 * size / faces.Count : 1.0);
        }

        private static List<SurfaceFace> AllFaces(IReadOnlyList<SurfacePart> parts)
        {
            var faces = new List<SurfaceFace>();
            foreach (SurfacePart part in parts) faces.AddRange(part.Faces);
            return faces;
        }

        /// <summary>The faces by place. Made when something asks for it, because most changes of a design do not.</summary>
        private PlaceIndex<SurfaceFace> Places
        {
            get
            {
                if (_places != null) return _places;
                _places = new PlaceIndex<SurfaceFace>(_cell);
                foreach (SurfaceFace face in Faces) _places.Add(face.Centre, face);
                return _places;
            }
        }

        // ---- Neighbours ----

        private sealed class Edge
        {
            public SurfaceFace Face;
            public Vec3 Along;
        }

        /// <summary>Whether a face can be painted by itself. Sides follow their plate.</summary>
        public static bool IsMain(SurfaceFace face) { return face.Owner == null && !face.IsFloor; }

        private void FindNeighbours()
        {
            var index = new PlaceIndex<Edge>(_cell * EdgeCellShare);
            foreach (SurfaceFace face in Faces)
                if (IsMain(face))
                    for (int i = 0; i < face.Corners.Length; i++)
                    {
                        Vec3 a = face.Corner(i), b = face.Corner(i + 1);
                        index.AddLine(a, b, new Edge { Face = face, Along = (b - a).Normalized() });
                    }
            foreach (SurfaceFace face in Faces)
                if (IsMain(face))
                {
                    double inner = face.InnerRadius;
                    for (int i = 0; i < face.Corners.Length; i++) face.Beside[i] = Across(face, inner, face.Corner(i), face.Corner(i + 1), index);
                }
        }

        private static Neighbour Across(SurfaceFace face, double inner, Vec3 a, Vec3 b, PlaceIndex<Edge> index)
        {
            double bestGap = inner * Reach;
            Vec3 middle = (a + b) * 0.5, along = (b - a).Normalized(), outward = Geometry.Cross(along, face.Normal);
            SurfaceFace best = null;
            foreach (var cell in index.CellsAround(middle, bestGap))
                foreach ((Vec3 from, Vec3 to, Edge edge) in cell)   // an edge can come by twice, which does no harm here
                {
                    if (edge.Face == face || Math.Abs(edge.Along.Dot(along)) < SameLine || edge.Face.Part != face.Part) continue;
                    double facing = face.Normal.Dot(edge.Face.Normal);
                    if (facing < FacingAway) continue;
                    double gap = Geometry.Distance(middle, Geometry.ClosestOnLine(middle, from, to));
                    if (gap >= bestGap) continue;
                    bool behind = (edge.Face.Centre - middle).Dot(outward) < -inner * 0.05;
                    if (facing > FlatBend && behind) continue;
                    bestGap = gap;
                    best = edge.Face;
                }
            if (best == null) return null;
            Bend bend = face.Normal.Dot(best.Normal) > FlatBend ? Bend.Flat : face.Normal.Dot(best.Centre - middle) < 0.0 ? Bend.Ridge : Bend.Valley;
            return new Neighbour(best, bend, bestGap > inner * GrooveShare);
        }

        // ---- Finding faces ----

        /// <summary>The first face a line meets, seen from outside, and how far away. A side gives its plate. Null if the line meets nothing.</summary>
        public SurfaceFace Hit(Vec3 from, Vec3 direction, out double distance)
        {
            distance = double.MaxValue;
            SurfaceFace best = null;
            foreach (SurfaceFace face in Faces)
            {
                double towards = direction.Dot(face.Normal);
                if (towards >= 0.0) continue;
                double t = (face.Centre - from).Dot(face.Normal) / towards;
                if (t <= 0.0 || t >= distance || !face.Holds(from + direction * t)) continue;
                distance = t;
                best = face;
            }
            return best != null && best.Owner != null ? best.Owner : best;
        }

        /// <summary>
        /// The face of this surface that takes the place of a face of a simpler one: close by, on the same part and looking the
        /// same way. It tells which paint the model for far away needs. Null if there is none.
        /// </summary>
        public SurfaceFace Counterpart(SurfaceFace simple)
        {
            const int Widenings = 5;
            double reach = Math.Max(simple.Radius, _cell * 0.5);
            for (int i = 0; i < Widenings; i++, reach *= 2.0)
            {
                SurfaceFace best = null;
                double bestScore = double.MaxValue;
                foreach (SurfaceFace face in Places.Near(simple.Centre, reach))
                {
                    double facing = face.Normal.Dot(simple.Normal);
                    if (!IsMain(face) || face.Part != simple.Part || facing < 0.6) continue;
                    double sizePenalty = Math.Sqrt(Math.Min(1.0, face.Area / simple.Area));   // a large plate says more than a small one
                    double score = Geometry.Distance(face.Centre, simple.Centre) * (2.0 - facing) * (face.Kind == simple.Kind ? 1.0 : 3.0) / sizePenalty;
                    if (score < bestScore) { bestScore = score; best = face; }
                }
                if (best != null) return best;
            }
            return null;
        }

        // ---- What belongs together ----

        /// <summary>The whole that a face belongs to, such as all plates of a ball or all panels of a beam: alike faces, side by side.</summary>
        public List<SurfaceFace> Whole(SurfaceFace start)
        {
            // Plates nearly touch, but windows in a row stand apart. The space to the closest neighbour tells which of the two this is.
            double space = double.MaxValue;
            foreach (SurfaceFace other in AlikeNearby(start)) space = Math.Min(space, EdgeGap(start, other));
            double gap = Math.Max(start.Radius * 0.45, Math.Min(space * 1.3, start.Radius * 2.0));

            var found = new HashSet<SurfaceFace> { start };
            var order = new List<SurfaceFace> { start };
            for (int i = 0; i < order.Count; i++)
                foreach (SurfaceFace other in AlikeNearby(order[i]))
                    if (!found.Contains(other) && EdgeGap(order[i], other) < gap) { found.Add(other); order.Add(other); }
            return order;
        }

        private IEnumerable<SurfaceFace> AlikeNearby(SurfaceFace face)
        {
            double reach = 0.0;
            foreach (Vec3 corner in face.Corners) reach = Math.Max(reach, Geometry.Distance(corner, face.Centre));
            foreach (SurfaceFace other in Places.Near(face.Centre, reach * 3.0))
                if (other != face && IsMain(other) && other.Part == face.Part && other.Kind == face.Kind && other.Area < face.Area * AlikeArea
                    && face.Area < other.Area * AlikeArea && face.Normal.Dot(other.Normal) > WholeBend) yield return other;
        }

        private static double EdgeGap(SurfaceFace a, SurfaceFace b)
        {
            double best = double.MaxValue;
            for (int i = 0; i < a.Corners.Length; i++)
                for (int j = 0; j < b.Corners.Length; j++)
                    best = Math.Min(best, Geometry.Distance((a.Corner(i) + a.Corner(i + 1)) * 0.5, (b.Corner(j) + b.Corner(j + 1)) * 0.5));
            return best;
        }

        /// <summary>Every face in the design with the same shape and size.</summary>
        public List<SurfaceFace> Alike(SurfaceFace face)
        {
            var found = new List<SurfaceFace>();
            foreach (SurfaceFace other in Faces)
                if (IsMain(other) && other.Corners.Length == face.Corners.Length && Math.Abs(other.Area / face.Area - 1.0) < 0.12) found.Add(other);
            return found;
        }

        /// <summary>A face and its mirror images across the middle planes of the design.</summary>
        public List<SurfaceFace> Mirrored(SurfaceFace face, bool x, bool y, bool z)
        {
            var found = new List<SurfaceFace> { face };
            foreach (double sx in x ? new[] { 1.0, -1.0 } : new[] { 1.0 })
                foreach (double sy in y ? new[] { 1.0, -1.0 } : new[] { 1.0 })
                    foreach (double sz in z ? new[] { 1.0, -1.0 } : new[] { 1.0 })
                    {
                        Vec3 p = new Vec3(face.Centre.X * sx, face.Centre.Y * sy, face.Centre.Z * sz), n = new Vec3(face.Normal.X * sx, face.Normal.Y * sy, face.Normal.Z * sz);
                        foreach (SurfaceFace other in Places.Near(p, face.Radius * 0.35))
                            if (IsMain(other) && other.Corners.Length == face.Corners.Length && other.Normal.Dot(n) > 0.95 && Math.Abs(other.Area / face.Area - 1.0) < 0.1 && !found.Contains(other)) found.Add(other);
                    }
            return found;
        }

        /// <summary>The parts whose look can change when a face is painted: its sides, and the faces that share an edge with it.</summary>
        public IReadOnlyList<SurfaceFace> Around(SurfaceFace face)
        {
            if (_around == null)
            {
                _around = new Dictionary<SurfaceFace, List<SurfaceFace>>();
                foreach (SurfaceFace f in Faces) _around[f] = new List<SurfaceFace>();
                foreach (SurfaceFace f in Faces)
                {
                    if (f.Owner != null) _around[f.Owner].Add(f);
                    foreach (Neighbour n in f.Beside) if (n != null) _around[n.Face].Add(f);
                }
            }
            return _around[face];
        }
    }

    /// <summary>Finds things by place, without looking at all of them.</summary>
    internal sealed class PlaceIndex<T> where T : class
    {
        private readonly double _cell;
        private readonly Dictionary<(int, int, int), List<(Vec3 a, Vec3 b, T item)>> _cells = new Dictionary<(int, int, int), List<(Vec3, Vec3, T)>>();

        public PlaceIndex(double cell) { _cell = cell; }

        public void Add(Vec3 p, T item) { Put(Cell(p), p, p, item); }

        /// <summary>Lists a line in every cell it runs through.</summary>
        public void AddLine(Vec3 a, Vec3 b, T item)
        {
            // In short pieces, each with all the cells between its two ends, so that no cell is left out that is only cut at a corner.
            if (Cell(a) == Cell(b)) { Put(Cell(a), a, b, item); return; }
            int pieces = Math.Max(1, (int)Math.Ceiling(Geometry.Distance(a, b) / _cell * 2.0));
            var used = new HashSet<(int, int, int)>();
            (int x, int y, int z) from = Cell(a);
            for (int i = 1; i <= pieces; i++)
            {
                (int x, int y, int z) to = Cell(a + (b - a) * ((double)i / pieces));
                for (int x = Math.Min(from.x, to.x); x <= Math.Max(from.x, to.x); x++)
                    for (int y = Math.Min(from.y, to.y); y <= Math.Max(from.y, to.y); y++)
                        for (int z = Math.Min(from.z, to.z); z <= Math.Max(from.z, to.z); z++)
                            if (used.Add((x, y, z))) Put((x, y, z), a, b, item);
                from = to;
            }
        }

        private (int, int, int) Cell(Vec3 p) { return ((int)Math.Floor(p.X / _cell), (int)Math.Floor(p.Y / _cell), (int)Math.Floor(p.Z / _cell)); }

        private void Put((int, int, int) cell, Vec3 a, Vec3 b, T item)
        {
            List<(Vec3, Vec3, T)> list;
            if (!_cells.TryGetValue(cell, out list)) _cells[cell] = list = new List<(Vec3, Vec3, T)>();
            list.Add((a, b, item));
        }

        /// <summary>Everything within a distance of a place.</summary>
        public IEnumerable<T> Near(Vec3 p, double distance)
        {
            var seen = new HashSet<T>();
            foreach (List<(Vec3 a, Vec3 b, T item)> list in CellsAround(p, distance))
                foreach ((Vec3 a, Vec3 b, T item) in list)
                    if (Geometry.Distance(p, Geometry.ClosestOnLine(p, a, b)) <= distance && seen.Add(item)) yield return item;
        }

        /// <summary>Everything within a distance of a place, and some more, in groups. The same thing can be in several of them.</summary>
        public IEnumerable<List<(Vec3 a, Vec3 b, T item)>> CellsAround(Vec3 p, double distance)
        {
            // Around a very large face there can be more empty cells than cells in use. Then it is quicker to take them all.
            double across = 2.0 * distance / _cell + 1.0;
            if (across * across * across > _cells.Count)
            {
                foreach (List<(Vec3, Vec3, T)> list in _cells.Values) yield return list;
                yield break;
            }
            var reach = new Vec3(distance, distance, distance);
            (int x0, int y0, int z0) = Cell(p - reach);
            (int x1, int y1, int z1) = Cell(p + reach);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++)
                    {
                        List<(Vec3, Vec3, T)> list;
                        if (_cells.TryGetValue((x, y, z), out list)) yield return list;
                    }
        }
    }
}
