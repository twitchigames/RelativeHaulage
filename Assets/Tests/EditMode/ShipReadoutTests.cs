using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class ShipReadoutTests
    {
        private static int Size { get { return System.Math.Max(TestGoods.Food.Index, System.Math.Max(TestGoods.Isotopes.Index, TestGoods.Machinery.Index)) + 1; } }

        // A ping that trades the given goods at the given ask and bid.
        private static MarketPing Ping(params object[] goodAskBid)
        {
            var p = new MarketPing { Exists = true, Prices = new double[Size], Asks = new double[Size], Bids = new double[Size], Trades = new bool[Size] };
            for (int i = 0; i < goodAskBid.Length; i += 3)
            {
                Good g = (Good)goodAskBid[i];
                p.Asks[g.Index] = (double)goodAskBid[i + 1];
                p.Bids[g.Index] = (double)goodAskBid[i + 2];
                p.Trades[g.Index] = true;
            }
            return p;
        }

        [Test]
        public void TabGoesThroughThePagesAndWraps()
        {
            var r = new ShipReadout();
            Assert.That(r.Page, Is.EqualTo(ReadoutPage.Ship));
            r.Next(); Assert.That(r.Page, Is.EqualTo(ReadoutPage.Pings));
            r.Next(); Assert.That(r.Page, Is.EqualTo(ReadoutPage.Trade));
            r.Next(); Assert.That(r.Page, Is.EqualTo(ReadoutPage.News));
            r.Next(); Assert.That(r.Page, Is.EqualTo(ReadoutPage.Ship));
        }

        [Test]
        public void ChangingPageScrollsBackToTheTop()
        {
            var r = new ShipReadout();
            r.Set(ReadoutPage.Pings);
            r.ScrollBy(3, 20, 7);
            Assert.That(r.Scroll, Is.EqualTo(3));
            r.Set(ReadoutPage.Trade);
            Assert.That(r.Scroll, Is.EqualTo(0));
        }

        [Test]
        public void ScrollStopsAtBothEnds()
        {
            var r = new ShipReadout();
            r.ScrollBy(-5, 20, 7);
            Assert.That(r.Scroll, Is.EqualTo(0));
            r.ScrollBy(100, 20, 7);
            Assert.That(r.Scroll, Is.EqualTo(13));
            r.Clamp(10, 7);   // the list got shorter
            Assert.That(r.Scroll, Is.EqualTo(3));
            r.Clamp(4, 7);
            Assert.That(r.Scroll, Is.EqualTo(0));
        }

        [Test]
        public void BestTradeBuysWhereCheapestAndSellsWhereDearest()
        {
            Good food = TestGoods.Food;
            var stations = new[] { 10, 11, 12 };
            var pings = new[] { Ping(food, 12.0, 10.0), Ping(food, 9.0, 8.0), Ping(food, 15.0, 14.0) };
            var best = TradeInsights.Best(new[] { food }, stations, pings);
            Assert.That(best.Count, Is.EqualTo(1));
            Assert.That(best[0].BuyStation, Is.EqualTo(11));
            Assert.That(best[0].BuyPrice, Is.EqualTo(9.0));
            Assert.That(best[0].SellStation, Is.EqualTo(12));
            Assert.That(best[0].SellPrice, Is.EqualTo(14.0));
            Assert.That(best[0].Margin, Is.EqualTo(5.0).Within(1e-9));
        }

        [Test]
        public void AGoodWhoseBestBuyAndBestSellAreTheSameStationIsLeftOut()
        {
            Good food = TestGoods.Food;
            var stations = new[] { 10, 11 };
            var pings = new[] { Ping(food, 5.0, 20.0), Ping(food, 9.0, 8.0) };   // station 10 is cheapest to buy from and dearest to sell to
            Assert.That(TradeInsights.Best(new[] { food }, stations, pings), Is.Empty);
        }

        [Test]
        public void TradesAreSortedMostProfitableFirst()
        {
            Good food = TestGoods.Food, iso = TestGoods.Isotopes;
            var stations = new[] { 10, 11 };
            var pings = new[] { Ping(food, 10.0, 9.0, iso, 100.0, 90.0), Ping(food, 12.0, 11.0, iso, 130.0, 120.0) };
            var best = TradeInsights.Best(new[] { food, iso }, stations, pings);
            Assert.That(best.Count, Is.EqualTo(2));
            Assert.That(best[0].Good.Id, Is.EqualTo(iso.Id));   // margin 20 beats margin 1
        }

        [Test]
        public void StationsWithNoPingAreSkipped()
        {
            Good food = TestGoods.Food;
            var stations = new[] { 10, 11, 12 };
            var none = new MarketPing { Exists = false };
            var pings = new[] { Ping(food, 9.0, 8.0), none, Ping(food, 15.0, 14.0) };
            var best = TradeInsights.Best(new[] { food }, stations, pings);
            Assert.That(best.Count, Is.EqualTo(1));
            Assert.That(best[0].BuyStation, Is.EqualTo(10));
            Assert.That(best[0].SellStation, Is.EqualTo(12));
        }
    }
}
