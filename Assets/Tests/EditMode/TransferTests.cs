using System;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class TransferTests
    {
        private const double A = 0.6 * 10.0 * Units.OneG;

        private static double Covered(Transfer.Leg leg, double a)
        {
            return 2.0 * Transfer.CoshMinusOne(leg.Rapidity) / a + Math.Sinh(leg.Rapidity) * (leg.FlipYears + leg.CruiseYears);
        }

        [TestCase(0.001)]
        [TestCase(4.24)]
        [TestCase(863.0)]
        public void Plan_BurnFlipAndBrakeCoverTheDistance(double distance)
        {
            double flip = 6.6 / Units.SecondsPerYear;
            var leg = Transfer.Plan(distance, A, flip, 10000.0);
            Assert.That(Covered(leg, A), Is.EqualTo(distance).Within(distance * 1e-9));
            Assert.That(leg.Capped, Is.False);
        }

        [Test]
        public void Plan_TheFirstBurnCoversAboutHalfTheDistanceOnALongTrip()
        {
            var leg = Transfer.Plan(863.0, A, 6.6 / Units.SecondsPerYear, 10000.0);
            Assert.That(leg.BurnFraction, Is.InRange(0.45, 0.5));
        }

        [Test]
        public void Plan_TheSpeedLimitAddsACruise()
        {
            double flip = 6.6 / Units.SecondsPerYear;
            var leg = Transfer.Plan(9000.0, A, flip, 10000.0);
            Assert.That(leg.Capped, Is.True);
            Assert.That(leg.CruiseYears, Is.GreaterThan(0.0));
            Assert.That(leg.PeakGamma, Is.EqualTo(9000.0).Within(1.0));
            Assert.That(Covered(leg, A), Is.EqualTo(9000.0).Within(1e-6));
        }

        [Test]
        public void StoppingDistance_MatchesTheBurnDistance()
        {
            double phi = 3.0;
            Assert.That(Transfer.StoppingDistance(phi, A), Is.EqualTo((Math.Cosh(phi) - 1.0) / A).Within(1e-9));
        }

        [Test]
        public void FlipYears_IsAFewSeconds()
        {
            double years = Transfer.FlipYears(40.0 * Math.PI / 180.0, 3.0, 0.001 * Math.PI / 180.0);
            double seconds = years * Units.SecondsPerYear;
            Assert.That(seconds, Is.InRange(4.0, 10.0));
        }

        [Test]
        public void RapidityFromGammaBeta_IsTheInverseOfSinh()
        {
            foreach (double phi in new[] { 1e-9, 1e-6, 0.01, 1.0, 7.5, 9.9 })
                Assert.That(Transfer.RapidityFromGammaBeta(Math.Sinh(phi)), Is.EqualTo(phi).Within(1e-9 * Math.Max(phi, 1.0)));
        }
    }
}
