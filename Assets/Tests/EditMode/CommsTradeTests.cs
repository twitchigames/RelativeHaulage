using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class CommsTradeTests
    {
        private static string Reason;
        private const double StationYears = 2.0;

        private static readonly Star Body = new Star(0, new Vec3(1.0, 0.0, 0.0), Vec3.Zero, 5f, 0.6f, false, false, "Body");

        // A station and good where the station sells the good and has plenty of it.
        private static void FindSeller(StationInventory inv, out int station, out Good good)
        {
            for (int s = 0; s < 200; s++)
                foreach (Good g in Market.TradedGoods(s))
                    if (Market.Sells(s, g) && inv.MaxBuy(s, g, StationYears) >= 20) { station = s; good = g; return; }
            Assert.Fail("No station sells anything in the test data.");
            station = 0; good = default(Good);
        }

        private static void FindBuyer(StationInventory inv, out int station, out Good good)
        {
            for (int s = 0; s < 200; s++)
                foreach (Good g in Market.TradedGoods(s))
                    if (Market.Buys(s, g) && inv.MaxSell(s, g, StationYears) >= 20) { station = s; good = g; return; }
            Assert.Fail("No station buys anything in the test data.");
            station = 0; good = default(Good);
        }

        private static CommsRequest SendBuy(CommsLink link, CargoHold hold, int station, Good good, int qty, double limit)
        {
            CommsRequest r;
            Assert.That(link.TrySendTrade(station, Body, new ShipState(Vec3.Zero, 0.0), hold, good, qty, true, limit, out r, out Reason), Is.True, Reason);
            return r;
        }

        [Test]
        public void SendingABuy_HoldsTheMostItCouldCost()
        {
            var inv = new StationInventory();
            int st; Good g; FindSeller(inv, out st, out g);
            var hold = new CargoHold(1000.0, 50);
            SendBuy(new CommsLink(), hold, st, g, 10, 20.0);
            Assert.That(hold.Credits, Is.EqualTo(800.0).Within(1e-9));
        }

        [Test]
        public void ABuyUnderItsLimit_GoesThroughAndGivesBackTheDifference()
        {
            var inv = new StationInventory();
            int st; Good g; FindSeller(inv, out st, out g);
            var hold = new CargoHold(100000.0, 50);
            var link = new CommsLink();
            CommsRequest r = SendBuy(link, hold, st, g, 10, 1e6);   // a limit nothing will reach
            CommsReply reply = CommsReplies.Trade(r, StationYears, inv, hold, 0.0);
            Assert.That(reply.Success, Is.True, reply.Reason);
            Assert.That(hold.Total(g), Is.EqualTo(10));
            Assert.That(hold.Credits, Is.EqualTo(100000.0 - 10 * reply.UnitPrice).Within(1e-6));
        }

        [Test]
        public void ABuyOverItsLimit_FailsAndEverythingIsGivenBack()
        {
            var inv = new StationInventory();
            int st; Good g; FindSeller(inv, out st, out g);
            var hold = new CargoHold(1000.0, 50);
            CommsRequest r = SendBuy(new CommsLink(), hold, st, g, 10, 0.0001);
            CommsReply reply = CommsReplies.Trade(r, StationYears, inv, hold, 0.0);
            Assert.That(reply.Success, Is.False);
            Assert.That(hold.Credits, Is.EqualTo(1000.0).Within(1e-9));
            Assert.That(hold.Total(g), Is.EqualTo(0));
        }

        [Test]
        public void ABuyTheStationCannotFill_IsNotTradedAtAll()
        {
            var inv = new StationInventory();
            int st; Good g; FindSeller(inv, out st, out g);
            int tooMany = inv.MaxBuy(st, g, StationYears) + 1;
            var hold = new CargoHold(1e9, tooMany + 10);
            CommsRequest r = SendBuy(new CommsLink(), hold, st, g, tooMany, 1e6);
            CommsReply reply = CommsReplies.Trade(r, StationYears, inv, hold, 0.0);
            Assert.That(reply.Success, Is.False);
            Assert.That(hold.Credits, Is.EqualTo(1e9).Within(1e-3));
            Assert.That(hold.Total(g), Is.EqualTo(0));
        }

        [Test]
        public void ABuyIsRefusedAtOnce_IfThePlayerCannotCoverTheLimit()
        {
            var inv = new StationInventory();
            int st; Good g; FindSeller(inv, out st, out g);
            var hold = new CargoHold(50.0, 50);
            CommsRequest r;
            Assert.That(new CommsLink().TrySendTrade(st, Body, new ShipState(Vec3.Zero, 0.0), hold, g, 10, true, 20.0, out r, out Reason), Is.False);
            Assert.That(hold.Credits, Is.EqualTo(50.0));
        }

        [Test]
        public void ASale_SetsGoodsAsideAndCannotBeSoldTwice()
        {
            var inv = new StationInventory();
            int st; Good g; FindBuyer(inv, out st, out g);
            var hold = new CargoHold(100000.0, 50);
            hold.TryBuy(g, 10, 1.0, 0.0, out Reason);
            var link = new CommsLink();
            CommsRequest r;
            Assert.That(link.TrySendTrade(st, Body, new ShipState(Vec3.Zero, 0.0), hold, g, 10, false, 0.0, out r, out Reason), Is.True);
            Assert.That(hold.Reserved(g), Is.EqualTo(10));
            Assert.That(link.TrySendTrade(st, Body, new ShipState(Vec3.Zero, 0.0), hold, g, 1, false, 0.0, out r, out Reason), Is.False);
        }

        [Test]
        public void ASaleTheStationTakes_PaysAtTheStationsPrice()
        {
            var inv = new StationInventory();
            int st; Good g; FindBuyer(inv, out st, out g);
            var rich = new CargoHold(100000.0, 50);
            rich.TryBuy(g, 10, 1.0, 0.0, out Reason);
            double before = rich.Credits;
            CommsRequest r;
            new CommsLink().TrySendTrade(st, Body, new ShipState(Vec3.Zero, 0.0), rich, g, 10, false, 0.0, out r, out Reason);
            CommsReply reply = CommsReplies.Trade(r, StationYears, inv, rich, 0.0);
            Assert.That(reply.Success, Is.True, reply.Reason);
            Assert.That(rich.Total(g), Is.EqualTo(0));
            Assert.That(rich.Reserved(g), Is.EqualTo(0));
            Assert.That(rich.Credits - before, Is.EqualTo(10 * reply.UnitPrice).Within(1e-6));   // fresh goods, so full quality
        }

        [Test]
        public void ASaleTheStationCannotTake_ReturnsTheGoodsToTheHold()
        {
            var inv = new StationInventory();
            int st; Good g; FindBuyer(inv, out st, out g);
            int tooMany = inv.MaxSell(st, g, StationYears) + 1;
            var hold = new CargoHold(1e9, tooMany + 10);
            hold.TryBuy(g, tooMany, 1.0, 0.0, out Reason);
            CommsRequest r;
            new CommsLink().TrySendTrade(st, Body, new ShipState(Vec3.Zero, 0.0), hold, g, tooMany, false, 0.0, out r, out Reason);
            double before = hold.Credits;
            CommsReply reply = CommsReplies.Trade(r, StationYears, inv, hold, 0.0);
            Assert.That(reply.Success, Is.False);
            Assert.That(hold.Total(g), Is.EqualTo(tooMany));
            Assert.That(hold.Reserved(g), Is.EqualTo(0));
            Assert.That(hold.Credits, Is.EqualTo(before));
        }
    }
}
