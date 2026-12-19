using System;

namespace RelativisticTrader.Core
{
    /// <summary>A turn in space as a quaternion of length 1. Unlike three angles, it can never lock.</summary>
    public sealed class DesignTurn
    {
        public static readonly DesignTurn None = new DesignTurn(1, 0, 0, 0);
        private const double Exact = 1e-12, Least = 1e-9;   // in lengths of the quaternion

        public readonly double W, X, Y, Z;

        /// <summary>Any four numbers that are not all zero. They are scaled to length 1, and W is never negative.</summary>
        public DesignTurn(double w, double x, double y, double z)
        {
            double length = Math.Sqrt(w * w + x * x + y * y + z * z);
            if (!(length > Least) || double.IsInfinity(length)) throw new ArgumentException("These four numbers are not a turn.");
            double scale = (Math.Abs(length - 1.0) > Exact ? 1.0 / length : 1.0) * (w < 0.0 ? -1.0 : 1.0);   // a saved turn comes back as it was
            W = w * scale;
            X = x * scale;
            Y = y * scale;
            Z = z * scale;
        }

        public bool IsNone { get { return Math.Abs(X) + Math.Abs(Y) + Math.Abs(Z) < Least; } }

        /// <summary>Turns anticlockwise round an axis, seen from the side that the axis points to.</summary>
        public static DesignTurn About(Vec3 axis, double radians)
        {
            Vec3 a = axis.Normalized() * Math.Sin(radians / 2.0);
            return new DesignTurn(Math.Cos(radians / 2.0), a.X, a.Y, a.Z);
        }

        /// <summary>This turn and then another one. Both are round axes that stay where they are.</summary>
        public DesignTurn Then(DesignTurn next)
        {
            Vec3 a = new Vec3(next.X, next.Y, next.Z), b = new Vec3(X, Y, Z), v = b * next.W + a * W + Geometry.Cross(a, b);
            return new DesignTurn(next.W * W - a.Dot(b), v.X, v.Y, v.Z);
        }

        public Vec3 Direction(Vec3 d)
        {
            var v = new Vec3(X, Y, Z);
            Vec3 across = Geometry.Cross(v, d) * 2.0;
            return d + across * W + Geometry.Cross(v, across);
        }

        /// <summary>The same turn as a placement at the origin.</summary>
        public DesignPlacement Placement { get { return new DesignPlacement(Direction(new Vec3(1, 0, 0)), Direction(new Vec3(0, 1, 0)), Direction(new Vec3(0, 0, 1)), Vec3.Zero); } }

        /// <summary>The way a placement is turned.</summary>
        public static DesignTurn Of(DesignPlacement p)
        {
            // Four ways to the same answer. The one with the largest root loses no digits.
            double w = 1 + p.X.X + p.Y.Y + p.Z.Z, x = 1 + p.X.X - p.Y.Y - p.Z.Z, y = 1 - p.X.X + p.Y.Y - p.Z.Z, z = 1 - p.X.X - p.Y.Y + p.Z.Z;
            double yz = p.Y.Z - p.Z.Y, zx = p.Z.X - p.X.Z, xy = p.X.Y - p.Y.X;
            if (w >= x && w >= y && w >= z) return new DesignTurn(w, yz, zx, xy);
            if (x >= y && x >= z) return new DesignTurn(yz, x, p.X.Y + p.Y.X, p.Z.X + p.X.Z);
            if (y >= z) return new DesignTurn(zx, p.X.Y + p.Y.X, y, p.Y.Z + p.Z.Y);
            return new DesignTurn(xy, p.Z.X + p.X.Z, p.Y.Z + p.Z.Y, z);
        }
    }

    /// <summary>
    /// How the player moved and turned a part away from where its joint puts it. Both are in the axes of the part as it would
    /// stand without this, so they go along when the part it hangs on moves. The turn goes round the middle of the part
    /// (PartShape.Centre), so it never moves the middle.
    /// </summary>
    public sealed class DesignShift
    {
        private const double Least = 1e-9;   // metres

        public readonly Vec3 Move;
        public readonly DesignTurn Turn;

        public DesignShift(Vec3 move, DesignTurn turn)
        {
            Move = move;
            Turn = turn ?? DesignTurn.None;
        }

        public bool IsNone { get { return Move.Length < Least && Turn.IsNone; } }

        /// <summary>The same turn with a move that is not longer than this.</summary>
        internal DesignShift Within(double limit) { return Move.Length > limit ? new DesignShift(Move * (limit / Move.Length), Turn) : this; }

        /// <summary>Where a part with this middle ends up, if natural is where it would stand by itself.</summary>
        internal DesignPlacement On(DesignPlacement natural, Vec3 centre) { return natural.Of(Inside(centre)); }

        /// <summary>The way back: where the part would stand by itself.</summary>
        internal DesignPlacement Undone(DesignPlacement place, Vec3 centre) { return place.Of(Inside(centre).Inverse()); }

        private DesignPlacement Inside(Vec3 centre)
        {
            DesignPlacement turned = Turn.Placement;
            return new DesignPlacement(turned.X, turned.Y, turned.Z, centre + Move - turned.Direction(centre));
        }

        /// <summary>The shift that brings a part with this middle from one place to another.</summary>
        internal static DesignShift Between(DesignPlacement natural, DesignPlacement wanted, Vec3 centre)
        {
            DesignPlacement inside = natural.Inverse().Of(wanted);
            return new DesignShift(inside.Point(centre) - centre, DesignTurn.Of(inside));
        }
    }
}
