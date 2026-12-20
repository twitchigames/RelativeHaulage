using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// How a living ring or a cylinder turns, so that the people on its inside feel weight. The larger it is, the slower it has to
    /// turn. Null for a part that stands still.
    /// </summary>
    public sealed class DesignSpin
    {
        private const double EarthGravity = 9.80665;   // metres per second per second

        /// <summary>A point on the axis, in the design.</summary>
        public readonly Vec3 Centre;
        /// <summary>The axis in the design, with length 1. The part turns anticlockwise seen from the side it points to.</summary>
        public readonly Vec3 Axis;
        public readonly double RadiansPerSecond;

        private DesignSpin(Vec3 centre, Vec3 axis, double radiansPerSecond) { Centre = centre; Axis = axis; RadiansPerSecond = radiansPerSecond; }

        public static DesignSpin Of(PlacedPart part)
        {
            if (part.Shape.Turns == null) return null;
            char name = part.Shape.Turns.Value;
            Vec3 local = name == 'X' ? new Vec3(1, 0, 0) : name == 'Y' ? new Vec3(0, 1, 0) : new Vec3(0, 0, 1);
            double radius = 0.0;
            foreach (PartFace face in part.Shape.Faces)
                foreach (Vec3 corner in face.Corners) radius = Math.Max(radius, (corner - local * corner.Dot(local)).Length);
            return radius > 0.0 ? new DesignSpin(part.Placement.At, part.Placement.Direction(local), SpeedFor(radius)) : null;
        }

        /// <summary>The spin of every part that turns by itself or rides on one that does, by the id of the part.</summary>
        public static Dictionary<string, DesignSpin> AllOf(IEnumerable<PlacedPart> parts)
        {
            var spins = new Dictionary<string, DesignSpin>();
            foreach (PlacedPart part in parts)   // a part always comes after the one it stands on
            {
                DesignSpin spin = part.RidesOn != null ? spins[part.RidesOn] : Of(part);
                if (spin != null) spins[part.Part.Id] = spin;
            }
            return spins;
        }

        /// <summary>The speed at which the floor at this radius pushes as hard as the ground on Earth, in radians per second.</summary>
        public static double SpeedFor(double radius) { return Math.Sqrt(EarthGravity / radius); }
    }
}
