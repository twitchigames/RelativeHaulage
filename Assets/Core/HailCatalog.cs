using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>What makes a hail be sent.</summary>
    public enum HailTrigger
    {
        /// <summary>No trigger: the file is only a base for other hails and is never sent.</summary>
        None,
        /// <summary>The sender sees the ship come within range.</summary>
        InRange,
        /// <summary>Sent on a schedule to any ship in range, like a beacon.</summary>
        Repeat
    }

    public enum HailMatchKind { StandingBelow, StandingAbove, SpeedAbove, WarZone }

    /// <summary>One "match:" line. Value is a standing in per cent or a speed in km/s.</summary>
    public struct HailMatch
    {
        public HailMatchKind Kind;
        public double Value;
    }

    public enum SenderKind { Station, Ship, Any }

    /// <summary>One "from:" line: who can send the hail.</summary>
    public sealed class HailFrom
    {
        public SenderKind Sender = SenderKind.Station;
        /// <summary>A star name, or empty for any star.</summary>
        public string Star = "";
        /// <summary>An economy id, or empty for any economy.</summary>
        public string Economy = "";
        /// <summary>A faction name, or empty for any faction.</summary>
        public string Faction = "";
        /// <summary>A kind of ship, or empty for any. Ships are not built, so nothing reads this yet.</summary>
        public string ShipKind = "";
    }

    /// <summary>A hail as read from its file, with every missing or bad value already filled in.</summary>
    public sealed class HailDef
    {
        public string Id = "";
        public string Name = "";
        /// <summary>A label for the message log: warning, traffic, advert, beacon, or any word. Never empty.</summary>
        public string Kind = HailCatalog.GeneralKind;
        public double Weight = 1.0;
        public HailTrigger Trigger = HailTrigger.None;
        public double RangeLy;
        /// <summary>For a repeating hail, days between sends on the sender's clock.</summary>
        public double EveryDays;
        /// <summary>Days before the same sender sends it to the ship again. NaN means once per approach.</summary>
        public double CooldownDays = double.NaN;
        public readonly List<HailMatch> Matches = new List<HailMatch>();
        public readonly List<HailFrom> From = new List<HailFrom>();
        public readonly List<string> Text = new List<string>();
        /// <summary>A number made from the id, for seeded picks.</summary>
        public uint Hash;

        /// <summary>False for a base that only other hails build on.</summary>
        public bool Sendable { get { return Trigger != HailTrigger.None; } }
    }

    /// <summary>
    /// Every hail in the game, read from the Hails folders of the base game and the mods (Docs/ContactFiles.md). Nothing is ever
    /// dropped: a missing or bad value is reported in <see cref="Problems"/> and filled with a fitting value made from the hail's
    /// id, so it is the same every game.
    /// </summary>
    public sealed class HailCatalog
    {
        public const string Folder = "Hails";
        public const string GeneralKind = "general";

        private static readonly string[] KnownKeys =
            { "id", "name", "parent", "kind", "from", "weight", "trigger", "range", "every-days", "match", "cooldown-days", "text" };

        /// <summary>The placeholders a hail's text can use.</summary>
        public static readonly string[] Placeholders = { "from", "star", "faction", "you", "speed", "standoff", "good" };

        private readonly List<HailDef> _hails = new List<HailDef>();
        private readonly List<string> _problems = new List<string>();

        /// <summary>Every hail, sendable or not, in order of id.</summary>
        public IList<HailDef> Hails { get { return _hails; } }

        /// <summary>What was wrong in the files, and what was used instead.</summary>
        public IList<string> Problems { get { return _problems; } }

        /// <summary>The longest range of any sendable hail, in light-years. Stations further away than this cannot hail the ship.</summary>
        public double MaxRangeLy { get; private set; }

        public HailDef Find(string id)
        {
            foreach (HailDef h in _hails) if (h.Id == id) return h;
            return null;
        }

        /// <summary>Reads the base game's Hails folder, then each mod's in name order.</summary>
        public static HailCatalog LoadFolder(string root)
        {
            return Load(ContactFile.ReadBaseAndMods(root, Folder));
        }

        /// <summary>Builds the catalogue from (path, text) pairs, earlier first. A later file with the same id replaces an earlier one.</summary>
        public static HailCatalog Load(IList<KeyValuePair<string, string>> files)
        {
            var cat = new HailCatalog();
            var raw = new Dictionary<string, ContactFile>();
            foreach (KeyValuePair<string, string> f in files)
            {
                ContactFile c = ContactFile.Parse(f.Value, f.Key, cat._problems);
                string id = c.Get("id").ToLowerInvariant();
                if (id.Length == 0)
                {
                    id = c.FileId;
                    cat._problems.Add(c.Path + ": no id, so the file name '" + id + "' is used.");
                }
                else if (id != c.FileId)
                    cat._problems.Add(c.Path + ": id '" + id + "' does not match the file name (the id is used).");
                foreach (string key in c.Keys)
                    if (Array.IndexOf(KnownKeys, key) < 0) cat._problems.Add(c.Path + ": unknown key '" + key + "' (ignored).");
                raw[id] = c;
            }

            var ids = new List<string>(raw.Keys);
            ids.Sort(StringComparer.Ordinal);
            foreach (string id in ids)
            {
                ContactFile merged = cat.Resolve(id, raw, new List<string>());
                cat._hails.Add(cat.Build(id, merged));
            }

            foreach (HailDef h in cat._hails)
                if (h.Sendable && h.RangeLy > cat.MaxRangeLy) cat.MaxRangeLy = h.RangeLy;
            return cat;
        }

        // The file with its parents folded in, nearest last. A missing or circular parent is reported and ignored.
        private ContactFile Resolve(string id, Dictionary<string, ContactFile> raw, List<string> chain)
        {
            ContactFile c = raw[id];
            string parent = c.Get("parent").ToLowerInvariant();
            if (parent.Length == 0) return c;
            if (!raw.ContainsKey(parent))
            {
                _problems.Add(c.Path + ": parent '" + parent + "' does not exist (ignored).");
                return c;
            }
            if (parent == id || chain.Contains(parent))
            {
                _problems.Add(c.Path + ": parent '" + parent + "' leads back to itself (ignored).");
                return c;
            }
            chain.Add(id);
            return c.OnTopOf(Resolve(parent, raw, chain));
        }

        private HailDef Build(string id, ContactFile c)
        {
            var h = new HailDef { Id = id, Hash = ContactFile.HashId(id) };
            string where = c.Path + " (" + id + ")";

            h.Name = c.Get("name");
            if (h.Name.Length == 0) h.Name = id;

            string kind = c.Get("kind").Trim().ToLowerInvariant();
            h.Kind = kind.Length > 0 ? kind : GeneralKind;

            if (c.Has("weight"))
            {
                double w;
                if (ContactFile.TryNumber(c.Get("weight"), out w) && w > 0.0) h.Weight = w;
                else
                {
                    h.Weight = 0.5 + ContactFile.Seeded(h.Hash, 1);
                    _problems.Add(where + ": weight '" + c.Get("weight") + "' is not a number above zero, so " + h.Weight.ToString("F2") + " is used.");
                }
            }

            string trigger = c.Get("trigger").Trim().ToLowerInvariant();
            if (trigger.Length == 0) h.Trigger = HailTrigger.None;
            else if (trigger == "in-range") h.Trigger = HailTrigger.InRange;
            else if (trigger == "repeat") h.Trigger = HailTrigger.Repeat;
            else
            {
                h.Trigger = HailTrigger.InRange;
                _problems.Add(where + ": unknown trigger '" + trigger + "', so in-range is used.");
            }

            ReadFrom(h, c, where);
            ReadMatches(h, c, where);
            foreach (string t in c.All("text")) h.Text.Add(t);

            if (!h.Sendable) return h;   // a base: what it lacks is filled in by whatever builds on it

            double range;
            if (c.Has("range") && ContactFile.TryDistanceLy(c.Get("range"), out range) && range > 0.0) h.RangeLy = range;
            else
            {
                h.RangeLy = FallbackRangeLy(h);
                _problems.Add(where + ": " + (c.Has("range") ? "range '" + c.Get("range") + "' is not a distance such as \"1 au\"" : "no range")
                              + ", so " + DistanceFormat.FromLightYears(h.RangeLy) + " is used.");
            }

            if (h.Trigger == HailTrigger.Repeat)
            {
                double every;
                if (c.Has("every-days") && ContactFile.TryNumber(c.Get("every-days"), out every) && every > 0.0) h.EveryDays = every;
                else
                {
                    h.EveryDays = Math.Round(1.0 + 6.0 * ContactFile.Seeded(h.Hash, 3), 1);
                    _problems.Add(where + ": a repeating hail needs every-days above zero, so " + h.EveryDays.ToString("F1") + " is used.");
                }
            }

            if (c.Has("cooldown-days"))
            {
                double cd;
                if (ContactFile.TryNumber(c.Get("cooldown-days"), out cd) && cd >= 0.0) h.CooldownDays = cd;
                else
                {
                    h.CooldownDays = Math.Round(1.0 + 29.0 * ContactFile.Seeded(h.Hash, 4));
                    _problems.Add(where + ": cooldown-days '" + c.Get("cooldown-days") + "' is not a number, so " + h.CooldownDays.ToString("F0") + " is used.");
                }
            }

            if (h.Text.Count == 0)
            {
                h.Text.Add(FallbackText(h.Kind));
                _problems.Add(where + ": no text, so a standard " + h.Kind + " line is used.");
            }
            foreach (string t in h.Text) CheckPlaceholders(t, where);
            return h;
        }

        private void ReadFrom(HailDef h, ContactFile c, string where)
        {
            foreach (string line in c.All("from"))
            {
                var from = new HailFrom();
                string[] words = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                int i = 0;
                if (words.Length > 0)
                {
                    string s = words[0].ToLowerInvariant();
                    if (s == "station") { from.Sender = SenderKind.Station; i = 1; }
                    else if (s == "ship") { from.Sender = SenderKind.Ship; i = 1; }
                    else if (s == "any") { from.Sender = SenderKind.Any; i = 1; }
                    else _problems.Add(where + ": from should start with station, ship or any, so station is used: " + line);
                }
                // Filters: a keyword, then every word up to the next keyword, so star names can have spaces.
                string key = null;
                var value = new List<string>();
                for (; i <= words.Length; i++)
                {
                    string w = i < words.Length ? words[i] : null;
                    string lw = w == null ? null : w.ToLowerInvariant();
                    bool isKey = lw == "star" || lw == "economy" || lw == "faction" || lw == "ship-kind";
                    if (w == null || isKey)
                    {
                        if (key != null) SetFilter(from, key, string.Join(" ", value.ToArray()), where, line);
                        else if (value.Count > 0) _problems.Add(where + ": '" + string.Join(" ", value.ToArray()) + "' in from is not after star, economy, faction or ship-kind (ignored).");
                        key = lw;
                        value.Clear();
                    }
                    else value.Add(w);
                }
                h.From.Add(from);
            }
        }

        private void SetFilter(HailFrom from, string key, string value, string where, string line)
        {
            if (value.Length == 0) { _problems.Add(where + ": '" + key + "' in from has no value (ignored): " + line); return; }
            switch (key)
            {
                case "star": from.Star = value; break;
                case "economy": from.Economy = value.ToLowerInvariant(); break;
                case "faction": from.Faction = value; break;
                case "ship-kind": from.ShipKind = value.ToLowerInvariant(); break;
            }
        }

        private void ReadMatches(HailDef h, ContactFile c, string where)
        {
            foreach (string line in c.All("match"))
            {
                string[] w = line.ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                double v;
                if (w.Length == 1 && w[0] == "war-zone")
                    h.Matches.Add(new HailMatch { Kind = HailMatchKind.WarZone });
                else if (w.Length == 3 && w[0] == "standing" && (w[1] == "below" || w[1] == "above") && ContactFile.TryPercent(w[2], out v))
                    h.Matches.Add(new HailMatch { Kind = w[1] == "below" ? HailMatchKind.StandingBelow : HailMatchKind.StandingAbove, Value = v });
                else if (w.Length == 4 && w[0] == "speed" && w[1] == "above" && w[3] == "km/s" && ContactFile.TryNumber(w[2], out v))
                    h.Matches.Add(new HailMatch { Kind = HailMatchKind.SpeedAbove, Value = v });
                else
                    _problems.Add(where + ": match '" + line + "' is not understood (ignored). Use standing below/above N%, speed above N km/s, or war-zone.");
            }
        }

        private void CheckPlaceholders(string text, string where)
        {
            int i = 0;
            while ((i = text.IndexOf('{', i)) >= 0)
            {
                int j = text.IndexOf('}', i);
                if (j < 0) break;
                string name = text.Substring(i + 1, j - i - 1);
                if (Array.IndexOf(Placeholders, name) < 0)
                    _problems.Add(where + ": unknown placeholder {" + name + "} (left as written).");
                i = j + 1;
            }
        }

        // A range that suits the kind of hail, picked from the id so it is the same every game.
        private static double FallbackRangeLy(HailDef h)
        {
            double u = ContactFile.Seeded(h.Hash, 2);
            switch (h.Kind)
            {
                case "warning": return 0.005 + 0.015 * u;
                case "traffic": return (0.5 + 1.5 * u) * Units.AuInLightYears;
                case "advert": return (20.0 + 60.0 * u) * Units.AuInLightYears;
                case "beacon": return 0.05 + 0.15 * u;
                default: return (1.0 + 49.0 * u) * Units.AuInLightYears;
            }
        }

        /// <summary>The line used for a hail that has no text.</summary>
        public static string FallbackText(string kind)
        {
            switch (kind)
            {
                case "warning": return "{from} to approaching ship: keep clear.";
                case "traffic": return "{from} traffic control to approaching ship. Hold at {standoff}.";
                case "advert": return "{from} is open for business. Call us on comms.";
                case "beacon": return "{from}, {star} system.";
                default: return "{from} to approaching ship.";
            }
        }
    }
}
