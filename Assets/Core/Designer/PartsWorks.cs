using System;
using static RelativisticTrader.Core.PartsKit;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>The shapes of works that make or take apart materials.</summary>
    internal static class PartsWorks
    {
        private static readonly Vec3 Out = P(0, 0, 1), Along = P(1, 0, 0), Back = P(0, 1, 0);

        public static void Refinery(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .16), plate = r * .01;
            PartsSolid u = s.Upright();
            u.Platform(r, r * .68, r * .12, port, plate);
            foreach ((double x, double radius, double high, string material) in new[] { (0.0, .14, 1.55, White), (.40, .11, 1.15, Grey), (.74, .13, .8, White) })
                foreach (int way in x > 0 ? new[] { -1, 1 } : new[] { 1 })
                {
                    PartsSolid column = u.Moved(way * x * r, r * .28, 0);
                    double k = radius * r, top = high * r;
                    column.Round(s.Sides(12), new[] { k, 0, k, top * .93, k * .5, top }, PartBand.Skin(material, plate, Count(high, .3)), PartBand.Flat(Gold));
                    column.Disc(s.Sides(12), k * .5, top, PartBand.Flat(Graphite));
                    for (int i = 1; i <= 3 && s.Level < 2; i++) column.Torus(12, k * 1.12, k * .14, r * .014, 4, _ => PartBand.Flat(i == 2 ? Gold : Graphite), top * i * .28);
                    column.RoundBlock(k, 0, top);
                }
            foreach (int x in new[] { -1, 1 })
            {
                u.Tube(new[] { P(0, r * .28, r * 1.3), P(x * r * .22, r * .28, r * 1.3), P(x * r * .22, r * .28, r * .95), P(x * r * .4, r * .28, r * .95) }, Back, r * .028, 6, Gold);
                u.Tube(new[] { P(x * r * .4, r * .28, r * .7), P(x * r * .74, r * .28, r * .7) }, Back, r * .028, 6, Gold);
                u.Moved(x * r * .34, -r * .32, r * .24).Globe(r * .2, PartBand.Skin(White, plate), Grey, Gold);
                u.Block(x * r * .78, -r * .32, r * .13, r * .24, 0, r * .3, Panes(YellowLight, r * .1, 2, 3, Graphite), PartBand.Plates(Grey, plate), null);
            }
            for (int i = 0; i < 3; i++) u.Bar(P(-r * .95, r * (-.06 + i * .07), r * .09), P(r * .95, r * (-.06 + i * .07), r * .09), Out, r * .022, r * .022, i == 1 ? Gold : Grey);
            u.Bar(P(0, -r * .5, 0), P(0, -r * .5, r * 1.1), Back, r * .03, r * .03, Graphite, .5);
            u.Prism(6, r * .035, r * 1.08, r * 1.17, PartBand.Flat(RedLight), PartBand.Flat(RedLight));
        }

        public static void Smelter(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .16), plate = r * .012;
            PartsSolid u = s.Upright();
            u.Prism(8, r, -r * .16, 0, PartBand.Skin(Graphite, plate, 1, 2), PartBand.Plates(Black, plate), Black);
            // The crucible, with its fire at the top and behind slits in its wall.
            u.Round(16, new[] { r * .3, r * .1, r * .62, r * .42, r * .7, r * .5, r * .7, r * .62, r * .7, r * 1.0, r * .76, r * 1.02, r * .76, r * 1.1, r * .6, r * 1.1, r * .54, r * .95 },
                    PartBand.Skin(Graphite, plate, 2), PartBand.Flat(Gold), Panes(RedLight, r * .14, 1, 1, Black), PartBand.Skin(Graphite, plate, 2), PartBand.Flat(Grey), PartBand.Flat(Gold), PartBand.Flat(Grey), PartBand.Flat(RedLight));
            u.Disc(16, r * .3, r * .1, PartBand.Flat(Black), true);
            u.Disc(16, r * .54, r * .95, PartBand.Flat(YellowLight));
            for (int i = 0; i < 4; i++)
            {
                PartsSolid leg = u.Turned((i + .5) / 4.0);
                leg.Beam(P(r * .86, 0, -plate), P(r * .78, 0, r * .9), Along, r * .09, r * .07, r * .07, r * .05, PartBand.Skin(Grey, plate, 3), true);
                leg.Bar(P(r * .8, 0, r * .74), P(r * .6, 0, r * .74), Out, r * .05, r * .05, Gold);
            }
            foreach (int x in new[] { -1, 1 })
            {
                PartsSolid chimney = u.Moved(x * r * .8, 0, 0);
                chimney.Round(8, new[] { r * .12, 0, r * .085, r * 1.6, r * .11, r * 1.62, r * .11, r * 1.72 }, PartBand.Skin(White, plate, 5), PartBand.Flat(Graphite), PartBand.Flat(RedLight));
                chimney.Disc(8, r * .11, r * 1.72, PartBand.Flat(Black));
                chimney.RoundBlock(r * .1, 0, r * 1.72);
            }
            u.PortBelow(port, -r * .16 - port * .5, port * .6);
            u.PortsBeside(port, r * 1.0 + port * .2, -r * .08 - port * .3, port * .5);
            u.RoundBlock(r, -r * .16, 0);
            u.RoundBlock(r * .72, r * .15, r * 1.1);
        }

        /// <summary>A large funnel with toothed rollers in it.</summary>
        public static void Crusher(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .17), plate = r * .012;
            PartsSolid u = s.Upright();
            Func<double, double, Vec3[]> square = (half, z) => PartsSolid.Rectangle(0, 0, r * half, r * half, r * z);
            u.Loft(new[] { square(.5, -.1), square(.5, .12), square(1, .72), square(1, .86), square(.92, .86), square(.46, .25) },
                   new[] { PartBand.Flat(Gold), PartBand.Skin(Graphite, plate, 3, 4), PartBand.Flat(Gold), PartBand.Flat(Grey), PartBand.Plates(Grey, plate, 2, 3) });
            u.Face(square(.46, .25), Black);
            foreach (int y in new[] { -1, 1 })
            {
                PartsSolid roller = u.In(P(-r * .62, y * r * .26, r * .42), Along, Out);
                roller.Prism(8, r * .16, 0, r * 1.24, PartBand.Plates(Grey, plate, 5), PartBand.Flat(Graphite));
                for (int i = 0; i < 8 && s.Level < 2; i++)
                    for (int k = 0; k < 5; k++)
                        roller.Turned((i + .5) / 8.0).Bar(P(r * .13, 0, r * (.22 + k * .2)), P(r * .245, 0, r * (.22 + k * .2)), Out, r * .045, r * .045, Gold, .3);
                foreach (int x in new[] { -1, 1 }) u.Block(x * r * .83, y * r * .5, r * .1, r * .16, r * .14, r * .42, PartBand.Skin(White, plate), PartBand.Flat(Grey));   // the motors
            }
            u.Block(0, 0, r * .62, r * .62, -r * .72, -r * .1, PartBand.Skin(Graphite, plate, 2, 4), PartBand.Flat(Grey), Black);
            foreach (int x in new[] { -1, 1 })
            {
                u.Block(x * r * .66, 0, r * .06, r * .4, -r * .6, -r * .22, Panes(YellowLight, r * .12, 2, 4, Black), PartBand.Flat(Graphite));
                foreach (int y in new[] { -1, 1 }) u.Bar(P(x * r * .56, y * r * .56, -r * .3), P(x * r * .93, y * r * .93, r * .7), Out, r * .045, r * .045, Grey);
            }
            // The belt that carries the crushed ore away
            u.Beam(P(0, -r * .5, -r * .52), P(0, -r * 1.35, -r * .3), Out, r * .2, r * .05, r * .2, r * .05, PartBand.Plates(Black, plate, 5), true);
            foreach (int x in new[] { -1, 1 }) u.Bar(P(x * r * .22, -r * .5, -r * .5), P(x * r * .22, -r * 1.36, -r * .27), Out, r * .025, r * .06, Gold);
            u.PortBelow(port, -r * .72 - port * .5, port * .6);
            u.In(P(0, r * .62 + port * .4, -r * .42), Back, Out).Port("back", port, port * .5);
            u.BoxBlock(P(-r * .62, -r * .62, -r * .72), P(r * .62, r * .62, r * .2));
            u.BoxBlock(P(-r, -r, r * .6), P(r, r, r * .86));
            u.BoxBlock(P(-r * .2, -r * 1.35, -r * .55), P(r * .2, -r * .5, -r * .25));
        }

        /// <summary>A boring head that eats into rock, with feet that brace it.</summary>
        public static void Drill(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .35), plate = r * .014, start = -r * 1.5;
            s.Round(12, new[] { r * .5, start + port * .3, r * .62, start + r * .3, r * .62, -r * .15, r * .72, -r * .1, r * .72, r * .1, r * .5, r * .12 },
                    PartBand.Skin(Graphite, plate), PartBand.Skin(White, plate, 4), PartBand.Flat(Grey), PartBand.Skin(Gold, plate), PartBand.Flat(Grey));
            s.Disc(12, r * .5, start + port * .3, PartBand.Flat(Graphite), true);
            s.Prism(12, r * .5, r * .08, r * .24, PartBand.Flat(RedLight), PartBand.Flat(Graphite), null);
            foreach ((double wide, double next, double z, int teeth) in new[] { (1.0, .78, .22, 12), (.74, .54, .56, 12), (.5, .32, .9, 8), (.28, .1, 1.24, 4) })
            {
                s.Round(s.Sides(12), new[] { r * wide * .8, r * z, r * wide, r * (z + .08), r * wide, r * (z + .16), r * next, r * (z + .35) }, PartBand.Flat(Graphite), PartBand.Flat(Gold), PartBand.Skin(Grey, plate));
                s.Disc(s.Sides(12), r * wide * .8, r * z, PartBand.Flat(Graphite), true);
                s.Disc(s.Sides(12), r * next, r * (z + .35), PartBand.Flat(Graphite));
                for (int i = 0; i < teeth && s.Level < 2; i++)
                    s.Turned((i + .5) / teeth).Bar(P(r * wide * .9, 0, r * (z + .1)), P(r * (wide * 1.0 + .03), 0, r * (z + .34)), Back, r * .05, r * .05, Black, .25);
            }
            for (int i = 0; i < 4; i++)
            {
                PartsSolid brace = s.Turned((i + .5) / 4.0);
                foreach (double z in new[] { -1.0, -.45 }) brace.Bar(P(r * .5, 0, r * z), P(r * .95, 0, r * z), Out, r * .05, r * .05, Grey);
                brace.Beam(P(r * .97, 0, -r * 1.2), P(r * .97, 0, -r * .25), Along, r * .2, r * .07, r * .2, r * .07, PartBand.Skin(Graphite, plate, 3), true);
            }
            s.In(P(0, 0, start), P(0, 0, -1), Back).Port("start", port, port * .6);
            s.RoundBlock(r * .65, start, r * .2);
            s.RoundBlock(r * .8, r * .2, r * .55);
            s.RoundBlock(r * .4, r * .55, r * 1.2);
        }

        public static void Reactor(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .13), plate = r * .01;
            PartsSolid u = s.Upright();
            u.Platform(r, r * .5, r * .12, port, plate);
            u.Round(16, new[] { r * .34, 0, r * .34, r * .22, r * .34, r * .3, r * .34, r * .5 }, PartBand.Skin(White, plate), Panes(BlueLight, r * .1, 1, 1, Graphite), PartBand.Skin(White, plate));
            u.Moved(0, 0, r * .5).Cupola(16, r * .34, 3, PartBand.Skin(White, plate), PartBand.Flat(Graphite));
            for (int i = 0; i < 8; i++) u.Turned((i + .5) / 8.0).Bar(P(r * .36, 0, 0), P(r * .36, 0, r * .54), Along, r * .025, r * .03, Gold);
            foreach (int x in new[] { -1, 1 })
            {
                PartsSolid tower = u.Moved(x * r * .69, 0, 0);
                tower.Round(s.Sides(16), new[] { r * .3, 0, r * .225, r * .4, r * .2, r * .72, r * .215, r * .9, r * .24, r * 1.05, r * .21, r * 1.05, r * .17, r * .72 },
                            PartBand.Skin(Grey, plate, 2), PartBand.Skin(Grey, plate, 2), PartBand.Skin(Grey, plate), PartBand.Skin(White, plate), PartBand.Flat(RedLight), PartBand.Flat(Graphite));
                tower.Disc(s.Sides(16), r * .17, r * .72, PartBand.Flat(WhiteLight));
                tower.RoundBlock(r * .24, 0, r * 1.05);
                u.Tube(new[] { P(x * r * .3, -r * .12, r * .12), P(x * r * .5, -r * .12, r * .12) }, Out, r * .045, 6, Gold);
                u.Block(x * r * .3, -r * .42, r * .16, r * .06, 0, r * .16, Panes(YellowLight, r * .06, 1, 3, Graphite), PartBand.Flat(Grey), null);
            }
            u.PortAbove(port, r * .83 + port * .5, port * .6);
            u.RoundBlock(r * .34, 0, r * .8);
        }

        /// <summary>A ring of tall bottles round a column, joined by thick pipes.</summary>
        public static void Separator(PartsSolid s, double size, double joint)
        {
            const int Bottles = 8;
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .2), plate = r * .012, half = r * 1.15;
            PartsSolid u = s.Upright();
            u.Prism(12, r * .28, -half, half, PartBand.Skin(Graphite, plate, 8), PartBand.Flat(Grey), Grey);
            foreach (int z in new[] { -1, 1 })
            {
                u.Torus(24, r * .7, r * .06, r * .06, 6, _ => PartBand.Flat(Gold), z * r * .98);
                if (s.Level < 2) u.Torus(24, r * .7, r * .25, r * .03, 4, i => PartBand.Flat(i == 0 ? WhiteLight : Grey), z * r * .45);
            }
            for (int i = 0; i < Bottles; i++)
            {
                PartsSolid bottle = u.Turned((i + .5) / Bottles);
                PartsSolid at = bottle.Moved(r * .76, 0, 0);
                PartBand cap = PartBand.Flat(Grey), wall = PartBand.Skin(i % 2 == 0 ? White : Gold, plate, 4);
                int sides = s.Level == 2 ? 6 : 12;
                at.Round(sides, new[] { r * .08, -r * .95, r * .2, -r * .74, r * .2, r * .74, r * .08, r * .95 }, cap, wall, cap);
                at.Disc(sides, r * .08, r * .95, PartBand.Flat(Graphite));
                at.Disc(sides, r * .08, -r * .95, PartBand.Flat(Graphite), true);
                if (s.Level < 2) foreach (int z in new[] { -1, 1 }) bottle.Bar(P(r * .2, 0, z * r * .98), P(r * .7, 0, z * r * .98), Out, r * .04, r * .04, Graphite);
            }
            u.PortAbove(port, half + port * .5, port * .6);
            u.PortBelow(port, -half - port * .5, port * .6);
            u.RoundBlock(r * .94, -r * .95, r * .95);
            u.RoundBlock(r * .28, -half, half);
        }

        public static void Silos(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .16), plate = r * .01, k = r * .29;
            int sides = s.Level == 2 ? 8 : 16;
            PartsSolid u = s.Upright();
            u.Platform(r, r * .7, r * .1, port, plate);
            for (int i = 0; i < 6; i++)
            {
                PartsSolid silo = u.Moved((i % 3 - 1) * r * .64, (i / 3 - .5) * r * .66, 0);
                foreach (int leg in new[] { 0, 1, 2, 3 }) if (s.Level < 2) silo.Turned((leg + .5) / 4.0).Bar(P(k * .85, 0, 0), P(k * .85, 0, r * .4), Along, r * .02, r * .02, Grey);
                silo.Round(sides, new[] { k * .3, r * .06, k, r * .38, k, r * 1.15, k * .97, r * 1.2, k * .3, r * 1.42 }, PartBand.Flat(Graphite), PartBand.Skin(i % 3 == 1 ? Gold : White, plate, 4), PartBand.Flat(Graphite), PartBand.Skin(Grey, plate));
                silo.Disc(sides, k * .3, r * .06, PartBand.Flat(Black), true);
                silo.Disc(sides, k * .3, r * 1.42, PartBand.Flat(Graphite));
                silo.RoundBlock(k, 0, r * 1.2);
            }
            foreach (int y in new[] { -1, 1 }) u.Block(0, y * r * .33, r * .78, r * .05, r * 1.4, r * 1.5, PartBand.Plates(Graphite, plate, 1, 4), PartBand.Flat(Gold));
            u.Block(0, 0, r * .12, r * .4, r * 1.48, r * 1.62, Panes(YellowLight, r * .1, 1, 4, Graphite), PartBand.Plates(Grey, plate));
            u.Truss(P(0, 0, 0), P(0, 0, r * 1.48), Back, r * .06, r * .012, 8, Grey, Grey);
        }

        /// <summary>A thin ring that particles race round in, with magnets and two large detectors.</summary>
        public static void Accelerator(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .1), plate = r * .006, ring = r * .9;
            PartsSolid u = s.Upright();
            u.Torus(48, ring, r * .035, r * .035, 6, i => i == 0 || i == 3 ? PartBand.Flat(BlueLight) : PartBand.Skin(Grey, plate));
            for (int i = 0; i < 16; i++)
            {
                if (i % 8 == 0 || (s.Level == 2 && i % 2 == 1)) continue;
                PartsSolid magnet = u.Turned(i / 16.0);
                magnet.Block(ring, 0, r * .06, r * .085, -r * .06, r * .06, PartBand.Plates(i % 2 == 0 ? Gold : White, plate, 1, 2), PartBand.Flat(Graphite));
                if (i % 2 == 0 && s.Level < 2) magnet.Bar(P(r * .1, 0, 0), P(ring - r * .04, 0, 0), Out, r * .014, r * .014, Grey);
            }
            foreach (int x in new[] { -1, 1 })
            {
                PartsSolid detector = u.In(P(x * ring, -r * .17, 0), Back, Out);
                detector.Round(12, new[] { r * .1, 0, r * .19, r * .03, r * .19, r * .31, r * .1, r * .34 }, PartBand.Plates(Gold, plate), PartBand.Skin(Graphite, plate, 3), PartBand.Plates(Gold, plate));
                detector.Disc(12, r * .1, 0, PartBand.Flat(WhiteLight), true);
                detector.Disc(12, r * .1, r * .34, PartBand.Flat(WhiteLight));
                detector.RoundBlock(r * .19, 0, r * .34);
                u.Beam(P(x * r * .1, 0, 0), P(x * (ring - r * .15), 0, 0), Out, r * .045, r * .035, r * .045, r * .035, PartBand.Alternate(PartBand.Plates(Graphite, plate, 5), PartBand.Flat(WhiteLight)));
                u.BoxBlock(P(x > 0 ? r * .1 : -ring, -r * .04, -r * .03), P(x > 0 ? ring : -r * .1, r * .04, r * .03));
            }
            u.Round(12, new[] { r * .12, -r * .14, r * .18, -r * .08, r * .18, r * .08, r * .12, r * .14 }, PartBand.Flat(Grey), PartBand.Skin(White, plate), PartBand.Flat(Grey));
            foreach (int z in new[] { -1, 1 }) u.Disc(12, r * .12, z * r * .14, PartBand.Flat(Graphite), z < 0);
            u.PortAbove(port, r * .14 + port * .5, port * .6);
            u.PortBelow(port, -r * .14 - port * .5, port * .6);
            u.RingBlock(12, ring - r * .06, ring + r * .06, -r * .06, r * .06);
            u.RoundBlock(r * .18, -r * .14, r * .14);
        }

        /// <summary>Four round rooms that meet under a glass dome. Each ends in a port.</summary>
        public static void Laboratory(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .16), plate = r * .012, k = r * .2, end = r - port * .5;
            PartsSolid u = s.Upright();
            u.Round(16, new[] { r * .25, -r * .36, r * .4, -r * .22, r * .4, r * .16, r * .44, r * .2, r * .44, r * .27, r * .38, r * .3 }, PartBand.Skin(Graphite, plate), PartBand.Skin(White, plate, 2), PartBand.Flat(Gold), Windows(r * .1), PartBand.Flat(Grey));
            u.Disc(16, r * .38, r * .3, PartBand.Flat(Graphite));
            u.Disc(16, r * .25, -r * .36, PartBand.Flat(Graphite), true);
            u.Moved(0, 0, r * .3).Cupola(16, r * .34, 3, Panes(Glass, r * .1, 1, 1, White), PartBand.Flat(White));
            string[] names = { "right", "back", "left", "front" };
            for (int i = 0; i < 4; i++)
            {
                PartsSolid room = u.Turned(i / 4.0).In(Vec3.Zero, Along, Out);
                PartBand window = Windows(r * .12, 2, 1, White), wall = PartBand.Skin(White, plate, 2), edge = PartBand.Flat(Grey);
                int sides = s.Sides(12);
                var body = new PartBand { BySide = a => a % (sides / 2) == 0 ? window : wall };
                if (s.Level == 2) room.Round(sides, new[] { k, r * .3, k, r * .74, k * .7, end - r * .03 }, body, edge);
                else room.Round(sides, new[] { k, r * .3, k, r * .72, k * 1.12, r * .74, k * 1.12, r * .8, k * .7, end - r * .03 }, body, edge, PartBand.Flat(Gold), edge);
                room.Disc(sides, k * .7, end - r * .03, PartBand.Flat(Graphite));
                room.Moved(0, 0, r).Port(names[i], port, port * .5);
                room.RoundBlock(k, 0, r);
                if (s.Level == 2) continue;
                PartsSolid mast = u.Turned((i + .5) / 4.0);
                mast.Bar(P(r * .36, 0, 0), P(r * .6, 0, r * .04), Out, r * .03, r * .03, Grey);
                mast.Moved(r * .62, 0, r * .05).Round(8, new[] { r * .03, -r * .06, r * .13, r * .05, r * .12, r * .06, r * .02, r * .0 }, PartBand.Flat(Grey), PartBand.Flat(Gold), PartBand.Flat(White));
                mast.Moved(r * .62, 0, r * .05).Disc(8, r * .02, 0, PartBand.Flat(BlueLight));
                mast.Moved(r * .62, 0, r * .05).Disc(8, r * .03, -r * .06, PartBand.Flat(Graphite), true);
            }
            u.PortBelow(port, -r * .36 - port * .5, port * .6);
            u.RoundBlock(r * .42, -r * .36, r * .6);
        }

        /// <summary>Arms that close round a rock and hold it.</summary>
        public static void Grabber(PartsSolid s, double size, double joint)
        {
            const int Arms = 6;
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .3), plate = r * .014, start = -r * .95;
            s.Round(12, new[] { r * .4, start + port * .3, r * .5, start + r * .2, r * .5, -r * .3, r * .34, -r * .22 }, PartBand.Skin(Graphite, plate), PartBand.Skin(White, plate, 2), PartBand.Flat(Gold));
            s.Disc(12, r * .4, start + port * .3, PartBand.Flat(Graphite), true);
            s.Disc(12, r * .34, -r * .22, Panes(BlueLight, r * .4, 1, 1, Graphite));
            for (int i = 0; i < Arms; i++)
            {
                PartsSolid arm = s.Turned((i + .5) / Arms);
                Vec3[] joints = { P(r * .42, 0, -r * .5), P(r * .88, 0, -r * .2), P(r * .95, 0, r * .4), P(r * .62, 0, r * .95), P(r * .3, 0, r * 1.08) };
                double[] wide = { .12, .11, .09, .07, .02 };
                for (int k = 0; k < 4; k++)
                {
                    PartBand wall = PartBand.Alternate(PartBand.Skin(k == 3 ? Gold : Graphite, plate, k == 3 ? 1 : 3), PartBand.Flat(Grey));
                    if (s.Level == 2) arm.Bar(joints[k], joints[k + 1], Back, r * wide[k], r * wide[k], k == 3 ? Gold : Graphite, wide[k + 1] / wide[k]);
                    else arm.Beam(joints[k], joints[k + 1], Back, r * wide[k], r * wide[k], r * wide[k + 1], r * wide[k + 1], wall, true);
                    if (k > 0 && s.Level < 2) arm.In(joints[k] - Back * (r * .13), Back, Out).Prism(8, r * wide[k] * 1.25, 0, r * .26, PartBand.Flat(Grey), PartBand.Flat(Gold), Gold);
                    arm.In(joints[k], joints[k + 1] - joints[k], Back).BoxBlock(P(-r * .07, -r * .07, 0), P(r * .07, r * .07, (joints[k + 1] - joints[k]).Length));
                }
                if (s.Level < 2) arm.Bar(P(r * .4, 0, -r * .32), P(r * .86, 0, r * .12), Back, r * .03, r * .03, Gold);
            }
            s.In(P(0, 0, start), P(0, 0, -1), Back).Port("start", port, port * .6);
            s.RoundBlock(r * .5, start, -r * .22);
        }
    }
}
