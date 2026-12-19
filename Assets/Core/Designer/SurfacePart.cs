using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>The faces of a shape in its own axes, with their neighbours. Every part with this shape is a moved copy of it.</summary>
    internal sealed class FacePattern
    {
        private readonly IReadOnlyList<SurfaceFace> _faces;   // the id of each is its index here

        public FacePattern(List<SurfaceFace> faces) { _faces = new Surface(faces).Faces; }

        public SurfaceFace[] Placed(string part, DesignPlacement placement)
        {
            var placed = new SurfaceFace[_faces.Count];
            for (int i = 0; i < placed.Length; i++)
            {
                SurfaceFace f = _faces[i];
                var corners = new Vec3[f.Corners.Length];
                for (int c = 0; c < corners.Length; c++) corners[c] = placement.Point(f.Corners[c]);
                placed[i] = new SurfaceFace(i, part, f.Material, corners, part + f.Key, f.Owner != null ? placed[f.Owner.Id] : null, f.IsFloor);
            }
            for (int i = 0; i < placed.Length; i++)
            {
                Neighbour[] beside = _faces[i].Beside;
                for (int e = 0; e < beside.Length; e++)
                    if (beside[e] != null) placed[i].Beside[e] = new Neighbour(placed[beside[e].Face.Id], beside[e].Bend, beside[e].Groove);
            }
            return placed;
        }
    }

    /// <summary>The faces of one part of a design. The same object stays in use until the part gets another shape or place.</summary>
    public sealed class SurfacePart
    {
        public readonly string Id;
        public readonly DesignPlacement Placement;
        public readonly IReadOnlyList<SurfaceFace> Faces;
        internal readonly FacePattern Pattern;

        internal SurfacePart(string id, FacePattern pattern, DesignPlacement placement)
        {
            Id = id;
            Pattern = pattern;
            Placement = placement;
            Faces = pattern.Placed(id, placement);
        }

        /// <summary>Whether this is the same part with the same faces, only in another place.</summary>
        public bool IsMoved(SurfacePart before) { return before.Id == Id && before.Pattern == Pattern; }
    }
}
