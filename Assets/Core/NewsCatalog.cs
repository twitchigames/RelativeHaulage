using System;
using System.Collections.Generic;
using System.Globalization;

namespace RelativisticTrader.Core
{
    public enum NewsTrigger
    {
        Scheduled, After, StationFounded, StationLost, BorderChange, WarZone, WarZoneEnded,
        FactionBorn, FactionDied, PriceShock, ColonyShipDeparted, ColonyShipArrived, MissionCompleted, Supernova
    }

    public enum NewsMatchKind { Good, Direction, Economy, Faction, FactionFounding }

    /// <summary>One "match:" line of a news item.</summary>
    public struct NewsMatch
    {
        public NewsMatchKind Kind;
        /// <summary>A good id, "up" or "down", an economy id or a faction name. Empty for FactionFounding.</summary>
        public string Value;
    }

    /// <summary>A news item as read from its file, with every missing or bad value already filled in.</summary>
    public sealed class NewsDef
    {
        public string Id = "";
        public string Name = "";
        public readonly List<SenderFilter> From = new List<SenderFilter>();
        public NewsTrigger Trigger = NewsTrigger.Scheduled;
        /// <summary>For Scheduled: the date it happens on the sender's clock, in years from the start.</summary>
        public double AtYears;
        /// <summary>For After: the news item it follows, and how long after that item's event, in years.</summary>
        public string AfterId = "";
        public double AfterYears;
        public readonly List<NewsMatch> Matches = new List<NewsMatch>();
        /// <summary>The broadcaster that sends it. Empty only if no broadcaster exists at all.</summary>
        public string Network = "";
        /// <summary>Galaxy-wide, or only the sender's own system.</summary>
        public bool SystemOnly;
        public bool Big;
        /// <summary>The range for the wait between the event and the news ping, in days of the sender's clock.</summary>
        public double DelayMinDays = NewsCatalog.DefaultDelayMinDays, DelayMaxDays = NewsCatalog.DefaultDelayMaxDays;
        public string Headline = "";
        public readonly List<string> Body = new List<string>();
        /// <summary>The effect lines as written. Stored only: what news does to prices is not decided yet.</summary>
        public readonly List<string> Effects = new List<string>();
        public uint Hash;

        public string TriggerName { get { return NewsCatalog.TriggerNames[(int)Trigger]; } }
    }

    /// <summary>
    /// Every news item, read from the News folders of the base game and the mods (Docs/ContactFiles.md). News files do not use
    /// parent. Nothing is dropped: a missing or bad value is reported and filled with a fitting value made from the id. A news
    /// item that cannot be placed (no trigger, a bad date, an "after" pointing at nothing) becomes a dated story at a seeded year.
    /// </summary>
    public sealed class NewsCatalog
    {
        public const string Folder = "News";

        /// <summary>The wait before a news ping for the triggers with no wait of their own, in days. A placeholder to tune.</summary>
        public const double DefaultDelayMinDays = 1.0, DefaultDelayMaxDays = 30.0;

        /// <summary>
        /// The wait between an event and its news ping, in days of the sender's clock, when a news file gives no delay-days. It
        /// depends on the trigger: events the broadcaster's AI sees at once are quick, others take time to check and package, and
        /// the rest keep <see cref="DefaultDelayMinDays"/> to <see cref="DefaultDelayMaxDays"/>. All placeholders to tune.
        /// </summary>
        public static void DefaultDelayDays(NewsTrigger trigger, out double minDays, out double maxDays)
        {
            switch (trigger)
            {
                case NewsTrigger.PriceShock:
                case NewsTrigger.MissionCompleted:
                case NewsTrigger.Supernova:
                    minDays = 0.1; maxDays = 3.0; break;
                case NewsTrigger.StationLost:
                case NewsTrigger.BorderChange:
                case NewsTrigger.WarZone:
                case NewsTrigger.WarZoneEnded:
                case NewsTrigger.ColonyShipDeparted:
                case NewsTrigger.ColonyShipArrived:
                    minDays = 1.0; maxDays = 14.0; break;
                case NewsTrigger.StationFounded:
                case NewsTrigger.FactionBorn:
                case NewsTrigger.FactionDied:
                    minDays = 7.0; maxDays = 60.0; break;
                default:
                    minDays = DefaultDelayMinDays; maxDays = DefaultDelayMaxDays; break;
            }
        }

        /// <summary>The triggers as files write them, in the order of <see cref="NewsTrigger"/>.</summary>
        public static readonly string[] TriggerNames =
        {
            "scheduled", "after", "station-founded", "station-lost", "border-change", "war-zone", "war-zone-ended",
            "faction-born", "faction-died", "price-shock", "colony-ship-departed", "colony-ship-arrived", "mission-completed", "supernova"
        };

        public static readonly string[] Placeholders = { "from", "star", "faction", "network", "event-date", "good" };

        private static readonly string[] KnownKeys =
            { "id", "name", "from", "trigger", "at", "after", "match", "network", "reach", "importance", "delay-days", "headline", "body", "effect" };

        private readonly List<NewsDef> _all = new List<NewsDef>();
        private readonly List<string> _problems = new List<string>();

        /// <summary>Every news item, in order of id.</summary>
        public IList<NewsDef> All { get { return _all; } }
        public IList<string> Problems { get { return _problems; } }

        public NewsDef Find(string id)
        {
            foreach (NewsDef n in _all) if (n.Id == id) return n;
            return null;
        }

        public int IndexOf(string id)
        {
            for (int i = 0; i < _all.Count; i++) if (_all[i].Id == id) return i;
            return -1;
        }

        public static NewsCatalog LoadFolder(string root, BroadcasterCatalog broadcasters)
        {
            return Load(ContactFile.ReadBaseAndMods(root, Folder), broadcasters);
        }

        public static NewsCatalog Load(IList<KeyValuePair<string, string>> files, BroadcasterCatalog broadcasters)
        {
            var cat = new NewsCatalog();
            var wheres = new List<string>();
            foreach (KeyValuePair<string, ContactFile> kv in ContactLoader.Read(files, KnownKeys, false, cat._problems))
            {
                string where = kv.Value.Path + " (" + kv.Key + ")";
                cat._all.Add(cat.Build(kv.Key, kv.Value, where, broadcasters));
                wheres.Add(where);
            }
            cat.CheckAfterChains(wheres);
            return cat;
        }

        private NewsDef Build(string id, ContactFile c, string where, BroadcasterCatalog broadcasters)
        {
            var n = new NewsDef { Id = id, Hash = ContactFile.HashId(id) };
            n.Name = c.Get("name");
            if (n.Name.Length == 0) n.Name = id;
            n.From.AddRange(ContactLoader.ReadFrom(c, where, _problems));

            // ---- When it happens ----
            string trigger = c.Get("trigger").Trim().ToLowerInvariant();
            int ti = Array.IndexOf(TriggerNames, trigger);
            if (ti >= 0) n.Trigger = (NewsTrigger)ti;
            else
            {
                MakeScheduled(n, where, trigger.Length == 0 ? "no trigger" : "unknown trigger '" + trigger + "'");
            }

            if (n.Trigger == NewsTrigger.Scheduled && ti >= 0)
            {
                double at;
                if (c.Has("at") && ContactFile.TryCalendarYears(c.Get("at"), out at)) n.AtYears = at;
                else MakeScheduled(n, where, c.Has("at") ? "at '" + c.Get("at") + "' is not a date such as 20:0:0" : "a scheduled item needs at");
            }
            else if (n.Trigger == NewsTrigger.After)
            {
                string[] w = c.Get("after").Trim().Split(new[] { ' ', '\t' }, 2, StringSplitOptions.RemoveEmptyEntries);
                double wait = 0.0;
                if (w.Length == 0) MakeScheduled(n, where, "an after item needs after: <news id>");
                else if (w.Length == 2 && !ContactFile.TryDurationYears(w[1], out wait))
                    MakeScheduled(n, where, "the wait in after '" + c.Get("after") + "' is not a time such as \"100 years\"");
                else { n.AfterId = w[0].ToLowerInvariant(); n.AfterYears = wait; }
            }

            foreach (string line in c.All("match"))
            {
                string[] w = line.Trim().Split(new[] { ' ', '\t' }, 2, StringSplitOptions.RemoveEmptyEntries);
                string k = w.Length > 0 ? w[0].ToLowerInvariant() : "";
                string v = w.Length > 1 ? w[1].Trim() : "";
                if (k == "good" && v.Length > 0) n.Matches.Add(new NewsMatch { Kind = NewsMatchKind.Good, Value = v.ToLowerInvariant() });
                else if (k == "direction" && (v == "up" || v == "down")) n.Matches.Add(new NewsMatch { Kind = NewsMatchKind.Direction, Value = v });
                else if (k == "economy" && v.Length > 0) n.Matches.Add(new NewsMatch { Kind = NewsMatchKind.Economy, Value = v.ToLowerInvariant() });
                else if (k == "faction" && v.ToLowerInvariant() == "founding") n.Matches.Add(new NewsMatch { Kind = NewsMatchKind.FactionFounding, Value = "" });
                else if (k == "faction" && v.Length > 0) n.Matches.Add(new NewsMatch { Kind = NewsMatchKind.Faction, Value = v });
                else _problems.Add(where + ": match '" + line + "' is not understood (ignored). Use good, direction, economy, faction or faction founding.");
            }

            // ---- Who sends it and who hears it ----
            string net = c.Get("network").Trim().ToLowerInvariant();
            BroadcasterDef b = net.Length > 0 ? broadcasters.Find(net) : null;
            if (b == null)
            {
                b = FallbackBroadcaster(n, broadcasters);
                if (b == null) _problems.Add(where + ": there are no broadcasters, so nothing can send this.");
                else _problems.Add(where + ": " + (net.Length == 0 ? "no network" : "network '" + net + "' does not exist") + ", so " + b.Id + " is used.");
            }
            else if (!b.Covers(n.TriggerName))
                _problems.Add(where + ": " + b.Id + "'s domain does not cover " + n.TriggerName + " (kept).");
            n.Network = b != null ? b.Id : "";

            string reach = c.Get("reach").Trim().ToLowerInvariant();
            if (reach == "system") n.SystemOnly = true;
            else if (reach.Length > 0 && reach != "galaxy") _problems.Add(where + ": reach '" + reach + "' is not system or galaxy, so galaxy is used.");

            string importance = c.Get("importance").Trim().ToLowerInvariant();
            if (importance == "big") n.Big = true;
            else if (importance.Length > 0 && importance != "normal") _problems.Add(where + ": importance '" + importance + "' is not big or normal, so normal is used.");

            if (c.Has("delay-days"))
            {
                double lo, hi;
                if (ContactFile.TryRange(c.Get("delay-days"), out lo, out hi) && lo >= 0.0) { n.DelayMinDays = lo; n.DelayMaxDays = hi; }
                else
                {
                    n.DelayMinDays = Math.Round(1.0 + 9.0 * ContactFile.Seeded(n.Hash, 5));
                    n.DelayMaxDays = n.DelayMinDays + Math.Round(5.0 + 25.0 * ContactFile.Seeded(n.Hash, 6));
                    _problems.Add(where + ": delay-days '" + c.Get("delay-days") + "' is not a range such as 1-30, so "
                                  + n.DelayMinDays.ToString("F0", CultureInfo.InvariantCulture) + "-" + n.DelayMaxDays.ToString("F0", CultureInfo.InvariantCulture) + " is used.");
                }
            }
            else
            {
                double lo, hi;
                DefaultDelayDays(n.Trigger, out lo, out hi);
                n.DelayMinDays = lo; n.DelayMaxDays = hi;
            }

            // ---- What the player reads ----
            n.Headline = c.Get("headline");
            if (n.Headline.Length == 0) { n.Headline = "News from {from}"; _problems.Add(where + ": no headline, so a standard one is used."); }
            foreach (string p in c.All("body")) n.Body.Add(p);
            foreach (string e in c.All("effect")) n.Effects.Add(e);
            ContactLoader.CheckPlaceholders(n.Headline, Placeholders, where, _problems);
            foreach (string p in n.Body) ContactLoader.CheckPlaceholders(p, Placeholders, where, _problems);
            return n;
        }

        // A story that cannot be placed becomes a dated one at a seeded year, so it is still in the game.
        private void MakeScheduled(NewsDef n, string where, string why)
        {
            n.Trigger = NewsTrigger.Scheduled;
            n.AfterId = "";
            n.AtYears = Math.Floor(1.0 + 99.0 * ContactFile.Seeded(n.Hash, 7));
            _problems.Add(where + ": " + why + ", so it happens on the Year Day of year " + n.AtYears.ToString("F0", CultureInfo.InvariantCulture) + ".");
        }

        private static BroadcasterDef FallbackBroadcaster(NewsDef n, BroadcasterCatalog broadcasters)
        {
            foreach (BroadcasterDef b in broadcasters.All) if (b.Covers(n.TriggerName)) return b;
            return broadcasters.All.Count > 0 ? broadcasters.All[0] : null;
        }

        // An after item that points at nothing, or round in a circle, becomes a dated story instead. Missing links are fixed
        // first, so an item that follows a fixed one still follows it.
        private void CheckAfterChains(List<string> wheres)
        {
            for (int i = 0; i < _all.Count; i++)
                if (_all[i].Trigger == NewsTrigger.After && Find(_all[i].AfterId) == null)
                    MakeScheduled(_all[i], wheres[i], "after names '" + _all[i].AfterId + "', which does not exist");

            for (int i = 0; i < _all.Count; i++)
            {
                NewsDef n = _all[i];
                if (n.Trigger != NewsTrigger.After) continue;
                var seen = new HashSet<string> { n.Id };
                NewsDef at = Find(n.AfterId);
                while (at != null && at.Trigger == NewsTrigger.After)
                {
                    if (!seen.Add(at.Id)) { MakeScheduled(n, wheres[i], "after leads round in a circle"); break; }
                    at = Find(at.AfterId);
                }
            }
        }
    }
}
