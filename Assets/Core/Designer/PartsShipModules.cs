using System;
using static RelativisticTrader.Core.PartsMaterials;
using static RelativisticTrader.Core.PartsPieces;
using static RelativisticTrader.Core.PartsShip;

namespace RelativisticTrader.Core
{
    /// <summary>The shapes of the modules for ships. The front is along +Z. Hull modules begin and end with the same cross-section.</summary>
    internal static class PartsShipModules
    {
        private static Vec3 V(double x, double y, double z) { return new Vec3(x, y, z); }

        /// <summary>How deep the ring at the end of a module is.</summary>
        private static double RingDepth(double w, double l) { return Math.Min(w * .1, l * .14); }

        private static void Ends(PartsSolid s, double w, double l)
        {
            Bulkhead(s, "front", w, l / 2.0, 1, RingDepth(w, l));
            Bulkhead(s, "back", w, -l / 2.0, -1, RingDepth(w, l));
        }

        // ---- Noses ----

        public static void Needle(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), r = w * .2, plate = w * .01;
            Bulkhead(s, "back", w, 0, -1, b);
            Body(s, new[] { Section(w, .94, b * .9), Hex(w * .24, w * .19, l * .3) }, new[] { Skin(w, l * .25) }, Black, Grey);
            PartBand wall = PartBand.Plates(Graphite, plate, 3), dark = PartBand.Plates(Black, plate, 3);
            RoundBody(s, 12, new[] { r, l * .2, r, l * .36, r * 1.25, l * .37, r * 1.25, l * .4, r * .85, l * .41, r * .62, l * .62, r * .8, l * .63, r * .8, l * .65, r * .5, l * .66, r * .28, l * .86, r * .05, l },
                      new[] { wall, GreyBand, GoldBand, GreyBand, dark, GreyBand, GoldBand, GreyBand, wall, GreyBand }, Graphite, WhiteLight);
            for (int i = 0; i < 4; i++)   // the small fins behind the first ring
            {
                PartsSolid fin = s.In(DesignPlacement.TurnedRoundZ(Math.PI * (i + .5) / 2.0));
                Sheet(fin, new[] { V(r * .7, 0, l * .2), V(r * 2.6, 0, l * .18), V(r * 2.6, 0, l * .26), V(r * .7, 0, l * .46) }, w * .02, PartBand.Plates(Graphite, plate * .5, 1, 2), Gold);
            }
            s.BoxBlock(V(-w * .4, -w * .18, 0), V(w * .4, w * .18, l * .2));
            s.BoxBlock(V(-r * .7, -r * .7, 0), V(r * .7, r * .7, l * .9));
        }

        public static void Ram(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), plate = w * .016;
            Bulkhead(s, "back", w, 0, -1, b);
            // Three shells of heavy armour in front of each other, with light in the gaps between them.
            Body(s, new[] { Hex(w * .4, w * .2, b * .5), Hex(w * .4, w * .2, l * .9) }, new[] { PartBand.Flat(WhiteLight) });
            for (int i = 0; i < 3; i++)
            {
                double z = b * 1.25 + (l - b * 1.25) * i / 3.0, end = b * 1.25 + (l - b * 1.25) * (i + .84) / 3.0, big = 1.12 - .1 * i;
                Vec3[] front = Section(w, big * .8, end);
                Vec3[][] rings = { Section(w, big * .96, z), Section(w, big, z + (end - z) * .18), Section(w, big, z + (end - z) * .4), front };
                if (i < 2) { Body(s, rings, new[] { GreyBand, GoldBand, PartBand.Skin(Black, plate, 1, 2) }); continue; }
                s.Loft(rings, new[] { GreyBand, GoldBand, PartBand.Skin(Black, plate, 1, 2) });
                s.Face(PartsSolid.Backwards(rings[0]), Graphite);
                s.Plate(front, Graphite, plate, plate);
            }
            foreach (int y in s.Level == 2 ? new int[0] : BothWays)   // the bar across the front
                s.Bar(V(-w * .24, y * w * .07, l * .95), V(w * .24, y * w * .07, l * .95), Up, w * .05, w * .022, Grey);
            s.BoxBlock(V(-w * .44, -w * .12, 0), V(w * .44, w * .12, l * .9));
        }

        public static void Hammerhead(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), plate = w * .01, z = l * .78, deep = Math.Min(l * .2, w * .3), high = w * .13, reach = w * .78;
            Bulkhead(s, "back", w, 0, -1, b);
            Body(s, new[] { Section(w, .96, b * .9), Hex(w * .2, w * .16, l * .34), Hex(w * .2, w * .16, l * .39), Hex(w * .18, w * .14, z) },
                 new[] { Skin(w, l * .3), GoldBand, Skin(w * .6, l * .4) });
            foreach (int x in BothWays)
            {
                PartsSolid arm = s.In(V(0, 0, z), Right * x, Up);   // in here the front is at -X on the right arm and at +X on the left one
                int front = x > 0 ? 4 : 0, panes = s.Level == 0 ? 7 : 1;
                PartBand glass = PartBand.Lamps(WarmLight, Black, w * .012, plate * .5, panes), armour = PartBand.Skin(Black, plate, 2), roof = PartBand.Skin(Graphite, plate, 3);
                var skin = new PartBand { Material = Graphite, BySide = i => i == front ? glass : i % 4 == 0 ? GreyBand : i % 2 == 1 ? armour : roof };
                Vec3[] tip = Cut(deep * .5, high * .7, high * .4, reach);
                arm.Loft(new[] { Cut(deep, high, high * .7, 0), Cut(deep * .72, high * .8, high * .5, reach * .72), Cut(deep * .95, high * 1.25, high * .8, reach * .74), Cut(deep * .95, high * 1.25, high * .8, reach * .92), tip },
                         new[] { skin, GreyBand, PartBand.Plates(Gold, plate), GreyBand });
                arm.Face(tip, x > 0 ? GreenLight : RedLight);
            }
            Body(s, new[] { Cut(w * .1, w * .17, w * .05, z - deep * .9), Cut(w * .07, w * .17, w * .04, z + deep * 1.15) }, new[] { PartBand.Plates(Graphite, plate) });   // the keel through the middle
            s.BoxBlock(V(-w * .18, -w * .13, 0), V(w * .18, w * .13, z));
            s.BoxBlock(V(-reach * .95, -high * .9, z - deep * .6), V(reach * .95, high * .9, z + deep * .6));
        }

        public static void Fork(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), plate = w * .01, from = l * .3;
            Bulkhead(s, "back", w, 0, -1, b);
            Body(s, new[] { Section(w, .96, b * .9), Section(w, .98, from), Hex(w * .42, w * .17, from + l * .05) }, new[] { Skin(w, l * .3), GoldBand }, Graphite, Black);
            foreach (int x in BothWays)
            {
                int inside = x > 0 ? 4 : 0;
                PartBand glow = PartBand.Lamps(BlueLight, Black, w * .03, plate * .4, s.Level == 0 ? 5 : 1), armour = PartBand.Skin(Black, plate, 3), roof = PartBand.Skin(Graphite, plate, 3);
                var skin = new PartBand { Material = Graphite, BySide = i => i == inside ? glow : i % 2 == 1 ? armour : roof };
                Body(s, new[] { Cut(w * .13, w * .15, w * .07, from * .8, x * w * .32), Cut(w * .13, w * .15, w * .07, from + l * .08, x * w * .32), Cut(w * .1, w * .115, w * .055, l * .86, x * w * .33), Cut(w * .04, w * .05, w * .02, l, x * w * .31) },
                     new[] { GreyBand, skin, PartBand.Plates(Gold, plate) }, Graphite, WhiteLight);
            }
            RoundBody(s, 8, new[] { w * .12, from, w * .12, from + l * .12, w * .07, from + l * .14, w * .07, from + l * .24, w * .1, from + l * .25, w * .1, from + l * .28, w * .03, from + l * .42 },
                      new[] { PartBand.Plates(Graphite, plate), GreyBand, PartBand.Flat(BlueLight), GreyBand, GoldBand, GreyBand }, Graphite, BlueLight);
            s.BoxBlock(V(-w * .45, -w * .1, 0), V(w * .45, w * .1, from));
            foreach (int x in BothWays) s.BoxBlock(V(x * w * .32 - w * .09, -w * .1, from), V(x * w * .32 + w * .09, w * .1, l * .9));
        }

        public static void Scoop(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), plate = w * .01;
            Bulkhead(s, "back", w, 0, -1, b);
            Vec3[] throat = Hex(w * .2, w * .14, l * .42);
            s.Loft(new[] { Section(w, .96, b * .9), Hex(w * .5, w * .3, l * .4), Hex(w * .53, w * .33, l * .42), Hex(w * .53, w * .33, l * .48), Hex(w * .58, w * .4, l * .9), Hex(w * .57, w * .39, l), Hex(w * .53, w * .35, l), Hex(w * .5, w * .32, l * .92), throat },
                   new[] { Skin(w, l * .35), GreyBand, GoldBand, Skin(w, l * .42), GoldBand, PartBand.Flat(WhiteLight), GreyBand, PartBand.Plates(Black, plate, 3, 2) });
            s.Face(PartsSolid.Backwards(Section(w, .96, b * .9)), Graphite);
            s.Face(throat, BlueLight);
            foreach (double x in s.Level == 2 ? new[] { 0.0 } : new[] { -.26, 0, .26 })   // the blades in the mouth
                Body(s, new[] { Cut(w * .012, w * .335, w * .006, l * .6, x * w), Cut(w * .012, w * .335, w * .006, l * .88, x * w) }, new[] { GreyBand }, Grey, Gold);
            s.BoxBlock(V(-w * .46, -w * .12, 0), V(w * .46, w * .12, l * .4));
            foreach (int y in BothWays) s.BoxBlock(V(-w * .24, y * w * .37 - w * .03, l * .4), V(w * .24, y * w * .37 + w * .03, l));
            foreach (int x in BothWays) s.BoxBlock(V(x * w * .52 - w * .03, -w * .1, l * .4), V(x * w * .52 + w * .03, w * .1, l));
        }

        public static void Cockpit(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), plate = w * .01;
            Bulkhead(s, "back", w, 0, -1, b);
            Body(s, new[] { Section(w, .96, b * .9), Hex(w * .44, w * .21, l * .45, 0, -w * .04), Hex(w * .45, w * .22, l * .47, 0, -w * .04), Hex(w * .42, w * .2, l * .52, 0, -w * .045), Hex(w * .13, w * .055, l, 0, -w * .12) },
                 new[] { Skin(w, l * .35), GoldBand, GoldBand, Skin(w, l * .45, Graphite) }, Graphite, Grey);
            PartBand glass = PartBand.Lamps(WarmLight, Black, w * .014, plate * .5, s.Level == 0 ? 2 : 1), frame = PartBand.Plates(Graphite, plate);
            PartBand dome = Around(glass, glass, glass);
            Body(s, new[] { Cut(w * .17, w * .12, w * .1, l * .12, 0, w * .13), Cut(w * .2, w * .16, w * .12, l * .24, 0, w * .13), Cut(w * .21, w * .17, w * .12, l * .26, 0, w * .13), Cut(w * .21, w * .17, w * .12, l * .3, 0, w * .13),
                            Cut(w * .19, w * .15, w * .11, l * .56, 0, w * .11), Cut(w * .19, w * .15, w * .11, l * .58, 0, w * .11), Cut(w * .07, w * .04, w * .03, l * .84, 0, -w * .02) },
                 new[] { frame, GreyBand, GoldBand, dome, GreyBand, dome }, Graphite, Grey);
            foreach (int x in BothWays)
            {
                Light(s, V(x * w * .25, -w * .12, l * .8), Front, Up, w * .035, WhiteLight);
                Sheet(s, new[] { V(x * w * .38, -w * .06, l * .18), V(x * w * .64, -w * .1, l * .14), V(x * w * .64, -w * .1, l * .3), V(x * w * .38, -w * .06, l * .56) }, w * .02, PartBand.Plates(Graphite, plate * .5), Gold);
            }
            s.BoxBlock(V(-w * .42, -w * .2, 0), V(w * .42, w * .1, l * .45));
            s.BoxBlock(V(-w * .2, -w * .17, l * .45), V(w * .2, 0, l * .85));
        }

        // ---- Hull pieces ----

        public static void CargoBay(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), half = l / 2.0 - b * .9, plate = w * .01;
            Ends(s, w, l);
            PartBand side = PartBand.Skin(Black, plate, Count(half, w * .2, 1, 12)), floor = PartBand.Skin(Graphite, plate, Count(half, w * .2, 1, 12), 2);
            Body(s, new[] { Hex(w * .47, w * .1, -half, 0, -w * .165), Hex(w * .47, w * .1, half, 0, -w * .165) }, new[] { Around(PartBand.Lamps(WhiteLight, Graphite, w * .02, plate * .4), floor, side) });
            foreach (int x in BothWays)
            {
                s.Bar(V(x * w * .45, -w * .02, -half), V(x * w * .45, -w * .02, half), Up, w * .03, w * .12, Grey);
                int doors = Count(half * 2, w * .7, 1, 6);
                for (int i = 0; i < doors; i++)   // the doors stand open, like the petals of a flower
                {
                    double pitch = 2 * half / doors, z = -half + pitch * (i + .5), d = pitch * .46;
                    Sheet(s, new[] { V(x * w * .47, w * .08, z - d), V(x * w * .47, w * .08, z + d), V(x * w * .72, w * .4, z + d), V(x * w * .72, w * .4, z - d) }, w * .025, PartBand.Plates(Graphite, plate * .7, 2, 2), Gold);
                    if (s.Level < 2) s.Bar(V(x * w * .44, 0, z), V(x * w * .65, w * .31, z), Front, w * .012, w * .012, Grey);
                }
            }
            PartsSolid up = s.Upright();
            int rows = Count(half * 2, w * .3, 1, 14);
            string[] colours = { Gold, Grey, Graphite };
            for (int i = 0; i < rows; i++)
                foreach (int x in BothWays)
                {
                    double pitch = 2 * half / rows, y = -half + pitch * (i + .5);
                    up.Box(x * w * .2, y, w * .17, pitch * .42, -w * .1, w * ((i + 1) % 3 == 0 ? .06 : .17), colours[i % 3], PartBand.Plates(colours[i % 3], plate, 3));
                }
            s.BoxBlock(V(-w * .46, -w * .24, -l / 2), V(w * .46, w * .14, l / 2));
        }

        public static void WindowDeck(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), half = l / 2.0 - b * .9, plate = w * .01;
            Ends(s, w, l);
            int panes = Count(half * 2, w * .07, 3, 26);
            PartBand glass = PartBand.Lamps(WarmLight, Black, w * .012, plate * .4, panes), roof = PartBand.Skin(Graphite, plate, Count(half, w * .2, 1, 12), 2), armour = PartBand.Skin(Black, plate, Count(half, w * .2, 1, 12), 2);
            Body(s, new[] { Section(w, .97, -half), Section(w, .97, half) }, new[] { Around(glass, roof, armour) });
            for (int i = 0; i < 4; i++)   // the decks on top, each smaller than the one below
            {
                double x = w * (.4 - .075 * i), y = w * (.25 + .095 * i), end = half * (.9 - .15 * i), h = w * .05;
                PartBand wall = Around(glass, i == 3 ? PartBand.Plates(Graphite, plate, 3) : GreyBand, i % 2 == 0 ? GreyBand : GoldBand);
                Body(s, new[] { Cut(x, h, h * .3, -end, 0, y), Cut(x, h, h * .3, end, 0, y) }, new[] { wall }, Graphite, WarmLight);
            }
            Body(s, new[] { Cut(w * .16, w * .07, w * .05, -half * .8, 0, -w * .28), Cut(w * .16, w * .07, w * .05, half * .8, 0, -w * .28) }, new[] { Around(glass, GreyBand, GreyBand) });
            foreach (int x in BothWays)
                if (s.Level < 2) s.Bar(V(x * w * .1, w * .55, -half * .3), V(x * w * .13, w * .78, -half * .42), Front, w * .012, w * .02, Grey, .4);
            PartsShipBlocks(s, w, l);
            s.BoxBlock(V(-w * .3, w * .25, -half * .6), V(w * .3, w * .5, half * .6));
        }

        private static void PartsShipBlocks(PartsSolid s, double w, double l) { s.BoxBlock(V(-w * .45, -w * .12, -l / 2), V(w * .45, w * .12, l / 2)); s.BoxBlock(V(-w * .18, -w * .25, -l / 2), V(w * .18, w * .25, l / 2)); }

        public static void Taper(PartsSolid s, double w, double l)
        {
            const double Small = .58;
            double b = RingDepth(w, l), half = l / 2.0, plate = w * .01, n = w * Small;
            Bulkhead(s, "front", n, half, 1, b * Small);
            Bulkhead(s, "back", w, -half, -1, b);
            double mid = -half * .15;
            Body(s, new[] { Section(w, .97, -half + b * .9), Section(w, .97, mid - l * .06), Section(w, 1.03, mid - l * .05), Section(w, 1.03, mid), Section(w, .92, mid + l * .02), Section(n, .97, half - b * Small * .9) },
                 new[] { Skin(w, half * .7), GreyBand, GoldBand, GreyBand, Skin(w, half) });
            foreach (int x in BothWays)
                foreach (int y in BothWays)   // ribs that run together towards the thin end
                {
                    Vec3 outward = V(Math.Cos(Math.PI / 3) * x, Math.Sin(Math.PI / 3) * y, 0);
                    s.Beam(outward * (w * .31) + Front * (mid + l * .01), outward * (n * .33) + Front * (half - b), outward, w * .035, w * .05, w * .02, w * .03, PartBand.Plates(Grey, plate * .5, 3), true);
                }
            s.BoxBlock(V(-w * .45, -w * .12, -half), V(w * .45, w * .12, mid));
            s.BoxBlock(V(-n * .45, -n * .12, mid), V(n * .45, n * .12, half));
            s.BoxBlock(V(-n * .18, -n * .25, -half), V(n * .18, n * .25, half));
        }

        public static void Bulge(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), half = l / 2.0 - b * .9, plate = w * .01;
            Ends(s, w, l);
            Body(s, new[] { Section(w, .9, -half), Section(w, .9, half) }, new[] { Skin(w, half * 2) });
            PartBand glass = PartBand.Lamps(WarmLight, Black, w * .014, plate * .4, s.Level == 0 ? Count(half, w * .12, 2, 12) : 1), armour = PartBand.Skin(Graphite, plate, 2), dark = PartBand.Skin(Black, plate, 2);
            foreach (int x in BothWays)
            {
                Func<double, double, Vec3[]> ring = (scale, z) => Cut(w * .24 * scale, w * .25 * scale, w * .17 * scale, z * half, x * w * .5);
                PartBand side = new PartBand { Material = Graphite, BySide = i => i == (x > 0 ? 0 : 4) ? glass : i % 2 == 1 ? dark : armour };
                Body(s, new[] { ring(.35, -.94), ring(.8, -.72), ring(1, -.4), ring(1.05, -.38), ring(1.05, -.32), ring(1, -.3), ring(1, .3), ring(1.05, .32), ring(1.05, .38), ring(1, .4), ring(.8, .72), ring(.35, .94) },
                     new[] { armour, dark, GreyBand, GoldBand, GreyBand, side, GreyBand, GoldBand, GreyBand, dark, armour }, Grey, WhiteLight);
            }
            foreach (int x in BothWays) s.BoxBlock(V(x * w * .5 - w * .16, -w * .2, -half * .6), V(x * w * .5 + w * .16, w * .2, half * .6));
            PartsShipBlocks(s, w, l);
        }

        public static void Hangar(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), plate = w * .01, deep = l * .2, mouth = l * .8, high = w * .34, up0 = w * .05;
            Bulkhead(s, "back", w, 0, -1, b);
            Func<double, double, double, Vec3[]> box = (x, y, z) => Cut(w * x, y, w * .09, z, 0, up0);   // a hall, much squarer than a hull
            Vec3[] wall = box(.46, high * .8, deep);
            s.Loft(new[] { box(.5, high * .95, b * .9), box(.54, high, l * .12), box(.54, high, mouth * .9), box(.58, high * 1.08, mouth * .92), box(.58, high * 1.08, mouth), box(.5, high * .88, mouth), wall },
                   new[] { GreyBand, Around(PartBand.Skin(Graphite, plate, 4, 2), PartBand.Skin(Graphite, plate, 4, 4), PartBand.Skin(Black, plate, 4)), GreyBand, PartBand.Plates(Gold, plate, 1, 2), PartBand.Flat(WhiteLight),
                           Around(PartBand.Lamps(WarmLight, Grey, w * .05, plate * .5, s.Level == 0 ? 5 : 1), GreyBand, GreyBand) });
            s.Face(PartsSolid.Backwards(box(.5, high * .95, b * .9)), Graphite);
            s.Face(wall, WarmLight);
            double floor = up0 - high * .78, from = l * .22, rail = w * .012;
            PartsSolid up = s.Upright();
            up.In(DesignPlacement.MovedTo(V(0, -(from + l) / 2, 0))).Box(0, 0, w * .4, (l - from) / 2, floor - w * .09, floor, Grey, PartBand.Plates(Graphite, plate, 5, 2));   // the landing deck, which sticks out
            up.Face(PartsSolid.Backwards(PartsSolid.Rectangle(0, -(from + l) / 2, w * .4, (l - from) / 2, floor - w * .09)), Graphite);
            foreach (int x in BothWays)
            {
                up.Box(x * w * .34, -(from + l) / 2, rail, (l - from) * .47, floor, floor + w * .018, YellowLight, PartBand.Flat(YellowLight));
                Sheet(s, new[] { V(x * w * .58, up0 - high * .9, mouth * .97), V(x * w * .58, up0 + high * .9, mouth * .97), V(x * w * .74, up0 + high * .9, l * .99), V(x * w * .74, up0 - high * .9, l * .99) }, w * .03, PartBand.Plates(Grey, plate, 3, 1), Gold);   // the doors
            }
            // A small shuttle that is ready to leave.
            double h = Math.Min(w * .16, l * .13), z = mouth * .88, y = floor + h * .62;
            Body(s, new[] { Cut(h * .85, h * .42, h * .2, z - h * 1.5, 0, y), Cut(h * .9, h * .55, h * .25, z, 0, y), Cut(h * .3, h * .16, h * .08, z + h * 1.7, 0, y - h * .2) }, new[] { PartBand.Plates(Grey, plate * .5, 2), PartBand.Plates(Gold, plate * .5) }, BlueLight, WhiteLight);
            foreach (int x in BothWays) Sheet(s, new[] { V(x * h * .7, y, z + h * .3), V(x * h * 1.9, y, z - h * 1.1), V(x * h * 1.9, y, z - h * 1.6), V(x * h * .7, y, z - h * 1.3) }, h * .14, GreyBand, Grey);
            s.BoxBlock(V(-w * .45, -w * .12, 0), V(w * .45, w * .12, deep));
            foreach (int side in BothWays)
            {
                s.BoxBlock(V(-w * .45, up0 + side * high * .94 - high * .05, deep), V(w * .45, up0 + side * high * .94 + high * .05, mouth));
                s.BoxBlock(V(side * w * .51 - w * .02, up0 - high * .8, deep), V(side * w * .51 + w * .02, up0 + high * .8, mouth));
            }
        }

        public static void RingHull(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), half = l / 2.0 - b * .9, plate = w * .01, deep = Math.Min(l * .16, w * .2), r = w * .95;
            Ends(s, w, l);
            Body(s, new[] { Section(w, .9, -half), Section(w, .55, -half * .6), Section(w, .55, half * .6), Section(w, .9, half) }, new[] { Skin(w, half * .4), Skin(w, half * 1.2), Skin(w, half * .4) });
            PartBand glass = PartBand.Lamps(WarmLight, Black, w * .02, plate * .4, 1), armour = PartBand.Plates(Graphite, plate, 1, 2);
            double i = r - w * .13;
            s.Round(24, new[] { i, -deep * .7, r - w * .03, -deep, r, -deep * .8, r, -deep * .3, r, deep * .3, r, deep * .8, r - w * .03, deep, i, deep * .7, i, -deep * .7 },
                    armour, GoldBand, armour, glass, armour, GoldBand, armour, PartBand.Plates(Black, plate));
            for (int k = 0; k < 4; k++)
            {
                PartsSolid arm = s.In(DesignPlacement.TurnedRoundZ(Math.PI * (k + .5) / 2.0));
                arm.Beam(V(w * .1, 0, 0), V(r - w * .06, 0, 0), Front, w * .05, deep * .6, w * .035, deep * .5, PartBand.Plates(Grey, plate, 3), true);
                foreach (int z in s.Level == 2 ? new int[0] : BothWays) arm.Bar(V(w * .16, 0, z * half * .62), V(r - w * .08, 0, z * deep * .4), Front, w * .014, w * .014, Grey);
            }
            PartsShipBlocks(s, w * .6, l);
            s.RingBlock(8, i, r, -deep * .8, deep * .8);
        }

        public static void Spine(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), half = l / 2.0 - b * .9, plate = w * .01;
            Ends(s, w, l);
            Body(s, new[] { Cut(w * .12, w * .1, w * .05, -half), Cut(w * .12, w * .1, w * .05, half) }, new[] { PartBand.Plates(Graphite, plate, Count(half * 2, w * .2, 2, 20)) });
            foreach (int x in BothWays)
            {
                RoundBody(s.In(DesignPlacement.MovedTo(V(x * w * .25, 0, 0))), 8, new[] { w * .035, -half, w * .035, half }, new[] { GoldBand });
                s.Bar(V(x * w * .4, 0, -half), V(x * w * .4, 0, half), Up, w * .02, w * .035, Grey);
            }
            int ribs = Count(half * 2, w * .24, 2, 12);
            for (int i = 0; i < ribs; i++)   // armour plates across, like the bones of a back
            {
                double pitch = 2 * half / ribs, z = -half + pitch * (i + .5), d = pitch * .2;
                Body(s, new[] { Section(w, .74, z - d), Section(w, .86, z - d * .6), Section(w, .86, z + d * .6), Section(w, .74, z + d) }, new[] { GreyBand, PartBand.Skin(Black, plate, 1, 2), GreyBand });
                foreach (int y in BothWays) Sheet(s, new[] { V(0, y * w * .2, z - d * 1.3), V(0, y * w * .38, z - d * 1.5), V(0, y * w * .38, z - d * .2), V(0, y * w * .2, z + d * 1.1) }, w * .035, PartBand.Plates(Graphite, plate * .5), Gold);
            }
            PartsShipBlocks(s, w * .84, l);
        }

        public static void Split(PartsSolid s, double w, double l)
        {
            const double Arm = .62;
            double b = RingDepth(w, l), half = l / 2.0, plate = w * .01, a = w * Arm, x0 = w * .4, mid = -half * .35;
            Bulkhead(s, "back", w, -half, -1, b);
            Body(s, new[] { Section(w, .96, -half + b * .9), Section(w, .96, mid), Section(w, 1.02, mid + l * .015), Section(w, 1.02, mid + l * .05), Section(w, .7, mid + l * .09) }, new[] { Skin(w, half * .5), GreyBand, GoldBand, GreyBand }, Graphite, Black);
            foreach (int x in BothWays)
            {
                Bulkhead(s.In(DesignPlacement.MovedTo(V(x * x0, 0, 0))), x > 0 ? "frontright" : "frontleft", a, half, 1, b * Arm);
                Body(s, new[] { Hex(a * .36, a * .24, mid - l * .05, x * w * .2), Hex(a * .36, a * .24, mid + l * .28, x * x0), Hex(a * .36, a * .24, half - b * Arm * .9, x * x0) }, new[] { Skin(a, l * .3), Skin(a, l * .3, Graphite) });
            }
            s.Bar(V(-x0, 0, half * .55), V(x0, 0, half * .55), Up, l * .03, w * .06, Grey);
            s.BoxBlock(V(-w * .45, -w * .12, -half), V(w * .45, w * .12, mid));
            foreach (int x in BothWays) s.BoxBlock(V(x * x0 - a * .33, -a * .12, mid), V(x * x0 + a * .33, a * .12, half));
        }

        public static void Cabins(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), half = l / 2.0 - b * .9, plate = w * .01;
            Ends(s, w, l);
            Body(s, new[] { Cut(w * .14, w * .25, w * .07, -half), Cut(w * .14, w * .25, w * .07, half) }, new[] { Around(GraphiteBand, PartBand.Skin(Graphite, plate, Count(half * 2, w * .2, 2, 20), 2), PartBand.Skin(Black, plate, Count(half * 2, w * .2, 2, 20))) });
            int rows = Count(half * 2, w * .28, 2, 10);
            double pitch = 2 * half / rows, r = Math.Min(pitch * .42, w * .125);
            foreach (int x in BothWays)
                foreach (int y in BothWays)
                    for (int i = 0; i < rows; i++)   // one round cabin beside the other, each with a large window at its end
                    {
                        PartsSolid cabin = s.In(V(x * w * .1, y * w * .135, -half + pitch * (i + .5)), Right * x, Up);
                        double to = w * (y > 0 ? .5 : .42);
                        if (s.Level == 2) { if (i % 2 == 0) RoundBody(cabin, 4, new[] { r, 0, r, to }, new[] { GreyBand }, Graphite, WarmLight); continue; }
                        RoundBody(cabin, 8, new[] { r, 0, r, to * .7, r * 1.08, to * .72, r * 1.08, to * .8, r, to * .82, r * .75, to }, new[] { PartBand.Plates(Grey, plate * .5, 2), GoldBand, GoldBand, GoldBand, GreyBand }, Graphite, Black);
                        RoundBody(cabin, 8, new[] { r * .55, to * .9, r * .55, to * 1.02 }, new[] { GraphiteBand }, Graphite, WarmLight);
                    }
            s.BoxBlock(V(-w * .45, -w * .22, -l / 2), V(w * .45, w * .22, l / 2));
        }

        public static void Tanks(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), half = l / 2.0 - b * .9, plate = w * .01, r = w * .21;
            Ends(s, w, l);
            Body(s, new[] { Cut(w * .13, w * .13, w * .06, -half), Cut(w * .13, w * .13, w * .06, half) }, new[] { PartBand.Skin(Graphite, plate, Count(half * 2, w * .2, 2, 20)) });
            PartBand wall = PartBand.Plates(Grey, plate, Count(half * 2, w * .4, 1, 10));
            foreach (int x in BothWays)
                foreach (int y in BothWays)
                {
                    PartsSolid tank = s.In(DesignPlacement.MovedTo(V(x * w * .3, y * w * .23, 0)));
                    Capsule(tank, r, -half * .97, half * .97, wall, GoldBand);
                    foreach (int z in s.Level == 2 ? new int[0] : BothWays) tank.Round(12, new[] { r * .98, z * half * .42 - r * .12, r * 1.1, z * half * .42 - r * .12, r * 1.1, z * half * .42 + r * .12, r * .98, z * half * .42 + r * .12, r * .98, z * half * .42 - r * .12 }, GraphiteBand);
                }
            foreach (int z in BothWays) s.Bar(V(-w * .34, 0, z * half * .42), V(w * .34, 0, z * half * .42), Up, w * .04, w * .03, Graphite);
            s.BoxBlock(V(-w * .45, -w * .36, -half * .8), V(w * .45, w * .36, half * .8));
            s.BoxBlock(V(-w * .4, -w * .12, -l / 2), V(w * .4, w * .12, l / 2));
        }

        // ---- Wings ----

        /// <summary>The coupling at the root of a wing. Gives the axes of the wing (X backward, Z along it) and where the wing begins.</summary>
        private static PartsSolid Root(PartsSolid s, double span, double chord, double joint, out double start)
        {
            double port = Math.Min(joint / 2.0, Math.Min(chord * .3, span * .3));
            start = port * .5;
            s.In(Vec3.Zero, -Right, Up).Port("root", port, start + chord * .03);
            return s.In(Vec3.Zero, Right, Up);
        }

        public static void Delta(PartsSolid part, double span, double chord, double joint)
        {
            double root, c = chord, t = c * .085, plate = c * .008;
            PartsSolid s = Root(part, span, chord, joint, out root);
            double run = span - root;
            Func<double, double, Vec3[]> cut = (share, deep) => Foil(c * deep, t * deep, c * (1 - deep) * .5, 0, root + run * share);
            PartBand skin = FoilSkin(t, plate, 3);
            // The front edge has a bend in it, and the back edge is straight.
            Body(s, new[] { cut(0, 1), cut(.3, .6), cut(.34, .58), cut(1, .13) }, new[] { skin, PartBand.Plates(Gold, plate * .5), skin }, Graphite, WhiteLight);
            for (int i = 0; i < 3; i++)   // the flaps behind it
            {
                double z0 = root + run * (.06 + .3 * i), z1 = z0 + run * .27;
                Sheet(s, new[] { V(c * .48, 0, z0), V(c * .48, 0, z1), V(c * .62, 0, z1), V(c * .62, 0, z0) }, t * .2, PartBand.Plates(Grey, plate * .4), Graphite);
            }
            double at = root + run * .5, h = Math.Min(c * .34, span * .4);
            foreach (int y in BothWays) Sheet(s, new[] { V(c * .08, 0, at), V(c * .5, 0, at), V(c * .68, y * h, at), V(c * .48, y * h, at) }, t * .3, PartBand.Plates(Graphite, plate * .4, 1, 2), Gold, 0);
            s.BoxBlock(V(-c * .1, -t * .4, root), V(c * .48, t * .4, root + run * .4));
            s.BoxBlock(V(c * .2, -t * .2, root + run * .4), V(c * .48, t * .2, span * .9));
        }

        /// <summary>It goes up to a knee and down from there. The front and the back are the same, so the left one can be the right one turned round.</summary>
        public static void Gull(PartsSolid part, double span, double chord, double joint)
        {
            double root, c = chord, t = c * .13, plate = c * .008;
            PartsSolid s = Root(part, span, chord, joint, out root);
            double run = span - root, rise = Math.Min(run * .34, c * .7);
            PartBand edge = PartBand.Lamps(WhiteLight, Graphite, t * .03, plate * .3), skin = Around(edge, PartBand.Skin(Graphite, plate, 3, 2), PartBand.Skin(Black, plate, 3, 2)), knee = PartBand.Plates(Gold, plate);
            Func<double, double, double, Vec3[]> cut = (share, deep, y) => Hex(c * deep * .5, t * deep * .5, root + run * share, 0, y * rise, .3);
            Body(s, new[] { cut(0, .95, 0), cut(.38, .72, .95), cut(.4, .84, 1), cut(.48, .84, 1), cut(.5, .66, .95), cut(1, .26, -.7) }, new[] { skin, GreyBand, knee, GreyBand, skin }, Graphite, WhiteLight);
            Capsule(s.In(V(0, rise, root + run * .44), Right, Up), t * .62, -c * .66, c * .66, PartBand.Plates(Graphite, plate, 3), GoldBand, Grey, 8);   // the pod on the knee
            s.BoxBlock(V(-c * .3, 0, root), V(c * .3, rise * .7, root + run * .5));
            s.BoxBlock(V(-c * .2, -rise * .4, root + run * .55), V(c * .2, rise * .6, span * .95));
        }

        public static void BoxWing(PartsSolid part, double span, double chord, double joint)
        {
            double root, c = chord * .62, t = c * .11, plate = chord * .007;
            PartsSolid s = Root(part, span, chord, joint, out root);
            double run = span - root, h = Math.Min(run * .26, chord * .45), tip = root + run * .94;
            Body(s, new[] { Cut(chord * .36, h * .55, h * .25, root * .9), Cut(chord * .3, h * .45, h * .2, root + run * .1) }, new[] { Around(GreyBand, PartBand.Plates(Graphite, plate), PartBand.Plates(Black, plate)) });
            foreach (int y in BothWays)   // two thin wings that meet again at the tip
            {
                PartBand skin = FoilSkin(t, plate, 5);
                Body(s, new[] { Foil(c, t, 0, y * h * .25, root), Foil(c * .8, t * .8, chord * .12, y * h, root + run * .5), Foil(c * .62, t * .62, chord * .24, y * h, tip) }, new[] { skin });
            }
            double back = chord * .24;
            Sheet(s, new[] { V(back - c * .36, -h * 1.1, tip), V(back + c * .3, -h * 1.1, tip), V(back + c * .3, h * 1.1, tip), V(back - c * .36, h * 1.1, tip) }, t * .6, PartBand.Plates(Gold, plate, 3), Graphite);
            foreach (int y in BothWays) Sheet(s, new[] { V(back - c * .36, y * h * 1.1, tip), V(back + c * .3, y * h * 1.1, tip), V(back + c * .5, y * h * 1.6, tip), V(back + c * .2, y * h * 1.6, tip) }, t * .59, PartBand.Plates(Graphite, plate), Gold, 0);
            s.BoxBlock(V(-chord * .3, -h * .45, root), V(chord * .3, h * .45, root + run * .1));
            foreach (int y in BothWays) s.BoxBlock(V(-chord * .15, y * h - t * .4, root + run * .4), V(chord * .4, y * h + t * .4, tip));
        }

        public static void Pylon(PartsSolid part, double span, double chord, double joint)
        {
            double root, c = chord, t = c * .16, plate = c * .009;
            PartsSolid s = Root(part, span, chord, joint, out root);
            double run = span - root, tip = root + run * .82, r = Math.Min(c * .15, run * .28), y = -r * 2.3, at = root + run * .46;
            PartBand skin = Around(PartBand.Lamps(WhiteLight, Graphite, t * .03, plate * .3), PartBand.Skin(Graphite, plate, 2, 3), PartBand.Skin(Black, plate, 2, 2));
            Func<double, double, Vec3[]> cut = (z, deep) => Hex(c * deep * .5, t * deep * .5, z, 0, 0, .3);
            Body(s, new[] { cut(root, 1), cut(tip - run * .1, .78), cut(tip, .78) }, new[] { skin, PartBand.Plates(Gold, plate) });
            s.In(DesignPlacement.MovedTo(V(0, 0, span))).Port("tip", Math.Min(joint / 2.0, Math.Min(c * .16, run * .25)), span - tip + plate, true);
            Body(s.In(V(0, 0, at), -Up, Right), new[] { Cut(c * .035, c * .26, c * .02, 0), Cut(c * .035, c * .18, c * .02, r * 1.6) }, new[] { PartBand.Plates(Graphite, plate) });
            PartsSolid pod = s.In(V(0, y, at), Right, Up);
            Capsule(pod, r, -c * .62, c * .62, PartBand.Plates(Grey, plate, 4), GoldBand, Graphite);
            foreach (int z in s.Level == 2 ? new int[0] : BothWays)   // the straps
                pod.Round(12, new[] { r * .98, z * c * .16 - r * .1, r * 1.1, z * c * .16 - r * .1, r * 1.1, z * c * .16 + r * .1, r * .98, z * c * .16 + r * .1, r * .98, z * c * .16 - r * .1 }, GraphiteBand);
            s.BoxBlock(V(-c * .3, -t * .4, root), V(c * .4, t * .4, tip));
            s.BoxBlock(V(-c * .5, y - r * .7, at - r * .7), V(c * .5, y + r * .7, at + r * .7));
        }

        public static void RadiatorWing(PartsSolid part, double span, double chord, double joint)
        {
            double root, c = chord, plate = c * .008, thick = c * .035;
            PartsSolid s = Root(part, span, chord, joint, out root);
            double run = span - root, r = Math.Min(c * .06, run * .1);
            RoundBody(s, 8, new[] { r * 1.6, root, r * 1.6, root + run * .05, r, root + run * .07, r * .8, span }, new[] { GoldBand, GreyBand, PartBand.Plates(Graphite, plate, 6) }, Graphite, RedLight);
            int panels = 4;
            for (int i = 0; i < panels; i++)
                foreach (int x in BothWays)   // glowing hot at the pipe and dark at the far end
                {
                    double z0 = root + run * (.1 + .22 * i), z1 = z0 + run * .19, reach = c * (.6 - .075 * i);
                    Func<double, double, Vec3[]> panel = (a, e) => x > 0 ? new[] { V(a, 0, z0), V(a, 0, z1), V(e, 0, z1), V(e, 0, z0) } : new[] { V(-a, 0, z1), V(-a, 0, z0), V(-e, 0, z0), V(-e, 0, z1) };
                    Sheet(s, panel(r * .7, r * 2.1), thick * .7, PartBand.Flat(RedLight), Graphite);
                    Sheet(s, panel(r * 1.9, reach), thick, PartBand.Skin(Grey, plate, 2, 4), Graphite);
                    Sheet(s, panel(reach - c * .01, reach + c * .03), thick * 1.5, GoldBand, Gold);
                }
            s.BoxBlock(V(-c * .36, -thick, root + run * .1), V(c * .36, thick, span * .95));
        }

        // ---- What stands on the hull ----

        private static double Foot(PartsSolid s, double size, double joint, double widest)
        {
            double port = Math.Min(joint / 2.0, widest);
            s.In(Vec3.Zero, -Up, Front).Port("base", port, size * .05);
            return port;
        }

        public static void Fin(PartsSolid part, double height, double chord, double joint)
        {
            double c = chord, h = height, t = c * .1, plate = c * .008;
            double low = Foot(part, h, joint, Math.Min(c * .25, h * .25)) * .5;
            PartsSolid s = part.In(Vec3.Zero, Up, -Right);   // X goes backward here too, and Z up
            PartBand skin = FoilSkin(t, plate, 3);
            Func<double, double, double, Vec3[]> cut = (share, deep, x) => Foil(c * deep, t * deep, x * c, 0, low + (h - low) * share);
            Body(s, new[] { Foil(c * 1.15, t * 2.2, 0, 0, low * .8), Foil(c * 1.0, t * 1.913, 0, 0, low + h * .08) }, new[] { PartBand.Plates(Graphite, plate) });
            Body(s, new[] { cut(.04, .92, .02), cut(.62, .6, .36), cut(.67, .57, .39), cut(.96, .42, .55) }, new[] { skin, PartBand.Plates(Gold, plate * .5), skin });
            Sheet(s, new[] { V(c * .46, 0, h * .16), V(c * .68, 0, h * .2), V(c * .9, 0, h * .86), V(c * .72, 0, h * .86) }, t * .22, PartBand.Plates(Grey, plate * .4, 3), Graphite);   // the rudder
            RoundBody(s.In(V(c * .5, 0, h * .965), -Right, Up), 8, new[] { t * .22, -c * .34, t * .34, -c * .2, t * .34, c * .22, t * .12, c * .36 }, new[] { GreyBand, GraphiteBand, GreyBand }, RedLight, WhiteLight);
            s.BoxBlock(V(-c * .3, -t * .4, low), V(c * .45, t * .4, h * .4));
            s.BoxBlock(V(c * .15, -t * .25, h * .4), V(c * .7, t * .25, h * .95));
        }

        public static void Tower(PartsSolid s, double size, double joint)
        {
            double h = size, w = size * .44, plate = w * .012;
            Foot(s, h, joint, w * .3);
            PartsSolid u = s.Upright();
            PartBand armour = PartBand.Skin(Black, plate, 2), wall = PartBand.Skin(Graphite, plate, 3, 2);
            Body(u, new[] { Cut(w * .5, w * .62, w * .2, h * .04), Cut(w * .5, w * .62, w * .2, h * .1), Cut(w * .36, w * .46, w * .15, h * .18), Cut(w * .27, w * .36, w * .11, h * .56) }, new[] { GreyBand, armour, Around(wall, wall, armour) });
            for (int i = 0; i < 3; i++)   // decks that stick out further the higher they are
            {
                double z = h * (.42 + .13 * i), x = w * (.37 + .055 * i), y = w * (.47 + .04 * i), d = h * .045;
                PartBand glass = PartBand.Lamps(WarmLight, Black, w * .012, plate * .5, 1);
                Body(u, new[] { Cut(x * .86, y * .86, w * .1, z - d, 0, -w * .04), Cut(x, y, w * .12, z - d * .4, 0, -w * .04), Cut(x, y, w * .12, z + d * .5, 0, -w * .04), Cut(x * 1.04, y * 1.04, w * .125, z + d * .55, 0, -w * .04), Cut(x * 1.04, y * 1.04, w * .125, z + d * .95, 0, -w * .04) },
                     new[] { GreyBand, glass, GreyBand, i == 2 ? GoldBand : GraphiteBand });
            }
            foreach (int x in BothWays)
            {
                Sheet(s, new[] { V(x * w * .3, h * .12, -w * .5), V(x * w * .3, h * .12, -w * .2), V(x * w * .3, h * .62, -w * .25), V(x * w * .3, h * .62, -w * .42) }, w * .05, PartBand.Plates(Grey, plate * .5, 1, 3), Graphite);
                if (s.Level < 2) s.Bar(V(x * w * .22, h * .7, -w * .2), V(x * w * .22, h * .93, -w * .24), Front, w * .015, w * .015, Grey, .4);
                Light(s, V(x * w * .48, h * .68, 0), Right * x, Up, w * .04, RedLight);
            }
            s.Bar(V(0, h * .7, w * .02), V(0, h * .9, w * .02), Front, w * .04, w * .04, Graphite, .6);
            s.Bar(V(-w * .34, h * .9, w * .02), V(w * .34, h * .9, w * .02), Up, w * .05, h * .025, Grey);   // the turning radar
            s.Bar(V(0, h * .88, w * .02), V(0, h, w * .02), Front, w * .015, w * .015, Grey, .4);
            s.BoxBlock(V(-w * .3, 0, -w * .4), V(w * .3, h * .56, w * .4));
            s.BoxBlock(V(-w * .42, h * .5, -w * .4), V(w * .42, h * .72, w * .45));
        }

        public static void Lab(PartsSolid s, double size, double joint)
        {
            double h = size, r = h * .24, y = h * .42, plate = h * .008;
            Foot(s, h, joint, h * .2);
            Body(s.Upright(), new[] { Cut(h * .26, h * .26, h * .1, h * .04), Cut(h * .17, h * .2, h * .08, h * .3) }, new[] { PartBand.Skin(Black, plate, 2, 2) });
            PartsSolid module = s.In(DesignPlacement.MovedTo(V(0, y, 0)));
            Capsule(module, r, -h * .62, h * .62, PartBand.Skin(Grey, plate, 5), GoldBand, Graphite);
            PartsSolid dome = s.In(V(0, y + r * .75, 0), Up, -Front);   // the glass dome of the garden
            PartBand glass = PartBand.Lamps(BlueLight, Grey, h * .008, plate * .4);
            double g = r * 1.02;
            RoundBody(dome, 12, new[] { g * 1.1, 0, g * 1.1, g * .3, g, g * .32, g * .88, g * .75, g * .55, g * 1.1, g * .16, g * 1.25 }, new[] { PartBand.Plates(Graphite, plate), GoldBand, glass, glass, glass }, Graphite, WhiteLight);
            foreach (int x in BothWays)
            {
                s.Bar(V(x * r * .8, y, h * .3), V(x * h * .56, y + h * .04, h * .3), Up, h * .02, h * .02, Graphite);
                PartsSolid dish = s.In(V(x * h * .56, y + h * .04, h * .3), V(x * .5, .7, .5).Normalized(), Up);
                double d = h * .13;
                dish.Round(12, new[] { d * .2, -d * .2, d, d * .3, d * .94, d * .34, d * .14, -d * .1, d * .2, -d * .2 }, GraphiteBand, GoldBand, GreyBand, GreyBand);
                dish.Bar(V(0, 0, -d * .3), V(0, 0, d * .5), Up, d * .06, d * .06, Grey, .5);
                foreach (int z in s.Level == 2 ? new int[0] : BothWays) Light(s, V(x * r * .97, y, z * h * .12 - h * .08), Right * x, Up, h * .045, WarmLight);
            }
            s.Bar(V(0, y + r * .8, -h * .42), V(0, h * 1.12, -h * .46), Front, h * .012, h * .012, Grey, .4);
            s.BoxBlock(V(-h * .15, 0, -h * .18), V(h * .15, h * .3, h * .18));
            s.BoxBlock(V(-r * .7, y - r * .7, -h * .55), V(r * .7, y + r * .7, h * .55));
        }

        public static PartShape Tunnel(double length, double joint, int level)
        {
            var s = new PartsSolid(level);
            double half = length / 2.0, r = joint / 2.0, depth = Math.Min(r * .6, length * .12);
            s.PortsAtEnds("start", "end", half, r, depth);
            double from = half - Math.Max(depth, r * .5) * .8, room = r * .3;
            int folds = level == 2 ? 3 : Count(from - room, r * .34, 2, 24);
            foreach (int z in BothWays)   // folds like an accordion on both sides of a stiff ring
            {
                PartsSolid side = s.In(Vec3.Zero, Front * z, Up);
                var profile = new double[4 * folds + 2];
                for (int i = 0; i <= 2 * folds; i++) { profile[2 * i] = r * (i % 2 == 0 ? .78 : 1.0); profile[2 * i + 1] = room * .8 + (from - room * .8) * i / (2.0 * folds); }
                RoundBody(side, 12, profile, new[] { GreyBand, GraphiteBand });
            }
            RoundBody(s, 12, new[] { r * .9, -room * 1.1, r * 1.18, -room, r * 1.18, -room * .55, r * 1.12, -room * .5, r * 1.12, room * .5, r * 1.18, room * .55, r * 1.18, room, r * .9, room * 1.1 },
                      new[] { GreyBand, GoldBand, GreyBand, PartBand.Lamps(WarmLight, Black, r * .05, r * .015), GreyBand, GoldBand, GreyBand });
            foreach (int x in BothWays)
                foreach (int y in BothWays)   // the rails that hold it
                    s.Bar(V(x * r * .82, y * r * .82, -half + r * .25), V(x * r * .82, y * r * .82, half - r * .25), Up, r * .055, r * .055, Grey);
            s.RoundBlock(r * .9, -half, half);
            return s.Finish();
        }

        /// <summary>A leg to land on. It stands on a surface and reaches out along +Z.</summary>
        public static PartShape Leg(double size, int level)
        {
            var s = new PartsSolid(level);
            double h = size, w = size * .12, plate = h * .006;
            Vec3[] top = Cut(w * 1.5, w * 2, w * .6, h * .12);
            s.Loft(new[] { Cut(w * 1.7, w * 2.3, w * .7, 0), top }, new[] { PartBand.Plates(Graphite, plate) });
            s.Face(top, Black);
            Vec3 hip = V(0, w * .8, h * .08), knee = V(0, w * .1, h * .62), ankle = V(0, 0, h * .9);
            s.Beam(hip, knee, Right, w * .55, w * .5, w * .42, w * .4, PartBand.Plates(Grey, plate, 2), true);
            RoundBody(s.In(DesignPlacement.MovedTo(V(0, w * .1, h * .52))), 8, new[] { w * .5, 0, w * .62, h * .03, w * .62, h * .12, w * .5, h * .14 }, new[] { GreyBand, GoldBand, GreyBand });
            s.Bar(knee, ankle, Up, w * .24, w * .24, Grey);
            s.Bar(V(0, -w * 1.5, h * .1), V(0, -w * .25, h * .58), Right, w * .2, w * .2, Gold);   // the piston
            foreach (int x in BothWays)
            {
                Sheet(s, new[] { V(x * w * 1.5, -w * 1.6, h * .05), V(x * w * 1.5, w * 1.6, h * .05), V(x * w * 2.3, w * 1.2, h * .42), V(x * w * 2.3, -w * 1.2, h * .42) }, w * .16, PartBand.Plates(Graphite, plate), Gold);   // the doors of its bay
                if (level < 2) s.Bar(V(x * w * 1.2, 0, h * .1), V(x * w * .3, 0, h * .55), Up, w * .1, w * .1, Graphite);
            }
            Body(s, new[] { Cut(w * .6, w * .6, w * .3, h * .86), Cut(w * 1.8, w * 2, w * .8, h * .95), Cut(w * 1.8, w * 2, w * .8, h) }, new[] { GreyBand, PartBand.Flat(Graphite) }, Graphite, Black);
            return s.Finish();
        }
    }
}
