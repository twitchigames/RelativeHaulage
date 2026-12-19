using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class MarketTests
    {
        [Test]
        public void SameQuestionGivesTheSamePrice()
        {
            Assert.That(Market.PriceAt(1, TestGoods.Food, 3.3), Is.EqualTo(Market.PriceAt(1, TestGoods.Food, 3.3)));
        }

        [Test]
        public void PricesStayWithinTheSwingOfTheBasePrice()
        {
            double lo = System.Math.Exp(-(Market.SlowSwing + Market.FastSwing));
            double hi = System.Math.Exp(Market.SlowSwing + Market.FastSwing);
            for (double t = 0.0; t < 200.0; t += 0.37)
            {
                double p = Market.PriceAt(0, TestGoods.Isotopes, t) / Market.BasePrice(0, TestGoods.Isotopes);
                Assert.That(p, Is.InRange(lo * 0.999, hi * 1.001));
            }
        }

        [Test]
        public void PricesActuallyMove()
        {
            double a = Market.PriceAt(0, TestGoods.Food, 1.0), b = Market.PriceAt(0, TestGoods.Food, 2.3);
            Assert.That(a, Is.Not.EqualTo(b));
        }

        [Test]
        public void TheTwoStationsHaveTheirOwnEconomies()
        {
            Assert.That(Market.EconomyDefOf(0).Id, Is.EqualTo("industrial"));   // Earth Station
            Assert.That(Market.EconomyDefOf(1).Id, Is.EqualTo("trade"));        // the Proxima outpost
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
            Assert.That(p.Price(TestGoods.Food), Is.EqualTo(Market.PriceAt(1, TestGoods.Food, 2.0)).Within(1e-12));
        }

        [Test]
        public void MachineryAndElectronics_AreDearerAtATradePostThanAtAnIndustrialStation()
        {
            int works = TestGoods.Economy("industrial"), trade = TestGoods.Economy("trade");
            Assert.That(Market.AskFactor(trade, TestGoods.Machinery), Is.GreaterThan(Market.AskFactor(works, TestGoods.Machinery)));
            Assert.That(Market.AskFactor(trade, TestGoods.Electronics), Is.GreaterThan(Market.AskFactor(works, TestGoods.Electronics)));
        }

        [Test]
        public void ElectronicsCostTenTimesMachineryToStartWith()
        {
            Assert.That(TestGoods.Electronics.Def.Price / TestGoods.Machinery.Def.Price, Is.EqualTo(10.0).Within(1e-9));
        }

        [Test]
        public void EveryGoodHasAPriceInAPing()
        {
            var p = Market.PingFor(0, 5);
            foreach (Good g in Market.TradedGoods(0))
            {
                Assert.That(p.Price(g), Is.GreaterThan(0.0));
                Assert.That(p.Bid(g), Is.GreaterThan(0.0));
                Assert.That(p.Ask(g), Is.GreaterThan(p.Bid(g)));
            }
            foreach (Good g in Market.AllGoods) Assert.That(p.TradesGood(g), Is.EqualTo(Market.Trades(0, g)));
        }

        [Test]
        public void OnlyShipyardsHaveTheShipyardEconomyAndTheJovianShipyardIsOne()
        {
            int yard = TestGoods.Economy("shipyard");
            Assert.That(yard, Is.GreaterThanOrEqualTo(0));
            Assert.That(Market.EconomyOf(0), Is.EqualTo(TestGoods.Economy("industrial")));
            Assert.That(Market.EconomyOf(1), Is.EqualTo(TestGoods.Economy("trade")));
            Assert.That(Market.EconomyOf(2), Is.EqualTo(yard));
            int yards = 0;
            for (int s = 3; s < 20000; s++)
            {
                bool isYard = Market.IsShipyard(s);
                if (isYard) yards++;
                Assert.That(Market.EconomyOf(s) == yard, Is.EqualTo(isYard), "station " + s);
            }
            Assert.That(yards, Is.InRange(50, 400));   // about one in a hundred
        }

        [Test]
        public void AShipyardBuysMachineryAndIsotopesAndSellsNeither()
        {
            int yard = TestGoods.Economy("shipyard");
            Assert.That(Market.AskFactor(yard, TestGoods.Machinery), Is.EqualTo(0.0));
            Assert.That(Market.AskFactor(yard, TestGoods.Isotopes), Is.EqualTo(0.0));
            Assert.That(Market.BidFactor(yard, TestGoods.Machinery), Is.EqualTo(1.5));
            Assert.That(Market.BidFactor(yard, TestGoods.Isotopes), Is.EqualTo(1.5));
        }
    }
}
