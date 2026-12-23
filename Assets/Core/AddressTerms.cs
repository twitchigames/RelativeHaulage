using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// What a faction's people call the player, by standing, read from the band lines of Factions/default.txt, the default
    /// faction (Docs/ContactFiles.md). These are never shown as a rank: they only turn up through the {you} placeholder in
    /// what the faction's people say. Once factions have files of their own, a faction's own band lines will replace these.
    /// </summary>
    public sealed class AddressTerms
    {
        public const string Folder = "Factions";
        public const string DefaultId = "default";

        /// <summary>The term used when no file gives one.</summary>
        public const string FallbackTerm = "captain";

        private struct Band { public double From; public List<string> Terms; }

        private readonly List<Band> _bands = new List<Band>();   // lowest first

        public int BandCount { get { return _bands.Count; } }

        /// <summary>Reads the default terms from the base game, then any mod's default file in name order, the last one winning.</summary>
        public static AddressTerms LoadFolder(string root, List<string> problems)
        {
            AddressTerms terms = new AddressTerms();
            foreach (KeyValuePair<string, string> f in ContactFile.ReadBaseAndMods(root, Folder))
            {
                ContactFile c = ContactFile.Parse(f.Value, f.Key, problems);
                string id = c.Get("id").ToLowerInvariant();
                if (id.Length == 0) id = c.FileId;
                if (id != DefaultId) continue;   // other faction files wait until factions are read from files
                terms = Parse(c, problems);
            }
            return terms;
        }

        /// <summary>Builds the terms from one file. A bad band line is reported and left out; the other bands still work.</summary>
        public static AddressTerms Parse(ContactFile c, List<string> problems)
        {
            var t = new AddressTerms();
            foreach (string line in c.All("band"))
            {
                string s = line.Trim();
                int space = s.IndexOf(' ');
                double from;
                if (space <= 0 || !ContactFile.TryPercent(s.Substring(0, space), out from))
                {
                    problems.Add(c.Path + ": band should be a standing then a term, such as \"75% friend\" (ignored): " + line);
                    continue;
                }
                string term = s.Substring(space + 1).Trim();
                if (term.Length == 0) { problems.Add(c.Path + ": band '" + line + "' has no term (ignored)."); continue; }
                t.Add(FactionRelations.Clamp(from), term);
            }
            return t;
        }

        /// <summary>Adds a term from a standing upwards. Several terms at one standing are picked between.</summary>
        public void Add(double fromStanding, string term)
        {
            for (int i = 0; i < _bands.Count; i++)
            {
                if (_bands[i].From == fromStanding) { _bands[i].Terms.Add(term); return; }
                if (_bands[i].From > fromStanding)
                {
                    _bands.Insert(i, new Band { From = fromStanding, Terms = new List<string> { term } });
                    return;
                }
            }
            _bands.Add(new Band { From = fromStanding, Terms = new List<string> { term } });
        }

        /// <summary>
        /// What the faction calls the player at a standing: the highest band at or below it, one term picked by the seed, with
        /// {faction} filled in. Below the lowest band the lowest is used. With no bands at all, "captain".
        /// </summary>
        public string For(double standing, uint seed, string factionName)
        {
            if (_bands.Count == 0) return FallbackTerm;
            double s = FactionRelations.Clamp(standing);
            Band pick = _bands[0];
            foreach (Band b in _bands) if (b.From <= s) pick = b;
            string term = pick.Terms[(int)(Market.Hash(seed) % (uint)pick.Terms.Count)];
            return term.Replace("{faction}", string.IsNullOrEmpty(factionName) ? "the alliance" : factionName);
        }
    }
}
