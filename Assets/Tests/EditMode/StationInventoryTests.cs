using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class StationInventoryTests
    {
        private const int Station = 4;   // a trade post, which buys and sells every base good

        [Test]
        public void Stock_StartsAtTheNormalLevelAndIsInThousands()
        {
            var inv = new StationInventory();
            double normal = inv.Normal(Station, TestGoods.Food);
            Assert.That(inv.Stock(Station, TestGoods.Food, 3.0), Is.EqualTo(normal));
            Assert.That(normal, Is.GreaterThan(300.0));   // 10 times a 100 unit hold, scaled by what the station makes
        }

        [Test]
        public void Buying_LowersStockAndRaisesThePrice()
        {
            var inv = new StationInventory();
            double before = inv.Pressure(Station, TestGoods.Machinery, 1.0);
            inv.Record(Station, TestGoods.Machinery, 1.0, 200, true);
            Assert.That(inv.Stock(Station, TestGoods.Machinery, 1.0), Is.EqualTo(inv.Normal(Station, TestGoods.Machinery) - 200.0).Within(1e-9));
            Assert.That(inv.Pressure(Station, TestGoods.Machinery, 1.0), Is.GreaterThan(before));
        }

        [Test]
        public void Selling_RaisesStockAndLowersThePrice()
        {
            var inv = new StationInventory();
            double before = inv.Pressure(Station, TestGoods.Machinery, 1.0);
            inv.Record(Station, TestGoods.Machinery, 1.0, 200, false);
            Assert.That(inv.Pressure(Station, TestGoods.Machinery, 1.0), Is.LessThan(before));
        }

        [Test]
        public void Recovery_HalvesTheEffectEveryHalfLife()
        {
            var inv = new StationInventory();
            inv.Record(Station, TestGoods.Isotopes, 0.0, 400, true);
            double normal = inv.Normal(Station, TestGoods.Isotopes);
            Assert.That(normal - inv.Stock(Station, TestGoods.Isotopes, inv.HalfLifeYears), Is.EqualTo(200.0).Within(1e-6));
            Assert.That(normal - inv.Stock(Station, TestGoods.Isotopes, 2.0 * inv.HalfLifeYears), Is.EqualTo(100.0).Within(1e-6));
        }

        [Test]
        public void ATradeDoesNotChangeThePast()
        {
            var inv = new StationInventory();
            inv.Record(Station, TestGoods.Food, 10.0, 300, true);
            Assert.That(inv.Stock(Station, TestGoods.Food, 9.0), Is.EqualTo(inv.Normal(Station, TestGoods.Food)));
        }

        [Test]
        public void TheStationRefusesWhenOutOfStockOrFull()
        {
            var inv = new StationInventory();
            int all = inv.MaxBuy(Station, TestGoods.Food, 0.0);
            inv.Record(Station, TestGoods.Food, 0.0, all, true);
            Assert.That(inv.MaxBuy(Station, TestGoods.Food, 0.0), Is.EqualTo(0));

            var full = new StationInventory();
            int room = full.MaxSell(Station, TestGoods.Food, 0.0);
            full.Record(Station, TestGoods.Food, 0.0, room, false);
            Assert.That(full.MaxSell(Station, TestGoods.Food, 0.0), Is.EqualTo(0));
        }

        [Test]
        public void ThePressureIsClamped()
        {
            var inv = new StationInventory();
            inv.Record(Station, TestGoods.Food, 0.0, inv.MaxBuy(Station, TestGoods.Food, 0.0), true);
            Assert.That(inv.Pressure(Station, TestGoods.Food, 0.0), Is.LessThanOrEqualTo(StationInventory.MaxPressure));
            Assert.That(inv.Pressure(Station, TestGoods.Food, 0.0), Is.GreaterThan(1.0));
        }

        [Test]
        public void APing_IncludesThePlayersEffectOnlyFromThenOn()
        {
            var inv = new StationInventory();
            MarketPing plain = Market.PingFor(Station, 24, inv);
            inv.Record(Station, TestGoods.Machinery, 2.5, 300, true);   // after month 24
            MarketPing after = Market.PingFor(Station, 24, inv);
            Assert.That(after.Price(TestGoods.Machinery), Is.EqualTo(plain.Price(TestGoods.Machinery)));
            MarketPing later = Market.PingFor(Station, 36, inv);
            Assert.That(later.Price(TestGoods.Machinery), Is.GreaterThan(Market.PingFor(Station, 36).Price(TestGoods.Machinery)));
        }

        [Test]
        public void UnitPrice_IncludesTheSpreadAndMovesWithTheSizeOfTheTrade()
        {
            var inv = new StationInventory();
            double small = inv.UnitPrice(Station, TestGoods.Machinery, 1.0, 1, true);
            double large = inv.UnitPrice(Station, TestGoods.Machinery, 1.0, 400, true);
            Assert.That(large, Is.GreaterThan(small));
            Assert.That(inv.UnitPrice(Station, TestGoods.Machinery, 1.0, 10, false), Is.LessThan(inv.UnitPrice(Station, TestGoods.Machinery, 1.0, 10, true)));
        }
    }
}
