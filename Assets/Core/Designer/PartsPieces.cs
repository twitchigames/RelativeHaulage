using System;
using static RelativisticTrader.Core.PartsMaterials;
using static RelativisticTrader.Core.PartsShip;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// Closed bodies that ship modules and engines are put together from. They may run into each other, because each of them is
    /// closed on its own.
    /// </summary>
    internal static class PartsPieces
    {
        internal static readonly PartBand GreyBand = PartBand.Flat(Grey), GraphiteBand = PartBand.Flat(Graphite), BlackBand = PartBand.Flat(Black), GoldBand = PartBand.Flat(Gold);
        internal static readonly int[] BothWays = { -1, 1 };

        /// <summary>An outline with the slanted sides of a hull. x and y are half its size, and edge is the share of y that the upright sides take.</summary>
        internal static Vec3[] Hex(double x, double y, double z, double dx = 0, double dy = 0, double edge = 1.0 / 3.0)
        {
            const double Slant = Math.PI / 3.0;
            return Moved(PartsOutline.Slanted(x, y, x * Math.Cos(Slant) + y * edge * Math.Sin(Slant), z, Slant), dx, dy);
        }

        /// <summary>A rectangle with cut corners. The cut gets smaller if the sides have no room for it.</summary>
        internal static Vec3[] Cut(double x, double y, double cut, double z, double dx = 0, double dy = 0)
        {
            const double WidestCut = .85;
            return Moved(PartsOutline.CutBox(x, y, Math.Min(cut, Math.Min(x, y) * WidestCut), z), dx, dy);
        }

        private static Vec3[] Moved(Vec3[] ring, double dx, double dy)
        {
            var by = new Vec3(dx, dy, 0);
            return Array.ConvertAll(ring, c => c + by);
        }

        /// <summary>One band for the flat sides left and right, one for above and below, and one for the slanted sides.</summary>
        internal static PartBand Around(PartBand sides, PartBand flats, PartBand slanted) { return new PartBand { Material = Graphite, BySide = i => i % 4 == 0 ? sides : i % 4 == 2 ? flats : slanted }; }

        /// <summary>Walls between outlines, closed at both ends.</summary>
        internal static void Body(PartsSolid s, Vec3[][] rings, PartBand[] bands, string start = Graphite, string end = Graphite)
        {
            s.Loft(rings, bands);
            s.Face(PartsSolid.Backwards(rings[0]), start);
            s.Face(rings[rings.Length - 1], end);
        }

        /// <summary>The same for a round body with at most twelve sides. profile holds radius and height in turn.</summary>
        internal static void RoundBody(PartsSolid s, int sides, double[] profile, PartBand[] bands, string start = Graphite, string end = Graphite)
        {
            var rings = new Vec3[profile.Length / 2][];
            for (int i = 0; i < rings.Length; i++) rings[i] = PartsOutline.Regular(sides, profile[2 * i], profile[2 * i + 1]);
            Body(s, rings, bands, start, end);
        }

        /// <summary>A round tank along Z with rounded ends and a band near each of them.</summary>
        internal static void Capsule(PartsSolid s, double radius, double from, double to, PartBand wall, PartBand band, string cap = Grey, int sides = 12)
        {
            double r = radius, d = Math.Min(r * .6, (to - from) * .25), belt = Math.Min(r * .3, (to - from) * .08);
            PartBand end = PartBand.Flat(cap);
            if (s.Level == 2) RoundBody(s, 8, new[] { r * .5, from, r, from + d, r, to - d, r * .5, to }, new[] { end, wall, end }, cap, cap);
            else RoundBody(s, sides, new[] { r * .4, from, r * .8, from + d * .35, r, from + d, r, from + d + belt, r, to - d - belt, r, to - d, r * .8, to - d * .35, r * .4, to },
                           new[] { end, end, band, wall, band, end, end }, cap, cap);
        }

        /// <summary>A flat slab with its middle on the outline. The side called open gets no rim, because something else goes on there.</summary>
        internal static void Sheet(PartsSolid s, Vec3[] outline, double thickness, PartBand faces, string rim, int open = -1)
        {
            Vec3 back = PartsOutline.Normal(outline) * (-thickness / 2.0);
            s.Slab(Array.ConvertAll(outline, c => c + back), thickness, faces, rim, open);
        }

        /// <summary>The thick ring that a hull module ends with, so that all of them run on into each other. It goes back into the module by depth.</summary>
        internal static void Bulkhead(PartsSolid s, string name, double w, double z, int way, double depth)
        {
            double lip = Math.Min(w * EndLength, depth * .4);
            PartsSolid end = s.In(new Vec3(0, 0, z), new Vec3(0, 0, way), Up);
            Vec3[] inner = Section(w, 1, -depth);
            end.Loft(new[] { inner, Section(w, 1, -depth * .72), Section(w, 1, -lip), Section(w, EndScale, 0) }, new[] { GoldBand, PartBand.Plates(Graphite, w * .008, 1, 2), GraphiteBand });
            end.Face(PartsSolid.Backwards(inner), Black);
            End(s, name, w, z, way);
        }

        /// <summary>The cross-section of a wing. In its own axes X goes backward and Z along the wing. The thickness follows the depth, which keeps the walls flat.</summary>
        internal static Vec3[] Foil(double depth, double thick, double x, double y, double z)
        {
            double d = depth, h = thick / 2.0;
            return new[]
            {
                new Vec3(x + d * .5, y - h * .25, z), new Vec3(x + d * .5, y + h * .25, z), new Vec3(x + d * .3, y + h, z), new Vec3(x - d * .2, y + h, z),
                new Vec3(x - d * .5, y + h * .25, z), new Vec3(x - d * .5, y - h * .25, z), new Vec3(x - d * .2, y - h, z), new Vec3(x + d * .3, y - h, z)
            };
        }

        /// <summary>Plates on a wing, with a line of light along its front edge.</summary>
        internal static PartBand FoilSkin(double thick, double plate, int along, string slope = Black, string flat = Graphite)
        {
            PartBand slopes = PartBand.Skin(slope, plate, along), top = PartBand.Skin(flat, plate, along, 2), front = PartBand.Lamps(WhiteLight, Graphite, thick * .03, plate * .3);
            return new PartBand { Material = Graphite, BySide = i => i % 4 == 2 ? top : i == 4 ? front : i == 0 ? GreyBand : slopes };
        }

        /// <summary>A lamp with a round foot that looks along +Z.</summary>
        internal static void Light(PartsSolid s, Vec3 at, Vec3 outward, Vec3 up, double radius, string material)
        {
            if (s.Level == 2) return;
            RoundBody(s.In(at, outward, up), 8, new[] { radius, -radius, radius, radius * .35, radius * .7, radius * .6 }, new[] { GraphiteBand, GreyBand }, Graphite, material);
        }

        /// <summary>How many things of about this size fit in a length.</summary>
        internal static int Count(double length, double each, int least, int most) { return (int)Math.Max(least, Math.Min(most, Math.Round(length / each))); }
    }
}
