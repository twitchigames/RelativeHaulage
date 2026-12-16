using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class IconScaleTests
    {
        private const double Standoff = 1.0e-3;

        [Test]
        public void WithinTheStandoffTheFullMinimumHolds()
        {
            Assert.That(IconScale.MinRadiusPixels(Standoff * 0.5, Standoff, 1.0, 4.0), Is.EqualTo(4.0));
            Assert.That(IconScale.MinRadiusPixels(Standoff, Standoff, 1.0, 4.0), Is.EqualTo(4.0));
        }

        [Test]
        public void APowerOfOneFallsAsOneOverDistance()
        {
            Assert.That(IconScale.MinRadiusPixels(Standoff * 2.0, Standoff, 1.0, 4.0), Is.EqualTo(2.0).Within(1e-12));
            Assert.That(IconScale.MinRadiusPixels(Standoff * 10.0, Standoff, 1.0, 4.0), Is.EqualTo(0.4).Within(1e-12));
        }

        [Test]
        public void ASmallerPowerIsGentler()
        {
            double d = Standoff * 10.0;
            Assert.That(IconScale.MinRadiusPixels(d, Standoff, 0.5, 4.0), Is.EqualTo(4.0 / System.Math.Sqrt(10.0)).Within(1e-12));
            Assert.That(IconScale.MinRadiusPixels(d, Standoff, 0.5, 4.0), Is.GreaterThan(IconScale.MinRadiusPixels(d, Standoff, 1.0, 4.0)));
        }

        [Test]
        public void APowerOfZeroNeverShrinks()
        {
            Assert.That(IconScale.MinRadiusPixels(Standoff * 1000.0, Standoff, 0.0, 4.0), Is.EqualTo(4.0));
        }

        [Test]
        public void ItNeverGrowsAsTheShipMovesAway()
        {
            double last = double.MaxValue;
            for (double d = Standoff * 0.1; d < Standoff * 1.0e6; d *= 1.3)
            {
                double now = IconScale.MinRadiusPixels(d, Standoff, 0.7, 4.0);
                Assert.That(now, Is.LessThanOrEqualTo(last + 1e-12));
                last = now;
            }
        }
    }
}
