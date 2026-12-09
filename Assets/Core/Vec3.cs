using System;

namespace RelativisticTrader.Core
{
    /// <summary>Plain double-precision 3-vector. No Unity types, so the core stays engine-free.</summary>
    public readonly struct Vec3
    {
        public static readonly Vec3 Zero = new Vec3(0.0, 0.0, 0.0);

        public readonly double X;
        public readonly double Y;
        public readonly double Z;

        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }

        public double SqrLength { get { return X * X + Y * Y + Z * Z; } }
        public double Length { get { return Math.Sqrt(SqrLength); } }

        public double Dot(Vec3 o) { return X * o.X + Y * o.Y + Z * o.Z; }

        public Vec3 Normalized()
        {
            double l = Length;
            return l > 0.0 ? new Vec3(X / l, Y / l, Z / l) : Zero;
        }

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator -(Vec3 a) { return new Vec3(-a.X, -a.Y, -a.Z); }
        public static Vec3 operator *(Vec3 a, double s) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static Vec3 operator *(double s, Vec3 a) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static Vec3 operator /(Vec3 a, double s) { return new Vec3(a.X / s, a.Y / s, a.Z / s); }

        public override string ToString() { return "(" + X + ", " + Y + ", " + Z + ")"; }
    }
}
