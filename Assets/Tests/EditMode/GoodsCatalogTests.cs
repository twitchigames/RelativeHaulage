using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RelativisticTrader.Core.Tests
{
    public class GoodsCatalogTests
    {
        private static readonly string[] Economies =
        {
            "id: farm\nname: Farm\nsolid: Dodecahedron\nsuffix: Agri Ring",
            "id: trade\nname: Trade\nsuffix: Exchange\nsuffix: Waypoint",
            "id: mining",
        };

        private const string Grain = "id: grain\nname: Grain\nprice: 20\nlegal: legal\naffinity: farm 0.5";
        private const string Milk = "id: milk\nname: Milk\nprice: 10\nspoils-in-days: 10\naffinity: farm 0.5\naffinity: trade 1.0\naffinity: mining 1.0";
        private const string Ore = "id: ore\nname: Ore\nprice: 30\naffinity: mining 0.5\naffinity: farm 1.0\naffinity: trade 1.0";

        // ---- The base game's own files ----

        [Test]
        public void TheBaseGameFilesLoadWithoutProblems()
        {
            Assert.That(GoodsCatalog.Problems, Is.Empty);
            Assert.That(GoodsCatalog.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(GoodsCatalog.Economies.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(TestGoods.Food.Def.Spoils, Is.True);
            Assert.That(TestGoods.Food.Def.ShelfLifeDays, Is.EqualTo(600.0));
            Assert.That(TestGoods.Machinery.Def.Spoils, Is.False);
        }

        [Test]
        public void GoodsAreInOrderOfId()
        {
            for (int i = 1; i < GoodsCatalog.Count; i++)
                Assert.That(string.CompareOrdinal(GoodsCatalog.Goods[i - 1].Id, GoodsCatalog.Goods[i].Id), Is.LessThan(0));
        }

        // ---- Reading a good ----

        [Test]
        public void AGoodIsReadFromKeyValueLines()
        {
            var problems = new List<string>();
            GoodDef g = GoodsCatalog.ParseGood("# a comment\n\nid: Salt\nname: Sea Salt\nprice: 12.5\nspoils-in-days: 30\nlegal: restricted\naffinity: farm 0.5\naffinity: Mining 2", "x", "salt.txt", problems);
            Assert.That(problems, Is.Empty);
            Assert.That(g.Id, Is.EqualTo("salt"));
            Assert.That(g.Name, Is.EqualTo("Sea Salt"));
            Assert.That(g.Price, Is.EqualTo(12.5));
            Assert.That(g.ShelfLifeDays, Is.EqualTo(30.0));
            Assert.That(g.Legal, Is.EqualTo("restricted"));
            // One number means the usual gap either side of it.
            Assert.That(g.SellsFactor("farm"), Is.EqualTo(0.5 * (1.0 + 0.5 * Market.Spread)).Within(1e-12));
            Assert.That(g.BuysFactor("farm"), Is.EqualTo(0.5 * (1.0 - 0.5 * Market.Spread)).Within(1e-12));
            Assert.That(g.SellsFactor("mining"), Is.EqualTo(2.0 * (1.0 + 0.5 * Market.Spread)).Within(1e-12));
            // An economy the file does not name gets the usual gap round one.
            Assert.That(g.SellsFactor("trade"), Is.EqualTo(1.0 + 0.5 * Market.Spread).Within(1e-12));
            Assert.That(g.BuysFactor("trade"), Is.EqualTo(1.0 - 0.5 * Market.Spread).Within(1e-12));
        }

        [Test]
        public void BuysAndSellsCanBeGivenSeparatelyInAnyOrderWithOrWithoutPunctuation()
        {
            var problems = new List<string>();
            GoodDef g = GoodsCatalog.ParseGood(
                "id: a\nprice: 1\naffinity: industrial, buys : 1.5 sells: 1.2\naffinity: mining sells 0.4 buys 0.3\naffinity: farm,sells,0.9,buys,0.8", "a", "a.txt", problems);
            Assert.That(problems, Is.Empty);
            Assert.That(g.BuysFactor("industrial"), Is.EqualTo(1.5));
            Assert.That(g.SellsFactor("industrial"), Is.EqualTo(1.2));
            Assert.That(g.BuysFactor("mining"), Is.EqualTo(0.3));
            Assert.That(g.SellsFactor("mining"), Is.EqualTo(0.4));
            Assert.That(g.BuysFactor("farm"), Is.EqualTo(0.8));
            Assert.That(g.SellsFactor("farm"), Is.EqualTo(0.9));
        }

        [Test]
        public void AFactorLeftOutFollowsTheOtherWithTheUsualGap()
        {
            var problems = new List<string>();
            GoodDef g = GoodsCatalog.ParseGood("id: a\nprice: 1\naffinity: farm sells 2.0\naffinity: mining buys 1.0", "a", "a.txt", problems);
            Assert.That(problems, Is.Empty);
            Assert.That(g.BuysFactor("farm"), Is.EqualTo(2.0 * Market.MinBidOverAsk).Within(1e-12));
            Assert.That(g.SellsFactor("mining"), Is.EqualTo(1.0 / Market.MinBidOverAsk).Within(1e-12));
        }

        [Test]
        public void ABadBuysOrSellsLineIsReportedAndIgnored_TheGoodStays()
        {
            var problems = new List<string>();
            foreach (string text in new[] { "id: a\nprice: 1\naffinity: farm buys", "id: b\nprice: 1\naffinity: farm sells 1 buys",
                                            "id: c\nprice: 1\naffinity: farm swaps 1.0", "id: d\nprice: 1\naffinity: farm buys -1 sells 1" })
            {
                GoodDef g = GoodsCatalog.ParseGood(text, "x", "x.txt", problems);
                Assert.That(g, Is.Not.Null);
                Assert.That(g.Affinity.ContainsKey("farm"), Is.False);
            }
            Assert.That(problems.Count, Is.EqualTo(4));
        }

        [Test]
        public void AStationThatWantsAGoodPaysMoreForItThanOneThatMakesIt()
        {
            string wanted = "id: iso\nprice: 40\naffinity: farm buys 1.1 sells 1.3\naffinity: mining buys 0.35 sells 0.4\naffinity: trade 1.0";
            TestGoods.WithCatalogue(Economies, new[] { wanted }, () =>
            {
                Good iso = GoodsCatalog.Find("iso");
                int farm = TestGoods.Economy("farm"), mining = TestGoods.Economy("mining");
                Assert.That(Market.BidFactor(farm, iso), Is.GreaterThan(Market.BidFactor(mining, iso)));
                Assert.That(Market.AskFactor(farm, iso), Is.GreaterThan(Market.AskFactor(mining, iso)));
            });
        }

        [Test]
        public void AZeroFactorIsAllowedOnOneSideButNotBoth()
        {
            var problems = new List<string>();
            GoodDef g = GoodsCatalog.ParseGood("id: a\nprice: 1\naffinity: mining sells 1.0 buys 0.0", "a", "a.txt", problems);
            Assert.That(problems, Is.Empty);
            Assert.That(g.BuysFactor("mining"), Is.EqualTo(0.0));
            Assert.That(g.SellsFactor("mining"), Is.EqualTo(1.0));
            GoodDef sink = GoodsCatalog.ParseGood("id: b\nprice: 1\naffinity: mining sells 0 buys 1.4", "b", "b.txt", problems);
            Assert.That(sink.SellsFactor("mining"), Is.EqualTo(0.0));
            Assert.That(sink.BuysFactor("mining"), Is.EqualTo(1.4));
            // Zero on both sides would mean the station never deals in it, so the line is ignored and the good stays.
            Assert.That(GoodsCatalog.ParseGood("id: c\nprice: 1\naffinity: mining sells 0 buys 0", "c", "c.txt", problems).Affinity.ContainsKey("mining"), Is.False);
            Assert.That(GoodsCatalog.ParseGood("id: d\nprice: 1\naffinity: mining 0", "d", "d.txt", problems).Affinity.ContainsKey("mining"), Is.False);
        }

        [Test]
        public void SellsZeroWithNoBuysStillBuysAtTheUsualPrice()
        {
            var problems = new List<string>();
            GoodDef g = GoodsCatalog.ParseGood("id: a\nprice: 1\naffinity: mining sells 0", "a", "a.txt", problems);
            Assert.That(g.BuysFactor("mining"), Is.EqualTo(1.0 - 0.5 * Market.Spread).Within(1e-12));
        }

        [Test]
        public void AStationThatNeverSellsAGoodStillBuysItButRefusesToSellIt()
        {
            string food = "id: grub\nprice: 25\naffinity: mining sells 0 buys 1.4\naffinity: farm 1.0\naffinity: trade 1.0";
            TestGoods.WithCatalogue(Economies, new[] { food }, () =>
            {
                Good g = GoodsCatalog.Find("grub");
                int station = -1;
                for (int s = 3; s < 300 && station < 0; s++) if (Market.EconomyDefOf(s).Id == "mining") station = s;
                Assert.That(station, Is.GreaterThan(0));

                var inv = new StationInventory();
                Assert.That(Market.Trades(station, g), Is.True);
                Assert.That(Market.Sells(station, g), Is.False);
                Assert.That(Market.Buys(station, g), Is.True);
                Assert.That(inv.MaxBuy(station, g, 1.0), Is.EqualTo(0));
                Assert.That(inv.MaxSell(station, g, 1.0), Is.GreaterThan(0));
                Assert.That(Market.AskPrice(station, g, 25.0), Is.EqualTo(0.0));
                Assert.That(Market.BidPrice(station, g, 25.0), Is.EqualTo(25.0 * 1.4).Within(1e-9));   // the floor does not cut it down

                MarketPing p = Market.PingFor(station, 5);
                Assert.That(p.Ask(g), Is.EqualTo(0.0));
                Assert.That(p.Bid(g), Is.GreaterThan(0.0));
            });
        }

        [Test]
        public void BuysZeroWithNoSellsStillSellsAtTheUsualPrice()
        {
            var problems = new List<string>();
            GoodDef g = GoodsCatalog.ParseGood("id: a\nprice: 1\naffinity: mining buys 0", "a", "a.txt", problems);
            Assert.That(g.SellsFactor("mining"), Is.EqualTo(1.0 + 0.5 * Market.Spread).Within(1e-12));
        }

        [Test]
        public void AStationThatNeverBuysAGoodStillSellsItButRefusesToTakeItBack()
        {
            string ore = "id: ore\nprice: 30\naffinity: mining sells 1.0 buys 0.0\naffinity: farm 1.0\naffinity: trade 1.0";
            TestGoods.WithCatalogue(Economies, new[] { ore }, () =>
            {
                Good g = GoodsCatalog.Find("ore");
                int station = -1;
                for (int s = 3; s < 300 && station < 0; s++) if (Market.EconomyDefOf(s).Id == "mining") station = s;
                Assert.That(station, Is.GreaterThan(0));

                var inv = new StationInventory();
                Assert.That(Market.Trades(station, g), Is.True);
                Assert.That(Market.Buys(station, g), Is.False);
                Assert.That(inv.MaxBuy(station, g, 1.0), Is.GreaterThan(0));
                Assert.That(inv.MaxSell(station, g, 1.0), Is.EqualTo(0));
                Assert.That(Market.BidPrice(station, g, 30.0), Is.EqualTo(0.0));
                Assert.That(Market.AskPrice(station, g, 30.0), Is.GreaterThan(0.0));

                MarketPing p = Market.PingFor(station, 5);
                Assert.That(p.Ask(g), Is.GreaterThan(0.0));
                Assert.That(p.Bid(g), Is.EqualTo(0.0));

                // Other economies still buy it.
                int farm = -1;
                for (int s = 3; s < 300 && farm < 0; s++) if (Market.EconomyDefOf(s).Id == "farm") farm = s;
                Assert.That(Market.Buys(farm, g), Is.True);
            });
        }

        [Test]
        public void AStationNeverPaysMoreThanItCharges()
        {
            // The file says the station buys for more than it sells for. The least gap is enforced anyway.
            string greedy = "id: iso\nprice: 40\naffinity: farm buys 2.0 sells 1.0\naffinity: trade 1.0\naffinity: mining 1.0";
            TestGoods.WithCatalogue(Economies, new[] { greedy }, () =>
            {
                Good iso = GoodsCatalog.Find("iso");
                int farm = TestGoods.Economy("farm");
                Assert.That(Market.BidFactor(farm, iso), Is.EqualTo(Market.AskFactor(farm, iso) * Market.MinBidOverAsk).Within(1e-12));
                for (int s = 3; s < 200; s++)
                {
                    double mid = Market.BasePrice(s, iso);
                    Assert.That(Market.BidPrice(s, iso, mid), Is.LessThan(Market.AskPrice(s, iso, mid)), "station " + s);
                }
            });
        }

        [Test]
        public void TheFileNameIsTheIdWhenThereIsNoIdLine()
        {
            var problems = new List<string>();
            GoodDef g = GoodsCatalog.ParseGood("price: 5", "tea", "tea.txt", problems);
            Assert.That(g.Id, Is.EqualTo("tea"));
            Assert.That(g.Name, Is.EqualTo("tea"));
        }

        [Test]
        public void AGoodWithABadOrMissingPriceGetsAFittingOneWithAReason()
        {
            var problems = new List<string>();
            foreach (string text in new[] { "id: a\nprice: -3", "id: b\nprice: lots", "id: c" })
            {
                GoodDef g = GoodsCatalog.ParseGood(text, "x", "x.txt", problems);
                Assert.That(g, Is.Not.Null);
                Assert.That(g.Price, Is.InRange(10.0, 1000.0));
                Assert.That(GoodsCatalog.ParseGood(text, "x", "x.txt", new List<string>()).Price, Is.EqualTo(g.Price));   // the same every time
            }
            Assert.That(problems.Count, Is.EqualTo(3));
        }

        [Test]
        public void ABadAffinityOrSpoilageIsReported_AndTheGoodStays()
        {
            var problems = new List<string>();
            Assert.That(GoodsCatalog.ParseGood("id: a\nprice: 1\naffinity: farm 0", "a", "a.txt", problems).Affinity.ContainsKey("farm"), Is.False);
            Assert.That(GoodsCatalog.ParseGood("id: b\nprice: 1\naffinity: farm", "b", "b.txt", problems).Affinity.ContainsKey("farm"), Is.False);
            Assert.That(GoodsCatalog.ParseGood("id: c\nprice: 1\nspoils-in-days: -1", "c", "c.txt", problems).ShelfLifeDays, Is.InRange(100.0, 1000.0));
            Assert.That(problems.Count, Is.EqualTo(3));
        }

        [Test]
        public void ABadIdIsCleanedOrMade_NeverDropped()
        {
            var problems = new List<string>();
            Assert.That(GoodsCatalog.ParseGood("id: Sea Salt!\nprice: 1", "x", "x.txt", problems).Id, Is.EqualTo("sea-salt"));
            Assert.That(GoodsCatalog.ParseGood("id: ???\nprice: 1", "???", "???.txt", problems).Id.StartsWith("unnamed-"), Is.True);
            Assert.That(GoodsCatalog.ParseEconomy("id: Moon Base\nname: Moon", "x", "x.txt", problems).Id, Is.EqualTo("moon-base"));
            Assert.That(problems.Count, Is.EqualTo(3));
        }

        [Test]
        public void AnUnknownKeyIsNotedAndIgnored()
        {
            var problems = new List<string>();
            GoodDef g = GoodsCatalog.ParseGood("id: a\nprice: 1\ncolour: red", "a", "a.txt", problems);
            Assert.That(g, Is.Not.Null);
            Assert.That(problems.Count, Is.EqualTo(1));
        }

        [Test]
        public void NumbersAreReadWithADotWhateverTheComputersLanguage()
        {
            var problems = new List<string>();
            var old = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                GoodDef g = GoodsCatalog.ParseGood("id: a\nprice: 2.5", "a", "a.txt", problems);
                Assert.That(g.Price, Is.EqualTo(2.5));
            }
            finally { System.Threading.Thread.CurrentThread.CurrentCulture = old; }
        }

        // ---- Reading an economy ----

        [Test]
        public void AnEconomyHasASolidAndNamingWords()
        {
            var problems = new List<string>();
            EconomyDef e = GoodsCatalog.ParseEconomy(Economies[1], "x", "trade.txt", problems);
            Assert.That(e.Id, Is.EqualTo("trade"));
            Assert.That(e.Suffixes, Is.EqualTo(new[] { "Exchange", "Waypoint" }));
            Assert.That(GoodsCatalog.ParseEconomy("id: bare", "x", "bare.txt", problems).Suffixes, Is.EqualTo(new[] { "Station" }));
        }

        [Test]
        public void AnEconomyThatNamesNoSolidStillGetsOneAndTheShipyardStaysAnIcosahedron()
        {
            TestGoods.WithCatalogue(Economies, new[] { Grain }, () =>
            {
                int farm = TestGoods.Economy("farm"), mining = TestGoods.Economy("mining");
                Assert.That(PlatonicSolid.ForStation(farm, false), Is.EqualTo(SolidKind.Dodecahedron));
                Assert.That(System.Enum.IsDefined(typeof(SolidKind), PlatonicSolid.ForStation(mining, false)), Is.True);
                Assert.That(PlatonicSolid.ForStation(mining, true), Is.EqualTo(SolidKind.Icosahedron));
            });
        }

        // ---- Loading ----

        [Test]
        public void ALaterFileWithTheSameIdReplacesTheEarlierOne()
        {
            TestGoods.WithCatalogue(Economies, new[] { "id: grain\nprice: 20", "id: grain\nname: Better Grain\nprice: 99" }, () =>
            {
                Assert.That(GoodsCatalog.Count, Is.EqualTo(1));
                Assert.That(GoodsCatalog.Find("grain").Def.Price, Is.EqualTo(99.0));
                Assert.That(GoodsCatalog.Find("grain").Name, Is.EqualTo("Better Grain"));
            });
        }

        [Test]
        public void AnAffinityForAnUnknownEconomyIsNotedNotFatal()
        {
            TestGoods.WithCatalogue(Economies, new[] { "id: grain\nprice: 20\naffinity: moon 0.5" }, () =>
            {
                Assert.That(GoodsCatalog.Count, Is.EqualTo(1));
                Assert.That(GoodsCatalog.Problems.Count, Is.EqualTo(1));
            });
        }

        [Test]
        public void LoadingNothingUsableThrowsAndKeepsTheCatalogueYouHad()
        {
            int before = GoodsCatalog.Count;
            var none = new KeyValuePair<string, string>[0];
            var bad = new[] { new KeyValuePair<string, string>("bad.txt", "id: a\nprice: nope") };
            Assert.Throws<System.InvalidOperationException>(() => GoodsCatalog.Load(none, bad));
            Assert.That(GoodsCatalog.Count, Is.EqualTo(before));
        }

        [Test]
        public void FindThrowsForAnUnknownGoodButTryFindDoesNot()
        {
            Good g;
            Assert.That(GoodsCatalog.TryFind("unobtainium", out g), Is.False);
            Assert.Throws<KeyNotFoundException>(() => GoodsCatalog.Find("unobtainium"));
            Assert.That(GoodsCatalog.TryFind("FOOD", out g), Is.True);
        }

        // ---- Prices ----

        // Every file of a folder of the base game, so that a new economy or good is never left out here.
        private static string[] BaseGameFiles(string folder)
        {
            return System.IO.Directory.GetFiles(System.IO.Path.Combine(GoodsTestSetup.DataRoot, folder), "*.txt").OrderBy(path => path, System.StringComparer.Ordinal)
                .Select(System.IO.File.ReadAllText).ToArray();
        }

        [Test]
        public void AGoodsPriceDoesNotMoveWhenAnotherGoodIsAdded()
        {
            double before = Market.PriceAt(7, TestGoods.Food, 2.0);
            int stationsEconomy = Market.EconomyOf(7);
            Good foodAfter = default(Good);
            double after = 0.0;
            var extra = "id: zinc\nprice: 33\naffinity: trade 1.0";
            string[] economies = BaseGameFiles("Economies"), goods = BaseGameFiles("Goods").Append(extra).ToArray();

            TestGoods.WithCatalogue(economies, goods, () =>
            {
                foodAfter = GoodsCatalog.Find("food");
                after = Market.PriceAt(7, foodAfter, 2.0);
                Assert.That(Market.EconomyOf(7), Is.EqualTo(stationsEconomy));
            });
            Assert.That(after, Is.EqualTo(before));
        }

        // ---- Which goods a station trades ----

        [Test]
        public void AStationAlwaysTradesTheGoodsNamingItsEconomyAndSometimesOthers()
        {
            TestGoods.WithCatalogue(Economies, new[] { Grain, Milk }, () =>
            {
                int farm = TestGoods.Economy("farm");
                Good grain = GoodsCatalog.Find("grain");
                int farmStations = 0, others = 0, othersTrading = 0;
                for (int s = 3; s < 600; s++)
                {
                    bool trades = Market.Trades(s, grain);
                    if (Market.EconomyOf(s) == farm) { farmStations++; Assert.That(trades, Is.True, "station " + s); }
                    else { others++; if (trades) othersTrading++; }
                }
                Assert.That(farmStations, Is.GreaterThan(50));
                double share = (double)othersTrading / others;
                Assert.That(share, Is.InRange(0.10, 0.40));   // about Market.ExtraGoodChance
            });
        }

        [Test]
        public void AStationAlwaysTradesAtLeastOneGood()
        {
            TestGoods.WithCatalogue(Economies, new[] { Grain }, () =>
            {
                for (int s = 3; s < 300; s++) Assert.That(Market.TradedGoods(s).Length, Is.GreaterThanOrEqualTo(1), "station " + s);
            });
        }

        [Test]
        public void TheSameStationTradesTheSameGoodsEveryTime()
        {
            TestGoods.WithCatalogue(Economies, new[] { Grain, Milk, Ore }, () =>
            {
                for (int s = 3; s < 100; s++)
                    Assert.That(Market.TradedGoods(s), Is.EqualTo(Market.TradedGoods(s)));
            });
        }

        [Test]
        public void APingMarksWhatTheStationDoesNotTrade()
        {
            TestGoods.WithCatalogue(Economies, new[] { Grain, Milk }, () =>
            {
                Good grain = GoodsCatalog.Find("grain");
                int station = -1;
                for (int s = 3; s < 600 && station < 0; s++) if (!Market.Trades(s, grain)) station = s;
                Assert.That(station, Is.GreaterThan(0));
                MarketPing p = Market.PingFor(station, 5);
                Assert.That(p.TradesGood(grain), Is.False);
                Assert.That(p.Price(grain), Is.EqualTo(0.0));
            });
        }

        [Test]
        public void AStationWillNotBuyOrSellWhatItDoesNotTrade()
        {
            TestGoods.WithCatalogue(Economies, new[] { Grain, Milk }, () =>
            {
                Good grain = GoodsCatalog.Find("grain");
                int station = -1;
                for (int s = 3; s < 600 && station < 0; s++) if (!Market.Trades(s, grain)) station = s;
                var inv = new StationInventory();
                Assert.That(inv.MaxBuy(station, grain, 1.0), Is.EqualTo(0));
                Assert.That(inv.MaxSell(station, grain, 1.0), Is.EqualTo(0));
            });
        }

        // ---- Spoilage for any good, and the hold ----

        [Test]
        public void AnyGoodCanSpoilNotJustFood()
        {
            TestGoods.WithCatalogue(Economies, new[] { Grain, Milk }, () =>
            {
                Good milk = GoodsCatalog.Find("milk"), grain = GoodsCatalog.Find("grain");
                var hold = new CargoHold(1000.0, 50);
                string reason;
                hold.TryBuy(milk, 10, 1.0, 0.0, out reason);
                hold.TryBuy(grain, 10, 1.0, 0.0, out reason);
                double tenDays = 10.0 / 365.25;
                Assert.That(hold.Quality(milk, tenDays * 0.5), Is.EqualTo(0.5).Within(1e-9));
                Assert.That(hold.Count(milk, tenDays * 1.01), Is.EqualTo(0));
                Assert.That(hold.Count(grain, tenDays * 1000.0), Is.EqualTo(10));   // grain never spoils
                Assert.That(hold.Quality(grain, tenDays * 1000.0), Is.EqualTo(1.0));
                Assert.That(hold.SpoiledTotal(tenDays * 2.0), Is.EqualTo(10));
                Assert.That(hold.DumpSpoiled(tenDays * 2.0), Is.EqualTo(10));
                Assert.That(hold.Total(grain), Is.EqualTo(10));
                Assert.That(hold.Total(milk), Is.EqualTo(0));
            });
        }

        [Test]
        public void ABetterFridgeLengthensEverySpoilingGood()
        {
            TestGoods.WithCatalogue(Economies, new[] { Milk }, () =>
            {
                Good milk = GoodsCatalog.Find("milk");
                var hold = new CargoHold(100.0, 50) { ShelfLifeMultiplier = 2.0 };
                Assert.That(hold.ShelfLifeDaysOf(milk), Is.EqualTo(20.0));
            });
        }

        [Test]
        public void TheHoldListsOnlyWhatIsInIt()
        {
            TestGoods.WithCatalogue(Economies, new[] { Grain, Milk, Ore }, () =>
            {
                Good milk = GoodsCatalog.Find("milk"), ore = GoodsCatalog.Find("ore");
                var hold = new CargoHold(1000.0, 50);
                string reason;
                Assert.That(hold.HeldGoods(), Is.Empty);
                hold.TryBuy(ore, 3, 1.0, 0.0, out reason);
                hold.TryBuy(milk, 2, 1.0, 0.0, out reason);
                Assert.That(hold.HeldGoods(), Is.EqualTo(new List<Good> { milk, ore }));   // catalogue (id) order
                hold.TrySell(ore, 3, 1.0, 0.0, out reason);
                Assert.That(hold.HeldGoods(), Is.EqualTo(new List<Good> { milk }));
            });
        }

        [Test]
        public void ManyGoodsFitInTheStationLedger()
        {
            // The old ledger key allowed eight goods. There is no limit now.
            var texts = new List<string>();
            for (int i = 0; i < 40; i++) texts.Add("id: good" + i.ToString("D2") + "\nprice: " + (10 + i) + "\naffinity: farm 1.0\naffinity: trade 1.0\naffinity: mining 1.0");
            TestGoods.WithCatalogue(Economies, texts.ToArray(), () =>
            {
                var inv = new StationInventory();
                Good a = GoodsCatalog.Find("good03"), b = GoodsCatalog.Find("good35");
                inv.Record(4, a, 1.0, 100, true);
                Assert.That(inv.Stock(4, a, 1.0), Is.EqualTo(inv.Normal(4, a) - 100.0).Within(1e-9));
                Assert.That(inv.Stock(4, b, 1.0), Is.EqualTo(inv.Normal(4, b)));
            });
        }

        // ---- Parents ----

        [Test]
        public void AnEconomyKeepsWhatItDoesNotChangeFromItsParent()
        {
            string[] economies =
            {
                "id: trade\nname: Trade\nsolid: Cube\nsuffix: Exchange\nsuffix: Waypoint",
                "id: military\nname: Military\nparent: trade",
                "id: research\nname: Research\nparent: trade\nsolid: Octahedron\nsuffix: Lab",
            };
            TestGoods.WithCatalogue(economies, new[] { "id: stuff\nprice: 1" }, () =>
            {
                EconomyDef military = GoodsCatalog.Economies[GoodsCatalog.EconomyIndex("military")];
                Assert.That(military.Name, Is.EqualTo("Military"));
                Assert.That(military.Solid, Is.EqualTo("Cube"));
                Assert.That(military.Suffixes, Is.EqualTo(new[] { "Exchange", "Waypoint" }));
                EconomyDef research = GoodsCatalog.Economies[GoodsCatalog.EconomyIndex("research")];
                Assert.That(research.Solid, Is.EqualTo("Octahedron"));
                Assert.That(research.Suffixes, Is.EqualTo(new[] { "Lab" }));
                Assert.That(GoodsCatalog.Problems, Is.Empty);
            });
        }

        [Test]
        public void AParentCanHaveAParentAndComesFromAnyFile()
        {
            string[] economies =
            {
                "id: spy\nparent: military",
                "id: military\nparent: trade\nsolid: Tetrahedron",
                "id: trade\nsolid: Cube\nsuffix: Exchange",
            };
            TestGoods.WithCatalogue(economies, new[] { Grain }, () =>
            {
                EconomyDef spy = GoodsCatalog.Economies[GoodsCatalog.EconomyIndex("spy")];
                Assert.That(spy.Solid, Is.EqualTo("Tetrahedron"));
                Assert.That(spy.Suffixes, Is.EqualTo(new[] { "Exchange" }));
            });
        }

        [Test]
        public void AGoodKeepsItsParentsPriceAndAffinitiesUnlessItChangesThem()
        {
            const string Fine = "id: fine-grain\nparent: grain\nprice: 60\naffinity: mining 0.9";
            TestGoods.WithCatalogue(Economies, new[] { Grain, Fine }, () =>
            {
                GoodDef fine = GoodsCatalog.Goods[0].Id == "fine-grain" ? GoodsCatalog.Goods[0] : GoodsCatalog.Goods[1];
                GoodDef grain = GoodsCatalog.Goods[0].Id == "grain" ? GoodsCatalog.Goods[0] : GoodsCatalog.Goods[1];
                Assert.That(fine.Price, Is.EqualTo(60.0));
                Assert.That(fine.Legal, Is.EqualTo("legal"));
                Assert.That(fine.Affinity.ContainsKey("farm"), Is.True);
                Assert.That(fine.Affinity["farm"].Sells, Is.EqualTo(grain.Affinity["farm"].Sells));
                Assert.That(fine.Affinity.ContainsKey("mining"), Is.True);
                Assert.That(grain.Affinity.ContainsKey("mining"), Is.False);
                Assert.That(fine.Hash, Is.Not.EqualTo(grain.Hash));
            });
        }

        [Test]
        public void ABadParentIsReportedAndIgnored()
        {
            string[] economies =
            {
                "id: a\nparent: b\nsolid: Cube",
                "id: b\nparent: a\nsolid: Octahedron",
                "id: c\nparent: nothing-here\nsolid: Cube",
            };
            const string Orphan = "id: orphan\nparent: nothing-here\nprice: 5";
            const string NoPrice = "id: noprice\nparent: nothing-here";
            TestGoods.WithCatalogue(economies, new[] { Grain, Orphan, NoPrice }, () =>
            {
                Assert.That(GoodsCatalog.EconomyIndex("a"), Is.GreaterThanOrEqualTo(0));
                Assert.That(GoodsCatalog.EconomyIndex("c"), Is.GreaterThanOrEqualTo(0));
                Good g;
                Assert.That(GoodsCatalog.TryFind("orphan", out g), Is.True);
                Assert.That(GoodsCatalog.TryFind("noprice", out g), Is.True);   // nothing to inherit, so it gets a fitting price
                Assert.That(g.Def.Price, Is.InRange(10.0, 1000.0));
                Assert.That(GoodsCatalog.Problems.Count, Is.GreaterThanOrEqualTo(4));
            });
        }
    }
}
