using System;

namespace RelativisticTrader.Core
{
    public enum Good { Food, Isotopes, Machinery, Electronics }

    /// <summary>One monthly price ping from a station: what it said, and when by its own clock.</summary>
    public struct MarketPing
    {
        public bool Exists;
        /// <summary>Months of the station's own clock since the start. The ping was sent at Month / 12 years.</summary>
        public int Month;
        public double StationYears { get { return Month / 12.0; } }
        public double[] Prices;
        public double Food { get { return Prices[(int)Good.Food]; } }
        public double Isotopes { get { return Prices[(int)Good.Isotopes]; } }
        public double Price(Good g) { return Prices[(int)g]; }
    }

    /// <summary>
    /// Station prices. A price is a pure function of the station, the good and the station's own clock, so nothing is
    /// stepped or stored: the price at any past or future time can be asked for, and a ping carries exactly what
    /// the station would have charged when it sent it. Prices wander round a base level (mean reverting by
    /// construction) in a slow swing over the years and a faster one over the months.
    /// </summary>
    public static class Market
    {
        public static readonly Good[] AllGoods = { Good.Food, Good.Isotopes, Good.Machinery, Good.Electronics };

        public const double PingsPerYear = 12.0;
        public const double SlowKnotYears = 1.5;
        public const double FastKnotYears = 1.0 / 12.0;
        /// <summary>The gap between what a station pays and what it charges, as a fraction of the mid price.</summary>
        public const double Spread = 0.06;

        public static double AskPrice(double mid) { return mid * (1.0 + 0.5 * Spread); }   // the player buys at this
        public static double BidPrice(double mid) { return mid * (1.0 - 0.5 * Spread); }   // the player sells at this

        public const double SlowSwing = 0.30;   // log-price swing from the slow wander
        public const double FastSwing = 0.12;   // and from the fast one

        /// <summary>What a station is for. It decides which goods are cheap there and which are dear.</summary>
        public enum Economy { Trade, Farm, Mining, Industrial }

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
            set { _worldSeed = value; _seedMix = value == 0 ? 0u : Hash((uint)value ^ 0xA511E9B3u); }
        }

        /// <summary>A repeatable number from 0 up to (not including) 1 for a station and a purpose.</summary>
        public static double Unit(int stationIndex, int salt)
        {
            return Hash((uint)(stationIndex * 2654435761u) ^ Hash((uint)salt + 0x9E3779B9u) ^ _seedMix) / 4294967296.0;
        }

        /// <summary>What kind of economy a station has. Earth Station (0) is industrial, the Proxima outpost (1) a frontier trade post.</summary>
        public static Economy EconomyOf(int stationIndex)
        {
            if (stationIndex == 0) return Economy.Industrial;
            if (stationIndex == 1) return Economy.Trade;
            if (stationIndex == 2) return Economy.Mining;   // the Jovian Shipyard: isotopes from the gas giant
            return (Economy)(int)(Unit(stationIndex, 1) * 4.0);
        }

        // How an economy scales a good's price: cheap where it is made, dear where it is needed.
        private static readonly double[,] Factors =
        {
            //          food  isotopes machinery electronics
            /* Trade      */ { 1.0, 1.0, 1.0, 1.0 },
            /* Farm       */ { 0.4, 1.3, 1.3, 1.2 },
            /* Mining     */ { 1.6, 0.4, 1.4, 1.3 },
            /* Industrial */ { 1.4, 1.3, 0.5, 0.5 },
        };

        public static double EconomyFactor(Economy economy, Good good) { return Factors[(int)economy, (int)good]; }

        /// <summary>Base price in credits per unit. The first two stations are set by hand. The rest follow their economy.</summary>
        public static double BasePrice(int stationIndex, Good good)
        {
            if (stationIndex <= 1)
            {
                bool earth = stationIndex == 0;
                switch (good)
                {
                    case Good.Food: return earth ? 10.0 : 40.0;
                    case Good.Isotopes: return earth ? 60.0 : 20.0;
                    case Good.Machinery: return earth ? 50.0 : 110.0;      // made at Earth, wanted at the outpost; does not spoil
                    default: return earth ? 500.0 : 1100.0;                 // electronics: ten times the price, does not spoil
                }
            }

            // Typical prices, scaled by what the station makes (cheap) or needs (dear), with some character of its own.
            double[] typical = { 25.0, 40.0, 80.0, 800.0 };

            int e = (int)EconomyOf(stationIndex), g = (int)good;
            double jitter = Math.Exp((Unit(stationIndex, 10 + g) - 0.5) * 0.4);   // about plus or minus 20 percent
            return typical[g] * Factors[e, g] * jitter;
        }

        /// <summary>The price in credits per unit at a time on the station's own clock, in years.</summary>
        public static double PriceAt(int stationIndex, Good good, double stationYears)
        {
            int seed = stationIndex * 7919 + (int)good * 104729 + 17 + unchecked((int)_seedMix);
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
            var prices = new double[AllGoods.Length];
            foreach (Good g in AllGoods) prices[(int)g] = PriceAt(stationIndex, g, t, inventory);
            return new MarketPing { Exists = month >= 0, Month = month, Prices = prices };
        }

        /// <summary>
        /// The newest ping that has reached the ship, given the station's clock as the ship receives it
        /// (see StarClock.Observed). Before the first ping has arrived, Exists is false.
        /// </summary>
        public static MarketPing LatestPing(int stationIndex, double observedStationYears, StationInventory inventory = null)
        {
            int month = (int)Math.Floor(observedStationYears * PingsPerYear + 1e-9);
            if (month < 0) return new MarketPing { Exists = false, Month = -1, Prices = new double[AllGoods.Length] };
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
