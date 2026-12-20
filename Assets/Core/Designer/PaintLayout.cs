using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>A place on a picture: U to the right and V upwards, both from 0 to 1 over the picture.</summary>
    public readonly struct PicturePoint
    {
        public readonly double U;
        public readonly double V;
        public PicturePoint(double u, double v) { U = u; V = v; }
    }

    /// <summary>
    /// Puts a design from a sheet on a face, so that the lines of the design follow the edges of the face. Every style has a sheet
    /// with the same layout: eight squares with designs for plates at the top (six for hexagons, one for pentagons, one for
    /// octagons), and below them strips for panels, from wide to narrow, that repeat sideways.
    /// </summary>
    public static class PaintLayout
    {
        private const double Sheet = 2048.0;
        private const double Cell = 512.0;
        private const double PlateRadius = 246.0;
        private const double Bleed = 2.0;       // keeps the colour of the next strip out
        private const int HexagonDesigns = 6;
        private const int PentagonCell = 6;
        private const int OctagonCell = 7;
        private const double PlainRow = 1984.0; // the middle of the narrowest strip, for faces without a design of their own

        // Plain designs come up more often than busy ones.
        private static readonly int[] CalmOrder = { 0, 1, 0, 3, 1, 2, 0, 5, 1, 4, 3, 0 };

        private readonly struct Strip
        {
            public readonly double WidestShare, Top, High, Panel;
            public Strip(double widestShare, double top, double high, double panel) { WidestShare = widestShare; Top = top; High = high; Panel = panel; }
        }

        // For panels at least this wide, as a share of the size of the design: where the strip is, how high, and how long one panel is.
        private static readonly Strip[] Strips =
        {
            new Strip(1.0 / 130.0, 1024.0, 512.0, 1024.0), new Strip(1.0 / 320.0, 1536.0, 256.0, 512.0),
            new Strip(1.0 / 1000.0, 1792.0, 128.0, 256.0), new Strip(0.0, 1920.0, 128.0, 256.0)
        };

        /// <summary>How many designs a player can step through on a face.</summary>
        public static int DesignCount(IReadOnlyList<Vec3> corners)
        {
            return corners.Count == 6 || corners.Count == 3 ? HexagonDesigns : corners.Count == 4 ? 4 : 1;
        }

        /// <summary>The place on the sheet for every corner of a face. size is how large designs of this kind are, in metres.</summary>
        public static PicturePoint[] Lay(IReadOnlyList<Vec3> corners, double size, int design, int turn)
        {
            switch (corners.Count)
            {
                case 3: return LayTriangle(corners, size, design, turn);
                case 4: return LayPanel(corners, size, design, turn);
                case 5: return LayPlate(corners, size, PentagonCell, turn);
                case 6: return LayPlate(corners, size, HexagonCell(corners, size, design), turn);
                case 8: return LayPlate(corners, size, OctagonCell, turn);
                default: return LayPlain(corners, size);
            }
        }

        private static PicturePoint OnSheet(double x, double fromTop) { return new PicturePoint(x / Sheet, 1.0 - fromTop / Sheet); }

        private static int HexagonCell(IReadOnlyList<Vec3> corners, double size, int design)
        {
            return design >= 0 ? design % HexagonDesigns : CalmOrder[PlaceNumber(corners, size) % CalmOrder.Length];
        }

        /// <summary>A triangle shows one sixth of a design for hexagons, with its top corner in the middle of the design.</summary>
        private static PicturePoint[] LayTriangle(IReadOnlyList<Vec3> corners, double size, int design, int turn)
        {
            const double Sixth = Math.PI / 3.0;
            int top = TopCorner(corners, size), cell = HexagonCell(corners, size, design);
            var places = new PicturePoint[3];
            places[top] = OnPlate(cell, 0.0, 0.0);
            places[(top + 1) % 3] = OnPlate(cell, 1.0, turn * Sixth);
            places[(top + 2) % 3] = OnPlate(cell, 1.0, (turn + 1) * Sixth);
            return places;
        }

        private static int TopCorner(IReadOnlyList<Vec3> corners, double size)
        {
            int top = 0;
            for (int i = 1; i < corners.Count; i++) if (Height(corners[i]) > Height(corners[top]) + size * 0.05) top = i;
            return top;
        }

        /// <summary>A place on one of the squares at the top of the sheet: how far from its middle (1 is at the corners of the design) and at what angle.</summary>
        private static PicturePoint OnPlate(int cell, double radius, double angle)
        {
            return OnSheet(Cell * (cell % 4 + 0.5) - radius * PlateRadius * Math.Sin(angle), Cell * (cell / 4 + 0.5) - radius * PlateRadius * Math.Cos(angle));
        }

        private static PicturePoint[] LayPlate(IReadOnlyList<Vec3> corners, double size, int cell, int turn)
        {
            int n = corners.Count, first = TopCorner(corners, size);
            var places = new PicturePoint[n];
            for (int i = 0; i < n; i++) places[i] = OnPlate(cell, 1.0, 2.0 * Math.PI * (i - first + turn) / n);
            return places;
        }

        /// <summary>Ranks corners, so that the design stands upright: the highest first, then the furthest to the side.</summary>
        private static double Height(Vec3 corner) { return corner.Y * 1000.0 + corner.X; }

        private static PicturePoint[] LayPanel(IReadOnlyList<Vec3> c, double size, int design, int turn)
        {
            double a = (Geometry.Distance(c[0], c[1]) + Geometry.Distance(c[2], c[3])) / 2.0, b = (Geometry.Distance(c[1], c[2]) + Geometry.Distance(c[3], c[0])) / 2.0;
            int turned = (b > a) != (turn % 2 == 1) ? 1 : 0;   // panels run along the longer side
            double length = turned == 1 ? b : a, wide = Math.Max(turned == 1 ? a : b, 1e-9);
            Strip strip = StripFor(wide, size);
            double panels = Math.Max(1.0, Math.Round(length / wide * strip.High / strip.Panel));
            int start = (design >= 0 ? design : PlaceNumber(c, size)) % (int)(Sheet / strip.Panel);
            var places = new PicturePoint[4];
            for (int i = 0; i < 4; i++)
            {
                int k = (i + 4 - turned) % 4;
                double x = k == 1 || k == 2 ? 1.0 : 0.0, y = k < 2 ? 1.0 : 0.0;
                places[i] = OnSheet((start + x * panels) * strip.Panel, strip.Top + Bleed + (strip.High - 2.0 * Bleed) * y);
            }
            return places;
        }

        private static Strip StripFor(double wide, double size)
        {
            foreach (Strip strip in Strips) if (wide >= strip.WidestShare * size) return strip;
            return Strips[Strips.Length - 1];
        }

        private static PicturePoint[] LayPlain(IReadOnlyList<Vec3> corners, double size)
        {
            Vec3 normal = Geometry.AreaVector(corners).Normalized(), centre = Geometry.Mean(corners);
            Vec3 side = Math.Abs(normal.Y) > 0.98 ? new Vec3(1.0, 0.0, 0.0) : Geometry.Cross(new Vec3(0.0, 1.0, 0.0), normal).Normalized();
            var places = new PicturePoint[corners.Count];
            for (int i = 0; i < places.Length; i++) places[i] = OnSheet((corners[i] - centre).Dot(side) / size * 12.0 * Sheet, PlainRow);
            return places;
        }

        /// <summary>The same number for places that mirror each other, so that both sides get the same design.</summary>
        private static int PlaceNumber(IReadOnlyList<Vec3> corners, double size)
        {
            Vec3 centre = Geometry.Mean(corners);
            double step = size / 300.0;
            return Steps(centre.X, step) * 7 + Steps(centre.Y, step) * 3 + Steps(centre.Z, step) * 5;
        }

        private static int Steps(double v, double step) { return (int)Math.Round(Math.Abs(v) / step + 0.25); }
    }
}
