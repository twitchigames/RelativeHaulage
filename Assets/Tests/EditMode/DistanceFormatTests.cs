using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class DistanceFormatTests
    {
        private static double Ly(double km) { return km * 1000.0 / Units.MetersPerLightYear; }

        [Test]
        public void SmallDistancesAreWholeKilometresWithASeparator()
        {
            Assert.That(DistanceFormat.FromKm(850.0), Is.EqualTo("850 km"));
            Assert.That(DistanceFormat.FromKm(12390.0), Is.EqualTo("12,390 km"));
            Assert.That(DistanceFormat.FromKm(999999.0), Is.EqualTo("999,999 km"));
        }

        [Test]
        public void ThePanelsOldExampleReadsPlainly()
        {
            Assert.That(DistanceFormat.FromLightYears(Ly(23230.0)), Is.EqualTo("23,230 km"));
        }

        [Test]
        public void MillionsOfKilometresAreSpelledOut()
        {
            Assert.That(DistanceFormat.FromKm(4.7e6), Is.EqualTo("4.70 million km"));
            Assert.That(DistanceFormat.FromKm(12.4e6), Is.EqualTo("12.4 million km"));
        }

        [Test]
        public void FromATenthOfAnAuItIsAu()
        {
            double au = StationCatalogue.AuInLightYears * Units.MetersPerLightYear / 1000.0;
            Assert.That(DistanceFormat.FromKm(0.5 * au), Is.EqualTo("0.50 AU"));
            Assert.That(DistanceFormat.FromKm(5.2 * au), Is.EqualTo("5.20 AU"));
            Assert.That(DistanceFormat.FromKm(250.0 * au), Is.EqualTo("250 AU"));
        }

        [Test]
        public void FromATenthOfALightYearItIsLightYears()
        {
            Assert.That(DistanceFormat.FromLightYears(4.37), Is.EqualTo("4.37 ly"));
            Assert.That(DistanceFormat.FromLightYears(12.14), Is.EqualTo("12.1 ly"));
            Assert.That(DistanceFormat.FromLightYears(1234.0), Is.EqualTo("1,234 ly"));
        }

        [Test]
        public void VeryShortDistancesAreMetres()
        {
            Assert.That(DistanceFormat.FromKm(0.64), Is.EqualTo("640 m"));
        }

        [Test]
        public void ItNeverUsesScientificNotation()
        {
            foreach (double km in new[] { 1.0, 12390.0, 4.7e6, 1.2e8, 3.0e9, 5.0e13, 4.0e16 })
                Assert.That(DistanceFormat.FromKm(km), Does.Not.Contain("E+"));
        }
    }
}
