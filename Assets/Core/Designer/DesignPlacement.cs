using System;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// Where something is and how it is turned, without any change of size: three axes at right angles and a position.
    /// Right-handed like glTF, with Y up, so X cross Y is Z. Unity is left-handed: turn X round on the way there.
    /// </summary>
    public readonly struct DesignPlacement
    {
        public static readonly DesignPlacement Identity = new DesignPlacement(new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, 1), Vec3.Zero);

        public readonly Vec3 X;
        public readonly Vec3 Y;
        public readonly Vec3 Z;
        public readonly Vec3 At;

        public DesignPlacement(Vec3 x, Vec3 y, Vec3 z, Vec3 at) { X = x; Y = y; Z = z; At = at; }

        /// <summary>At a position, with Z along facing and Y as close to up as it can be.</summary>
        public static DesignPlacement Facing(Vec3 at, Vec3 facing, Vec3 up)
        {
            Vec3 z = facing.Normalized(), x = Geometry.Cross(up, z).Normalized();
            return new DesignPlacement(x, Geometry.Cross(z, x), z, at);
        }

        public static DesignPlacement MovedTo(Vec3 at) { return new DesignPlacement(Identity.X, Identity.Y, Identity.Z, at); }

        /// <summary>Turned anticlockwise round Z, seen from the side that Z points to.</summary>
        public static DesignPlacement TurnedRoundZ(double angle)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            return new DesignPlacement(new Vec3(c, s, 0), new Vec3(-s, c, 0), Identity.Z, Vec3.Zero);
        }

        public Vec3 Direction(Vec3 d) { return X * d.X + Y * d.Y + Z * d.Z; }
        public Vec3 Point(Vec3 p) { return Direction(p) + At; }

        /// <summary>A placement given inside this one, as seen from outside.</summary>
        public DesignPlacement Of(DesignPlacement inner)
        {
            return new DesignPlacement(Direction(inner.X), Direction(inner.Y), Direction(inner.Z), Point(inner.At));
        }

        public DesignPlacement Inverse()
        {
            var x = new Vec3(X.X, Y.X, Z.X);
            var y = new Vec3(X.Y, Y.Y, Z.Y);
            var z = new Vec3(X.Z, Y.Z, Z.Z);
            return new DesignPlacement(x, y, z, -(x * At.X + y * At.Y + z * At.Z));
        }

        /// <summary>How alike two ways of facing are: 3 is the same, and -1 is as different as it gets.</summary>
        public double Alignment(DesignPlacement other) { return X.Dot(other.X) + Y.Dot(other.Y) + Z.Dot(other.Z); }
    }
}
