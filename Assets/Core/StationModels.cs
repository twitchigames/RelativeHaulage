using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace RelativisticTrader.Core
{
    /// <summary>
    /// The model files for one kind of station in one faction's folder, most detailed first. It is only a list of paths: the
    /// game decides how to load them.
    /// </summary>
    public sealed class StationModel
    {
        /// <summary>The faction folder the files came from.</summary>
        public readonly string Folder;
        /// <summary>The kind the files are for, which is not always the kind that was asked for.</summary>
        public readonly string Kind;
        /// <summary>One path for each level of detail that exists, LOD0 first. A design is one path, from which every level is made.</summary>
        public readonly string[] Paths;
        /// <summary>True when the files belong to a different faction from the one that asked.</summary>
        public readonly bool Borrowed;
        /// <summary>True when the files are the trade model standing in for the kind that was asked for.</summary>
        public readonly bool Substituted;

        /// <summary>True when this is a design from the designer, not a model file for each level.</summary>
        public bool IsDesign { get { return StationModelCatalogue.IsDesign(Paths[0]); } }

        public StationModel(string folder, string kind, string[] paths, bool borrowed, bool substituted)
        {
            Folder = folder;
            Kind = kind;
            Paths = paths;
            Borrowed = borrowed;
            Substituted = substituted;
        }
    }

    /// <summary>
    /// The station models in the game, found by faction folder and kind of station. The files sit in Stations/&lt;folder&gt;/ and
    /// are named for the economy they belong to, with a level of detail on the end: habitat_LOD0.glb is the most detailed
    /// habitat, habitat_LOD1.glb the next. A name with no _LOD is a single level. The folder is named for the star the faction
    /// spawns from. Mods can add folders and files under Mods/&lt;mod&gt;/Stations/, and a file for the same folder, kind and level
    /// replaces the earlier one. The player's own folder is read last, in the same way.
    ///
    /// A design from the designer, trade.design, is a whole station: it stands in for every level of the same folder and kind.
    /// The files it replaces are kept, so that the game can go back to them with DropDesign if the design turns out damaged.
    ///
    /// A model for a kind is found in this order: the faction's own file for the kind, the faction's trade model, then the
    /// same two from another faction's folder. A faction with no folder borrows, and so does one whose folder has neither.
    /// Which faction is borrowed from is picked from the seed, so it is the same every game. A folder whose Names file says
    /// "exclusive: true" is never borrowed from. If nothing is found the game keeps the wireframe icon.
    /// No Unity code, so it can be tested.
    /// </summary>
    public sealed class StationModelCatalogue
    {
        /// <summary>The file types the game can load, best first. When one level has more than one, the first is used.</summary>
        public static readonly string[] Extensions = { FactionFolder.DesignExtension, ".glb", ".gltf", ".obj" };

        /// <summary>The level of a design, which holds every level of detail. It comes before all others.</summary>
        public const int EveryLevel = -1;

        /// <summary>The kind whose model stands in for any kind that has none.</summary>
        public const string FallbackKind = "trade";

        private const int BorrowSalt = 7001;

        private readonly Dictionary<string, Dictionary<string, SortedDictionary<int, string>>> _folders =
            new Dictionary<string, Dictionary<string, SortedDictionary<int, string>>>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _exclusive = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string[] _borrowable;

        /// <summary>The faction folders that have at least one model, in name order.</summary>
        public IList<string> Folders
        {
            get
            {
                var list = new List<string>(_folders.Keys);
                list.Sort(StringComparer.OrdinalIgnoreCase);
                return list;
            }
        }

        public bool HasFolder(string folder) { return folder != null && _folders.ContainsKey(folder); }

        public bool IsExclusive(string folder) { return folder != null && _exclusive.Contains(folder); }

        // ---- Names ----

        /// <summary>The position of a file extension in <see cref="Extensions"/>, or -1 if the game cannot load it.</summary>
        public static int ExtensionRank(string extension)
        {
            if (extension == null) return -1;
            for (int i = 0; i < Extensions.Length; i++)
                if (string.Equals(Extensions[i], extension, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        /// <summary>
        /// Reads a model file's name: "habitat_LOD1.glb" is kind "habitat", level 1, and "trade.obj" is kind "trade", level 0.
        /// "trade.design" is kind "trade" at every level, so a design has no _LOD. Returns false for a file type the game cannot
        /// load or a level that is not a number.
        /// </summary>
        public static bool TryParseName(string fileName, out string kind, out int lod)
        {
            kind = null;
            lod = 0;
            if (string.IsNullOrEmpty(fileName)) return false;
            if (ExtensionRank(Path.GetExtension(fileName)) < 0) return false;

            string stem = Path.GetFileNameWithoutExtension(fileName);
            int cut = stem.LastIndexOf("_lod", StringComparison.OrdinalIgnoreCase);
            if (cut >= 0)
            {
                int level;
                string digits = stem.Substring(cut + 4);
                if (digits.Length == 0 || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out level)) return false;
                lod = level;
                stem = stem.Substring(0, cut);
            }
            if (IsDesign(fileName))
            {
                if (cut >= 0) return false;
                lod = EveryLevel;
            }
            kind = stem.Trim().ToLowerInvariant();
            return kind.Length > 0;
        }

        public static bool IsDesign(string path)
        {
            return string.Equals(Path.GetExtension(path), FactionFolder.DesignExtension, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Whether a Names file says "exclusive: true" (or yes, or 1), outside a comment.</summary>
        public static bool ReadExclusive(string text)
        {
            if (text == null) return false;
            string[] lines = text.TrimStart('\uFEFF').Replace("\r", "").Split('\n');
            bool exclusive = false;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                if (line.Substring(0, colon).Trim().ToLowerInvariant() != "exclusive") continue;
                string value = line.Substring(colon + 1).Trim().ToLowerInvariant();
                exclusive = value == "true" || value == "yes" || value == "1";
            }
            return exclusive;
        }

        // ---- Building ----

        /// <summary>
        /// Adds one level of a kind's model to a folder, replacing any earlier file for the same folder, kind and level. A model
        /// file also replaces an earlier design.
        /// </summary>
        public void Add(string folder, string kind, int lod, string path)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(kind) || path == null) return;
            kind = kind.Trim().ToLowerInvariant();
            Dictionary<string, SortedDictionary<int, string>> kinds;
            if (!_folders.TryGetValue(folder, out kinds))
            {
                kinds = new Dictionary<string, SortedDictionary<int, string>>();
                _folders[folder] = kinds;
            }
            SortedDictionary<int, string> levels;
            if (!kinds.TryGetValue(kind, out levels))
            {
                levels = new SortedDictionary<int, string>();
                kinds[kind] = levels;
            }
            levels.Remove(EveryLevel);
            levels[lod] = path;
            _borrowable = null;
        }

        /// <summary>
        /// Takes a damaged design out, so that the next TryResolve finds what would be there without it. The folder stays, so
        /// nobody else borrows from another faction because of it.
        /// </summary>
        public void DropDesign(StationModel model)
        {
            Dictionary<string, SortedDictionary<int, string>> kinds;
            SortedDictionary<int, string> levels;
            if (_folders.TryGetValue(model.Folder, out kinds) && kinds.TryGetValue(model.Kind, out levels)) levels.Remove(EveryLevel);
        }

        /// <summary>Marks a folder as one that other factions must not borrow from, or clears the mark.</summary>
        public void SetExclusive(string folder, bool exclusive)
        {
            if (string.IsNullOrEmpty(folder)) return;
            if (exclusive) _exclusive.Add(folder); else _exclusive.Remove(folder);
            _borrowable = null;
        }

        /// <summary>
        /// Reads the models from a root folder (its Stations and Names folders), then from each folder inside its Mods folder in
        /// name order, so a mod can replace or add to what came before. With more roots, each one is read after the one before in
        /// the same way. A missing folder is not an error.
        /// </summary>
        public static StationModelCatalogue LoadFolder(params string[] roots)
        {
            var catalogue = new StationModelCatalogue();
            foreach (string root in roots) catalogue.ReadRootAndMods(root);
            return catalogue;
        }

        private void ReadRootAndMods(string root)
        {
            ReadRoot(root);
            string mods = Path.Combine(root, "Mods");
            if (!Directory.Exists(mods)) return;
            string[] dirs = Directory.GetDirectories(mods);
            Array.Sort(dirs, StringComparer.Ordinal);
            foreach (string dir in dirs) ReadRoot(dir);
        }

        private void ReadRoot(string dir)
        {
            string stations = Path.Combine(dir, "Stations");
            if (Directory.Exists(stations))
            {
                string[] folders = Directory.GetDirectories(stations);
                Array.Sort(folders, StringComparer.Ordinal);
                foreach (string folder in folders) ReadFolder(folder);
            }

            string names = Path.Combine(dir, "Names");
            if (Directory.Exists(names))
            {
                string[] files = Directory.GetFiles(names, "*.txt");
                Array.Sort(files, StringComparer.Ordinal);
                foreach (string file in files) SetExclusive(Path.GetFileNameWithoutExtension(file), ReadExclusive(File.ReadAllText(file)));
            }
        }

        private void ReadFolder(string dir)
        {
            string folderName = Path.GetFileName(dir);
            var found = new List<KeyValuePair<int, string>>();
            foreach (string file in Directory.GetFiles(dir))
            {
                string kind;
                int lod;
                if (!TryParseName(Path.GetFileName(file), out kind, out lod)) continue;
                found.Add(new KeyValuePair<int, string>(ExtensionRank(Path.GetExtension(file)), file));
            }
            // Add the least wanted file type first, so that the best one for a level is the one that stays.
            found.Sort((a, b) => a.Key != b.Key ? b.Key.CompareTo(a.Key) : string.CompareOrdinal(a.Value, b.Value));
            foreach (KeyValuePair<int, string> f in found)
            {
                string kind;
                int lod;
                TryParseName(Path.GetFileName(f.Value), out kind, out lod);
                Add(folderName, kind, lod, f.Value);
            }
        }

        // ---- Finding ----

        /// <summary>The folders another faction may borrow from: every folder that has models and is not exclusive, in name order.</summary>
        private string[] Borrowable()
        {
            if (_borrowable == null)
            {
                var list = new List<string>();
                foreach (string folder in _folders.Keys)
                    if (!_exclusive.Contains(folder)) list.Add(folder);
                list.Sort(StringComparer.OrdinalIgnoreCase);
                _borrowable = list.ToArray();
            }
            return _borrowable;
        }

        private bool TryIn(string folder, string kind, string askedFolder, string askedKind, out StationModel model)
        {
            model = null;
            Dictionary<string, SortedDictionary<int, string>> kinds;
            SortedDictionary<int, string> levels;
            if (folder == null || !_folders.TryGetValue(folder, out kinds) || !kinds.TryGetValue(kind, out levels) || levels.Count == 0) return false;
            var paths = new string[levels.Count];
            levels.Values.CopyTo(paths, 0);
            if (levels.ContainsKey(EveryLevel)) paths = new[] { levels[EveryLevel] };
            bool borrowed = askedFolder == null || !string.Equals(folder, askedFolder, StringComparison.OrdinalIgnoreCase);
            model = new StationModel(folder, kind, paths, borrowed, kind != askedKind);
            return true;
        }

        /// <summary>
        /// Finds the model for a kind of station of a faction. folder is the faction's own folder, or null if it has none.
        /// borrowKey picks which faction is borrowed from (use the faction's index), the same one every time.
        /// Returns false if there is nothing to show, so the caller keeps the wireframe icon.
        /// </summary>
        public bool TryResolve(string folder, string kind, int borrowKey, out StationModel model)
        {
            string asked = (kind ?? "").Trim().ToLowerInvariant();
            if (TryIn(folder, asked, folder, asked, out model)) return true;
            if (TryIn(folder, FallbackKind, folder, asked, out model)) return true;

            string[] pool = Borrowable();
            var others = new List<string>(pool.Length);
            foreach (string candidate in pool)
                if (folder == null || !string.Equals(candidate, folder, StringComparison.OrdinalIgnoreCase)) others.Add(candidate);
            if (others.Count == 0) return false;

            int start = Math.Min(others.Count - 1, (int)(Market.Unit(borrowKey, BorrowSalt) * others.Count));
            for (int i = 0; i < others.Count; i++)
            {
                string from = others[(start + i) % others.Count];
                if (TryIn(from, asked, folder, asked, out model)) return true;
                if (TryIn(from, FallbackKind, folder, asked, out model)) return true;
            }
            model = null;
            return false;
        }
    }
}
