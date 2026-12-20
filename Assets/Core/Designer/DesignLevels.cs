using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>A bit of a design that is drawn and moved as one. It holds whole materials where it can, and not whole parts.</summary>
    public sealed class DesignPiece
    {
        public readonly string Name;
        /// <summary>How it turns, or null if it stands still. Pieces that turn together share one spin.</summary>
        public readonly DesignSpin Spin;
        public readonly IReadOnlyList<PaintedLayer> Layers;
        public readonly IReadOnlyList<DecalLayer> Decals;

        public DesignPiece(string name, DesignSpin spin, IReadOnlyList<PaintedLayer> layers, IReadOnlyList<DecalLayer> decals)
        {
            Name = name;
            Spin = spin;
            Layers = layers;
            Decals = decals;
        }
    }

    /// <summary>
    /// Makes a finished station out of a design file, at every level of detail, to show it in flight. It takes a while, so the
    /// game does it on another thread. No Unity code, so it can be tested.
    /// </summary>
    public static class DesignLevels
    {
        private const string StandingName = "standing";
        /// <summary>A mesh with about this many corners is made within a few milliseconds. More go into another piece, so that the flight does not stutter.</summary>
        private const int MostCorners = 12000;

        /// <summary>
        /// The pieces of a station for each level, most detailed first. Returns false, with what is wrong, if the text is not a
        /// design of a station.
        /// </summary>
        public static bool TryBuild(string text, out List<List<DesignPiece>> levels, out string problem)
        {
            levels = null;
            Design design;
            if (!DesignFile.TryRead(text, out design, out problem)) return false;
            if (design.Kind != DesignKind.Station) problem = "This design is not a station.";
            else if (design.Parts.Count == 0) problem = "This design has no parts.";
            if (problem != null) return false;
            levels = Build(design);
            return true;
        }

        private static List<List<DesignPiece>> Build(Design design)
        {
            PaintBook book = PaintBook.Load(design.Paint);
            List<PlacedPart> parts = DesignSteps.Build(design, 0);
            Surface detailed = DesignSurface.Of(parts);
            Dictionary<string, DesignSpin> spins = SpinsOf(parts);

            var levels = new List<List<DesignPiece>> { Pieces(design, parts, detailed, book, spins, true) };
            for (int level = 1; level < PartsLibrary.Levels; level++)
            {
                parts = DesignSteps.Build(design, level);
                Surface simple = DesignSurface.Of(parts);
                levels.Add(Pieces(design, parts, simple, book.For(detailed, simple), spins, false));
            }
            return levels;
        }

        // ---- What turns ----

        /// <summary>
        /// The spin of every part that turns by itself. The closest level decides for all of them: a simpler ring is a little
        /// smaller, so it would turn at another speed and jump when the levels change.
        /// </summary>
        private static Dictionary<string, DesignSpin> SpinsOf(IEnumerable<PlacedPart> parts)
        {
            var spins = new Dictionary<string, DesignSpin>();
            foreach (PlacedPart part in parts)
            {
                DesignSpin spin = DesignSpin.Of(part);
                if (spin != null) spins[part.Part.Id] = spin;
            }
            return spins;
        }

        /// <summary>The part whose turning moves this one, which can be the part itself, or null if it stands still.</summary>
        private static string MovedBy(PlacedPart part) { return part.RidesOn ?? (part.Shape.Turns != null ? part.Part.Id : null); }

        // ---- Pieces ----

        /// <summary>
        /// All that moves alike becomes one set of layers: everything that stands still, and each part that turns with what it
        /// carries. So there is little to draw for each material, however many parts there are.
        /// </summary>
        private static List<DesignPiece> Pieces(Design design, List<PlacedPart> parts, Surface surface, PaintBook book, Dictionary<string, DesignSpin> spins, bool withTrims)
        {
            double size = DesignSurface.UsualSize(design.Kind);
            Dictionary<string, List<DecalLayer>> decalsOf = DecalMesh.Build(design, parts, surface);
            var groups = new Dictionary<string, string>();   // by part
            var faces = new Dictionary<string, List<SurfaceFace>>();
            var decals = new Dictionary<string, List<DecalLayer>>();
            foreach (PlacedPart part in parts)
            {
                string group = MovedBy(part) ?? StandingName;
                groups[part.Part.Id] = group;
                if (!faces.ContainsKey(group))
                {
                    faces[group] = new List<SurfaceFace>();
                    decals[group] = new List<DecalLayer>();
                }
                List<DecalLayer> own;
                if (decalsOf.TryGetValue(part.Part.Id, out own)) AddDecals(decals[group], own);
            }
            foreach (SurfaceFace face in surface.Faces) faces[groups[face.Part]].Add(face);

            var pieces = new List<DesignPiece>();
            foreach (KeyValuePair<string, List<SurfaceFace>> group in faces)
            {
                DesignSpin spin;
                spins.TryGetValue(group.Key, out spin);
                foreach (List<PaintedLayer> layers in InPortions(PaintedMesh.Build(group.Value, book, size, withTrims))) pieces.Add(new DesignPiece(group.Key, spin, layers, new DecalLayer[0]));
                if (decals[group.Key].Count > 0) pieces.Add(new DesignPiece(group.Key, spin, new PaintedLayer[0], decals[group.Key]));
            }
            return pieces;
        }

        private static void AddDecals(List<DecalLayer> all, List<DecalLayer> more)
        {
            foreach (DecalLayer layer in more)
            {
                DecalLayer same = all.Find(l => l.Picture == layer.Picture && l.Colour == layer.Colour && l.Storey == layer.Storey);
                if (same == null) all.Add(same = new DecalLayer(layer.Picture, layer.Colour, layer.Storey));
                AddCorners(same.Shape, layer.Shape, 0, layer.Shape.Places.Count, layer.Shape.Triangles);
            }
        }

        // ---- Portions ----

        /// <summary>Shares layers out over as few meshes as MostCorners allows. Only a layer that is too large by itself is split.</summary>
        private static List<List<PaintedLayer>> InPortions(List<PaintedLayer> layers)
        {
            var portions = new List<List<PaintedLayer>>();
            int corners = 0;
            foreach (PaintedLayer whole in layers)
                foreach (PaintedLayer layer in Split(whole))
                {
                    if (portions.Count == 0 || corners + layer.Places.Count > MostCorners)
                    {
                        portions.Add(new List<PaintedLayer>());
                        corners = 0;
                    }
                    portions[portions.Count - 1].Add(layer);
                    corners += layer.Places.Count;
                }
            return portions;
        }

        /// <summary>The layers are lists of faces, one after the other, and every triangle starts at the first corner of its face. So a layer is only cut where a new face starts.</summary>
        private static List<PaintedLayer> Split(PaintedLayer whole)
        {
            if (whole.Places.Count <= MostCorners) return new List<PaintedLayer> { whole };
            var split = new List<PaintedLayer>();
            var triangles = new List<int>();
            int start = 0;
            for (int t = 0; t < whole.Triangles.Count; t += 3)
            {
                int face = whole.Triangles[t];
                if (face - start >= MostCorners)
                {
                    split.Add(Portion(whole, start, face, triangles));
                    triangles.Clear();
                    start = face;
                }
                for (int i = 0; i < 3; i++) triangles.Add(whole.Triangles[t + i]);
            }
            split.Add(Portion(whole, start, whole.Places.Count, triangles));
            return split;
        }

        private static PaintedLayer Portion(PaintedLayer whole, int start, int end, List<int> triangles)
        {
            var portion = new PaintedLayer(whole.Style, whole.Colour);
            AddCorners(portion, whole, start, end, triangles);
            return portion;
        }

        /// <summary>Adds the corners from start up to end of one layer to another one, with the triangles between them.</summary>
        private static void AddCorners(PaintedLayer to, PaintedLayer from, int start, int end, List<int> triangles)
        {
            int moved = to.Places.Count - start;
            to.Places.AddRange(from.Places.GetRange(start, end - start));
            to.Normals.AddRange(from.Normals.GetRange(start, end - start));
            to.PicturePoints.AddRange(from.PicturePoints.GetRange(start, end - start));
            foreach (int corner in triangles) to.Triangles.Add(corner + moved);
        }
    }
}
