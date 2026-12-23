using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// One data file as read: its "key: value" lines in order, with comments and blank lines left out. Keys are lower case.
    /// A key can appear more than once. Used by the contact files (hails, and later news, missions and comms), which share the
    /// format described in Docs/ContactFiles.md.
    /// </summary>
    public sealed class ContactFile
    {
        /// <summary>The file's path, for problem reports.</summary>
        public readonly string Path;

        /// <summary>The file name without its extension, which should match the id.</summary>
        public readonly string FileId;

        private readonly Dictionary<string, List<string>> _values = new Dictionary<string, List<string>>();

        private ContactFile(string path, string fileId)
        {
            Path = path ?? "";
            FileId = (fileId ?? "").Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Reads a file's text. A line that is not blank, not a comment and has no colon is reported and ignored, so one bad line
        /// never loses the rest of the file.
        /// </summary>
        public static ContactFile Parse(string text, string path, List<string> problems)
        {
            var f = new ContactFile(path, System.IO.Path.GetFileNameWithoutExtension(path ?? ""));
            if (text == null) return f;
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    problems.Add(f.Path + " line " + (i + 1) + ": no \"key: value\" here (ignored): " + line);
                    continue;
                }
                string key = line.Substring(0, colon).Trim().ToLowerInvariant();
                string value = line.Substring(colon + 1).Trim();
                f.Add(key, value);
            }
            return f;
        }

        private void Add(string key, string value)
        {
            List<string> list;
            if (!_values.TryGetValue(key, out list)) { list = new List<string>(); _values[key] = list; }
            list.Add(value);
        }

        /// <summary>Every key the file sets.</summary>
        public IEnumerable<string> Keys { get { return _values.Keys; } }

        public bool Has(string key) { return _values.ContainsKey(key); }

        /// <summary>The last value for a key, or empty if the file does not set it.</summary>
        public string Get(string key)
        {
            List<string> list;
            return _values.TryGetValue(key, out list) && list.Count > 0 ? list[list.Count - 1] : "";
        }

        /// <summary>Every value for a key, in file order. Empty if the file does not set it.</summary>
        public IList<string> All(string key)
        {
            List<string> list;
            return _values.TryGetValue(key, out list) ? (IList<string>)list : new string[0];
        }

        /// <summary>
        /// A copy that starts from a parent and takes every key this file sets in place of the parent's (a repeated key replaces the
        /// parent's whole list). The parent key itself is not copied.
        /// </summary>
        public ContactFile OnTopOf(ContactFile parent)
        {
            var merged = new ContactFile(Path, FileId);
            foreach (KeyValuePair<string, List<string>> kv in parent._values)
                if (kv.Key != "parent" && !_values.ContainsKey(kv.Key)) merged._values[kv.Key] = new List<string>(kv.Value);
            foreach (KeyValuePair<string, List<string>> kv in _values) merged._values[kv.Key] = new List<string>(kv.Value);
            return merged;
        }

        /// <summary>Reads every .txt file in a folder, in name order, as (path, text) pairs. A missing folder gives nothing.</summary>
        public static void ReadFolder(string dir, List<KeyValuePair<string, string>> into)
        {
            if (!Directory.Exists(dir)) return;
            string[] files = Directory.GetFiles(dir, "*.txt");
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string file in files) into.Add(new KeyValuePair<string, string>(file, File.ReadAllText(file)));
        }

        /// <summary>
        /// Reads one kind of contact file from the base game and then from each mod in name order: root/folder, then
        /// root/Mods/each mod/folder.
        /// </summary>
        public static List<KeyValuePair<string, string>> ReadBaseAndMods(string root, string folder)
        {
            var files = new List<KeyValuePair<string, string>>();
            ReadFolder(System.IO.Path.Combine(root, folder), files);
            string mods = System.IO.Path.Combine(root, "Mods");
            if (Directory.Exists(mods))
            {
                string[] dirs = Directory.GetDirectories(mods);
                Array.Sort(dirs, StringComparer.Ordinal);
                foreach (string dir in dirs) ReadFolder(System.IO.Path.Combine(dir, folder), files);
            }
            return files;
        }

        // ---- Values ----

        /// <summary>Reads a plain number, with a dot for decimals whatever the computer's language.</summary>
        public static bool TryNumber(string text, out double value)
        {
            return double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>Reads a percentage such as "25%" or "25". The answer is the number before the sign, so "25%" gives 25.</summary>
        public static bool TryPercent(string text, out double value)
        {
            string t = (text ?? "").Trim();
            if (t.EndsWith("%")) t = t.Substring(0, t.Length - 1);
            return TryNumber(t, out value);
        }

        /// <summary>Reads a distance with its unit, such as "1 au", "0.1 ly" or "15000 km", in light-years.</summary>
        public static bool TryDistanceLy(string text, out double lightYears)
        {
            lightYears = 0.0;
            string[] parts = (text ?? "").Trim().ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) return false;
            double n;
            if (!TryNumber(parts[0], out n) || n < 0.0) return false;
            switch (parts[1])
            {
                case "ly": lightYears = n; return true;
                case "au": lightYears = n * Units.AuInLightYears; return true;
                case "km": lightYears = n * 1000.0 / Units.MetersPerLightYear; return true;
                default: return false;
            }
        }

        /// <summary>
        /// Reads a date counted from the start of the game, as year:month:day ("20:0:0" is the Year Day of year 20) or a year
        /// alone ("20"), in years.
        /// </summary>
        public static bool TryCalendarYears(string text, out double years)
        {
            years = 0.0;
            string[] p = (text ?? "").Trim().Split(':');
            long y; int m = 0, d = 0;
            if (p.Length != 1 && p.Length != 3) return false;
            if (!long.TryParse(p[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out y)) return false;
            if (p.Length == 3 && (!int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out m)
                               || !int.TryParse(p[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out d))) return false;
            return GameCalendar.ToYears(y, m, d, out years);
        }

        /// <summary>Reads a length of time such as "100 years" or "30 days", in years.</summary>
        public static bool TryDurationYears(string text, out double years)
        {
            years = 0.0;
            string[] parts = (text ?? "").Trim().ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) return false;
            double n;
            if (!TryNumber(parts[0], out n) || n < 0.0) return false;
            switch (parts[1])
            {
                case "year": case "years": years = n; return true;
                case "day": case "days": years = n / 365.25; return true;
                default: return false;
            }
        }

        /// <summary>Reads a range such as "1-30" or a single number "5" (both ends the same).</summary>
        public static bool TryRange(string text, out double min, out double max)
        {
            min = max = 0.0;
            string t = (text ?? "").Trim();
            int dash = t.IndexOf('-', 1);
            if (dash < 0) { if (!TryNumber(t, out min)) return false; max = min; return true; }
            return TryNumber(t.Substring(0, dash), out min) && TryNumber(t.Substring(dash + 1), out max) && max >= min;
        }

        /// <summary>
        /// Reads a span of calendar years counted from the start of the game, such as "110-150": from the Year Day of year 110 until
        /// the Year Day of year 150, which is not part of it.
        /// </summary>
        public static bool TryYears(string text, out double from, out double until)
        {
            from = until = 0.0;
            string[] ends = (text ?? "").Split('-');
            return ends.Length == 2 && TryCalendarYears(ends[0], out from) && TryCalendarYears(ends[1], out until) && until > from;
        }

        /// <summary>A number from 0 up to 1 made from a hash and a purpose, so a fallback value is the same every game.</summary>
        public static double Seeded(uint hash, int salt)
        {
            return Market.Hash(hash ^ Market.Hash((uint)salt + 0x9E3779B9u)) / 4294967296.0;
        }

        /// <summary>A repeatable number made from an id alone.</summary>
        public static uint HashId(string id)
        {
            uint h = 2166136261u;
            foreach (char ch in id ?? "") { h ^= ch; h *= 16777619u; }
            return Market.Hash(h);
        }
    }
}
