using System;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// Pieces that many parts are put together from. Like everything round, they stand on the local Z axis, so that in
    /// PartsSolid.Upright they stand upright.
    /// </summary>
    internal static class PartsKit
    {
        public static Vec3 P(double x, double y, double z) { return new Vec3(x, y, z); }

        // ---- What walls are covered with ----

        /// <summary>Rows of lit windows. pane is about the size of one of them.</summary>
        public static PartBand Windows(double pane, int along = 1, int across = 1, string frame = Black) { return Panes(WarmLight, pane, along, across, frame); }

        /// <summary>Panes of glass, or of anything else, in a frame.</summary>
        public static PartBand Panes(string material, double pane, int along = 1, int across = 1, string frame = Grey)
        {
            PartBand band = PartBand.Lamps(material, frame, pane * 0.1, pane * 0.03, along);
            band.Across = across;
            band.LosesFrame = true;
            return band;
        }

        // ---- Ports of things that stand upright ----

        public static void PortAbove(this PartsSolid s, double port, double height, double depth, string name = "top") { s.In(P(0, 0, height), P(0, 0, 1), P(0, 1, 0)).Port(name, port, depth); }

        public static void PortBelow(this PartsSolid s, double port, double height, double depth, string name = "bottom") { s.In(P(0, 0, height), P(0, 0, -1), P(0, -1, 0)).Port(name, port, depth); }

        /// <summary>A port to the right and one to the left, at a distance from the middle.</summary>
        public static void PortsBeside(this PartsSolid s, double port, double distance, double height, double depth)
        {
            foreach (int x in new[] { -1, 1 }) s.In(P(x * distance, 0, height), P(x, 0, 0), P(0, 0, 1)).Port(x > 0 ? "right" : "left", port, depth);
        }

        // ---- Bodies ----

        /// <summary>
        /// A ring with a round section. band gives the cover of each side of the section: 0 looks outward, a quarter further
        /// looks up, half way round looks to the middle and three quarters looks down.
        /// </summary>
        public static void Torus(this PartsSolid s, int sides, double radius, double halfWidth, double halfHeight, int section, Func<int, PartBand> band, double at = 0.0)
        {
            if (s.Level == 2 && section % 2 == 0 && section > 4)
            {
                Func<int, PartBand> detailed = band;
                band = i => detailed(2 * i);
                section /= 2;
            }
            var profile = new double[2 * section + 2];
            var bands = new PartBand[section];
            for (int i = 0; i <= section; i++)
            {
                double a = 2.0 * Math.PI * (i % section - 0.5) / section;
                profile[2 * i] = radius + halfWidth * Math.Cos(a) / Math.Cos(Math.PI / section);
                profile[2 * i + 1] = at + halfHeight * Math.Sin(a) / Math.Cos(Math.PI / section);
                if (i < section) bands[i] = band(i);
            }
            s.Round(sides, profile, bands);
        }

        /// <summary>A piece of a ball between two angles above its middle, in degrees. It is open at both ends.</summary>
        public static void Dome(this PartsSolid s, int sides, double radius, double from, double to, int rows, params PartBand[] bands)
        {
            if (s.Level == 2) { rows = (rows + 1) / 2; bands = new[] { bands[0] }; }
            var profile = new double[2 * rows + 2];
            for (int i = 0; i <= rows; i++)
            {
                double a = (from + (to - from) * i / rows) * Math.PI / 180.0;
                profile[2 * i] = radius * Math.Cos(a);
                profile[2 * i + 1] = radius * Math.Sin(a);
            }
            s.Round(sides, profile, bands);
        }

        /// <summary>A dome with a closed top, which stands on the plane Z = 0.</summary>
        public static void Cupola(this PartsSolid s, int sides, double radius, int rows, PartBand wall, PartBand top)
        {
            const double Top = 72.0;
            s.Dome(sides, radius, 0.0, Top, rows, wall);
            s.Disc(sides, radius * Math.Cos(Top * Math.PI / 180.0), radius * Math.Sin(Top * Math.PI / 180.0), top);
        }

        /// <summary>A body with straight sides, from its middle and half its size. One that stands on another needs no underside.</summary>
        public static void Block(this PartsSolid s, double x, double y, double halfX, double halfY, double low, double high, PartBand walls, PartBand roof, string underside = Graphite)
        {
            Vec3[] foot = PartsSolid.Rectangle(x, y, halfX, halfY, low), top = PartsSolid.Rectangle(x, y, halfX, halfY, high);
            s.Loft(new[] { foot, top }, new[] { walls });
            s.Cover(top, roof);
            if (underside != null) s.Face(PartsSolid.Backwards(foot), underside);
        }

        /// <summary>A block on which the windows of the long sides and the short sides are about as wide.</summary>
        public static void House(this PartsSolid s, double x, double y, double halfX, double halfY, double low, double high, double pane, PartBand roof, string frame = Graphite, string underside = null)
        {
            int floors = Count(high - low, pane);
            PartBand sides = Windows(pane, floors, Count(2 * halfY, pane), frame), fronts = Windows(pane, floors, Count(2 * halfX, pane), frame);
            s.Block(x, y, halfX, halfY, low, high, PartBand.Alternate(sides, fronts), roof, underside);
        }

        /// <summary>A closed prism or cylinder.</summary>
        public static void Prism(this PartsSolid s, int sides, double radius, double low, double high, PartBand walls, PartBand roof, string underside = Graphite)
        {
            s.Round(sides, new[] { radius, low, radius, high }, walls);
            s.Disc(sides, radius, high, roof);
            if (underside != null) s.Disc(sides, radius, low, PartBand.Flat(underside), true);
        }

        /// <summary>
        /// A ball with a belt, flat at both poles. It costs few triangles, because many of them stand together.
        /// </summary>
        public static void Globe(this PartsSolid s, double radius, PartBand wall, string cap, string belt)
        {
            int sides = s.Sides(12);
            const double Pole = 68.0;
            s.Dome(sides, radius, -Pole, Pole, 5, s.Level == 2 ? wall : PartBand.Flat(cap), wall, wall, wall, PartBand.Flat(cap));
            foreach (int z in new[] { -1, 1 }) s.Disc(sides, radius * Math.Cos(Pole * Math.PI / 180.0), z * radius * Math.Sin(Pole * Math.PI / 180.0), PartBand.Flat(cap), z < 0);
            if (s.Level < 2) s.Torus(sides, radius, radius * .06, radius * .08, 6, i => PartBand.Flat(belt));
            s.BallBlock(radius);
        }

        /// <summary>An open beam of four bars with struts between them. half is half its width, and thick half the width of a bar.</summary>
        public static void Truss(this PartsSolid s, Vec3 from, Vec3 to, Vec3 up, double half, double thick, int bays, string material, string struts)
        {
            PartsSolid t = s.In(from, to - from, up);
            double length = (to - from).Length;
            if (s.Level == 1) bays = (bays + 1) / 2;
            for (int side = 0; side < 4; side++)
            {
                PartsSolid wall = t.Turned(side / 4.0);
                wall.Bar(P(half, half, 0), P(half, half, length), P(1, 0, 0), thick, thick, material);
                for (int i = 0; i <= bays && s.Level < 2; i++)
                {
                    double at = thick + (length - 2.0 * thick) * i / bays, next = thick + (length - 2.0 * thick) * (i + 1) / bays;
                    wall.Bar(P(half, -half, at), P(half, half, at), P(1, 0, 0), thick * .7, thick * .7, struts);
                    for (int y = -1; y <= 1 && i < bays; y += 2) wall.Bar(P(half, 0, at - thick * .6), P(half, y * half, next), P(1, 0, 0), thick * .5, thick * .5, struts);   // a V looks the same from both sides
                }
            }
            t.BoxBlock(P(-half, -half, 0), P(half, half, length));
        }

        /// <summary>A platform with its top at Z = 0 and a port under it.</summary>
        public static void Platform(this PartsSolid u, double halfX, double halfY, double depth, double port, double plate)
        {
            PartBand side = PartBand.Skin(Graphite, plate, 1, Count(halfY, depth * 2.0)), front = PartBand.Skin(Graphite, plate, 1, Count(halfX, depth * 2.0));
            u.Block(0, 0, halfX, halfY, -depth, 0, PartBand.Alternate(side, front), PartBand.Plates(Black, plate, Count(halfY, halfX * .3), 6), Black);
            u.PortBelow(port, -depth - port * .5, port * .6);
            u.BoxBlock(P(-halfX, -halfY, -depth), P(halfX, halfY, 0));
        }

        /// <summary>How many pieces of about this size fit, and at least one.</summary>
        public static int Count(double length, double piece) { return (int)Math.Max(1.0, Math.Round(length / piece)); }

        /// <summary>The sides of a round body that a part has several of. At the lowest level it has only eight.</summary>
        public static int Sides(this PartsSolid s, int sides) { return s.Level == 2 ? Math.Min(sides, 8) : sides; }

        /// <summary>The same builder turned round the local Z axis by a share of a full turn.</summary>
        public static PartsSolid Turned(this PartsSolid s, double share) { return s.In(DesignPlacement.TurnedRoundZ(2.0 * Math.PI * share)); }

        public static PartsSolid Moved(this PartsSolid s, double x, double y, double z) { return s.In(DesignPlacement.MovedTo(P(x, y, z))); }
    }
}
