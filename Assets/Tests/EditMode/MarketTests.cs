using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class MarketTests
    {
        [Test]
        public void SameQuestionGivesTheSamePrice()
        {
            Assert.That(Market.PriceAt(1, Good.Food, 3.3), Is.EqualTo(Market.PriceAt(1, Good.Food, 3.3)));
        }

        [Test]
        public void PricesStayWithinTheSwingOfTheBasePrice()
        {
            double lo = System.Math.Exp(-(Market.SlowSwing + Market.FastSwing));
            double hi = System.Math.Exp(Market.SlowSwing + Market.FastSwing);
            for (double t = 0.0; t < 200.0; t += 0.37)
            {
                double p = Market.PriceAt(0, Good.Isotopes, t) / Market.BasePrice(0, Good.Isotopes);
                Assert.That(p, Is.InRange(lo * 0.999, hi * 1.001));
            }
        }

        [Test]
        public void PricesActuallyMove()
        {
            double a = Market.PriceAt(0, Good.Food, 1.0), b = Market.PriceAt(0, Good.Food, 2.3);
            Assert.That(a, Is.Not.EqualTo(b));
        }

        [Test]
        public void TheTwoStationsDifferInWhatTheyWant()
        {
            Assert.That(Market.BasePrice(0, Good.Food), Is.LessThan(Market.BasePrice(1, Good.Food)));
            Assert.That(Market.BasePrice(0, Good.Isotopes), Is.GreaterThan(Market.BasePrice(1, Good.Isotopes)));
        }

        [Test]
        public void NoPingHasArrivedBeforeTheFirstMonth()
        {
            Assert.That(Market.LatestPing(0, -0.5).Exists, Is.False);
        }

        [Test]
        public void LatestPing_IsTheLastWholeMonthReceived()
        {
            MarketPing p = Market.LatestPing(0, 2.51);   // 30.12 months: month 30 is the newest
            Assert.That(p.Exists, Is.True);
            Assert.That(p.Month, Is.EqualTo(30));
        }

        [Test]
        public void APingCarriesThePriceOfItsSendingTime()
        {
            MarketPing p = Market.PingFor(1, 24);
            Assert.That(p.Food, Is.EqualTo(Market.PriceAt(1, Good.Food, 2.0)).Within(1e-12));
        }

        [Test]
        public void MachineryAndElectronics_AreWorthMoreAtTheOutpost()
        {
            Assert.That(Market.BasePrice(1, Good.Machinery), Is.GreaterThan(Market.BasePrice(0, Good.Machinery)));
            Assert.That(Market.BasePrice(1, Good.Electronics), Is.GreaterThan(Market.BasePrice(0, Good.Electronics)));
        }

        [Test]
        public void ElectronicsCostAboutTenTimesMachinery()
        {
            Assert.That(Market.BasePrice(0, Good.Electronics) / Market.BasePrice(0, Good.Machinery), Is.EqualTo(10.0).Within(1e-9));
        }

        [Test]
        public void EveryGoodHasAPriceInAPing()
        {
            var p = Market.PingFor(0, 5);
            foreach (Good g in Market.AllGoods) Assert.That(p.Price(g), Is.GreaterThan(0.0));
        }
    }
}
