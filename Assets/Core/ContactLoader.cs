using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The groundwork every contact loader shares (Docs/ContactFiles.md): match ids to file names, report unknown keys, let a later
    /// file with the same id replace an earlier one, and fold in parents where the kind of file allows them. Each loader then only
    /// has to read its own keys from the merged files.
    /// </summary>
    public static class ContactLoader
    {
        /// <summary>
        /// Reads (path, text) pairs, earlier first, into one merged file per id, in order of id. A file with no id uses its file
        /// name. Where parents are not allowed, a parent line is reported and ignored.
        /// </summary>
        public static List<KeyValuePair<string, ContactFile>> Read(IList<KeyValuePair<string, string>> files, string[] knownKeys,
                                                                   bool allowParent, List<string> problems)
        {
            var raw = new Dictionary<string, ContactFile>();
            foreach (KeyValuePair<string, string> f in files)
            {
                ContactFile c = ContactFile.Parse(f.Value, f.Key, problems);
                string id = c.Get("id").Trim().ToLowerInvariant();
                if (id.Length == 0)
                {
                    id = c.FileId;
                    problems.Add(c.Path + ": no id, so the file name '" + id + "' is used.");
                }
                else if (id != c.FileId)
                    problems.Add(c.Path + ": id '" + id + "' does not match the file name (the id is used).");
                foreach (string key in c.Keys)
                {
                    if (key == "parent" && !allowParent) problems.Add(c.Path + ": this kind of file does not use parent (ignored).");
                    else if (Array.IndexOf(knownKeys, key) < 0) problems.Add(c.Path + ": unknown key '" + key + "' (ignored).");
                }
                raw[id] = c;
            }

            var ids = new List<string>(raw.Keys);
            ids.Sort(StringComparer.Ordinal);
            var result = new List<KeyValuePair<string, ContactFile>>();
            foreach (string id in ids)
            {
                ContactFile merged = allowParent ? Resolve(id, raw, new List<string>(), problems) : raw[id];
                result.Add(new KeyValuePair<string, ContactFile>(id, merged));
            }
            return result;
        }

        // The file with its parents folded in. A missing or circular parent is reported and ignored.
        private static ContactFile Resolve(string id, Dictionary<string, ContactFile> raw, List<string> chain, List<string> problems)
        {
            ContactFile c = raw[id];
            string parent = c.Get("parent").Trim().ToLowerInvariant();
            if (parent.Length == 0) return c;
            if (!raw.ContainsKey(parent))
            {
                problems.Add(c.Path + ": parent '" + parent + "' does not exist (ignored).");
                return c;
            }
            if (parent == id || chain.Contains(parent))
            {
                problems.Add(c.Path + ": parent '" + parent + "' leads back to itself (ignored).");
                return c;
            }
            chain.Add(id);
            return c.OnTopOf(Resolve(parent, raw, chain, problems));
        }

        /// <summary>Reads every "from:" line: station, ship or any, then optional filters (star, economy, faction, ship-kind).</summary>
        public static List<SenderFilter> ReadFrom(ContactFile c, string where, List<string> problems)
        {
            var result = new List<SenderFilter>();
            foreach (string line in c.All("from"))
            {
                var from = new SenderFilter();
                string[] words = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                int i = 0;
                if (words.Length > 0)
                {
                    string s = words[0].ToLowerInvariant();
                    if (s == "station") { from.Sender = SenderKind.Station; i = 1; }
                    else if (s == "ship") { from.Sender = SenderKind.Ship; i = 1; }
                    else if (s == "any") { from.Sender = SenderKind.Any; i = 1; }
                    else problems.Add(where + ": from should start with station, ship or any, so station is used: " + line);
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
                        if (key != null) SetFilter(from, key, string.Join(" ", value.ToArray()), where, line, problems);
                        else if (value.Count > 0)
                            problems.Add(where + ": '" + string.Join(" ", value.ToArray()) + "' in from is not after star, economy, faction or ship-kind (ignored).");
                        key = lw;
                        value.Clear();
                    }
                    else value.Add(w);
                }
                result.Add(from);
            }
            return result;
        }

        private static void SetFilter(SenderFilter from, string key, string value, string where, string line, List<string> problems)
        {
            if (value.Length == 0) { problems.Add(where + ": '" + key + "' in from has no value (ignored): " + line); return; }
            switch (key)
            {
                case "star": from.Star = value; break;
                case "economy": from.Economy = value.ToLowerInvariant(); break;
                case "faction": from.Faction = value; break;
                case "ship-kind": from.ShipKind = value.ToLowerInvariant(); break;
            }
        }

        /// <summary>Reports every {placeholder} in a text that is not in the allowed list. They are left as written.</summary>
        public static void CheckPlaceholders(string text, string[] allowed, string where, List<string> problems)
        {
            if (text == null) return;
            int i = 0;
            while ((i = text.IndexOf('{', i)) >= 0)
            {
                int j = text.IndexOf('}', i);
                if (j < 0) break;
                string name = text.Substring(i + 1, j - i - 1);
                if (Array.IndexOf(allowed, name) < 0) problems.Add(where + ": unknown placeholder {" + name + "} (left as written).");
                i = j + 1;
            }
        }
    }

    public enum SenderKind { Station, Ship, Any }

    /// <summary>One "from:" line: who can send a hail, news item or offer.</summary>
    public sealed class SenderFilter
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

        /// <summary>
        /// Whether a station can send under any of the lines. No lines means any station. Ship lines never match a station,
        /// because other ships are not built yet.
        /// </summary>
        public static bool AnyMatches(IList<SenderFilter> lines, int station, double galaxyYears,
                                      Func<int, string> starName, Func<int, string> economyId, Func<int, double, string> factionName)
        {
            if (lines.Count == 0) return true;
            foreach (SenderFilter f in lines)
            {
                if (f.Sender == SenderKind.Ship) continue;
                if (f.Star.Length > 0 && !string.Equals(f.Star, starName(station), StringComparison.OrdinalIgnoreCase)) continue;
                if (f.Economy.Length > 0 && f.Economy != (economyId(station) ?? "").ToLowerInvariant()) continue;
                if (f.Faction.Length > 0 && !string.Equals(f.Faction, factionName(station, galaxyYears), StringComparison.OrdinalIgnoreCase)) continue;
                return true;
            }
            return false;
        }
    }
}
