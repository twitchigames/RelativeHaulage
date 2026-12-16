using System.Globalization;

namespace RelativisticTrader.Core
{
    /// <summary>A distance as a person would say it: 850 km, 12,390 km, 14.9 million km, 2.35 AU, 4.37 ly.</summary>
    public static class DistanceFormat
    {
        private const double KmPerLightYear = Units.MetersPerLightYear / 1000.0;
        private const double KmPerAu = KmPerLightYear * StationCatalogue.AuInLightYears;

        /// <summary>A distance given in light-years.</summary>
        public static string FromLightYears(double ly)
        {
            return FromKm(ly * KmPerLightYear);
        }

        /// <summary>A distance given in kilometres.</summary>
        public static string FromKm(double km)
        {
            if (km < 0.0) km = 0.0;
            if (km >= 0.1 * KmPerLightYear) return Sig(km / KmPerLightYear) + " ly";
            if (km >= 0.1 * KmPerAu) return Sig(km / KmPerAu) + " AU";
            if (km >= 1.0e6) return Sig(km / 1.0e6) + " million km";
            if (km >= 1.0) return km.ToString("N0", CultureInfo.InvariantCulture) + " km";
            return (km * 1000.0).ToString("N0", CultureInfo.InvariantCulture) + " m";
        }

        // Three significant figures, with a thousands separator: 4.37, 12.1, 123, 1,234.
        private static string Sig(double v)
        {
            if (v >= 100.0) return v.ToString("N0", CultureInfo.InvariantCulture);
            if (v >= 10.0) return v.ToString("N1", CultureInfo.InvariantCulture);
            return v.ToString("N2", CultureInfo.InvariantCulture);
        }
    }
}
