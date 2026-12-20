using System;
using static RelativisticTrader.Core.PartsKit;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>The shapes of yards and stores: where ships are built, goods wait, and power comes in.</summary>
    internal static class PartsYards
    {
        private static readonly Vec3 Out = P(0, 0, 1), Along = P(1, 0, 0), Back = P(0, 1, 0);
        private static readonly int[] Both = { -1, 1 };

        /// <summary>Balls on both sides of an open spine.</summary>
        public static void TankFarm(PartsSolid s, double size, int rows, double joint)
        {
            double r = size / 2.0, ball = r * .46, pitch = ball * 2.15, half = rows * pitch / 2.0 + r * .1, port = Math.Min(joint / 2.0, r * .12), plate = ball * .03;
            double end = half + port * .6, thin = r * .07;
            s.Truss(P(0, 0, -half), P(0, 0, half), Back, thin, r * .018, rows * 2, Graphite, Grey);
            for (int row = 0; row < rows; row++)
            {
                double z = (row - (rows - 1) / 2.0) * pitch;
                foreach (int x in Both)
                {
                    s.In(P(x * (r - ball), 0, z), Back, Out).Globe(ball, PartBand.Skin(White, plate), Grey, (row + rows) % 2 == 0 ? Gold : Graphite);
                    if (s.Level < 2) foreach (int y in Both) s.Bar(P(x * thin, y * thin, z), P(x * r * .5, y * ball * .8, z), Out, r * .02, r * .02, Grey);
                }
                s.Bar(P(-r * .2, 0, z), P(r * .2, 0, z), Back, r * .06, r * .06, Gold);
            }
            foreach (int z in Both) s.In(P(0, 0, z * (half - r * .06)), P(0, 0, z), Back).Prism(8, Math.Max(thin * 1.4, port * 1.1), 0, r * .1, PartBand.Plates(Graphite, plate), PartBand.Flat(Grey));
            s.PortsAtEnds("start", "end", end, port, port * .6);
        }

        public static void ContainerPort(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .15), plate = r * .008, high = r * .15;
            PartsSolid u = s.Upright();
            u.Platform(r, r * .6, r * .12, port, plate);
            string[] colours = { Gold, White, Graphite, Grey };
            for (int x = -3; x <= 3; x++)
                for (int y = -1; y <= 1; y++)
                {
                    int stack = 1 + (Math.Abs(x) * 2 + (y + 1) * 5) % 3;
                    for (int i = 0; i < (s.Level < 2 ? stack : 1); i++)
                        u.Block(x * r * .24, y * r * .34, r * .1, r * .15, i * high, (s.Level < 2 ? i + 1 : stack) * high, PartBand.Alternate(PartBand.Plates(colours[(Math.Abs(x) + y + i + 1) % 4], plate, 1, 4), PartBand.Plates(colours[(Math.Abs(x) + y + i + 1) % 4], plate)), PartBand.Flat(Grey), null);
                }
            u.BoxBlock(P(-r * .84, -r * .5, 0), P(r * .84, r * .5, high * 2));
            // Two cranes that run along the stacks
            foreach (int x in Both)
            {
                double at = x * r * .48, top = r * .78;
                foreach (int y in Both)
                {
                    foreach (int side in Both) u.Bar(P(at + side * r * .12, y * r * .56, 0), P(at + side * r * .05, y * r * .56, top), Back, r * .022, r * .03, Gold);
                    u.Bar(P(at - r * .14, y * r * .56, r * .03), P(at + r * .14, y * r * .56, r * .03), Out, r * .04, r * .03, Graphite);
                }
                u.Truss(P(at, -r * .8, top), P(at, r * .64, top), Out, r * .055, r * .014, 8, Gold, Gold);
                u.Block(at, -r * .16, r * .08, r * .09, top - r * .16, top - r * .06, Windows(r * .06, 1, 2, Graphite), PartBand.Flat(Graphite));
                u.Bar(P(at, -r * .16, top - r * .34), P(at, -r * .16, top - r * .15), Back, r * .01, r * .01, Grey);
                u.Block(at, -r * .16, r * .1, r * .04, top - r * .37, top - r * .33, PartBand.Flat(YellowLight), PartBand.Flat(Graphite));
            }
            u.PortsBeside(port * .7, r + port * .35, -r * .06 - port * .2, port * .4);
        }

        /// <summary>Open frames in a row, large enough to build a ship in.</summary>
        public static void Shipyard(PartsSolid s, double size, double length, double joint)
        {
            double r = size / 2.0, w = r * .84, h = r * .6, half = length / 2.0, port = Math.Min(Math.Min(joint / 2.0, r * .14), length * .12), plate = r * .008, deep = Math.Min(r * .06, half * .12);
            int frames = Math.Max(3, Math.Min(9, Count(length, r * .55))) / 2 * 2 + 1;   // an odd number, so that the ports have one in the middle
            for (int i = 0; i < frames; i += s.Level == 2 ? 2 : 1)
            {
                double z = (half - deep) * (2.0 * i / (frames - 1) - 1.0);
                bool isMain = i % 2 == 0;
                double thick = isMain ? r * .08 : r * .045;
                PartBand glow = PartBand.Lamps(isMain ? WhiteLight : YellowLight, Graphite, r * .02, plate), skin = PartBand.Skin(isMain ? Graphite : Gold, plate, 5), side = PartBand.Plates(Black, plate, 1, 2);
                var corners = new[] { P(w, -h * .55, 0), P(w, h * .55, 0), P(w * .62, h, 0), P(-w * .62, h, 0), P(-w, h * .55, 0), P(-w, -h * .55, 0), P(-w * .62, -h, 0), P(w * .62, -h, 0) };
                // One closed ring of eight mitred pieces, with lights on its inside
                var outer = Array.ConvertAll(corners, c => P(c.X * (1 + thick / w), c.Y * (1 + thick / h), 0));
                PartsSolid frame = s.Moved(0, 0, z);
                for (int k = 0; k < 8; k++)
                {
                    int n = (k + 1) % 8;
                    Vec3 lift = P(0, 0, deep);
                    frame.Cover(new[] { outer[k] - lift, outer[n] - lift, outer[n] + lift, outer[k] + lift }, PartBand.Skin(isMain ? Graphite : Gold, plate, 1, 2));
                    frame.Cover(new[] { corners[n] - lift, corners[k] - lift, corners[k] + lift, corners[n] + lift }, glow);
                    frame.Cover(new[] { outer[k] + lift, outer[n] + lift, corners[n] + lift, corners[k] + lift }, side);
                    frame.Cover(new[] { outer[n] - lift, outer[k] - lift, corners[k] - lift, corners[n] - lift }, side);
                }
                foreach (int x in Both) s.BoxBlock(P(x > 0 ? w : -w - thick, -h * .55, z - deep), P(x > 0 ? w + thick : -w, h * .55, z + deep));
                foreach (int y in Both) s.BoxBlock(P(-w * .62, y > 0 ? h : -h - thick, z - deep), P(w * .62, y > 0 ? h + thick : -h, z + deep));
            }
            foreach (int x in Both)
                foreach (int y in Both)
                {
                    double thin = r * .035, beam = half - deep * .5;
                    foreach (Vec3 at in new[] { P(x * w * 1.04, y * h * .5, 0), P(x * w * .6, y * h * 1.05, 0) })
                        if (s.Level == 2) s.Bar(at - Out * beam, at + Out * beam, Back, thin, thin, Grey);
                        else s.Beam(at - Out * beam, at + Out * beam, Back, thin, thin, thin, thin, PartBand.Plates(Grey, plate, frames - 1), true);
                }
            // Arms that reach in from the sides
            foreach (int x in Both)
                foreach (int z in Both)
                {
                    double at = z * half * .5;
                    s.Block(x * w * .95, 0, r * .05, h * .4, at - r * .05, at + r * .05, PartBand.Flat(Gold), PartBand.Flat(Gold), Gold);
                    s.Bar(P(x * w * .92, 0, at), P(x * w * .6, h * .3, at), Out, r * .03, r * .03, Grey);
                    s.Bar(P(x * w * .6, h * .3, at), P(x * w * .42, h * .02, at), Out, r * .025, r * .025, Grey, .4);
                }
            PartsSolid u = s.Upright();
            double wide = w + r * .08, tall = h + r * .08;
            u.PortsBeside(port, wide + port * .5, 0, port * .6);
            u.PortAbove(port, tall + port * .5, port * .6);
            u.PortBelow(port, -tall - port * .5, port * .6);
        }

        /// <summary>A long basin that is open at the top and in front.</summary>
        public static void DryDock(PartsSolid s, double size, double length, double joint)
        {
            double r = size / 2.0, half = length / 2.0, wall = r * .13, high = r * .8, port = Math.Min(Math.Min(joint / 2.0, r * .25), length * .2), plate = r * .01, floor = -r * .16;
            int along = Math.Min(16, Count(length, r * .45));
            PartsSolid u = s.Upright();   // the front is at -Y
            PartBand armour = PartBand.Skin(Graphite, plate, 2, along), end = PartBand.Skin(Graphite, plate, 3, 1), lamps = Panes(WhiteLight, r * .12, 2, along, Grey);
            u.Block(0, 0, r, half, floor, 0, PartBand.Alternate(PartBand.Skin(Graphite, plate, 1, along), PartBand.Skin(Graphite, plate, 1, 4)), PartBand.Plates(Black, plate, along, 5), Black);
            foreach (int x in Both)
            {
                int inside = x > 0 ? 2 : 0;
                u.Block(x * (r - wall / 2.0), 0, wall / 2.0, half, 0, high, new PartBand { BySide = i => i == inside ? lamps : i % 2 == 0 ? armour : end }, PartBand.Plates(Gold, plate, along), null);
                u.BoxBlock(P(x > 0 ? r - wall : -r, -half, 0), P(x > 0 ? r : wall - r, half, high));
            }
            double back = Math.Min(wall, half * .3), inner = r - wall;
            u.Block(0, half - back / 2.0, inner, back / 2.0, 0, high * .8, new PartBand { BySide = i => i == 3 ? Windows(r * .12, 3, 6, Graphite) : PartBand.Skin(Graphite, plate, 3, 4) }, PartBand.Plates(Grey, plate, 1, 4), null);
            foreach (double y in new[] { -.55, .1 })
            {
                double deep = Math.Min(r * .09, half * .12);
                u.Block(0, y * half, r * .98, deep, high + r * .05, high + r * .17, PartBand.Alternate(PartBand.Flat(YellowLight), PartBand.Plates(Gold, plate, 1, 7)), PartBand.Plates(Graphite, plate, 1, 7));
                foreach (int x in Both)
                {
                    u.Block(x * (r - wall / 2.0), y * half, wall * .4, deep * 1.2, high - plate, high + r * .06, PartBand.Flat(Grey), PartBand.Flat(Grey));
                    u.Block(x * r * .4, y * half, deep * .7, deep * .7, high - r * .12, high + r * .06, PartBand.Flat(White), PartBand.Flat(White));
                    u.Bar(P(x * r * .4, y * half, high - r * .1), P(x * r * .4, y * half, high - r * .34), Back, r * .02, r * .02, Grey, .5);
                }
                u.BoxBlock(P(-r, y * half - deep, high), P(r, y * half + deep, high + r * .17));
            }
            for (int i = 0; i < 2; i++) u.Block(0, (i == 0 ? -.3 : .35) * half, r * .3, Math.Min(r * .05, half * .1), -plate, r * .1, PartBand.Flat(Gold), PartBand.Flat(Grey), null);   // the blocks that a keel rests on
            u.PortBelow(port, floor - port * .5, port * .6);
            u.In(P(0, half + port * .5, high * .35), Back, Out).Port("back", port, port * .6);
            u.PortsBeside(port, r + port * .5, high * .35, port * .6);
            u.BoxBlock(P(-r, -half, floor), P(r, half, 0));
            u.BoxBlock(P(-inner, half - back, 0), P(inner, half, high * .8));
        }

        /// <summary>A long hall with a roof like the teeth of a saw.</summary>
        public static void Hall(PartsSolid s, double size, double joint)
        {
            const int Teeth = 5;
            double r = size / 2.0, w = r * .62, high = r * .42, port = Math.Min(joint / 2.0, r * .15), plate = r * .008, tooth = 2.0 * r / Teeth;
            PartsSolid u = s.Upright();
            PartBand side = PartBand.Skin(White, plate, 2, 10), front = PartBand.Skin(White, plate, 2, 5);
            u.Platform(w * 1.25, r * 1.06, r * .08, port, plate);
            u.Block(0, 0, w, r, 0, high, PartBand.Alternate(side, front), PartBand.Flat(Graphite), null);
            for (int i = 0; i < Teeth; i++)
            {
                PartsSolid roof = u.In(P(-w, -r + i * tooth, high), Along, Out);   // in here X goes back along the hall and Y up
                double wide = 2.0 * w, peak = r * .22;
                Func<double, Vec3[]> ring = z => new[] { P(0, 0, z), P(tooth, 0, z), P(0, peak, z) };
                roof.Cover(new[] { P(tooth, 0, wide), P(tooth, 0, 0), P(0, peak, 0), P(0, peak, wide) }, PartBand.Skin(Graphite, plate, 1, 5));
                roof.Cover(new[] { P(0, 0, 0), P(0, 0, wide), P(0, peak, wide), P(0, peak, 0) }, Panes(Glass, r * .12, 1, 7, Grey));
                roof.Face(ring(wide), White);
                roof.Face(PartsSolid.Backwards(ring(0)), White);
                foreach (int x in Both) u.Block(x * (w + r * .015), -r + (i + .5) * tooth, r * .015, r * .035, 0, high * 1.02, PartBand.Flat(Gold), PartBand.Flat(Gold), null);
            }
            // The great door, and a smaller one on each side
            u.Block(0, -r * 1.01, w * .52, r * .02, 0, high * .88, PartBand.Alternate(PartBand.Flat(Gold), Panes(YellowLight, r * .12, 4, 4, Black)), PartBand.Flat(Gold), null);
            foreach (int x in Both) u.Block(x * (w + r * .06), r * .3, r * .06, r * .22, 0, high * .5, Windows(r * .09, 2, 4, Graphite), PartBand.Plates(Grey, plate), null);
            u.In(P(0, r + port * .5, high * .5), Back, Out).Port("back", port, port * .6);
            u.BoxBlock(P(-w, -r, 0), P(w, r, high + r * .08));
        }

        public static void Warehouse(PartsSolid s, double size, double joint)
        {
            const int Floors = 4;
            double r = size / 2.0, deep = r * .55, port = Math.Min(joint / 2.0, r * .14), plate = r * .01, floor = r * .36, half = Floors * floor / 2.0;
            PartsSolid u = s.Upright();
            for (int i = 0; i < Floors; i++)
            {
                double low = -half + i * floor;
                PartBand doors = Panes(i % 2 == 0 ? Gold : Grey, r * .2, 1, 5, Black);
                u.Block(0, 0, r * .92, deep, low, low + floor, PartBand.Alternate(PartBand.Skin(Graphite, plate, 2, 3), doors), PartBand.Flat(Graphite), null);
                u.Block(0, 0, r, deep * 1.22, low - r * .03, low + r * .03, PartBand.Alternate(PartBand.Flat(Grey), PartBand.Flat(WhiteLight)), PartBand.Flat(Graphite));
            }
            u.Block(0, 0, r, deep * 1.22, half - r * .03, half + r * .04, PartBand.Flat(Grey), PartBand.Plates(Graphite, plate, 3, 6));
            foreach (int x in Both)
            {
                foreach (int y in Both) u.Bar(P(x * r * .97, y * deep * 1.19, -half), P(x * r * .97, y * deep * 1.19, half), Back, r * .04, r * .04, White);
                u.Block(x * r * .55, 0, r * .2, r * .2, half, half + r * .14, PartBand.Skin(White, plate, 1, 2), PartBand.Plates(Black, plate, 4), null);
            }
            u.PortAbove(port, half + r * .04 + port * .5, port * .6);
            u.PortBelow(port, -half - r * .03 - port * .5, port * .6);
            u.PortsBeside(port, r * .92 + port * .7, -floor * .5, port * .8);
            u.BoxBlock(P(-r, -deep * 1.1, -half), P(r, deep * 1.1, half));
        }

        /// <summary>A tall open mast with a long arm for cranes at its top and a short one half way.</summary>
        public static void CraneMast(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .13), thin = r * .075, low = -r * .95, top = r * .62;
            PartsSolid u = s.Upright();
            u.Round(8, new[] { r * .15, low, r * .26, low + r * .06, r * .26, low + r * .12, r * .13, low + r * .24 }, PartBand.Flat(Graphite), PartBand.Flat(Gold), PartBand.Plates(Graphite, r * .008));
            u.Disc(8, r * .15, low, PartBand.Flat(Graphite), true);
            u.Disc(8, r * .13, low + r * .24, PartBand.Flat(Graphite));
            u.Truss(P(0, 0, low + r * .2), P(0, 0, top), Back, thin, r * .016, 10, Gold, Grey);
            u.Block(0, 0, r * .13, r * .13, top, top + r * .16, Windows(r * .06, 2, 4, Graphite), PartBand.Flat(Graphite));
            u.Bar(P(0, 0, top + r * .15), P(0, 0, top + r * .46), Back, r * .03, r * .03, Grey, .5);
            u.Prism(6, r * .03, top + r * .45, top + r * .5, PartBand.Flat(RedLight), PartBand.Flat(RedLight));
            foreach (int x in Both)
            {
                u.Truss(P(x * r * .12, 0, top + r * .08), P(x * r, 0, top + r * .08), Out, r * .05, r * .012, 7, Gold, Gold);
                foreach (double at in new[] { .5, .95 }) if (s.Level < 2) u.Bar(P(0, 0, top + r * .42), P(x * r * at, 0, top + r * .13), Back, r * .006, r * .006, Grey);
                double hook = x * r * .72;
                u.Block(hook, 0, r * .07, r * .07, top - r * .03, top + r * .03, PartBand.Flat(White), PartBand.Flat(Graphite));
                foreach (int side in Both) if (s.Level < 2) u.Bar(P(hook + side * r * .05, 0, top - r * .5), P(hook + side * r * .05, 0, top), Back, r * .005, r * .005, Grey);
                u.Block(hook, 0, r * .12, r * .07, top - r * .64, top - r * .5, PartBand.Plates(White, r * .008, 1, 4), PartBand.Flat(Gold));
            }
            foreach (int y in Both)
            {
                u.Truss(P(0, y * thin, -r * .25), P(0, y * r * .53, -r * .25), Out, r * .04, r * .01, 4, Gold, Gold);
                u.Block(0, y * r * .5, r * .06, r * .05, -r * .42, -r * .25, PartBand.Flat(Graphite), PartBand.Flat(Graphite));
            }
            u.PortBelow(port, low - port * .5, port * .6);
            u.BoxBlock(P(-r * .25, -r * .2, low), P(r * .25, r * .2, low + r * .2));
        }

        public static void SolarFarm(PartsSolid s, double size, double joint)
        {
            const int Panels = 5;
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .09), plate = r * .004, wide = r * .165, deep = r * .38;
            PartsSolid u = s.Upright();
            u.Round(8, new[] { r * .08, -r * .16, r * .12, -r * .1, r * .12, r * .1, r * .08, r * .16 }, PartBand.Flat(Gold), PartBand.Plates(White, plate), PartBand.Flat(Gold));
            foreach (int z in Both) u.Disc(8, r * .08, z * r * .16, PartBand.Flat(Graphite), z < 0);
            foreach (int x in Both)
            {
                u.Truss(P(x * r * .1, 0, 0), P(x * r, 0, 0), Out, r * .03, r * .008, 10, Grey, Grey);
                for (int i = 0; i < Panels; i++)
                {
                    double at = x * r * (.22 + i * .178);
                    if (s.Level < 2) u.Bar(P(at, -r * .06, 0), P(at, r * .06, 0), Out, r * .01, r * .012, Grey);
                    foreach (int y in Both)
                    {
                        u.Moved(at, y * (r * .05 + deep / 2.0), -r * .006).Slab(PartsSolid.Rectangle(0, 0, wide / 2.0, deep / 2.0, 0), r * .012, PartBand.Plates(Solar, plate, 5, 2), Gold);
                    }
                }
                u.BoxBlock(P(x > 0 ? r * .13 : -r, -r * .43, -r * .01), P(x > 0 ? r : -r * .13, r * .43, r * .01));
            }
            u.PortAbove(port, r * .16 + port * .5, port * .6);
            u.PortBelow(port, -r * .16 - port * .5, port * .6);
            u.RoundBlock(r * .12, -r * .16, r * .16);
        }

        /// <summary>Hot panels that stand out round a column like the vanes of a fan.</summary>
        public static void Radiators(PartsSolid s, double size, double joint)
        {
            const int Vanes = 12;
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .15), plate = r * .006, half = r * .62, core = r * .2;
            PartsSolid u = s.Upright();
            u.Prism(12, core, -half * 1.08, half * 1.08, PartBand.Plates(Graphite, plate, 8), PartBand.Flat(Grey), Grey);
            foreach (int z in Both) u.Torus(12, core * 1.35, core * .4, r * .04, 4, i => PartBand.Flat(i == 0 ? Gold : Graphite), z * half * .6);
            for (int i = 0; i < Vanes; i++)
            {
                PartsSolid vane = u.Turned((i + .5) / Vanes).In(P(core * 1.1, -r * .006, 0), P(0, 1, 0), Out);   // X to the middle, Y up
                Vec3[] outline = { P(0, -half * .9, 0), P(0, half * .9, 0), P(-r * .45, half, 0), P(-r * .78, half * .55, 0), P(-r * .78, -half * .55, 0), P(-r * .45, -half, 0) };
                bool isHot = i % 2 == 0;
                vane.Slab(outline, r * .012, PartBand.Plates(isHot ? White : Graphite, plate), isHot ? RedLight : Grey);
                if (s.Level < 2) foreach (int side in Both) vane.Bar(P(-r * .04, side * half * .5, r * .006), P(-r * .7, side * half * .3, r * .006), Out, r * .014, r * .018, Gold);
            }
            u.PortAbove(port, half * 1.08 + port * .5, port * .6);
            u.PortBelow(port, -half * 1.08 - port * .5, port * .6);
            u.RoundBlock(r * .9, -half * .6, half * .6);
        }

        /// <summary>Four large dishes that look in all directions, and a fifth that looks up.</summary>
        public static void Relay(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .13), plate = r * .008;
            PartsSolid u = s.Upright();
            u.Prism(8, r * .14, -r * .85, r * .5, PartBand.Plates(Graphite, plate, 6), PartBand.Flat(Grey), Grey);
            Action<PartsSolid, double> dish = (at, wide) =>
            {
                int sides = s.Sides(16);
                if (s.Level == 2) at.Round(sides, new[] { wide * .16, -wide * .02, wide, wide * .44, wide * .16, wide * .06 }, PartBand.Flat(Graphite), PartBand.Flat(White));
                else at.Round(sides, new[] { wide * .16, -wide * .02, wide * .62, wide * .14, wide, wide * .42, wide, wide * .46, wide * .6, wide * .2, wide * .16, wide * .06 },
                         PartBand.Plates(Graphite, plate), PartBand.Plates(Graphite, plate), PartBand.Flat(Gold), PartBand.Plates(White, plate), PartBand.Plates(White, plate));
                at.Disc(sides, wide * .16, -wide * .02, PartBand.Flat(Graphite), true);
                at.Disc(sides, wide * .16, wide * .06, PartBand.Flat(Graphite));
                for (int i = 0; i < 4 && s.Level < 2; i++) at.Turned((i + .5) / 4.0).Bar(P(wide * .7, 0, wide * .22), P(wide * .03, 0, wide * .8), P(0, 1, 0), wide * .015, wide * .015, Grey);
                at.Prism(6, wide * .07, wide * .74, wide * .88, PartBand.Flat(Gold), PartBand.Flat(BlueLight));
                at.RoundBlock(wide * .8, 0, wide * .46);
            };
            for (int i = 0; i < 4; i++)
            {
                PartsSolid side = u.Turned(i / 4.0);
                side.Bar(P(r * .1, 0, -r * .2), P(r * .52, 0, -r * .2), Out, r * .05, r * .05, Grey);
                dish(side.In(P(r * .5, 0, -r * .2), Along, Out), r * .48);
            }
            dish(u.Moved(0, 0, r * .5), r * .62);
            u.PortBelow(port, -r * .85 - port * .5, port * .6);
            u.RoundBlock(r * .14, -r * .85, r * .5);
        }

        /// <summary>Round fuel tanks like doughnuts, stacked on a column.</summary>
        public static void FuelDepot(PartsSolid s, double size, int tanks, double joint)
        {
            double r = size / 2.0, fat = r * .34, pitch = fat * 2.25, half = tanks * pitch / 2.0 + r * .12, port = Math.Min(joint / 2.0, r * .2), plate = r * .012;
            PartsSolid u = s.Upright();
            u.Prism(8, r * .27, -half, half, PartBand.Plates(Graphite, plate, tanks * 2), PartBand.Flat(Grey), Grey);
            for (int i = 0; i < tanks; i++)
            {
                double z = (i - (tanks - 1) / 2.0) * pitch;
                u.Torus(16, r - fat, fat, fat, 8, k => k == 0 ? PartBand.Skin(Gold, plate) : k == 1 || k == 7 ? PartBand.Skin(White, plate) : PartBand.Plates(k % 4 == 2 ? White : Grey, plate), z);
                u.RoundBlock(r, z - fat * .6, z + fat * .6);
            }
            for (int i = 0; i < 4; i++)
            {
                PartsSolid side = u.Turned((i + .5) / 4.0);
                side.Bar(P(r * 1.02, 0, -half * .94), P(r * 1.02, 0, half * .94), Along, r * .035, r * .035, Graphite);
                foreach (int z in Both) side.Bar(P(r * .2, 0, z * half * .92), P(r * 1.05, 0, z * half * .92), Out, r * .04, r * .035, Grey);
            }
            u.PortAbove(port, half + port * .5, port * .6);
            u.PortBelow(port, -half - port * .5, port * .6);
            u.RoundBlock(r * .27, -half, half);
        }
    }
}
