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
            var layers = new Dictionary<string, List<DecalLayer>>();
            foreach (KeyValuePair<string, List<(DecalPatch, int)>> part in Stacked(patches)) layers[part.Key] = LayersOf(part.Key, part.Value, size);
            return layers;
        }

        /// <summary>
        /// Which decals lie on each part, and on which storey. This is quick, and as long as it is the same for a part, the layers
        /// of that part are too.
        /// </summary>
        public static Dictionary<string, List<(DecalPatch patch, int storey)>> Stacked(IReadOnlyList<DecalPatch> patches)
        {
            var byPart = new Dictionary<string, List<(DecalPatch patch, int storey)>>();
            var placed = new List<(DecalPatch patch, int storey)>();
            foreach (DecalPatch patch in patches)
            {
                if (patch.Pieces.Count == 0) continue;
                int storey = 0;   // one above everything that was placed before and that this decal may touch
                foreach ((DecalPatch other, int below) in placed) if (below >= storey && patch.MayTouch(other)) storey = Math.Min(MostStoreys - 1, below + 1);
                placed.Add((patch, storey));
                foreach (string part in patch.Parts)
                {
                    List<(DecalPatch, int)> own;
                    if (!byPart.TryGetValue(part, out own)) byPart[part] = own = new List<(DecalPatch, int)>();
                    own.Add((patch, storey));
                }
            }
            return byPart;
        }

        /// <summary>The layers for one part, from what Stacked tells about it.</summary>
        public static List<DecalLayer> LayersOf(string part, IReadOnlyList<(DecalPatch patch, int storey)> stacked, double size)
        {
            var layers = new List<DecalLayer>();
            foreach ((DecalPatch patch, int storey) in stacked)
            {
                string picture = patch.Decal.Source == DecalSource.Picture ? patch.Decal.Name : null;
                DecalLayer layer = LayerFor(layers, picture, patch.Decal.Colour, storey);
                foreach (DecalPiece piece in patch.Pieces)
                {
                    if (piece.Face.Part != part) continue;
                    Vec3 lift = piece.Face.Normal * (size * LiftShare);
                    layer.Shape.Add(Array.ConvertAll(piece.Corners, c => c + lift), piece.Face.Normal, piece.PicturePoints);
                }
            }
            layers.Sort((a, b) => a.Storey.CompareTo(b.Storey));
            return layers;
        }

        private static DecalLayer LayerFor(List<DecalLayer> layers, string picture, int colour, int storey)
        {
            foreach (DecalLayer layer in layers) if (layer.Picture == picture && layer.Colour == colour && layer.Storey == storey) return layer;
            var made = new DecalLayer(picture, colour, storey);
            layers.Add(made);
            return made;
        }
    }
}
