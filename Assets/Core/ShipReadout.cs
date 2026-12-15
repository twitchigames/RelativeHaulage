using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>The pages of the ship readout at the bottom of the cockpit.</summary>
    public enum ReadoutPage { Ship, Pings, Trade, News }

    /// <summary>
    /// Which page of the ship readout is showing, and how far a list page has been scrolled. Plain state: the game reads the keys and the
    /// mouse wheel and draws the page.
    /// </summary>
    public sealed class ShipReadout
    {
        public const int PageCount = 4;

        public ReadoutPage Page { get; private set; }

        /// <summary>The first row shown on a list page.</summary>
        public int Scroll { get; private set; }

        /// <summary>The next page, wrapping from the last back to the first.</summary>
        public void Next()
        {
            Set((ReadoutPage)(((int)Page + 1) % PageCount));
        }

        public void Set(ReadoutPage page)
        {
            if (page != Page) Scroll = 0;
            Page = page;
        }

        /// <summary>Scroll by a number of rows, never past either end of a list of this many rows with this many showing at once.</summary>
        public void ScrollBy(int rows, int totalRows, int visibleRows)
        {
            Scroll += rows;
            Clamp(totalRows, visibleRows);
        }

        /// <summary>Pull the scroll back in range, such as when the list has got shorter.</summary>
        public void Clamp(int totalRows, int visibleRows)
        {
            int max = Math.Max(0, totalRows - visibleRows);
            Scroll = Math.Max(0, Math.Min(Scroll, max));
        }
    }

    /// <summary>The best known way to make money on one good, from the prices the player has.</summary>
    public struct BestTrade
    {
        public Good Good;
        public int BuyStation;
        public double BuyPrice;
        public int SellStation;
        public double SellPrice;
        public double Margin { get { return SellPrice - BuyPrice; } }
    }

    /// <summary>Works out the best trades from the latest pings the player has, which may be out of date.</summary>
    public static class TradeInsights
    {
        /// <summary>
        /// For each good: buy where a station charges least and sell where one pays most. A good is left out if no pinged station sells it
        /// or none buys it, or if the best place to buy and the best place to sell are the same station. Most profitable first.
        /// Stations and pings are parallel lists.
        /// </summary>
        public static List<BestTrade> Best(IList<Good> goods, IList<int> stations, IList<MarketPing> pings)
        {
            var result = new List<BestTrade>();
            foreach (Good g in goods)
            {
                int buy = -1, sell = -1;
                for (int k = 0; k < stations.Count; k++)
                {
                    MarketPing p = pings[k];
                    if (!p.Exists || !p.TradesGood(g)) continue;
                    if (p.Ask(g) > 0.0 && (buy < 0 || p.Ask(g) < pings[buy].Ask(g))) buy = k;
                    if (p.Bid(g) > 0.0 && (sell < 0 || p.Bid(g) > pings[sell].Bid(g))) sell = k;
                }
                if (buy < 0 || sell < 0 || buy == sell) continue;
                result.Add(new BestTrade
                {
                    Good = g,
                    BuyStation = stations[buy], BuyPrice = pings[buy].Ask(g),
                    SellStation = stations[sell], SellPrice = pings[sell].Bid(g)
                });
            }
            result.Sort((a, b) => b.Margin.CompareTo(a.Margin));
            return result;
        }
    }
}
