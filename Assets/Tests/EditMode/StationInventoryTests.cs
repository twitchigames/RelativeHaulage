using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class StationInventoryTests
    {
        private const int Station = 5;

        [Test]
        public void Stock_StartsAtTheNormalLevelAndIsInThousands()
        {
            var inv = new StationInventory();
            double normal = inv.Normal(Station, Good.Food);
            Assert.That(inv.Stock(Station, Good.Food, 3.0), Is.EqualTo(normal));
            Assert.That(normal, Is.GreaterThan(300.0));   // 10 times a 100 unit hold, scaled by what the station makes
        }

        [Test]
        public void Buying_LowersStockAndRaisesThePrice()
        {
            var inv = new StationInventory();
            double before = inv.Pressure(Station, Good.Machinery, 1.0);
            inv.Record(Station, Good.Machinery, 1.0, 200, true);
            Assert.That(inv.Stock(Station, Good.Machinery, 1.0), Is.EqualTo(inv.Normal(Station, Good.Machinery) - 200.0).Within(1e-9));
            Assert.That(inv.Pressure(Station, Good.Machinery, 1.0), Is.GreaterThan(before));
        }

        [Test]
        public void Selling_RaisesStockAndLowersThePrice()
        {
            var inv = new StationInventory();
            double before = inv.Pressure(Station, Good.Machinery, 1.0);
            inv.Record(Station, Good.Machinery, 1.0, 200, false);
            Assert.That(inv.Pressure(Station, Good.Machinery, 1.0), Is.LessThan(before));
        }

        [Test]
        public void Recovery_HalvesTheEffectEveryHalfLife()
        {
            var inv = new StationInventory();
            inv.Record(Station, Good.Isotopes, 0.0, 400, true);
            double normal = inv.Normal(Station, Good.Isotopes);
            Assert.That(normal - inv.Stock(Station, Good.Isotopes, inv.HalfLifeYears), Is.EqualTo(200.0).Within(1e-6));
            Assert.That(normal - inv.Stock(Station, Good.Isotopes, 2.0 * inv.HalfLifeYears), Is.EqualTo(100.0).Within(1e-6));
        }

        [Test]
        public void ATradeDoesNotChangeThePast()
        {
            var inv = new StationInventory();
            inv.Record(Station, Good.Food, 10.0, 300, true);
            Assert.That(inv.Stock(Station, Good.Food, 9.0), Is.EqualTo(inv.Normal(Station, Good.Food)));
        }

        [Test]
        public void TheStationRefusesWhenOutOfStockOrFull()
        {
            var inv = new StationInventory();
            int all = inv.MaxBuy(Station, Good.Food, 0.0);
            inv.Record(Station, Good.Food, 0.0, all, true);
            Assert.That(inv.MaxBuy(Station, Good.Food, 0.0), Is.EqualTo(0));

            var full = new StationInventory();
            int room = full.MaxSell(Station, Good.Food, 0.0);
            full.Record(Station, Good.Food, 0.0, room, false);
            Assert.That(full.MaxSell(Station, Good.Food, 0.0), Is.EqualTo(0));
        }

        [Test]
        public void ThePressureIsClamped()
        {
            var inv = new StationInventory();
            inv.Record(Station, Good.Food, 0.0, inv.MaxBuy(Station, Good.Food, 0.0), true);
            Assert.That(inv.Pressure(Station, Good.Food, 0.0), Is.LessThanOrEqualTo(StationInventory.MaxPressure));
            Assert.That(inv.Pressure(Station, Good.Food, 0.0), Is.GreaterThan(1.0));
        }

        [Test]
        public void APing_IncludesThePlayersEffectOnlyFromThenOn()
        {
            var inv = new StationInventory();
            MarketPing plain = Market.PingFor(Station, 24, inv);
            inv.Record(Station, Good.Machinery, 2.5, 300, true);   // after month 24
            MarketPing after = Market.PingFor(Station, 24, inv);
            Assert.That(after.Price(Good.Machinery), Is.EqualTo(plain.Price(Good.Machinery)));
            MarketPing later = Market.PingFor(Station, 36, inv);
            Assert.That(later.Price(Good.Machinery), Is.GreaterThan(Market.PingFor(Station, 36).Price(Good.Machinery)));
        }

        [Test]
        public void UnitPrice_IncludesTheSpreadAndMovesWithTheSizeOfTheTrade()
        {
            var inv = new StationInventory();
            double small = inv.UnitPrice(Station, Good.Machinery, 1.0, 1, true);
            double large = inv.UnitPrice(Station, Good.Machinery, 1.0, 400, true);
            Assert.That(large, Is.GreaterThan(small));
            Assert.That(inv.UnitPrice(Station, Good.Machinery, 1.0, 10, false), Is.LessThan(inv.UnitPrice(Station, Good.Machinery, 1.0, 10, true)));
        }
    }
}
