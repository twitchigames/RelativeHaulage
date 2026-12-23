using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// Tells the player when the first price ping from a station reaches the ship. Every later ping is a silent update on the
    /// Pings page. Only stations on the player's list count, since the Pings page shows only those. The notice goes into the
    /// message log as a hail of kind "price ping", dated when the station sent the ping.
    /// </summary>
    public sealed class PingNotices
    {
        public const string Kind = "price ping";

        private readonly HashSet<int> _announced = new HashSet<int>();
        private readonly MessageLog _log;

        /// <summary>The station's name, for the notice.</summary>
        public Func<int, string> StationName = st => "Station " + st;

        public PingNotices(MessageLog log) { _log = log; }

        public void Reset() { _announced.Clear(); }

        /// <summary>Whether a station's first price ping has already been announced.</summary>
        public bool Announced(int station) { return _announced.Contains(station); }

        /// <summary>Checks each listed station; the first time one's ping has reached the ship, a notice goes into the log.</summary>
        public void Update(ShipState ship, StationCatalogue stations, IReadOnlyList<int> known)
        {
            if (ship == null || stations == null || known == null) return;
            for (int k = 0; k < known.Count; k++)
            {
                int st = known[k];
                if (_announced.Contains(st)) continue;
                Star body = stations.Body(st);
                double lag;
                double seen = StarClock.Observed(body, ship, out lag);
                int month = (int)Math.Floor(seen * Market.PingsPerYear + 1e-9);
                if (month < 0) continue;   // no ping has reached the ship yet

                _announced.Add(st);
                double pingClock = month / Market.PingsPerYear;
                string name = StationName(st);
                _log.Add(new Message
                {
                    Category = HailWatcher.Category,
                    Kind = Kind,
                    SourceId = "price-ping",
                    Station = st,
                    SenderName = name,
                    Text = "First price ping received from " + name + ". Its prices are on the Pings page, and later pings update them there.",
                    SentAt = NewsWatcher.GalaxyTimeAtClock(body, pingClock),
                    SenderClockYears = pingClock,
                    ReceivedAt = ship.Time,
                    ReceivedShipYears = ship.ProperTime
                });
            }
        }
    }
}
