using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>Small geometry helpers for flat, convex faces.</summary>
    public static class Geometry
    {
        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }

        public static double Distance(Vec3 a, Vec3 b) { return (a - b).Length; }

        public static Vec3 Mean(IReadOnlyList<Vec3> points)
        {
            Vec3 sum = Vec3.Zero;
            foreach (Vec3 p in points) sum += p;
            return sum / points.Count;
        }

        /// <summary>The area of a flat polygon times its normal. Its corners run anticlockwise seen from the side it points to.</summary>
        public static Vec3 AreaVector(IReadOnlyList<Vec3> corners)
        {
            Vec3 sum = Vec3.Zero;
            for (int i = 2; i < corners.Count; i++) sum += Cross(corners[i - 1] - corners[0], corners[i] - corners[0]);
            return sum * 0.5;
        }

        /// <summary>The place on the line from a to b that is closest to p.</summary>
        public static Vec3 ClosestOnLine(Vec3 p, Vec3 a, Vec3 b)
        {
            Vec3 d = b - a;
            double t = d.SqrLength > 0.0 ? (p - a).Dot(d) / d.SqrLength : 0.0;
            return a + d * Math.Max(0.0, Math.Min(1.0, t));
        }
    }
}
