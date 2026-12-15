using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class CargoHoldTests
    {
        private static string Reason;

        private static double ShelfLifeYears { get { return TestGoods.Food.Def.ShelfLifeDays / 365.25; } }

        [Test]
        public void Buying_SpendsCreditsAndFillsTheHold()
        {
            var hold = new CargoHold(1000.0, 50);
            Assert.That(hold.TryBuy(TestGoods.Isotopes, 10, 20.0, 0.0, out Reason), Is.True);
            Assert.That(hold.Credits, Is.EqualTo(800.0).Within(1e-9));
            Assert.That(hold.Total(TestGoods.Isotopes), Is.EqualTo(10));
            Assert.That(hold.Free, Is.EqualTo(40));
        }

        [Test]
        public void Buying_IsRefusedWithoutCreditsOrRoom()
        {
            var hold = new CargoHold(100.0, 5);
            Assert.That(hold.TryBuy(TestGoods.Food, 6, 1.0, 0.0, out Reason), Is.False);   // no room
            Assert.That(hold.TryBuy(TestGoods.Food, 5, 30.0, 0.0, out Reason), Is.False);  // no credits
            Assert.That(hold.Credits, Is.EqualTo(100.0));
        }

        [Test]
        public void Selling_PaysCreditsAndEmptiesTheHold()
        {
            var hold = new CargoHold(0.0, 50);
            hold.TryBuy(TestGoods.Isotopes, 0, 1.0, 0.0, out Reason);
            var rich = new CargoHold(1000.0, 50);
            rich.TryBuy(TestGoods.Isotopes, 10, 10.0, 0.0, out Reason);
            Assert.That(rich.TrySell(TestGoods.Isotopes, 4, 25.0, 0.0, out Reason), Is.True);
            Assert.That(rich.Total(TestGoods.Isotopes), Is.EqualTo(6));
            Assert.That(rich.Credits, Is.EqualTo(1000.0 - 100.0 + 100.0).Within(1e-9));
        }

        [Test]
        public void Selling_MoreThanYouHaveIsRefused()
        {
            var hold = new CargoHold(1000.0, 50);
            Assert.That(hold.TrySell(TestGoods.Isotopes, 1, 10.0, 0.0, out Reason), Is.False);
        }

        [Test]
        public void Food_IsFreshUntilItsShelfLifeThenSpoils()
        {
            var hold = new CargoHold(1000.0, 50);
            hold.TryBuy(TestGoods.Food, 10, 1.0, 0.0, out Reason);
            Assert.That(hold.Count(TestGoods.Food, ShelfLifeYears * 0.99), Is.EqualTo(10));
            Assert.That(hold.Count(TestGoods.Food, ShelfLifeYears * 1.01), Is.EqualTo(0));
            Assert.That(hold.Spoiled(TestGoods.Food, ShelfLifeYears * 1.01), Is.EqualTo(10));
        }

        [Test]
        public void SpoiledFood_CannotBeSoldAndStillTakesRoomUntilDumped()
        {
            var hold = new CargoHold(1000.0, 10);
            hold.TryBuy(TestGoods.Food, 10, 1.0, 0.0, out Reason);
            double later = ShelfLifeYears * 2.0;
            Assert.That(hold.TrySell(TestGoods.Food, 1, 5.0, later, out Reason), Is.False);
            Assert.That(hold.Free, Is.EqualTo(0));
            Assert.That(hold.DumpSpoiled(later), Is.EqualTo(10));
            Assert.That(hold.Free, Is.EqualTo(10));
        }

        [Test]
        public void SellingFood_TakesTheOldestFreshBatchFirst()
        {
            var hold = new CargoHold(1000.0, 50);
            hold.TryBuy(TestGoods.Food, 5, 1.0, 0.0, out Reason);
            hold.TryBuy(TestGoods.Food, 5, 1.0, 0.3, out Reason);
            hold.TrySell(TestGoods.Food, 5, 1.0, 0.4, out Reason);
            // The first batch went, so the oldest fresh food left was bought at 0.3 years.
            double days = hold.OldestFreshExpiresInDays(TestGoods.Food, 0.4);
            Assert.That(days, Is.EqualTo((ShelfLifeYears - 0.1) * 365.25).Within(1e-6));
        }

        [Test]
        public void FoodQuality_FallsSteadilyFromFullToNothing()
        {
            var hold = new CargoHold(1000.0, 50);
            hold.TryBuy(TestGoods.Food, 10, 1.0, 0.0, out Reason);
            Assert.That(hold.Quality(TestGoods.Food, 0.0), Is.EqualTo(1.0).Within(1e-9));
            Assert.That(hold.Quality(TestGoods.Food, ShelfLifeYears * 0.5), Is.EqualTo(0.5).Within(1e-9));
        }

        [Test]
        public void SellingHalfSpoiledFood_PaysHalf()
        {
            var hold = new CargoHold(0.0 + 100.0, 50);
            hold.TryBuy(TestGoods.Food, 10, 1.0, 0.0, out Reason);        // credits now 90
            hold.TrySell(TestGoods.Food, 10, 10.0, ShelfLifeYears * 0.5, out Reason);
            Assert.That(hold.Credits, Is.EqualTo(90.0 + 10 * 10.0 * 0.5).Within(1e-6));
        }

        [Test]
        public void ARefrigeratorKeepsFoodValuableForLonger()
        {
            var hold = new CargoHold(1000.0, 50) { ShelfLifeMultiplier = 2.0 };
            hold.TryBuy(TestGoods.Food, 10, 1.0, 0.0, out Reason);
            Assert.That(hold.Quality(TestGoods.Food, ShelfLifeYears * 0.5), Is.EqualTo(0.75).Within(1e-9));
        }
    }
}
