using System;
using static RelativisticTrader.Core.PartsKit;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>The shapes of homes that turn, so that the people in them feel weight.</summary>
    internal static class PartsRings
    {
        private static readonly Vec3 Out = P(0, 0, 1);

        /// <summary>The axle in the middle of a wheel, with a port above and below.</summary>
        private static void Axle(PartsSolid u, double radius, double half, double port, double portHeight)
        {
            PartBand slope = PartBand.Skin(Black, radius * .06);
            u.Round(12, new[] { radius * .75, -half, radius, -half * .7, radius, half * .7, radius * .75, half }, slope, PartBand.Skin(Graphite, radius * .06), slope);
            u.Disc(12, radius * .75, half, PartBand.Flat(Grey));
            u.Disc(12, radius * .75, -half, PartBand.Flat(Grey), true);
            u.PortAbove(port, portHeight, portHeight - half + radius * .1);
            u.PortBelow(port, -portHeight, portHeight - half + radius * .1);
        }

        private static void Spokes(PartsSolid u, int count, double from, double to, double at, double width, double height, PartBand band)
        {
            for (int i = 0; i < count; i++) u.Turned((double)i / count).Beam(P(from, 0, at), P(to, 0, at), Out, width, height, width, height, band);
        }

        public static void Twin(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, w = r * .1, h = r * .085, apart = r * .34, port = Math.Min(joint / 2.0, r * .15), plate = r * .006, middle = r - w;
            PartsSolid u = s.Upright();
            PartBand skin = PartBand.Skin(Graphite, plate), rim = PartBand.Flat(Gold), side = PartBand.Flat(Grey), glass = Windows(r * .1);
            foreach (int y in new[] { -1, 1 })
            {
                u.Torus(36, middle, w, h, 8, i => i == 0 ? glass : i == 4 ? skin : i % 2 == 1 ? side : i == (y > 0 ? 2 : 6) ? skin : rim, y * apart);
                Spokes(u, 6, r * .1, middle - w * .9, y * apart, r * .022, r * .03, PartBand.Alternate(PartBand.Plates(Graphite, plate, 2), PartBand.Flat(WhiteLight)));
                u.RingBlock(12, r * .75, r, y * apart - h, y * apart + h);
            }
            for (int i = 0; i < 12; i++)
                u.Turned((i + .5) / 12.0).Beam(P(middle, 0, -apart + h * .9), P(middle, 0, apart - h * .9), P(1, 0, 0), r * .03, r * .022, r * .03, r * .022, PartBand.Plates(Black, plate));
            Axle(u, r * .15, r * .46, port, r * .46 + port * .6);
            u.RoundBlock(r * .15, -r * .46, r * .46);
        }

        public static void Garden(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, w = r * .2, d = r * .17, port = Math.Min(joint / 2.0, r * .17), plate = r * .008, inner = r - w;
            PartsSolid u = s.Upright();
            PartBand wall = PartBand.Skin(White, plate, 1, 1), garden = Panes(PartsMaterials.Garden, r * .12, 2, 1, White), lights = PartBand.Flat(WhiteLight);
            // The gardens grow on the inside of the rim, under glass, with their tops to the middle.
            u.Round(48, new[] { r, -d, r, d, r - w * .25, d * 1.12, inner + w * .25, d * 1.12, inner, d * .8, inner - w * .1, 0, inner, -d * .8, inner + w * .25, -d * 1.12, r - w * .25, -d * 1.12, r, -d },
                    PartBand.Skin(White, plate, 2), PartBand.Flat(Grey), wall, lights, garden, garden, lights, wall, PartBand.Flat(Grey));
            for (int i = 0; i < 4; i++)
            {
                PartsSolid spoke = u.Turned(i / 4.0);
                spoke.Beam(P(r * .2, 0, 0), P(inner - w * .02, 0, 0), Out, r * .085, r * .05, r * .12, r * .05, PartBand.Alternate(PartBand.Skin(White, plate, 3), PartBand.Flat(Gold)));
                foreach (int y in new[] { -1, 1 }) spoke.Beam(P(r * .24, 0, y * r * .05), P(inner - w * .2, 0, y * r * .05), Out, r * .03, r * .02, r * .03, r * .02, PartBand.Flat(WhiteLight));
            }
            Axle(u, r * .25, r * .24, port, r * .24 + port * .6);
            u.RingBlock(12, inner, r, -d, d);
            u.SpokeBlocks(4, r * .2, inner, r * .08, r * .05);
            u.RoundBlock(r * .25, -r * .24, r * .24);
        }

        /// <summary>A round tube on thin spokes, and a ring of mirrors above it that throws the sunlight in through the roof.</summary>
        public static void Stanford(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, t = r * .13, port = Math.Min(joint / 2.0, r * .13), plate = r * .006, middle = r - t, mirror = r * .55, top = r * .82;
            PartsSolid u = s.Upright();
            PartBand skin = PartBand.Skin(White, plate), roof = Panes(Glass, r * .1), belt = PartBand.Flat(Gold);
            u.Torus(48, middle, t, t, 12, i => i == 3 || i == 4 || i == 5 ? roof : i == 0 ? belt : skin);
            for (int i = 0; i < 6; i++)
            {
                PartsSolid spoke = u.Turned(i / 6.0);
                spoke.In(P(r * .1, 0, 0), P(1, 0, 0), Out).Round(6, new[] { r * .025, 0, r * .025, middle - t * .9 - r * .1 }, PartBand.Plates(Grey, plate * .6, 5));
                spoke.Bar(P(r * .06, 0, r * .46), P(mirror * .8, 0, mirror + r * .0), Out, r * .01, r * .01, Grey);
            }
            PartBand shine = PartBand.Plates(Grey, plate, 2), back = PartBand.Plates(Graphite, plate);
            u.Round(24, new[] { r * .3, r * .44, r * .72, mirror + r * .1, r * .735, mirror + r * .13, r * .3, r * .47, r * .3, r * .44 }, shine, PartBand.Flat(WhiteLight), back, PartBand.Flat(Gold));
            u.Round(12, new[] { r * .1, -r * .2, r * .16, -r * .12, r * .16, r * .12, r * .07, r * .2, r * .07, top - port * .4 }, PartBand.Flat(Grey), PartBand.Skin(White, plate), PartBand.Flat(Grey), PartBand.Skin(Graphite, plate, 4));
            u.Disc(12, r * .1, -r * .2, PartBand.Flat(Graphite), true);
            u.Disc(12, r * .07, top - port * .4, PartBand.Flat(Graphite));
            u.PortAbove(port, top + port * .3, port * .8);
            u.PortBelow(port, -r * .2 - port * .5, port * .7);
            u.RingBlock(12, middle - t, r, -t, t);
            u.RingBlock(8, r * .3, r * .72, r * .46, mirror + r * .1);
            u.RoundBlock(r * .12, -r * .2, top);
        }

        /// <summary>A ball to live in, with a stack of farm rings on each end of its axis.</summary>
        public static void Bernal(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .2), plate = r * .014, spine = r * .24, end = r * 1.78;
            PartBand land = PartBand.Skin(White, plate), light = Windows(r * .2, 1, 1, Graphite);
            s.Dome(36, r, -76, 76, 10, land, light, land, PartBand.Skin(Graphite, plate), land, land, PartBand.Skin(Graphite, plate), land, light, land);
            s.Torus(36, r, r * .04, r * .05, 6, i => i == 0 ? PartBand.Flat(WhiteLight) : PartBand.Flat(Gold));
            s.Round(12, new[] { spine, -end + port * .4, spine, end - port * .4 }, PartBand.Skin(Graphite, plate, 9));
            foreach (int z in new[] { -1, 1 })
            {
                s.Disc(12, spine, z * (end - port * .4), PartBand.Flat(Grey), z < 0);
                for (int i = 0; i < 4; i++)
                {
                    double at = r * (1.06 + i * .17), wide = r * (.66 - i * .06);
                    s.Torus(24, wide - r * .075, r * .075, r * .07, 8, k => k == 0 ? Panes(PartsMaterials.Garden, r * .15, 1, 1, White) : k % 2 == 0 ? PartBand.Flat(White) : PartBand.Flat(Grey), z * at);
                    if (s.Level < 2) Spokes(s, 4, spine * .9, wide - r * .13, z * at, r * .025, r * .025, PartBand.Flat(Grey));
                    s.RoundBlock(wide, z * at - r * .07, z * at + r * .07);
                }
            }
            s.PortsAtEnds("start", "end", end, port, port * .8);
            s.BallBlock(r);
            s.RoundBlock(spine, -end, end);
        }

        /// <summary>Two heavy pods that swing round each other on a long arm.</summary>
        public static void Arm(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .12), plate = r * .006;
            PartsSolid u = s.Upright();
            Axle(u, r * .16, r * .14, port, r * .14 + port * .6);
            foreach (int x in new[] { 0, 1 })
            {
                PartsSolid arm = u.Turned(x / 2.0);
                arm.Beam(P(r * .1, 0, 0), P(r * .68, 0, 0), Out, r * .05, r * .05, r * .035, r * .035, PartBand.Alternate(PartBand.Skin(Graphite, plate, 6), PartBand.Flat(WhiteLight)));
                foreach (int y in new[] { -1, 1 }) arm.Bar(P(r * .08, y * r * .1, 0), P(r * .7, y * r * .17, 0), Out, r * .009, r * .009, Grey);
                // The floor of a pod is its far end, so its windows lie in rows along the arm.
                PartsSolid pod = arm.In(P(r * .66, 0, 0), P(1, 0, 0), Out);
                PartBand glass = Windows(r * .07, 4, 3, Graphite), roof = PartBand.Skin(White, plate, 1, 2), edge = PartBand.Skin(White, plate, 3);
                Func<double, double, Vec3[]> ring = (k, z) => PartsOutline.CutBox(r * .2 * k, r * .15 * k, r * .07 * k, z * r);
                pod.Loft(new[] { ring(.45, 0), ring(1, .06), ring(1, .30), ring(.85, .34) }, new[] { roof, PartBand.Alternate(glass, edge), PartBand.Flat(Gold) });
                pod.Face(PartsSolid.Backwards(ring(.45, 0)), Grey);
                pod.Cover(ring(.85, .34), PartBand.Plates(Black, plate));
                pod.BoxBlock(P(-r * .2, -r * .15, 0), P(r * .2, r * .15, r * .34));
                arm.BoxBlock(P(0, -r * .05, -r * .05), P(r * .7, r * .05, r * .05));
            }
            u.RoundBlock(r * .16, -r * .14, r * .14);
        }

        /// <summary>A cylinder with six long mirrors that open like the petals of a flower.</summary>
        public static void Sunflower(PartsSolid s, double size, double length, double joint)
        {
            double r = Math.Min(size / 2.0, length), half = length / 2.0, body = r * .3, port = Math.Min(Math.Min(joint / 2.0, body * .6), length * .1), plate = r * .008, neck = half - port * .5;
            PartBand land = PartBand.Skin(White, plate, 4), glass = Panes(PartsMaterials.Garden, r * .12, 6, 1, White);
            s.Round(24, new[] { body * .5, -neck, body, -neck + body * .3, body, neck - body * .3, body * .5, neck }, PartBand.Skin(Graphite, plate), new PartBand { BySide = i => i % 4 == 2 ? land : glass }, PartBand.Skin(Graphite, plate));
            s.Disc(24, body * .5, neck, PartBand.Flat(Grey));
            s.Disc(24, body * .5, -neck, PartBand.Flat(Grey), true);
            foreach (int z in new[] { -1, 1 }) s.Torus(24, body, body * .07, body * .09, 6, i => PartBand.Flat(i == 0 ? Gold : Grey), z * (neck - body * .42));
            double hinge = -neck + body * .42, tip = neck * .8;
            for (int i = 0; i < 6; i++)
            {
                // Seen along the petal: X runs across it and Y goes outward and forward.
                PartsSolid petal = s.Turned((i + .5) / 6.0);
                Vec3 from = P(body * 1.05, 0, hinge), to = P(r * .97, 0, tip), along = to - from, look = Geometry.Cross(P(0, 1, 0), along);
                PartsSolid flat = petal.In(from, look, along);
                double long_ = along.Length, thick = r * .015;
                Vec3[] outline = { P(r * .12, 0, 0), P(r * .3, long_ * .75, 0), P(r * .2, long_, 0), P(-r * .2, long_, 0), P(-r * .3, long_ * .75, 0), P(-r * .12, 0, 0) };
                flat.Slab(outline, thick, PartBand.Plates(Grey, plate), Gold);
                petal.Bar(P(body * .9, 0, hinge + (tip - hinge) * .6), P(body + (r * .97 - body) * .52, 0, hinge + (tip - hinge) * .53), P(0, 1, 0), r * .012, r * .012, Graphite);
                petal.In(from, along, P(0, 1, 0)).BoxBlock(P(-thick, -r * .25, 0), P(thick, r * .25, long_));
            }
            s.PortsAtEnds("start", "end", half, port, port * .8);
            s.RoundBlock(body, -half, half);
        }
    }
}
