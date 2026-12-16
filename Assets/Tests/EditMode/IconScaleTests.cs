using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class IconScaleTests
    {
        private const double Standoff = 1.0e-3, Vanish = 1.0;

        [Test]
        public void WithinTheStandoffTheFullMinimumHolds()
        {
            Assert.That(IconScale.MinRadiusPixels(Standoff * 0.5, Standoff, Vanish, 4.0), Is.EqualTo(4.0));
            Assert.That(IconScale.MinRadiusPixels(Standoff, Standoff, Vanish, 4.0), Is.EqualTo(4.0));
        }

        [Test]
        public void AtTheVanishingDistanceItIsGone()
        {
            Assert.That(IconScale.MinRadiusPixels(Vanish, Standoff, Vanish, 4.0), Is.EqualTo(0.0));
            Assert.That(IconScale.MinRadiusPixels(Vanish * 10.0, Standoff, Vanish, 4.0), Is.EqualTo(0.0));
        }

        [Test]
        public void HalfwayInLogDistanceIsHalfTheMinimum()
        {
            double mid = System.Math.Sqrt(Standoff * Vanish);   // halfway between them on a log scale
            Assert.That(IconScale.MinRadiusPixels(mid, Standoff, Vanish, 4.0), Is.EqualTo(2.0).Within(1e-9));
        }

        [Test]
        public void ItNeverGrowsAsTheShipMovesAway()
        {
            double last = double.MaxValue;
            for (double d = Standoff * 0.1; d < Vanish * 2.0; d *= 1.3)
            {
                double now = IconScale.MinRadiusPixels(d, Standoff, Vanish, 4.0);
                Assert.That(now, Is.LessThanOrEqualTo(last + 1e-12));
                last = now;
            }
        }

        [Test]
        public void ItIsMuchGentlerThanTheTrueFallOff()
        {
            // The true size at ten standoff distances is a tenth of that at the standoff. The minimum has lost only a little.
            double ten = IconScale.MinRadiusPixels(Standoff * 10.0, Standoff, Vanish, 4.0);
            Assert.That(ten, Is.GreaterThan(0.6 * 4.0));
        }
    }
}
