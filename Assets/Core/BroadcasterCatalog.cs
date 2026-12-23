using System;
using System.Collections.Generic;
using System.Globalization;

namespace RelativisticTrader.Core
{
    /// <summary>A news broadcaster as read from its file, with every missing or bad value already filled in.</summary>
    public sealed class BroadcasterDef
    {
        public string Id = "";
        public string Name = "";
        /// <summary>The news triggers it covers. Empty with <see cref="CoversAll"/> set means every trigger.</summary>
        public readonly HashSet<string> Domain = new HashSet<string>();
        public bool CoversAll;
        /// <summary>Its home star's name. Its subscriptions run on that star's clock.</summary>
        public string Home = "Sol";
        /// <summary>The year it starts broadcasting, on its home star's clock, counted from the start of the game.</summary>
        public double FoundedYears;
        /// <summary>Credits for one subscription.</summary>
        public double Price;
        /// <summary>How long one subscription lasts, in decades of its home star's clock.</summary>
        public double TermDecades;
        /// <summary>Calls to action shown under big news for a player who is not subscribed. Never empty.</summary>
        public readonly List<string> Promo = new List<string>();
        public uint Hash;

        public bool Covers(string trigger) { return CoversAll || Domain.Contains(trigger); }
    }

    /// <summary>
    /// Every news broadcaster, read from the Broadcasters folders of the base game and the mods (Docs/ContactFiles.md). News is
    /// always true: a broadcaster decides what news it carries, never what the news says. Nothing is dropped: a missing or bad
    /// value is reported and filled with a fitting value made from the id.
    /// </summary>
    public sealed class BroadcasterCatalog
    {
        public const string Folder = "Broadcasters";
        public const string FallbackPromo = "This news brought to you by {network}. Subscribe for more.";

        private static readonly string[] KnownKeys = { "id", "name", "domain", "home", "founded", "price", "term-decades", "promo" };
        private static readonly string[] PromoPlaceholders = { "network" };

        private readonly List<BroadcasterDef> _all = new List<BroadcasterDef>();
        private readonly List<string> _problems = new List<string>();

        /// <summary>Every broadcaster, in order of id.</summary>
        public IList<BroadcasterDef> All { get { return _all; } }
        public IList<string> Problems { get { return _problems; } }

        public BroadcasterDef Find(string id)
        {
            foreach (BroadcasterDef b in _all) if (b.Id == id) return b;
            return null;
        }

        public static BroadcasterCatalog LoadFolder(string root)
        {
            return Load(ContactFile.ReadBaseAndMods(root, Folder));
        }

        public static BroadcasterCatalog Load(IList<KeyValuePair<string, string>> files)
        {
            var cat = new BroadcasterCatalog();
            foreach (KeyValuePair<string, ContactFile> kv in ContactLoader.Read(files, KnownKeys, false, cat._problems))
                cat._all.Add(cat.Build(kv.Key, kv.Value));
            return cat;
        }

        private BroadcasterDef Build(string id, ContactFile c)
        {
            var b = new BroadcasterDef { Id = id, Hash = ContactFile.HashId(id) };
            string where = c.Path + " (" + id + ")";

            b.Name = c.Get("name");
            if (b.Name.Length == 0) { b.Name = id; _problems.Add(where + ": no name, so the id is used."); }

            foreach (string line in c.All("domain"))
            {
                string t = line.Trim().ToLowerInvariant();
                if (t == "all") b.CoversAll = true;
                else if (Array.IndexOf(NewsCatalog.TriggerNames, t) >= 0) b.Domain.Add(t);
                else _problems.Add(where + ": domain '" + line + "' is not a news trigger (ignored).");
            }
            if (!b.CoversAll && b.Domain.Count == 0)
            {
                b.CoversAll = true;
                _problems.Add(where + ": no domain, so it covers all news.");
            }

            string home = c.Get("home").Trim();
            if (home.Length > 0) b.Home = home;
            else _problems.Add(where + ": no home star, so Sol is used.");

            double v;
            if (c.Has("founded"))
            {
                if (ContactFile.TryNumber(c.Get("founded"), out v) && v >= 0.0) b.FoundedYears = v;
                else _problems.Add(where + ": founded '" + c.Get("founded") + "' is not a year from the start, so 0 is used.");
            }

            if (c.Has("price") && ContactFile.TryNumber(c.Get("price"), out v) && v >= 0.0) b.Price = v;
            else
            {
                b.Price = Math.Round(200.0 + 1800.0 * ContactFile.Seeded(b.Hash, 1));
                _problems.Add(where + ": " + (c.Has("price") ? "price '" + c.Get("price") + "' is not a number" : "no price")
                              + ", so " + b.Price.ToString("F0", CultureInfo.InvariantCulture) + " is used.");
            }

            if (c.Has("term-decades") && ContactFile.TryNumber(c.Get("term-decades"), out v) && v > 0.0) b.TermDecades = v;
            else
            {
                b.TermDecades = Math.Round(1.0 + 2.0 * ContactFile.Seeded(b.Hash, 2));
                _problems.Add(where + ": " + (c.Has("term-decades") ? "term-decades '" + c.Get("term-decades") + "' is not above zero" : "no term-decades")
                              + ", so " + b.TermDecades.ToString("F0", CultureInfo.InvariantCulture) + " is used.");
            }

            foreach (string p in c.All("promo")) b.Promo.Add(p);
            if (b.Promo.Count == 0) { b.Promo.Add(FallbackPromo); _problems.Add(where + ": no promo, so a standard line is used."); }
            foreach (string p in b.Promo) ContactLoader.CheckPlaceholders(p, PromoPlaceholders, where, _problems);
            return b;
        }
    }
}
