using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The player's credits and cargo hold. Food ages on the ship's own clock: each purchase is a batch with the
    /// ship time it was bought. Its quality, and so what it sells for, falls steadily from 100% when bought to nothing
    /// at the shelf life. Spoiled food cannot be sold and still takes up room until it is dumped. Refrigeration, later,
    /// will lengthen the shelf life through ShelfLifeMultiplier.
    /// </summary>
    public sealed class CargoHold
    {
        public const double FoodShelfLifeDays = 600.0;
        public const double FoodShelfLifeYears = FoodShelfLifeDays / 365.25;

        private struct Batch { public int Quantity; public double BoughtShipYears; }

        private readonly List<Batch> _food = new List<Batch>();

        /// <summary>1 normally. A better fridge raises it, and the food keeps its value for longer.</summary>
        public double ShelfLifeMultiplier = 1.0;

        public double Credits { get; private set; }
        public int Capacity { get; private set; }
        private readonly int[] _stock = new int[System.Enum.GetValues(typeof(Good)).Length];   // everything but food, which is in batches

        public int Isotopes { get { return _stock[(int)Good.Isotopes]; } }

        public CargoHold(double credits, int capacity)
        {
            Credits = credits;
            Capacity = capacity;
        }

        public int FoodTotal
        {
            get { int n = 0; foreach (Batch b in _food) n += b.Quantity; return n; }
        }

        public int Used { get { int n = FoodTotal; foreach (Good g in Market.AllGoods) if (g != Good.Food) n += _stock[(int)g]; return n; } }
        public int Free { get { return Capacity - Used; } }

        private double ShelfLife { get { return FoodShelfLifeYears * ShelfLifeMultiplier; } }

        private bool IsFresh(Batch b, double shipYears)
        {
            return shipYears - b.BoughtShipYears < ShelfLife;
        }

        /// <summary>The quality of a batch, from 1 when bought down to 0 at the shelf life.</summary>
        private double QualityOf(Batch b, double shipYears)
        {
            return System.Math.Max(0.0, 1.0 - (shipYears - b.BoughtShipYears) / ShelfLife);
        }

        /// <summary>The average quality of the food that can still be sold, from 0 to 1. Zero when there is none.</summary>
        public double FoodQuality(double shipYears)
        {
            double total = 0.0; int n = 0;
            foreach (Batch b in _food)
            {
                if (!IsFresh(b, shipYears)) continue;
                total += QualityOf(b, shipYears) * b.Quantity;
                n += b.Quantity;
            }
            return n > 0 ? total / n : 0.0;
        }

        public int FoodFresh(double shipYears)
        {
            int n = 0;
            foreach (Batch b in _food) if (IsFresh(b, shipYears)) n += b.Quantity;
            return n;
        }

        public int FoodSpoiled(double shipYears) { return FoodTotal - FoodFresh(shipYears); }

        /// <summary>Ship days until the oldest sellable food is worthless, or a negative number if there is none.</summary>
        public double OldestFreshExpiresInDays(double shipYears)
        {
            double best = -1.0;
            foreach (Batch b in _food)
            {
                if (!IsFresh(b, shipYears)) continue;
                double left = (ShelfLife - (shipYears - b.BoughtShipYears)) * 365.25;
                if (best < 0.0 || left < best) best = left;
            }
            return best;
        }

        public int Count(Good good, double shipYears)
        {
            return good == Good.Food ? FoodFresh(shipYears) : _stock[(int)good];
        }

        public bool TryBuy(Good good, int quantity, double unitPrice, double shipYears, out string reason)
        {
            reason = null;
            if (quantity <= 0) { reason = "Nothing to buy."; return false; }
            if (quantity > Free) { reason = "Not enough room in the hold."; return false; }
            double cost = quantity * unitPrice;
            if (cost > Credits) { reason = "Not enough credits."; return false; }

            Credits -= cost;
            if (good == Good.Food) _food.Add(new Batch { Quantity = quantity, BoughtShipYears = shipYears });
            else _stock[(int)good] += quantity;
            return true;
        }

        public bool TrySell(Good good, int quantity, double unitPrice, double shipYears, out string reason)
        {
            reason = null;
            if (quantity <= 0) { reason = "Nothing to sell."; return false; }
            if (quantity > Count(good, shipYears)) { reason = "You do not have that much to sell."; return false; }

            double proceeds = quantity * unitPrice;
            if (good != Good.Food) _stock[(int)good] -= quantity;
            else
            {
                proceeds = 0.0;
                // Oldest fresh food goes first.
                int left = quantity;
                for (int i = 0; i < _food.Count && left > 0; i++)
                {
                    Batch b = _food[i];
                    if (!IsFresh(b, shipYears)) continue;
                    int take = System.Math.Min(b.Quantity, left);
                    proceeds += take * unitPrice * QualityOf(b, shipYears);
                    b.Quantity -= take;
                    left -= take;
                    _food[i] = b;
                }
                _food.RemoveAll(b => b.Quantity == 0);
            }
            Credits += proceeds;
            return true;
        }

        /// <summary>Throw out the spoiled food to make room. Returns how many units went.</summary>
        public int DumpSpoiled(double shipYears)
        {
            int dumped = FoodSpoiled(shipYears);
            _food.RemoveAll(b => !IsFresh(b, shipYears));
            return dumped;
        }
    }
}
