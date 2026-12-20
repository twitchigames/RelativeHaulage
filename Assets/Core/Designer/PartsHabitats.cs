using System;
using static RelativisticTrader.Core.PartsKit;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>The shapes of homes that stand still.</summary>
    internal static class PartsHabitats
    {
        private static readonly Vec3 Out = P(0, 0, 1);

        private static PartBand Green(double plate, int along = 1, int across = 1) { return PartBand.Plates(Garden, plate, along, across); }

        /// <summary>The point under a platform, with a port at its tip. The platform is at Z = 0 and has as many sides.</summary>
        private static void Keel(PartsSolid u, int sides, double radius, double top, double depth, double port, double plate)
        {
            double tip = Math.Max(port * 1.1, radius * .2);
            u.Round(sides, new[] { tip, top - depth, radius, top }, PartBand.Skin(Graphite, plate, 2));
            u.Disc(sides, tip, top - depth, PartBand.Flat(Black), true);
            u.PortBelow(port, top - depth - port * .5, port * .7);
        }

        public static void Domes(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .16), plate = r * .01, deck = r * .06;
            PartsSolid u = s.Upright();
            Keel(u, 12, r * .8, -deck, r * .34, port, plate);
            u.Round(12, new[] { r * .8, -deck, r, -deck * .5, r, deck * .6, r * .96, deck }, PartBand.Flat(Grey), PartBand.Flat(WhiteLight), PartBand.Flat(Gold));
            u.Disc(12, r * .96, deck, PartBand.Plates(Graphite, plate));
            u.Moved(0, 0, deck).Cupola(24, r * .52, 4, Panes(Glass, r * .13, 1, 1, White), PartBand.Flat(White));
            u.Torus(24, r * .53, r * .04, r * .05, 6, i => PartBand.Flat(i == 0 || i == 1 ? WarmLight : White), deck);
            for (int i = 0; i < 6; i++)
                u.Turned(i / 6.0).Moved(r * .74, 0, deck).Cupola(12, r * .18, 3, Panes(i % 2 == 0 ? Garden : Glass, r * .08, 1, 1, White), PartBand.Flat(White));
            u.RoundBlock(r, -deck, deck);
            u.RoundBlock(r * .5, -r * .3, r * .4);
        }

        /// <summary>A tower of steps, with a garden on every step.</summary>
        public static void Terraces(PartsSolid s, double size, double joint)
        {
            const int Floors = 8;
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .16), plate = r * .01, floor = r * .24;
            PartsSolid u = s.Upright();
            Func<int, double> wide = i => r * (1.0 - .82 * i / Floors * (1.25 - .25 * i / Floors));
            var profile = new double[4 * Floors];
            var bands = new PartBand[2 * Floors - 1];
            for (int i = 0; i < Floors; i++)
            {
                profile[4 * i] = profile[4 * i + 2] = wide(i);
                profile[4 * i + 1] = i * floor;
                profile[4 * i + 3] = (i + 1) * floor;
                bands[2 * i] = Windows(r * .1, 2, Count(wide(i) * .75, r * .12), White);
                if (i < Floors - 1) bands[2 * i + 1] = Green(plate * 1.5);
            }
            u.Round(8, profile, bands);
            double top = Floors * floor;
            u.Disc(8, wide(Floors - 1), top, PartBand.Plates(Graphite, plate));
            u.PortAbove(port, top + port * .5, port * .6);
            Keel(u, 8, r, 0, r * .5, port, plate);
            for (int i = 0; i < Floors; i += 2) u.RoundBlock(wide(i), i * floor, (i + 2) * floor);
            u.RoundBlock(r * .6, -r * .4, 0);
        }

        public static void Blocks(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .14), plate = r * .01, pane = r * .11;
            PartsSolid u = s.Upright();
            PartBand roof = PartBand.Plates(Graphite, plate), garden = Green(plate);
            u.Block(0, 0, r, r * .72, -r * .1, 0, PartBand.Alternate(PartBand.Skin(Graphite, plate, 1, 5), PartBand.Skin(Graphite, plate, 1, 7)), PartBand.Plates(Black, plate, 4, 6), Black);
            u.House(0, 0, r * .17, r * .17, 0, r * 1.45, pane, roof);
            foreach (int x in new[] { -1, 1 })
            {
                u.House(x * r * .46, r * .24, r * .15, r * .2, 0, r * 1.0, pane, garden, White);
                u.House(x * r * .40, -r * .42, r * .18, r * .14, 0, r * .55, pane, garden);
                u.House(x * r * .82, -r * .02, r * .12, r * .24, 0, r * .72, pane, roof);
                u.House(x * r * .80, -r * .52, r * .1, r * .1, 0, r * .3, pane, garden, White);
            }
            u.House(0, r * .52, r * .16, r * .1, 0, r * .8, pane, garden, White);
            u.Block(0, -r * .5, r * .12, r * .1, -plate, r * .05, PartBand.Flat(WhiteLight), garden);
            u.PortAbove(port, r * 1.45 + port * .5, port * .6);
            u.PortBelow(port, -r * .1 - port * .7, port * .8);
            u.BoxBlock(P(-r, -r * .72, -r * .1), P(r, r * .72, r * .3));
            u.BoxBlock(P(-r * .6, -r * .5, 0), P(r * .6, r * .5, r * .8));
            u.BoxBlock(P(-r * .17, -r * .17, 0), P(r * .17, r * .17, r * 1.45));
        }

        /// <summary>A stem with rows of little homes round it, each with its own window.</summary>
        public static void Capsules(PartsSolid s, double size, double joint)
        {
            const int Rows = 5, Around = 6;
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .18), plate = r * .012, pitch = r * .5, half = Rows * pitch / 2.0 + r * .05, stem = r * .24, fat = r * .2;
            PartsSolid u = s.Upright();
            u.Prism(12, stem, -half, half, PartBand.Skin(Graphite, plate, Rows * 2), PartBand.Flat(Grey), Grey);
            for (int row = 0; row < Rows; row++)
                for (int i = 0; i < Around; i++)
                {
                    PartsSolid home = u.Turned((i + row % 2 * .5) / Around).In(P(stem * .8, 0, (row - (Rows - 1) / 2.0) * pitch), P(1, 0, 0), Out);
                    int sides = s.Level == 2 ? 4 : 8;
                    PartBand wall = PartBand.Plates((row + i) % 3 == 0 ? Gold : White, plate, 2), edge = PartBand.Flat(Grey);
                    if (s.Level == 2) home.Round(sides, new[] { fat * .6, 0, fat, r * .2, fat * .72, r * .8 }, edge, wall);
                    else home.Round(sides, new[] { fat * .45, 0, fat * .6, r * .1, fat, r * .2, fat, r * .68, fat * .72, r * .8 }, PartBand.Flat(Graphite), edge, wall, edge);
                    home.Disc(sides, fat * .72, r * .8, Windows(fat * .8));
                }
            u.PortAbove(port, half + port * .5, port * .6);
            u.PortBelow(port, -half - port * .5, port * .6);
            u.RoundBlock(r * .9, -half, half);
        }

        /// <summary>A tall sail of glass, with a round deck on its top.</summary>
        public static void Hotel(PartsSolid s, double size, double joint)
        {
            double h = size, w = h * .3, port = Math.Min(joint / 2.0, w * .2), plate = h * .004, pane = h * .05;
            PartsSolid u = s.Upright();
            Func<double, double, double, Vec3[]> ring = (x, y, z) => PartsOutline.CutBox(w * x, w * y, w * .16 * x, h * z);
            Func<int, PartBand> wall = floors => new PartBand { BySide = i => i % 4 == 2 ? Windows(pane, floors, 7, White) : i % 4 == 0 ? PartBand.Skin(White, plate, floors) : PartBand.Flat(Gold) };
            u.Loft(new[] { ring(.62, .3, 0), ring(.85, .36, .18), ring(1, .4, .42), ring(.92, .36, .66), ring(.66, .28, .86) }, new[] { wall(3), wall(5), wall(5), wall(4) });
            u.Cover(ring(.66, .28, .86), PartBand.Plates(Graphite, plate));
            u.Face(PartsSolid.Backwards(ring(.62, .3, 0)), Graphite);
            u.Round(24, new[] { w * .3, h * .855, w * .95, h * .89, w * .95, h * .915, w * .3, h * .915 }, PartBand.Plates(Graphite, plate), PartBand.Flat(WarmLight), PartBand.Plates(Garden, plate));
            u.Prism(12, w * .32, h * .9, h * .965, Windows(pane * .8, 1, 1, White), PartBand.Plates(White, plate));
            u.Round(8, new[] { w * .35, -h * .07, w * 1.1, -h * .03, w * 1.1, 0, w * .9, h * .012 }, PartBand.Skin(Graphite, plate), PartBand.Flat(WhiteLight), PartBand.Flat(Grey));
            u.Disc(8, w * .9, h * .012, PartBand.Plates(Garden, plate));
            u.Disc(8, w * .35, -h * .07, PartBand.Flat(Graphite), true);
            u.PortAbove(port, h * .965 + port * .5, port * .6);
            u.PortBelow(port, -h * .07 - port * .5, port * .6);
            u.BoxBlock(P(-w * .85, -w * .3, 0), P(w * .85, w * .3, h * .86));
            u.RoundBlock(w * .95, h * .87, h * .93);
            u.RoundBlock(w, -h * .05, 0);
        }

        public static void Stadium(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .16), plate = r * .008;
            PartsSolid u = s.Upright();
            PartBand seats = PartBand.Plates(Gold, plate), stairs = PartBand.Flat(Graphite);
            u.Round(36, new[] { r * .36, -r * .34, r * .5, -r * .32, r * .97, r * .16, r, r * .2, r, r * .3, r * .95, r * .3, r * .84, r * .17, r * .81, r * .17, r * .7, r * .07, r * .67, r * .07, r * .56, -r * .02, r * .54, -r * .06 },
                    PartBand.Flat(Grey), PartBand.Skin(White, plate, 3), PartBand.Flat(Gold), Windows(r * .15, 1, 1, Graphite), PartBand.Flat(Grey), seats, stairs, seats, stairs, seats, PartBand.Flat(WhiteLight));
            u.Disc(36, r * .36, -r * .34, PartBand.Flat(Graphite), true);
            u.Disc(36, r * .54, -r * .06, PartBand.Plates(Garden, plate));
            u.Round(36, new[] { r * .7, r * .47, r * 1.02, r * .40, r * 1.02, r * .42, r * .7, r * .49, r * .7, r * .47 }, PartBand.Flat(White), PartBand.Flat(Grey), PartBand.Plates(White, plate), PartBand.Flat(WhiteLight));   // the roof over the seats
            for (int i = 0; i < 12; i++) u.Turned((i + .5) / 12.0).Bar(P(r * .96, 0, r * .28), P(r * .96, 0, r * .425), P(1, 0, 0), r * .014, r * .014, Grey);
            for (int i = 0; i < 4; i++)
            {
                PartsSolid mast = u.Turned((i + .5) / 4.0);
                mast.Bar(P(r * 1.0, 0, r * .05), P(r * 1.06, 0, r * .92), P(1, 0, 0), r * .018, r * .018, Grey, .6);
                mast.In(P(r * 1.05, 0, r * .9), P(-.8, 0, -.6), Out).Block(0, 0, r * .12, r * .07, -r * .02, r * .02, PartBand.Flat(Graphite), Panes(WhiteLight, r * .08, 2, 3, Black));
            }
            u.PortBelow(port, -r * .34 - port * .5, port * .6);
            u.PortsBeside(port, r * 1.04, -r * .02, r * .24);
            u.RingBlock(12, r * .7, r, -r * .1, r * .45);
            u.RoundBlock(r * .6, -r * .34, -r * .04);
        }

        /// <summary>A long garden with trees and a pond, on a keel with a port at each end.</summary>
        public static void Park(PartsSolid s, double length, double width, double joint)
        {
            double w = width / 2.0, half = length / 2.0, port = Math.Min(joint / 2.0, w * .3), plate = w * .02, body = half - port * .7, deep = Math.Max(port * 1.5, w * .3);
            int along = Math.Min(40, Count(length, w * .7));
            // X across, Y up. The top of the deck is at Y = 0.
            Func<double, Vec3[]> section = z => new[] { P(w, -w * .12, z), P(w, 0, z), P(-w, 0, z), P(-w, -w * .12, z), P(-port * 1.3, -deep, z), P(port * 1.3, -deep, z) };
            PartBand edge = PartBand.Flat(WhiteLight), hull = PartBand.Skin(Graphite, plate, along / 2 + 1, 2);
            s.Loft(new[] { section(-body), section(body) }, new[] { new PartBand { BySide = i => i == 1 ? Green(plate, along, 5) : i == 0 || i == 2 ? edge : i == 4 ? PartBand.Skin(Black, plate, along / 2 + 1) : hull } });
            s.Face(section(body), Graphite);
            s.Face(PartsSolid.Backwards(section(-body)), Graphite);
            PartsSolid u = s.Upright();   // in here the length runs along Y
            foreach (int x in new[] { -1, 1 })
            {
                u.Block(x * w * .97, 0, w * .03, body * .995, -plate, w * .1, PartBand.Flat(White), PartBand.Flat(White));
                int trees = s.Level == 2 ? 0 : Math.Min(16, Count(length, w * .55));
                for (int i = 0; i < trees; i++)
                {
                    double tall = w * (.34 + .12 * (i % 3));
                    PartsSolid tree = u.Moved(x * w * (.7 + .08 * (i % 2)), body * .93 * (2.0 * (i + .5) / trees - 1.0), 0);
                    tree.Round(6, new[] { w * .025, 0, w * .025, tall * .4, w * .13, tall * .4, w * .015, tall }, PartBand.Flat(Gold), PartBand.Flat(Garden), PartBand.Flat(Garden));
                    tree.Disc(6, w * .015, tall, PartBand.Flat(Garden));
                }
            }
            u.Prism(12, Math.Min(w * .36, body * .4), -plate, w * .04, PartBand.Flat(White), Panes(Glass, w * .2, 1, 1, White));
            foreach (int y in new[] { -1, 1 }) u.Moved(0, y * body * .66, 0).Cupola(12, Math.Min(w * .3, body * .2), 3, Panes(Glass, w * .12, 1, 1, White), PartBand.Flat(White));
            s.In(P(0, -deep * .5, 0), Out, P(0, 1, 0)).PortsAtEnds("start", "end", half, Math.Min(port, deep * .42), port);
            s.BoxBlock(P(-w, -w * .2, -half), P(w, w * .3, half));
            s.BoxBlock(P(-port * 1.3, -deep, -half), P(port * 1.3, 0, half));
        }

        /// <summary>A honeycomb of long cells with a window at each end.</summary>
        public static void Hive(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, cell = r * .235, step = cell * Math.Sqrt(3.0) * 1.06, port = Math.Min(joint / 2.0, cell * .7), plate = r * .01, end = r * .95;
            for (int a = -2; a <= 2; a++)
                for (int b = -2; b <= 2; b++)
                {
                    int ring = Math.Max(Math.Max(Math.Abs(a), Math.Abs(b)), Math.Abs(a + b));
                    if (ring > 2) continue;
                    bool isCorner = ring == 2 && (a == 0 || b == 0 || a + b == 0);
                    double half = ring == 0 ? end - port * .5 : ring == 1 ? r * .78 : isCorner ? r * .42 : r * .6;
                    PartsSolid home = s.Moved(step * (a + b * .5), step * b * Math.Sqrt(3.0) / 2.0, 0);
                    PartBand wall = PartBand.Skin(ring == 1 ? White : Graphite, plate, 3), edge = PartBand.Flat(Gold);
                    if (s.Level == 2) home.Round(6, new[] { cell * .86, -half, cell * .86, half }, wall);
                    else home.Round(6, new[] { cell * .86, -half, cell, -half + cell * .14, cell, half - cell * .14, cell * .86, half }, edge, wall, edge);
                    foreach (int z in new[] { -1, 1 }) home.Disc(6, cell * .86, z * half, ring == 0 ? PartBand.Flat(Grey) : Windows(cell * .9), z < 0);
                    home.RoundBlock(cell * .95, -half, half);
                }
            s.PortsAtEnds("start", "end", end, port, port * .6);
        }

        /// <summary>Three slim cylinders between two triangles.</summary>
        public static void Trio(PartsSolid s, double size, double length, double joint)
        {
            double r = size / 2.0, half = length / 2.0, c = r * .43, off = r * .53, port = Math.Min(Math.Min(joint / 2.0, r * .25), length * .1), plate = r * .014, body = half - port * .6, yoke = Math.Min(r * .12, body * .15);
            int rows = Math.Min(24, Count(2 * body, c * .6));
            PartBand glass = Windows(c * .35, rows), land = PartBand.Skin(White, plate, rows);
            for (int i = 0; i < 3; i++)
            {
                double a = Math.PI * (.5 + i * 2.0 / 3.0);
                PartsSolid home = s.Moved(off * Math.Cos(a), off * Math.Sin(a), 0);
                home.Round(12, new[] { c * .7, -body, c, -body + c * .3, c, body - c * .3, c * .7, body }, PartBand.Flat(Grey), new PartBand { BySide = k => (k + 1) % 6 < 3 ? glass : land }, PartBand.Flat(Grey));
                foreach (int z in new[] { -1, 1 })
                {
                    home.Disc(12, c * .7, z * body, PartBand.Plates(Gold, plate), z < 0);
                    if (s.Level < 2) home.Torus(12, c, c * .06, c * .08, 6, k => PartBand.Flat(k == 0 ? Gold : Grey), z * (body - c * .5));
                }
                home.RoundBlock(c, -body, body);
            }
            foreach (int z in new[] { -1, 1 })
            {
                var plateOutline = new Vec3[6];
                for (int i = 0; i < 6; i++)
                {
                    double a = Math.PI * (.5 + i / 2 * 2.0 / 3.0) + (i % 2 == 0 ? -.22 : .22);
                    plateOutline[i] = P(r * .72 * Math.Cos(a), r * .72 * Math.Sin(a), 0);
                }
                s.Moved(0, 0, z * (body - c * .9) - yoke / 2.0).Slab(plateOutline, yoke, PartBand.Plates(Graphite, plate), Black);
            }
            s.Prism(8, port * 1.1, -half + port * .4, half - port * .4, PartBand.Plates(Graphite, plate, 6), PartBand.Flat(Grey), Grey);
            s.PortsAtEnds("start", "end", half, port, port * .6);
        }

        /// <summary>A cluster of glass balls.</summary>
        public static void Bubbles(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, big = r * .56, port = Math.Min(joint / 2.0, r * .14);
            PartsSolid u = s.Upright();
            Action<PartsSolid, double, string, int> bubble = (at, radius, glass, sides) =>
            {
                at.Dome(sides, radius, -68, 68, s.Level == 2 ? 4 : 6, Panes(glass, radius * .3, 1, 1, White));
                at.Disc(sides, radius * .3746, radius * .9272, PartBand.Flat(White));
                at.Disc(sides, radius * .3746, -radius * .9272, PartBand.Flat(White), true);
                at.BallBlock(radius);
            };
            bubble(u, big, Glass, 24);
            u.Torus(24, big, r * .035, r * .05, 6, i => PartBand.Flat(i == 0 ? WarmLight : White));
            for (int i = 0; i < 6; i++)
            {
                PartsSolid side = u.Turned((i + .5) / 6.0);
                double radius = i % 3 == 1 ? r * .27 : r * .2, at = r - radius, high = i % 2 == 0 ? r * .12 : -r * .12;
                side.In(P(big * .7, 0, high * .8), P(at - big * .7, 0, high * .2), Out).Round(8, new[] { radius * .5, 0, radius * .5, at - radius * .6 - big * .7 }, PartBand.Plates(Graphite, r * .01, 2));
                bubble(side.Moved(at, 0, high), radius, i % 3 == 1 ? Garden : Glass, 12);
            }
            foreach (int z in new[] { -1, 1 })
            {
                PartsSolid pole = u.In(Vec3.Zero, P(0, 0, z), P(0, z, 0));
                pole.Round(12, new[] { r * .24, big * .7, r * .24, r * .62, r * .16, r * .7 }, PartBand.Skin(White, r * .01), PartBand.Flat(Grey));
                pole.Disc(12, r * .16, r * .7, PartBand.Flat(Graphite));
            }
            u.PortAbove(port, r * .7 + port * .5, port * .6);
            u.PortBelow(port, -r * .7 - port * .5, port * .6);
            u.RoundBlock(r * .2, -r * .7, r * .7);
        }

        /// <summary>A whole city in one steep pyramid, with a shorter one hanging under it.</summary>
        public static void Arcology(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .12), plate = r * .012, top = r * 1.55, bottom = -r * .75;
            PartsSolid u = s.Upright();
            Func<double, Vec3[]> above = t => PartsSolid.Rectangle(0, 0, r * (1 - .88 * t), r * (1 - .88 * t), r * .08 + (top - r * .08) * t), below = t => PartsSolid.Rectangle(0, 0, r * (1 - .8 * t), r * (1 - .8 * t), -r * .08 + (bottom + r * .08) * t);
            PartBand wall = PartBand.Skin(Graphite, plate, 1, 4), dark = PartBand.Skin(Black, plate, 1, 3), lights = Windows(r * .12, 1, 9, Black), gold = PartBand.Flat(Gold);
            u.Loft(new[] { below(1), below(.62), below(.5), below(0), above(0), above(.1), above(.18), above(.4), above(.48), above(.7), above(.77), above(1) },
                   new[] { dark, lights, dark, gold, lights, gold, wall, lights, wall, lights, PartBand.Skin(Gold, plate, 2) });
            u.Cover(above(1), PartBand.Flat(Grey));
            u.Face(PartsSolid.Backwards(below(1)), Grey);
            u.PortAbove(port, top + port * .5, port * .6);
            u.PortBelow(port, bottom - port * .5, port * .6);
            foreach (int x in new[] { 0, 1, 2, 3 }) u.Turned(x / 4.0).Beam(P(r * .99, 0, 0), P(r * 1.2, 0, 0), Out, r * .16, r * .07, r * .13, r * .05, PartBand.Alternate(PartBand.Flat(WhiteLight), PartBand.Plates(Graphite, plate)), true);   // gates
            u.BoxBlock(P(-r, -r, -r * .1), P(r, r, r * .1));
            u.BoxBlock(P(-r * .75, -r * .75, -r * .25), P(r * .75, r * .75, r * .5));
            u.BoxBlock(P(-r * .42, -r * .42, -r * .55), P(r * .42, r * .42, r * 1.0));
            u.BoxBlock(P(-r * .15, -r * .15, bottom), P(r * .15, r * .15, top));
        }

        /// <summary>A wide, flat town under one low dome.</summary>
        public static void Saucer(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .13), plate = r * .008;
            PartsSolid u = s.Upright();
            PartBand hull = PartBand.Skin(White, plate, 2), slope = PartBand.Flat(Grey);
            u.Round(36, new[] { r * .18, -r * .36, r * .22, -r * .24, r * .5, -r * .18, r * .95, -r * .05, r, -r * .03, r, r * .04, r * .95, r * .06, r * .64, r * .13 },
                    PartBand.Skin(Graphite, plate), slope, hull, slope, Windows(r * .12, 1, 1, Graphite), slope, PartBand.Skin(White, plate, 2));
            u.Disc(36, r * .18, -r * .36, PartBand.Flat(Graphite), true);
            PartBand glass = Panes(Glass, r * .12, 1, 1, White);
            u.Round(36, new[] { r * .64, r * .13, r * .6, r * .2, r * .48, r * .27, r * .3, r * .325, r * .13, r * .35 }, Panes(Garden, r * .1, 1, 1, White), glass, glass, glass);
            u.Disc(36, r * .13, r * .35, PartBand.Flat(White));
            u.Torus(24, r * .5, r * .025, r * .02, 6, i => PartBand.Flat(i == 0 ? WhiteLight : Grey), -r * .185);
            u.PortAbove(port, r * .35 + port * .5, port * .6);
            u.PortBelow(port, -r * .36 - port * .5, port * .6);
            u.RoundBlock(r, -r * .06, r * .06);
            u.RoundBlock(r * .6, -r * .16, r * .2);
            u.RoundBlock(r * .25, -r * .36, r * .34);
        }

        /// <summary>A tower of long blocks that lie across each other in turn.</summary>
        public static void Crossed(PartsSolid s, double size, double joint)
        {
            const int Layers = 6;
            double h = size, w = h * .3, layer = h / Layers, port = Math.Min(joint / 2.0, w * .25), plate = h * .003, pane = h * .052;
            PartsSolid u = s.Upright();
            for (int i = 0; i < Layers; i++)
            {
                double low = i * layer - h / 2.0;
                PartsSolid home = u.Turned(i % 2 / 4.0);
                home.House(0, 0, w * .92, w * .34, low, low + layer * .86, pane, PartBand.Plates(Garden, plate, 5), i % 2 == 0 ? White : Graphite, Graphite);
                foreach (int x in new[] { -1, 1 }) home.Block(x * w * .95, 0, w * .03, w * .38, low - layer * .03, low + layer * .94, PartBand.Skin(White, plate), PartBand.Flat(Gold));
                home.BoxBlock(P(-w, -w * .38, low), P(w, w * .38, low + layer));
            }
            double end = h / 2.0;
            u.Prism(8, w * .28, -end - h * .03, end, PartBand.Flat(WhiteLight), PartBand.Plates(Graphite, plate), Grey);
            u.PortAbove(port, end + port * .5, port * .6);
            u.PortBelow(port, -end - h * .03 - port * .5, port * .6);
        }

        /// <summary>Three wings that step down from a round tower.</summary>
        public static void Star(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .13), plate = r * .01, pane = r * .11, high = r * 1.3;
            PartsSolid u = s.Upright();
            u.Prism(16, r * .22, -r * .25, high, Windows(pane, 12, 1, White), PartBand.Plates(Graphite, plate));
            for (int i = 0; i < 3; i++)
            {
                PartsSolid wing = u.Turned(.75 + i / 3.0);
                double from = r * .12;
                foreach ((double to, double tall, string frame) in new[] { (.46, .95, Graphite), (.72, .65, White), (.98, .35, Graphite) })
                {
                    wing.House((from + r * to) / 2.0, 0, (r * to - from) / 2.0 - r * .004, r * .13, -r * .12, r * tall, pane, Green(plate, 1, 2), frame);
                    wing.BoxBlock(P(from, -r * .13, -r * .12), P(r * to, r * .13, r * tall));
                    from = r * to;
                }
                wing.Block(r * .56, 0, r * .48, r * .17, -r * .18, -r * .12, PartBand.Skin(Graphite, plate, 1, 4), PartBand.Flat(Gold), Black);
            }
            u.PortAbove(port, high + port * .5, port * .6);
            u.PortBelow(port, -r * .25 - port * .5, port * .6);
            u.RoundBlock(r * .22, -r * .25, high);
        }

        /// <summary>Half a tube with land on its inside, and a long lamp for a sun.</summary>
        public static void Valley(PartsSolid s, double size, double length, double joint)
        {
            const int Sides = 10;
            double r = size / 2.0, half = length / 2.0, inner = r * .9, port = Math.Min(Math.Min(joint / 2.0, r * .2), length * .1), plate = r * .01, body = half - port * .4;
            int along = Math.Min(24, Count(length, r * .35));
            Func<int, double, double, Vec3> at = (i, radius, z) => P(radius * Math.Cos(Math.PI * (1.0 + (double)i / Sides)), radius * Math.Sin(Math.PI * (1.0 + (double)i / Sides)), z);
            PartBand outside = PartBand.Skin(White, plate, along);
            for (int i = 0; i < Sides; i++)
            {
                PartBand land = i == 0 || i == Sides - 1 ? Windows(r * .2, along) : i == 4 || i == 5 ? PartBand.Plates(Glass, plate, along / 2 + 1) : PartBand.Plates(Garden, plate * 1.5, along);
                s.Cover(new[] { at(i, r, -body), at(i + 1, r, -body), at(i + 1, r, body), at(i, r, body) }, outside);
                s.Cover(new[] { at(i + 1, inner, -body), at(i, inner, -body), at(i, inner, body), at(i + 1, inner, body) }, land);
                s.Face(new[] { at(i, r, body), at(i + 1, r, body), at(i + 1, inner, body), at(i, inner, body) }, Gold);
                s.Face(new[] { at(i + 1, r, -body), at(i, r, -body), at(i, inner, -body), at(i + 1, inner, -body) }, Gold);
            }
            s.Cover(new[] { at(Sides, inner, -body), at(Sides, inner, body), at(Sides, r, body), at(Sides, r, -body) }, PartBand.Flat(Gold));
            s.Cover(new[] { at(0, r, -body), at(0, r, body), at(0, inner, body), at(0, inner, -body) }, PartBand.Flat(Gold));
            s.Moved(0, r * .12, 0).Prism(8, r * .05, -body * .96, body * .96, PartBand.Flat(WhiteLight), PartBand.Flat(Grey), Grey);
            foreach (int z in new[] { -1, 0, 1 })
            {
                var path = new Vec3[7];
                for (int i = 0; i < path.Length; i++) path[i] = P(r * .95 * Math.Cos(Math.PI * i / 6.0), r * .28 * Math.Sin(Math.PI * i / 6.0) - r * .03, z * body * .85);
                s.Tube(path, Out, r * .03, 6, Grey);
            }
            double keel = Math.Max(port * .8, r * .1), low = -r * .98;
            s.Beam(P(0, low, -body * .999), P(0, low, body * .999), P(0, 1, 0), r * .2, keel, r * .2, keel, PartBand.Alternate(PartBand.Plates(Graphite, plate, along / 2 + 1), PartBand.Flat(WhiteLight)), true);
            s.Moved(0, low, 0).PortsAtEnds("start", "end", half, port, port * .6);
            s.BoxBlock(P(-r, -r * .7, -body), P(-r * .7, 0, body));
            s.BoxBlock(P(r * .7, -r * .7, -body), P(r, 0, body));
            s.BoxBlock(P(-r * .7, -r, -body), P(r * .7, -r * .65, body));
        }

        /// <summary>Two towers with a bridge at the top, like a gate that ships can fly through.</summary>
        public static void Gate(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .13), plate = r * .01, pane = r * .105, top = r * 1.5;
            PartsSolid u = s.Upright();
            PartBand roof = PartBand.Plates(Graphite, plate), skin = PartBand.Skin(White, plate, 3, 1);
            foreach (int x in new[] { -1, 1 })
            {
                u.House(x * r * .76, 0, r * .2, r * .24, r * .01, top, pane, Green(plate));
                foreach (int y in new[] { -1, 1 }) u.Block(x * r * .76, y * r * .27, r * .06, r * .04, 0, top * 1.05, skin, PartBand.Flat(Gold));
                u.BoxBlock(P(x * r * .76 - r * .24, -r * .3, 0), P(x * r * .76 + r * .24, r * .3, top));
            }
            u.House(0, 0, r * .57, r * .16, top * .74, top * .92, pane, Green(plate, 1, 3), White, Graphite);
            u.Block(0, 0, r, r * .34, -r * .16, r * .01, PartBand.Alternate(PartBand.Skin(Graphite, plate), PartBand.Skin(Graphite, plate, 1, 5)), PartBand.Plates(Black, plate, 2, 5), Black);
            u.Block(0, 0, r * .4, r * .36, -r * .1, r * .05, PartBand.Flat(WhiteLight), Green(plate, 1, 2));
            u.PortAbove(port, top * .92 + port * .5, port * .6);
            u.PortBelow(port, -r * .16 - port * .5, port * .6);
            u.BoxBlock(P(-r, -r * .34, -r * .16), P(r, r * .34, 0));
            u.BoxBlock(P(-r * .6, -r * .16, top * .74), P(r * .6, r * .16, top * .92));
        }

        /// <summary>A slim greenhouse of many floors, held by eight ribs.</summary>
        public static void Farm(PartsSolid s, double size, double joint)
        {
            const int Floors = 9;
            double h = size, r = h * .17, port = Math.Min(joint / 2.0, r * .5), plate = h * .004, half = h * .4, floor = 2.0 * half / Floors;
            PartsSolid u = s.Upright();
            u.Round(16, new[] { r, -half, r, half }, Panes(Garden, floor * .8, Floors, 1, White));
            for (int i = 0; i <= Floors; i += s.Level == 2 ? 3 : 1) u.Torus(16, r * 1.02, r * .07, floor * .1, 4, k => PartBand.Flat(k == 0 ? White : Grey), -half + i * floor);
            for (int i = 0; i < 8; i++)
            {
                PartsSolid rib = u.Turned((i + .5) / 8.0);
                if (s.Level == 2) rib.Bar(P(r * 1.2, 0, -half * 1.02), P(r * 1.2, 0, half * 1.02), P(1, 0, 0), r * .05, r * .1, Graphite);
                else rib.Beam(P(r * 1.2, 0, -half * 1.02), P(r * 1.2, 0, half * 1.02), P(1, 0, 0), r * .05, r * .1, r * .05, r * .1, PartBand.Alternate(PartBand.Skin(Graphite, plate, 5), PartBand.Flat(Gold)), true);
            }
            foreach (int z in new[] { -1, 1 })
            {
                PartsSolid end = u.In(Vec3.Zero, P(0, 0, z), P(0, z, 0));
                end.Round(16, new[] { r * .9, half * .99, r * 1.4, half, r * 1.4, half + h * .02, r * 1.1, half + h * .05, r * .55, half + h * .08 }, PartBand.Flat(Graphite), PartBand.Flat(Gold), PartBand.Skin(White, plate), PartBand.Skin(White, plate));
                end.Disc(16, r * .55, half + h * .08, PartBand.Flat(Grey));
            }
            u.PortAbove(port, half + h * .08 + port * .5, port * .6);
            u.PortBelow(port, -half - h * .08 - port * .5, port * .6);
            u.RoundBlock(r * 1.3, -half - h * .04, half + h * .04);
        }
    }
}
