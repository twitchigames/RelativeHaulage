using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RelativisticTrader.Core
{
    /// <summary>What a player decides about a faction, besides its designs.</summary>
    public sealed class FactionDetails
    {
        public readonly string Name;
        /// <summary>A colour as #rrggbb.</summary>
        public readonly string Colour;
        /// <summary>The star the faction comes from, spelled as in the star catalogue. It names the folder of its stations.</summary>
        public readonly string HomeStar;

        public FactionDetails(string name, string colour, string homeStar)
        {
            Name = name;
            Colour = colour;
            HomeStar = homeStar;
        }
    }

    /// <summary>
    /// The folder of a faction that a player made, and the rules for what may be in it. It is laid out like any other mod, so that
    /// it can be shared by copying it:
    ///   Mods/&lt;faction&gt;/Factions/&lt;faction&gt;.txt                its name, colour and home star
    ///   Mods/&lt;faction&gt;/Stations/&lt;home star&gt;/trade.design     one design for each kind of station
    ///   Mods/&lt;faction&gt;/Ships/&lt;home star&gt;/ship.design         its ship
    ///   Mods/&lt;faction&gt;/Decals/logo.png                         its own pictures, see DecalPictureFile
    /// The station folder is the one StationModelCatalogue looks in. This class only knows names, paths and rules. Reading and
    /// writing the files is done elsewhere. No Unity code, so it can be tested.
    /// </summary>
    public sealed class FactionFolder
    {
        public const string ModsFolder = "Mods";
        public const string FactionsFolder = "Factions";
        public const string StationsFolder = "Stations";
        public const string ShipsFolder = "Ships";
        public const string DecalsFolder = "Decals";
        public const string DetailsExtension = ".txt";
        public const string DesignExtension = ".design";

        /// <summary>The use of the design that is the faction's ship. Every other use is a kind of station.</summary>
        public const string ShipUse = "ship";
        /// <summary>A shipyard has this kind even if no economy file gives it one (see Market.EconomyOf).</summary>
        public const string ShipyardUse = "shipyard";

        /// <summary>The version of the design file that this game writes, and the newest one it can read.</summary>
        public const int DesignVersion = 1;
        private const string StationKind = "station";
        private const string ShipKind = "ship";

        private const int LongestName = 64;
        // Names that Windows keeps for itself. A folder called "Con" cannot be made there.
        private static readonly HashSet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "con", "prn", "aux", "nul", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
            "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9"
        };

        public readonly FactionDetails Details;
        /// <summary>The full path of the faction's own folder.</summary>
        public readonly string Path;
        /// <summary>Where the name, colour and home star are kept.</summary>
        public readonly string DetailsPath;

        private FactionFolder(string path, string detailsPath, FactionDetails details)
        {
            Path = path;
            DetailsPath = detailsPath;
            Details = details;
        }

        // ---- Names ----

        /// <summary>
        /// Whether every computer accepts a name for a file or folder, and it cannot point to another folder. Letters of any
        /// language are fine, because some stars have them (Bélénos), and so are the ' and . of Barnard's Star and 82 G. Eri.
        /// </summary>
        public static bool IsSafeName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > LongestName) return false;
            if (!char.IsLetterOrDigit(name[0])) return false;
            char last = name[name.Length - 1];
            if (last == ' ' || last == '.') return false;   // Windows drops these, and then the name is a different one
            foreach (char c in name)
                if (!char.IsLetterOrDigit(c) && " '._-".IndexOf(c) < 0) return false;
            return !Reserved.Contains(name.Split('.')[0].TrimEnd(' '));
        }

        /// <summary>Whether a design can be used for this: the ship, the shipyard, or a kind of station that has an economy.</summary>
        public static bool IsUse(string use)
        {
            return use == ShipUse || IsStationUse(use);
        }

        private static bool IsStationUse(string use)
        {
            // The loader finds a file by its name in small letters, so any other spelling would never be found again.
            return IsSafeName(use) && use == use.ToLowerInvariant() && (use == ShipyardUse || GoodsCatalog.EconomyIndex(use) >= 0);
        }

        // ---- Opening ----

        /// <summary>
        /// The folder for a new faction, or for saving one again. root is a folder that the game may write to. stars is used to
        /// check the home star and to take over its spelling. Returns false, with a problem to show to the player, if a detail
        /// is wrong. Nothing is written.
        /// </summary>
        public static bool TryCreate(string root, FactionDetails details, StarCatalogue stars, out FactionFolder folder, out string problem)
        {
            folder = null;
            problem = null;
            string name = (details.Name ?? "").Trim();
            int star;
            if (!IsSafeName(name))
                problem = "The faction needs a name of at most " + LongestName + " letters, numbers and spaces.";
            else if (!IsColour(details.Colour))
                problem = "The faction needs a colour like #e9b13c.";
            else if (!stars.TryFindByName((details.HomeStar ?? "").Trim(), out star))
                problem = "There is no star called '" + details.HomeStar + "'.";
            else if (!IsSafeName(stars[star].Name))
                problem = "The name of the star " + stars[star].Name + " cannot be used for a folder.";
            else
            {
                string path = System.IO.Path.Combine(root, ModsFolder, name);
                string detailsPath = System.IO.Path.Combine(path, FactionsFolder, name + DetailsExtension);
                folder = new FactionFolder(path, detailsPath, new FactionDetails(name, details.Colour.ToLowerInvariant(), stars[star].Name));
            }
            return folder != null;
        }

        /// <summary>
        /// The factions that were saved under a root folder, in name order. A damaged one is left out, and what is wrong with it
        /// is added to problems. A mod without a Factions folder is not a faction, and is passed over.
        /// </summary>
        public static List<FactionFolder> FindAll(string root, IList<string> problems)
        {
            var found = new List<FactionFolder>();
            string mods = System.IO.Path.Combine(root, ModsFolder);
            if (!Directory.Exists(mods)) return found;
            string[] dirs = Directory.GetDirectories(mods);
            Array.Sort(dirs, StringComparer.Ordinal);
            foreach (string dir in dirs)
            {
                string factions = System.IO.Path.Combine(dir, FactionsFolder);
                if (!Directory.Exists(factions)) continue;
                string[] files = Directory.GetFiles(factions, "*" + DetailsExtension);
                Array.Sort(files, StringComparer.Ordinal);
                foreach (string file in files)
                {
                    FactionDetails details;
                    string problem;
                    if (TryReadDetails(File.ReadAllText(file), out details, out problem)) found.Add(new FactionFolder(dir, file, details));
                    else problems.Add(file + ": " + problem);
                }
            }
            return found;
        }

        // ---- Paths ----

        /// <summary>Whether a faction with this name was saved before, so that the player can be asked before it is changed.</summary>
        public bool Exists { get { return File.Exists(DetailsPath); } }

        /// <summary>Where the design for a use is kept. Throws for a use that <see cref="IsUse"/> does not know.</summary>
        public string DesignPath(string use)
        {
            if (!IsUse(use)) throw new ArgumentException("A faction has no place for a design used as '" + use + "'.");
            return System.IO.Path.Combine(HomeFolder(use == ShipUse ? ShipsFolder : StationsFolder, Details.HomeStar), use + DesignExtension);
        }

        /// <summary>The folder for one star inside the Stations or Ships folder.</summary>
        public string HomeFolder(string stationsOrShips, string homeStar)
        {
            return System.IO.Path.Combine(Path, stationsOrShips, homeStar);
        }

        /// <summary>Where the faction's own pictures are kept.</summary>
        public string DecalsPath { get { return System.IO.Path.Combine(Path, DecalsFolder); } }

        /// <summary>The same for a faction that may not be saved yet, or null if it cannot have this name.</summary>
        public static string DecalsPathFor(string root, string faction)
        {
            string name = (faction ?? "").Trim();
            return IsSafeName(name) ? System.IO.Path.Combine(root, ModsFolder, name, DecalsFolder) : null;
        }

        /// <summary>The folder with the pictures for a design, from the path of the design file: two folders up, and there in Decals.</summary>
        public static string DecalsPathOfDesign(string designPath)
        {
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(designPath), "..", "..", DecalsFolder));
        }

        /// <summary>The uses that this faction has a design file for, the kinds of station first.</summary>
        public List<string> SavedUses()
        {
            var uses = new List<string>();
            foreach (EconomyDef economy in GoodsCatalog.Economies) uses.Add(economy.Id);
            if (!uses.Contains(ShipyardUse)) uses.Add(ShipyardUse);
            uses.Add(ShipUse);
            uses.RemoveAll(use => !IsUse(use) || !File.Exists(DesignPath(use)));
            return uses;
        }

        // ---- The details file ----

        /// <summary>The text of the details file, in the same "key: value" form as the game's goods and economies.</summary>
        public string DetailsText()
        {
            var text = new StringBuilder();
            text.Append("# A faction made in the designer.\n");
            text.Append("# home is the star it comes from. Its stations are in Stations/<home>.\n");
            text.Append("name: ").Append(Details.Name).Append('\n');
            text.Append("colour: ").Append(Details.Colour).Append('\n');
            text.Append("home: ").Append(Details.HomeStar).Append('\n');
            return text.ToString();
        }

        /// <summary>
        /// Reads a details file. Keys it does not know are passed over, so that a newer game can add some. Returns false if one
        /// is missing or wrong. The home star is only checked as a name, because it becomes part of a path.
        /// </summary>
        public static bool TryReadDetails(string text, out FactionDetails details, out string problem)
        {
            string name = "", colour = "", home = "";
            foreach (string raw in (text ?? "").TrimStart('\uFEFF').Split('\n'))
            {
                string line = raw.Trim();
                int colon = line.IndexOf(':');
                if (colon <= 0 || line[0] == '#') continue;
                string value = line.Substring(colon + 1).Trim();
                switch (line.Substring(0, colon).Trim().ToLowerInvariant())
                {
                    case "name": name = value; break;
                    case "colour": colour = value; break;
                    case "home": home = value; break;
                }
            }
            problem = name.Length == 0 ? "The name is missing."
                : !IsColour(colour) ? "The colour is missing or is not like #e9b13c."
                : !IsSafeName(home) ? "The home star is missing or cannot be used for a folder."
                : null;
            details = problem == null ? new FactionDetails(name, colour.ToLowerInvariant(), home) : null;
            return problem == null;
        }

        private static bool IsColour(string colour)
        {
            if (colour == null || colour.Length != 7 || colour[0] != '#') return false;
            for (int i = 1; i < colour.Length; i++)
                if (!Uri.IsHexDigit(colour[i])) return false;
            return true;
        }

        // ---- The design file ----

        /// <summary>
        /// Checks the outside of a design file that Json has read: its version, that it has parts, and that a ship is used as a
        /// ship. Returns what is wrong, to show to the player, or null. The parts themselves are checked by whoever builds them.
        /// </summary>
        public static string ProblemWithDesign(object design, string use)
        {
            var named = design as IDictionary<string, object>;
            if (named == null) return "This is not a design.";
            object version, kind, parts;
            named.TryGetValue("version", out version);
            named.TryGetValue("kind", out kind);
            named.TryGetValue("parts", out parts);
            if (!(version is double) || (double)version < 1.0) return "This is not a design.";
            if ((double)version > DesignVersion) return "This design was made with a newer version of the game.";
            var list = parts as IList<object>;
            if (list == null || list.Count == 0) return "This design has no parts.";
            string wanted = use == ShipUse ? ShipKind : StationKind;
            if (!wanted.Equals(kind)) return "This design is not a " + wanted + ", so it cannot be used as " + use + ".";
            return null;
        }
    }
}
