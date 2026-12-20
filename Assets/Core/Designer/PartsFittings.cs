using System;
using static RelativisticTrader.Core.PartsKit;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>More small things that stand on a surface. The rules are those of PartsDetails.</summary>
    internal static class PartsFittings
    {
        private static readonly Vec3 Right = P(1, 0, 0), Up = P(0, 1, 0), Out = P(0, 0, 1);
        private static readonly int[] Both = { -1, 1 };
        private const double Low = -PartsDetails.Skirt;

        /// <summary>A box that goes into the surface.</summary>
        private static void Foot(PartsSolid m, double s, double x, double y, double halfX, double halfY, double high, string walls, PartBand roof, double taper = 1.0)
        {
            m.Box(x * s, y * s, halfX * s, halfY * s, Low * s, high * s, walls, roof, taper, Graphite);
        }

        /// <summary>A round foot with a flat top. It carries what turns.</summary>
        private static void Turntable(PartsSolid m, double s, double radius, double high)
        {
            m.Round(8, new[] { radius * s, Low * s, radius * s, high * s * .5, radius * s * .85, high * s }, PartBand.Plates(Graphite, s * .008), PartBand.Flat(Gold));
            m.Disc(8, radius * s * .85, high * s, PartBand.Flat(Black));
            m.Disc(8, radius * s, Low * s, PartBand.Flat(Graphite), true);
        }

        // ---- Looking and talking ----

        public static PartShape Whips(double s, int level)
        {
            PartsSolid m = PartsDetails.Standing(level, s, .26, .12, .08);
            m.BoxBlock(P(-.2 * s, -.05 * s, .08 * s), P(.2 * s, .05 * s, s));
            Foot(m, s, 0, 0, .26, .12, .07, Graphite, PartBand.Plates(Black, s * .008), .9);
            foreach ((double x, double y, double high) in new[] { (0.0, 0.0, .97), (-.12, -.03, .74), (.12, -.03, .74), (-.21, .03, .5), (.21, .03, .5) })
            {
                PartsSolid rod = m.Moved(x * s, y * s, 0);
                if (level == 2) { rod.Bar(P(0, 0, s * .05), P(0, 0, high * s), Up, s * .014, s * .014, Grey, .5); continue; }
                rod.Prism(6, s * .032, s * .05, s * .16, PartBand.Flat(Gold), PartBand.Flat(Grey), null);
                rod.Round(6, new[] { s * .014, s * .15, s * .005, high * s }, PartBand.Flat(Grey));
                rod.Prism(6, s * .014, high * s, (high + .03) * s, PartBand.Flat(RedLight), PartBand.Flat(RedLight), RedLight);
            }
            return m.Finish();
        }

        /// <summary>A flat antenna that looks up at a slant.</summary>
        public static PartShape FlatAntenna(double s, int level)
        {
            PartsSolid m = PartsDetails.Standing(level, s, .2, .2, .12);
            m.BoxBlock(P(-.42 * s, -.3 * s, .2 * s), P(.42 * s, .34 * s, .85 * s));
            PartsSolid panel = m.In(P(0, 0, s * .52), P(0, .5, .86), Up);
            Func<double, double, Vec3[]> ring = (k, z) => PartsOutline.CutBox(s * .42 * k, s * .42 * k, s * .14 * k, s * z);
            panel.Loft(new[] { ring(.55, -.1), ring(1, -.03), ring(1, .02), ring(.94, .035) }, new[] { PartBand.Flat(Graphite), PartBand.Flat(Gold), PartBand.Flat(Grey) });
            panel.Face(PartsSolid.Backwards(ring(.55, -.1)), Black);
            panel.Face(ring(.94, .035), Black);
            if (level < 2)
                for (int i = 0; i < 25; i++)   // the elements, without the corners
                    if (i % 24 != 0 && i != 4 && i != 20) panel.Box((i % 5 - 2) * s * .145, (i / 5 - 2) * s * .145, s * .058, s * .058, s * .035, s * .05, White, PartBand.Flat(White), .85);
            foreach (int x in Both) m.Bar(P(x * s * .11, -s * .02, s * .04), P(x * s * .16, -s * .05, s * .47), Up, s * .03, s * .03, Grey);
            if (level < 2) m.Bar(P(0, -s * .12, s * .06), P(0, -s * .2, s * .36), Right, s * .02, s * .02, Gold);
            Turntable(m, s, .22, .1);
            return m.Finish();
        }

        public static PartShape Telescope(double s, int level)
        {
            PartsSolid m = PartsDetails.Standing(level, s, .24, .24, .14);
            m.BoxBlock(P(-.2 * s, -.25 * s, .2 * s), P(.2 * s, .5 * s, .95 * s));
            Turntable(m, s, .25, .12);
            foreach (int x in Both) m.Bar(P(x * s * .21, 0, s * .05), P(x * s * .21, 0, s * .5), Up, s * .035, s * .07, Graphite, .7);
            PartsSolid tube = m.In(P(0, 0, s * .46), P(0, .62, .78), Up);
            if (level == 2)
            {
                tube.Prism(8, s * .16, -s * .28, s * .52, PartBand.Flat(White), PartBand.Flat(Glass));
                return m.Finish();
            }
            tube.Round(12, new[] { s * .09, -s * .32, s * .13, -s * .28, s * .13, -s * .1, s * .16, -s * .06, s * .16, s * .4, s * .185, s * .42, s * .185, s * .53, s * .155, s * .53, s * .14, s * .44 },
                       PartBand.Flat(Graphite), PartBand.Flat(Graphite), PartBand.Flat(Gold), PartBand.Plates(White, s * .006, 2), PartBand.Flat(Grey), PartBand.Flat(Gold), PartBand.Flat(Grey), PartBand.Flat(Black));
            tube.Disc(12, s * .09, -s * .32, PartBand.Flat(Black), true);
            tube.Disc(12, s * .14, s * .44, PartBand.Flat(BlueLight));
            tube.Bar(P(0, s * .2, -s * .16), P(0, s * .2, s * .2), Right, s * .03, s * .03, Black);   // the finder
            return m.Finish();
        }

        /// <summary>A round head with two lenses that measures what is round it.</summary>
        public static PartShape Surveyor(double s, int level)
        {
            PartsSolid m = PartsDetails.Standing(level, s, .34, .34, .16);
            m.BoxBlock(P(-.26 * s, -.3 * s, .16 * s), P(.26 * s, .5 * s, .56 * s));
            Turntable(m, s, .36, .12);
            Func<double, double, double, Vec3[]> ring = (x, y, z) => PartsOutline.CutBox(x * s, y * s, s * .09, z * s);
            m.Loft(new[] { ring(.24, .28, .105), ring(.28, .31, .24), ring(.26, .28, .4), ring(.17, .18, .5) }, new[] { PartBand.Flat(Graphite), PartBand.Plates(White, s * .008), PartBand.Flat(Grey) });
            m.Face(ring(.17, .18, .5), Graphite);
            m.Face(PartsSolid.Backwards(ring(.24, .28, .105)), Graphite);
            foreach (int x in Both)
            {
                PartsSolid lens = m.In(P(x * s * .12, s * .18, s * .32), P(0, 1, .12), Out);
                lens.Round(level == 2 ? 6 : 8, new[] { s * .085, 0, s * .085, s * .24, s * .1, s * .25, s * .1, s * .31 }, PartBand.Flat(Black), PartBand.Flat(Gold), PartBand.Flat(Gold));
                lens.Disc(level == 2 ? 6 : 8, s * .1, s * .31, Panes(BlueLight, s * .12, 1, 1, Graphite));
            }
            if (level == 2) return m.Finish();
            m.Prism(8, s * .07, s * .49, s * .58, PartBand.Flat(WhiteLight), PartBand.Flat(Grey), null);
            return m.Finish();
        }

        // ---- Light and glass ----

        public static PartShape Floodlights(double s, int level)
        {
            PartsSolid m = PartsDetails.Standing(level, s, .36, .12, .08);
            m.BoxBlock(P(-.46 * s, -.12 * s, .4 * s), P(.46 * s, .16 * s, .95 * s));
            PartsSolid rack = m.In(P(0, 0, s * .66), P(0, .85, .4), Out);
            rack.Block(0, 0, s * .46, s * .26, -s * .07, 0, PartBand.Flat(Graphite), Panes(WhiteLight, s * .26, 2, 3, Black));
            foreach (int x in Both)
            {
                Foot(m, s, x * .3, 0, .08, .12, .06, Graphite, PartBand.Flat(Grey), .8);
                m.Bar(P(x * s * .3, 0, 0), P(x * s * .3, -s * .02, s * .6), Up, s * .025, s * .03, Gold);
                if (level < 2) m.Bar(P(x * s * .3, -s * .1, s * .02), P(x * s * .3, -s * .08, s * .74), Up, s * .015, s * .015, Grey);
            }
            return m.Finish();
        }

        /// <summary>A row of lit windows in a thick frame.</summary>
        public static PartShape Windows(double s, int level)
        {
            PartsSolid m = PartsDetails.Standing(level, s, .13, .5, .07);
            Foot(m, s, 0, 0, .13, .5, .035, Graphite, PartBand.Flat(Grey), .96);
            m.Box(0, 0, s * .105, s * .475, s * .03, s * .07, White, PartsKit.Windows(s * .14, 1, 6, Graphite), .94);
            if (level == 2) return m.Finish();
            foreach (int y in Both) m.Box(0, y * s * .487, s * .06, s * .01, s * .02, s * .065, Gold, PartBand.Flat(Gold), underside: Gold);
            return m.Finish();
        }

        /// <summary>A long room of glass that bulges out of the wall.</summary>
        public static PartShape BayWindow(double s, int level)
        {
            PartsSolid m = PartsDetails.Standing(level, s, .34, .5, .12);
            m.BoxBlock(P(-.26 * s, -.42 * s, .12 * s), P(.26 * s, .42 * s, .34 * s));
            Func<double, double, Vec3[]> ring = (inset, z) => PartsOutline.CutBox((.34 - inset) * s, (.5 - inset) * s, (.17 - inset * .4) * s, z * s);
            PartBand glass = new PartBand { BySide = i => Panes(Glass, s * .16, 1, i % 4 == 0 ? 3 : 1, White) };
            m.Loft(new[] { ring(0, Low), ring(0, .06), ring(.03, .1), ring(.05, .21), ring(.16, .33) }, new[] { PartBand.Flat(Graphite), PartBand.Flat(Gold), glass, glass });
            m.Face(ring(.16, .33), White);
            m.Face(PartsSolid.Backwards(ring(0, Low)), Graphite);
            if (level < 2) m.Box(0, 0, s * .08, s * .2, s * .32, s * .37, Graphite, PartBand.Flat(WhiteLight), .9);
            return m.Finish();
        }

        // ---- Useful things ----

        public static PartShape Railing(double s, int level)
        {
            const int Posts = 6;
            PartsSolid m = PartsDetails.Standing(level, s, .03, .5, .2);
            foreach (double high in level == 2 ? new[] { .2 } : new[] { .2, .14, .08 }) m.Bar(P(0, -s * .5, high * s), P(0, s * .5, high * s), Out, s * (high > .15 ? .013 : .008), s * (high > .15 ? .013 : .008), high > .15 ? Gold : Grey);
            for (int i = 0; i < Posts; i++)
            {
                if (level == 2 && i % (Posts - 1) != 0) continue;
                double y = (i - (Posts - 1) / 2.0) * .19;
                m.Bar(P(0, y * s, Low * s * .8), P(0, y * s, .195 * s), Up, s * .011, s * .011, Graphite);
                if (level < 2) Foot(m, s, 0, y, .03, .025, .012, Grey, PartBand.Flat(Grey));
            }
            return m.Finish();
        }

        /// <summary>An empty board on two posts. What it says is up to whoever paints it.</summary>
        public static PartShape Sign(double s, int level)
        {
            PartsSolid m = PartsDetails.Standing(level, s, .36, .07, .06);
            m.BoxBlock(P(-.5 * s, -.04 * s, .2 * s), P(.5 * s, .04 * s, .72 * s));
            PartBand board = PartBand.Plates(White, s * .006), edge = PartBand.Flat(Graphite);
            board.Floor = Graphite;
            m.Block(0, 0, s * .5, s * .03, s * .22, s * .7, PartBand.Alternate(edge, board), edge);
            foreach (int x in Both)
            {
                m.Bar(P(x * s * .3, 0, Low * s * .8), P(x * s * .3, 0, s * .24), Up, s * .025, s * .025, Grey);
                if (level == 2) continue;
                Foot(m, s, x * .3, 0, .06, .07, .03, Graphite, PartBand.Flat(Grey), .8);
                foreach (int y in Both) m.Bar(P(x * s * .34, 0, s * .69), P(x * s * .34, y * s * .1, s * .74), Right, s * .01, s * .01, Grey);
            }
            if (level < 2) foreach (int y in Both) m.Bar(P(-s * .42, y * s * .1, s * .74), P(s * .42, y * s * .1, s * .74), Out, s * .014, s * .012, WhiteLight);   // it lights the board
            return m.Finish();
        }

        /// <summary>A thick plate with bolts, to put over something.</summary>
        public static PartShape Panel(double s, int level)
        {
            PartsSolid m = PartsDetails.Standing(level, s, .38, .5, .06);
            Func<double, double, Vec3[]> ring = (inset, z) => PartsOutline.CutBox((.38 - inset) * s, (.5 - inset) * s, (.1 - inset * .4) * s, z * s);
            m.Loft(new[] { ring(0, Low), ring(0, .02), ring(.03, .045) }, new[] { PartBand.Flat(Graphite), PartBand.Flat(Grey) });
            m.Face(PartsSolid.Backwards(ring(0, Low)), Graphite);
            m.Face(ring(.03, .045), Black);
            if (level == 2) return m.Finish();
            foreach (int y in Both)
            {
                m.Box(0, y * s * .2, s * .27, s * .16, s * .045, s * .065, Graphite, PartBand.Flat(Graphite), .94);
                foreach (int x in Both) m.Moved(x * s * .31, y * s * .38, 0).Prism(6, s * .022, s * .04, s * .065, PartBand.Flat(Gold), PartBand.Flat(Gold), null);
                foreach (int x in Both) m.Moved(x * s * .31, y * s * .1, 0).Prism(6, s * .022, s * .04, s * .065, PartBand.Flat(Gold), PartBand.Flat(Gold), null);
                m.Bar(P(-s * .12, y * s * .2, s * .078), P(s * .12, y * s * .2, s * .078), Out, s * .016, s * .018, Gold);
            }
            return m.Finish();
        }

        public static PartShape Valve(double s, int level)
        {
            PartsSolid m = PartsDetails.Standing(level, s, .12, .5, .2);
            m.BoxBlock(P(-.18 * s, -.18 * s, .2 * s), P(.18 * s, .18 * s, .46 * s));
            PartsSolid pipe = m.In(P(0, 0, s * .12), Up, Out);
            PartBand grey = PartBand.Flat(Grey), gold = PartBand.Flat(Gold);
            pipe.Prism(level == 2 ? 6 : 8, s * .075, -s * .5, s * .5, grey, PartBand.Flat(Black), Black);
            m.Prism(level == 2 ? 6 : 8, s * .04, s * .15, s * .42, PartBand.Flat(Graphite), PartBand.Flat(Gold), null);
            if (level == 2)
            {
                m.Prism(8, s * .18, s * .35, s * .4, PartBand.Flat(RedLight), PartBand.Flat(RedLight), RedLight);
                return m.Finish();
            }
            foreach (double y in new[] { -.44, -.17, .17, .44 }) pipe.Prism(8, s * .115, y * s - s * .025, y * s + s * .025, gold, gold, Gold);
            pipe.Round(8, new[] { s * .07, -s * .13, s * .12, -s * .07, s * .12, s * .07, s * .07, s * .13 }, PartBand.Flat(Graphite), PartBand.Plates(Graphite, s * .006), PartBand.Flat(Graphite));
            m.Torus(12, s * .165, s * .02, s * .02, 6, _ => PartBand.Flat(RedLight), s * .38);
            for (int i = 0; i < 4; i++) m.Turned((i + .5) / 4.0).Bar(P(s * .03, 0, s * .38), P(s * .16, 0, s * .38), Out, s * .012, s * .012, Grey);
            foreach (int y in Both) Foot(m, s, 0, y * .32, .1, .04, .07, Graphite, PartBand.Flat(Graphite), .8);
            return m.Finish();
        }

        public static PartShape Fan(double s, int level)
        {
            const int Blades = 6;
            PartsSolid m = PartsDetails.Standing(level, s, .46, .46, .16);
            int sides = m.Sides(16);
            PartBand rim = PartBand.Flat(Grey);
            m.Round(sides, new[] { s * .48, Low * s, s * .5, s * .04, s * .5, s * .12, s * .46, s * .16, s * .4, s * .16, s * .38, s * .04 }, PartBand.Flat(Graphite), PartBand.Plates(Graphite, s * .008), PartBand.Flat(Gold), rim, PartBand.Flat(Black));
            m.Disc(sides, s * .48, Low * s, PartBand.Flat(Graphite), true);
            m.Disc(sides, s * .38, s * .04, PartBand.Flat(Groove));
            for (int i = 0; i < Blades; i++)
            {
                Vec3[] blade = { P(s * .06, -s * .03, 0), P(s * .36, -s * .11, 0), P(s * .36, s * .11, 0), P(s * .06, s * .03, 0) };
                m.Turned((i + .5) / Blades).Moved(0, 0, s * .085).Slab(blade, s * .015, PartBand.Flat(White), Grey);
            }
            if (level == 2) return m.Finish();
            m.Prism(8, s * .09, s * .04, s * .14, PartBand.Flat(Gold), PartBand.Flat(Graphite), null);
            foreach (int x in Both)
            {
                m.Bar(P(0, x * s * .43, s * .15), P(0, x * s * .05, s * .15), Out, s * .012, s * .012, Grey);
                m.Bar(P(x * s * .43, 0, s * .15), P(x * s * .05, 0, s * .15), Out, s * .012, s * .012, Grey);
            }
            return m.Finish();
        }
    }
}
