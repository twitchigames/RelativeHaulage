namespace RelativisticTrader.Core
{
    /// <summary>
    /// A four-vector (T, X, Y, Z) with metric signature (+, -, -, -) and c = 1.
    /// Dot is the Minkowski product, so Dot(v, v) is positive for time-like vectors
    /// and zero for light rays.
    /// </summary>
    public readonly struct Vec4
    {
        public readonly double T;
        public readonly double X;
        public readonly double Y;
        public readonly double Z;

        public Vec4(double t, double x, double y, double z) { T = t; X = x; Y = y; Z = z; }

        public Vec4(double t, Vec3 space) { T = t; X = space.X; Y = space.Y; Z = space.Z; }

        public Vec3 Space { get { return new Vec3(X, Y, Z); } }

        public double Dot(Vec4 o) { return T * o.T - X * o.X - Y * o.Y - Z * o.Z; }

        public static Vec4 operator +(Vec4 a, Vec4 b) { return new Vec4(a.T + b.T, a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec4 operator -(Vec4 a, Vec4 b) { return new Vec4(a.T - b.T, a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec4 operator *(Vec4 a, double s) { return new Vec4(a.T * s, a.X * s, a.Y * s, a.Z * s); }

        public override string ToString() { return "(" + T + "; " + X + ", " + Y + ", " + Z + ")"; }
    }
}
