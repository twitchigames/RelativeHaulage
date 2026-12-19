using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>All pieces of decals on one part that share a picture and a colour.</summary>
    public sealed class DecalLayer
    {
        /// <summary>The name of the player's picture file, or null for the sheet that comes with the game.</summary>
        public readonly string Picture;
        public readonly int Colour;
        /// <summary>0 for decals on the bare surface, 1 for decals that lie over those, and so on. A higher one is drawn later.</summary>
        public readonly int Storey;
        /// <summary>The triangles, in the axes of the design. Its style has no meaning here.</summary>
        public readonly PaintedLayer Shape;

        public DecalLayer(string picture, int colour, int storey)
        {
            Picture = picture;
            Colour = colour;
            Storey = storey;
            Shape = new PaintedLayer(PaintStyle.Smooth, colour);
        }
    }

    /// <summary>Turns decals into triangles that lie just above the painted surface.</summary>
    public static class DecalMesh
    {
        // High enough not to flicker with the surface from as far away as a decal can be read, and too low to see.
        private const double LiftShare = 1.0 / 20000.0;
        public const int MostStoreys = 50;

        /// <summary>
        /// The decals of a whole design, as layers by the id of the part that they lie on. A part without decals is not in it.
        /// parts and surface are the design at the level of detail that is shown, from DesignSteps.Build and DesignSurface.Of.
        /// Safe to call from another thread.
        /// </summary>
        public static Dictionary<string, List<DecalLayer>> Build(Design design, IEnumerable<PlacedPart> parts, Surface surface)
        {
            var patches = new List<DecalPatch>();
            if (design.Decals.Count > 0)
            {
                var ground = new DecalGround(parts, surface);
                foreach (Decal decal in design.Decals) patches.Add(ground.Cut(decal));
            }
            return Build(patches, DesignSurface.UsualSize(design.Kind));
        }

        /// <summary>The same for decals that are cut already. size is how large designs of this kind usually are.</summary>
        public static Dictionary<string, List<DecalLayer>> Build(IReadOnlyList<DecalPatch> patches, double size)
        {
            var byPart = new Dictionary<string, List<DecalLayer>>();
            var placed = new List<(Vec3 low, Vec3 high, int storey)>();
            foreach (DecalPatch patch in patches)
            {
                if (patch.Pieces.Count == 0) continue;
                int storey = StoreyOf(patch, placed);
                string picture = patch.Decal.Source == DecalSource.Picture ? patch.Decal.Name : null;
                foreach (DecalPiece piece in patch.Pieces)
                {
                    Vec3 lift = piece.Face.Normal * (size * LiftShare);
                    LayerFor(byPart, piece.Face.Part, picture, patch.Decal.Colour, storey).Shape.Add(Array.ConvertAll(piece.Corners, c => c + lift), piece.Face.Normal, piece.PicturePoints);
                }
            }
            foreach (List<DecalLayer> layers in byPart.Values) layers.Sort((a, b) => a.Storey.CompareTo(b.Storey));
            return byPart;
        }

        /// <summary>One above everything that was placed before and that this decal may touch.</summary>
        private static int StoreyOf(DecalPatch patch, List<(Vec3 low, Vec3 high, int storey)> placed)
        {
            Vec3 low = patch.Pieces[0].Corners[0], high = low;
            foreach (DecalPiece piece in patch.Pieces)
                foreach (Vec3 c in piece.Corners)
                {
                    low = new Vec3(Math.Min(low.X, c.X), Math.Min(low.Y, c.Y), Math.Min(low.Z, c.Z));
                    high = new Vec3(Math.Max(high.X, c.X), Math.Max(high.Y, c.Y), Math.Max(high.Z, c.Z));
                }
            int storey = 0;
            foreach ((Vec3 otherLow, Vec3 otherHigh, int other) in placed)
                if (low.X <= otherHigh.X && otherLow.X <= high.X && low.Y <= otherHigh.Y && otherLow.Y <= high.Y && low.Z <= otherHigh.Z && otherLow.Z <= high.Z)
                    storey = Math.Max(storey, Math.Min(MostStoreys - 1, other + 1));
            placed.Add((low, high, storey));
            return storey;
        }

        private static DecalLayer LayerFor(Dictionary<string, List<DecalLayer>> byPart, string part, string picture, int colour, int storey)
        {
            List<DecalLayer> layers;
            if (!byPart.TryGetValue(part, out layers)) byPart[part] = layers = new List<DecalLayer>();
            foreach (DecalLayer layer in layers) if (layer.Picture == picture && layer.Colour == colour && layer.Storey == storey) return layer;
            var made = new DecalLayer(picture, colour, storey);
            layers.Add(made);
            return made;
        }
    }
}
