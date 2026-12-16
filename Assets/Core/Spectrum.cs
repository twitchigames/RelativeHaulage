using System;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// What a blackbody star looks like across the whole spectrum, as received by a moving ship.
    ///
    /// A Doppler shift keeps a blackbody a blackbody, only at D times the temperature, and shrinks its apparent
    /// solid angle by D squared. So the flux per unit frequency at the ship is B(nu, D T) / D^2 (times the star's
    /// geometric factor). Everything here is relative to the star's own flux at 550 nm as seen from rest, so it
    /// can be tied to the apparent magnitude. Values are kept as natural logarithms, because far from the peak
    /// (X-rays from a cool star) the numbers are far too small for a double.
    /// </summary>
    public static class Spectrum
    {
        /// <summary>Frequency of 550 nm light, the reference for the visual magnitude.</summary>
        public const double ReferenceFrequencyHz = Units.MetersPerSecondPerC / 550e-9;

        /// <summary>h / k in kelvin per hertz. h nu / (k T) is this times nu over T.</summary>
        public const double PlanckOverBoltzmann = 4.799243073366221e-11;

        /// <summary>The temperature of the cosmic microwave background in its own rest frame, in kelvin.</summary>
        public const double CmbTemperatureK = 2.725;

        /// <summary>Near the peak of the CMB, in hertz. A glow this bright at this frequency counts as 1.</summary>
        public const double CmbReferenceFrequencyHz = 160e9;

        /// <summary>
        /// Natural log of nu times the intensity of the CMB, relative to its value at 160 GHz when the ship is at rest
        /// in the CMB frame. A blackbody seen under a Doppler shift D is a blackbody at D times the temperature, with its
        /// intensity per hertz changing exactly as that implies, so the sky in any direction is just B(nu, 2.725 K x D).
        /// </summary>
        public static void LogCmbBins(double[] frequencies, double dopplerFactor, double[] result)
        {
            double d = Math.Max(1e-6, Math.Min(1e6, dopplerFactor));
            double t = CmbTemperatureK * d;
            double x0 = PlanckOverBoltzmann * CmbReferenceFrequencyHz / CmbTemperatureK;
            double scale = PlanckOverBoltzmann / t;
            double common = LogExpm1(x0);
            for (int i = 0; i < frequencies.Length; i++)
                result[i] = 4.0 * Math.Log(frequencies[i] / CmbReferenceFrequencyHz) + common - LogExpm1(scale * frequencies[i]);
        }

        /// <summary>ln(e^x - 1), without overflow for large x or lost precision for small x.</summary>
        public static double LogExpm1(double x)
        {
            if (x > 30.0) return x + Math.Log(1.0 - Math.Exp(-x));
            if (x < 1e-5) return Math.Log(x) + 0.5 * x;
            return Math.Log(Math.Exp(x) - 1.0);
        }

        /// <summary>
        /// Natural log of nu * S(nu), relative to its value at 550 nm for the star at rest.
        /// S is the flux per unit frequency received by the ship. Zero means "as bright at this frequency as the
        /// star's 550 nm light is at rest".
        /// </summary>
        public static double LogRadiance(double frequencyHz, double dopplerFactor, double temperatureK)
        {
            double d = Math.Max(1e-6, Math.Min(1e6, dopplerFactor));
            double t = Math.Max(500.0, temperatureK);
            double x0 = PlanckOverBoltzmann * ReferenceFrequencyHz / t;
            double x = PlanckOverBoltzmann * frequencyHz / (t * d);
            return 4.0 * Math.Log(frequencyHz / ReferenceFrequencyHz) + LogExpm1(x0) - LogExpm1(x) - 2.0 * Math.Log(d);
        }

        /// <summary>
        /// The centre frequencies of equal-width slices (in log frequency) of a window, lowest first.
        /// The window is given as log10 of its end frequencies in hertz.
        /// </summary>
        public static void BinFrequencies(double lowLog10, double highLog10, double[] frequencies)
        {
            int n = frequencies.Length;
            for (int i = 0; i < n; i++)
            {
                double u = (i + 0.5) / n;
                frequencies[i] = Math.Pow(10.0, lowLog10 + u * (highLog10 - lowLog10));
            }
        }

        /// <summary>LogRadiance at each frequency, sharing the work that does not depend on frequency.</summary>
        public static void LogRadianceBins(double[] frequencies, double dopplerFactor, double temperatureK, double[] result)
        {
            double d = Math.Max(1e-6, Math.Min(1e6, dopplerFactor));
            double t = Math.Max(500.0, temperatureK);
            double x0 = PlanckOverBoltzmann * ReferenceFrequencyHz / t;
            double common = LogExpm1(x0) - 2.0 * Math.Log(d);
            double scale = PlanckOverBoltzmann / (t * d);
            for (int i = 0; i < frequencies.Length; i++)
                result[i] = 4.0 * Math.Log(frequencies[i] / ReferenceFrequencyHz) + common - LogExpm1(scale * frequencies[i]);
        }
    }
}
