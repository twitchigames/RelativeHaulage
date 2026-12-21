using System;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The reaction drives, the ship's local engines. They push the ship in any direction, forward, back, sideways, up or down,
    /// which is how it is flown near a station and how it will land. The relativistic drive stays forward-only.
    ///
    /// The ship is a Lorentz frame stepped in proper time, and each step takes a proper acceleration in the ship's own axes, so
    /// a reaction push is just a second term in that acceleration. At low speed it looks Newtonian, and at any speed it is exact.
    /// Plain C# with no Unity code.
    ///
    /// The ship's axes: forward is the nose, which is minus z; right is plus x; up is plus y.
    /// </summary>
    public static class ReactionDrive
    {
        /// <summary>
        /// The push for the keys held. Each axis runs from -1 to +1: forward is positive for forward and negative for back, right is
        /// positive for right and negative for left, and up is positive for up and negative for down. Opposite keys held together
        /// give zero on their axis. The push never exceeds full strength, so a diagonal is no stronger than a straight push.
        /// </summary>
        /// <param name="accelerationG">The acceleration at full push, in g.</param>
        /// <param name="level">How hard the drives are working, 0 to 1. It is the size of the push as a fraction of full.</param>
        /// <returns>The proper acceleration in the ship's axes, in light-years per year squared.</returns>
        public static Vec3 Push(double forward, double right, double up, double accelerationG, out double level)
        {
            forward = Clamp(forward);
            right = Clamp(right);
            up = Clamp(up);

            double length = Math.Sqrt(forward * forward + right * right + up * up);
            if (length < 1e-12 || accelerationG <= 0.0)
            {
                level = 0.0;
                return Vec3.Zero;
            }

            double scale = length > 1.0 ? 1.0 / length : 1.0;
            level = Math.Min(1.0, length);
            double a = accelerationG * Units.OneG * scale;
            return new Vec3(right * a, up * a, -forward * a);
        }

        private static double Clamp(double v)
        {
            if (double.IsNaN(v)) return 0.0;
            return v < -1.0 ? -1.0 : (v > 1.0 ? 1.0 : v);
        }
    }
}
