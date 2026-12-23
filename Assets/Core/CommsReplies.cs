using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>One good a station deals in, as the station stood when it heard a prices request.</summary>
    public struct PriceLine
    {
        public Good Good;
        /// <summary>What the station charges per unit. Zero if it never sells the good.</summary>
        public double Ask;
        /// <summary>What the station pays per unit for a fresh unit. Zero if it never buys the good.</summary>
        public double Bid;
        public double Stock;
        public double Capacity;
    }

    /// <summary>
    /// A station's answer to a request. Everything in it is as the station stood at the moment it heard the request, which is
    /// the request's ReceivedAt, not the moment the reply arrives. Only the fields for its Kind are filled.
    /// </summary>
    public sealed class CommsReply
    {
        public CommsKind Kind;
        public int Station;

        /// <summary>The station's own clock, in years, when it heard the request.</summary>
        public double StationYears;

        // StationInfo
        public string StationName;
        public string HostName;
        public int Economy;
        public bool Shipyard;
        /// <summary>The faction that owned the station then, or -1 for none.</summary>
        public int Owner;

        // Prices
        public List<PriceLine> Prices;

        // Trade
        public bool Success;
        /// <summary>Why the order failed. Empty when it went through.</summary>
        public string Reason;
        public Good TradedGood;
        public int Quantity;
        public bool Bought;
        /// <summary>What was paid or received per unit, before the quality of a sale.</summary>
        public double UnitPrice;

        // DockingPermission and Designer
        public bool Granted;
        public string Note;
    }

    /// <summary>
    /// Works out a station's replies. Each reply is a pure function of the station, the time it heard the request and what the
    /// player has traded with it before that, so asking the same question at the same moment gives the same answer.
    /// </summary>
    public static class CommsReplies
    {
        /// <summary>The station's clock at the moment it heard a request.</summary>
        public static double StationYearsAt(CommsRequest request, Star stationBody)
        {
            return StarClock.Reading(stationBody, request.ReceivedAt, request.ReplyOrigin);
        }

        public static CommsReply StationInfo(CommsRequest request, double stationYears, string stationName, string hostName,
                                             bool shipyard, int owner)
        {
            return new CommsReply
            {
                Kind = CommsKind.StationInfo, Station = request.Station, StationYears = stationYears,
                StationName = stationName, HostName = hostName,
                Economy = Market.EconomyOf(request.Station), Shipyard = shipyard, Owner = owner
            };
        }

        /// <summary>
        /// The station's prices for every good it deals in. The two factors are the player's standing with the owner, applied to
        /// what the station charges and pays.
        /// </summary>
        public static CommsReply Prices(CommsRequest request, double stationYears, StationInventory inventory,
                                        double buyFactor = 1.0, double sellFactor = 1.0)
        {
            var lines = new List<PriceLine>();
            foreach (Good g in Market.TradedGoods(request.Station))
            {
                double mid = Market.PriceAt(request.Station, g, stationYears, inventory);
                lines.Add(new PriceLine
                {
                    Good = g,
                    Ask = Market.Sells(request.Station, g) ? Market.AskPrice(request.Station, g, mid) * buyFactor : 0.0,
                    Bid = Market.Buys(request.Station, g) ? Market.BidPrice(request.Station, g, mid) * sellFactor : 0.0,
                    Stock = inventory != null ? inventory.Stock(request.Station, g, stationYears) : 0.0,
                    Capacity = inventory != null ? inventory.Capacity(request.Station, g) : 0.0
                });
            }
            return new CommsReply { Kind = CommsKind.Prices, Station = request.Station, StationYears = stationYears, Prices = lines };
        }

        /// <summary>
        /// The station's answer to a trade order, settled when the reply reaches the ship. Everything is as it stood at the moment the
        /// station heard the order: its clock (stationYears), its price and stock, and the ship's own clock then (shipYearsAtHearing, from
        /// CommsLink.ShipYearsAt). Goods go on ageing on the ship's clock whether or not they have been collected, so a purchase starts ageing
        /// at that moment and a sale is paid at the quality the goods had then. All or nothing: if the station cannot fill it, or a buy's price
        /// is over the limit, nothing is traded and what was held comes back. The words for a refusal come from refuse (a reason such as
        /// "no-stock" and the good's name), which the game takes from the trade comms file; without it the standard words are used.
        /// </summary>
        public static CommsReply Trade(CommsRequest request, double stationYears, StationInventory inventory, CargoHold hold,
                                       double shipYearsAtHearing, double buyFactor = 1.0, double sellFactor = 1.0,
                                       Func<string, string, string> refuse = null)
        {
            TradeOrder o = request.Order;
            Func<string, string> Refuse = key => refuse != null ? refuse(key, o.Good.ToString())
                                                                : CommsCatalog.DefaultRefuse[key].Replace("{good}", o.Good.ToString());
            var reply = new CommsReply
            {
                Kind = CommsKind.Trade, Station = request.Station, StationYears = stationYears,
                TradedGood = o.Good, Quantity = o.Quantity, Bought = o.Buying, Reason = ""
            };
            int st = request.Station;
            string reason;

            if (o.Buying)
            {
                hold.Refund(o.HeldCredits);   // the hold is given back first, and the purchase pays for itself
                if (!Market.Sells(st, o.Good)) reason = Refuse("not-sold");
                else if (o.Quantity > inventory.MaxBuy(st, o.Good, stationYears)) reason = Refuse("no-stock");
                else
                {
                    double price = inventory.UnitPrice(st, o.Good, stationYears, o.Quantity, true) * buyFactor;
                    reply.UnitPrice = price;
                    if (price > o.LimitPerUnit) reason = Refuse("over-limit");
                    else if (hold.TryBuy(o.Good, o.Quantity, price, shipYearsAtHearing, out reason)) reason = null;
                }
                if (reason == null) inventory.Record(st, o.Good, stationYears, o.Quantity, true);
            }
            else
            {
                hold.Release(o.Good, o.Quantity);
                if (!Market.Buys(st, o.Good)) reason = Refuse("not-bought");
                else if (o.Quantity > inventory.MaxSell(st, o.Good, stationYears)) reason = Refuse("no-room");
                else
                {
                    double price = inventory.UnitPrice(st, o.Good, stationYears, o.Quantity, false) * sellFactor;
                    reply.UnitPrice = price;
                    if (hold.TrySell(o.Good, o.Quantity, price, shipYearsAtHearing, out reason)) reason = null;
                }
                if (reason == null) inventory.Record(st, o.Good, stationYears, o.Quantity, false);
            }

            reply.Success = reason == null;
            reply.Reason = reason ?? "";
            if (!reply.Success) reply.UnitPrice = 0.0;
            return reply;
        }

        /// <summary>A shipyard lets the player use its designer. Other stations have none.</summary>
        public static CommsReply Designer(CommsRequest request, double stationYears, bool shipyard)
        {
            return new CommsReply
            {
                Kind = CommsKind.Designer, Station = request.Station, StationYears = stationYears,
                Granted = shipyard, Note = shipyard ? "The designer is open to you." : "Only a shipyard has a designer."
            };
        }

        /// <summary>Docking is not built yet, so every station answers that it cannot be done, in the docking comms file's words.</summary>
        public static CommsReply DockingPermission(CommsRequest request, double stationYears, string note = null)
        {
            return new CommsReply
            {
                Kind = CommsKind.DockingPermission, Station = request.Station, StationYears = stationYears,
                Granted = false, Note = string.IsNullOrEmpty(note) ? "Docking is not available yet." : note
            };
        }
    }
}
