using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>How one band of a body is covered. Distances are in metres.</summary>
    public sealed class PartBand
    {
        public string Material;
        /// <summary>How far the plates stand out. Zero gives plain flat faces.</summary>
        public double Height;
        /// <summary>The groove round each plate.</summary>
        public double Gap;
        /// <summary>What lies under the plates and shows in the grooves.</summary>
        public string Floor = PartsMaterials.Groove;
        public int Along = 1, Across = 1;
        /// <summary>A lamp is a small raised plate in a wide frame. It stays at every level of detail.</summary>
        public bool IsLamp;
        /// <summary>The socket that these faces close off.</summary>
        public string Socket;
        /// <summary>Another material for some plates, from the side and the share of the way along (0 to 1). Null keeps Material.</summary>
        public Func<int, double, string> Pick;
        /// <summary>Another band for some sides.</summary>
        public Func<int, PartBand> BySide;

        public static PartBand Flat(string material) { return new PartBand { Material = material }; }

        public static PartBand Plates(string material, double height, int along = 1, int across = 1)
        {
            return new PartBand { Material = material, Height = height, Gap = height * 0.7, Along = along, Across = across };
        }

        public static PartBand Lamps(string material, string frame, double border, double height, int along = 1)
        {
            return new PartBand { Material = material, Floor = frame, Height = height, Gap = border, Along = along, IsLamp = true };
        }

        /// <summary>One band for the sides that face along an axis, and another for the slanted sides between them.</summary>
        public static PartBand Alternate(PartBand straight, PartBand slanted)
        {
            return new PartBand { BySide = i => i % 2 == 0 ? straight : slanted };
        }
    }

    /// <summary>
    /// Builds the shape of a part out of flat faces. Level 0 has plates with thickness and grooves. Level 1 keeps the outline
    /// without the thickness. Level 2 also has fewer sides.
    /// </summary>
    public sealed class PartsSolid
    {
        private const int FewestRoundSides = 12;
        private const double BevelShare = 0.6, WidestGap = 0.3, WidestLampGap = 0.8, WidestBevel = 0.15;
        private const double CollarRadius = 1.22, CollarEdge = 0.34, CollarNeck = 0.12, CollarBack = 0.2, CollarBackRadius = 0.7, ShallowestCollar = 0.5;   // in port sizes

        public readonly int Level;
        private readonly DesignPlacement _place;
        private readonly List<PartFace> _faces;
        private readonly List<PartSocket> _sockets;
        private readonly List<PartPad> _pads;
        private readonly List<PartBlock> _blocks;

        public PartsSolid(int level)
            : this(level, DesignPlacement.Identity, new List<PartFace>(), new List<PartSocket>(), new List<PartPad>(), new List<PartBlock>()) { }

        private PartsSolid(int level, DesignPlacement place, List<PartFace> faces, List<PartSocket> sockets, List<PartPad> pads, List<PartBlock> blocks)
        {
            Level = level;
            _place = place;
            _faces = faces;
            _sockets = sockets;
            _pads = pads;
            _blocks = blocks;
        }

        /// <summary>The same part, but everything added through this one is moved and turned.</summary>
        public PartsSolid In(DesignPlacement place) { return new PartsSolid(Level, _place.Of(place), _faces, _sockets, _pads, _blocks); }

        public PartsSolid In(Vec3 at, Vec3 facing, Vec3 up) { return In(DesignPlacement.Facing(at, facing, up)); }

        /// <summary>For bodies that stand upright: local Z is the part's up, local X stays X, and local -Y is the part's Z.</summary>
        public PartsSolid Upright() { return In(Vec3.Zero, new Vec3(0, 1, 0), new Vec3(0, 0, -1)); }

        public PartShape Finish(char? turns = null)
        {
            return new PartShape(_faces, _sockets, _pads, _blocks.Count > 0 ? _blocks : new List<PartBlock> { BlockAroundFaces() }, turns);
        }

        // ---- Faces ----

        public int Face(Vec3[] corners, string material, PartFaceRole role = PartFaceRole.Surface, int owner = -1, string socket = null)
        {
            return AddPlaced(Placed(corners), material, role, owner, socket);
        }

        private Vec3[] Placed(Vec3[] corners)
        {
            var placed = new Vec3[corners.Length];
            for (int i = 0; i < corners.Length; i++) placed[i] = _place.Point(corners[i]);
            return placed;
        }

        private int AddPlaced(Vec3[] corners, string material, PartFaceRole role = PartFaceRole.Surface, int owner = -1, string socket = null)
        {
            _faces.Add(new PartFace(corners, material, role, owner, socket));
            return _faces.Count - 1;
        }

        /// <summary>One plate on an outline. floor is the layer under it, or null if that is there already.</summary>
        public void Plate(Vec3[] outline, string material, double height, double gap, string floor = PartsMaterials.Groove, bool isLamp = false)
        {
            outline = Placed(outline);   // once for all faces of the plate, because large parts have thousands
            if (height <= 0.0 || (Level > 0 && !isLamp)) { AddPlaced(outline, material); return; }
            Vec3[] inward = PartsOutline.Inward(outline);
            double inner = PartsOutline.InnerRadius(outline, inward);
            double start = Math.Min(gap, inner * (isLamp ? WidestLampGap : WidestGap)), bevel = Math.Min(height * BevelShare, inner * WidestBevel);
            if (floor != null) AddPlaced(outline, floor, isLamp ? PartFaceRole.Surface : PartFaceRole.Floor);
            Vec3 lift = PartsOutline.Normal(outline) * height;
            Vec3[] low = PartsOutline.InsetSafely(outline, inward, start), high = PartsOutline.InsetSafely(low, inward, bevel);
            if (high == low) high = (Vec3[])low.Clone();
            for (int i = 0; i < high.Length; i++) high[i] += lift;
            int top = AddPlaced(high, material);
            if (Level > 0) return;
            for (int i = 0; i < low.Length; i++)
            {
                int j = i + 1 == low.Length ? 0 : i + 1;
                AddPlaced(new[] { low[i], low[j], high[j], high[i] }, material, PartFaceRole.Side, top);
            }
        }

        // ---- Bodies ----

        /// <summary>The walls between outlines that follow each other along +Z. sideStep tells how many sides of the detailed shape each side stands for.</summary>
        public void Loft(Vec3[][] rings, PartBand[] bands, int sideStep = 1)
        {
            for (int b = 0; b < rings.Length - 1; b++)
                for (int i = 0; i < rings[b].Length; i++)
                {
                    int j = (i + 1) % rings[b].Length, side = i * sideStep;
                    PartBand band = bands[b % bands.Length];
                    if (band.BySide != null) band = band.BySide(side);
                    Wall(new[] { rings[b][i], rings[b][j], rings[b + 1][j], rings[b + 1][i] }, band, side);
                }
        }

        private void Wall(Vec3[] q, PartBand band, int side)
        {
            if (band.Height <= 0.0) { Face(q, band.Material, PartFaceRole.Surface, -1, band.Socket); return; }
            bool keepsCells = band.IsLamp || band.Pick != null;
            int along = Level == 0 ? band.Along : Level == 1 && keepsCells ? (band.Along + 1) / 2 : 1;
            int across = Level == 0 ? band.Across : 1;
            bool sharedFloor = Level == 0 && !band.IsLamp;
            if (sharedFloor) Face(q, band.Floor, PartFaceRole.Floor);
            for (int v = 0; v < along; v++)
                for (int u = 0; u < across; u++)
                {
                    double u0 = (double)u / across, u1 = (u + 1.0) / across, v0 = (double)v / along, v1 = (v + 1.0) / along;
                    string material = band.Pick == null ? null : band.Pick(side, (v + 0.5) / along);
                    Plate(new[] { On(q, u0, v0), On(q, u1, v0), On(q, u1, v1), On(q, u0, v1) }, material ?? band.Material,
                          band.Height, band.Gap, sharedFloor ? null : band.Floor, band.IsLamp);
                }
        }

        private static Vec3 On(Vec3[] q, double u, double v)
        {
            return (q[0] * (1.0 - u) + q[1] * u) * (1.0 - v) + (q[3] * (1.0 - u) + q[2] * u) * v;
        }

        /// <summary>The number of sides a round body has at this level. An odd number would make the left and the right differ.</summary>
        private int Sides(int sides)
        {
            int fewer = sides >> Level;
            return sides <= FewestRoundSides ? sides : fewer < FewestRoundSides || fewer % 2 == 1 ? FewestRoundSides : fewer;
        }

        /// <summary>
        /// A body that goes round the Z axis. profile holds radius and height in turn. Going up it faces outward, and a profile
        /// that ends where it starts makes a ring.
        /// </summary>
        public void Round(int sides, double[] profile, params PartBand[] bands)
        {
            int n = Sides(sides);
            var rings = new Vec3[profile.Length / 2][];
            for (int i = 0; i < rings.Length; i++) rings[i] = PartsOutline.Regular(n, profile[2 * i], profile[2 * i + 1]);
            Loft(rings, bands, sides / n);
        }

        /// <summary>A beam with cut corners from one point to another. start and end are half the width and half the height there.</summary>
        public void Beam(Vec3 from, Vec3 to, Vec3 up, double width, double height, double endWidth, double endHeight, PartBand band, bool capped = false)
        {
            PartsSolid s = In(from, to - from, up);
            double length = (to - from).Length;
            Vec3[] a = PartsOutline.CutBox(width, height, Math.Min(width, height) * 0.5, 0.0);
            Vec3[] b = PartsOutline.CutBox(endWidth, endHeight, Math.Min(endWidth, endHeight) * 0.5, length);
            s.Loft(new[] { a, b }, new[] { band });
            if (!capped) return;
            string material = band.Material ?? PartsMaterials.Graphite;
            s.Face(Backwards(a), material);
            s.Face(b, material);
        }

        /// <summary>A flat slab from an outline that lies at its back. rim is the material of its edge. The side called open gets none, because another slab goes on there.</summary>
        public void Slab(Vec3[] back, double thickness, PartBand faces, string rim, int open = -1)
        {
            Vec3 lift = PartsOutline.Normal(back) * thickness;
            var front = new Vec3[back.Length];
            for (int i = 0; i < back.Length; i++) front[i] = back[i] + lift;
            for (int i = 0; i < back.Length; i++)
            {
                if (i == open) continue;
                int j = (i + 1) % back.Length;
                Face(new[] { back[i], back[j], front[j], front[i] }, rim);
            }
            Cover(front, faces);
            Cover(Backwards(back), faces);
        }

        /// <summary>One flat face with a band on it. On four corners, the first side runs across and the second along.</summary>
        public void Cover(Vec3[] outline, PartBand band)
        {
            if (outline.Length == 4) Wall(outline, band, 0);
            else Plate(outline, band.Material, band.Height, band.Gap, band.Floor, band.IsLamp);
        }

        /// <summary>A plain rectangle as an outline, from its middle and half its size.</summary>
        public static Vec3[] Rectangle(double x, double y, double halfX, double halfY, double z)
        {
            return new[] { new Vec3(x + halfX, y - halfY, z), new Vec3(x + halfX, y + halfY, z), new Vec3(x - halfX, y + halfY, z), new Vec3(x - halfX, y - halfY, z) };
        }

        /// <summary>A plain box that stands on a surface, open at the bottom. taper is the size of the roof as a share of the foot.</summary>
        public void Box(double x, double y, double halfX, double halfY, double low, double high, string walls, PartBand roof, double taper = 1.0)
        {
            Vec3[] top = Rectangle(x, y, halfX * taper, halfY * taper, high);
            Loft(new[] { Rectangle(x, y, halfX, halfY, low), top }, new[] { PartBand.Flat(walls) });
            Cover(top, roof);
        }

        /// <summary>A plain closed bar with four sides. width and height are half of its size; end is the share of that at the far end.</summary>
        public void Bar(Vec3 from, Vec3 to, Vec3 up, double width, double height, string material, double end = 1.0)
        {
            PartsSolid s = In(from, to - from, up);
            Vec3[] a = Rectangle(0, 0, width, height, 0), b = Rectangle(0, 0, width * end, height * end, (to - from).Length);
            s.Loft(new[] { a, b }, new[] { PartBand.Flat(material) });
            s.Face(Backwards(a), material);
            s.Face(b, material);
        }

        /// <summary>A pipe along a path that lies in one plane. side stands on that plane. The corners are mitred, so all faces are flat. The ends are open.</summary>
        public void Tube(Vec3[] path, Vec3 side, double radius, int sides, string material)
        {
            var rings = new Vec3[path.Length][];
            for (int i = 0; i < path.Length; i++)
            {
                Vec3 before = (path[Math.Max(i, 1)] - path[Math.Max(i, 1) - 1]).Normalized(), after = (path[Math.Min(i + 1, path.Length - 1)] - path[Math.Min(i + 1, path.Length - 1) - 1]).Normalized();
                Vec3 along = (before + after).Normalized(), lift = Geometry.Cross(along, side) / along.Dot(before);
                rings[i] = new Vec3[sides];
                for (int k = 0; k < sides; k++)
                {
                    double a = 2.0 * Math.PI * (k + 0.5) / sides;
                    rings[i][k] = path[i] + side * (radius * Math.Cos(a)) + lift * (radius * Math.Sin(a));
                }
            }
            Loft(rings, new[] { PartBand.Flat(material) });
        }

        public static Vec3[] Backwards(Vec3[] ring)
        {
            var turned = (Vec3[])ring.Clone();
            Array.Reverse(turned);
            return turned;
        }

        // ---- Sockets, pads and blocks ----

        public void Socket(string name, double size, SocketKind kind = SocketKind.Port, bool onlyCarries = false)
        {
            _sockets.Add(new PartSocket(name, _place.At, _place.Z, _place.Y, size, kind, onlyCarries));
        }

        /// <summary>An eight-sided coupling that looks along +Z, with its face at the origin and its collar going back by depth.</summary>
        public void Port(string name, double size, double depth, bool onlyCarries = false)
        {
            double back = -Math.Max(depth, size * ShallowestCollar), end = back - size * CollarBack;
            if (Level == 2) Round(8, new[] { size * CollarBackRadius, end, size, back, size, 0.0 }, PartBand.Flat(PartsMaterials.Graphite));
            else
            {
                double wide = size * CollarRadius, edge = -size * CollarEdge, neck = -size * CollarNeck;
                Round(8, new[] { size * CollarBackRadius, end, wide, back, wide, edge, size, neck, size, 0.0 },
                      PartBand.Flat(PartsMaterials.Graphite), PartBand.Flat(PartsMaterials.Grey), PartBand.Flat(PartsMaterials.Grey), PartBand.Flat(PartsMaterials.WhiteLight));
            }
            Face(Backwards(PartsOutline.Regular(8, size * CollarBackRadius, end)), PartsMaterials.Graphite);
            Face(PartsOutline.Regular(8, size, 0.0), PartsMaterials.Graphite, PartFaceRole.Surface, -1, name);
            Socket(name, size, SocketKind.Port, onlyCarries);
        }

        /// <summary>Two ports on the Z axis that look away from each other, called start (-Z) and end (+Z).</summary>
        public void PortsAtEnds(string start, string end, double half, double size, double depth)
        {
            In(new Vec3(0, 0, -half), new Vec3(0, 0, -1), new Vec3(0, 1, 0)).Port(start, size, depth);
            In(DesignPlacement.MovedTo(new Vec3(0, 0, half))).Port(end, size, depth);
        }

        public void Pad(Vec3 at, Vec3 outward, Vec3 forward)
        {
            _pads.Add(new PartPad(_place.Point(at), _place.Direction(outward), _place.Direction(forward)));
        }

        public void BallBlock(double radius) { _blocks.Add(new PartBlock(_place, new Vec3(radius, radius, radius), true)); }

        /// <summary>A box from low to high, along the local axes.</summary>
        public void BoxBlock(Vec3 low, Vec3 high)
        {
            _blocks.Add(new PartBlock(_place.Of(DesignPlacement.MovedTo((low + high) * 0.5)), (high - low) * 0.5, false));
        }

        /// <summary>A ring round Z as boxes, so that what lies in its opening does not count as touching it. A side faces +X.</summary>
        public void RingBlock(int sides, double inner, double outer, double low, double high)
        {
            double half = outer * Math.Sin(Math.PI / sides);
            for (int i = 0; i < sides; i++)
                In(DesignPlacement.TurnedRoundZ(2.0 * Math.PI * i / sides)).BoxBlock(new Vec3(inner, -half, low), new Vec3(outer * Math.Cos(Math.PI / sides), half, high));
        }

        /// <summary>The spokes of a wheel round Z, as boxes. The first one runs along +X.</summary>
        public void SpokeBlocks(int count, double from, double to, double width, double height)
        {
            for (int i = 0; i < count; i++)
                In(DesignPlacement.TurnedRoundZ(2.0 * Math.PI * i / count)).BoxBlock(new Vec3(from, -width, -height), new Vec3(to, width, height));
        }

        /// <summary>A round body along Z, as three boxes that together stay inside it.</summary>
        public void RoundBlock(double radius, double low, double high)
        {
            foreach (double angle in new[] { Math.PI / 8.0, Math.PI / 4.0, Math.PI * 3.0 / 8.0 })
            {
                double x = radius * Math.Cos(angle), y = radius * Math.Sin(angle);
                BoxBlock(new Vec3(-x, -y, low), new Vec3(x, y, high));
            }
        }

        private PartBlock BlockAroundFaces()
        {
            Vec3 low, high;
            PartsOutline.Bounds(_faces, out low, out high);
            return new PartBlock(DesignPlacement.MovedTo((low + high) * 0.5), (high - low) * 0.5, false);
        }
    }
}
