using System;
using static RelativisticTrader.Core.PartsKit;
using static RelativisticTrader.Core.PartsMaterials;
using static RelativisticTrader.Core.PartsPieces;
using static RelativisticTrader.Core.PartsShip;

namespace RelativisticTrader.Core
{
    /// <summary>The shapes of the engines. They push the ship along +Z, so they blow along -Z.</summary>
    internal static class PartsEngines
    {
        private static readonly PartBand BlueGlow = PartBand.Flat(BlueLight), WhiteGlow = PartBand.Flat(WhiteLight), FireGlow = PartBand.Flat(FireLight), RedGlow = PartBand.Flat(RedLight);

        /// <summary>Starts an engine behind a hull. In the axes that it gives, the engine runs back along +Z.</summary>
        private static PartsSolid Behind(PartsSolid s, double w, double l, out double ring)
        {
            ring = RingDepth(w, l);
            Bulkhead(s, "front", w, 0, 1, ring);
            return s.In(Vec3.Zero, -Front, Up);
        }

        /// <summary>The armoured piece between the hull and the engine.</summary>
        private static void Stern(PartsSolid t, double w, double ring, double to, double x, double y, string end = Black)
        {
            Body(t, new[] { Section(w, .96, ring * .9), Section(w, .9, ring + (to - ring) * .55), Hex(w * x, w * y, to) }, new[] { Skin(w, to), Skin(w, to, Graphite) }, Graphite, end);
        }

        private static void SternBlock(PartsSolid t, double w, double to) { t.BoxBlock(P(-w * .42, -w * .12, 0), P(w * .42, w * .12, to)); }

        // ---- Rockets ----

        public static void SingleBell(PartsSolid s, double w, double l)
        {
            double b, r = Math.Min(w * .47, l * .55);
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .3, .3, .17);
            RoundBody(t, 12, new[] { r * .55, l * .26, r * .55, l * .34, r * .4, l * .38 }, new[] { PartBand.Plates(Grey, w * .008), GreyBand });
            Bell(t, r, l * .34, l, BlueLight, 24);
            foreach (int x in BothWays)
            {
                Capsule(t.Moved(x * w * .33, 0, 0), w * .075, l * .12, l * .5, PartBand.Plates(Grey, w * .006, 2), GoldBand, Grey, 8);   // the pumps
                foreach (int y in s.Level == 2 ? new int[0] : BothWays) t.Bar(P(x * w * .25, y * w * .15, l * .26), P(x * r * .5, y * r * .42, l * .6), Up, w * .016, w * .016, Grey);
            }
            SternBlock(t, w, l * .3);
            t.RoundBlock(r * .8, l * .4, l);
        }

        public static void Trio(PartsSolid s, double w, double l)
        {
            double b, r = Math.Min(w * .225, l * .4);
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .34, .34, .2);
            for (int i = 0; i < 3; i++)
            {
                double a = Math.PI * (.5 + i * 2.0 / 3.0), x = Math.Cos(a) * w * .27, y = Math.Sin(a) * w * .25;
                PartsSolid one = t.Moved(x, y, 0);
                RoundBody(one, 12, new[] { r * .5, l * .12, r * .85, l * .2, r * .85, l * .4, r * .5, l * .46 }, new[] { GreyBand, PartBand.Plates(Graphite, w * .008), GoldBand });
                Bell(one, r, l * .42, l);
                t.BoxBlock(P(x - r * .6, y - r * .6, l * .2), P(x + r * .6, y + r * .6, l));
            }
            SternBlock(t, w, l * .34);
        }

        public static void Quad(PartsSolid s, double w, double l)
        {
            double b, r = Math.Min(w * .18, l * .4), plate = w * .01;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .4, .42, .24);
            foreach (int x in BothWays)
                foreach (int y in BothWays)   // every bell stands in a square shroud of its own
                {
                    PartsSolid one = t.Moved(x * w * .29, y * w * .235, 0);
                    Func<double, double, Vec3[]> box = (k, z) => Cut(r * 1.3 * k, r * 1.22 * k, r * .35 * k, z);
                    if (s.Level == 2) one.Loft(new[] { box(.7, l * .1), box(1, l * .22), box(1.06, l * .86), box(.9, l * .4) }, new[] { GreyBand, GraphiteBand, BlackBand });
                    else one.Loft(new[] { box(.7, l * .1), box(1, l * .22), box(1, l * .78), box(1.06, l * .8), box(1.06, l * .86), box(.96, l * .86), box(.9, l * .4) },
                             new[] { GreyBand, Around(PartBand.Plates(Graphite, plate, 3), PartBand.Plates(Graphite, plate, 3), PartBand.Plates(Black, plate, 3)), GreyBand, GoldBand, GreyBand, BlackBand });
                    one.Face(PartsSolid.Backwards(box(.7, l * .1)), Graphite);
                    one.Face(box(.9, l * .4), BlueLight);
                    Bell(one, r, l * .38, l, BlueLight, 12);
                    t.BoxBlock(P(x * w * .29 - r, y * w * .235 - r, l * .2), P(x * w * .29 + r, y * w * .235 + r, l * .95));
                }
            SternBlock(t, w, l * .4);
        }

        public static void Seven(PartsSolid s, double w, double l)
        {
            double b, r = Math.Min(w * .155, l * .4), big = w * .56;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .36, .4, .24);
            t.Round(24, new[] { big * .55, l * .16, big, l * .34, big, l * .5, big * 1.05, l * .51, big * 1.05, l * .58, big * .97, l * .58, big * .93, l * .42, big * .55, l * .42, big * .55, l * .16 },
                    PartBand.Plates(Graphite, w * .01), PartBand.Plates(Black, w * .01), GreyBand, GoldBand, GreyBand, BlackBand, RedGlow, BlackBand);
            RoundBody(t, 12, new[] { big * .6, l * .2, big * .6, l * .43 }, new[] { GraphiteBand });
            for (int i = 0; i < 7; i++)
            {
                double a = i * Math.PI / 3.0, far = i == 6 ? 0 : w * .355;
                Bell(t.Moved(Math.Cos(a) * far, Math.Sin(a) * far, 0), r, l * .4, i == 6 ? l : l * .92, BlueLight, 12);
            }
            SternBlock(t, w, l * .36);
            t.RoundBlock(big * .9, l * .3, l * .9);
        }

        public static void Aerospike(PartsSolid s, double w, double l)
        {
            double b, r = w * .5, plate = w * .01;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .3, .36, .22);
            t.Round(24, new[] { r * .5, l * .15, r * .9, l * .26, r, l * .28, r, l * .5, r * .94, l * .52, r * .9, l * .52, r * .84, l * .36, r * .5, l * .34, r * .5, l * .15 },
                    GreyBand, GoldBand, PartBand.Plates(Graphite, plate, 2), GreyBand, GoldBand, BlackBand, WhiteGlow, BlackBand);
            double[] profile = { r * .66, l * .33, r * .74, l * .46, r * .7, l * .56, r * .56, l * .68, r * .36, l * .82, r * .2, l * .92, r * .1, l };   // the spike, hottest where the gas comes out
            RoundBody(t, 12, profile, new[] { WhiteGlow, BlueGlow, PartBand.Plates(Grey, plate, 1, 2), PartBand.Plates(Graphite, plate, 1, 2), PartBand.Plates(Grey, plate), GoldBand }, Graphite, WhiteLight);
            SternBlock(t, w, l * .3);
            t.RoundBlock(r * .9, l * .28, l * .5);
            t.RoundBlock(r * .4, l * .5, l * .9);
        }

        public static void Wedge(PartsSolid s, double w, double l)
        {
            double b, x = w * .62, plate = w * .01;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .32, .44, .2);
            PartBand hot = PartBand.Lamps(BlueLight, Black, w * .012, plate * .4), warm = PartBand.Plates(Black, plate, 3, 8);
            hot.Across = s.Level == 0 ? 10 : 1;
            Body(t, new[] { Cut(x, w * .25, w * .08, l * .22), Cut(x, w * .25, w * .08, l * .42), Cut(x, w * .2, w * .07, l * .5), Cut(x, w * .03, w * .02, l) },
                 new[] { Around(PartBand.Plates(Graphite, plate), PartBand.Plates(Graphite, plate, 1, 8), GreyBand), hot, Around(PartBand.Plates(Graphite, plate, 2), warm, GreyBand) }, Graphite, WhiteLight);
            for (int i = 0; i < 8; i++)
                foreach (int y in s.Level == 2 ? new int[0] : BothWays)   // a row of small chambers above and below
                    RoundBody(t.Moved((i - 3.5) * w * .15, y * w * .27, 0), 8, new[] { w * .035, l * .2, w * .055, l * .24, w * .055, l * .4, w * .03, l * .46 }, new[] { GreyBand, GoldBand, GreyBand });
            foreach (int side in BothWays)
                Sheet(t, new[] { P(side * x, -w * .3, l * .22), P(side * x, w * .3, l * .22), P(side * x, w * .12, l * .9), P(side * x, -w * .12, l * .9) }, w * .035, PartBand.Plates(Graphite, plate), Gold);
            SternBlock(t, w, l * .3);
            t.BoxBlock(P(-x, -w * .2, l * .22), P(x, w * .2, l * .5));
            t.BoxBlock(P(-x, -w * .08, l * .5), P(x, w * .08, l * .95));
        }

        public static void Slits(PartsSolid s, double w, double l)
        {
            double b, plate = w * .01;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .55, .47, .2);
            foreach (int x in BothWays)
            {
                Func<double, double, double, Vec3[]> box = (k, h, z) => Cut(w * .23 * k, w * h, w * .03, z, x * w * .26);
                t.Loft(new[] { box(.9, .15, l * .3), box(1, .19, l * .5), box(1, .16, l * .72), box(1.02, .15, l * .74), box(1.02, .14, l * .78), box(.94, .115, l * .78), box(.86, .09, l * .5) },
                       new[] { GreyBand, Around(PartBand.Plates(Graphite, plate, 2), PartBand.Plates(Black, plate, 2, 3), GreyBand), GreyBand, GoldBand, GreyBand, FireGlow });
                t.Face(PartsSolid.Backwards(box(.9, .15, l * .3)), Graphite);
                t.Face(box(.86, .09, l * .5), FireLight);
                foreach (int y in BothWays)
                    for (int i = -1; i <= 1; i++)   // the flaps that steer the jet
                        Sheet(t, new[] { P(w * (x * .26 + i * .155 - .07), y * w * .145, l * .76), P(w * (x * .26 + i * .155 + .07), y * w * .145, l * .76), P(w * (x * .26 + i * .155 + .055), y * w * .105, l), P(w * (x * .26 + i * .155 - .055), y * w * .105, l) },
                              w * .022, PartBand.Plates(Grey, plate * .5, 2), Graphite);
            }
            foreach (int y in BothWays) Sheet(t, new[] { P(0, y * w * .1, l * .3), P(0, y * w * .42, l * .55), P(0, y * w * .42, l * .72), P(0, y * w * .1, l * .86) }, w * .03, PartBand.Plates(Graphite, plate), Gold);
            SternBlock(t, w, l * .5);
            t.BoxBlock(P(-w * .46, -w * .13, l * .5), P(w * .46, w * .13, l * .98));
        }

        public static void TankDrive(PartsSolid s, double w, double l)
        {
            double b, r = Math.Min(w * .215, l * .22);
            PartsSolid t = Behind(s, w, l, out b);
            Body(t, new[] { Section(w, .96, b * .9), Section(w, .6, l * .16) }, new[] { Skin(w, l * .16) });
            RoundBody(t, 8, new[] { w * .13, l * .1, w * .13, l * .63 }, new[] { PartBand.Plates(Graphite, w * .008, 5) });
            foreach (int x in BothWays)
                foreach (int y in BothWays)
                {
                    PartsSolid tank = t.Moved(x * w * .25, y * w * .22, 0);
                    Ball(tank, 12, r, l * .36, PartBand.Plates(White, w * .006), Gold);
                    if (s.Level == 2) continue;
                    Hoop(tank, 12, r, l * .36, r * .05, r * .09, GoldBand);
                    tank.Bar(P(0, 0, l * .36), P(-x * w * .2, -y * w * .17, l * .66), Up, w * .02, w * .02, Grey);
                }
            RoundBody(t, 12, new[] { w * .2, l * .58, w * .24, l * .6, w * .24, l * .65, w * .14, l * .68 }, new[] { GreyBand, PartBand.Plates(Graphite, w * .008), GreyBand });
            Bell(t, Math.Min(w * .3, l * .35), l * .62, l, FireLight, 16);
            SternBlock(t, w, l * .12);
            t.BoxBlock(P(-w * .4, -w * .37, l * .2), P(w * .4, w * .37, l * .55));
            t.RoundBlock(w * .2, l * .55, l);
        }

        // ---- Electric and stranger drives ----

        public static void IonGrid(PartsSolid s, double w, double l)
        {
            double b, r = w * .155, plate = w * .01, z = l * .86;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .42, .3, .18);
            Body(t, new[] { Cut(w * .34, w * .24, w * .08, l * .36), Cut(w * .58, w * .4, w * .08, l * .6), Cut(w * .58, w * .4, w * .08, z) }, new[] { GreyBand, PartBand.Plates(Graphite, plate, 1, 3) }, Graphite, Graphite);
            for (int x = -1; x <= 1; x++)
                foreach (int y in BothWays)
                {
                    PartsSolid grid = t.Moved(x * w * .37, y * w * .19, 0);
                    int sides = s.Level == 2 ? 8 : 12;
                    grid.Round(sides, new[] { r * 1.08, z - l * .02, r * 1.08, l, r * .94, l, r * .94, z + l * .02 }, GreyBand, GoldBand, GraphiteBand);
                    grid.Disc(sides, r * .94, z + l * .02, BlueGlow);
                    grid.Disc(sides, r * 1.08, z - l * .02, GraphiteBand, true);
                    for (int i = -2; i <= 2 && s.Level == 0; i++)   // the wires in front of the light
                    {
                        double at = i * r * .36, half = Math.Sqrt(r * r * .86 - at * at) * .97;
                        grid.Bar(P(at, -half, z + l * .08), P(at, half, z + l * .08), Front, r * .03, l * .008, Black);
                        grid.Bar(P(-half, at, z + l * .1), P(half, at, z + l * .1), Front, r * .03, l * .008, Black);
                    }
                }
            foreach (int x in BothWays) Light(t, P(x * w * .185, 0, z), Front, Up, w * .03, WhiteLight);
            SternBlock(t, w, l * .4);
            t.BoxBlock(P(-w * .55, -w * .36, l * .6), P(w * .55, w * .36, l * .97));
        }

        public static void PlasmaRing(PartsSolid s, double w, double l)
        {
            double b, r = w * .6, plate = w * .01;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .5, .3, .2);
            // A wide ring with a deep channel in it, and the plasma glows at the bottom of that.
            t.Round(24, new[] { r * .52, l * .42, r * .9, l * .42, r, l * .5, r, l * .88, r * .94, l, r * .86, l, r * .84, l * .62, r * .64, l * .62, r * .62, l * .94, r * .52, l * .94, r * .52, l * .42 },
                    GraphiteBand, GreyBand, PartBand.Plates(Graphite, plate, 2), GoldBand, GreyBand, BlueGlow, WhiteGlow, BlueGlow, GoldBand, PartBand.Plates(Black, plate));
            for (int i = 0; i < 8 && s.Level < 2; i++)   // the magnets on the outside
                t.Turned((i + .5) / 8.0).Beam(P(r * 1.02, 0, l * .46), P(r * 1.02, 0, l * .92), Right, w * .05, w * .035, w * .05, w * .035, PartBand.Plates(Grey, plate * .6, 3), true);
            for (int i = 0; i < 4; i++) t.Turned((i + .5) / 4.0).Bar(P(w * .1, 0, l * .7), P(r * .56, 0, l * .7), Front, w * .03, l * .06, Graphite);
            RoundBody(t, 12, new[] { w * .13, l * .4, w * .13, l * .8, w * .09, l * .86, w * .09, l * .95, w * .04, l }, new[] { PartBand.Plates(Graphite, plate, 2), GoldBand, GreyBand, GreyBand }, Graphite, WhiteLight);
            SternBlock(t, w, l * .5);
            t.RingBlock(8, r * .55, r, l * .45, l * .95);
        }

        public static void Torch(PartsSolid s, double w, double l)
        {
            double b, r = w * .27, plate = w * .01, from = l * .2, to = l * .86;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .2, .34, .22);
            int coils = PartsPieces.Count(to - from, w * .2, 3, 12);
            double pitch = (to - from) / coils;
            for (int i = 0; i < coils; i += s.Level == 2 ? 2 : 1)   // the magnets that hold the plasma together
            {
                double z = from + pitch * (i + .5), big = r * (1 + .25 * i / coils);
                Hoop(t, 16, big, z, w * .045, pitch * .26, i % 2 == 0 ? PartBand.Plates(Graphite, plate) : GoldBand);
                if (s.Level < 2) Hoop(t, 12, big * .66, z, w * .015, pitch * .1, GreyBand);
            }
            RoundBody(t, 8, new[] { w * .05, from * .9, w * .09, from + pitch, w * .07, (from + to) / 2, w * .1, to, w * .05, l * .98 }, new[] { WhiteGlow, BlueGlow, BlueGlow, WhiteGlow }, BlueLight, WhiteLight);
            for (int i = 0; i < 4; i++)
            {
                PartsSolid rail = t.Turned((i + .5) / 4.0);
                rail.Bar(P(r * 1.02, 0, from * .7), P(r * 1.4, 0, to), Right, w * .025, w * .03, Grey);
            }
            t.Round(16, new[] { r * 1.15, to - l * .02, r * 1.5, to, r * 1.75, l, r * 1.62, l, r * 1.2, to + l * .03, r * 1.15, to - l * .02 }, GreyBand, PartBand.Plates(Graphite, plate), GoldBand, BlueGlow, GreyBand);
            SternBlock(t, w, l * .2);
            t.RoundBlock(r, from, l);
        }

        public static void Mirror(PartsSolid s, double w, double l)
        {
            double b, r = w * .95, plate = w * .008;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .24, .3, .2);
            // The dish throws the light of the lamp straight back.
            t.Round(24, new[] { r * .12, l * .16, r * .55, l * .28, r * .85, l * .46, r, l * .64, r * 1.02, l * .68, r * .97, l * .69, r * .93, l * .64, r * .8, l * .5, r * .52, l * .35, r * .2, l * .27, r * .12, l * .16 },
                    PartBand.Plates(Graphite, plate), PartBand.Plates(Black, plate, 1, 1), PartBand.Plates(Graphite, plate), GoldBand, GoldBand, WhiteGlow, PartBand.Plates(White, plate), PartBand.Plates(White, plate), PartBand.Plates(Grey, plate), GreyBand);
            RoundBody(t, 12, new[] { r * .22, l * .2, r * .22, l * .33, r * .12, l * .37, r * .07, l * .6 }, new[] { GoldBand, GoldBand, PartBand.Flat(BlueLight) }, Graphite, WhiteLight);
            Ball(t, 8, r * .15, l * .72, WhiteGlow, WhiteLight);
            Hoop(t, 8, r * .2, l * .72, r * .03, l * .03, GoldBand);
            for (int i = 0; i < 4; i++) t.Turned((i + .5) / 4.0).Bar(P(r * .9, 0, l * .62), P(r * .12, 0, l * .9), Front, r * .018, r * .025, Grey);
            RoundBody(t, 8, new[] { r * .15, l * .85, r * .17, l * .88, r * .17, l * .95, r * .08, l }, new[] { GreyBand, PartBand.Plates(Graphite, plate), GreyBand }, BlueLight, Grey);
            SternBlock(t, w, l * .24);
            t.RoundBlock(r * .55, l * .28, l * .5);
            t.RoundBlock(r * .95, l * .5, l * .68);
        }

        public static void RamScoop(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), r = w * 1.15, plate = w * .01;   // it goes on the front of a ship and swallows the gas between the stars
            Bulkhead(s, "back", w, 0, -1, b);
            Stern(s, w, b, l * .26, .26, .2);
            s.Round(24, new[] { r * .16, l * .14, r * .22, l * .28, r * .52, l * .56, r * .55, l * .57, r * .55, l * .61, r * .49, l * .61, r * .18, l * .34, r * .16, l * .14 },
                    PartBand.Plates(Graphite, plate), PartBand.Plates(Black, plate, 2), GoldBand, GoldBand, GreyBand, PartBand.Plates(Graphite, plate, 2), BlueGlow);
            RoundBody(s, 8, new[] { w * .13, l * .2, w * .1, l * .42, w * .02, l * .6 }, new[] { BlueGlow, WhiteGlow }, Graphite, WhiteLight);
            int arms = s.Level == 2 ? 6 : 12;
            for (int i = 0; i < arms; i++)
            {
                PartsSolid arm = s.Turned((double)i / arms);
                arm.Bar(P(r * .5, 0, l * .56), P(r * 1.01, 0, l * .98), Front, w * .014, w * .03, i % 3 == 0 ? Gold : Grey);
            }
            Hoop(s, 24, r * .78, l * .79, w * .025, l * .012, GraphiteBand);
            s.Torus(24, r, w * .05, l * .03, 8, i => i == 4 ? BlueGlow : i % 4 == 0 ? PartBand.Plates(Graphite, plate) : GreyBand, l * .97);
            SternBlock(s, w, l * .26);
            s.RingBlock(8, r * .9, r, l * .9, l);
            s.RoundBlock(r * .3, l * .2, l * .5);
        }

        public static void Reactor(PartsSolid s, double w, double l)
        {
            double b, r = Math.Min(w * .27, l * .17), z = l * .5, plate = w * .01;
            PartsSolid t = Behind(s, w, l, out b);
            Body(t, new[] { Section(w, .96, b * .9), Section(w, .7, l * .14) }, new[] { Skin(w, l * .14) });
            // The shield keeps the rays of the reactor away from the crew.
            t.Round(16, new[] { w * .2, l * .15, w * .56, l * .17, w * .58, l * .18, w * .58, l * .21, w * .54, l * .22, w * .54, l * .25, w * .46, l * .27, w * .2, l * .27, w * .2, l * .15 },
                    PartBand.Plates(Graphite, plate), GreyBand, GoldBand, GreyBand, PartBand.Plates(Grey, plate), GreyBand, PartBand.Plates(Black, plate), GraphiteBand);
            RoundBody(t, 8, new[] { w * .22, l * .13, w * .22, l * .28 }, new[] { GraphiteBand });
            Ball(t, 12, r, z, PartBand.Lamps(YellowLight, Graphite, r * .035, r * .02), YellowLight);
            Hoop(t, 12, r, z, r * .07, r * .09, GreyBand);
            int bars = s.Level == 2 ? 4 : 6;
            for (int i = 0; i < bars; i++)   // the open cage round it
            {
                PartsSolid bar = t.Turned((i + .5) / bars);
                bar.Bar(P(w * .42, 0, l * .25), P(w * .42, 0, z + r * .9), Right, w * .014, w * .02, Grey);
                bar.Bar(P(w * .42, 0, z + r * .88), P(w * .12, 0, l * .75), Right, w * .014, w * .02, Grey);
            }
            Hoop(t, 16, w * .42, z + r * .88, w * .02, l * .012, GoldBand);
            foreach (int x in BothWays)
            {
                Sheet(t, new[] { P(x * w * .44, 0, l * .34), P(x * w * .86, 0, l * .34), P(x * w * .86, 0, l * .62), P(x * w * .44, 0, l * .62) }, w * .02, PartBand.Plates(RedLight, plate * .6, 5), Graphite);
                t.Bar(P(x * w * .87, 0, l * .32), P(x * w * .87, 0, l * .64), Up, w * .025, w * .025, Grey);
                t.Bar(P(x * r * .9, 0, l * .34), P(x * w * .88, 0, l * .34), Up, w * .02, w * .02, Grey);
            }
            RoundBody(t, 12, new[] { w * .16, l * .68, w * .19, l * .7, w * .19, l * .75, w * .12, l * .78 }, new[] { GreyBand, PartBand.Plates(Graphite, plate), GreyBand });
            Bell(t, Math.Min(w * .24, l * .3), l * .74, l, FireLight, 12);
            SternBlock(t, w, l * .14);
            t.RoundBlock(w * .5, l * .16, l * .26);
            t.RoundBlock(w * .3, l * .3, l);
        }

        public static void Pulse(PartsSolid s, double w, double l)
        {
            double b, r = w * .78, plate = w * .012;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .24, .44, .25);
            for (int i = 0; i < 6; i++)   // the shock absorbers
            {
                double a = (i + .5) * Math.PI / 3.0;
                PartsSolid one = t.Moved(Math.Cos(a) * w * .3, Math.Sin(a) * w * .17, 0);
                if (s.Level == 2) RoundBody(one, 4, new[] { w * .08, l * .18, w * .06, l * .8 }, new[] { GreyBand });
                else RoundBody(one, 8, new[] { w * .07, l * .18, w * .07, l * .48, w * .08, l * .49, w * .08, l * .54, w * .045, l * .55, w * .045, l * .8 }, new[] { PartBand.Plates(Graphite, plate * .5, 2), GreyBand, GoldBand, GreyBand, GreyBand });
            }
            RoundBody(t, 8, new[] { w * .1, l * .2, w * .1, l * .8 }, new[] { PartBand.Plates(Black, plate * .5, 5) });
            t.Round(24, new[] { r * .3, l * .74, r * .9, l * .78, r, l * .81, r, l * .88, r * .95, l * .92, r * .72, l * .96, r * .7, l * .95, r * .64, l * .955, r * .62, l * .975, r * .3, l, r * .3, l * .74 },
                    PartBand.Plates(Graphite, plate), GreyBand, PartBand.Plates(Gold, plate), GreyBand, PartBand.Plates(Grey, plate), GraphiteBand, RedGlow, GraphiteBand, PartBand.Plates(Black, plate), GraphiteBand);
            RoundBody(t, 12, new[] { r * .34, l * .76, r * .34, l * .985, r * .26, l * 1.005 }, new[] { GraphiteBand, GoldBand }, Graphite, FireLight);
            SternBlock(t, w, l * .24);
            t.BoxBlock(P(-w * .3, -w * .2, l * .24), P(w * .3, w * .2, l * .76));
            t.RoundBlock(r * .95, l * .78, l * .95);
        }

        public static void Petals(PartsSolid s, double w, double l)
        {
            double b, plate = w * .01;
            PartsSolid t = Behind(s, w, l, out b);
            Stern(t, w, b, l * .24, .32, .22);
            RoundBody(t, 12, new[] { w * .26, l * .2, w * .3, l * .24, w * .3, l * .34, w * .2, l * .4 }, new[] { GreyBand, PartBand.Plates(Graphite, plate), GoldBand }, Graphite, BlueLight);
            RoundBody(t, 8, new[] { w * .12, l * .38, w * .09, l * .55, w * .03, l * .8 }, new[] { WhiteGlow, BlueGlow }, Graphite, WhiteLight);
            for (int i = 0; i < 8; i++)   // horns that open like a flower and lead the hot gas with their magnets
            {
                PartsSolid petal = t.Turned((i + .5) / 8.0);
                Vec3[] path = { P(w * .24, 0, l * .28), P(w * .46, 0, l * .46), P(w * .56, 0, l * .72), P(w * .74, 0, l * .98) };
                if (s.Level == 2) { petal.Bar(path[0], path[2], P(0, 1, 0), w * .035, w * .12, Graphite); petal.Bar(path[2] - (path[3] - path[2]) * .05, path[3], P(0, 1, 0), w * .03, w * .13, Gold, .5); }
                for (int k = 0; k < 3 && s.Level < 2; k++)
                {
                    double[] broad = { .1, .155, .16, .07 };
                    petal.Beam(path[k], path[k + 1], P(0, 1, 0), w * .03, w * broad[k], w * (k == 2 ? .015 : .03), w * broad[k + 1], k == 2 ? PartBand.Plates(Gold, plate * .6, 2) : PartBand.Plates(Graphite, plate * .6, 2), true);
                }
                if (s.Level < 2) Light(petal, path[3], (path[3] - path[2]).Normalized(), P(0, 1, 0), w * .03, BlueLight);
            }
            Hoop(t, 16, w * .5, l * .57, w * .02, l * .025, GreyBand);
            SternBlock(t, w, l * .24);
            t.RoundBlock(w * .3, l * .2, l * .4);
            t.RoundBlock(w * .5, l * .4, l * .9);
        }

        /// <summary>A piece of hull with engines all round it, so that more hull can go on behind.</summary>
        public static void RingDrive(PartsSolid s, double w, double l)
        {
            double b = RingDepth(w, l), half = l / 2.0, r = w * .78, plate = w * .01, deep = w * .115;
            Ends(s, w, l);
            Body(s, new[] { Section(w, .88, -half + b * .9), Section(w, .88, half - b * .9) }, new[] { Skin(w, l) });
            PartsSolid t = s.In(Vec3.Zero, -Front, Up);
            t.Round(24, new[] { r - deep, -l * .2, r - deep * .5, -l * .32, r + deep * .5, -l * .32, r + deep, -l * .2, r + deep, l * .14, r + deep * 1.08, l * .15, r + deep * 1.08, l * .2, r - deep * 1.08, l * .2, r - deep * 1.08, l * .15, r - deep, l * .14, r - deep, -l * .2 },
                    GreyBand, WhiteGlow, GreyBand, PartBand.Plates(Graphite, plate, 2), GreyBand, GoldBand, GraphiteBand, GoldBand, GreyBand, PartBand.Plates(Black, plate));
            for (int i = 0; i < 12; i++)
            {
                double a = (i + .5) * Math.PI / 6.0;
                PartsSolid one = t.Moved(Math.Cos(a) * r, Math.Sin(a) * r, 0);
                if (s.Level == 2) { one.Round(4, new[] { deep * .5, l * .18, deep * .9, l * .42, deep * .5, l * .25 }, GraphiteBand, BlueGlow); one.Disc(4, deep * .5, l * .25, WhiteGlow); one.Disc(4, deep * .5, l * .18, GraphiteBand, true); }
                else Bell(one, Math.Min(deep * 1.1, l * .3), l * .14, l * .42, BlueLight, 8);
            }
            for (int i = 0; i < 4; i++) t.Turned((i + .5) / 4.0).Beam(P(w * .15, 0, -l * .05), P(r, 0, -l * .05), Front, w * .05, l * .14, w * .04, l * .1, PartBand.Plates(Grey, plate, 2), true);
            s.BoxBlock(P(-w * .4, -w * .12, -half), P(w * .4, w * .12, half));
            t.RingBlock(8, r - deep, r + deep, -l * .3, l * .38);
        }

        // ---- What hangs on the side or stands on its own ----

        public static void Nacelle(PartsSolid part, double span, double length, double joint)
        {
            double root, plate = length * .004, r = Math.Min(length * .12, span * .3), c = length * .4;
            PartsSolid s = Root(part, span, c, joint, out root);
            double at = span - r, back = length * .16;
            PartBand skin = FoilSkin(c * .16, plate, 2);
            Body(s, new[] { Foil(c, c * .16, 0, 0, root), Foil(c * .72, c * .1152, back * .8, 0, at) }, new[] { skin });
            PartsSolid pod = s.In(P(back, 0, at), P(1, 0, 0), P(0, 1, 0));   // it runs back along +Z
            double h = length / 2.0;
            RoundBody(pod, 12, new[] { r * .3, -h, r * .7, -h * .94, r * .95, -h * .82, r * 1.06, -h * .8, r * 1.06, -h * .7, r, -h * .68, r, h * .42, r * .86, h * .5, r * .86, h * .62 },
                      new[] { RedGlow, RedGlow, GreyBand, GoldBand, GreyBand, PartBand.Skin(Graphite, plate, 6), GreyBand, PartBand.Plates(Black, plate) }, RedLight, Black);
            foreach (int x in BothWays)
            {
                pod.Beam(P(x * r * .98, 0, -h * .55), P(x * r * .98, 0, h * .35), P(x, 0, 0), r * .22, r * .08, r * .22, r * .08, BlueGlow, true);
                Sheet(pod, new[] { P(0, x * r * .9, -h * .1), P(0, x * r * 1.5, h * .3), P(0, x * r * 1.5, h * .52), P(0, x * r * .8, h * .5) }, r * .1, PartBand.Plates(Graphite, plate), Gold);
            }
            Bell(pod, r * .95, h * .52, h, BlueLight, 12);
            s.BoxBlock(P(-c * .2, -c * .05, root), P(c * .35, c * .05, at));
            s.BoxBlock(P(back - h * .9, -r * .8, at - r * .8), P(back + h, r * .8, at + r * .8));
        }

        public static void Boosters(PartsSolid part, double span, double length, double joint)
        {
            double root, plate = length * .004, r = Math.Min(length * .1, span * .28), c = length * .3;
            PartsSolid s = Root(part, span, c, joint, out root);
            double at = span - r * 1.05, h = length / 2.0;
            foreach (int z in BothWays) s.Beam(P(z * c * .5, 0, root * .8), P(z * c * .5, 0, at), P(0, 1, 0), c * .06, r * .5, c * .06, r * .35, PartBand.Plates(Graphite, plate, 2), true);
            Body(s, new[] { Cut(c * .6, r * .55, r * .2, root * .95), Cut(c * .55, r * .5, r * .2, root + r * .3) }, new[] { GreyBand });
            foreach (int y in BothWays)
            {
                PartsSolid one = s.In(P(0, y * r * 1.12, at), P(1, 0, 0), P(0, 1, 0));
                RoundBody(one, 12, new[] { r * .08, -h * 1.1, r * .5, -h * .94, r * .85, -h * .8, r, -h * .66, r, -h * .6, r, -h * .55, r, h * .4, r, h * .5, r * 1.1, h * .62, r * 1.1, h * .7 },
                          new[] { RedGlow, PartBand.Flat(White), PartBand.Flat(White), GraphiteBand, GoldBand, PartBand.Skin(White, plate, 4), GoldBand, GraphiteBand, PartBand.Plates(Graphite, plate) }, RedLight, Black);
                Bell(one, r * .85, h * .62, h, FireLight, 12);
                Sheet(one, new[] { P(0, y * r * .95, h * .25), P(0, y * r * 2, h * .6), P(0, y * r * 2, h * .78), P(0, y * r * 1.05, h * .68) }, r * .12, PartBand.Plates(Graphite, plate), Gold);
                s.BoxBlock(P(-h * .9, y * r * 1.12 - r * .7, at - r * .7), P(h, y * r * 1.12 + r * .7, at + r * .7));
            }
            s.BoxBlock(P(-c * .5, -r * .4, root), P(c * .5, r * .4, at));
        }

        public static PartShape Sail(double size, double joint, int level)
        {
            var s = new PartsSolid(level);
            double h = size, mid = h * .56, a = h * .42, plate = h * .0025;
            s.In(Vec3.Zero, -Up, Front).Port("base", Math.Min(joint / 2.0, h * .06), h * .02);
            Body(s.Upright(), new[] { Cut(h * .035, h * .035, h * .012, h * .01), Cut(h * .018, h * .018, h * .006, h * .12), Cut(h * .014, h * .014, h * .005, mid) }, new[] { PartBand.Plates(Graphite, plate, 2), PartBand.Plates(Grey, plate, 5) });
            RoundBody(s.In(DesignPlacement.MovedTo(P(0, mid, 0))), 12, new[] { h * .03, -h * .07, h * .045, -h * .05, h * .045, h * .02, h * .03, h * .03, h * .015, h * .09 }, new[] { GreyBand, PartBand.Plates(Graphite, plate), GoldBand, GreyBand }, BlueLight, WhiteLight);
            PartsSolid sail = s.In(DesignPlacement.MovedTo(P(0, mid, 0)));
            for (int i = 0; i < 4; i++)
            {
                PartsSolid boom = sail.Turned((i + .5) / 4.0);
                boom.Bar(P(h * .03, 0, 0), P(a * Math.Sqrt(2.0), 0, -h * .06), Front, h * .006, h * .009, Grey, .5);
                PartsSolid cloth = sail.Turned(i / 4.0);   // one quarter: thin silver cloth in strips, blown a little to the front
                for (int k = 0; k < 3; k++)
                {
                    double from = a * (.16 + .28 * k), to = a * (.16 + .28 * (k + .94)), slope = h * .06 / a;
                    Func<double, double, Vec3> at = (x, y) => P(x, y * (x - a * .035), -x * slope + h * .004);
                    Sheet(cloth, new[] { at(from, -1), at(to, -1), at(to, 1), at(from, 1) }, h * .003, PartBand.Plates(k == 2 ? Gold : White, plate, 4 - k, 1), Grey);
                }
            }
            s.BoxBlock(P(-h * .02, 0, -h * .02), P(h * .02, mid, h * .02));
            s.BoxBlock(P(-a, mid - a, -h * .05), P(a, mid + a, h * .01));
            return s.Finish();
        }

        /// <summary>One rocket in a fork that can turn it. It stands on a surface and blows along +Z.</summary>
        public static PartShape Gimbal(double size, int level)
        {
            var s = new PartsSolid(level);
            double h = size, plate = h * .01;
            Vec3[] top = Cut(h * .3, h * .3, h * .1, h * .12);
            s.Loft(new[] { Cut(h * .36, h * .36, h * .12, 0), top }, new[] { PartBand.Plates(Graphite, plate) });
            s.Face(top, Black);
            RoundBody(s, 12, new[] { h * .2, h * .1, h * .22, h * .16, h * .22, h * .22, h * .16, h * .24 }, new[] { GreyBand, GoldBand, GreyBand });
            foreach (int x in BothWays)
            {
                s.Beam(P(x * h * .3, 0, h * .06), P(x * h * .3, 0, h * .46), P(0, 1, 0), h * .035, h * .09, h * .035, h * .07, PartBand.Plates(Grey, plate * .5, 2), true);
                RoundBody(s.In(P(x * h * .24, 0, h * .42), P(x, 0, 0), P(0, 1, 0)), 8, new[] { h * .07, 0, h * .07, h * .12 }, new[] { GoldBand }, Graphite, Grey);
            }
            Ball(s, 12, h * .17, h * .42, PartBand.Plates(Graphite, plate), Grey);
            s.Bar(P(-h * .28, 0, h * .42), P(h * .28, 0, h * .42), P(0, 1, 0), h * .03, h * .03, Grey);
            Bell(s, h * .33, h * .44, h, BlueLight, 16);
            return s.Finish();
        }
    }
}
