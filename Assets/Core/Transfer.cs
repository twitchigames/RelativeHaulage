using System;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The sums behind a "turn, burn, flip, burn" trip, in the target's rest frame. The ship starts at rest relative to the
    /// target and thrusts straight at it with a constant proper acceleration a. Its rapidity grows as a times its own time,
    /// and the distance covered is (cosh phi - 1) / a. During the flip the drive is off and the ship coasts at sinh phi
    /// light-years per year of its own time. The brake burn is the mirror of the first burn.
    ///
    ///   distance = 2 (cosh phi - 1) / a  +  sinh phi x (flip time + cruise time)
    /// </summary>
    public static class Transfer
    {
        public struct Leg
        {
            /// <summary>The rapidity reached at the end of the first burn.</summary>
            public double Rapidity;
            /// <summary>Ship time of the first burn, in years. The brake burn takes the same.</summary>
            public double BurnYears;
            /// <summary>Ship time spent cruising at top speed with the drive off, in years. Zero unless the speed limit bites.</summary>
            public double CruiseYears;
            public double FlipYears;
            /// <summary>Ship time for the whole leg, in years.</summary>
            public double TotalShipYears;
            /// <summary>Galaxy (target frame) time for the whole leg, in years.</summary>
            public double TotalGalaxyYears;
            /// <summary>The Lorentz factor at the top speed of the leg.</summary>
            public double PeakGamma;
            /// <summary>True when the speed limit shortened the burns and a cruise was added.</summary>
            public bool Capped;
            /// <summary>Fraction of the distance covered by the first burn.</summary>
            public double BurnFraction;
        }

        /// <summary>cosh(phi) - 1, accurate for small phi.</summary>
        public static double CoshMinusOne(double phi)
        {
            double s = Math.Sinh(0.5 * phi);
            return 2.0 * s * s;
        }

        /// <summary>The distance needed to brake to rest from rapidity phi at proper acceleration a.</summary>
        public static double StoppingDistance(double phi, double a)
        {
            return CoshMinusOne(phi) / a;
        }

        /// <summary>The rapidity of a speed given as a fraction of c.</summary>
        /// <summary>
        /// The rapidity for a given gamma times beta (the space part of a four-velocity), which is sinh of the rapidity. Unlike
        /// <see cref="Rapidity"/>, which starts from the speed, it keeps its precision at huge gamma, where the speed is 1 minus a
        /// number far below what a double can hold exactly.
        /// </summary>
        public static double RapidityFromGammaBeta(double gammaBeta)
        {
            if (gammaBeta < 1e-5) return gammaBeta - gammaBeta * gammaBeta * gammaBeta / 6.0;
            return Math.Log(gammaBeta + Math.Sqrt(gammaBeta * gammaBeta + 1.0));
        }

        public static double Rapidity(double speed)
        {
            if (speed < 1e-6) return speed;
            speed = Math.Min(speed, 1.0 - 1e-15);
            return 0.5 * Math.Log((1.0 + speed) / (1.0 - speed));
        }

        /// <param name="distance">How far there is to go, in light-years.</param>
        /// <param name="a">Proper acceleration, in ly/yr^2.</param>
        /// <param name="flipYears">Ship time the flip is expected to take, in years.</param>
        /// <param name="maxGamma">The speed limit as a Lorentz factor. The plan stays a little under it.</param>
        public static Leg Plan(double distance, double a, double flipYears, double maxGamma)
        {
            var leg = new Leg { FlipYears = flipYears };
            if (!(distance > 0.0) || !(a > 0.0)) return leg;

            double phiMax = Math.Log(0.9 * maxGamma + Math.Sqrt(0.81 * maxGamma * maxGamma - 1.0));   // acosh(0.9 maxGamma)

            Func<double, double> covered = phi => 2.0 * CoshMinusOne(phi) / a + Math.Sinh(phi) * flipYears;

            double phiPlan;
            if (covered(phiMax) <= distance)
            {
                phiPlan = phiMax;
                leg.Capped = true;
                leg.CruiseYears = (distance - covered(phiMax)) / Math.Sinh(phiMax);
            }
            else
            {
                double lo = 0.0, hi = phiMax;
                for (int i = 0; i < 200; i++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (covered(mid) < distance) lo = mid; else hi = mid;
                }
                phiPlan = 0.5 * (lo + hi);
            }

            leg.Rapidity = phiPlan;
            leg.BurnYears = phiPlan / a;
            leg.TotalShipYears = 2.0 * leg.BurnYears + leg.CruiseYears + flipYears;
            leg.TotalGalaxyYears = 2.0 * Math.Sinh(phiPlan) / a + Math.Cosh(phiPlan) * (leg.CruiseYears + flipYears);
            leg.PeakGamma = Math.Cosh(phiPlan);
            leg.BurnFraction = CoshMinusOne(phiPlan) / a / distance;
            return leg;
        }

        /// <summary>
        /// How long the flip takes at the given turn settings: a fast turn at the top rate, then an easing in whose rate is the
        /// gain times the angle left, down to the alignment tolerance. All angles in radians, rates per second, result in years.
        /// </summary>
        public static double FlipYears(double turnRadPerSecond, double gain, double alignRadians)
        {
            double knee = turnRadPerSecond / gain;                       // below this angle the turn rate eases
            double fast = Math.Max(0.0, (Math.PI - knee) / turnRadPerSecond);
            double ease = Math.Log(Math.Max(knee / Math.Max(alignRadians, 1e-9), 1.0)) / gain;
            return (fast + ease) / Units.SecondsPerYear;
        }
    }
}
