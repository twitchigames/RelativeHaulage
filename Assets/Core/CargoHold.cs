using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The player's credits and cargo hold. Any good whose file gives it a shelf life ages on the ship's own clock: each
    /// purchase is a batch with the ship time it was bought. Its quality, and so what it sells for, falls steadily from 100%
    /// when bought to nothing at the shelf life. A spoiled unit cannot be sold and still takes up room until it is dumped.
    /// A good with no shelf life never ages. Refrigeration, later, will lengthen shelf lives through ShelfLifeMultiplier.
    /// </summary>
    public sealed class CargoHold
    {
        private const double DaysPerYear = 365.25;

        private struct Batch { public int Quantity; public double BoughtShipYears; }

        // Goods are kept by id, so the hold does not care if the catalogue changes order underneath it.
        private readonly Dictionary<string, List<Batch>> _batches = new Dictionary<string, List<Batch>>();

        /// <summary>1 normally. A better fridge raises it, and spoiling goods keep their value for longer.</summary>
        public double ShelfLifeMultiplier = 1.0;

        // Units set aside for a sale that is waiting on a reply. They stay in the hold, ageing as usual, but cannot be sold twice.
        private readonly Dictionary<string, int> _reserved = new Dictionary<string, int>();

        public double Credits { get; private set; }
        public int Capacity { get; private set; }

        public CargoHold(double credits, int capacity)
        {
            Credits = credits;
            Capacity = capacity;
        }

        private List<Batch> BatchesOf(Good good)
        {
            List<Batch> list;
            if (!_batches.TryGetValue(good.Id, out list)) { list = new List<Batch>(); _batches.Add(good.Id, list); }
            return list;
        }

        /// <summary>Everything in the hold of a good, fresh or spoiled.</summary>
        public int Total(Good good)
        {
            List<Batch> list;
            if (!_batches.TryGetValue(good.Id, out list)) return 0;
            int n = 0;
            foreach (Batch b in list) n += b.Quantity;
            return n;
        }

        public int Used
        {
            get
            {
                int n = 0;
                foreach (List<Batch> list in _batches.Values) foreach (Batch b in list) n += b.Quantity;
                return n;
            }
        }

        public int Free { get { return Capacity - Used; } }

        /// <summary>The goods in the hold, in catalogue order, including any that have spoiled (they still take room).</summary>
        public List<Good> HeldGoods()
        {
            var held = new List<Good>();
            foreach (Good g in GoodsCatalog.AllGoods) if (Total(g) > 0) held.Add(g);
            return held;
        }

        /// <summary>The shelf life of a good in ship days with the fridge counted, or zero if it never spoils.</summary>
        public double ShelfLifeDaysOf(Good good)
        {
            return good.Def.Spoils ? good.Def.ShelfLifeDays * ShelfLifeMultiplier : 0.0;
        }

        private double ShelfLifeYears(Good good) { return ShelfLifeDaysOf(good) / DaysPerYear; }

        private bool IsFresh(Good good, Batch b, double shipYears)
        {
            if (!good.Def.Spoils) return true;
            return shipYears - b.BoughtShipYears < ShelfLifeYears(good);
        }

        /// <summary>The quality of a batch, from 1 when bought down to 0 at the shelf life. Always 1 for a good that never spoils.</summary>
        private double QualityOf(Good good, Batch b, double shipYears)
        {
            if (!good.Def.Spoils) return 1.0;
            return System.Math.Max(0.0, 1.0 - (shipYears - b.BoughtShipYears) / ShelfLifeYears(good));
        }

        /// <summary>
        /// The average quality of the units that can still be sold, from 0 to 1. A good that never spoils is always 1.
        /// A spoiling good with nothing sellable is 0.
        /// </summary>
        public double Quality(Good good, double shipYears)
        {
            if (!good.Def.Spoils) return 1.0;
            List<Batch> list;
            if (!_batches.TryGetValue(good.Id, out list)) return 0.0;
            double total = 0.0; int n = 0;
            foreach (Batch b in list)
            {
                if (!IsFresh(good, b, shipYears)) continue;
                total += QualityOf(good, b, shipYears) * b.Quantity;
                n += b.Quantity;
            }
            return n > 0 ? total / n : 0.0;
        }

        /// <summary>How many units can be sold: everything that has not spoiled.</summary>
        public int Count(Good good, double shipYears)
        {
            List<Batch> list;
            if (!_batches.TryGetValue(good.Id, out list)) return 0;
            int n = 0;
            foreach (Batch b in list) if (IsFresh(good, b, shipYears)) n += b.Quantity;
            return n;
        }

        public int Spoiled(Good good, double shipYears) { return Total(good) - Count(good, shipYears); }

        /// <summary>Spoiled units of every good together.</summary>
        public int SpoiledTotal(double shipYears)
        {
            int n = 0;
            foreach (Good g in GoodsCatalog.AllGoods) n += Spoiled(g, shipYears);
            return n;
        }

        /// <summary>Ship days until the oldest sellable unit is worthless, or a negative number if there is none or the good never spoils.</summary>
        public double OldestFreshExpiresInDays(Good good, double shipYears)
        {
            if (!good.Def.Spoils) return -1.0;
            List<Batch> list;
            if (!_batches.TryGetValue(good.Id, out list)) return -1.0;
            double best = -1.0;
            foreach (Batch b in list)
            {
                if (!IsFresh(good, b, shipYears)) continue;
                double left = (ShelfLifeYears(good) - (shipYears - b.BoughtShipYears)) * DaysPerYear;
                if (best < 0.0 || left < best) best = left;
            }
            return best;
        }

        public bool TryBuy(Good good, int quantity, double unitPrice, double shipYears, out string reason)
        {
            reason = null;
            if (quantity <= 0) { reason = "Nothing to buy."; return false; }
            if (quantity > Free) { reason = "Not enough room in the hold."; return false; }
            double cost = quantity * unitPrice;
            if (cost > Credits) { reason = "Not enough credits."; return false; }

            Credits -= cost;
            List<Batch> list = BatchesOf(good);
            if (good.Def.Spoils) list.Add(new Batch { Quantity = quantity, BoughtShipYears = shipYears });
            else if (list.Count == 0) list.Add(new Batch { Quantity = quantity, BoughtShipYears = shipYears });
            else { Batch b = list[0]; b.Quantity += quantity; list[0] = b; }   // a good that never ages needs only one batch
            return true;
        }

        public bool TrySell(Good good, int quantity, double unitPrice, double shipYears, out string reason)
        {
            reason = null;
            if (quantity <= 0) { reason = "Nothing to sell."; return false; }
            if (quantity > Count(good, shipYears) - Reserved(good)) { reason = "You do not have that much to sell."; return false; }

            double proceeds = 0.0;
            List<Batch> list = BatchesOf(good);
            // The oldest fresh units go first, and each is paid for by its own quality.
            int left = quantity;
            for (int i = 0; i < list.Count && left > 0; i++)
            {
                Batch b = list[i];
                if (!IsFresh(good, b, shipYears)) continue;
                int take = System.Math.Min(b.Quantity, left);
                proceeds += take * unitPrice * QualityOf(good, b, shipYears);
                b.Quantity -= take;
                left -= take;
                list[i] = b;
            }
            list.RemoveAll(b => b.Quantity == 0);
            Credits += proceeds;
            return true;
        }

        /// <summary>Units of a good set aside for a sale that is waiting on a reply.</summary>
        public int Reserved(Good good)
        {
            int n;
            return _reserved.TryGetValue(good.Id, out n) ? n : 0;
        }

        /// <summary>Set units aside for a sale. Refused, with nothing set aside, if there are not that many sellable units free.</summary>
        public bool TryReserve(Good good, int quantity, double shipYears, out string reason)
        {
            reason = null;
            if (quantity <= 0) { reason = "Nothing to sell."; return false; }
            if (quantity > Count(good, shipYears) - Reserved(good)) { reason = "You do not have that much to sell."; return false; }
            _reserved[good.Id] = Reserved(good) + quantity;
            return true;
        }

        /// <summary>Let units go from the set-aside, whether the sale went through or not.</summary>
        public void Release(Good good, int quantity)
        {
            _reserved[good.Id] = System.Math.Max(0, Reserved(good) - quantity);
        }

        /// <summary>Give back credits that were held for an order.</summary>
        public void Refund(double credits)
        {
            if (credits > 0.0) Credits += credits;
        }

        /// <summary>Pay a charge, such as a service fee. Refused, with nothing taken, if there are not enough credits.</summary>
        public bool TryCharge(double credits, out string reason)
        {
            reason = null;
            if (credits < 0.0) { reason = "A charge cannot be negative."; return false; }
            if (credits > Credits) { reason = "Not enough credits."; return false; }
            Credits -= credits;
            return true;
        }

        /// <summary>Throw out every spoiled unit to make room. Returns how many units went.</summary>
        public int DumpSpoiled(double shipYears)
        {
            int dumped = 0;
            foreach (Good g in GoodsCatalog.AllGoods)
            {
                List<Batch> list;
                if (!_batches.TryGetValue(g.Id, out list)) continue;
                Good good = g;
                dumped += Spoiled(good, shipYears);
                list.RemoveAll(b => !IsFresh(good, b, shipYears));
            }
            return dumped;
        }
    }
}
