using System;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>The shapes of the parts for stations, in the style of the ZTI stations. All sizes are full widths in metres.</summary>
    internal static class PartsStation
    {
        private static readonly Vec3 Right = new Vec3(1, 0, 0), Up = new Vec3(0, 1, 0), Front = new Vec3(0, 0, 1);
        private static readonly double Cos6 = Math.Cos(Math.PI / 6.0);

        // The sizes, in metres, at which a part gets more sections, plates and spokes, so that they are never stretched or crowded.
        private static readonly double[] Tiers = { 60, 160, 700, 1500, 3000 };
        private const int MostFaces = 10000, FacesInCell = 12;   // what the cells of a cylinder may take, in triangles
        private const int MostTiles = 8;    // of a ball, along a quarter of the way round
        private const int MostCells = 120;   // along one side, so that a very long and thin part does not get too many faces

        /// <summary>A number for a part of this size. There is one number for each tier, from below the first to above the last.</summary>
        private static int ForSize(double size, params int[] numbers)
        {
            int tier = 0;
            while (tier < Tiers.Length && size >= Tiers[tier]) tier++;
            return numbers[tier];
        }

        /// <summary>How many cells of about this length fit along something.</summary>
        private static int Cells(double length, double cell, int most = MostCells) { return (int)Math.Max(1.0, Math.Min(most, Math.Round(length / cell))); }

        /// <summary>The share of the way along, folded, so that both ends of a part get the same pattern: 0 in the middle and 1 at the ends.</summary>
        private static double Folded(double share) { return Math.Abs(share - 0.5) * 2.0; }

        // ---- Ball ----

        public static void Ball(PartsSolid s, double size, double joint, int plates)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * 0.42), face = r * 1.07;
            PartTiling tiling = s.Skin != null ? s.Skin.Tiling : PartTiling.Hexagons;
            Tiles(s, r, s.Level == 2 ? PartTiling.Hexagons : tiling, s.Level == 2 ? ForSize(size, 2, 2, 2, 2, 4, 4) : Math.Max(4, Math.Min(MostTiles, plates + ForSize(size, -2, 0, 0, 2, 2, 2))), port * 1.1);
            Belt(s.Upright(), r, ForSize(size, 24, 48, 48, 72, 96, 96));
            double sink = face - Math.Sqrt(r * r - port * port * 1.5) + r * 0.07;
            foreach ((string name, Vec3 outward, Vec3 up) in new[]
                     { ("right", Right, Up), ("left", -Right, Up), ("front", Front, Up), ("back", -Front, Up), ("top", Up, Front), ("bottom", -Up, Front) })
                s.In(outward * face, outward, up).Port(name, port, sink);
            s.BallBlock(r);
        }

        private static void Tiles(PartsSolid s, double r, PartTiling tiling, int n, double port)
        {
            const double Floor = 0.955, Gap = 0.055, Bevel = 0.05, FarSize = 0.95, PlainSize = 0.98, OtherFloor = 0.93, OtherHeight = 0.08, OtherGap = 0.007;   // shares of the radius, or of a tile
            if (s.Level == 1)   // one plain ball shows in all the grooves
                foreach (PartsOutline.Tile t in PartsOutline.Ball(2)) s.Face(Scaled(t.Corners, r * 0.91), Groove, PartFaceRole.Floor);
            bool isOther = tiling != PartTiling.Hexagons;
            if (isOther && tiling != PartTiling.Smooth && s.Level == 0)   // the plates of one row do not meet those of the next exactly, so all share one floor
                foreach (PartsOutline.Tile t in PartsOutline.Ball(6)) s.Face(Scaled(t.Corners, r * OtherFloor), Groove, PartFaceRole.Floor);
            foreach (PartsOutline.Tile t in PartsTiling.OfBall(tiling, n))
            {
                double x = Math.Abs(t.Middle.X), y = Math.Abs(t.Middle.Y), z = Math.Abs(t.Middle.Z);
                string material = Math.Max(x, Math.Max(y, z)) > 0.87 ? Grey : x + y + z > 1.69 ? Graphite : Black;
                if (s.Level == 2) { s.Face(Scaled(t.Corners, r * FarSize), material); continue; }
                if (s.Level == 0 && !isOther) s.Face(Scaled(t.Corners, r * Floor), Groove, PartFaceRole.Floor);
                if (IsUnderPort(t.Corners, r, port)) continue;
                if (isOther)
                {
                    if (tiling == PartTiling.Smooth || s.Level == 1) s.Face(Scaled(t.Corners, r * PlainSize), material);
                    else s.BallPlate(Scaled(t.Corners, r), material, r * OtherHeight, r * OtherGap);
                    continue;
                }
                Vec3[] low = Shrunk(t, r * Floor, 1.0 - Gap), high = Shrunk(t, r, 1.0 - Gap - Bevel);
                int plate = s.Face(high, material);
                for (int i = 0; i < low.Length && s.Level == 0; i++)
                {
                    int j = (i + 1) % low.Length;
                    s.Face(new[] { low[i], low[j], high[j], high[i] }, material, PartFaceRole.Side, plate);
                }
            }
        }

        private static bool IsUnderPort(Vec3[] corners, double r, double port)
        {
            foreach (Vec3 axis in new[] { Right, Up, Front })
            {
                bool all = true;
                foreach (Vec3 c in corners) all &= (c - axis * c.Dot(axis)).Length * r < port;
                if (all) return true;
            }
            return false;
        }

        private static Vec3[] Scaled(Vec3[] corners, double by)
        {
            var moved = new Vec3[corners.Length];
            for (int i = 0; i < moved.Length; i++) moved[i] = corners[i] * by;
            return moved;
        }

        private static Vec3[] Shrunk(PartsOutline.Tile t, double by, double share)
        {
            var moved = new Vec3[t.Corners.Length];
            for (int i = 0; i < moved.Length; i++) moved[i] = (t.Middle + (t.Corners[i] - t.Middle) * share) * by;
            return moved;
        }

        /// <summary>The belt with the light line that every ZTI ball has.</summary>
        private static void Belt(PartsSolid s, double r, int sides)
        {
            double h = r * 0.095;
            if (s.Level == 2)
            {
                s.Round(sides, new[] { r * .95, -h, r * 1.05, -h * .4, r * 1.05, h * .4, r * .95, h }, PartBand.Flat(Grey), PartBand.Flat(WhiteLight), PartBand.Flat(Grey));
                return;
            }
            PartBand wall = PartBand.Flat(Graphite), rail = PartBand.Plates(Grey, r * .008);
            s.Round(sides, new[] { r * .95, -h * 1.5, r * 1.045, -h, r * 1.045, -h * .3, r * 1.02, -h * .22, r * 1.02, h * .22, r * 1.045, h * .3, r * 1.045, h, r * .95, h * 1.5 },
                    PartBand.Flat(Grey), rail, wall, PartBand.Flat(WhiteLight), wall, rail, PartBand.Flat(Grey));
        }

        // ---- Beams and joints ----

        private static PartBand LightLine(double s) { return PartBand.Lamps(WhiteLight, Graphite, s * 0.17, s * 0.03); }

        /// <summary>The long body of a beam: armour on the four straight sides, and a light line in the slanted ones.</summary>
        private static PartBand BeamSides(double s, double length)
        {
            double cell = s * 1.7;
            PartBand armour = PartBand.Skin(Graphite, s * 0.1, Cells(length, cell));
            armour.Pick = (i, t) => (int)(Folded(t) * length / 2.0 / cell) % 3 == 1 ? Black : null;
            return PartBand.Alternate(armour, LightLine(s));
        }

        public static void Pole(PartsSolid solid, double length, double joint)
        {
            double s = Math.Min(joint / 2.0, length / 7.0), half = length / 2.0, mid = s * 0.75;
            solid.PortsAtEnds("start", "end", half, s, s * 0.7);
            Func<double, double, Vec3[]> box = (w, z) => PartsOutline.CutBox(w, w, w * 0.45, z);
            double body = s * 0.82, wide = s * 1.15, a = half - s * 0.6;
            PartBand sides = BeamSides(s, a - mid - s * 0.15), chamfer = PartBand.Flat(Grey);
            var saddle = new PartBand { BySide = i => i % 2 == 1 ? PartBand.Plates(Gold, s * 0.04)
                                                   : new PartBand { Material = Graphite, Socket = new[] { "right", "top", "left", "bottom" }[i / 2] } };
            solid.Loft(new[] { box(body, -a), box(body, -mid - s * .15), box(wide, -mid), box(wide, mid), box(body, mid + s * .15), box(body, a) },
                       new[] { sides, chamfer, saddle, chamfer, sides });
            foreach ((string name, Vec3 outward) in new[] { ("right", Right), ("top", Up), ("left", -Right), ("bottom", -Up) })
                solid.In(outward * wide, outward, Front).Socket(name, s * 0.6, SocketKind.Port, true);
            int bracelets = Cells(a - mid, s * 8.0, 8);   // on each arm
            for (int i = 0; i < 2 * bracelets; i++)
            {
                double z = (i % 2 == 0 ? -1 : 1) * (mid + (a - mid) * (i / 2 + 1) / (bracelets + 1));
                solid.Loft(new[] { box(s * .76, z - s * .3), box(s * 1.04, z - s * .18), box(s * 1.04, z + s * .18), box(s * .76, z + s * .3) }, new[] { chamfer, PartBand.Flat(Gold), chamfer });
            }
            solid.BoxBlock(new Vec3(-s, -s, -half), new Vec3(s, s, half));
        }

        public static PartShape Collar(double joint, double end, int level)
        {
            double a = joint / 2.0, b = end / 2.0, big = Math.Max(a, b), half = big * 0.9, inA = a * 0.5, inB = b * 0.5;
            var s = new PartsSolid(level);
            s.In(new Vec3(0, 0, -half), -Front, Up).Port("start", a, inA);
            s.In(DesignPlacement.MovedTo(new Vec3(0, 0, half))).Port("end", b, inB);
            s.Round(8, new[] { a, -half + inA * .8, a * 1.1, -half + inA, b * 1.1, half - inB, b, half - inB * .8 },
                    PartBand.Flat(Graphite), PartBand.Alternate(PartBand.Plates(Black, big * .06), LightLine(Math.Min(a, b))), PartBand.Flat(Graphite));
            return s.Finish();
        }

        // ---- Hexagon hub and frame ----

        /// <summary>
        /// A six-sided block with a port above and below. corner is the distance from the middle to its corners. ports is the
        /// part itself, not turned, so that what snaps on a port lines up with the part and not with the block.
        /// </summary>
        private static void HexagonBlock(PartsSolid s, PartsSolid ports, double corner, double half, double port, double portHeight)
        {
            double plate = corner * 0.035;
            int across = ForSize(corner * 2.0, 1, 1, 1, 2, 3, 4);
            PartBand slope = PartBand.Skin(Black, plate, 1, across), wall = PartBand.Skin(Graphite, plate, 1, across), light = PartBand.Lamps(WhiteLight, Graphite, half * .05, plate * .3), collar = PartBand.Plates(Graphite, plate);
            if (s.Level == 2)
                s.Round(6, new[] { corner * .62, -half, corner, -half * .42, corner, half * .42, corner * .62, half }, slope, wall, slope);
            else
                s.Round(6, new[] { corner * .62, -half, corner * .78, -half * .756, corner * .84, -half * .664, corner, -half * .42, corner, half * .42, corner * .84, half * .664, corner * .78, half * .756, corner * .62, half },
                        collar, light, slope, wall, slope, light, collar);
            foreach (int side in new[] { -1, 1 })
            {
                s.In(Vec3.Zero, new Vec3(0, 0, side), new Vec3(0, side, 0)).Plate(PartsOutline.Regular(6, corner * .62, half), Grey, plate, plate);
                ports.In(new Vec3(0, 0, side * portHeight), new Vec3(0, 0, side), new Vec3(0, side, 0)).Port(side > 0 ? "top" : "bottom", port, portHeight - half + plate);
            }
        }

        public static void Hub(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, flat = r * 0.88, corner = flat / Cos6, half = r * 0.62, port = Math.Min(joint / 2.0, r * 0.36);
            PartsSolid upright = s.Upright();
            HexagonBlock(upright, upright, corner, half, port, r * 0.78);
            for (int i = 0; i < 6; i++)
            {
                PartsSolid side = upright.In(DesignPlacement.TurnedRoundZ(Math.PI / 3.0 * i));
                side.In(new Vec3(r, 0, 0), Right, Front).Port("side" + (i + 1), port, r - flat + corner * .2);
                // A gold rib on every corner, between the ports.
                PartsSolid edge = side.In(DesignPlacement.TurnedRoundZ(Math.PI / 6.0));
                edge.Beam(new Vec3(corner, 0, -half * .45), new Vec3(corner, 0, half * .45), Right, r * .07, r * .04, r * .07, r * .04, PartBand.Flat(Gold), true);
            }
            upright.RoundBlock(r * 0.95, -half, half);
        }

        public static void Frame(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * 0.15), corner = r * 0.93, deep = r * 0.13, h = r * 0.085, plate = r * 0.008;
            double hub = Math.Max(r * 0.2, port * 1.6), top = Math.Max(h * 1.25, port * .8) + port * .5;
            // Turned, so that the corners and not the sides of the hexagon lie on the X axis.
            PartsSolid u = s.Upright().In(DesignPlacement.TurnedRoundZ(Math.PI / 6.0));
            PartBand slope = PartBand.Flat(Grey), roof = PartBand.Skin(Graphite, plate, ForSize(size, 1, 1, 1, 2, 2, 3), ForSize(size, 2, 3, 4, 8, 12, 14)), inside = PartBand.Lamps(WhiteLight, Graphite, h * .33, plate * .5);
            inside.Across = ForSize(size, 1, 1, 1, 2, 3, 4);
            u.Round(6, new[] { corner, -h * .5, corner, h * .5, corner - deep * .3, h, corner - deep * .75, h, corner - deep, h * .6, corner - deep, -h * .6,
                               corner - deep * .75, -h, corner - deep * .3, -h, corner, -h * .5 },
                    PartBand.Skin(Black, plate, ForSize(size, 1, 1, 1, 2, 2, 3), ForSize(size, 2, 3, 5, 9, 13, 16)), slope, roof, slope, inside, slope, roof, slope);
            HexagonBlock(u, s.Upright(), hub, top - port * .45, port, top);
            for (int i = 0; i < 6; i++)
            {
                PartsSolid spoke = s.Upright().In(DesignPlacement.TurnedRoundZ(Math.PI / 3.0 * i));
                PartBand armour = PartBand.Plates(Graphite, plate, ForSize(size, 3, 5, 5, 9, 13, 19));
                armour.Pick = (side, t) => Folded(t) < 0.3 ? Black : null;
                spoke.Beam(new Vec3(hub * .8, 0, 0), new Vec3(corner - deep * .9, 0, 0), Front, h * .55, h * .55, h * .4, h * .55, PartBand.Alternate(armour, LightLine(h * .6)));
                spoke.In(new Vec3(r, 0, 0), Right, Front).Port("corner" + (i + 1), port, r - corner + deep * .5, true);
            }
            u.RingBlock(6, corner * Cos6 - deep, corner, -h, h);
            s.Upright().SpokeBlocks(6, hub * .8, corner - deep, h * .55, h * .55);
            s.Upright().RoundBlock(hub, -top, top);
        }

        // ---- Places to live ----

        public static void Ring(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, w = r * .15, d = r * .11, plate = r * .008, port = Math.Min(joint / 2.0, r * .16);
            double hub = Math.Max(r * .17, port * 1.35), face = Math.Max(d * 1.1, port * .9) + port * .5, hubHalf = face - port * .45;
            PartsSolid u = s.Upright();
            PartBand rim = PartBand.Flat(Gold), slope = PartBand.Flat(Grey);
            int sides = ForSize(size, 24, 36, 60, 72, 72, 96), spokes = ForSize(size, 6, 6, 6, 6, 12, 12), bay = sides / spokes;
            PartBand floor = PartBand.Skin(Graphite, plate, 2), inner = PartBand.Skin(Black, plate);
            floor.Pick = (i, t) => i % bay == 0 ? Grey : null;
            // The frames round the windows differ by turns, so that each stays a face of its own.
            var windows = new PartBand { BySide = i => i % bay == 0 ? PartBand.Plates(Graphite, plate) : PartBand.Lamps(WarmLight, i % 2 == 0 ? Black : Graphite, w * .11, plate) };
            u.Round(sides, new[] { r, -d * .75, r, d * .75, r - w * .16, d, r - w * .84, d * .92, r - w, d * .7, r - w, -d * .7, r - w * .84, -d * .92, r - w * .16, -d, r, -d * .75 },
                    floor, rim, windows, slope, inner, slope, windows, rim);
            PartBand shoulder = PartBand.Plates(Black, plate);
            u.Round(12, new[] { hub * .8, -hubHalf, hub, -hubHalf * .75, hub, hubHalf * .75, hub * .8, hubHalf }, shoulder, PartBand.Plates(Graphite, plate), shoulder);
            foreach (int side in new[] { -1, 1 })
            {
                PartsSolid end = u.In(Vec3.Zero, new Vec3(0, 0, side), new Vec3(0, side, 0));
                end.Face(PartsOutline.Regular(12, hub * .8, hubHalf), Grey);
                end.In(DesignPlacement.MovedTo(new Vec3(0, 0, face))).Port(side > 0 ? "top" : "bottom", port, face - hubHalf + plate);
            }
            for (int i = 0; i < spokes; i++)
            {
                PartsSolid spoke = u.In(DesignPlacement.TurnedRoundZ(2.0 * Math.PI * i / spokes));
                PartBand armour = PartBand.Plates(Graphite, plate, ForSize(size, 2, 4, 4, 8, 10, 14));
                armour.Pick = (side, t) => Folded(t) < .5 ? Black : null;
                spoke.Beam(new Vec3(hub * .85, 0, 0), new Vec3(r - w * .95, 0, 0), Front, d * .42, d * .42, d * .3, d * .3, PartBand.Alternate(armour, LightLine(d * .5)));
            }
            u.RingBlock(12, r * Math.Cos(Math.PI / 12.0) - w, r, -d, d);
            u.SpokeBlocks(spokes, hub * .8, r - w, d * .42, d * .42);
            u.RoundBlock(hub, -hubHalf, hubHalf);
        }

        public static void Drum(PartsSolid s, double size, double length, double joint)
        {
            double r = Math.Min(size / 2.0, length * .48), half = length / 2.0, port = Math.Min(joint / 2.0, r * .4), plate = r * .025;
            double cone = r * .42, neck = port * .7, shoulder = half - neck - cone, foot = Math.Max(port * 1.15, r * .34);
            s.PortsAtEnds("start", "end", half, port, neck * 1.2);
            // Eight strips, each with an odd number of sides so that its middle is a side. The cells get smaller with the sides.
            int strip = ForSize(2.0 * r, 3, 3, 3, 3, 7, 9), sides = strip * 8;
            int rows = Cells(2.0 * shoulder, r * .34 * 3.0 / strip, MostFaces / (sides * FacesInCell));
            PartBand land = PartBand.Skin(Graphite, plate, rows), glass = PartBand.Lamps(WarmLight, Black, r * .035, plate * .5, rows), slope = PartBand.Plates(Black, plate);
            // Four strips of windows and four of land, with a strip of windows in the middle of every side.
            Func<int, bool> isGlass = i => (i + strip / 2) / strip % 2 == 0;
            land.Pick = (i, t) => i % strip == 0 ? null : Black;
            slope.Pick = (i, t) => isGlass(i) ? Graphite : null;
            s.Round(sides, new[] { port * .7, -half + neck * .7, foot, -shoulder - cone, r, -shoulder, r, shoulder, foot, shoulder + cone, port * .7, half - neck * .7 },
                    PartBand.Flat(Grey), slope, new PartBand { BySide = i => isGlass(i) ? glass : land }, slope, PartBand.Flat(Grey));
            int last = 2 * Math.Max(2, Cells(shoulder, r * .9, 5));   // an even number, so that one hoop is in the middle
            for (int i = 0; i <= last; i++)
            {
                bool atEnd = i == 0 || i == last;
                double z = shoulder * (2.0 * i / last - 1.0), h = r * (atEnd ? .085 : .05), foothold = r * (atEnd ? .82 : .97);
                s.Round(sides, new[] { foothold, z - h, r * 1.065, z - h * .6, r * 1.065, z + h * .6, foothold, z + h },
                        PartBand.Flat(Grey), atEnd ? PartBand.Plates(Gold, plate * .4) : PartBand.Flat(Grey), PartBand.Flat(Grey));
            }
            s.RoundBlock(r * 1.05, -shoulder, shoulder);
            s.RoundBlock(r * .7, -half, half);
        }

        // ---- Work ----

        public static void Deck(PartsSolid s, double size, double reach, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .4), thick = r * .16, plate = r * .015, keel = -thick - r * .3, back = -(r + reach);
            double floor = thick * .3, cross = plate * 1.5;
            PartsSolid u = s.Upright();
            u.Round(8, new[] { port * .7, keel - port * .1, r * .34, keel, r * .9, -thick, r, -thick * .85, r, -thick * .25, r, 0, r * .95, thick * .12, r * .7, floor },
                    PartBand.Flat(Graphite), PartBand.Skin(Black, plate), PartBand.Flat(Grey), PartBand.Plates(Graphite, plate), PartBand.Flat(RedLight), PartBand.Flat(Grey), PartBand.Skin(Graphite, plate));
            u.Face(PartsOutline.Regular(8, r * .7, floor), Black);
            if (s.Level < 2) PadMarks(u.In(DesignPlacement.MovedTo(new Vec3(0, 0, floor))), r, s.Level == 0 ? 24 : 8, plate, cross);
            double armHeight = Math.Min(port * .8, r * .2), y = -thick * .62 - armHeight;
            PartBand sides = PartBand.Alternate(PartBand.Plates(Graphite, plate, Cells(reach + r * .4, r * .3, 40)), LightLine(armHeight));
            s.Beam(new Vec3(0, y, back + port * .4), new Vec3(0, y + armHeight * .4, -r * .55), Up, port * .85, armHeight, r * .34, armHeight * .6, sides);
            s.In(new Vec3(0, y, back), -Front, Up).Port("arm", port, port * .6);
            s.In(new Vec3(0, keel - port * .3, 0), -Up, Front).Port("under", port, port * .3 + r * .1);
            s.Pad(new Vec3(0, floor + cross, 0), Up, Front);
            u.RoundBlock(r, -thick, 0);
            u.RoundBlock(r * .5, keel, -thick);
            s.BoxBlock(new Vec3(-port * .85, y - armHeight, back), new Vec3(port * .85, y + armHeight, -r * .55));
        }

        /// <summary>The lamps round a landing pad, and the cross in its middle: four bars that meet in a square.</summary>
        private static void PadMarks(PartsSolid floor, double r, int lamps, double bar, double square)
        {
            for (int i = 0; i < lamps; i++)
                Stud(floor.In(DesignPlacement.TurnedRoundZ(2.0 * Math.PI * (i + .5) / lamps)).In(DesignPlacement.MovedTo(new Vec3(r * .6, 0, 0))), r * .02, r * .02, r * .03, WhiteLight);
            Stud(floor, r * .05, r * .05, square, Grey);
            for (int i = 0; i < 4; i++)
                Stud(floor.In(DesignPlacement.TurnedRoundZ(Math.PI / 2.0 * i)).In(DesignPlacement.MovedTo(new Vec3(r * .28, 0, 0))), r * .22, r * .035, bar, Grey);
        }

        /// <summary>A small box that stands on a surface. x and y are half its size.</summary>
        private static void Stud(PartsSolid s, double x, double y, double height, string material)
        {
            Func<double, Vec3[]> ring = z => new[] { new Vec3(x, -y, z), new Vec3(x, y, z), new Vec3(-x, y, z), new Vec3(-x, -y, z) };
            s.Loft(new[] { ring(0), ring(height) }, new[] { PartBand.Flat(material) });
            s.Face(ring(height), material);
        }

        public static PartShape Rack(double size, int bays, double joint, int level)
        {
            double w = size / 2.0, cell = size / 3.0, box = cell * .44, port = Math.Min(joint / 2.0, cell * .5), bay = cell * 2.3, frame = cell * .16;
            double half = bays * bay / 2.0, end = half + frame + port * .9;
            if (level == 2) { bay *= bays; bays = 1; }   // from far away, each row of containers is one box
            var s = new PartsSolid(level);
            s.PortsAtEnds("start", "end", end, port, port);
            Func<double, double, Vec3[]> outline = (k, z) => PartsOutline.CutBox(w * k, w * k, cell * .2, z);
            for (int i = 0; i <= bays; i++)   // the frames that hold the containers
            {
                bool first = i == 0, last = i == bays;
                double z = -half + i * bay, f = first || last ? frame : frame * .6, plate = cell * .05;
                s.Loft(new[] { outline(.98, z - f), outline(1.06, z - f * .5), outline(1.06, z + f * .5), outline(.98, z + f) },
                       new[] { PartBand.Flat(Graphite), PartBand.Flat(first || last ? Gold : Grey), PartBand.Flat(Graphite) });
                s.Plate(outline(.98, z + f), Black, last ? plate : 0, plate);
                s.Plate(PartsSolid.Backwards(outline(.98, z - f)), Black, first ? plate : 0, plate);
            }
            for (int i = 0; i < bays; i++)
            {
                int fold = Math.Min(i, bays - 1 - i);
                double z0 = -half + i * bay + frame * .5, z1 = z0 + bay - frame;
                for (int cx = -1; cx <= 1; cx++)
                    for (int cy = -1; cy <= 1; cy++)
                    {
                        if (cx == 0 && cy == 0) continue;
                        string colour = cx != 0 && cy != 0 ? (fold % 2 == 0 ? Graphite : Black) : fold % 3 == 1 ? Gold : Grey;
                        s.Beam(new Vec3(cx * cell, cy * cell, z0), new Vec3(cx * cell, cy * cell, z1), Up, box, box, box, box,
                               PartBand.Alternate(PartBand.Plates(colour, cell * .035, 3), PartBand.Flat(Graphite)));
                    }
            }
            s.BoxBlock(new Vec3(-w, -w, -half), new Vec3(w, w, half));
            s.BoxBlock(new Vec3(-port, -port, -end), new Vec3(port, port, end));
            return s.Finish();
        }

        public static void Tank(PartsSolid s, double size, double length, double joint)
        {
            double r = Math.Min(size / 2.0, length * .42), half = length / 2.0, port = Math.Min(joint / 2.0, r * .5), neck = port * .6, plate = r * .03;
            double top = half - neck, body = top - r * .62;
            s.PortsAtEnds("start", "end", half, port, neck + r * .1);
            PartBand dome = PartBand.Skin(Grey, plate), wall = PartBand.Skin(Grey, plate, Cells(body, r * .6, 30));
            s.Round(16, new[] { port * .7, -top - neck * .2, r * .42, -top, r * .78, -body - r * .42, r * .95, -body - r * .2, r, -body, r, -r * .12, r, r * .12, r, body, r * .95, body + r * .2, r * .78, body + r * .42, r * .42, top, port * .7, top + neck * .2 },
                    PartBand.Flat(Graphite), dome, dome, dome, wall, PartBand.Lamps(WhiteLight, Graphite, r * .06, plate * .5), wall, dome, dome, dome, PartBand.Flat(Graphite));
            foreach ((double z, string material) in new[] { (-body, Gold), (-r * .24, Graphite), (r * .24, Graphite), (body, Gold) })
                s.Round(16, new[] { r * .97, z - r * .09, r * 1.08, z - r * .05, r * 1.08, z + r * .05, r * .97, z + r * .09 }, PartBand.Flat(Graphite), PartBand.Flat(material), PartBand.Flat(Graphite));
            s.RoundBlock(r, -body, body);
            s.RoundBlock(r * .8, -top, top);
        }

        public static PartShape Fins(double size, double length, double joint, int level)
        {
            double r = size / 2.0, half = length / 2.0, port = Math.Min(Math.Min(joint / 2.0, r * .4), length * .2), thick = r * .022, body = half - port * .5;
            var s = new PartsSolid(level);
            s.PortsAtEnds("start", "end", half, port, port * .6);
            s.Round(12, new[] { port * .95, -body, port * .95, body }, PartBand.Plates(Black, port * .08, 4));
            int count = level == 2 ? 6 : 12;
            for (int i = 0; i < count; i++)
            {
                // In here Y goes outward and X runs along the part.
                PartsSolid fin = s.In(DesignPlacement.TurnedRoundZ(2.0 * Math.PI * (i + .5) / count)).In(new Vec3(0, thick / 2.0, 0), -Up, Right);
                double reach = i % 2 == 0 ? r : r * .86, low = port * .8;
                Func<double, double, Vec3> at = (outward, along) => new Vec3(along * body, outward, 0);
                fin.Slab(new[] { at(low, .88), at(reach, .52), at(reach, -.52), at(low, -.88) }, thick, PartBand.Plates(Graphite, thick * .35, 1, 4), Grey);
                fin.In(DesignPlacement.MovedTo(new Vec3(0, 0, thick / 2.0)))
                   .Beam(at(reach, -.54), at(reach, .54), Up, thick * 1.1, thick * .9, thick * 1.1, thick * .9, PartBand.Flat(RedLight), true);
            }
            s.RoundBlock(r * .6, -body * .9, body * .9);
            s.RoundBlock(r, -body * .52, body * .52);
            s.RoundBlock(port, -half, half);
            return s.Finish();
        }

        public static PartShape Dish(double size, double joint, int level)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .35), plate = r * .012, neck = port * 1.4, z = neck + r * .1, focus = z + r * .78;
            var s = new PartsSolid(level);
            s.In(Vec3.Zero, -Front, Up).Port("base", port, port * .6);
            s.Round(8, new[] { port * .8, port * .5, port * .62, neck, r * .24, neck + r * .17 }, PartBand.Alternate(PartBand.Plates(Graphite, plate * 1.5), LightLine(port)), PartBand.Flat(Grey));
            PartBand back = PartBand.Plates(Graphite, plate), front = PartBand.Plates(Grey, plate), rim = PartBand.Flat(Gold);
            s.Round(24, new[] { r * .1, z, r * .55, z + r * .12, r * .97, z + r * .36, r, z + r * .41, r * .96, z + r * .42, r * .55, z + r * .18, r * .12, z + r * .07 }, back, back, rim, rim, front, front);
            s.Round(8, new[] { r * .15, z + r * .06, r * .09, z + r * .14 }, PartBand.Flat(Graphite));
            s.Face(PartsOutline.Regular(8, r * .09, z + r * .14), WhiteLight);
            for (int i = 0; i < 3; i++)   // the legs that hold the receiver
                s.In(DesignPlacement.TurnedRoundZ(2.0 * Math.PI * i / 3.0 + Math.PI / 2.0))
                 .Beam(new Vec3(r * .72, 0, z + r * .25), new Vec3(r * .05, 0, focus), Up, r * .018, r * .018, r * .012, r * .012, PartBand.Flat(Graphite));
            s.Round(8, new[] { r * .07, focus - r * .09, r * .1, focus - r * .04, r * .1, focus + r * .05, r * .05, focus + r * .1 }, PartBand.Flat(RedLight), PartBand.Flat(Black), PartBand.Flat(Grey));
            s.Face(PartsSolid.Backwards(PartsOutline.Regular(8, r * .07, focus - r * .09)), RedLight);
            s.Face(PartsOutline.Regular(8, r * .05, focus + r * .1), Grey);
            s.RoundBlock(r, z + r * .1, z + r * .4);
            s.RoundBlock(r * .3, 0, focus);
            return s.Finish();
        }

        public static void Spire(PartsSolid s, double height, double joint)
        {
            double h = height, p = Math.Min(joint / 2.0, h * .12), plate = p * .05;
            s.In(Vec3.Zero, -Up, Front).Port("base", p, p * .5);
            PartsSolid u = s.Upright();
            Func<int, PartBand> wall = along => PartBand.Alternate(PartBand.Skin(Graphite, plate, along), PartBand.Skin(Black, plate, along));
            PartBand light = PartBand.Flat(WhiteLight), gold = PartBand.Flat(Gold), ledge = PartBand.Flat(Grey);
            u.Round(8, new[] { p * .7, p * .35, p * 1.1, p * .4, p * 1.55, h * .06, p * 1.55, h * .10, p * 1.3, h * .105, p * 1.3, h * .118, p * 1.45, h * .123, p * .98, h * .40,
                               p * 1.06, h * .405, p * 1.06, h * .425, p * .78, h * .43, p * .78, h * .445, p * .88, h * .45, p * .52, h * .70,
                               p * .58, h * .705, p * .58, h * .72, p * .3, h * .725, p * .07, h },
                    ledge, ledge, PartBand.Plates(Graphite, plate), ledge, light, ledge, wall(4), ledge, gold, ledge, light, ledge, wall(3), ledge, gold, ledge, PartBand.Plates(Graphite, plate * .3));
            u.Face(PartsOutline.Regular(8, p * .07, h), RedLight);
            for (int i = 0; i < 4; i++)   // four buttresses
            {
                // In here Y goes outward and X runs down.
                PartsSolid fin = u.In(DesignPlacement.TurnedRoundZ(Math.PI / 2.0 * i)).In(new Vec3(0, p * .16, 0), -Up, Right);
                Func<double, double, Vec3> at = (outward, z) => new Vec3(-z * h, outward * p, 0);
                fin.Slab(new[] { at(1.1, .36), at(1.2, .03), at(2.5, .05), at(2.35, .17) }, p * .32, PartBand.Plates(Black, plate), Grey);
                fin.In(DesignPlacement.MovedTo(new Vec3(0, 0, p * .16))).Beam(at(2.35, .17), at(1.12, .36), Front, p * .07, p * .07, p * .04, p * .04, PartBand.Flat(WhiteLight), true);
            }
            u.RoundBlock(p * 1.5, 0, h * .4);
            u.RoundBlock(p * .8, 0, h);
        }
    }
}
