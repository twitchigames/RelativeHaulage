namespace RelativisticTrader.Core
{
    /// <summary>
    /// Natural units used everywhere in the simulation core:
    /// c = 1, distance in light-years, time in years.
    /// Speeds are therefore plain fractions of c, and acceleration is in ly/yr^2.
    /// </summary>
    public static class Units
    {
        public const double C = 1.0;

        public const double MetersPerSecondPerC = 299792458.0;
        public const double MetersPerLightYear = 9.4607304725808e15;
        /// <summary>One astronomical unit in light-years.</summary>
        public const double AuInLightYears = 1.5812507409819728e-5;
        public const double SecondsPerYear = 31557600.0; // Julian year
        public const double StandardGravity = 9.80665;   // m/s^2

        /// <summary>One standard gravity expressed in ly/yr^2 (about 1.0323).</summary>
        public const double OneG = StandardGravity * SecondsPerYear * SecondsPerYear / MetersPerLightYear;

        public static double GToLyPerYr2(double g) { return g * OneG; }
        public static double LyPerYr2ToG(double a) { return a / OneG; }
    }
}
