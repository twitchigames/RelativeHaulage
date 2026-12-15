using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// What each station has in store, kept lazily. A station's stock is its normal level for a good plus the lingering
    /// effect of what the player has bought from it or sold to it. Each trade is one entry in a small ledger, and its
    /// effect fades by half every <see cref="HalfLifeYears"/> of the station's own clock. Nothing is stepped: the stock at
    /// any time is worked out from the ledger when it is asked for, so a long trip lets the market refill by itself.
    /// A low stock makes the price dearer and a glut makes it cheaper. A station will not sell what it does not have,
    /// and will not buy once its stores are full. A station does not deal in a good it does not trade at all.
    /// </summary>
    public sealed class StationInventory
    {
        /// <summary>How long it takes half of a trade's effect to fade, in years of the station's clock.</summary>
        public double HalfLifeYears = 5.0;

        /// <summary>A station's normal stock of a good is about this many times the player's hold.</summary>
        public double StockPerHold = 10.0;

        /// <summary>The player's hold size, which the normal stock is measured against.</summary>
        public int HoldCapacity = 100;

        /// <summary>The stores are full at this many times the normal stock.</summary>
        public double CapacityFactor = 2.0;

        /// <summary>How hard the price reacts to stock. Price is multiplied by (stock / normal) to the power minus this.</summary>
        public double PriceImpact = 0.5;

        public const double MinPressure = 0.5;
        public const double MaxPressure = 2.5;

        private struct Entry { public double Time; public double Units; }

        private readonly Dictionary<long, List<Entry>> _ledger = new Dictionary<long, List<Entry>>();

        private static long Key(int station, Good good) { return (long)station * 65536L + good.Index; }

        public StationInventory() { }

        public StationInventory(int holdCapacity, double stockPerHold, double halfLifeYears, double priceImpact)
        {
            HoldCapacity = holdCapacity;
            StockPerHold = stockPerHold;
            HalfLifeYears = halfLifeYears;
            PriceImpact = priceImpact;
        }

        /// <summary>The stock the station settles at for a good: large where it is made, small where it is wanted.</summary>
        public double Normal(int station, Good good)
        {
            double factor = Math.Min(2.5, Math.Max(0.5, 1.0 / Market.AskFactor(Market.EconomyOf(station), good)));
            double jitter = 0.7 + 0.7 * Market.Unit(station, good.Salt(20));
            return StockPerHold * HoldCapacity * factor * jitter;
        }

        /// <summary>The most the stores will hold of a good.</summary>
        public double Capacity(int station, Good good) { return Normal(station, good) * CapacityFactor; }

        /// <summary>Units in store at a time on the station's own clock, in years.</summary>
        public double Stock(int station, Good good, double stationYears)
        {
            double stock = Normal(station, good);
            List<Entry> list;
            if (!_ledger.TryGetValue(Key(station, good), out list)) return stock;
            for (int i = 0; i < list.Count; i++)
            {
                Entry e = list[i];
                if (e.Time > stationYears) continue;   // a later trade cannot have changed the past
                stock += e.Units * Math.Pow(0.5, (stationYears - e.Time) / HalfLifeYears);
            }
            return stock;
        }

        /// <summary>The factor the price is multiplied by, because of the stock at that time.</summary>
        public double Pressure(int station, Good good, double stationYears)
        {
            return PressureFor(station, good, Stock(station, good, stationYears));
        }

        private double PressureFor(int station, Good good, double stock)
        {
            double normal = Normal(station, good);
            double ratio = Math.Max(stock, 0.01 * normal) / normal;
            double p = Math.Pow(ratio, -PriceImpact);
            return Math.Min(MaxPressure, Math.Max(MinPressure, p));
        }

        /// <summary>The most units the station can sell the player now.</summary>
        public int MaxBuy(int station, Good good, double stationYears)
        {
            if (!Market.Sells(station, good)) return 0;   // a station that does not trade it, or never sells it
            return (int)Math.Max(0.0, Math.Floor(Stock(station, good, stationYears)));
        }

        /// <summary>The most units the station can take from the player now before its stores are full.</summary>
        public int MaxSell(int station, Good good, double stationYears)
        {
            if (!Market.Buys(station, good)) return 0;   // a station that does not trade it, or never takes it back
            return (int)Math.Max(0.0, Math.Floor(Capacity(station, good) - Stock(station, good, stationYears)));
        }

        /// <summary>
        /// The price per unit for a whole trade of a given size: the mid price at the stock half way through the trade,
        /// with the station's spread on top for buying or taken off for selling.
        /// </summary>
        public double UnitPrice(int station, Good good, double stationYears, int quantity, bool playerBuys)
        {
            double stock = Stock(station, good, stationYears);
            double halfway = playerBuys ? stock - 0.5 * quantity : stock + 0.5 * quantity;
            double mid = Market.PriceAt(station, good, stationYears) * PressureFor(station, good, halfway);
            return playerBuys ? Market.AskPrice(station, good, mid) : Market.BidPrice(station, good, mid);
        }

        /// <summary>Records a trade that went through. The station's stock falls when the player buys and rises when the player sells.</summary>
        public void Record(int station, Good good, double stationYears, int quantity, bool playerBuys)
        {
            long key = Key(station, good);
            List<Entry> list;
            if (!_ledger.TryGetValue(key, out list)) { list = new List<Entry>(); _ledger.Add(key, list); }
            list.Add(new Entry { Time = stationYears, Units = playerBuys ? -quantity : quantity });

            // An effect older than six half-lives is under 2% of what it was, so forget it.
            double cutoff = stationYears - 6.0 * HalfLifeYears;
            list.RemoveAll(e => e.Time < cutoff);
        }

        /// <summary>Forgets every trade, as at the start of a game.</summary>
        public void Clear() { _ledger.Clear(); }
    }
}
