using System;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// A star's own clock. Each star has a rest frame set by its velocity, and its clock reads the time in that frame.
    /// The galaxy frame is only bookkeeping. The clocks agree at the origin at time zero, then drift apart a little
    /// through time dilation and through the shift in simultaneity (v dot separation).
    /// </summary>
    public static class StarClock
    {
        /// <summary>
        /// The reading, in years, of the star's clock at an event given in the galaxy frame.
        /// The event is a galaxy time and a position, and the star's own clock reads zero at galaxy time zero
        /// at the star's starting position.
        /// </summary>
        public static double Reading(Star star, double galaxyTime, Vec3 position)
        {
            Vec3 v = star.Velocity;
            double gamma = 1.0 / Math.Sqrt(1.0 - v.SqrLength);
            return gamma * (galaxyTime - v.Dot(position - star.Position));
        }

        /// <summary>The star's clock when the ship is at its current event.</summary>
        public static double Reading(Star star, ShipState ship)
        {
            return Reading(star, ship.Time, ship.Position);
        }

        /// <summary>
        /// The star's clock as the ship receives it: the reading at the moment the light now arriving left the star.
        /// Unlike the simultaneous reading it needs no choice of simultaneity. It is simply the star's own elapsed
        /// time at the emission event.
        /// </summary>
        /// <param name="lagYears">How old that light is, in galaxy years.</param>
        public static double Observed(Star star, ShipState ship, out double lagYears)
        {
            double t = ship.Time;
            double te = t;
            Vec3 s = star.PositionAt(te);
            double dist = ship.VectorTo(star.Position, star.Velocity, te).Length;
            for (int i = 0; i < 30; i++)
            {
                double next = t - dist;
                if (Math.Abs(next - te) < 1e-12) break;
                te = next;
                s = star.PositionAt(te);
                dist = ship.VectorTo(star.Position, star.Velocity, te).Length;
            }
            lagYears = t - te;
            return Reading(star, te, s);
        }
    }
}
