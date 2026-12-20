using System;
using static RelativisticTrader.Core.PartsKit;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>The shapes of plain armoured bodies and of the pieces that beams are joined with.</summary>
    internal static class PartsBodies
    {
        private static readonly Vec3 Out = P(0, 0, 1), Along = P(1, 0, 0), Back = P(0, 1, 0);
        private static readonly int[] Both = { -1, 1 };

        /// <summary>A cube with cut edges and a port on each side.</summary>
        public static void Cube(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .3), plate = r * .02, body = r - port * .5, cut = body * .14, flat = body - cut;
            var sides = new (string Name, Vec3 Way, Vec3 Up)[] { ("right", Along, Back), ("left", -Along, Back), ("top", Back, Out), ("bottom", -Back, Out), ("front", Out, Back), ("back", -Out, Back) };
            foreach ((string name, Vec3 way, Vec3 up) in sides)
            {
                PartsSolid side = s.In(Vec3.Zero, way, up);
                side.Turned(.25).Cover(PartsSolid.Rectangle(0, 0, flat, flat, body), PartBand.Skin(Graphite, plate, 4, 4));
                side.Moved(0, 0, r).Port(name, port, port * .6);
                if (s.Level < 2) side.Round(8, new[] { port * 1.7, body, port * 1.7, body + plate * 2, port * 1.2, body + plate * 2 }, PartBand.Flat(Gold), PartBand.Flat(Gold));
            }
            for (int axis = 0; axis < 3; axis++)
                for (int i = 0; i < 4; i++)
                {
                    PartsSolid edge = s.In(Vec3.Zero, axis == 0 ? Along : axis == 1 ? Back : Out, axis == 1 ? Out : axis == 0 ? Out : Back).Turned((i + .5) / 4.0);
                    double far = (body + flat) / Math.Sqrt(2.0), wide = cut / Math.Sqrt(2.0);
                    edge.Face(new[] { P(far, -wide, -flat), P(far, wide, -flat), P(far, wide, flat), P(far, -wide, flat) }, Grey);
                }
            foreach (int x in Both)
                foreach (int y in Both)
                    foreach (int z in Both)
                    {
                        Vec3 a = P(x * body, y * flat, z * flat), b = P(x * flat, y * body, z * flat), c = P(x * flat, y * flat, z * body);
                        s.Face(x * y * z > 0 ? new[] { a, b, c } : new[] { c, b, a }, WhiteLight);
                    }
            s.BoxBlock(P(-body, -body, -body), P(body, body, body));
        }

        /// <summary>Two pyramids foot to foot, with a port on each of the six points.</summary>
        public static void Octahedron(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .13), plate = r * .014, body = r - port * .5, tip = Math.Max(port * 1.25, body * .16);
            PartsSolid u = s.Upright(), turned = u.Turned(.125);   // the corners lie on the axes
            Func<double, double, Vec3[]> square = (reach, z) => PartsOutline.Regular(4, reach, z);
            PartBand wall = PartBand.Skin(Graphite, plate, 2, 4), dark = PartBand.Skin(Black, plate, 1, 3), glow = PartBand.Lamps(WhiteLight, Black, plate * 1.5, plate * .5), belt = PartBand.Flat(Gold);
            double high = body - tip, waist = body * .03;
            Func<double, double> at = reach => body - reach;
            turned.Loft(new[] { square(tip, -high), square(body * .36, -at(body * .36)), square(body * .4, -at(body * .4)), square(body - waist, -waist), square(body - waist, waist), square(body * .4, at(body * .4)), square(body * .36, at(body * .36)), square(tip, high) },
                        new[] { dark, glow, wall, belt, wall, glow, dark });
            turned.Face(square(tip, high), Grey);
            turned.Face(PartsSolid.Backwards(square(tip, -high)), Grey);
            u.PortAbove(port, r, r - high + port * .1);
            u.PortBelow(port, -r, r - high + port * .1);
            string[] names = { "right", "back", "left", "front" };
            for (int i = 0; i < 4; i++) u.Turned(i / 4.0).In(P(r, 0, 0), Along, Out).Port(names[i], port, port * 1.6);
            foreach (double share in new[] { .25, .5, .72 }) turned.BoxBlock(P(-body * share * .7, -body * share * .7, -body * (1 - share)), P(body * share * .7, body * share * .7, body * (1 - share)));
        }

        /// <summary>Twelve five-sided shields round a glowing core.</summary>
        public static void Dodecahedron(PartsSolid s, double size, double joint)
        {
            const double Corner = .7639320225, Slope = .4472135955;   // of a pentagon: how far its corners are from its middle, and how high the sloping ones look
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .22), plate = r * .03, body = r - port * .5;
            PartsSolid u = s.Upright();
            for (int i = 0; i < 12; i++)
            {
                int ring = i == 0 ? 2 : i == 11 ? -2 : i < 6 ? 1 : -1;
                double angle = 2.0 * Math.PI * ((i - 1) % 5 / 5.0 + .25 + (ring < 0 ? .1 : 0)), flat = Math.Sqrt(1.0 - Slope * Slope);
                Vec3 way = ring == 2 ? Out : ring == -2 ? -Out : P(flat * Math.Cos(angle), flat * Math.Sin(angle), ring * Slope);
                PartsSolid side = u.In(Vec3.Zero, way, Math.Abs(ring) == 2 ? Back * (ring / 2.0) : Out);
                // Turned, so that its sides meet those of its neighbours
                PartsSolid turned = side.Turned(ring == -1 ? -.25 : .25);
                Func<double, double, Vec3[]> five = (share, z) => PartsOutline.Regular(5, body * Corner * share, z);
                turned.Plate(five(1, body), ring == 1 ? White : ring == -1 ? Graphite : Grey, plate, plate * 1.2);
                if (s.Level == 2) continue;
                turned.Loft(new[] { five(.62, body + plate * .5), five(.56, body + plate * 1.8) }, new[] { PartBand.Flat(Gold) });
                turned.Plate(five(.56, body + plate * 1.8), Black, plate * .5, plate);
            }
            u.PortAbove(port, r, port * .7);
            u.PortBelow(port, -r, port * .7);
            u.BallBlock(body);
        }

        public static void Pyramid(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, high = r * 1.5, port = Math.Min(joint / 2.0, r * .16), plate = r * .014, tip = port * 1.2, low = -r * .12;
            PartsSolid u = s.Upright();
            Func<double, double, Vec3[]> square = (half, z) => PartsSolid.Rectangle(0, 0, half, half, z);
            Func<double, double> wide = t => r * .96 + (tip - r * .96) * t;
            u.Loft(new[] { square(r * .8, low), square(r, -r * .04), square(r, 0), square(wide(0), 0), square(wide(.76), high * .76), square(wide(.8), high * .8), square(tip, high) },
                   new[] { PartBand.Flat(Graphite), PartBand.Flat(Grey), PartBand.Flat(WhiteLight), PartBand.Skin(Graphite, plate, 5, 6), PartBand.Flat(WhiteLight), PartBand.Skin(Gold, plate) });
            u.Face(square(tip, high), Graphite);
            u.In(Vec3.Zero, -Out, -Back).Turned(.25).Cover(square(r * .8, -low), PartBand.Skin(Black, plate, 4, 4));
            for (int i = 0; i < 4; i++)   // ribs along the edges
                u.Turned((i + .5) / 4.0).Bar(P(r * .955 * Math.Sqrt(2.0), 0, 0), P(wide(.76) * Math.Sqrt(2.0), 0, high * .76), Back, r * .03, r * .03, Grey);
            u.PortAbove(port, high + port * .5, port * .6);
            u.PortBelow(port, low - port * .5, port * .6);
            for (double share = 0; share < .9; share += .3) u.BoxBlock(P(-wide(share + .2), -wide(share + .2), low), P(wide(share + .2), wide(share + .2), high * (share + .2)));
        }

        /// <summary>A large flat plate to build on.</summary>
        public static void Slab(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .1), plate = r * .008, body = r - port * .5, thick = Math.Max(r * .05, port * 1.25), edge = thick * .6;
            PartsSolid u = s.Upright();
            Func<double, double, Vec3[]> ring = (half, z) => PartsOutline.CutBox(half, half, r * .22, z);
            u.Loft(new[] { ring(body - edge, -thick), ring(body, -thick * .4), ring(body, thick * .4), ring(body - edge, thick) }, new[] { PartBand.Flat(Grey), PartBand.Alternate(PartBand.Skin(Graphite, plate, 1, 7), PartBand.Flat(Gold)), PartBand.Flat(Grey) });
            double flat = body - edge, cut = flat - r * .22;
            foreach (int z in Both)
            {
                PartsSolid side = u.In(Vec3.Zero, P(0, 0, z), P(0, z, 0));
                PartBand skin = PartBand.Skin(z > 0 ? Graphite : Black, plate, 6, 6);
                side.Turned(.25).Cover(PartsSolid.Rectangle(0, 0, flat, cut, thick), skin);
                foreach (int x in Both) side.Cover(x > 0 ? new[] { P(flat, -cut, thick), P(flat, cut, thick), P(cut, flat, thick), P(cut, -flat, thick) } : new[] { P(-cut, -flat, thick), P(-cut, flat, thick), P(-flat, cut, thick), P(-flat, -cut, thick) }, PartBand.Plates(Grey, plate, 1, 1));
            }
            u.PortsBeside(port, r, 0, port * .6);
            u.In(P(0, r, 0), Back, Out).Port("back", port, port * .6);
            u.In(P(0, -r, 0), -Back, Out).Port("front", port, port * .6);
            u.PortBelow(port, -thick - port * .5, port * .6);
            u.PortAbove(port, thick + port * .5, port * .6);
            u.BoxBlock(P(-body, -cut, -thick), P(body, cut, thick));
            u.BoxBlock(P(-cut, -body, -thick), P(cut, body, thick));
        }

        public static void HalfBall(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .25), plate = r * .014;
            PartsSolid u = s.Upright();
            u.Dome(24, r, 0, 74, 6, PartBand.Skin(Black, plate), PartBand.Skin(Graphite, plate), PartBand.Skin(Graphite, plate), PartBand.Flat(Gold), PartBand.Skin(Graphite, plate), PartBand.Skin(Black, plate));
            double top = r * Math.Sin(74 * Math.PI / 180.0), cap = r * Math.Cos(74 * Math.PI / 180.0);
            u.Disc(24, cap, top, PartBand.Flat(Grey));
            u.Round(24, new[] { r * .5, -r * .16, r * .62, -r * .1, r * 1.04, -r * .07, r * 1.04, 0, r, 0 }, PartBand.Flat(Graphite), PartBand.Skin(Black, plate), PartBand.Flat(WhiteLight), PartBand.Flat(Grey));
            u.Disc(24, r * .5, -r * .16, PartBand.Flat(Graphite), true);
            u.PortAbove(port, top + port * .5, port * .7);
            u.PortBelow(port, -r * .16 - port * .5, port * .6);
            foreach (double angle in new[] { .3, .7, 1.1 }) u.RoundBlock(r * Math.Cos(angle), -r * .1, r * Math.Sin(angle));
        }

        /// <summary>A long body with three or six flat sides.</summary>
        public static void Prism(PartsSolid s, int sides, double size, double length, double joint)
        {
            double r = size / 2.0, half = length / 2.0, port = Math.Min(Math.Min(joint / 2.0, r * (sides == 3 ? .3 : .5)), length * .12), plate = r * .02, end = half - port * .5, slope = Math.Min(r * .16, end * .3);
            int rows = Math.Min(20, Count(length, r * .7));
            // Twice as many corners as sides, because each edge is cut off.
            Func<double, double, Vec3[]> ring = (k, z) =>
            {
                var corners = new Vec3[2 * sides];
                for (int i = 0; i < sides; i++)
                    for (int c = 0; c < 2; c++)
                    {
                        double middle = 2.0 * Math.PI * i / sides - Math.PI / 2.0, inner = r * k * Math.Cos(Math.PI / sides), wide = r * k * Math.Sin(Math.PI / sides) * .84 * (c == 0 ? -1 : 1);
                        corners[2 * i + c] = P(inner * Math.Cos(middle) - wide * Math.Sin(middle), inner * Math.Sin(middle) + wide * Math.Cos(middle), z);
                    }
                return corners;
            };
            PartBand wall = PartBand.Skin(Graphite, plate, rows, sides == 3 ? 5 : 3), cut = PartBand.Flat(Gold), capped = PartBand.Alternate(PartBand.Skin(Grey, plate, 1, 3), PartBand.Flat(WhiteLight));
            s.Loft(new[] { ring(.8, -end), ring(1, -end + slope), ring(1, end - slope), ring(.8, end) }, new[] { capped, PartBand.Alternate(wall, cut), capped });
            s.Face(ring(.8, end), Black);
            s.Face(PartsSolid.Backwards(ring(.8, -end)), Black);
            s.PortsAtEnds("start", "end", half, port, port * .6);
            double block = r * Math.Cos(Math.PI / sides);
            if (sides == 6) s.RoundBlock(block, -end, end);
            else
            {
                s.BoxBlock(P(-r * .75, -block, -end), P(r * .75, -block * .2, end));
                s.BoxBlock(P(-r * .4, -block, -end), P(r * .4, r * .3, end));
            }
        }

        // ---- Pieces that join beams ----

        /// <summary>
        /// A beam that bends in the plane of Y and Z. It starts in the direction of +Z at an angle of zero and turns toward +Y.
        /// The middle of the bend is at the origin.
        /// </summary>
        private static void Bend(PartsSolid s, double radius, double from, double to, int pieces, double half, Func<int, PartBand> band)
        {
            Func<int, Vec3[]> ring = i =>
            {
                double a = from + (to - from) * i / pieces;
                Vec3 inward = P(0, Math.Cos(a), -Math.Sin(a)), at = inward * -radius;
                return Array.ConvertAll(PartsOutline.CutBox(half, half, half * .45, 0), c => at + Along * c.X + inward * c.Y);
            };
            for (int i = 0; i < pieces; i++) s.Loft(new[] { ring(i), ring(i + 1) }, new[] { band(i) });
        }

        private static PartBand BeamBand(double plate, int along, string flat = Graphite) { return PartBand.Alternate(PartBand.Skin(flat, plate, along, 1), PartBand.Flat(WhiteLight)); }

        /// <summary>A thick ring round a beam, or the end of one.</summary>
        private static void Cuff(PartsSolid beam, double half, double from, double to, string material)
        {
            Func<double, double, Vec3[]> ring = (k, z) => PartsOutline.CutBox(half * k, half * k, half * k * .45, z);
            double slope = (to - from) * .25;
            beam.Loft(new[] { ring(.9, from), ring(1.18, from + slope), ring(1.18, to - slope), ring(.9, to) }, new[] { PartBand.Flat(Grey), PartBand.Flat(material), PartBand.Flat(Grey) });
            beam.Face(PartsSolid.Backwards(ring(.9, from)), Graphite);
            beam.Face(ring(.9, to), Graphite);
        }

        public static void Elbow(PartsSolid s, double size, double joint)
        {
            double a = size, half = Math.Min(joint / 2.0, a * .16), neck = half * 1.1, radius = a - neck, plate = half * .05;
            int pieces = s.Level == 2 ? 3 : 6;
            PartsSolid bend = s.In(DesignPlacement.MovedTo(P(0, a, -a)));   // it looks back at the start and up at the end
            Func<int, PartBand> band = i => BeamBand(plate, 1, i % 2 == 0 ? Graphite : Black);
            s.In(P(0, 0, -a), -Out, Back).Port("start", half, neck * .4);
            s.In(P(0, a, 0), Back, Out).Port("end", half, neck * .4);
            // The neck at each end is straight and keeps the bend away from the ports.
            PartsSolid start = s.In(P(0, 0, -a), Out, Back), end = s.In(P(0, a, 0), -Back, Out);
            foreach (PartsSolid side in new[] { start, end }) Cuff(side, half * .86, half * .35, neck * 1.2, Gold);
            Bend(bend.Moved(0, -neck, neck), radius, 0, Math.PI / 2.0, pieces, half * .86, band);
            Vec3 corner = P(0, a * .293, -a * .293);
            s.In(corner, P(0, 1, 1), Along).BoxBlock(P(-half, -half, -a * .35), P(half, half, a * .35));
            s.BoxBlock(P(-half, -half, -a), P(half, half, -a * .5));
            s.BoxBlock(P(-half, a * .5, -half), P(half, a, half));
            // A brace across the inside of the bend
            s.Bar(P(0, half * .6, -a * .72), P(0, a * .72, -half * .6), Along, half * .3, half * .3, Gold);
        }

        /// <summary>Half a ring that stands on its two ends, with a port at its top.</summary>
        public static void Arch(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, half = Math.Min(joint / 2.0, r * .16), radius = r - half, plate = half * .05, leg = half * 1.4;
            int pieces = s.Level == 2 ? 3 : 6;
            foreach (int x in Both)
            {
                Bend(s.In(Vec3.Zero, Back, Along * -x), radius, 0, Math.PI / 2.0, pieces, half * .86, i => BeamBand(plate, 1, i % 2 == 0 ? Graphite : Black));   // from the foot to the top
                PartsSolid foot = s.In(P(x * radius, 0, 0), -Back, Out);
                Cuff(foot, half * .86, -half * .2, leg - half * .4, Gold);
                foot.Moved(0, 0, leg).Port(x > 0 ? "right" : "left", half, half * .5);
                s.BoxBlock(P(x * radius - half, -leg, -half), P(x * radius + half, radius * .7, half));
            }
            Cuff(s.In(P(0, radius + half * .2, 0), Back, Out), half * .8, 0, half * 1.1, Gold);
            s.In(P(0, r + half * .7, 0), Back, Out).Port("top", half, half * .5);
            s.BoxBlock(P(-radius * .7, radius * .7, -half), P(radius * .7, r, half));
            double tie = radius * .3, reach = Math.Sqrt(radius * radius - tie * tie);
            s.Bar(P(-reach, tie, 0), P(reach, tie, 0), Back, half * .16, half * .16, Grey);
        }

        /// <summary>An arm from the middle of a joint piece to a port.</summary>
        private static void Limb(PartsSolid arm, string name, double reach, double half, double plate)
        {
            double end = reach - half * .5;
            Vec3[] near = PartsOutline.CutBox(half * .86, half * .86, half * .39, half), far = PartsOutline.CutBox(half * .86, half * .86, half * .39, end);
            arm.Loft(new[] { near, far }, new[] { BeamBand(plate, Math.Min(8, Count(reach, half * 1.6))) });
            Cuff(arm, half * .86, reach * .62, reach * .62 + half * .5, Gold);
            arm.Moved(0, 0, reach).Port(name, half, half * .6);
            arm.BoxBlock(P(-half * .9, -half * .9, 0), P(half * .9, half * .9, reach));
        }

        public static void Tee(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, half = Math.Min(joint / 2.0, r * .22), plate = half * .05, heart = half * 1.25;
            foreach (int x in Both) Limb(s.In(Vec3.Zero, Along * x, Back), x > 0 ? "right" : "left", r, half, plate);
            Limb(s.In(Vec3.Zero, -Back, Out), "bottom", r, half, plate);
            PartsSolid u = s.In(Vec3.Zero, Out, Back);
            u.Prism(8, heart * 1.15, -heart, heart, PartBand.Plates(Graphite, plate, 2), PartBand.Plates(Gold, plate));
            foreach (int x in Both) s.Bar(P(x * r * .55, -half * .5, 0), P(0, -r * .55, 0) + P(x * half * .5, 0, 0), Out, half * .22, half * .3, Grey);   // braces
        }

        public static void Cross(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, half = Math.Min(joint / 2.0, r * .22), plate = half * .05;
            PartsSolid u = s.Upright();
            string[] names = { "right", "back", "left", "front" };
            for (int i = 0; i < 4; i++)
            {
                Limb(u.Turned(i / 4.0).In(Vec3.Zero, Along, Out), names[i], r, half, plate);
                // A shield fills the corner between two arms
                double near = half * .8, far = r * .5;
                u.Turned(i / 4.0).Moved(0, 0, -half * .2).Slab(new[] { P(near, near, 0), P(far, near, 0), P(near, far, 0) }, half * .4, PartBand.Plates(Grey, plate), Gold);
            }
            u.Round(8, new[] { half * .8, -half * 1.3, half * 1.5, -half * .9, half * 1.5, half * .9, half * .8, half * 1.3 }, PartBand.Plates(Graphite, plate), PartBand.Plates(Black, plate), PartBand.Plates(Graphite, plate));
            foreach (int z in Both) u.Disc(8, half * .8, z * half * 1.3, PartBand.Flat(WhiteLight), z < 0);
        }

        /// <summary>A curved piece of armour in front of a frame with a port.</summary>
        public static void Shield(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .25), plate = r * .012, curve = r * 1.35, thick = r * .07, back = -r * .42;
            int columns = s.Level == 2 ? 4 : 8, rows = s.Level == 2 ? 2 : 6;
            double wide = 48.0 * Math.PI / 180.0, high = 40.0 * Math.PI / 180.0;
            // The middle of the ball that this is a piece of lies behind it.
            Func<double, double, double, Vec3> at = (u, v, radius) =>
            {
                double a = (2.0 * u - 1.0) * wide, b = (2.0 * v - 1.0) * high;
                return P(radius * Math.Sin(a) * Math.Cos(b), radius * Math.Sin(b), radius * Math.Cos(a) * Math.Cos(b) - curve + r * .3);
            };
            double inside = curve - thick;
            for (int i = 0; i < columns; i++)
                for (int k = 0; k < rows; k++)
                {
                    double u0 = (double)i / columns, u1 = (i + 1.0) / columns, v0 = (double)k / rows, v1 = (k + 1.0) / rows;
                    bool isRim = i == 0 || i == columns - 1 || k == 0 || k == rows - 1;
                    s.Cover(new[] { at(u0, v0, curve), at(u1, v0, curve), at(u1, v1, curve), at(u0, v1, curve) }, PartBand.Skin(isRim && s.Level < 2 ? Gold : Graphite, plate));
                    s.Face(new[] { at(u1, v0, inside), at(u0, v0, inside), at(u0, v1, inside), at(u1, v1, inside) }, Black);
                    if (i == 0) s.Face(new[] { at(0, v0, inside), at(0, v0, curve), at(0, v1, curve), at(0, v1, inside) }, WhiteLight);
                    if (i == 0) s.Face(new[] { at(1, v0, curve), at(1, v0, inside), at(1, v1, inside), at(1, v1, curve) }, WhiteLight);
                    if (k == 0) s.Face(new[] { at(u0, 0, inside), at(u1, 0, inside), at(u1, 0, curve), at(u0, 0, curve) }, Grey);
                    if (k == 0) s.Face(new[] { at(u1, 1, inside), at(u0, 1, inside), at(u0, 1, curve), at(u1, 1, curve) }, Grey);
                }
            foreach (int x in Both)
                foreach (int y in Both) s.Bar(P(x * port * .6, y * port * .6, back + port * .9), at(.5 + x * .34, .5 + y * .32, inside + thick * .5), Back, r * .04, r * .04, Grey);
            s.Prism(8, port * 1.15, back + port * .4, inside - curve + r * .3 + thick * .5, PartBand.Plates(Graphite, plate, 2), PartBand.Flat(Graphite));
            s.In(P(0, 0, back), -Out, Back).Port("back", port, port * .6);
            foreach (int x in new[] { -1, 0, 1 })
            {
                Vec3 m = at(.5 + x * .33, .5, curve - thick * .5);
                s.In(m, P(Math.Sin(x * wide * .66), 0, Math.Cos(x * wide * .66)), Back).BoxBlock(P(-r * .34, -r * .75, -r * .12), P(r * .34, r * .75, thick * .5));
            }
            s.BoxBlock(P(-port, -port, back), P(port, port, r * .25));
        }
    }
}
