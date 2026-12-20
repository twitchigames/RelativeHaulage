using System;
using System.Collections.Generic;
using System.Linq;

namespace RelativisticTrader.Core
{
    /// <summary>How the skin of a part is divided into plates. The numbers are saved in design files, so they never change and are never used again for another one.</summary>
    public enum PartTiling { Hexagons = 1, Squares = 2, Bricks = 3, Planks = 4, Bands = 5, Triangles = 6, Diamonds = 7, Scales = 8, Smooth = 9 }

    /// <summary>The tiling the player chose for a part, and how fine it is. 1 is the usual size of the plates and 2 is half of it.</summary>
    public sealed class PartSkin
    {
        public readonly PartTiling Tiling;
        public readonly double Fineness;

        public PartSkin(PartTiling tiling, double fineness) { Tiling = tiling; Fineness = fineness; }
    }

    /// <summary>
    /// Divides a surface into flat plates. A wall is given as a rectangle of which the builder knows the place of every point,
    /// and a ball as rings and triangles. Every plate is flat and convex, and the left mirrors the right.
    /// </summary>
    internal static class PartsTiling
    {
        private const double Tiny = 1e-9;

        // ---- Walls ----

        // The length and the width of one plate, in sizes of a square one with about the same area.
        private const double BrickLength = 1.55, BrickWidth = .75, PlankLength = 3.2, PlankWidth = .42, BandLength = .5;
        private const double ScaleLength = .75, TriangleWidth = 1.4, DiamondWidth = 1.2, DiamondLength = 1.8, BallDiamondWidth = 1.9;
        private const double HexagonWidth = 1.08, RowShare = 0.8660254037844386;   // how far apart rows of hexagons or triangles lie, in widths
        private const int MostWalls = 400;

        /// <summary>The plates of one wall.</summary>
        internal sealed class Wall
        {
            public readonly Vec3[][] Plates;
            /// <summary>How far along the wall the middle of each plate is.</summary>
            public readonly double[] Along;
            /// <summary>The number of corners of all plates together.</summary>
            public readonly int Corners;

            public Wall(Vec3[][] plates)
            {
                Plates = plates;
                Along = Array.ConvertAll(plates, p => PartsOutline.Middle(p).Y);
                foreach (Vec3[] p in plates) Corners += p.Length;
            }
        }

        private static readonly Dictionary<(PartTiling, int, int, bool, bool, bool), Wall> Walls = new Dictionary<(PartTiling, int, int, bool, bool, bool), Wall>();

        /// <summary>
        /// The plates of a wall, with X across and Y along it, both from 0 to 1. square is the size of a square plate, in the
        /// same unit as the width and the length. strip is the number of the side if this is one narrow side of a round body,
        /// where the rows are shifted from side to side, or -1 for a wall of its own.
        /// </summary>
        public static Wall OfWall(PartTiling tiling, double width, double length, double square, int strip)
        {
            bool isStrip = strip >= 0, shifted = isStrip && strip % 2 == 1;
            bool liesAcross = !isStrip && width > length && (tiling == PartTiling.Bricks || tiling == PartTiling.Planks || tiling == PartTiling.Bands);
            if (liesAcross) (width, length) = (length, width);
            Func<double, double, int> count = (size, plate) => (int)Math.Max(1.0, Math.Round(size / (plate * square)));
            Func<double, double, int> even = (size, plate) => 2 * (int)Math.Max(1.0, Math.Round(size / (plate * square * 2.0)));
            Func<double, double, int> odd = (size, plate) => isStrip ? 1 : 2 * (int)Math.Max(0.0, Math.Round((size / (plate * square) - 1.0) / 2.0)) + 1;   // so that the first row is like the last
            int across, along;
            switch (tiling)
            {
                case PartTiling.Bricks: across = odd(width, BrickWidth); along = count(length, isStrip ? Math.Max(BrickLength, width / square) : BrickLength); break;
                case PartTiling.Planks: across = odd(width, PlankWidth); along = count(length, isStrip ? Math.Max(PlankLength, 3.0 * width / square) : PlankLength); break;
                case PartTiling.Bands: across = 1; along = count(length, BandLength); break;
                case PartTiling.Scales: across = isStrip ? 1 : count(width, 1.0); along = count(length, ScaleLength); break;
                case PartTiling.Hexagons: across = count(width, HexagonWidth); along = even(length, HexagonWidth * RowShare); break;
                case PartTiling.Triangles: across = count(width, TriangleWidth); along = isStrip ? count(length, TriangleWidth * RowShare) : even(length, TriangleWidth * RowShare); break;
                case PartTiling.Diamonds: across = even(width, DiamondWidth / 2.0); along = isStrip ? count(length, DiamondLength / 2.0) : even(length, DiamondLength / 2.0); break;
                default: across = count(width, 1.0); along = count(length, 1.0); break;
            }
            lock (Walls)
            {
                Wall wall;
                var key = (tiling, across, along, shifted, isStrip, liesAcross);
                if (!Walls.TryGetValue(key, out wall))
                {
                    if (Walls.Count >= MostWalls) Walls.Clear();
                    IEnumerable<Vec3[]> plates = Plates(tiling, across, along, shifted, isStrip);
                    Walls[key] = wall = new Wall((liesAcross ? plates.Select(Swapped) : plates).ToArray());
                }
                return wall;
            }
        }

        private static Vec3[] Swapped(Vec3[] plate) { return Array.ConvertAll(plate, p => new Vec3(p.Y, p.X, 0.0)).Reverse().ToArray(); }

        private static IEnumerable<Vec3[]> Plates(PartTiling tiling, int across, int along, bool shifted, bool isStrip)
        {
            switch (tiling)
            {
                case PartTiling.Hexagons: return Clipped(Hexagons(across, along));
                case PartTiling.Triangles: return Clipped(Triangles(across, along));
                case PartTiling.Diamonds: return Clipped(Diamonds(across, along));
                case PartTiling.Scales: return isStrip ? Rows(1, along, shifted) : Rows(along, across, false).Select(Swapped);
                case PartTiling.Bands: return Rows(1, along, false);
                default: return Rows(across, along, shifted);
            }
        }

        /// <summary>Rows side by side of plates that follow each other along the wall. Every other row is shifted by half a plate.</summary>
        private static IEnumerable<Vec3[]> Rows(int rows, int plates, bool firstIsShifted)
        {
            for (int r = 0; r < rows; r++)
            {
                bool isShifted = r % 2 == 1 != firstIsShifted;
                for (int i = 0; i < (isShifted ? plates + 1 : plates); i++)
                {
                    double from = isShifted ? Math.Max(0.0, i - 0.5) : i, to = isShifted ? Math.Min(plates, i + 0.5) : i + 1.0;
                    yield return Rectangle((double)r / rows, (r + 1.0) / rows, from / plates, to / plates);
                }
            }
        }

        private static Vec3[] Rectangle(double x0, double x1, double y0, double y1) { return new[] { new Vec3(x0, y0, 0), new Vec3(x1, y0, 0), new Vec3(x1, y1, 0), new Vec3(x0, y1, 0) }; }

        private static IEnumerable<Vec3[]> Hexagons(int across, int rows)
        {
            double a = 0.5 / across, h = 1.0 / rows;
            for (int row = 0; row <= rows; row++)
                for (int i = 0; i <= across; i++)
                {
                    double x = (i + row % 2 * 0.5) / across, y = row * h;
                    yield return new[] { new Vec3(x, y - h * 2 / 3, 0), new Vec3(x + a, y - h / 3, 0), new Vec3(x + a, y + h / 3, 0), new Vec3(x, y + h * 2 / 3, 0), new Vec3(x - a, y + h / 3, 0), new Vec3(x - a, y - h / 3, 0) };
                }
        }

        private static IEnumerable<Vec3[]> Triangles(int across, int rows)
        {
            for (int row = 0; row < rows; row++)
            {
                double y0 = (double)row / rows, y1 = (row + 1.0) / rows;
                for (int i = 0; i <= 2 * across; i++)
                {
                    double x = (i - 0.5) / 2.0 / across + 0.25 / across, half = 0.5 / across;   // the middle of the triangle
                    bool isUp = (i + row) % 2 == 1;
                    yield return isUp ? new[] { new Vec3(x - half, y0, 0), new Vec3(x + half, y0, 0), new Vec3(x, y1, 0) } : new[] { new Vec3(x, y0, 0), new Vec3(x + half, y1, 0), new Vec3(x - half, y1, 0) };
                }
            }
        }

        private static IEnumerable<Vec3[]> Diamonds(int across, int along)
        {
            for (int i = 0; i <= across; i++)
                for (int j = 0; j <= along; j++)
                    if ((i + j) % 2 == 0)   // so that even the smallest wall has a whole one in its middle
                        yield return new[] { new Vec3((double)i / across, (j - 1.0) / along, 0), new Vec3((i + 1.0) / across, (double)j / along, 0), new Vec3((double)i / across, (j + 1.0) / along, 0), new Vec3((i - 1.0) / across, (double)j / along, 0) };
        }

        /// <summary>Cuts off what lies outside the wall.</summary>
        private static IEnumerable<Vec3[]> Clipped(IEnumerable<Vec3[]> plates)
        {
            foreach (Vec3[] plate in plates)
            {
                List<Vec3> left = Cut(Cut(Cut(Cut(plate.ToList(), p => p.X), p => 1.0 - p.X), p => p.Y), p => 1.0 - p.Y);
                if (left.Count >= 3 && Geometry.AreaVector(left).Length > Tiny) yield return left.ToArray();
            }
        }

        private static List<Vec3> Cut(List<Vec3> plate, Func<Vec3, double> inside)
        {
            var left = new List<Vec3>();
            for (int i = 0; i < plate.Count; i++)
            {
                Vec3 p = plate[i], q = plate[(i + 1) % plate.Count];
                double a = inside(p), b = inside(q);
                if (a >= -Tiny) left.Add(p);
                if ((a > Tiny && b < -Tiny) || (a < -Tiny && b > Tiny)) left.Add(p + (q - p) * (a / (a - b)));
            }
            return left;
        }

        // ---- Balls ----

        private static readonly Dictionary<(PartTiling, int), PartsOutline.Tile[]> Balls = new Dictionary<(PartTiling, int), PartsOutline.Tile[]>();

        /// <summary>The plates of a ball with radius 1. plates is the same measure of fineness as for PartsOutline.Ball, which makes the hexagons.</summary>
        public static PartsOutline.Tile[] OfBall(PartTiling tiling, int plates)
        {
            if (tiling == PartTiling.Hexagons) return PartsOutline.Ball(plates);
            if (tiling == PartTiling.Smooth) return PartsOutline.Ball(4);
            lock (Balls)
            {
                PartsOutline.Tile[] tiles;
                if (!Balls.TryGetValue((tiling, plates), out tiles)) Balls[(tiling, plates)] = tiles = BallPlates(tiling, 1.12 / plates).ToArray();
                return tiles;
            }
        }

        private static IEnumerable<PartsOutline.Tile> BallPlates(PartTiling tiling, double square)
        {
            switch (tiling)
            {
                case PartTiling.Triangles: return BallTriangles((int)Math.Round(0.84 / square));
                case PartTiling.Diamonds: return BallDiamonds(8 * (int)Math.Round(2.0 * Math.PI / (8.0 * square * BallDiamondWidth)));
                case PartTiling.Bricks: return BallRows(square * BrickWidth, square * BrickLength, true);
                case PartTiling.Planks: return BallRows(square * 0.5, square * 2.0, true);
                case PartTiling.Bands: return BallRows(square * BandLength, square * 2.0, false);
                case PartTiling.Scales: return BallRows(square * 0.8, square, true);
                default: return BallRows(square, square, false);
            }
        }

        private static PartsOutline.Tile Flat(params Vec3[] corners) { return new PartsOutline.Tile(Geometry.Mean(corners).Normalized(), corners); }

        private static Vec3 OnBall(double radius, double height, double angle) { return new Vec3(radius * Math.Cos(angle), height, -radius * Math.Sin(angle)); }

        /// <summary>
        /// Rows from pole to pole, with an eight-sided plate on each pole. Shifted rows have as many plates as fit. In the others
        /// the plates lie above each other, and halve their number where they would get too narrow.
        /// </summary>
        private static IEnumerable<PartsOutline.Tile> BallRows(double height, double width, bool shifted)
        {
            const int PoleSides = 8;
            int rows = 2 * (int)Math.Round((Math.PI / height - 2.0) / 2.0) + 1, most = 16 * (int)Math.Max(1.0, Math.Round(2.0 * Math.PI / (16.0 * width)));
            double pole = Math.Max(height * 0.8, width * 0.5), step = (Math.PI - 2.0 * pole) / rows;
            for (int row = 0; row < rows; row++)
            {
                double low = -Math.PI / 2.0 + pole + row * step, middle = Math.Cos(low + step / 2.0), round = 2.0 * Math.PI * middle;
                int plates = 4 * (int)Math.Max(2.0, Math.Round(round / (4.0 * width)));
                if (!shifted)
                {
                    plates = most;
                    while (plates > PoleSides && round / plates < width * 0.7) plates /= 2;
                }
                double r0 = Math.Cos(low), h0 = Math.Sin(low), r1 = Math.Cos(low + step), h1 = Math.Sin(low + step), turn = shifted && row % 2 == 1 ? 0.5 : 0.0;
                for (int i = 0; i < plates; i++)
                {
                    double a = 2.0 * Math.PI * (i + turn) / plates, b = 2.0 * Math.PI * (i + turn + 1.0) / plates;
                    yield return Flat(OnBall(r0, h0, a), OnBall(r0, h0, b), OnBall(r1, h1, b), OnBall(r1, h1, a));
                }
            }
            foreach (int side in new[] { -1, 1 })
                yield return Flat(Enumerable.Range(0, PoleSides).Select(i => OnBall(Math.Sin(pole), side * Math.Cos(pole), side * 2.0 * Math.PI * (i + 0.5) / PoleSides)).ToArray());
        }

        private static IEnumerable<PartsOutline.Tile> BallTriangles(int n)
        {
            PlatonicSolid solid = PlatonicSolid.Of(SolidKind.Icosahedron);
            foreach (Vec3 f in solid.FaceNormals)
            {
                Vec3[] t = solid.Vertices.OrderByDescending(p => p.Dot(f)).Take(3).ToArray();
                if (Geometry.Cross(t[1] - t[0], t[2] - t[0]).Dot(f) < 0.0) t = new[] { t[0], t[2], t[1] };
                Func<int, int, Vec3> at = (u, v) => (t[0] * (n - u - v) + t[1] * u + t[2] * v).Normalized();
                for (int u = 0; u < n; u++)
                    for (int v = 0; u + v < n; v++)
                    {
                        yield return Flat(at(u, v), at(u + 1, v), at(u, v + 1));
                        if (u + v < n - 1) yield return Flat(at(u + 1, v), at(u + 1, v + 1), at(u, v + 1));
                    }
            }
        }

        /// <summary>
        /// A net of diamonds, which get smaller towards the poles in the same way in both directions, as on the map of Mercator.
        /// The corners lie a little off the ball, just so much that each diamond is flat: its lowest and its highest corner and
        /// the middle between the other two are on one line.
        /// </summary>
        private static IEnumerable<PartsOutline.Tile> BallDiamonds(int around)
        {
            const double LeastRadius = 0.3;   // the rest of the way to the pole is one plate
            double half = Math.PI / around;
            Func<int, double> radius = k => 1.0 / Math.Cosh(k * half), height = k => Math.Tanh(k * half);
            var scale = new List<double> { 1.0, Math.Cos(half) / radius(1) };
            int last = 1;
            while (radius(last) > LeastRadius)
            {
                // The line from the corner below through the middle meets the way out to the next ring.
                double x0 = scale[last - 1] * radius(last - 1), y0 = scale[last - 1] * height(last - 1), dx = scale[last] * radius(last) * Math.Cos(half) - x0, dy = scale[last] * height(last) - y0;
                last++;
                scale.Add((x0 * dy - y0 * dx) / (radius(last) * dy - height(last) * dx));
            }
            Func<int, double, Vec3> corner = (k, step) => OnBall(scale[Math.Abs(k)] * radius(k), scale[Math.Abs(k)] * height(k), step * half);
            for (int k = -last; k <= last; k++)
                for (int i = 0; i < around; i++)
                {
                    double at = 2.0 * i + (k % 2 != 0 ? 1.0 : 0.0);
                    if (k == -last) yield return Flat(corner(k, at - 1), corner(k, at + 1), corner(k + 1, at));
                    else if (k == last) yield return Flat(corner(k - 1, at), corner(k, at + 1), corner(k, at - 1));
                    else yield return Flat(corner(k - 1, at), corner(k, at + 1), corner(k + 1, at), corner(k, at - 1));
                }
            double odd = last % 2 != 0 ? 0.0 : 1.0;
            yield return Flat(Enumerable.Range(0, around).Select(i => corner(last, 2.0 * i + odd)).ToArray());
            yield return Flat(Enumerable.Range(0, around).Select(i => corner(-last, -2.0 * i + odd)).ToArray());
        }
    }
}
