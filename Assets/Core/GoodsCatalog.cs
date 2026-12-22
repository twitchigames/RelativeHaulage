using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// What a kind of station is for. It is read from a text file, so mods can add more. It decides which goods are cheap
    /// there and which are dear (each good lists its own factor for each economy), the shape of the station's icon and the
    /// words its stations are named with.
    /// </summary>
    public sealed class EconomyDef
    {
        public string Id;
        public string Name;
        /// <summary>The name of a SolidKind (Cube, Octahedron, Ring and so on) for the station icon. Empty means the game picks one.</summary>
        public string Solid = "";
        /// <summary>Words a station of this economy can be named with, such as "Trading Post".</summary>
        public string[] Suffixes = { "Station" };
        /// <summary>The id of an economy this one is built on, or empty. What this file does not set comes from the parent.</summary>
        public string Parent = "";
        internal bool SolidSet, SuffixesSet;
    }

    /// <summary>What a station charges and what it pays, as factors on the good's market price. Sells can be zero (it never sells the good) or buys can (it never takes it back), but not both.</summary>
    public struct PriceFactors
    {
        public double Sells;
        public double Buys;
    }

    /// <summary>One kind of cargo, as read from a text file.</summary>
    public sealed class GoodDef
    {
        public string Id;
        public string Name;
        /// <summary>The recommended retail price in credits per unit, before any economy or market effect.</summary>
        public double Price;
        /// <summary>Ship days until the good is worthless. Zero means it never spoils.</summary>
        public double ShelfLifeDays;
        /// <summary>
        /// The good's default legal status, as written in its file. It is only stored for now. Nothing reads it until the
        /// design says what the law does.
        /// </summary>
        public string Legal = "";
        /// <summary>The id of a good this one is built on, or empty. What this file does not set comes from the parent.</summary>
        public string Parent = "";
        internal bool PriceSet, ShelfLifeSet, LegalSet;
        /// <summary>
        /// Economy id to the two price factors for a station of that economy. Sells is what the station charges the player
        /// (below 1 where the good is made, above 1 where it is scarce). Buys is what the station pays the player (high where
        /// the good is wanted). An economy named here always trades the good. One not named gets the default spread round 1.
        /// </summary>
        public readonly Dictionary<string, PriceFactors> Affinity = new Dictionary<string, PriceFactors>();
        /// <summary>A number made from the id alone, so a good keeps its prices and stock when other goods are added or removed.</summary>
        public uint Hash;

        public bool Spoils { get { return ShelfLifeDays > 0.0; } }

        /// <summary>The factor on the market price when the player buys from a station of this economy.</summary>
        public double SellsFactor(string economyId)
        {
            PriceFactors f;
            return Affinity.TryGetValue(economyId, out f) ? f.Sells : 1.0 + 0.5 * Market.Spread;
        }

        /// <summary>The factor on the market price when the player sells to a station of this economy, before the minimum gap is enforced.</summary>
        public double BuysFactor(string economyId)
        {
            PriceFactors f;
            return Affinity.TryGetValue(economyId, out f) ? f.Buys : 1.0 - 0.5 * Market.Spread;
        }
    }

    /// <summary>A good, as its place in the catalogue. Ask <see cref="GoodsCatalog"/> for one by id.</summary>
    public readonly struct Good : IEquatable<Good>
    {
        public readonly int Index;
        public Good(int index) { Index = index; }

        public GoodDef Def { get { return GoodsCatalog.Goods[Index]; } }
        public string Id { get { return Def.Id; } }
        public string Name { get { return Def.Name; } }

        /// <summary>A repeatable number for this good and a purpose, for picking random numbers that do not move when goods are added.</summary>
        public int Salt(int purpose) { return unchecked((int)Market.Hash(Def.Hash + (uint)purpose * 0x9E3779B9u)); }   // wraps on purpose

        public bool Equals(Good other) { return Index == other.Index; }
        public override bool Equals(object obj) { return obj is Good && Equals((Good)obj); }
        public override int GetHashCode() { return Index; }
        public static bool operator ==(Good a, Good b) { return a.Index == b.Index; }
        public static bool operator !=(Good a, Good b) { return a.Index != b.Index; }
        public override string ToString() { return Name; }
    }

    /// <summary>
    /// Every good and every economy in the game, read from text files so that they can be changed or added to without touching
    /// code. The base game's own goods are ordinary files in the same folders. A file in a later folder with the same id
    /// replaces the earlier one. Files hold one definition each, as lines of "key: value", with # for comments:
    ///
    ///   Goods:      id, name, price, spoils-in-days, legal, and any number of affinity lines, one per economy:
    ///               "affinity: industrial buys 1.5 sells 1.2" (either word can be left out, and the other follows with the usual
    ///               gap), or "affinity: farm 0.4" for a single factor with the usual gap either side.
    ///   Economies:  id, name, solid, and any number of "suffix: words" lines.
    ///
    /// Either kind of file can also say "parent: id". The new definition starts as a copy of its parent, whichever file or mod
    /// the parent is in, and only what it states itself is different. A good's affinity lines are added to the parent's, and
    /// replace the parent's line for the same economy. An economy's own suffix lines replace the parent's whole list. A
    /// parent can have a parent. A parent that does not exist, or that leads back to itself, is reported and ignored.
    /// </summary>
    public static class GoodsCatalog
    {
        private static IList<GoodDef> _goods = new GoodDef[0];
        private static IList<EconomyDef> _economies = new EconomyDef[0];
        private static Good[] _all = new Good[0];
        private static List<string> _problems = new List<string>();

        /// <summary>The goods, in order of id. A good's index is its place in this list.</summary>
        public static IList<GoodDef> Goods { get { return _goods; } }
        public static IList<EconomyDef> Economies { get { return _economies; } }
        public static Good[] AllGoods { get { return _all; } }
        public static int Count { get { return _goods.Count; } }
        public static bool IsLoaded { get { return _goods.Count > 0 && _economies.Count > 0; } }

        /// <summary>Goes up each time the catalogue is replaced, so anything cached from it can tell it is stale.</summary>
        public static int Version { get; private set; }

        /// <summary>Things that were wrong in the files at the last load (a bad number, an unknown key), and what was used instead. Nothing is dropped.</summary>
        public static IList<string> Problems { get { return _problems; } }

        public static bool TryFind(string id, out Good good)
        {
            good = default(Good);
            if (id == null) return false;
            string key = id.Trim().ToLowerInvariant();
            for (int i = 0; i < _goods.Count; i++)
                if (_goods[i].Id == key) { good = new Good(i); return true; }
            return false;
        }

        /// <summary>The good with this id. Throws if there is none, so a typo in code or a missing file is loud.</summary>
        public static Good Find(string id)
        {
            Good g;
            if (!TryFind(id, out g)) throw new KeyNotFoundException("No good with id '" + id + "' in the goods catalogue.");
            return g;
        }

        /// <summary>The place of an economy in <see cref="Economies"/>, or -1 if there is none with this id.</summary>
        public static int EconomyIndex(string id)
        {
            if (id == null) return -1;
            string key = id.Trim().ToLowerInvariant();
            for (int i = 0; i < _economies.Count; i++)
                if (_economies[i].Id == key) return i;
            return -1;
        }

        // ---- Loading ----

        /// <summary>
        /// Loads the base files from a root folder (its Economies and Goods folders), then each folder inside its Mods folder,
        /// in name order, so a mod can replace or add to what came before. Throws if no economy or no good could be read.
        /// </summary>
        public static void LoadFolder(string root)
        {
            var economyFiles = new List<KeyValuePair<string, string>>();
            var goodFiles = new List<KeyValuePair<string, string>>();
            ReadFolders(root, economyFiles, goodFiles);

            string mods = Path.Combine(root, "Mods");
            if (Directory.Exists(mods))
            {
                string[] dirs = Directory.GetDirectories(mods);
                Array.Sort(dirs, StringComparer.Ordinal);
                foreach (string dir in dirs) ReadFolders(dir, economyFiles, goodFiles);
            }
            Load(economyFiles, goodFiles);
        }

        private static void ReadFolders(string dir, List<KeyValuePair<string, string>> economyFiles, List<KeyValuePair<string, string>> goodFiles)
        {
            ReadTexts(Path.Combine(dir, "Economies"), economyFiles);
            ReadTexts(Path.Combine(dir, "Goods"), goodFiles);
        }

        private static void ReadTexts(string dir, List<KeyValuePair<string, string>> into)
        {
            if (!Directory.Exists(dir)) return;
            string[] files = Directory.GetFiles(dir, "*.txt");
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string file in files) into.Add(new KeyValuePair<string, string>(file, File.ReadAllText(file)));
        }

        /// <summary>
        /// Builds the catalogue from file names and contents, earlier files first. A later definition with the same id replaces
        /// an earlier one. If nothing usable is found the old catalogue is kept and this throws.
        /// </summary>
        public static void Load(IList<KeyValuePair<string, string>> economyFiles, IList<KeyValuePair<string, string>> goodFiles)
        {
            var problems = new List<string>();
            var economies = new Dictionary<string, EconomyDef>();
            var goods = new Dictionary<string, GoodDef>();

            foreach (KeyValuePair<string, string> f in economyFiles)
            {
                EconomyDef e = ParseEconomy(f.Value, Path.GetFileNameWithoutExtension(f.Key), f.Key, problems);
                if (e != null) economies[e.Id] = e;
            }
            foreach (KeyValuePair<string, string> f in goodFiles)
            {
                GoodDef g = ParseGood(f.Value, Path.GetFileNameWithoutExtension(f.Key), f.Key, problems);
                if (g != null) goods[g.Id] = g;
            }

            ResolveEconomyParents(economies, problems);
            ResolveGoodParents(goods, problems);

            if (economies.Count == 0 || goods.Count == 0)
                throw new InvalidOperationException("No usable " + (economies.Count == 0 ? "economies" : "goods") + " were found.\n" + string.Join("\n", problems.ToArray()));

            var economyList = new List<EconomyDef>(economies.Values);
            economyList.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var goodList = new List<GoodDef>(goods.Values);
            goodList.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            foreach (GoodDef g in goodList)
                foreach (string economyId in g.Affinity.Keys)
                    if (!economies.ContainsKey(economyId))
                        problems.Add("Good '" + g.Id + "' names an economy '" + economyId + "' that does not exist (ignored).");

            _economies = economyList;
            _goods = goodList;
            _all = new Good[goodList.Count];
            for (int i = 0; i < _all.Length; i++) _all[i] = new Good(i);
            _problems = problems;
            Version++;
        }


        // ---- Parents ----

        private static void ResolveEconomyParents(Dictionary<string, EconomyDef> economies, List<string> problems)
        {
            var done = new HashSet<string>();
            foreach (string id in new List<string>(economies.Keys))
                ResolveEconomy(id, economies, done, new List<string>(), problems);
        }

        private static void ResolveEconomy(string id, Dictionary<string, EconomyDef> all, HashSet<string> done, List<string> chain, List<string> problems)
        {
            if (done.Contains(id)) return;
            EconomyDef e = all[id];
            chain.Add(id);
            if (e.Parent.Length > 0)
            {
                if (chain.Contains(e.Parent))
                    problems.Add("Economy '" + id + "' has parent '" + e.Parent + "', which leads back to it (parent ignored).");
                else if (!all.ContainsKey(e.Parent))
                    problems.Add("Economy '" + id + "' has parent '" + e.Parent + "', which does not exist (ignored).");
                else
                {
                    ResolveEconomy(e.Parent, all, done, chain, problems);
                    EconomyDef p = all[e.Parent];
                    if (!e.SolidSet) e.Solid = p.Solid;
                    if (!e.SuffixesSet) e.Suffixes = p.Suffixes;
                }
            }
            chain.RemoveAt(chain.Count - 1);
            done.Add(id);
        }

        private static void ResolveGoodParents(Dictionary<string, GoodDef> goods, List<string> problems)
        {
            var done = new HashSet<string>();
            foreach (string id in new List<string>(goods.Keys))
                ResolveGood(id, goods, done, new List<string>(), problems);

            // A good with a parent was allowed to leave its price out. If it still has none, there was nothing to inherit, so it
            // gets a fitting price made from its id. Nothing is dropped.
            foreach (string id in new List<string>(goods.Keys))
                if (goods[id].Price <= 0.0)
                {
                    goods[id].Price = FallbackPrice(goods[id].Hash);
                    problems.Add("Good '" + id + "' has no price, and neither has anything it is built on, so " + goods[id].Price.ToString("F0", CultureInfo.InvariantCulture) + " is used.");
                }
        }

        private static void ResolveGood(string id, Dictionary<string, GoodDef> all, HashSet<string> done, List<string> chain, List<string> problems)
        {
            if (done.Contains(id)) return;
            GoodDef g = all[id];
            chain.Add(id);
            if (g.Parent.Length > 0)
            {
                if (chain.Contains(g.Parent))
                    problems.Add("Good '" + id + "' has parent '" + g.Parent + "', which leads back to it (parent ignored).");
                else if (!all.ContainsKey(g.Parent))
                    problems.Add("Good '" + id + "' has parent '" + g.Parent + "', which does not exist (ignored).");
                else
                {
                    ResolveGood(g.Parent, all, done, chain, problems);
                    GoodDef p = all[g.Parent];
                    if (!g.PriceSet) g.Price = p.Price;
                    if (!g.ShelfLifeSet) g.ShelfLifeDays = p.ShelfLifeDays;
                    if (!g.LegalSet) g.Legal = p.Legal;
                    foreach (KeyValuePair<string, PriceFactors> a in p.Affinity)
                        if (!g.Affinity.ContainsKey(a.Key)) g.Affinity[a.Key] = a.Value;
                }
            }
            chain.RemoveAt(chain.Count - 1);
            done.Add(id);
        }

        // ---- Parsing ----

        private static string Where(string source, int lineIndex) { return source + " line " + (lineIndex + 1) + ": "; }

        private static string[] Lines(string text) { return (text ?? "").TrimStart('﻿').Replace("\r", "").Split('\n'); }

        private static bool Split(string line, out string key, out string value)
        {
            key = value = null;
            int colon = line.IndexOf(':');
            if (colon <= 0) return false;
            key = line.Substring(0, colon).Trim().ToLowerInvariant();
            value = line.Substring(colon + 1).Trim();
            return true;
        }

        private static string CleanId(string raw)
        {
            string id = (raw ?? "").Trim().ToLowerInvariant();
            if (id.Length == 0) return null;
            foreach (char c in id)
                if (!(char.IsLetterOrDigit(c) || c == '-' || c == '_')) return null;
            return id;
        }

        private static bool Number(string text, out double value)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static uint HashOf(string id)
        {
            uint h = 2166136261u;
            foreach (char c in id) { h ^= c; h *= 16777619u; }
            return h;
        }

        // A number from 0 up to 1 from a good's hash and a purpose, so a fallback value is the same every game.
        private static double Seeded(uint hash, int salt) { return Market.Hash(hash ^ Market.Hash((uint)salt + 0x9E3779B9u)) / 4294967296.0; }

        /// <summary>A fitting price for a good whose file gives none that can be used: 10 to 1,000 credits, picked from its id.</summary>
        public static double FallbackPrice(uint hash) { return Math.Round(10.0 * Math.Pow(100.0, Seeded(hash, 1))); }

        /// <summary>A fitting shelf life for a good whose spoils-in-days cannot be read: 100 to 1,000 days, picked from its id.</summary>
        public static double FallbackShelfLife(uint hash) { return Math.Round(100.0 + 900.0 * Seeded(hash, 2)); }

        // An id for a definition whose id is missing or has characters an id cannot have: the id or the file name, cleaned, or
        // failing that one made from the file's text. Nothing is dropped for a bad id.
        private static string MakeId(string idText, string fallbackId, string text, string source, List<string> problems)
        {
            string id = CleanId(idText ?? fallbackId);
            if (id != null) return id;
            foreach (string raw in new[] { idText, fallbackId })
            {
                var sb = new System.Text.StringBuilder();
                foreach (char c in (raw ?? "").Trim().ToLowerInvariant())
                    sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '-');
                string cleaned = sb.ToString().Trim('-');
                if (cleaned.Length > 0)
                {
                    problems.Add(source + ": the id may only have letters, digits, - and _, so '" + cleaned + "' is used.");
                    return cleaned;
                }
            }
            string made = "unnamed-" + HashOf(text ?? "").ToString("x8");
            problems.Add(source + ": no id could be read, so '" + made + "' is used.");
            return made;
        }

        /// <summary>
        /// Reads the value of an affinity line: an economy id, then either one number (both factors, with the usual gap either
        /// side) or "sells" and/or "buys" each followed by a number. Spaces, commas and colons all separate words.
        /// A side that is left out is worked out from the other with the usual gap.
        /// </summary>
        private static bool ParseAffinity(string value, out string economyId, out PriceFactors factors)
        {
            economyId = null;
            factors = new PriceFactors();
            string[] t = value.Split(new[] { ' ', '\t', ',', ':' }, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length < 2) return false;
            economyId = CleanId(t[0]);
            if (economyId == null) return false;

            double n;
            if (t.Length == 2)
            {
                if (!Number(t[1], out n) || n <= 0.0) return false;
                factors.Sells = n * (1.0 + 0.5 * Market.Spread);
                factors.Buys = n * (1.0 - 0.5 * Market.Spread);
                return true;
            }

            if ((t.Length - 1) % 2 != 0) return false;
            double sells = -1.0, buys = -1.0;
            for (int i = 1; i + 1 < t.Length; i += 2)
            {
                string word = t[i].ToLowerInvariant();
                if (!Number(t[i + 1], out n)) return false;
                if (word == "sells" && n >= 0.0) sells = n;       // zero sells means the station never sells the good
                else if (word == "buys" && n >= 0.0) buys = n;    // zero buys means the station never takes it back
                else return false;
            }
            if (sells < 0.0 && buys < 0.0) return false;
            if (sells < 0.0) sells = buys > 0.0 ? buys / Market.MinBidOverAsk : 1.0 + 0.5 * Market.Spread;
            if (buys < 0.0) buys = sells > 0.0 ? sells * Market.MinBidOverAsk : 1.0 - 0.5 * Market.Spread;
            if (sells == 0.0 && buys == 0.0) return false;   // it would not deal in the good at all
            factors.Sells = sells;
            factors.Buys = buys;
            return true;
        }

        /// <summary>
        /// Reads one good. Nothing is dropped: a bad line is reported and ignored, and a price or shelf life that cannot be read
        /// is replaced with a fitting one made from the id, also reported. Never returns null.
        /// </summary>
        public static GoodDef ParseGood(string text, string fallbackId, string source, List<string> problems)
        {
            var def = new GoodDef();
            string idText = null;
            bool badPrice = false, badShelfLife = false;
            string[] lines = Lines(text);
            for (int n = 0; n < lines.Length; n++)
            {
                string line = lines[n].Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string key, value;
                if (!Split(line, out key, out value)) { problems.Add(Where(source, n) + "expected 'key: value'."); continue; }

                double number;
                switch (key)
                {
                    case "id": idText = value; break;
                    case "name": def.Name = value; break;
                    case "legal": def.Legal = value; def.LegalSet = true; break;
                    case "parent":
                    {
                        string parentId = CleanId(value);
                        if (parentId != null) def.Parent = parentId;
                        else problems.Add(Where(source, n) + "parent must be the id of another good (ignored).");
                        break;
                    }
                    case "price":
                        if (Number(value, out number) && number > 0.0) { def.Price = number; def.PriceSet = true; badPrice = false; }
                        else badPrice = true;
                        break;
                    case "spoils-in-days":
                        if (Number(value, out number) && number >= 0.0) { def.ShelfLifeDays = number; def.ShelfLifeSet = true; badShelfLife = false; }
                        else badShelfLife = true;
                        break;
                    case "affinity":
                    {
                        string economyId;
                        PriceFactors factors;
                        if (ParseAffinity(value, out economyId, out factors)) def.Affinity[economyId] = factors;
                        else problems.Add(Where(source, n) + "affinity must look like 'economy-id buys 1.5 sells 1.2' or 'economy-id 1.2', with factors above zero (line ignored).");
                        break;
                    }
                    default:
                        problems.Add(Where(source, n) + "unknown key '" + key + "' (ignored).");
                        break;
                }
            }

            string id = MakeId(idText, fallbackId, text, source, problems);
            def.Id = id;
            if (string.IsNullOrEmpty(def.Name)) def.Name = id;
            def.Hash = HashOf(id);

            // A good with a parent may leave its price out and take the parent's. Without one it gets a fitting price now.
            if (!def.PriceSet && def.Parent.Length == 0)
            {
                def.Price = FallbackPrice(def.Hash);
                def.PriceSet = true;
                problems.Add(source + ": " + (badPrice ? "the price is not a number above zero" : "no price") + ", so "
                             + def.Price.ToString("F0", CultureInfo.InvariantCulture) + " is used.");
            }
            else if (badPrice) problems.Add(source + ": the price is not a number above zero, so the parent's is used.");

            if (badShelfLife)
            {
                def.ShelfLifeDays = FallbackShelfLife(def.Hash);
                def.ShelfLifeSet = true;
                problems.Add(source + ": spoils-in-days must be zero (never) or more, so " + def.ShelfLifeDays.ToString("F0", CultureInfo.InvariantCulture) + " is used.");
            }
            return def;
        }

        /// <summary>Reads one economy. Nothing is dropped: a bad line is reported and ignored. Never returns null.</summary>
        public static EconomyDef ParseEconomy(string text, string fallbackId, string source, List<string> problems)
        {
            var def = new EconomyDef();
            string idText = null;
            var suffixes = new List<string>();
            string[] lines = Lines(text);
            for (int n = 0; n < lines.Length; n++)
            {
                string line = lines[n].Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string key, value;
                if (!Split(line, out key, out value)) { problems.Add(Where(source, n) + "expected 'key: value'."); continue; }

                switch (key)
                {
                    case "id": idText = value; break;
                    case "name": def.Name = value; break;
                    case "solid": def.Solid = value; def.SolidSet = true; break;
                    case "parent":
                    {
                        string parentId = CleanId(value);
                        if (parentId != null) def.Parent = parentId;
                        else problems.Add(Where(source, n) + "parent must be the id of another economy (ignored).");
                        break;
                    }
                    case "suffix": if (value.Length > 0) suffixes.Add(value); break;
                    default:
                        problems.Add(Where(source, n) + "unknown key '" + key + "' (ignored).");
                        break;
                }
            }

            string id = MakeId(idText, fallbackId, text, source, problems);
            def.Id = id;
            if (string.IsNullOrEmpty(def.Name)) def.Name = id;
            if (suffixes.Count > 0) { def.Suffixes = suffixes.ToArray(); def.SuffixesSet = true; }
            return def;
        }
    }
}
