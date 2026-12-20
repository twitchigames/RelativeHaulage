using System;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The shapes of the small things that stand on a surface. The surface is at Z = 0 and Z points away from it. Y is the top,
    /// or the length of what lies lengthwise. Every size is the largest measure, and everything else is a share of it. All are
    /// the same on the left and the right, so that they can be mirrored. They are closed from below too, because they can hang over
    /// an edge. Their first block is their foot.
    /// </summary>
    internal static class PartsDetails
    {
        /// <summary>How far a foot goes into the surface, in sizes. It hides small gaps where the surface is not quite flat.</summary>
        public const double Skirt = 0.05;

        private static readonly Vec3 Right = new Vec3(1, 0, 0), Up = new Vec3(0, 1, 0), Out = new Vec3(0, 0, 1);
        private static readonly string[] LampColours = { WhiteLight, RedLight, GreenLight, YellowLight, BlueLight };

        private static Vec3 P(double x, double y, double z) { return new Vec3(x, y, z); }

        /// <summary>The foot of a detail, as the block that everything else is measured from.</summary>
        internal static PartsSolid Standing(int level, double s, double halfX, double halfY, double high)
        {
            var solid = new PartsSolid(level);
            solid.BoxBlock(P(-halfX * s, -halfY * s, -Skirt * s), P(halfX * s, halfY * s, high * s));
            return solid;
        }

        /// <summary>From very far away a detail is no more than one box.</summary>
        internal static PartShape Far(PartsSolid solid, double halfX, double halfY, double high, string material, double taper = 1.0)
        {
            solid.Box(0, 0, halfX, halfY, 0, high, material, PartBand.Flat(material), taper, material);
            return solid.Finish();
        }

        // ---- Looking and talking ----

        public static PartShape Mast(double s, int level)
        {
            PartsSolid m = Standing(level, s, .08, .08, .06);
            m.BoxBlock(P(-.2 * s, -.03 * s, .06 * s), P(.2 * s, .03 * s, s));
            if (level == 2) return Far(m, s * .02, s * .02, s, Grey, .3);
            m.Box(0, 0, s * .08, s * .08, -Skirt * s, s * .05, Graphite, PartBand.Plates(Black, s * .008), .8, underside: Graphite);
            m.Round(6, new[] { s * .045, s * .04, s * .03, s * .1, s * .022, s * .5, s * .03, s * .51, s * .03, s * .54, s * .013, s * .55, s * .01, s * .8, s * .004, s * .97 },
                    PartBand.Flat(Grey), PartBand.Flat(Graphite), PartBand.Flat(Gold), PartBand.Flat(Gold), PartBand.Flat(Gold), PartBand.Flat(Grey), PartBand.Flat(Grey));
            foreach ((double high, double wide) in new[] { (.60, .20), (.72, .13), (.82, .08) })
            {
                m.Bar(P(-wide * s, 0, high * s), P(wide * s, 0, high * s), Out, s * .006, s * .012, Grey);
                foreach (int x in new[] { -1, 1 }) m.Bar(P(x * wide * s, 0, (high - .02) * s), P(x * wide * s, 0, (high + .06) * s), Up, s * .012, s * .012, Black);
            }
            foreach (int x in new[] { -1, 1 }) m.Bar(P(x * s * .075, 0, 0), P(x * s * .02, 0, s * .34), Up, s * .007, s * .007, Grey);
            m.Box(0, 0, s * .012, s * .012, s * .96, s, RedLight, PartBand.Flat(RedLight), underside: RedLight);
            return m.Finish();
        }

        public static PartShape Scanner(double s, int level)
        {
            PartsSolid m = Standing(level, s, .2, .2, .3);
            m.BoxBlock(P(-.45 * s, -.3 * s, .35 * s), P(.45 * s, .4 * s, s));
            Vec3 look = P(0, .55, .84).Normalized(), hub = P(0, -.06 * s, .52 * s);
            PartsSolid dish = m.In(hub, look, Up);
            if (level == 2)
            {
                dish.Round(8, new[] { s * .08, 0, s * .45, s * .2, s * .08, s * .08 }, PartBand.Flat(Graphite), PartBand.Flat(Grey));
                dish.Face(PartsSolid.Backwards(PartsOutline.Regular(8, s * .08, 0)), Graphite);
                dish.Face(PartsOutline.Regular(8, s * .08, s * .08), Grey);
                return m.Finish();
            }
            m.Round(8, new[] { s * .2, -Skirt * s, s * .2, s * .05, s * .13, s * .1, s * .13, s * .16, s * .06, s * .2 }, PartBand.Flat(Graphite), PartBand.Flat(Grey), PartBand.Flat(Gold), PartBand.Flat(Graphite));
            m.Face(PartsSolid.Backwards(PartsOutline.Regular(8, s * .2, -Skirt * s)), Graphite);
            m.Face(PartsOutline.Regular(8, s * .06, s * .2), Graphite);
            foreach (int x in new[] { -1, 1 }) m.Bar(P(x * s * .06, 0, s * .12), P(x * s * .06, -.1 * s, s * .5), Up, s * .022, s * .04, Graphite, .8);
            dish.Round(12, new[] { s * .09, -s * .06, s * .16, s * .02, s * .34, s * .09, s * .45, s * .2, s * .44, s * .215, s * .33, s * .115, s * .1, s * .05 },
                       PartBand.Flat(Graphite), PartBand.Flat(Graphite), PartBand.Flat(Black), PartBand.Flat(Gold), PartBand.Plates(Grey, s * .006), PartBand.Flat(Grey));
            dish.Face(PartsSolid.Backwards(PartsOutline.Regular(12, s * .09, -s * .06)), Graphite);
            dish.Round(6, new[] { s * .12, s * .045, s * .012, s * .34, s * .03, s * .35, s * .03, s * .4 }, PartBand.Flat(Graphite), PartBand.Flat(RedLight), PartBand.Flat(Black));
            dish.Face(PartsOutline.Regular(6, s * .03, s * .4), Grey);
            return m.Finish();
        }

        public static PartShape Dome(double s, int level)
        {
            PartsSolid m = Standing(level, s, .46, .46, .3);
            m.BoxBlock(P(-.3 * s, -.3 * s, .3 * s), P(.3 * s, .3 * s, .54 * s));
            double r = s * .5, ball = s * .43, low = s * .13;
            if (level == 2)
            {
                m.Round(8, new[] { r, 0, ball * .7, s * .4 }, PartBand.Flat(Grey));
                m.Face(PartsSolid.Backwards(PartsOutline.Regular(8, r, 0)), Graphite);
                m.Face(PartsOutline.Regular(8, ball * .7, s * .4), Grey);
                return m.Finish();
            }
            Func<double, double> wide = a => ball * Math.Cos(a * Math.PI / 180.0), high = a => low + ball * Math.Sin(a * Math.PI / 180.0);
            m.Round(12, new[] { r, -Skirt * s, r, s * .06, r * .93, s * .1, ball, s * .1, ball, low, wide(28), high(28), wide(54), high(54), wide(76), high(76) },
                    PartBand.Plates(Graphite, s * .01), PartBand.Flat(Grey), PartBand.Flat(Black), PartBand.Flat(WhiteLight), PartBand.Plates(Grey, s * .008), PartBand.Plates(Grey, s * .008), PartBand.Flat(Graphite));
            m.Face(PartsSolid.Backwards(PartsOutline.Regular(12, r, -Skirt * s)), Graphite);
            m.Face(PartsOutline.Regular(12, wide(76), high(76)), Gold);
            return m.Finish();
        }

        public static PartShape Lamp(double s, int colour, int level)
        {
            string light = LampColours[(colour - 1) % LampColours.Length];
            PartsSolid m = Standing(level, s, .3, .3, 1);
            if (level == 2) return Far(m, s * .2, s * .2, s * .9, light);
            m.Round(6, new[] { s * .35, -Skirt * s, s * .35, s * .1, s * .2, s * .2, s * .2, s * .35, s * .28, s * .4, s * .28, s * .45, s * .24, s * .46, s * .24, s * .8, s * .3, s * .81, s * .3, s * .87, s * .12, s },
                    PartBand.Flat(Graphite), PartBand.Flat(Grey), PartBand.Flat(Black), PartBand.Flat(Grey), PartBand.Flat(Gold), PartBand.Flat(Grey), PartBand.Flat(light), PartBand.Flat(Grey), PartBand.Flat(Gold), PartBand.Flat(Graphite));
            m.Face(PartsSolid.Backwards(PartsOutline.Regular(6, s * .35, -Skirt * s)), Graphite);
            m.Face(PartsOutline.Regular(6, s * .12, s), Grey);
            return m.Finish();
        }

        // ---- Power and heat ----

        /// <summary>A wing of panels that folds like a concertina. It reaches away from the surface, and its cells look to the top.</summary>
        public static PartShape SolarWing(double s, int panels, int level)
        {
            double wide = s * .42, inner = s * .035, start = s * .1, step = (s * .98 - start) / panels, fold = Math.Min(s * .03, step * .25), thick = s * .008;
            PartsSolid m = Standing(level, s, .07, .07, .1);
            m.BoxBlock(P(-wide, -fold * 1.5, start), P(wide, fold * 1.5, s));
            if (level == 2) { panels = 1; step = s * .98 - start; fold = 0; }
            PartBand cells = PartBand.Plates(Solar, s * .0025, 1, 3);
            cells.Floor = Grey;
            for (int i = 0; i < panels; i++)
            {
                double z0 = start + step * (i + .03), z1 = start + step * (i + .97), y0 = i % 2 == 0 ? -fold : fold, y1 = -y0;
                foreach (int x in new[] { -1, 1 })
                {
                    double a = x < 0 ? -wide : inner, b = x < 0 ? -inner : wide;
                    Vec3[] front = { P(b, y0, z0), P(a, y0, z0), P(a, y1, z1), P(b, y1, z1) };
                    Sheet(m, front, thick, cells);
                }
            }
            if (level == 2) return m.Finish();
            m.Box(0, 0, s * .07, s * .07, -Skirt * s, s * .05, Graphite, PartBand.Plates(Grey, s * .006), .8, underside: Graphite);
            m.Box(0, 0, s * .03, s * .045, s * .04, start, Gold, PartBand.Flat(Graphite));
            m.Bar(P(0, 0, start * .9), P(0, 0, s), Up, s * .012, s * .012, Grey);
            m.Bar(P(-wide, 0, s * .99), P(wide, 0, s * .99), Out, s * .01, s * .012, Graphite);
            return m.Finish();
        }

        /// <summary>A thin sheet. front is its outline on the side with the cells.</summary>
        private static void Sheet(PartsSolid s, Vec3[] front, double thick, PartBand cells)
        {
            Vec3 down = PartsOutline.Normal(front) * -thick;
            s.Cover(front, cells);
            var back = new Vec3[front.Length];
            for (int i = 0; i < front.Length; i++) back[i] = front[i] + down;
            s.Face(PartsSolid.Backwards(back), Graphite);
            for (int i = 0; i < front.Length; i++)
            {
                int j = (i + 1) % front.Length;
                s.Face(new[] { back[i], back[j], front[j], front[i] }, Grey);
            }
        }

        /// <summary>A panel that stands on its edge and gets rid of heat on both sides.</summary>
        public static PartShape Radiator(double s, int level)
        {
            PartsSolid m = Standing(level, s, .06, .5, .36);
            double thick = s * .016;
            PartsSolid side = m.In(P(-thick / 2, 0, 0), Right, Out);   // in here X runs along the panel and Y away from the surface
            Vec3[] outline = { P(-s * .5, s * .09, 0), P(s * .5, s * .09, 0), P(s * .46, s * .35, 0), P(-s * .46, s * .35, 0) };
            side.Slab(outline, thick, PartBand.Plates(Graphite, s * .005, 1, 7), Grey);
            if (level == 2) return m.Finish();
            foreach (int y in new[] { -1, 1 })
            {
                m.Box(0, y * s * .3, s * .05, s * .05, -Skirt * s, s * .04, Graphite, PartBand.Flat(Grey), .8, underside: Graphite);
                m.Box(0, y * s * .3, s * .02, s * .03, s * .03, s * .12, Gold, PartBand.Flat(Gold));
            }
            m.Bar(P(0, -s * .47, s * .352), P(0, s * .47, s * .352), Out, s * .014, s * .008, RedLight);
            m.Tube(new[] { P(0, -s * .42, -Skirt * s), P(0, -s * .42, s * .06), P(0, s * .42, s * .06), P(0, s * .42, -Skirt * s) }, Right, s * .016, 6, Grey, Graphite);
            return m.Finish();
        }

        public static PartShape Vent(double s, int level)
        {
            double x = s * .5, y = s * .36, rim = s * .07, top = s * .14, floor = s * .03;
            PartsSolid m = Standing(level, s, .5, .36, .15);
            if (level == 2) return Far(m, x, y, top, Black);
            Func<double, double, Vec3[]> ring = (inset, z) => PartsSolid.Rectangle(0, 0, x - inset, y - inset, z);
            m.Loft(new[] { ring(0, -Skirt * s), ring(0, top * .75), ring(rim * .4, top), ring(rim, top), ring(rim, floor) },
                   new[] { PartBand.Plates(Graphite, s * .012, 1, 3), PartBand.Flat(Grey), PartBand.Flat(Grey), PartBand.Flat(Black) });
            m.Face(ring(rim, floor), Groove);
            m.Face(PartsSolid.Backwards(ring(0, -Skirt * s)), Graphite);
            const int Slats = 5;
            for (int i = 0; i < Slats; i++)
            {
                double at = (y - rim) * (2.0 * (i + .5) / Slats - 1.0);
                m.Bar(P(-x + rim * .6, at, top * .55), P(x - rim * .6, at, top * .55), P(0, .75, .66), s * .008, s * .038, Grey);
            }
            return m.Finish();
        }

        // ---- Pipes and stores ----

        public static PartShape Pipes(double s, int level)
        {
            PartsSolid m = Standing(level, s, .15, .5, .13);
            if (level == 2) return Far(m, s * .12, s * .48, s * .1, Graphite, .9);
            foreach ((double x, double high, double half, double r, string material) in new[]
                     { (-.1, .065, .42, .026, Graphite), (0.0, .095, .48, .034, Grey), (.1, .065, .42, .026, Graphite) })
                m.Tube(new[] { P(x * s, -half * s, -Skirt * s), P(x * s, -half * s, (high - .035) * s), P(x * s, -(half - .035) * s, high * s), P(x * s, (half - .035) * s, high * s), P(x * s, half * s, (high - .035) * s), P(x * s, half * s, -Skirt * s) },
                       Right, r * s, 6, material, Graphite);
            foreach (double y in new[] { -.28, 0.0, .28 }) m.Box(0, y * s, s * .145, s * .022, -Skirt * s, s * .078, Gold, PartBand.Flat(Graphite), underside: Graphite);
            return m.Finish();
        }

        public static PartShape Bottles(double s, int level)
        {
            PartsSolid m = Standing(level, s, .36, .5, .25);
            if (level == 2) return Far(m, s * .33, s * .42, s * .22, Grey, .85);
            foreach (int x in new[] { -1, 0, 1 })
            {
                PartsSolid b = m.In(P(x * s * .225, 0, s * .14), Up, Out);
                string end = x == 0 ? Gold : Graphite;
                double r = s * .105;
                b.Round(8, new[] { r * .45, -s * .48, r, -s * .4, r, -s * .1, r * 1.06, -s * .09, r * 1.06, s * .09, r, s * .1, r, s * .4, r * .45, s * .48 },
                        PartBand.Flat(end), PartBand.Flat(Grey), PartBand.Flat(Grey), PartBand.Flat(end), PartBand.Flat(Grey), PartBand.Flat(Grey), PartBand.Flat(end));
                b.Face(PartsSolid.Backwards(PartsOutline.Regular(8, r * .45, -s * .48)), Graphite);
                b.Face(PartsOutline.Regular(8, r * .45, s * .48), Graphite);
            }
            foreach (int y in new[] { -1, 1 }) m.Box(0, y * s * .26, s * .35, s * .035, -Skirt * s, s * .12, Black, PartBand.Flat(Graphite), underside: Graphite);
            m.Tube(new[] { P(-s * .225, s * .46, s * .14), P(s * .225, s * .46, s * .14) }, Out, s * .02, 6, Grey, Graphite);
            return m.Finish();
        }

        /// <summary>Boxes of equipment in four fixed patterns. What stands beside the middle line stands on both sides of it.</summary>
        public static PartShape Boxes(double s, int pattern, int level)
        {
            // Middle (x, y), half the size (x, y) and height, in sizes.
            var patterns = new[]
            {
                new[] { (0.0, 0.0, .16, .24, .2, Graphite), (0.0, .36, .12, .1, .12, Black), (.29, .12, .1, .22, .13, Black), (.28, -.25, .12, .12, .18, Grey), (0.0, -.38, .13, .09, .08, Graphite) },
                new[] { (0.0, .14, .24, .18, .14, Black), (0.0, -.26, .1, .16, .26, Grey), (.24, -.24, .1, .18, .12, Graphite), (.36, .2, .08, .26, .09, Graphite), (0.0, .4, .2, .06, .2, Gold) },
                new[] { (.2, .22, .16, .2, .16, Graphite), (.2, -.24, .16, .2, .1, Black), (0.0, 0.0, .07, .46, .22, Black), (.42, 0.0, .06, .34, .07, Grey) },
                new[] { (0.0, 0.0, .3, .12, .12, Graphite), (0.0, .3, .16, .14, .2, Black), (0.0, -.3, .16, .14, .2, Black), (.36, .28, .1, .12, .1, Grey), (.36, -.28, .1, .12, .1, Grey) }
            };
            PartsSolid m = Standing(level, s, .5, .5, .24);
            if (level == 2) return Far(m, s * .36, s * .4, s * .12, Graphite);
            foreach ((double x, double y, double halfX, double halfY, double high, string material) in patterns[(pattern - 1) % patterns.Length])
                foreach (int way in x > 0 ? new[] { -1, 1 } : new[] { 1 })
                    m.Box(way * x * s, y * s, halfX * s, halfY * s, -Skirt * s, high * s, material, PartBand.Plates(material, s * .012), .92, underside: Graphite);
            foreach (int x in new[] { -1, 1 })
                m.Tube(new[] { P(x * s * .22, -s * .46, -Skirt * s), P(x * s * .22, -s * .46, s * .05), P(x * s * .22, s * .46, s * .05), P(x * s * .22, s * .46, -Skirt * s) }, Right, s * .018, 6, Grey, Graphite);
            m.Box(0, 0, s * .03, s * .03, s * .1, s * .28, Black, PartBand.Flat(WhiteLight));
            return m.Finish();
        }

        // ---- For people and ships ----

        public static PartShape Hatch(double s, int level)
        {
            double r = s * .5;
            PartsSolid m = Standing(level, s, .47, .47, .14);
            if (level == 2)
            {
                m.Round(8, new[] { r, 0, r * .85, s * .1 }, PartBand.Flat(Grey));
                m.Face(PartsSolid.Backwards(PartsOutline.Regular(8, r, 0)), Graphite);
                m.Face(PartsOutline.Regular(8, r * .85, s * .1), Graphite);
                return m.Finish();
            }
            m.Round(8, new[] { r, -Skirt * s, r, s * .05, r * .9, s * .1, r * .84, s * .1, r * .78, s * .1, r * .74, s * .06 },
                    PartBand.Plates(Graphite, s * .012), PartBand.Flat(Grey), PartBand.Flat(Grey), PartBand.Flat(WhiteLight), PartBand.Flat(Black));
            m.Face(PartsSolid.Backwards(PartsOutline.Regular(8, r, -Skirt * s)), Graphite);
            m.Plate(PartsOutline.Regular(8, r * .74, s * .06), Grey, s * .02, s * .015);
            foreach (int y in new[] { -1, 1 })
            {
                m.Box(0, y * s * .43, s * .09, s * .06, s * .02, s * .13, Black, PartBand.Flat(Gold), underside: Black);
                m.Bar(P(-s * .13, y * s * .13, s * .115), P(s * .13, y * s * .13, s * .115), Out, s * .014, s * .014, Gold);
            }
            foreach (int x in new[] { -1, 1 }) m.Bar(P(x * s * .13, -s * .15, s * .1), P(x * s * .13, s * .15, s * .1), Out, s * .018, s * .03, Graphite);
            return m.Finish();
        }

        public static PartShape Ladder(double s, int level)
        {
            const int Rungs = 12;
            PartsSolid m = Standing(level, s, .065, .5, .06);
            if (level == 2) return Far(m, s * .055, s * .48, s * .05, Grey);
            foreach (int x in new[] { -1, 1 })
                m.Tube(new[] { P(x * s * .055, -s * .49, -Skirt * s), P(x * s * .055, -s * .49, s * .03), P(x * s * .055, -s * .47, s * .05), P(x * s * .055, s * .47, s * .05), P(x * s * .055, s * .49, s * .03), P(x * s * .055, s * .49, -Skirt * s) },
                       Right, s * .011, 4, Gold, Graphite);
            for (int i = 0; i < Rungs; i++)
            {
                double y = s * .88 * ((i + .5) / Rungs - .5);
                m.Tube(new[] { P(-s * .055, y, s * .05), P(s * .055, y, s * .05) }, Out, s * .007, 4, Grey);
            }
            return m.Finish();
        }

        /// <summary>A folded arm on a turntable, with a load hook at its end.</summary>
        public static PartShape Crane(double s, int level)
        {
            PartsSolid m = Standing(level, s, .12, .12, .12);
            m.BoxBlock(P(-.08 * s, -.4 * s, .1 * s), P(.08 * s, .6 * s, .48 * s));
            Vec3 elbow = P(0, -.26 * s, .38 * s), end = P(0, .56 * s, .4 * s);
            if (level == 2)
            {
                m.Bar(P(0, 0, 0), elbow, Right, s * .05, s * .05, Graphite, .7);
                m.Bar(elbow, end, Out, s * .04, s * .05, Gold, .5);
                return m.Finish();
            }
            m.Round(8, new[] { s * .13, -Skirt * s, s * .13, s * .03, s * .1, s * .05, s * .1, s * .1 }, PartBand.Plates(Graphite, s * .006), PartBand.Flat(Grey), PartBand.Flat(Gold));
            m.Face(PartsSolid.Backwards(PartsOutline.Regular(8, s * .13, -Skirt * s)), Graphite);
            m.Face(PartsOutline.Regular(8, s * .1, s * .1), Black);
            foreach (int x in new[] { -1, 1 })
            {
                m.Bar(P(x * s * .055, 0, s * .08), elbow + P(x * s * .055, 0, 0), Right, s * .035, s * .016, Graphite, .8);
                m.Bar(P(x * s * .02, s * .06, s * .1), P(x * s * .02, -s * .1, s * .36), Right, s * .01, s * .01, Grey);
            }
            PartBand sides = PartBand.Plates(Gold, s * .005, 4);
            m.Beam(elbow - P(0, s * .07, 0), end, Out, s * .034, s * .05, s * .02, s * .025, sides, true);
            m.Bar(elbow - P(s * .08, 0, 0), elbow + P(s * .08, 0, 0), Out, s * .035, s * .035, Grey);
            m.Box(0, -s * .34, s * .055, s * .05, s * .32, s * .44, Black, PartBand.Plates(Graphite, s * .006));
            m.Face(PartsSolid.Backwards(PartsSolid.Rectangle(0, -s * .34, s * .055, s * .05, s * .32)), Black);
            m.Bar(P(0, s * .54, s * .4), P(0, s * .54, s * .2), Right, s * .006, s * .006, Grey);
            m.Bar(P(0, s * .54, s * .22), P(0, s * .54, s * .14), Right, s * .022, s * .022, RedLight, .6);
            return m.Finish();
        }

        /// <summary>Two claws that hold a ship or a container.</summary>
        public static PartShape Clamp(double s, int level)
        {
            PartsSolid m = Standing(level, s, .46, .13, .1);
            m.BoxBlock(P(-.48 * s, -.07 * s, .1 * s), P(-.1 * s, .07 * s, .7 * s));
            m.BoxBlock(P(.1 * s, -.07 * s, .1 * s), P(.48 * s, .07 * s, .7 * s));
            foreach (int x in new[] { -1, 1 })
            {
                Vec3[] path = { P(x * s * .3, 0, 0), P(x * s * .42, 0, s * .3), P(x * s * .34, 0, s * .56), P(x * s * .14, 0, s * .68) };
                m.Tube(path, Up, s * .065, 4, Graphite, Graphite);
                Vec3 tip = (path[3] - path[2]).Normalized();
                m.Bar(path[3] - tip * (s * .05), path[3] + tip * (s * .025), Up, s * .062, s * .062, Gold);
                if (level == 2) continue;
                m.Bar(P(x * s * .12, 0, s * .06), P(x * s * .37, 0, s * .3), Up, s * .02, s * .02, Grey);
                m.Bar(P(x * s * .42, -s * .085, s * .3), P(x * s * .42, s * .085, s * .3), Out, s * .035, s * .035, Grey);
            }
            if (level == 2) return m.Finish();
            m.Box(0, 0, s * .46, s * .13, -Skirt * s, s * .07, Graphite, PartBand.Plates(Black, s * .012, 1, 3), .93, underside: Graphite);
            m.Box(0, 0, s * .1, s * .08, s * .06, s * .13, Grey, PartBand.Flat(WhiteLight), .8);
            return m.Finish();
        }

        /// <summary>Four small nozzles that turn a ship.</summary>
        public static PartShape Thruster(double s, int level)
        {
            PartsSolid m = Standing(level, s, .34, .34, .42);
            m.BoxBlock(P(-.5 * s, -.5 * s, .14 * s), P(.5 * s, .5 * s, .4 * s));
            if (level == 2) return Far(m, s * .34, s * .34, s * .4, Graphite, .6);
            m.Box(0, 0, s * .34, s * .34, -Skirt * s, s * .4, Graphite, PartBand.Plates(Black, s * .02), .62, underside: Graphite);
            for (int i = 0; i < 4; i++)
            {
                double a = Math.PI / 2.0 * i;
                var way = P(Math.Cos(a), Math.Sin(a), .25);
                PartsSolid n = m.In(P(0, 0, s * .2) + way.Normalized() * (s * .2), way, Out);
                n.Round(6, new[] { s * .05, 0, s * .06, s * .12, s * .13, s * .3, s * .11, s * .3, s * .05, s * .17 }, PartBand.Flat(Grey), PartBand.Flat(Grey), PartBand.Flat(Gold), PartBand.Flat(Black));
                n.Face(PartsOutline.Regular(6, s * .05, s * .17), BlueLight);
            }
            return m.Finish();
        }
    }
}
