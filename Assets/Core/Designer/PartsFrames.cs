using System;
using System.Collections.Generic;
using static RelativisticTrader.Core.PartsKit;
using static RelativisticTrader.Core.PartsMaterials;

namespace RelativisticTrader.Core
{
    /// <summary>The shapes of open frames, masts and spines.</summary>
    internal static class PartsFrames
    {
        private static readonly Vec3 Out = P(0, 0, 1), Along = P(1, 0, 0), Back = P(0, 1, 0);
        private static readonly int[] Both = { -1, 1 };

        /// <summary>A plate that closes off an open beam, with the port on it.</summary>
        private static void EndPlates(PartsSolid s, double half, double port, double wide)
        {
            foreach (int z in Both)
            {
                PartsSolid end = s.In(P(0, 0, z * half), Out * z, Back);
                end.Prism(8, wide, -port * .9, -port * .5, PartBand.Flat(Gold), PartBand.Flat(Graphite));
                end.Port(z > 0 ? "end" : "start", port, port * .6);
            }
        }

        public static void Truss(PartsSolid s, double length, double joint)
        {
            double port = Math.Min(joint / 2.0, length / 8.0), half = length / 2.0, body = half - port * .6, wide = port * 1.1;
            s.Truss(P(0, 0, -body), P(0, 0, body), Back, wide, port * .14, Math.Min(20, Count(length, wide * 2.4)), White, Grey);
            EndPlates(s, half, port, wide * 1.45);
        }

        /// <summary>A tall roof of three thick bars with a closed triangle at every joint of it.</summary>
        public static void Triangle(PartsSolid s, double length, double joint)
        {
            double port = Math.Min(joint / 2.0, length / 12.0), half = length / 2.0, body = half - port * .5, reach = port * 2.7, thick = port * .2, deep = port * .12;
            int bays = Math.Max(2, Math.Min(14, Count(length, reach * 1.7)));
            PartsSolid upright = s.Turned(.75);   // a side below and a corner at the top
            for (int side = 0; side < 3; side++)
            {
                PartsSolid bar = s.Turned(.25 + side / 3.0), wall = s.Turned(.25 + (side + .5) / 3.0);
                bar.Bar(P(reach, 0, deep - body), P(reach, 0, body - deep), Along, thick, thick, Gold);
                double at = reach * .5, wide = reach * Math.Sqrt(.75);   // the wall between two bars
                for (int i = 0; i < bays && s.Level < 2; i++)
                {
                    double z = -body + 2.0 * body * i / bays, next = z + 2.0 * body / bays;
                    foreach (int y in Both) wall.Bar(P(at, 0, z), P(at, y * wide, next), Along, thick * .45, thick * .45, Grey);
                }
            }
            for (int i = 0; i <= bays; i++)
            {
                bool isEnd = i == 0 || i == bays;
                if (s.Level == 2 && !isEnd) continue;
                double z = (body - deep) * (2.0 * i / bays - 1.0);
                upright.Moved(0, 0, z - deep).Slab(PartsOutline.Regular(3, reach * (isEnd ? 1.12 : .98), 0), 2.0 * deep, PartBand.Plates(isEnd ? Graphite : Black, port * .04), isEnd ? White : Grey);
            }
            s.BoxBlock(P(-reach * .85, -reach * .5, -body), P(reach * .85, -reach * .1, body));
            s.BoxBlock(P(-reach * .4, -reach * .5, -body), P(reach * .4, reach * .4, body));
            s.PortsAtEnds("start", "end", half, port, port * .6);
        }

        /// <summary>An open tower on four legs that gets slimmer toward its top.</summary>
        public static void Tower(PartsSolid s, double size, double joint)
        {
            double h = size, port = Math.Min(joint / 2.0, h * .06), low = -h / 2.0 + port * .5;
            double[] wide = { .25, .165, .115, .085, .066, .053, .045 }, at = { .035, .2, .36, .52, .67, .81, .94 };
            PartsSolid u = s.Upright();
            int step = s.Level == 2 ? 2 : 1;
            for (int i = 0; i + step < wide.Length; i += step)
            {
                double a = wide[i] * h, b = wide[i + step] * h, z = low + at[i] * h, top = low + at[i + step] * h, thick = h * .011 * (1.0 - i * .1);
                for (int side = 0; side < 4; side++)
                {
                    PartsSolid wall = u.Turned(side / 4.0);
                    wall.Bar(P(a, a, z - thick * .4), P(b, b, top), P(1, 1, 0), thick, thick, White);
                    wall.Bar(P(b, -b, top), P(b, b, top), Along, thick * .7, thick * .7, i == 1 ? Gold : Grey);
                    if (s.Level < 2) foreach (int y in Both) wall.Bar(P(a, y * a, z), P(b, 0, top), Along, thick * .5, thick * .5, Grey);
                }
                u.BoxBlock(P(-a, -a, z), P(a, a, top));
            }
            foreach ((int i, double over) in new[] { (1, 1.2), (3, 1.35) })   // the platforms
                u.Block(0, 0, wide[i] * h * over, wide[i] * h * over, low + at[i] * h, low + at[i] * h + h * .022, Windows(h * .02, 1, 6, Graphite), PartBand.Plates(Graphite, h * .002));
            double foot = wide[0] * h * 1.15;
            u.Block(0, 0, foot, foot, low, low + h * .045, PartBand.Plates(Graphite, h * .003, 1, 5), PartBand.Plates(Black, h * .003, 5, 5), Black);
            double tip = low + .94 * h;
            u.Prism(8, wide[6] * h * 1.5, tip, h / 2.0 - port * .4, PartBand.Plates(Gold, h * .002), PartBand.Flat(Graphite));
            u.PortAbove(port, h / 2.0, port * .6);
            u.PortBelow(port, -h / 2.0, port * .6);
        }

        /// <summary>A backbone: a thick beam with a rib at every joint of it.</summary>
        public static void Spine(PartsSolid s, double length, double joint)
        {
            double port = Math.Min(joint / 2.0, length / 12.0), half = length / 2.0, body = half - port * .5, rib = port * 2.1, plate = port * .05;
            int ribs = Math.Max(2, Math.Min(12, Count(length, port * 4.0)));
            double pitch = 2.0 * body / ribs;
            s.Prism(8, port * .8, -body, body, PartBand.Alternate(PartBand.Skin(Graphite, plate, ribs * 2), PartBand.Flat(WhiteLight)), PartBand.Flat(Grey), Grey);
            for (int i = 0; i < ribs; i++)
            {
                double z = -body + (i + .5) * pitch, deep = Math.Min(port * .5, pitch * .2);
                PartsSolid at = s.Moved(0, 0, z);
                Func<double, double, Vec3[]> ring = (k, d) => PartsOutline.CutBox(port * 1.25 * k, port * 1.25 * k, port * .6 * k, d);
                at.Loft(new[] { ring(.8, -deep), ring(1, -deep * .6), ring(1, deep * .6), ring(.8, deep) }, new[] { PartBand.Flat(Grey), PartBand.Skin(Black, plate), PartBand.Flat(Grey) });
                at.Face(ring(.8, deep), Graphite);
                at.Face(PartsSolid.Backwards(ring(.8, -deep)), Graphite);
                // The ribs lean to the back, and the one on top stands highest.
                at.Bar(P(0, port, 0), P(0, rib * 1.35, -pitch * .22), Along, port * .16, deep, Gold, .35);
                foreach (int x in Both) at.Bar(P(x * port, 0, 0), P(x * rib * 1.2, -port * .35, -pitch * .16), Back, port * .16, deep, Grey, .45);
            }
            foreach (int x in Both) s.Bar(P(x * port * 1.02, -port * 1.02, -body * .96), P(x * port * 1.02, -port * 1.02, body * .96), Back, port * .12, port * .12, Gold);
            s.PortsAtEnds("start", "end", half, port, port * .6);
            s.BoxBlock(P(-port * 1.2, -port * 1.2, -half), P(port * 1.2, port * 1.2, half));
        }

        /// <summary>The edges of a cube, with room for something inside.</summary>
        public static void Cage(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .16), body = r - port * .5, thick = r * .07, at = body - thick, plate = r * .01;
            PartBand bar = PartBand.Alternate(PartBand.Skin(Graphite, plate, 3), PartBand.Flat(WhiteLight));
            for (int axis = 0; axis < 3; axis++)
                foreach (int a in Both)
                    foreach (int b in Both)
                    {
                        Vec3 way = axis == 0 ? Along : axis == 1 ? Back : Out, side = axis == 0 ? P(0, a * at, b * at) : axis == 1 ? P(a * at, 0, b * at) : P(a * at, b * at, 0), up = axis == 1 ? Out : Back;
                        if (s.Level == 2) s.Bar(side - way * at, side + way * at, up, thick * .8, thick * .8, Graphite);
                        else foreach (int end in Both) s.Beam(side, side + way * (at * end), up, thick * .8, thick * .8, thick * .8, thick * .8, bar);   // the same to both sides
                        s.In(side, way, up).BoxBlock(P(-thick, -thick, -body), P(thick, thick, body));
                    }
            foreach (int x in Both) foreach (int y in Both) foreach (int z in Both) s.Moved(x * at, y * at, 0).Block(0, 0, thick, thick, z * at - thick, z * at + thick, PartBand.Plates(Gold, plate), PartBand.Flat(Gold), Gold);
            // Crossed struts on four sides carry the ports. The front and the back stay open.
            foreach ((string name, Vec3 way) in new[] { ("right", Along), ("top", Back), ("left", -Along), ("bottom", -Back) })
            {
                PartsSolid side = s.In(Vec3.Zero, way, Out);
                for (int i = 0; i < 4; i++) side.Turned((i + .5) / 4.0).Bar(P(port * .6, 0, at), P(at * Math.Sqrt(2.0), 0, at), Out, thick * .5, thick * .5, Grey);
                side.Prism(8, port * 1.4, at - thick * .7, body, PartBand.Flat(Gold), PartBand.Flat(Graphite));
                side.Moved(0, 0, r).Port(name, port, port * .6);
                side.BoxBlock(P(-at, -at, at - thick), P(at, at, at + thick));
            }
        }

        /// <summary>A ball made of struts only.</summary>
        public static void Geodesic(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .16), body = r - port * .5, thick = body * .022;
            PartsSolid u = s.Upright();
            var points = new List<Vec3> { Out };
            foreach (int ring in new[] { 1, -1 })
                for (int i = 0; i < 5; i++)
                {
                    double a = 2.0 * Math.PI * (i / 5.0 + .25 + (ring < 0 ? .1 : 0));
                    points.Add(P(Math.Cos(a) * 2.0, Math.Sin(a) * 2.0, ring) * (1.0 / Math.Sqrt(5.0)));
                }
            points.Add(-Out);
            const double Edge = 1.1;   // two points with an edge between them are closer than this, and all others are not
            if (s.Level < 2)
            {
                int first = points.Count;
                for (int i = 0; i < first; i++)
                    for (int k = i + 1; k < first; k++)
                        if ((points[i] - points[k]).Length < Edge) points.Add((points[i] + points[k]).Normalized());
            }
            double reach = s.Level < 2 ? .65 : Edge;
            for (int i = 0; i < points.Count; i++)
            {
                for (int k = i + 1; k < points.Count; k++)
                    if ((points[i] - points[k]).Length < reach) u.Bar(points[i] * body, points[k] * body, points[i] + points[k], thick, thick, i < 12 ? White : Grey);
                if (s.Level == 2 || Math.Abs(points[i].Z) > .99) continue;
                Vec3 up = Math.Abs(points[i].Z) > .9 ? Back : Out;
                u.In(points[i] * body, points[i], up).Prism(6, thick * 2.2, -thick * 1.4, thick * 1.6, PartBand.Flat(i < 12 ? Gold : Graphite), PartBand.Flat(i < 12 ? WhiteLight : Graphite), Graphite);
            }
            foreach (int z in Both)
            {
                PartsSolid pole = u.In(Vec3.Zero, Out * z, Back);
                pole.Prism(8, port * 1.5, body - port * .3, body + port * .1, PartBand.Flat(Gold), PartBand.Flat(Graphite));
                pole.Moved(0, 0, r).Port(z > 0 ? "top" : "bottom", port, port * .5);
            }
            u.BallBlock(body);
        }

        /// <summary>A round frame with eight ports on its outside.</summary>
        public static void DockingRing(PartsSolid s, double size, double joint)
        {
            double r = size / 2.0, port = Math.Min(joint / 2.0, r * .13), body = r - port * .5, deep = r * .2, high = Math.Max(r * .13, port * 1.1), plate = r * .01, inner = body - deep;
            PartsSolid u = s.Upright();
            PartBand slope = PartBand.Flat(Grey), flat = PartBand.Skin(Graphite, plate, 1, 1);
            u.Round(32, new[] { body, -high * .7, body, high * .7, body - deep * .2, high, inner + deep * .2, high, inner, high * .7, inner, -high * .7, inner + deep * .2, -high, body - deep * .2, -high, body, -high * .7 },
                    PartBand.Skin(Black, plate, 2), slope, flat, slope, PartBand.Lamps(WhiteLight, Graphite, high * .4, plate), slope, flat, slope);
            string[] names = { "right", "backright", "back", "backleft", "left", "frontleft", "front", "frontright" };
            for (int i = 0; i < 8; i++)
            {
                PartsSolid side = u.Turned(i / 8.0);
                side.In(P(r, 0, 0), Along, Out).Port(names[i], port, port * .6 + r * .03);
                PartsSolid clasp = u.Turned((i + .5) / 8.0);
                clasp.Block(body - deep / 2.0, 0, deep * .62, r * .045, -high * 1.12, high * 1.12, PartBand.Flat(Gold), PartBand.Flat(Gold), Gold);
            }
            u.RingBlock(16, inner * .99, body, -high, high);
        }
    }
}
