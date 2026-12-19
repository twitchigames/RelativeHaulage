using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>All triangles of one material (a style in a colour) on one part.</summary>
    public sealed class PaintedLayer
    {
        public readonly PaintStyle Style;
        public readonly int Colour;
        public readonly List<Vec3> Places = new List<Vec3>();
        public readonly List<Vec3> Normals = new List<Vec3>();
        public readonly List<PicturePoint> PicturePoints = new List<PicturePoint>();
        public readonly List<int> Triangles = new List<int>();

        public PaintedLayer(PaintStyle style, int colour) { Style = style; Colour = colour; }

        internal void Add(IReadOnlyList<Vec3> corners, Vec3 normal, PicturePoint[] pictures)
        {
            int first = Places.Count;
            for (int i = 0; i < corners.Count; i++) { Places.Add(corners[i]); Normals.Add(normal); PicturePoints.Add(pictures[i]); }
            for (int i = 2; i < corners.Count; i++) { Triangles.Add(first); Triangles.Add(first + i - 1); Triangles.Add(first + i); }
        }
    }

    /// <summary>
    /// Turns painted faces into triangles. Where two materials meet, a trim is cut from the edge of the face, as MaterialJoints
    /// asks, and the design of the face is fitted to what is left, so that its lines still follow the edges.
    /// </summary>
    public static class PaintedMesh
    {
        /// <summary>The layers for a set of faces, in the axes of the design. withTrims: off for models that are seen from far away.</summary>
        public static List<PaintedLayer> Build(IEnumerable<SurfaceFace> faces, PaintBook book, double size, bool withTrims)
        {
            var layers = new Dictionary<(PaintStyle, int), PaintedLayer>();
            var order = new List<PaintedLayer>();
            foreach (SurfaceFace face in faces)
            {
                Paint paint = book.Shown(face);
                Trim?[] trims = withTrims ? TrimsOf(face, paint, book) : null;
                Vec3[] middle = trims != null ? CutMiddle(face, trims) : null;
                LayerFor(paint, layers, order).Add(middle ?? face.Corners, face.Normal, PaintLayout.Lay(middle ?? face.Corners, size, paint.Design, paint.Turn));
                if (middle != null) AddTrims(face, trims, middle, size, layers, order);
            }
            return order;
        }

        private static PaintedLayer LayerFor(Paint paint, Dictionary<(PaintStyle, int), PaintedLayer> layers, List<PaintedLayer> order)
        {
            PaintedLayer layer;
            if (layers.TryGetValue((paint.Style, paint.Colour), out layer)) return layer;
            layer = new PaintedLayer(paint.Style, paint.Colour);
            layers[(paint.Style, paint.Colour)] = layer;
            order.Add(layer);
            return layer;
        }

        /// <summary>The trim along every edge, or null if no edge needs one.</summary>
        private static Trim?[] TrimsOf(SurfaceFace face, Paint paint, PaintBook book)
        {
            Trim?[] trims = null;
            for (int i = 0; i < face.Beside.Length; i++)
            {
                Neighbour beside = face.Beside[i];
                Trim? trim = beside != null ? MaterialJoints.Between(paint, book.Shown(beside.Face), beside.Bend, beside.Groove) : null;
                if (trim.HasValue) (trims ?? (trims = new Trim?[face.Corners.Length]))[i] = trim;
            }
            return trims;
        }

        private static void AddTrims(SurfaceFace face, Trim?[] trims, Vec3[] middle, double size, Dictionary<(PaintStyle, int), PaintedLayer> layers, List<PaintedLayer> order)
        {
            int n = middle.Length;
            for (int i = 0; i < n; i++)
            {
                if (!trims[i].HasValue) continue;
                var paint = new Paint(trims[i].Value.Style, trims[i].Value.Colour);
                var corners = new[] { face.Corner(i), face.Corner(i + 1), middle[(i + 1) % n], middle[i] };
                LayerFor(paint, layers, order).Add(corners, face.Normal, PaintLayout.Lay(corners, size, paint.Design, paint.Turn));
            }
        }

        /// <summary>The corners of what is left of a face inside its trims, or null if nothing would be left.</summary>
        private static Vec3[] CutMiddle(SurfaceFace face, Trim?[] trims)
        {
            int n = face.Corners.Length;
            double inner = face.InnerRadius;
            var inward = new Vec3[n];
            var width = new double[n];
            for (int i = 0; i < n; i++)
            {
                inward[i] = Geometry.Cross(face.Normal, (face.Corner(i + 1) - face.Corner(i)).Normalized());
                width[i] = trims[i].HasValue ? trims[i].Value.Width * inner : 0.0;
            }
            var middle = new Vec3[n];
            for (int i = 0; i < n; i++)
            {
                // Where the two moved edges beside this corner cross.
                int p = (i + n - 1) % n;
                double k = inward[p].Dot(inward[i]), d = 1.0 - k * k;
                if (d < 1e-6) return null;
                middle[i] = face.Corner(i) + inward[p] * ((width[p] - k * width[i]) / d) + inward[i] * ((width[i] - k * width[p]) / d);
            }
            for (int i = 0; i < n; i++) if ((middle[(i + 1) % n] - middle[i]).Dot(face.Corner(i + 1) - face.Corner(i)) <= 0.0) return null;
            return middle;
        }
    }
}
