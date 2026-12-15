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
            var hold = new CargoHold(1e9, 50);
            var link = new CommsLink();
            CommsRequest r = SendBuy(link, hold, st, g, 10, 1e6);   // a limit nothing will reach (holds 10 million)
            CommsReply reply = CommsReplies.Trade(r, StationYears, inv, hold, 0.0);
            Assert.That(reply.Success, Is.True, reply.Reason);
            Assert.That(hold.Total(g), Is.EqualTo(10));
            Assert.That(hold.Credits, Is.EqualTo(1e9 - 10 * reply.UnitPrice).Within(1e-3));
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
            CommsRequest r = SendBuy(new CommsLink(), hold, st, g, tooMany, 10.0);   // the limit does not matter, the stock fails first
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

        [Test]
        public void ATradeBeyondTheRange_IsRefusedAndNothingIsHeld()
        {
            var inv = new StationInventory();
            int st; Good g; FindSeller(inv, out st, out g);
            var hold = new CargoHold(1000.0, 50);
            CommsRequest r;
            // The station is a light-year away and the range is a thousandth of that.
            Assert.That(new CommsLink().TrySendTrade(st, Body, new ShipState(Vec3.Zero, 0.0), hold, g, 10, true, 20.0, 0.001, out r, out Reason), Is.False);
            Assert.That(Reason, Does.Contain("Too far"));
            Assert.That(r, Is.Null);
            Assert.That(hold.Credits, Is.EqualTo(1000.0));
        }

        [Test]
        public void ATradeWithinTheRange_IsSent()
        {
            var inv = new StationInventory();
            int st; Good g; FindSeller(inv, out st, out g);
            var hold = new CargoHold(1000.0, 50);
            CommsRequest r;
            var ship = new ShipState(new Vec3(0.9999995, 0.0, 0.0), 0.0);   // half a millionth of a light-year away
            Assert.That(new CommsLink().TrySendTrade(st, Body, ship, hold, g, 10, true, 20.0, 0.001, out r, out Reason), Is.True, Reason);
            Assert.That(hold.Credits, Is.EqualTo(800.0).Within(1e-9));
        }

        [Test]
        public void ShipClockAtAPastMoment_IsFoundBetweenSamples()
        {
            var link = new CommsLink();
            var ship = new ShipState(Vec3.Zero, 0.0, new Vec3(0.6, 0.0, 0.0));   // gamma 1.25
            link.Observe(ship);
            ship.Coast(4.0);   // 5 years of galaxy time
            link.Observe(ship);
            Assert.That(link.ShipYearsAt(2.5), Is.EqualTo(2.0).Within(1e-6));
            Assert.That(link.ShipYearsAt(-1.0), Is.EqualTo(0.0).Within(1e-9));
            Assert.That(link.ShipYearsAt(99.0), Is.EqualTo(4.0).Within(1e-6));
        }

        [Test]
        public void APurchaseStartsAgeingWhenTheStationSellsItNotWhenTheReplyArrives()
        {
            var inv = new StationInventory();
            Good food = TestGoods.Food;
            int st = -1;
            for (int s = 0; s < 200 && st < 0; s++)
                if (Market.Sells(s, food) && inv.MaxBuy(s, food, StationYears) >= 20) st = s;
            if (st < 0) Assert.Ignore("No station sells food in the test data.");

            double day = 1.0 / 365.25;
            var body = new Star(0, new Vec3(day, 0.0, 0.0), Vec3.Zero, 5f, 0.6f, false, false, "Body");
            var hold = new CargoHold(1e6, 50);
            var link = new CommsLink();
            var ship = new ShipState(Vec3.Zero, 0.0);
            CommsRequest r;
            Assert.That(link.TrySendTrade(st, body, ship, hold, food, 5, true, 1e5, out r, out Reason), Is.True, Reason);
            Assert.That(r.ReceivedAt, Is.EqualTo(day).Within(1e-9));

            ship.Coast(2.0 * day);   // the reply arrives two days after sending
            link.Observe(ship);
            CommsReply reply = CommsReplies.Trade(r, StationYears, inv, hold, link.ShipYearsAt(r.ReceivedAt));
            Assert.That(reply.Success, Is.True, reply.Reason);

            // One day has passed since the station sold it, so one day of shelf life is gone.
            Assert.That(hold.Quality(food, ship.ProperTime), Is.EqualTo(1.0 - 1.0 / food.Def.ShelfLifeDays).Within(1e-6));
        }
    }
}
