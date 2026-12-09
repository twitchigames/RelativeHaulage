using System;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class SpectrumTests
    {
        [Test]
        public void LogRadiance_IsZeroAtTheReferenceFrequencyAtRest()
        {
            Assert.That(Spectrum.LogRadiance(Spectrum.ReferenceFrequencyHz, 1.0, 5772.0), Is.EqualTo(0.0).Within(1e-9));
        }

        [Test]
        public void LogRadiance_AtTheReferenceFrequencyMatchesTheVisualFluxFactor()
        {
            foreach (double d in new[] { 0.4, 1.0, 1.7, 3.0 })
            {
                double fromSpectrum = Spectrum.LogRadiance(Spectrum.ReferenceFrequencyHz, d, 4000.0);
                double fromOptics = Math.Log(Optics.ObservedFluxFactor(d, 4000.0));
                Assert.That(fromSpectrum, Is.EqualTo(fromOptics).Within(1e-4));
            }
        }

        [Test]
        public void LogRadiance_RisesAsFrequencyCubedInTheRayleighJeansTail()
        {
            // Far below the peak, nu * S(nu) goes as nu^3, so doubling the frequency adds 3 ln 2.
            double low = Spectrum.LogRadiance(1e9, 1.0, 5772.0);
            double high = Spectrum.LogRadiance(2e9, 1.0, 5772.0);
            Assert.That(high - low, Is.EqualTo(3.0 * Math.Log(2.0)).Within(1e-4));
        }

        [Test]
        public void LogRadiance_FallsSteeplyInTheWienTail()
        {
            Assert.That(Spectrum.LogRadiance(1e18, 1.0, 5772.0), Is.LessThan(Spectrum.LogRadiance(1e15, 1.0, 5772.0) - 100.0));
        }

        [Test]
        public void LogRadiance_StaysFiniteFromRadioToGamma()
        {
            foreach (double nu in new[] { 1e3, 1e9, 5e14, 1e18, 1e23 })
            {
                double v = Spectrum.LogRadiance(nu, 1.0, 3000.0);
                Assert.That(double.IsNaN(v) || double.IsInfinity(v), Is.False, "nu = " + nu);
            }
        }

        [Test]
        public void LogRadiance_BlueshiftBrightensTheUltraviolet()
        {
            // Flying toward a star brightens its ultraviolet light a great deal.
            double uv = 1.5e15;
            double atRest = Spectrum.LogRadiance(uv, 1.0, 5772.0);
            double flying = Spectrum.LogRadiance(uv, 3.0, 5772.0);
            Assert.That(flying, Is.GreaterThan(atRest + 1.0));
        }

        [Test]
        public void LogRadianceBins_MatchesLogRadiance()
        {
            var nu = new double[12];
            var result = new double[12];
            Spectrum.BinFrequencies(9.0, 17.0, nu);
            Spectrum.LogRadianceBins(nu, 1.6, 5000.0, result);
            for (int i = 0; i < nu.Length; i++)
                Assert.That(result[i], Is.EqualTo(Spectrum.LogRadiance(nu[i], 1.6, 5000.0)).Within(1e-9));
        }

        [Test]
        public void BinFrequencies_AreEvenlySpacedInLogFrequency()
        {
            var nu = new double[4];
            Spectrum.BinFrequencies(10.0, 14.0, nu);
            Assert.That(Math.Log10(nu[0]), Is.EqualTo(10.5).Within(1e-9));
            Assert.That(Math.Log10(nu[3]), Is.EqualTo(13.5).Within(1e-9));
        }
    }
}
