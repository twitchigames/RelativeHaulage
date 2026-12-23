using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// Which parts of a station model turn by themselves, and how fast. A part turns when its name starts with ROT_ and the
    /// letter of one of its own axes, as the file has them: ROT_Y_outer_ring turns about its Y axis, ROT_Z_drill about its Z.
    /// Each turns so that its rim feels Earth's gravity, so a large ring turns slowly and a small wheel fast, up to
    /// <see cref="MaxRadiansPerRealSecond"/>, which anything under about 25 metres reaches even in real time.
    /// No Unity code, so it can be tested.
    /// </summary>
    public static class TurningParts
    {
        private const string Prefix = "ROT_";

        /// <summary>
        /// The fastest any part turns on screen, whatever the time rate: once in ten real seconds. Without it a ring would only
        /// flicker when time runs fast.
        /// </summary>
        public const double MaxRadiansPerRealSecond = 2.0 * Math.PI / 10.0;

        /// <summary>The axis a part turns about, in the file's own axes. False for a part that stands still.</summary>
        public static bool TryAxis(string name, out Vec3 axis)
        {
            axis = Vec3.Zero;
            if (name == null || name.Length < Prefix.Length + 1 || !name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return false;
            if (name.Length > Prefix.Length + 1 && name[Prefix.Length + 1] != '_') return false;   // ROT_Yard is not ROT_Y
            switch (char.ToUpperInvariant(name[Prefix.Length]))
            {
                case 'X': axis = new Vec3(1, 0, 0); return true;
                case 'Y': axis = new Vec3(0, 1, 0); return true;
                case 'Z': axis = new Vec3(0, 0, 1); return true;
                default: return false;
            }
        }

        /// <summary>
        /// The turning part that a part belongs to, by name: ROT_Y_ring_glass is a piece of ROT_Y_ring and has to keep up with
        /// it, though its own rim is smaller. A part that is a piece of nothing is its own, and so is a numbered one: ROT_Z_drill_2
        /// is a second drill, not a piece of ROT_Z_drill.
        /// </summary>
        public static string WholeOf(string name, IEnumerable<string> names)
        {
            string whole = name;
            foreach (string other in names)
                if (other.Length < whole.Length && IsPieceOf(name, other)) whole = other;
            return whole;
        }

        private static bool IsPieceOf(string name, string whole)
        {
            return StartsWithPart(name, whole) && name.Length > whole.Length + 1 && !char.IsDigit(name[whole.Length + 1]);
        }

        /// <summary>
        /// Whether a part that hangs on another one is carried round by it. Then it must not turn by itself as well. It is when it is
        /// named after it, also with a number: the loader calls the pieces of one mesh ROT_Y_ring_1, ROT_Y_ring_2. A ROT_Z_drill on
        /// a ROT_Y_ring is not: it turns on the ring.
        /// </summary>
        public static bool IsCarriedBy(string name, string parent) { return StartsWithPart(name, parent); }

        private static bool StartsWithPart(string name, string part)
        {
            return name.StartsWith(part + "_", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>How far a box reaches from one of the file's axes, in the box's units. For something round it is the radius.</summary>
        public static double RadiusAbout(Vec3 axis, Vec3 min, Vec3 max)
        {
            double x = Math.Max(Math.Abs(min.X), Math.Abs(max.X)) * (1.0 - Math.Abs(axis.X));
            double y = Math.Max(Math.Abs(min.Y), Math.Abs(max.Y)) * (1.0 - Math.Abs(axis.Y));
            double z = Math.Max(Math.Abs(min.Z), Math.Abs(max.Z)) * (1.0 - Math.Abs(axis.Z));
            return Math.Max(x, Math.Max(y, z));
        }

        /// <summary>The speed at which the rim pushes as hard as the ground on Earth, in radians per second. Zero for no radius.</summary>
        public static double RadiansPerSecond(double radiusMetres)
        {
            return radiusMetres > 0.0 ? Math.Sqrt(Units.StandardGravity / radiusMetres) : 0.0;
        }

        /// <summary>How far a part turns in one frame: by the ship's time that passed, but never too fast to follow on screen.</summary>
        public static double Step(double radiansPerSecond, double shipSeconds, double realSeconds)
        {
            return Math.Min(radiansPerSecond * Math.Max(0.0, shipSeconds), MaxRadiansPerRealSecond * Math.Max(0.0, realSeconds));
        }
    }
}
