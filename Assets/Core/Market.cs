using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>One monthly price ping from a station: what it said, and when by its own clock.</summary>
    public struct MarketPing
    {
        public bool Exists;
        /// <summary>Months of the station's own clock since the start. The ping was sent at Month / 12 years.</summary>
        public int Month;
        public double StationYears { get { return Month / 12.0; } }
        /// <summary>Price per unit, indexed by <see cref="Good.Index"/>. Zero for a good the station does not trade.</summary>
        public double[] Prices;
        /// <summary>What the station charges per unit, indexed by <see cref="Good.Index"/>. Zero for a good it does not trade.</summary>
        public double[] Asks;
        /// <summary>What the station pays per unit, indexed by <see cref="Good.Index"/>. Zero for a good it does not trade.</summary>
        public double[] Bids;
        /// <summary>Whether the station trades each good, indexed by <see cref="Good.Index"/>.</summary>
        public bool[] Trades;
        /// <summary>The market price, which is between what the station pays and what it charges.</summary>
        public double Price(Good g) { return Prices[g.Index]; }
        public double Ask(Good g) { return Asks[g.Index]; }
        public double Bid(Good g) { return Bids[g.Index]; }
        public bool TradesGood(Good g) { return Trades[g.Index]; }
    }

    /// <summary>
    /// Station prices. A price is a pure function of the station, the good and the station's own clock, so nothing is
    /// stepped or stored: the price at any past or future time can be asked for, and a ping carries exactly what
    /// the station would have charged when it sent it. Prices wander round a base level (mean reverting by
    /// construction) in a slow swing over the years and a faster one over the months.
    /// The goods and economies come from <see cref="GoodsCatalog"/>, which must be loaded first.
    /// </summary>
    public static class Market
    {
        /// <summary>Every good in the game, in catalogue order.</summary>
        public static Good[] AllGoods { get { return GoodsCatalog.AllGoods; } }

        public const double PingsPerYear = 12.0;
        public const double SlowKnotYears = 1.5;
        public const double FastKnotYears = 1.0 / 12.0;
        /// <summary>
        /// The usual gap between what a station pays and what it charges, as a fraction of the mid price. It is what a good
        /// gets from an economy that names no buys or sells factor.
        /// </summary>
        public const double Spread = 0.06;

        /// <summary>
        /// A station never pays more than this fraction of what it charges, however its factors are written, so there is no loop
        /// of buying and selling at one station for free money. It is the usual gap.
        /// </summary>
        public const double MinBidOverAsk = (1.0 - 0.5 * Spread) / (1.0 + 0.5 * Spread);

        public const double SlowSwing = 0.30;   // log-price swing from the slow wander
        public const double FastSwing = 0.12;   // and from the fast one

        /// <summary>
        /// The chance that a station also trades a good its economy has no affinity for. It is rolled once per station and
        /// good from the world seed, so a station always trades the same goods.
        /// </summary>
        public static double ExtraGoodChance = 0.25;

        // A fast integer hash, for the same answer every time from the same station index.
        public static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352dU;
            x ^= x >> 15; x *= 0x846ca68bU;
            x ^= x >> 16;
            return x;
        }

        private static int _worldSeed;
        private static uint _seedMix;

        /// <summary>
        /// The seed of the whole universe: which stations exist, what they are, and how their markets wander.
        /// Zero is the original world. It is set once, before the stations are made.
        /// </summary>
        public static int WorldSeed
        {
            get { return _worldSeed; }
            set { _worldSeed = value; _seedMix = value == 0 ? 0u : Hash((uint)value ^ 0xA511E9B3u); _tradedCache.Clear(); }
        }

        /// <summary>A repeatable number from 0 up to (not including) 1 for a station and a purpose.</summary>
        public static double Unit(int stationIndex, int salt)
        {
            return Hash((uint)(stationIndex * 2654435761u) ^ Hash((uint)salt + 0x9E3779B9u) ^ _seedMix) / 4294967296.0;
        }

        private static void RequireCatalogue()
        {
            if (!GoodsCatalog.IsLoaded) throw new InvalidOperationException("The goods catalogue is not loaded. Call GoodsCatalog.LoadFolder first.");
        }

        /// <summary>The chance that a generated station is a shipyard. The station catalogue sets it when it makes the stations.</summary>
        public static double ShipyardChance = 0.01;

        /// <summary>
        /// Whether a station is a shipyard. The Jovian Shipyard (2) always is, Earth Station and the Proxima outpost (0 and 1)
        /// never are, and the rest are by chance, from the seed.
        /// </summary>
        public static bool IsShipyard(int stationIndex)
        {
            if (stationIndex < 2) return false;
            if (stationIndex == 2) return true;
            return Unit(stationIndex, 7) < ShipyardChance;
        }

        /// <summary>
        /// What kind of economy a station has, as a place in <see cref="GoodsCatalog.Economies"/>. Earth Station (0) is industrial,
        /// the Proxima outpost (1) a frontier trade post, and a shipyard has the shipyard economy, when those economies exist.
        /// Without a shipyard economy the Jovian Shipyard (2) is mining. The rest are picked from the seed, never as the shipyard
        /// economy, so adding an economy to the files changes which stations get which.
        /// </summary>
        public static int EconomyOf(int stationIndex)
        {
            RequireCatalogue();
            int shipyard = GoodsCatalog.EconomyIndex("shipyard");
            int fixedIndex = -1;
            if (stationIndex == 0) fixedIndex = GoodsCatalog.EconomyIndex("industrial");
            else if (stationIndex == 1) fixedIndex = GoodsCatalog.EconomyIndex("trade");
            else if (shipyard >= 0 && IsShipyard(stationIndex)) fixedIndex = shipyard;
            else if (stationIndex == 2) fixedIndex = GoodsCatalog.EconomyIndex("mining");   // isotopes from the gas giant
            if (fixedIndex >= 0) return fixedIndex;

            int count = GoodsCatalog.Economies.Count;
            if (shipyard < 0 || count < 2) return Math.Min(count - 1, (int)(Unit(stationIndex, 1) * count));
            int pick = Math.Min(count - 2, (int)(Unit(stationIndex, 1) * (count - 1)));   // among the others
            return pick >= shipyard ? pick + 1 : pick;
        }

        public static EconomyDef EconomyDefOf(int stationIndex) { return GoodsCatalog.Economies[EconomyOf(stationIndex)]; }

        /// <summary>The factor on the market price when the player buys from this economy: low where the good is made, high where it is scarce.</summary>
        public static double AskFactor(int economy, Good good)
        {
            return good.Def.SellsFactor(GoodsCatalog.Economies[economy].Id);
        }

        /// <summary>
        /// The factor on the market price when the player sells to this economy: high where the good is wanted. It is held
        /// below the ask by the usual gap, so a station never pays more than it charges.
        /// </summary>
        public static double BidFactor(int economy, Good good)
        {
            double ask = AskFactor(economy, good);
            double buys = good.Def.BuysFactor(GoodsCatalog.Economies[economy].Id);
            if (ask <= 0.0) return buys;   // it never sells, so there is nothing to buy and sell back for a profit
            return Math.Min(buys, ask * MinBidOverAsk);
        }

        /// <summary>Whether the station sells this good to the player at all. A sells factor of zero means it never does.</summary>
        public static bool Sells(int stationIndex, Good good)
        {
            return Trades(stationIndex, good) && AskFactor(EconomyOf(stationIndex), good) > 0.0;
        }

        /// <summary>Whether the station takes this good from the player at all. A buys factor of zero means it never does.</summary>
        public static bool Buys(int stationIndex, Good good)
        {
            return Trades(stationIndex, good) && BidFactor(EconomyOf(stationIndex), good) > 0.0;
        }

        /// <summary>What the station charges the player per unit, from the market price at the time.</summary>
        public static double AskPrice(int stationIndex, Good good, double mid) { return mid * AskFactor(EconomyOf(stationIndex), good); }

        /// <summary>What the station pays the player per unit, from the market price at the time.</summary>
        public static double BidPrice(int stationIndex, Good good, double mid) { return mid * BidFactor(EconomyOf(stationIndex), good); }

        // ---- Which goods a station trades ----

        private static readonly Dictionary<int, Good[]> _tradedCache = new Dictionary<int, Good[]>();
        private static int _tradedCacheVersion = -1;

        /// <summary>
        /// The goods a station trades: every good that names its economy in its file, plus a seeded chance of each other
        /// one. A station always trades at least one good.
        /// </summary>
        public static Good[] TradedGoods(int stationIndex)
        {
            RequireCatalogue();
            if (_tradedCacheVersion != GoodsCatalog.Version) { _tradedCache.Clear(); _tradedCacheVersion = GoodsCatalog.Version; }

            Good[] cached;
            if (_tradedCache.TryGetValue(stationIndex, out cached)) return cached;

            Good[] all = GoodsCatalog.AllGoods;
            string economyId = EconomyDefOf(stationIndex).Id;
            var list = new List<Good>();
            int lowest = 0;
            double lowestRoll = 2.0;
            for (int i = 0; i < all.Length; i++)
            {
                double roll = Unit(stationIndex, all[i].Salt(30));
                if (roll < lowestRoll) { lowestRoll = roll; lowest = i; }
                if (all[i].Def.Affinity.ContainsKey(economyId) || roll < ExtraGoodChance) list.Add(all[i]);
            }
            if (list.Count == 0) list.Add(all[lowest]);

            Good[] result = list.ToArray();
            _tradedCache[stationIndex] = result;
            return result;
        }

        public static bool Trades(int stationIndex, Good good)
        {
            Good[] traded = TradedGoods(stationIndex);
            for (int i = 0; i < traded.Length; i++) if (traded[i] == good) return true;
            return false;
        }

        // ---- Prices ----

        /// <summary>
        /// The market price level in credits per unit: the good's recommended price with some character of its own at each
        /// station. What the station charges and pays are this times the economy's ask and bid factors.
        /// </summary>
        public static double BasePrice(int stationIndex, Good good)
        {
            double jitter = Math.Exp((Unit(stationIndex, good.Salt(10)) - 0.5) * 0.4);   // about plus or minus 20 percent
            return good.Def.Price * jitter;
        }

        /// <summary>The price in credits per unit at a time on the station's own clock, in years.</summary>
        public static double PriceAt(int stationIndex, Good good, double stationYears)
        {
            int seed = unchecked(stationIndex * 7919 + good.Salt(1) + 17 + (int)_seedMix);
            double n = SlowSwing * Wander(seed, stationYears / SlowKnotYears)
                     + FastSwing * Wander(seed + 1, stationYears / FastKnotYears);
            return BasePrice(stationIndex, good) * Math.Exp(n);
        }

        /// <summary>The price including the effect of the stock, if an inventory is given.</summary>
        public static double PriceAt(int stationIndex, Good good, double stationYears, StationInventory inventory)
        {
            double price = PriceAt(stationIndex, good, stationYears);
            return inventory != null ? price * inventory.Pressure(stationIndex, good, stationYears) : price;
        }

        /// <summary>The ping a station sends for a given month of its clock.</summary>
        public static MarketPing PingFor(int stationIndex, int month, StationInventory inventory = null)
        {
            double t = month / PingsPerYear;
            Good[] all = GoodsCatalog.AllGoods;
            var prices = new double[all.Length];
            var asks = new double[all.Length];
            var bids = new double[all.Length];
            var trades = new bool[all.Length];
            foreach (Good g in TradedGoods(stationIndex))
            {
                trades[g.Index] = true;
                double mid = PriceAt(stationIndex, g, t, inventory);
                prices[g.Index] = mid;
                asks[g.Index] = AskPrice(stationIndex, g, mid);
                bids[g.Index] = BidPrice(stationIndex, g, mid);
            }
            return new MarketPing { Exists = month >= 0, Month = month, Prices = prices, Asks = asks, Bids = bids, Trades = trades };
        }

        /// <summary>
        /// The newest ping that has reached the ship, given the station's clock as the ship receives it
        /// (see StarClock.Observed). Before the first ping has arrived, Exists is false.
        /// </summary>
        public static MarketPing LatestPing(int stationIndex, double observedStationYears, StationInventory inventory = null)
        {
            int month = (int)Math.Floor(observedStationYears * PingsPerYear + 1e-9);
            if (month < 0)
            {
                int n = GoodsCatalog.Count;
                return new MarketPing { Exists = false, Month = -1, Prices = new double[n], Asks = new double[n], Bids = new double[n], Trades = new bool[n] };
            }
            return PingFor(stationIndex, month, inventory);
        }

        // Smooth noise between -1 and 1: random values at whole-number knots, joined with a cosine ease.
        private static double Wander(int seed, double x)
        {
            double f = Math.Floor(x);
            int k = (int)f;
            double u = x - f;
            double s = 0.5 - 0.5 * Math.Cos(Math.PI * u);
            return Knot(seed, k) * (1.0 - s) + Knot(seed, k + 1) * s;
        }

        private static double Knot(int seed, int k)
        {
            uint h = (uint)seed * 0x9E3779B1u ^ (uint)k * 0x85EBCA6Bu;
            h ^= h >> 15; h *= 0x2C1B3C6Du;
            h ^= h >> 12; h *= 0x297A2D39u;
            h ^= h >> 15;
            return (h / (double)uint.MaxValue) * 2.0 - 1.0;
        }
    }
}
