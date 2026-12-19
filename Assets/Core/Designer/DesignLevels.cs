using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>Some parts of a design that are drawn and moved as one.</summary>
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

            var levels = new List<List<DesignPiece>> { Pieces(design, parts, detailed, book, ByBody(parts), spins, true) };
            for (int level = 1; level < PartsLibrary.Levels; level++)
            {
                parts = DesignSteps.Build(design, level);
                Surface simple = DesignSurface.Of(parts);
                levels.Add(Pieces(design, parts, simple, book.For(detailed, simple), ByMovement(parts), spins, false));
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

        // ---- Which parts make one piece ----

        /// <summary>
        /// For close by: a piece for every part, so that the parts out of view need not be drawn. Small details join the part
        /// they stand on, because a design can have hundreds of them.
        /// </summary>
        private static Dictionary<string, string> ByBody(IEnumerable<PlacedPart> parts)
        {
            var pieces = new Dictionary<string, string>();
            foreach (PlacedPart part in parts)
                pieces[part.Part.Id] = PartsLibrary.Find(part.Part.Type).IsDetail ? pieces[part.Part.At.Part] : part.Part.Id;
            return pieces;
        }

        /// <summary>For further away, where all of it is in view at once: one piece for all that stands still, and one for each part that turns, with what it carries.</summary>
        private static Dictionary<string, string> ByMovement(IEnumerable<PlacedPart> parts)
        {
            var pieces = new Dictionary<string, string>();
            foreach (PlacedPart part in parts) pieces[part.Part.Id] = MovedBy(part) ?? StandingName;
            return pieces;
        }

        /// <summary>pieceOf gives the name of the piece for every part. All parts of one piece have to move alike.</summary>
        private static List<DesignPiece> Pieces(Design design, List<PlacedPart> parts, Surface surface, PaintBook book, Dictionary<string, string> pieceOf, Dictionary<string, DesignSpin> spins, bool withTrims)
        {
            double size = DesignSurface.UsualSize(design.Kind);
            Dictionary<string, List<DecalLayer>> decalsOf = DecalMesh.Build(design, parts, surface);
            var order = new List<string>();
            var movers = new Dictionary<string, string>();
            var faces = new Dictionary<string, List<SurfaceFace>>();
            var decals = new Dictionary<string, List<DecalLayer>>();
            foreach (PlacedPart part in parts)
            {
                string piece = pieceOf[part.Part.Id];
                if (!faces.ContainsKey(piece))
                {
                    order.Add(piece);
                    movers[piece] = MovedBy(part);
                    faces[piece] = new List<SurfaceFace>();
                    decals[piece] = new List<DecalLayer>();
                }
                List<DecalLayer> own;
                if (decalsOf.TryGetValue(part.Part.Id, out own)) decals[piece].AddRange(own);
            }
            foreach (SurfaceFace face in surface.Faces) faces[pieceOf[face.Part]].Add(face);

            var pieces = new List<DesignPiece>();
            foreach (string piece in order)
                pieces.Add(new DesignPiece(piece, movers[piece] != null ? spins[movers[piece]] : null, PaintedMesh.Build(faces[piece], book, size, withTrims), decals[piece]));
            return pieces;
        }
    }
}
