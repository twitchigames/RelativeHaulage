using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>The flat outlines that parts are built from. They all lie across the Z axis and run anticlockwise seen from +Z.</summary>
    public static class PartsOutline
    {
        private const double Tiny = 1e-9;

        public static Vec3 Normal(Vec3[] corners)
        {
            Vec3 sum = Vec3.Zero;
            for (int i = 2; i < corners.Length; i++) sum += Geometry.Cross(corners[i - 1] - corners[0], corners[i] - corners[0]);
            return sum.Normalized();
        }

        public static Vec3 Middle(Vec3[] corners)
        {
            Vec3 sum = Vec3.Zero;
            for (int i = 0; i < corners.Length; i++) sum += corners[i];
            return sum / corners.Length;
        }

        /// <summary>A regular outline. Its first side faces +X.</summary>
        public static Vec3[] Regular(int sides, double radius, double z)
        {
            var ring = new Vec3[sides];
            for (int i = 0; i < sides; i++)
            {
                double a = 2.0 * Math.PI * (i - 0.5) / sides;
                ring[i] = new Vec3(radius * Math.Cos(a), radius * Math.Sin(a), z);
            }
            return ring;
        }

        /// <summary>
        /// Eight sides: +X, slanted, +Y, slanted, -X and so on, given by how far each side is from the middle. slant is the
        /// direction that the slanted sides face, from +X. Two of these with the same slant have parallel sides, whatever the
        /// distances, so the walls between them are flat.
        /// </summary>
        public static Vec3[] Slanted(double x, double y, double slanted, double z, double slant)
        {
            double c = Math.Cos(slant), s = Math.Sin(slant);
            double yOnX = (slanted - c * x) / s, xOnY = (slanted - s * y) / c;
            return new[]
            {
                new Vec3(x, -yOnX, z), new Vec3(x, yOnX, z), new Vec3(xOnY, y, z), new Vec3(-xOnY, y, z),
                new Vec3(-x, yOnX, z), new Vec3(-x, -yOnX, z), new Vec3(-xOnY, -y, z), new Vec3(xOnY, -y, z)
            };
        }

        /// <summary>A rectangle with cut corners, with the same eight sides as Slanted.</summary>
        public static Vec3[] CutBox(double x, double y, double cut, double z)
        {
            return Slanted(x, y, (x + y - cut) / Math.Sqrt(2.0), z, Math.PI / 4.0);
        }

        /// <summary>For every side, the way from it to the inside, with length 1. An inset outline has the same ones.</summary>
        public static Vec3[] Inward(Vec3[] corners)
        {
            Vec3 normal = Normal(corners);
            var inward = new Vec3[corners.Length];
            for (int i = 0; i < corners.Length; i++) inward[i] = Geometry.Cross(normal, corners[(i + 1) % corners.Length] - corners[i]).Normalized();
            return inward;
        }

        public static double InnerRadius(Vec3[] corners) { return InnerRadius(corners, Inward(corners)); }

        public static double InnerRadius(Vec3[] corners, Vec3[] inward)
        {
            Vec3 middle = Middle(corners);
            double least = double.MaxValue;
            for (int i = 0; i < corners.Length; i++) least = Math.Min(least, (middle - corners[i]).Dot(inward[i]));
            return least;
        }

        /// <summary>The outline with every side moved inward by the same distance.</summary>
        private static Vec3[] Inset(Vec3[] corners, Vec3[] inward, double distance)
        {
            var moved = new Vec3[corners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                Vec3 u = inward[i == 0 ? corners.Length - 1 : i - 1], v = inward[i];
                moved[i] = corners[i] + (u + v) * (distance / Math.Max(1.0 + u.Dot(v), Tiny));
            }
            return moved;
        }

        /// <summary>The same, but by less if the outline is too narrow somewhere to keep all its sides.</summary>
        public static Vec3[] InsetSafely(Vec3[] corners, Vec3[] inward, double distance)
        {
            for (int tries = 0; tries < 12; tries++, distance *= 0.6)
            {
                Vec3[] moved = Inset(corners, inward, distance);
                bool whole = true;
                for (int i = 0; i < corners.Length && whole; i++)
                {
                    int j = i + 1 == corners.Length ? 0 : i + 1;
                    Vec3 side = corners[j] - corners[i];
                    whole = (moved[j] - moved[i]).Dot(side) > 0.1 * side.SqrLength;
                }
                if (whole) return moved;
            }
            return corners;
        }

        /// <summary>Whether an outline lies inside another one in the same plane, or right on its edge.</summary>
        public static bool Contains(Vec3[] outer, Vec3[] inner, double tolerance)
        {
            Vec3[] inward = Inward(outer);
            for (int i = 0; i < outer.Length; i++)
                foreach (Vec3 p in inner)
                    if ((p - outer[i]).Dot(inward[i]) < -tolerance) return false;
            return true;
        }

        // ---- The ball of hexagons ----

        /// <summary>One flat tile of a ball with radius 1, which touches the ball at Middle.</summary>
        public sealed class Tile
        {
            public readonly Vec3 Middle;
            public readonly Vec3[] Corners;
            public Tile(Vec3 middle, Vec3[] corners) { Middle = middle; Corners = corners; }
        }

        private static readonly Dictionary<int, Tile[]> Balls = new Dictionary<int, Tile[]>();

        /// <summary>The smallest box along the axes that holds every corner.</summary>
        public static void Bounds(IReadOnlyList<PartFace> faces, out Vec3 low, out Vec3 high)
        {
            double x0 = double.MaxValue, y0 = x0, z0 = x0, x1 = double.MinValue, y1 = x1, z1 = x1;
            foreach (PartFace f in faces)
                foreach (Vec3 c in f.Corners)
                {
                    x0 = Math.Min(x0, c.X); y0 = Math.Min(y0, c.Y); z0 = Math.Min(z0, c.Z);
                    x1 = Math.Max(x1, c.X); y1 = Math.Max(y1, c.Y); z1 = Math.Max(z1, c.Z);
                }
            low = new Vec3(x0, y0, z0);
            high = new Vec3(x1, y1, z1);
        }

        /// <summary>
        /// A ball of flat hexagons, with the twelve pentagons that geometry forces on any such ball. It has 10 n² + 2 tiles.
        /// Every corner is where the planes of three tiles cross, so the tiles are flat and share their corners exactly.
        /// </summary>
        public static Tile[] Ball(int n)
        {
            lock (Balls)
            {
                Tile[] tiles;
                if (!Balls.TryGetValue(n, out tiles)) Balls[n] = tiles = BuildBall(n);
                return tiles;
            }
        }

        private static Tile[] BuildBall(int n)
        {
            PlatonicSolid solid = PlatonicSolid.Of(SolidKind.Icosahedron);
            var points = new List<Vec3>();
            var ids = new Dictionary<(long, long, long), int>();
            var around = new List<List<Vec3>>();
            Func<Vec3, int> idOf = p =>
            {
                Vec3 u = p.Normalized();
                var key = ((long)Math.Round(u.X * 1e6), (long)Math.Round(u.Y * 1e6), (long)Math.Round(u.Z * 1e6));
                int id;
                if (!ids.TryGetValue(key, out id)) { ids[key] = id = points.Count; points.Add(u); around.Add(new List<Vec3>()); }
                return id;
            };
            Action<int, int, int> meet = (i, j, k) =>
            {
                Vec3 a = points[i], b = points[j], c = points[k], bc = Geometry.Cross(b, c);
                Vec3 corner = (bc + Geometry.Cross(c, a) + Geometry.Cross(a, b)) / a.Dot(bc);
                around[i].Add(corner); around[j].Add(corner); around[k].Add(corner);
            };
            foreach (Vec3 f in solid.FaceNormals)
            {
                // The face's three corners, and a triangular grid of points between them.
                var t = new List<Vec3>(solid.Vertices);
                t.Sort((p, q) => q.Dot(f).CompareTo(p.Dot(f)));
                Func<int, int, int> grid = (u, v) => idOf(t[0] * (n - u - v) + t[1] * u + t[2] * v);
                for (int u = 0; u < n; u++)
                    for (int v = 0; u + v < n; v++)
                    {
                        meet(grid(u, v), grid(u + 1, v), grid(u, v + 1));
                        if (u + v < n - 1) meet(grid(u + 1, v), grid(u + 1, v + 1), grid(u, v + 1));
                    }
            }
            var tiles = new Tile[points.Count];
            for (int i = 0; i < tiles.Length; i++) tiles[i] = new Tile(points[i], InOrder(points[i], around[i]));
            return tiles;
        }

        private static Vec3[] InOrder(Vec3 middle, List<Vec3> corners)
        {
            Vec3 x = Geometry.Cross(Math.Abs(middle.Y) < 0.9 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0), middle).Normalized();
            Vec3 y = Geometry.Cross(middle, x);
            corners.Sort((p, q) => Math.Atan2(p.Dot(y), p.Dot(x)).CompareTo(Math.Atan2(q.Dot(y), q.Dot(x))));
            return corners.ToArray();
        }
    }
}
