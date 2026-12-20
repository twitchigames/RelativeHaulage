using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>Brings paint from the faces of a part to other faces of the same part, after it got another size or other tiles.</summary>
    internal static class PaintTransfer
    {
        /// <summary>
        /// For every new face, the paint of the old one that was in its place, or null. The faces are compared as if both parts
        /// had the same size.
        /// </summary>
        public static Dictionary<SurfaceFace, Paint?> Between(IReadOnlyList<SurfaceFace> from, IReadOnlyList<SurfaceFace> to, PaintBook book)
        {
            Vec3 oldLow, oldSize, newLow, newSize;
            Measure(from, out oldLow, out oldSize);
            Measure(to, out newLow, out newSize);
            Func<Vec3, Vec3> scaled = p => new Vec3(newLow.X + (p.X - oldLow.X) * newSize.X / oldSize.X, newLow.Y + (p.Y - oldLow.Y) * newSize.Y / oldSize.Y, newLow.Z + (p.Z - oldLow.Z) * newSize.Z / oldSize.Z);
            var originals = new Dictionary<SurfaceFace, SurfaceFace>();
            var moved = new List<SurfaceFace>();
            foreach (SurfaceFace face in from)
            {
                if (!Surface.IsMain(face)) continue;
                var copy = new SurfaceFace(face.Id, to[0].Part, face.Material, Array.ConvertAll(face.Corners, c => scaled(c)), face.Key);
                originals[copy] = face;
                moved.Add(copy);
            }
            Surface old = Surface.WithoutNeighbours(moved);
            var paint = new Dictionary<SurfaceFace, Paint?>();
            foreach (SurfaceFace face in to)
            {
                SurfaceFace source = Surface.IsMain(face) ? old.Counterpart(face) : null;
                paint[face] = source != null ? book.Own(originals[source]) : null;
            }
            return paint;
        }

        private static void Measure(IReadOnlyList<SurfaceFace> faces, out Vec3 low, out Vec3 size)
        {
            const double Thinnest = 1e-6;
            Vec3 least = faces[0].Corners[0], most = least;
            foreach (SurfaceFace face in faces)
                foreach (Vec3 c in face.Corners)
                {
                    least = new Vec3(Math.Min(least.X, c.X), Math.Min(least.Y, c.Y), Math.Min(least.Z, c.Z));
                    most = new Vec3(Math.Max(most.X, c.X), Math.Max(most.Y, c.Y), Math.Max(most.Z, c.Z));
                }
            low = least;
            size = new Vec3(Math.Max(Thinnest, most.X - least.X), Math.Max(Thinnest, most.Y - least.Y), Math.Max(Thinnest, most.Z - least.Z));
        }
    }
}
