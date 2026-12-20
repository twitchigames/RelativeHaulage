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

        private const int FarSides = 8;   // what is left of a round body at the lowest level

        /// <summary>The same for a round body. profile holds radius and height in turn.</summary>
        internal static void RoundBody(PartsSolid s, int sides, double[] profile, PartBand[] bands, string start = Graphite, string end = Graphite)
        {
            if (s.Level == 2) sides = Math.Min(sides, FarSides);
            s.Round(sides, profile, bands);
            s.Disc(sides, profile[0], profile[1], PartBand.Flat(start), true);
            s.Disc(sides, profile[profile.Length - 2], profile[profile.Length - 1], PartBand.Flat(end));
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
            if (s.Level == 2) end.Loft(new[] { inner, Section(w, 1, -lip), Section(w, EndScale, 0) }, new[] { GraphiteBand });
            else end.Loft(new[] { inner, Section(w, 1, -depth * .72), Section(w, 1, -lip), Section(w, EndScale, 0) }, new[] { GoldBand, PartBand.Plates(Graphite, w * .008, 1, 2), GraphiteBand });
            end.Face(PartsSolid.Backwards(inner), Black);
            End(s, name, w, z, way);
        }

        /// <summary>How deep the ring at the end of a module is.</summary>
        internal static double RingDepth(double w, double l) { return Math.Min(w * .1, l * .14); }

        internal static void Ends(PartsSolid s, double w, double l)
        {
            Bulkhead(s, "front", w, l / 2.0, 1, RingDepth(w, l));
            Bulkhead(s, "back", w, -l / 2.0, -1, RingDepth(w, l));
        }

        /// <summary>The coupling at the root of a wing. Gives the axes of the wing (X backward, Z along it) and where the wing begins.</summary>
        internal static PartsSolid Root(PartsSolid s, double span, double chord, double joint, out double start)
        {
            double port = Math.Min(joint / 2.0, Math.Min(chord * .3, span * .3));
            start = port * .5;
            s.In(Vec3.Zero, -Right, Up).Port("root", port, start + chord * .03);
            return s.In(Vec3.Zero, Right, Up);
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

        /// <summary>A ball with flat ends.</summary>
        internal static void Ball(PartsSolid s, int sides, double radius, double z, PartBand wall, string cap = Grey)
        {
            const double Top = 66.0;
            int rows = s.Level == 2 ? 2 : 6;
            var profile = new double[2 * rows + 2];
            for (int i = 0; i <= rows; i++)
            {
                double a = (2.0 * i / rows - 1.0) * Top * Math.PI / 180.0;
                profile[2 * i] = radius * Math.Cos(a);
                profile[2 * i + 1] = z + radius * Math.Sin(a);
            }
            RoundBody(s, sides, profile, new[] { wall }, cap, cap);
        }

        /// <summary>The bell of a rocket, which opens along +Z. Inside it gets brighter towards the throat.</summary>
        internal static void Bell(PartsSolid s, double radius, double from, double to, string light = BlueLight, int sides = 16, string wall = Graphite)
        {
            double r = radius, h = to - from;
            PartBand glow = PartBand.Flat(light);
            if (s.Level == 2)
            {
                int few = sides > 12 ? FarSides : 6;
                s.Round(few, new[] { r * .4, from, r, to, r * .9, to, r * .3, from + h * .3 }, PartBand.Flat(wall), GreyBand, glow);
                s.Disc(few, r * .4, from, GraphiteBand, true);
                s.Disc(few, r * .3, from + h * .3, PartBand.Flat(WhiteLight));
                return;
            }
            PartBand plates = PartBand.Plates(wall, r * .035);
            s.Round(sides, new[] { r * .34, from, r * .34, from + h * .1, r * .46, from + h * .12, r * .46, from + h * .19, r * .42, from + h * .2, r * .66, from + h * .42, r * .72, from + h * .43, r * .74, from + h * .49, r * .7, from + h * .5,
                                   r * .93, from + h * .86, r, from + h * .88, r, to, r * .93, to, r * .84, from + h * .76, r * .6, from + h * .4, r * .28, from + h * .24 },
                    GraphiteBand, GreyBand, GreyBand, GreyBand, plates, GoldBand, GoldBand, GoldBand, plates, GreyBand, GreyBand, GreyBand, BlackBand, glow, PartBand.Flat(WhiteLight));
            s.Disc(sides, r * .34, from, GraphiteBand, true);
            s.Disc(sides, r * .28, from + h * .24, PartBand.Flat(WhiteLight));
        }

        /// <summary>A hoop round the Z axis with a square section, from its middle radius and half its width and height.</summary>
        internal static void Hoop(PartsSolid s, int sides, double radius, double z, double width, double height, PartBand band)
        {
            if (s.Level == 2) sides = Math.Min(sides, FarSides);
            double i = radius - width, o = radius + width, low = z - height, high = z + height;
            s.Round(sides, new[] { o, low, o, high, i, high, i, low, o, low }, band);
        }

        /// <summary>A lamp with a round foot that looks along +Z.</summary>
        internal static void Light(PartsSolid s, Vec3 at, Vec3 outward, Vec3 up, double radius, string material)
        {
            if (s.Level == 2) return;
            RoundBody(s.In(at, outward, up), 8, new[] { radius, -radius, radius, radius * .35, radius * .7, radius * .6 }, new[] { GraphiteBand, GreyBand }, Graphite, material);
        }

        /// <summary>How many things of about this size fit in a length, but no fewer and no more than this.</summary>
        internal static int Count(double length, double each, int least, int most) { return Math.Max(least, Math.Min(most, PartsKit.Count(length, each))); }
    }
}
