using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    public enum SolidKind { Tetrahedron, Cube, Octahedron, Dodecahedron, Icosahedron }

    /// <summary>
    /// One of the five Platonic solids as a wireframe: unit-length vertices, the edges between them, and for each edge the
    /// faces it borders, so a drawing can tell which edges are on the near side. No Unity types.
    /// </summary>
    public sealed class PlatonicSolid
    {
        public readonly SolidKind Kind;
        public readonly Vec3[] Vertices;        // each of length 1
        public readonly int[,] Edges;           // [edge, 0 or 1] is a vertex index
        public readonly Vec3[] FaceNormals;     // each of length 1, pointing outward
        public readonly int[][] EdgeFaces;      // for each edge, the faces (indices into FaceNormals) that it borders

        public int EdgeCount { get { return Edges.GetLength(0); } }

        private PlatonicSolid(SolidKind kind, Vec3[] vertices, Vec3[] faceNormals)
        {
            Kind = kind;
            FaceNormals = new Vec3[faceNormals.Length];
            for (int f = 0; f < faceNormals.Length; f++) FaceNormals[f] = faceNormals[f].Normalized();

            // A face holds the vertices that lie furthest along its normal.
            var faceVertices = new List<int>[faceNormals.Length];
            Vec3[] unit = new Vec3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++) unit[i] = vertices[i].Normalized();
            for (int f = 0; f < faceNormals.Length; f++)
            {
                double best = double.MinValue;
                for (int i = 0; i < unit.Length; i++) best = Math.Max(best, unit[i].Dot(FaceNormals[f]));
                faceVertices[f] = new List<int>();
                for (int i = 0; i < unit.Length; i++) if (unit[i].Dot(FaceNormals[f]) > best - 1e-6) faceVertices[f].Add(i);
            }

            // An edge joins the two vertices that are closest together.
            double shortest = double.MaxValue;
            for (int a = 0; a < unit.Length; a++)
                for (int b = a + 1; b < unit.Length; b++)
                    shortest = Math.Min(shortest, (unit[a] - unit[b]).Length);

            var edges = new List<int[]>();
            var edgeFaces = new List<int[]>();
            for (int a = 0; a < unit.Length; a++)
                for (int b = a + 1; b < unit.Length; b++)
                {
                    if ((unit[a] - unit[b]).Length > shortest * (1.0 + 1e-6)) continue;
                    edges.Add(new[] { a, b });
                    var faces = new List<int>();
                    for (int f = 0; f < faceVertices.Length; f++)
                        if (faceVertices[f].Contains(a) && faceVertices[f].Contains(b)) faces.Add(f);
                    edgeFaces.Add(faces.ToArray());
                }

            Vertices = unit;
            Edges = new int[edges.Count, 2];
            for (int e = 0; e < edges.Count; e++) { Edges[e, 0] = edges[e][0]; Edges[e, 1] = edges[e][1]; }
            EdgeFaces = edgeFaces.ToArray();
        }

        private static readonly double Phi = (1.0 + Math.Sqrt(5.0)) / 2.0;

        private static readonly PlatonicSolid[] Cache = new PlatonicSolid[5];

        public static PlatonicSolid Of(SolidKind kind)
        {
            int k = (int)kind;
            if (Cache[k] == null) Cache[k] = Build(kind);
            return Cache[k];
        }

        private static PlatonicSolid Build(SolidKind kind)
        {
            double p = Phi, q = 1.0 / Phi;
            switch (kind)
            {
                case SolidKind.Tetrahedron:
                {
                    var v = new[] { new Vec3(1, 1, 1), new Vec3(1, -1, -1), new Vec3(-1, 1, -1), new Vec3(-1, -1, 1) };
                    return new PlatonicSolid(kind, v, new[] { -v[0], -v[1], -v[2], -v[3] });
                }
                case SolidKind.Cube:
                {
                    var v = new List<Vec3>();
                    foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) v.Add(new Vec3(x, y, z));
                    var n = new[] { new Vec3(1, 0, 0), new Vec3(-1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, -1, 0), new Vec3(0, 0, 1), new Vec3(0, 0, -1) };
                    return new PlatonicSolid(kind, v.ToArray(), n);
                }
                case SolidKind.Octahedron:
                {
                    var v = new[] { new Vec3(1, 0, 0), new Vec3(-1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, -1, 0), new Vec3(0, 0, 1), new Vec3(0, 0, -1) };
                    var n = new List<Vec3>();
                    foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) n.Add(new Vec3(x, y, z));
                    return new PlatonicSolid(kind, v, n.ToArray());
                }
                case SolidKind.Icosahedron:
                    return new PlatonicSolid(kind, IcosahedronVertices(p), DodecahedronVertices(p, q));
                default:
                    return new PlatonicSolid(kind, DodecahedronVertices(p, q), IcosahedronVertices(p));
            }
        }

        private static Vec3[] IcosahedronVertices(double p)
        {
            var v = new List<Vec3>();
            foreach (int a in new[] { -1, 1 })
                foreach (int b in new[] { -1, 1 })
                {
                    v.Add(new Vec3(0, a, b * p));
                    v.Add(new Vec3(a, b * p, 0));
                    v.Add(new Vec3(b * p, 0, a));
                }
            return v.ToArray();
        }

        private static Vec3[] DodecahedronVertices(double p, double q)
        {
            var v = new List<Vec3>();
            foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) v.Add(new Vec3(x, y, z));
            foreach (int a in new[] { -1, 1 })
                foreach (int b in new[] { -1, 1 })
                {
                    v.Add(new Vec3(0, a * p, b * q));
                    v.Add(new Vec3(a * p, b * q, 0));
                    v.Add(new Vec3(b * q, 0, a * p));
                }
            return v.ToArray();
        }

        /// <summary>
        /// The solid that stands for a station: a shipyard is an icosahedron, otherwise it follows the economy's "solid" in its
        /// file. An economy that names no solid, or one that does not exist, gets one picked from its place in the list so that
        /// different economies still look different.
        /// </summary>
        public static SolidKind ForStation(int economy, bool shipyard)
        {
            if (shipyard) return SolidKind.Icosahedron;
            SolidKind kind;
            if (Enum.TryParse(GoodsCatalog.Economies[economy].Solid, true, out kind) && Enum.IsDefined(typeof(SolidKind), kind)) return kind;
            return (SolidKind)(economy % 4);   // the four that are not the shipyard's
        }
    }
}
