using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>What the news watcher needs to know about the world. The game fills these in; tests use the defaults or their own.</summary>
    public sealed class NewsContext
    {
        public Func<int, string> StationName = st => "Station " + st;
        public Func<int, string> StarName = st => "";
        public Func<int, string> EconomyId = st => "";
        /// <summary>The name of the faction that owns a station at a galaxy time.</summary>
        public Func<int, double, string> FactionName = (st, t) => "";
        /// <summary>Whether a station still belongs to the faction that founded it at a galaxy time ("match: faction founding").</summary>
        public Func<int, double, bool> IsFoundingOwner = (st, t) => true;
        /// <summary>Whether the player is subscribed to a broadcaster, by id.</summary>
        public Func<string, bool> IsSubscribed = id => false;
        /// <summary>A date on a station's clock, in years from the start, as the player sees it (the {event-date} placeholder).</summary>
        public Func<double, string> FormatDate = years => "year " + Math.Floor(years).ToString("F0");
    }

    /// <summary>
    /// Sends news pings and delivers them. Call <see cref="Update"/> every frame with the ship.
    ///
    /// Every news item's event is worked out from the seed and the date, so nothing is simulated: a scheduled item happens on its
    /// date, and an after item a set time after the item it follows. The broadcaster's AI at the station where it happens packages
    /// the story and sends a news ping a seeded few days later. The ping travels at the speed of light, so the ship hears the news
    /// only when that light reaches it, wherever the ship has got to. Normal news reaches subscribers only. Big news reaches
    /// everyone, with one of the broadcaster's promo lines under it for a player who is not subscribed. News for one system only
    /// reaches a ship within <see cref="SystemReachLy"/> of the sender when it arrives.
    ///
    /// Only the scheduled and after triggers are built. The others wait for the game to report the events they follow.
    /// </summary>
    public sealed class NewsWatcher
    {
        public const string Category = "news";
        public const double DaysPerYear = 365.25;

        /// <summary>How close the ship must be to the sender to hear news meant for that system alone. A placeholder to tune.</summary>
        public const double SystemReachLy = 0.1;

        private struct Plan
        {
            public bool Known;
            public bool Never;
            public int Station;
            public double EventAt;
        }

        private struct PendingNews
        {
            public Message Message;
            public Vec3 Origin;
            public NewsDef Def;
        }

        private readonly NewsCatalog _news;
        private readonly BroadcasterCatalog _networks;
        private readonly MessageLog _log;
        public NewsContext Context;

        private readonly Plan[] _plans;
        private readonly bool[] _done;
        private readonly List<PendingNews> _pending = new List<PendingNews>();
        private readonly List<int> _candidates = new List<int>();

        public NewsWatcher(NewsCatalog news, BroadcasterCatalog networks, MessageLog log, NewsContext context = null)
        {
            _news = news;
            _networks = networks;
            _log = log;
            Context = context ?? new NewsContext();
            _plans = new Plan[news.All.Count];
            _done = new bool[news.All.Count];
        }

        /// <summary>News pings sent that have not reached the ship yet.</summary>
        public int Pending { get { return _pending.Count; } }

        public void Reset()
        {
            Array.Clear(_plans, 0, _plans.Length);
            Array.Clear(_done, 0, _done.Length);
            _pending.Clear();
        }

        public void Update(ShipState ship, StationCatalogue stations)
        {
            if (ship == null || stations == null) return;
            for (int i = 0; i < _done.Length; i++)
            {
                if (_done[i]) continue;
                NewsDef n = _news.All[i];
                if (n.Trigger != NewsTrigger.Scheduled && n.Trigger != NewsTrigger.After) { _done[i] = true; continue; }

                Plan p = PlanFor(i, stations, 0);
                if (p.Never) { _done[i] = true; continue; }

                double sentAt = p.EventAt + DelayYears(n);
                BroadcasterDef net = _networks.Find(n.Network);
                if (net != null && sentAt < net.FoundedYears) { _done[i] = true; continue; }   // the broadcaster did not exist yet
                if (ship.Time < sentAt) continue;   // not sent yet, and nothing can arrive before it is sent

                _done[i] = true;
                _pending.Add(MakeNews(n, net, p, sentAt, stations));
            }
            Deliver(ship);
        }

        /// <summary>
        /// When and where a news item's event happens, or that it never does. Worked out once and kept. A scheduled item happens
        /// on its date on the sender's clock; an after item a set time after the item it follows, and never if that one never does.
        /// </summary>
        private Plan PlanFor(int i, StationCatalogue stations, int depth)
        {
            if (_plans[i].Known) return _plans[i];
            NewsDef n = _news.All[i];
            var p = new Plan { Known = true, Never = true, Station = -1 };

            double eventAt = 0.0;
            bool placed = false;
            if (n.Trigger == NewsTrigger.Scheduled) { eventAt = n.AtYears; placed = true; }
            else if (n.Trigger == NewsTrigger.After && depth < 64)
            {
                int j = _news.IndexOf(n.AfterId);
                if (j >= 0)
                {
                    Plan before = PlanFor(j, stations, depth + 1);
                    if (!before.Never) { eventAt = before.EventAt + n.AfterYears; placed = true; }
                }
            }

            if (placed)
            {
                int st = PickStation(n, stations, eventAt);
                if (st >= 0)
                {
                    // A scheduled date is on the sender's clock. Station clocks differ from galaxy time by hours, but it is exact here.
                    if (n.Trigger == NewsTrigger.Scheduled) eventAt = GalaxyTimeAtClock(stations.Body(st), n.AtYears);
                    if (stations[st].FoundedYears <= eventAt && MatchesPass(n, st, eventAt))
                    {
                        p.Never = false;
                        p.Station = st;
                        p.EventAt = eventAt;
                    }
                }
            }
            _plans[i] = p;
            return p;
        }

        // The station that sends it: one of those its from lines allow that exists by then, picked from the item's id.
        private int PickStation(NewsDef n, StationCatalogue stations, double t)
        {
            _candidates.Clear();
            for (int st = 0; st < stations.Count; st++)
            {
                if (stations[st].FoundedYears > t) continue;
                if (SenderFilter.AnyMatches(n.From, st, t, Context.StarName, Context.EconomyId, Context.FactionName)) _candidates.Add(st);
            }
            if (_candidates.Count == 0) return -1;
            return _candidates[(int)(Market.Hash(n.Hash ^ 0x51EDu) % (uint)_candidates.Count)];
        }

        private bool MatchesPass(NewsDef n, int st, double t)
        {
            foreach (NewsMatch m in n.Matches)
            {
                switch (m.Kind)
                {
                    case NewsMatchKind.Economy: if ((Context.EconomyId(st) ?? "").ToLowerInvariant() != m.Value) return false; break;
                    case NewsMatchKind.Faction: if (!string.Equals(m.Value, Context.FactionName(st, t), StringComparison.OrdinalIgnoreCase)) return false; break;
                    case NewsMatchKind.FactionFounding: if (!Context.IsFoundingOwner(st, t)) return false; break;
                    // good and direction narrow price shocks, which are not built yet, so they pass here.
                }
            }
            return true;
        }

        /// <summary>The galaxy time at which a body's own clock reads a value. Bodies are slow, so a few steps settle it.</summary>
        public static double GalaxyTimeAtClock(Star body, double clockYears)
        {
            double t = clockYears;
            for (int k = 0; k < 8; k++) t += clockYears - StarClock.Reading(body, t, body.PositionAt(t));
            return t;
        }

        // The broadcaster's packaging wait, picked from the item's id within its delay range, in years.
        private static double DelayYears(NewsDef n)
        {
            double u = ContactFile.Seeded(n.Hash, 11);
            return (n.DelayMinDays + (n.DelayMaxDays - n.DelayMinDays) * u) / DaysPerYear;
        }

        private PendingNews MakeNews(NewsDef n, BroadcasterDef net, Plan p, double sentAt, StationCatalogue stations)
        {
            Star body = stations.Body(p.Station);
            Vec3 origin = body.PositionAt(sentAt);
            double eventClock = StarClock.Reading(body, p.EventAt, body.PositionAt(p.EventAt));
            string networkName = net != null ? net.Name : "";
            var m = new Message
            {
                Category = Category,
                Kind = n.Big ? "big" : "normal",
                SourceId = n.Id,
                Station = p.Station,
                SenderName = Context.StationName(p.Station),
                Network = networkName,
                NetworkId = n.Network,
                EventAt = p.EventAt,
                EventClockYears = eventClock,
                SentAt = sentAt,
                SenderClockYears = StarClock.Reading(body, sentAt, origin)
            };
            m.Title = Fill(n.Headline, p.Station, p.EventAt, eventClock, networkName);
            m.Text = Fill(string.Join("\n", n.Body.ToArray()), p.Station, p.EventAt, eventClock, networkName);
            return new PendingNews { Message = m, Origin = origin, Def = n };
        }

        private string Fill(string text, int st, double eventAt, double eventClock, string networkName)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text ?? "";
            return text
                .Replace("{from}", Context.StationName(st))
                .Replace("{star}", Context.StarName(st))
                .Replace("{faction}", Context.FactionName(st, eventAt))
                .Replace("{network}", networkName)
                .Replace("{event-date}", Context.FormatDate(eventClock))
                .Replace("{good}", "goods");
        }

        // News whose light has caught the ship is heard if the player can hear it: subscribed, or big news. Oldest first, so the
        // log reads newest first.
        private void Deliver(ShipState ship)
        {
            if (_pending.Count == 0) return;
            var arrived = new List<PendingNews>();
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (!CommsTiming.ReplyHasReached(ship, _pending[i].Origin, _pending[i].Message.SentAt)) continue;
                arrived.Add(_pending[i]);
                _pending.RemoveAt(i);
            }
            arrived.Sort((a, b) => a.Message.SentAt.CompareTo(b.Message.SentAt));
            foreach (PendingNews p in arrived)
            {
                if (p.Def.SystemOnly && (ship.Position - p.Origin).Length > SystemReachLy) continue;
                bool subscribed = Context.IsSubscribed(p.Message.NetworkId);
                if (!p.Def.Big && !subscribed) continue;
                if (p.Def.Big && !subscribed)
                {
                    BroadcasterDef net = _networks.Find(p.Message.NetworkId);
                    if (net != null && net.Promo.Count > 0)
                    {
                        string promo = net.Promo[(int)(Market.Hash(p.Def.Hash ^ 0x9A0Du) % (uint)net.Promo.Count)];
                        p.Message.Promo = promo.Replace("{network}", net.Name);
                    }
                }
                p.Message.ReceivedAt = ship.Time;
                p.Message.ReceivedShipYears = ship.ProperTime;
                _log.Add(p.Message);
            }
        }
    }
}
