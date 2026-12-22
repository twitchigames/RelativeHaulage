using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class CommsRepliesTests
    {
        private static string Reason;

        private static CommsRequest Send(CommsKind kind, int station, Vec3 stationAt)
        {
            var link = new CommsLink();
            var hold = new CargoHold(1000.0, 10);
            var body = new Star(0, stationAt, Vec3.Zero, 5f, 0.6f, false, false, "Body");
            CommsRequest r;
            Assert.That(link.TrySend(kind, station, body, new ShipState(Vec3.Zero, 0.0), hold, out r, out Reason), Is.True);
            return r;
        }

        [Test]
        public void StationClockIsReadAtTheMomentItHeardTheRequest()
        {
            // A station at rest, 4 ly away, hears a request sent at time 0 at time 4. Its clock then reads 4.
            CommsRequest r = Send(CommsKind.Prices, 0, new Vec3(4.0, 0.0, 0.0));
            var body = new Star(0, new Vec3(4.0, 0.0, 0.0), Vec3.Zero, 5f, 0.6f, false, false, "Body");
            Assert.That(CommsReplies.StationYearsAt(r, body), Is.EqualTo(4.0).Within(1e-9));
        }

        [Test]
        public void PricesListEveryGoodTheStationTrades()
        {
            CommsRequest r = Send(CommsKind.Prices, 3, new Vec3(1.0, 0.0, 0.0));
            CommsReply reply = CommsReplies.Prices(r, 1.0, new StationInventory());
            Assert.That(reply.Kind, Is.EqualTo(CommsKind.Prices));
            Assert.That(reply.Prices.Count, Is.EqualTo(Market.TradedGoods(3).Length));
            foreach (PriceLine line in reply.Prices)
                Assert.That(line.Ask > 0.0 || line.Bid > 0.0, Is.True);
        }

        [Test]
        public void PricesMatchTheMarketAtTheTimeTheStationHeard()
        {
            CommsRequest r = Send(CommsKind.Prices, 3, new Vec3(1.0, 0.0, 0.0));
            var inv = new StationInventory();
            CommsReply reply = CommsReplies.Prices(r, 7.25, inv);
            foreach (PriceLine line in reply.Prices)
            {
                double mid = Market.PriceAt(3, line.Good, 7.25, inv);
                if (Market.Sells(3, line.Good)) Assert.That(line.Ask, Is.EqualTo(Market.AskPrice(3, line.Good, mid)).Within(1e-9));
                else Assert.That(line.Ask, Is.EqualTo(0.0));
                if (Market.Buys(3, line.Good)) Assert.That(line.Bid, Is.EqualTo(Market.BidPrice(3, line.Good, mid)).Within(1e-9));
                else Assert.That(line.Bid, Is.EqualTo(0.0));
            }
        }

        [Test]
        public void TheSameQuestionAtTheSameTimeGivesTheSameAnswer()
        {
            CommsRequest r = Send(CommsKind.Prices, 3, new Vec3(1.0, 0.0, 0.0));
            var inv = new StationInventory();
            CommsReply a = CommsReplies.Prices(r, 2.0, inv), b = CommsReplies.Prices(r, 2.0, inv);
            for (int i = 0; i < a.Prices.Count; i++) Assert.That(a.Prices[i].Ask, Is.EqualTo(b.Prices[i].Ask));
        }

        [Test]
        public void StandingScalesWhatTheStationChargesAndPays()
        {
            CommsRequest r = Send(CommsKind.Prices, 3, new Vec3(1.0, 0.0, 0.0));
            var inv = new StationInventory();
            CommsReply plain = CommsReplies.Prices(r, 2.0, inv), dear = CommsReplies.Prices(r, 2.0, inv, 1.1, 0.9);
            for (int i = 0; i < plain.Prices.Count; i++)
            {
                Assert.That(dear.Prices[i].Ask, Is.EqualTo(plain.Prices[i].Ask * 1.1).Within(1e-9));
                Assert.That(dear.Prices[i].Bid, Is.EqualTo(plain.Prices[i].Bid * 0.9).Within(1e-9));
            }
        }

        [Test]
        public void StationInfoCarriesWhatTheStationIs()
        {
            CommsRequest r = Send(CommsKind.StationInfo, 2, new Vec3(1.0, 0.0, 0.0));
            CommsReply reply = CommsReplies.StationInfo(r, 1.0, "Port Test", "Test Star", true, 5);
            Assert.That(reply.StationName, Is.EqualTo("Port Test"));
            Assert.That(reply.HostName, Is.EqualTo("Test Star"));
            Assert.That(reply.Shipyard, Is.True);
            Assert.That(reply.Owner, Is.EqualTo(5));
            Assert.That(reply.Economy, Is.EqualTo(Market.EconomyOf(2)));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OnlyAShipyardOpensItsDesigner(bool shipyard)
        {
            CommsRequest r = Send(CommsKind.Designer, 0, new Vec3(1.0, 0.0, 0.0));
            CommsReply reply = CommsReplies.Designer(r, 1.0, shipyard);
            Assert.That(reply.Kind, Is.EqualTo(CommsKind.Designer));
            Assert.That(reply.Granted, Is.EqualTo(shipyard));
        }

        [Test]
        public void DockingIsRefusedForNowBecauseItIsNotBuilt()
        {
            CommsRequest r = Send(CommsKind.DockingPermission, 0, new Vec3(1.0, 0.0, 0.0));
            CommsReply reply = CommsReplies.DockingPermission(r, 1.0);
            Assert.That(reply.Granted, Is.False);
            Assert.That(reply.Note, Is.Not.Empty);
        }
    }
}
