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

        // DockingPermission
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

        /// <summary>Docking is not built yet, so every station answers that it cannot be done.</summary>
        public static CommsReply DockingPermission(CommsRequest request, double stationYears)
        {
            return new CommsReply
            {
                Kind = CommsKind.DockingPermission, Station = request.Station, StationYears = stationYears,
                Granted = false, Note = "Docking is not available yet."
            };
        }
    }
}
