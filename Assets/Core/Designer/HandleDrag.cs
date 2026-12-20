using System;

namespace RelativisticTrader.Core
{
    /// <summary>What a look through the mouse means for the arrows and circles with which a player moves and turns a part.</summary>
    public static class HandleDrag
    {
        private const double EdgeOn = 0.25;   // how much a circle must face the eye before the place on it can be told

        /// <summary>How far along an axis the look from the eye passes closest to it, in metres from the centre. False if it looks straight along the axis.</summary>
        public static bool TryAlong(Vec3 eye, Vec3 look, Vec3 centre, Vec3 axis, out double along)
        {
            Vec3 from = eye - centre;
            double same = axis.Dot(look), apart = 1.0 - same * same;
            along = apart > 1e-6 ? (axis.Dot(from) - same * look.Dot(from)) / apart : 0.0;
            return apart > 1e-6;
        }

        /// <summary>
        /// The angle round an axis at which the look meets the plane of a circle, anticlockwise seen from the side the axis points
        /// to. False if the circle is seen too much from its edge.
        /// </summary>
        public static bool TryAngle(Vec3 eye, Vec3 look, Vec3 centre, Vec3 axis, out double angle)
        {
            angle = 0.0;
            double facing = look.Dot(axis);
            if (Math.Abs(facing) < EdgeOn) return false;
            Vec3 at = eye + look * ((centre - eye).Dot(axis) / facing) - centre, side = Across(axis);
            angle = Math.Atan2(at.Dot(Geometry.Cross(axis, side)), at.Dot(side));
            return true;
        }

        /// <summary>A direction at right angles to an axis: where the angles of its circle start.</summary>
        public static Vec3 Across(Vec3 axis)
        {
            return Geometry.Cross(axis, Math.Abs(axis.Y) < 0.9 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0)).Normalized();
        }

        /// <summary>A place on the circle round an axis.</summary>
        public static Vec3 OnCircle(Vec3 centre, Vec3 axis, double radius, double angle)
        {
            Vec3 side = Across(axis);
            return centre + (side * Math.Cos(angle) + Geometry.Cross(axis, side) * Math.Sin(angle)) * radius;
        }

        /// <summary>The shortest way from one angle to another, so that a drag can go round more than once.</summary>
        public static double Between(double from, double to) { return Math.IEEERemainder(to - from, 2.0 * Math.PI); }

        /// <summary>The round number (1, 2 or 5 and noughts) that is at most this long. Parts are moved in such steps.</summary>
        public static double NeatStep(double longest)
        {
            double tens = Math.Pow(10.0, Math.Floor(Math.Log10(longest)));
            return tens * (longest >= 5.0 * tens ? 5.0 : longest >= 2.0 * tens ? 2.0 : 1.0);
        }

        public static double Snapped(double value, double step) { return Math.Round(value / step) * step; }
    }
}
