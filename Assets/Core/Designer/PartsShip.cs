using System;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The shapes of the parts for ships. The nose points along +Z. Hull parts share one cross-section, wide and low with long
    /// slanted armour, so that they run on into each other.
    /// </summary>
    internal static class PartsShip
    {
        private static readonly Vec3 Right = new Vec3(1, 0, 0), Up = new Vec3(0, 1, 0), Front = new Vec3(0, 0, 1);

        // The cross-section, in widths of the hull: how far the sides, the roof and the slanted sides are from the middle.
        private const double Side = .5, Roof = .27, Armour = .3279, Slant = Math.PI / 3.0;
        private const double EndScale = .93, EndLength = .035;

        private static Vec3[] Section(double w, double side, double roof, double armour, double z) { return PartsOutline.Slanted(w * side, w * roof, w * armour, z, Slant); }

        private static Vec3[] Section(double w, double scale, double z) { return Section(w, Side * scale, Roof * scale, Armour * scale, z); }

        /// <summary>Closes off a hull at an end that another hull part can go on. way is 1 at the front and -1 at the back.</summary>
        private static void End(PartsSolid s, string name, double w, double z, int way)
        {
            PartsSolid end = s.In(new Vec3(0, 0, z), new Vec3(0, 0, way), Up);
            end.Face(Section(w, EndScale, 0), Graphite, PartFaceRole.Surface, -1, name);
            end.Socket(name, w / 2.0, SocketKind.Hull);
        }

        /// <summary>The armour of a hull: big plates on the slanted sides, and a light line in the narrow ones.</summary>
        private static PartBand Skin(double w, double length, string slanted = Black)
        {
            double plate = w * .012;
            int along = (int)Math.Max(1.0, Math.Round(length / (w * .42)));
            PartBand roof = PartBand.Plates(Graphite, plate, along), armour = PartBand.Plates(slanted, plate, along, 2), side = PartBand.Lamps(WhiteLight, Graphite, w * .062, w * .004);
            return new PartBand { BySide = i => i % 2 == 1 ? armour : i % 4 == 0 ? side : roof };
        }

        public static PartShape Hull(double w, double length, int level)
        {
            double half = length / 2.0, lip = w * EndLength, rib = w * .07;
            var s = new PartsSolid(level);
            End(s, "front", w, half, 1);
            End(s, "back", w, -half, -1);
            PartBand slope = PartBand.Flat(Graphite), skin = Skin(w, half - lip - rib), gold = PartBand.Flat(Gold);
            s.Loft(new[] { Section(w, EndScale, -half), Section(w, 1, -half + lip), Section(w, 1, -rib), Section(w, 1.05, -rib * .6), Section(w, 1.05, rib * .6), Section(w, 1, rib), Section(w, 1, half - lip), Section(w, EndScale, half) },
                   new[] { slope, skin, gold, PartBand.Plates(Grey, w * .008), gold, skin, slope });
            double port = w * .085, deep = w * .05;
            foreach ((string name, Vec3 outward, double reach) in new[] { ("right", Right, Side), ("left", -Right, Side), ("top", Up, Roof), ("bottom", -Up, Roof) })
                s.In(outward * (w * reach * 1.05 + deep), outward, Front).Port(name, port, deep * 1.8);
            Galleries(s, w, rib + w * .06, half - lip - w * .06);
            Blocks(s, w, -half, half);
            return s.Finish();
        }

        /// <summary>Rows of windows on every slanted side, in front of the rib and behind it.</summary>
        private static void Galleries(PartsSolid s, double w, double from, double to)
        {
            if (to - from < w * .2) return;   // a short hull has no room for them
            int panes = (int)Math.Max(2.0, Math.Round((to - from) / (w * .09)));
            PartBand wall = PartBand.Flat(Graphite), glass = PartBand.Lamps(WarmLight, Black, w * .012, w * .003, panes);
            var band = new PartBand { Material = Graphite, BySide = side => side == 2 ? glass : wall };
            foreach (int x in new[] { -1, 1 })
                foreach (int y in new[] { -1, 1 })
                    foreach (int end in new[] { -1, 1 })
                    {
                        var outward = new Vec3(Math.Cos(Slant) * x, Math.Sin(Slant) * y, 0);
                        Vec3 at = outward * (w * (Armour + .012));
                        s.Beam(at + Front * (end * from), at + Front * (end * to), outward, w * .045, w * .022, w * .045, w * .022, band, true);
                    }
        }

        private static void Blocks(PartsSolid s, double w, double back, double front)
        {
            s.BoxBlock(new Vec3(-w * .5, -w * .1, back), new Vec3(w * .5, w * .1, front));
            s.BoxBlock(new Vec3(-w * .2, -w * .27, back), new Vec3(w * .2, w * .27, front));
        }

        public static PartShape Nose(double w, double length, int level)
        {
            double lip = w * EndLength, l = length;
            var s = new PartsSolid(level);
            End(s, "back", w, 0, -1);
            PartBand gold = PartBand.Flat(Gold);
            Vec3[] tip = Section(w, .13, .05, .077, l);
            s.Loft(new[] { Section(w, EndScale, 0), Section(w, 1, lip), Section(w, .47, .25, .3055, l * .34), Section(w, .455, .235, .291, l * .36),
                           Section(w, .30, .155, .191, l * .74), Section(w, .285, .142, .178, l * .755), tip },
                   new[] { PartBand.Flat(Graphite), Skin(w, l * .34), gold, Skin(w, l * .38, Graphite), gold, Skin(w, l * .4) });
            s.Face(tip, Grey);
            PartBand blade = PartBand.Alternate(PartBand.Plates(Grey, w * .004, 3), PartBand.Flat(Graphite));
            blade.Material = Grey;
            foreach (int x in new[] { -1, 1 })   // two long sensor blades beside the tip
                s.Beam(new Vec3(x * w * .33, 0, l * .58), new Vec3(x * w * .17, 0, l * 1.12), Up, w * .035, w * .05, w * .012, w * .012, blade, true);
            s.BoxBlock(new Vec3(-w * .46, -w * .1, 0), new Vec3(w * .46, w * .1, l * .4));
            s.BoxBlock(new Vec3(-w * .26, -w * .12, 0), new Vec3(w * .26, w * .12, l * .8));
            return s.Finish();
        }

        public static PartShape Engine(double w, double length, int level)
        {
            double lip = w * EndLength, l = length, body = -l * .58, rib = w * .05;
            var s = new PartsSolid(level);
            End(s, "front", w, 0, 1);
            PartBand slope = PartBand.Flat(Grey);
            Vec3[] back = Section(w, .9, body - rib * 2.6);
            s.Loft(new[] { back, Section(w, 1.04, body - rib * 1.4), Section(w, 1.04, body), Section(w, 1, body + rib), Section(w, 1, -lip), Section(w, EndScale, 0) },
                   new[] { slope, PartBand.Plates(Gold, w * .006), slope, Skin(w, -body, Graphite), PartBand.Flat(Graphite) });
            s.Face(PartsSolid.Backwards(back), Black);
            double z = body - rib * 2.4, reach = l + z;
            foreach (int x in new[] { -1, 1 }) Nozzle(s.In(new Vec3(x * w * .225, 0, z), -Front, Up), w * .17, reach);
            foreach (int y in level == 2 ? new int[0] : new[] { -1, 1 }) Nozzle(s.In(new Vec3(0, y * w * .15, z), -Front, Up), w * .065, reach * .55);
            Blocks(s, w, body - rib * 2, 0);
            s.BoxBlock(new Vec3(-w * .36, -w * .14, -l), new Vec3(w * .36, w * .14, body));
            return s.Finish();
        }

        /// <summary>A bell that opens along +Z, with the glow of the drive inside.</summary>
        private static void Nozzle(PartsSolid s, double r, double l)
        {
            PartBand grey = PartBand.Flat(Grey);
            s.Round(s.Level == 2 ? 8 : 16, new[] { r * .72, -r * .1, r * .72, l * .25, r * .8, l * .28, r * .8, l * .36, r * .74, l * .4, r, l * .95, r * .97, l, r * .88, l, r * .72, l * .6 },
                    PartBand.Flat(Graphite), grey, PartBand.Flat(Gold), grey, PartBand.Plates(Black, r * .03, 2), grey, grey, PartBand.Plates(Graphite, r * .03));
            s.Round(8, new[] { r * .8, l * .58, r * .34, l * .66 }, PartBand.Flat(BlueLight));
            s.Face(PartsOutline.Regular(8, r * .34, l * .66), WhiteLight);
        }

        public static PartShape Bridge(double size, double joint, int level)
        {
            double w = size, plate = w * .012;
            var s = new PartsSolid(level);
            s.In(Vec3.Zero, -Up, Front).Port("base", Math.Min(joint / 2.0, w * .25), w * .05);
            PartsSolid u = s.Upright();
            Func<double, double, double, double, Vec3[]> ring = (x, y, cut, z) => PartsOutline.CutBox(w * x, w * y, w * cut, w * z);
            PartBand armour = PartBand.Plates(Black, plate), deck = PartBand.Plates(Graphite, plate, 1, 2), ledge = PartBand.Flat(Grey);
            Vec3[] foot = ring(.34, .42, .16, .03), roof = ring(.40, .22, .12, .86);
            u.Loft(new[] { foot, ring(.42, .52, .2, .09), ring(.42, .52, .2, .15), ring(.30, .38, .14, .30), ring(.28, .36, .13, .31), ring(.28, .36, .13, .34), ring(.26, .34, .12, .35), ring(.19, .24, .08, .54),
                           ring(.46, .28, .14, .62), ring(.5, .32, .16, .64), ring(.5, .32, .16, .68), ring(.47, .29, .15, .69), ring(.44, .26, .14, .78), ring(.47, .29, .15, .79), ring(.47, .29, .15, .83), roof },
                   new[] { ledge, deck, armour, ledge, PartBand.Flat(WhiteLight), ledge, armour, armour, ledge, PartBand.Flat(Gold), ledge,
                           PartBand.Lamps(WarmLight, Black, w * .012, plate * .6), ledge, deck, armour });
            u.Face(PartsSolid.Backwards(foot), Graphite);
            u.Plate(roof, Graphite, plate, plate);
            foreach (int x in new[] { -1, 1 })
            {
                s.Beam(new Vec3(x * w * .28, w * .84, -w * .1), new Vec3(x * w * .28, w * 1.25, -w * .16), Front, w * .02, w * .03, w * .006, w * .008, PartBand.Flat(Grey), true);
                PartsSolid lamp = s.In(new Vec3(x * w * .49, w * .66, 0), Right * x, Up);
                lamp.Round(6, new[] { w * .09, -w * .1, w * .09, w * .05, w * .05, w * .1 }, PartBand.Flat(Graphite), ledge);
                lamp.Face(PartsOutline.Regular(6, w * .05, w * .1), RedLight);
            }
            s.BoxBlock(new Vec3(-w * .42, 0, -w * .5), new Vec3(w * .42, w * .3, w * .5));
            s.BoxBlock(new Vec3(-w * .5, w * .55, -w * .3), new Vec3(w * .5, w * .88, w * .3));
            return s.Finish();
        }

        public static PartShape Wing(double span, double chord, double joint, int level)
        {
            const double TipShare = .45, SweepShare = .45;   // of the depth at the root
            double port = Math.Min(joint / 2.0, Math.Min(chord * .3, span * .3)), c = chord, thick = Math.Min(chord * .12, port * 2.2), plate = c * .008;
            double root = port * .5, sweep = c * SweepShare, tip = span - port * .5;
            var part = new PartsSolid(level);
            part.In(Vec3.Zero, -Right, Up).Port("root", port, root + c * .03);
            PartsSolid s = part.In(Vec3.Zero, Right, Up);   // in here X goes backward, and Z runs along the wing
            Func<double, Vec3[]> cut = share =>
            {
                // The cross-section only shrinks and moves back along the wing. That keeps every side flat.
                double k = 1.0 + (TipShare - 1.0) * share, x = sweep * share, d = c * k, h = thick * k / 2.0, z = root + (tip - root) * share;
                return new[]
                {
                    new Vec3(x + d * .5, -h * .25, z), new Vec3(x + d * .5, h * .25, z), new Vec3(x + d * .3, h, z), new Vec3(x - d * .2, h, z),
                    new Vec3(x - d * .5, h * .25, z), new Vec3(x - d * .5, -h * .25, z), new Vec3(x - d * .2, -h, z), new Vec3(x + d * .3, -h, z)
                };
            };
            PartBand slope = PartBand.Plates(Black, plate, 4), top = PartBand.Plates(Graphite, plate, 4, 2), front = PartBand.Lamps(WhiteLight, Graphite, thick * .03, plate * .3), back = PartBand.Flat(Grey);
            var skin = new PartBand { BySide = i => i % 4 == 2 ? top : i == 4 ? front : i == 0 ? back : slope };
            s.Loft(new[] { cut(0), cut(.62), cut(.68), cut(1) }, new[] { skin, PartBand.Plates(Gold, plate * .5), skin });
            s.Face(PartsSolid.Backwards(cut(0)), Graphite);
            s.Face(cut(1), Graphite);
            TipBlade(s.In(DesignPlacement.MovedTo(new Vec3(sweep, 0, tip))), c * TipShare, c * .34, Math.Max(port * .35, thick * .16), plate);
            s.In(DesignPlacement.MovedTo(new Vec3(sweep, 0, span))).Port("tip", port * .8, span - tip + plate, true);
            s.BoxBlock(new Vec3(-c * .4, -thick * .5, root), new Vec3(c * .5, thick * .5, (root + tip) / 2));
            s.BoxBlock(new Vec3(sweep - c * .3, -thick * .4, (root + tip) / 2), new Vec3(sweep + c * .25, thick * .4, tip));
            return part.Finish();
        }

        /// <summary>The upright blade at the tip of a wing, the same above and below.</summary>
        private static void TipBlade(PartsSolid s, double depth, double height, double thick, double plate)
        {
            foreach (int y in new[] { -1, 1 })
            {
                var outline = new[] { new Vec3(depth * .6, 0, -thick / 2), new Vec3(depth * .75, y * height, -thick / 2), new Vec3(depth * .35, y * height, -thick / 2), new Vec3(-depth * .55, 0, -thick / 2) };
                s.Slab(y > 0 ? outline : PartsSolid.Backwards(outline), thick, PartBand.Plates(Graphite, plate, 2), Gold, 3);
            }
        }
    }
}
