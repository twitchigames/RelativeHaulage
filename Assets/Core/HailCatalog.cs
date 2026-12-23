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

    public enum HailMatchKind { StandingBelow, StandingAbove, SpeedAbove, WarZone, Years }

    /// <summary>One "match:" line. Value is a standing in per cent, a speed in km/s, or the first year of a span of years.</summary>
    public struct HailMatch
    {
        public HailMatchKind Kind;
        public double Value;
        /// <summary>For Years: the year the span ends. The end itself is not part of it, so 110-150 and 150-200 never overlap.</summary>
        public double Until;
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
        public readonly List<SenderFilter> From = new List<SenderFilter>();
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
            foreach (KeyValuePair<string, ContactFile> kv in ContactLoader.Read(files, KnownKeys, true, cat._problems))
                cat._hails.Add(cat.Build(kv.Key, kv.Value));
            foreach (HailDef h in cat._hails)
                if (h.Sendable && h.RangeLy > cat.MaxRangeLy) cat.MaxRangeLy = h.RangeLy;
            return cat;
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

            h.From.AddRange(ContactLoader.ReadFrom(c, where, _problems));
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
            foreach (string t in h.Text) ContactLoader.CheckPlaceholders(t, Placeholders, where, _problems);
            return h;
        }

        private void ReadMatches(HailDef h, ContactFile c, string where)
        {
            foreach (string line in c.All("match"))
            {
                string[] w = line.ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                double v, until;
                if (w.Length == 1 && w[0] == "war-zone")
                    h.Matches.Add(new HailMatch { Kind = HailMatchKind.WarZone });
                else if (w.Length == 3 && w[0] == "standing" && (w[1] == "below" || w[1] == "above") && ContactFile.TryPercent(w[2], out v))
                    h.Matches.Add(new HailMatch { Kind = w[1] == "below" ? HailMatchKind.StandingBelow : HailMatchKind.StandingAbove, Value = v });
                else if (w.Length == 4 && w[0] == "speed" && w[1] == "above" && w[3] == "km/s" && ContactFile.TryNumber(w[2], out v))
                    h.Matches.Add(new HailMatch { Kind = HailMatchKind.SpeedAbove, Value = v });
                else if (w.Length >= 2 && w[0] == "years" && ContactFile.TryYears(string.Join("", w, 1, w.Length - 1), out v, out until))
                    h.Matches.Add(new HailMatch { Kind = HailMatchKind.Years, Value = v, Until = until });
                else
                    _problems.Add(where + ": match '" + line + "' is not understood (ignored). Use standing below/above N%, speed above N km/s, years N-M, or war-zone.");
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
