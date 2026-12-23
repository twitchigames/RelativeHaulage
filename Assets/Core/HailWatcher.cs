using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// What the hail watcher needs to know about the world that is not in the station catalogue: names, factions, standing.
    /// The game fills these in; tests use the defaults or their own.
    /// </summary>
    public sealed class HailContext
    {
        public Func<int, string> StationName = st => "Station " + st;
        /// <summary>The name of a station's host star.</summary>
        public Func<int, string> StarName = st => "";
        /// <summary>A station's economy id, such as "trade".</summary>
        public Func<int, string> EconomyId = st => "";
        /// <summary>The name of the faction that owns a station at a galaxy time.</summary>
        public Func<int, double, string> FactionName = (st, t) => "";
        /// <summary>The player's standing, in per cent, with the faction that owns a station at a galaxy time.</summary>
        public Func<int, double, double> Standing = (st, t) => FactionRelations.Neutral;
        /// <summary>Whether a station is a war zone at a galaxy time.</summary>
        public Func<int, double, bool> IsWarZone = (st, t) => false;
        /// <summary>What a station's faction calls the player at a galaxy time, picked with a seed (the {you} placeholder).</summary>
        public Func<int, double, uint, string> AddressTerm = (st, t, seed) => AddressTerms.FallbackTerm;
        /// <summary>The name of a good a station sells, picked with a seed (the {good} placeholder in adverts).</summary>
        public Func<int, uint, string> AdvertGood = (st, seed) => "goods";
        /// <summary>The autopilot's standoff from a station, in kilometres (the {standoff} placeholder).</summary>
        public double StandoffKm = 9900.0;
    }

    /// <summary>
    /// Sends hails to the player and delivers them when they arrive. Call <see cref="Update"/> every frame with the ship.
    ///
    /// An in-range hail is late twice over. The station sees the ship come within range only when the ship's light reaches it,
    /// and then its hail takes the light lag to come back. A repeating hail (a beacon) works like a price ping: the ship gets the
    /// latest send whose light has reached it, worked out when asked, so nothing is simulated in between and a high time rate
    /// cannot flood the log. Only the first send from each station is a new hail; later ones update it silently. The watcher checks the whole path the ship took since the last update, so a fast ship cannot slip
    /// through a range between two frames.
    ///
    /// Nothing here stops time or the ship. Arrived hails go into the <see cref="MessageLog"/>.
    /// </summary>
    public sealed class HailWatcher
    {
        public const string Category = "hail";
        public const double DaysPerYear = 365.25;

        /// <summary>A ship has left a station's range, and can be hailed again on its next approach, once it is this many times the range away.</summary>
        public const double LeaveFactor = 1.2;

        private struct Candidate
        {
            public HailDef Hail;
            public int HailIndex;
            public int Station;
            public double SentAt;
            public Vec3 Origin;
            public double SpeedKmS;
            public bool ArrivedAlready;
        }

        private struct PendingHail
        {
            public Message Message;
            public Vec3 Origin;
        }

        private readonly HailCatalog _catalog;
        private readonly MessageLog _log;
        public HailContext Context;

        private readonly List<int> _sendable = new List<int>();
        private readonly HashSet<long> _doneThisApproach = new HashSet<long>();
        private readonly Dictionary<long, double> _lastSentAt = new Dictionary<long, double>();
        private readonly Dictionary<long, long> _lastBeacon = new Dictionary<long, long>();
        // The message each repeating hail made the first time a station's signal arrived. Later sends update it silently.
        private readonly Dictionary<long, Message> _beaconMessages = new Dictionary<long, Message>();
        private readonly List<PendingHail> _pending = new List<PendingHail>();
        private readonly List<int> _near = new List<int>();
        private readonly List<Candidate> _candidates = new List<Candidate>();
        private readonly List<long> _scratch = new List<long>();

        private bool _hasLast;
        private Vec3 _lastPosition;
        private double _lastTime;

        public HailWatcher(HailCatalog catalog, MessageLog log, HailContext context = null)
        {
            _catalog = catalog;
            _log = log;
            Context = context ?? new HailContext();
            for (int i = 0; i < catalog.Hails.Count; i++)
                if (catalog.Hails[i].Sendable) _sendable.Add(i);
        }

        /// <summary>Hails sent that have not reached the ship yet.</summary>
        public int Pending { get { return _pending.Count; } }

        /// <summary>Forget everything, as for a new ship.</summary>
        public void Reset()
        {
            _doneThisApproach.Clear();
            _lastSentAt.Clear();
            _lastBeacon.Clear();
            _beaconMessages.Clear();
            _pending.Clear();
            _hasLast = false;
        }

        private static long Key(int station, int hailIndex) { return ((long)station << 20) | (uint)hailIndex; }

        public void Update(ShipState ship, StationCatalogue stations)
        {
            if (ship == null || stations == null) return;
            double t = ship.Time;
            Vec3 x = ship.Position;
            if (!_hasLast || t < _lastTime) { _lastPosition = x; _lastTime = t; _hasLast = true; }

            if (_catalog.MaxRangeLy > 0.0 && _sendable.Count > 0)
            {
                double moved = (x - _lastPosition).Length;
                stations.WithinRange(ship, _catalog.MaxRangeLy + moved, _near);
                _candidates.Clear();
                foreach (int st in _near)
                {
                    Star body = stations.Body(st);
                    foreach (int hi in _sendable)
                    {
                        HailDef h = _catalog.Hails[hi];
                        if (!FromMatches(h, st, t)) continue;
                        if (h.Trigger == HailTrigger.InRange) TryInRange(h, hi, st, body, ship, stations);
                        else TryRepeat(h, hi, st, body, ship, stations);
                    }
                }
                PickAndSend(stations, ship);
            }

            Deliver(ship);
            // Only after this update's checks, so a ship on its way out is not taken for one coming in.
            ForgetLeftApproaches(ship, stations);
            _lastPosition = x;
            _lastTime = t;
        }

        // Once the ship is well clear of a station, the next approach can bring the same hails again.
        private void ForgetLeftApproaches(ShipState ship, StationCatalogue stations)
        {
            if (_doneThisApproach.Count == 0) return;
            _scratch.Clear();
            foreach (long key in _doneThisApproach)
            {
                int st = (int)(key >> 20);
                int hi = (int)(key & 0xFFFFF);
                if (stations.Distance(st, ship) > _catalog.Hails[hi].RangeLy * LeaveFactor) _scratch.Add(key);
            }
            foreach (long key in _scratch) _doneThisApproach.Remove(key);
        }

        private void TryInRange(HailDef h, int hi, int st, Star body, ShipState ship, StationCatalogue stations)
        {
            long key = Key(st, hi);
            if (_doneThisApproach.Contains(key)) return;

            double t = ship.Time;
            Vec3 s = body.PositionAt(t);
            double u;
            if (!FirstWithin(_lastPosition, ship.Position, s, h.RangeLy, out u)) return;

            // Where and when the ship was inside the range, then when the station sees that by the ship's light.
            Vec3 xc = _lastPosition + (ship.Position - _lastPosition) * u;
            double tc = _lastTime + (t - _lastTime) * u;
            Vec3 toStation = s - xc;
            double seenAt = tc + toStation.Length;
            if (!stations.IsFounded(st, seenAt)) return;

            double closing = toStation.SqrLength > 0.0 ? ship.Velocity.Dot(toStation.Normalized()) : 0.0;
            double closingKmS = closing * Units.MetersPerSecondPerC / 1000.0;
            if (!MatchesPass(h, st, seenAt, closingKmS)) return;
            if (Cooling(key, h, seenAt)) return;

            _candidates.Add(new Candidate
            {
                Hail = h, HailIndex = hi, Station = st, SentAt = seenAt, Origin = body.PositionAt(seenAt),
                SpeedKmS = closingKmS, ArrivedAlready = false
            });
        }

        // The latest beacon send whose light has reached the ship, if the ship is in range and has not had it yet. The schedule
        // runs on galaxy time from the station's founding; a station's clock differs from it by hours, which is close enough.
        private void TryRepeat(HailDef h, int hi, int st, Star body, ShipState ship, StationCatalogue stations)
        {
            double t = ship.Time;
            Vec3 s = body.PositionAt(t);
            Vec3 fromStation = ship.Position - s;
            double d = fromStation.Length;
            if (d > h.RangeLy) return;

            double every = h.EveryDays / DaysPerYear;
            double founded = stations[st].FoundedYears;
            double latestHeard = t - d;
            if (every <= 0.0 || latestHeard < founded) return;

            long key = Key(st, hi);
            long k = (long)Math.Floor((latestHeard - founded) / every);
            long last;
            if (_lastBeacon.TryGetValue(key, out last) && k <= last) return;
            _lastBeacon[key] = k;

            double sentAt = founded + k * every;
            double closing = d > 0.0 ? -ship.Velocity.Dot(fromStation / d) : 0.0;
            double closingKmS = closing * Units.MetersPerSecondPerC / 1000.0;
            if (!MatchesPass(h, st, sentAt, closingKmS)) return;
            if (Cooling(key, h, sentAt)) return;

            _candidates.Add(new Candidate
            {
                Hail = h, HailIndex = hi, Station = st, SentAt = sentAt, Origin = body.PositionAt(sentAt),
                SpeedKmS = closingKmS, ArrivedAlready = true
            });
        }

        /// <summary>
        /// Where along the path from a to b the ship is first within a range of s, as a fraction from 0 to 1. False if it never is.
        /// </summary>
        public static bool FirstWithin(Vec3 a, Vec3 b, Vec3 s, double range, out double u)
        {
            u = 0.0;
            Vec3 f = a - s;
            double r2 = range * range;
            if (f.SqrLength <= r2) return true;
            Vec3 d = b - a;
            double A = d.SqrLength;
            if (A <= 0.0) return false;
            double B = 2.0 * f.Dot(d);
            double C = f.SqrLength - r2;
            double disc = B * B - 4.0 * A * C;
            if (disc < 0.0) return false;
            double u1 = (-B - Math.Sqrt(disc)) / (2.0 * A);
            if (u1 < 0.0 || u1 > 1.0) return false;
            u = u1;
            return true;
        }

        private bool FromMatches(HailDef h, int st, double t)
        {
            return SenderFilter.AnyMatches(h.From, st, t, Context.StarName, Context.EconomyId, Context.FactionName);
        }

        /// <summary>
        /// Whether every match line holds. "standing below N%" means at or below N, and "standing above N%" means over N, so the
        /// two split the scale with no gap: attack on sight is 10% and below.
        /// </summary>
        private bool MatchesPass(HailDef h, int st, double when, double speedKmS)
        {
            foreach (HailMatch m in h.Matches)
            {
                switch (m.Kind)
                {
                    case HailMatchKind.StandingBelow: if (!(Context.Standing(st, when) <= m.Value)) return false; break;
                    case HailMatchKind.StandingAbove: if (!(Context.Standing(st, when) > m.Value)) return false; break;
                    case HailMatchKind.SpeedAbove: if (!(speedKmS > m.Value)) return false; break;
                    case HailMatchKind.WarZone: if (!Context.IsWarZone(st, when)) return false; break;
                    // Years run on galaxy time. The station's own clock differs from it by hours, which is close enough, as for beacons.
                    case HailMatchKind.Years: if (!(when >= m.Value && when < m.Until)) return false; break;
                }
            }
            return true;
        }

        private bool Cooling(long key, HailDef h, double sentAt)
        {
            if (double.IsNaN(h.CooldownDays)) return false;
            double last;
            return _lastSentAt.TryGetValue(key, out last) && sentAt - last < h.CooldownDays / DaysPerYear;
        }

        // Of the hails one station would send of one kind at once, one is picked by weight. The others count as done for this
        // approach, so they do not follow one after another.
        private void PickAndSend(StationCatalogue stations, ShipState ship)
        {
            if (_candidates.Count == 0) return;
            var groups = new Dictionary<string, List<Candidate>>();
            var order = new List<string>();
            foreach (Candidate c in _candidates)
            {
                string g = c.Station + "|" + c.Hail.Kind;
                List<Candidate> list;
                if (!groups.TryGetValue(g, out list)) { list = new List<Candidate>(); groups[g] = list; order.Add(g); }
                list.Add(c);
            }

            foreach (string g in order)
            {
                List<Candidate> list = groups[g];
                Candidate pick = list[0];
                if (list.Count > 1)
                {
                    double total = 0.0;
                    foreach (Candidate c in list) total += c.Hail.Weight;
                    uint seed = Market.Hash((uint)(list[0].Station * 2654435761u) ^ ContactFile.HashId(list[0].Hail.Kind)
                                            ^ (uint)(long)Math.Floor(list[0].SentAt * DaysPerYear));
                    double r = Market.Hash(seed) / 4294967296.0 * total;
                    foreach (Candidate c in list)
                    {
                        r -= c.Hail.Weight;
                        if (r < 0.0) { pick = c; break; }
                    }
                }

                foreach (Candidate c in list)
                    if (c.Hail.Trigger == HailTrigger.InRange) _doneThisApproach.Add(Key(c.Station, c.HailIndex));
                _lastSentAt[Key(pick.Station, pick.HailIndex)] = pick.SentAt;

                Message m = MakeMessage(pick, stations);
                if (pick.ArrivedAlready)
                {
                    m.ReceivedAt = ship.Time;
                    m.ReceivedShipYears = ship.ProperTime;
                    // A repeating hail (a beacon) is a hail only the first time a station's signal arrives. After that it is a
                    // silent update: the same message takes the newer date and text, and is not marked unread again.
                    long key = Key(pick.Station, pick.HailIndex);
                    Message first;
                    if (pick.Hail.Trigger == HailTrigger.Repeat && _beaconMessages.TryGetValue(key, out first))
                    {
                        first.SentAt = m.SentAt;
                        first.SenderClockYears = m.SenderClockYears;
                        first.ReceivedAt = m.ReceivedAt;
                        first.ReceivedShipYears = m.ReceivedShipYears;
                        first.Text = m.Text;
                        _log.Touch();
                    }
                    else
                    {
                        if (pick.Hail.Trigger == HailTrigger.Repeat) _beaconMessages[key] = m;
                        _log.Add(m);
                    }
                }
                else _pending.Add(new PendingHail { Message = m, Origin = pick.Origin });
            }
        }

        private Message MakeMessage(Candidate c, StationCatalogue stations)
        {
            Star body = stations.Body(c.Station);
            uint seed = Market.Hash(c.Hail.Hash ^ (uint)(c.Station * 2654435761u) ^ (uint)(long)Math.Floor(c.SentAt * DaysPerYear));
            return new Message
            {
                Category = Category,
                Kind = c.Hail.Kind,
                SourceId = c.Hail.Id,
                Station = c.Station,
                SenderName = Context.StationName(c.Station),
                SentAt = c.SentAt,
                SenderClockYears = StarClock.Reading(body, c.SentAt, c.Origin),
                Text = Fill(string.Join("\n", c.Hail.Text.ToArray()), c, seed)
            };
        }

        private string Fill(string text, Candidate c, uint seed)
        {
            int st = c.Station;
            if (text.IndexOf('{') < 0) return text;
            return text
                .Replace("{from}", Context.StationName(st))
                .Replace("{star}", Context.StarName(st))
                .Replace("{faction}", Context.FactionName(st, c.SentAt))
                .Replace("{you}", Context.AddressTerm(st, c.SentAt, seed))
                .Replace("{speed}", NumberFormat.Plain(Math.Abs(c.SpeedKmS), 3) + " km/s")
                .Replace("{standoff}", DistanceFormat.FromKm(Context.StandoffKm))
                .Replace("{good}", Context.AdvertGood(st, seed));
        }

        // Hails whose light has caught the ship go into the log, oldest first, so the log reads newest first.
        private void Deliver(ShipState ship)
        {
            if (_pending.Count == 0) return;
            var arrived = new List<PendingHail>();
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (!CommsTiming.ReplyHasReached(ship, _pending[i].Origin, _pending[i].Message.SentAt)) continue;
                arrived.Add(_pending[i]);
                _pending.RemoveAt(i);
            }
            arrived.Sort((a, b) => a.Message.SentAt.CompareTo(b.Message.SentAt));
            foreach (PendingHail p in arrived)
            {
                p.Message.ReceivedAt = ship.Time;
                p.Message.ReceivedShipYears = ship.ProperTime;
                _log.Add(p.Message);
            }
        }
    }
}
