using System;
using System.Collections.Generic;
using System.Globalization;

namespace RelativisticTrader.Core
{
    /// <summary>What picking a comms line does. The game builds these in; a file picks one and sets its words and numbers.</summary>
    public enum CommsAction
    {
        /// <summary>Send a request and show the file's reply text when the answer arrives.</summary>
        Reply,
        /// <summary>The station info request: who and what the station is.</summary>
        StationInfo,
        /// <summary>The current prices request.</summary>
        Prices,
        /// <summary>The trade screens.</summary>
        Trade,
        /// <summary>The landing permission request.</summary>
        Docking,
        /// <summary>Ask for the station's designer, which opens over the flight when the answer arrives.</summary>
        Designer,
        /// <summary>Open a menu that other comms lines put themselves in.</summary>
        Submenu
    }

    /// <summary>One line of the comms menu, as read from its file, with every missing or bad value already filled in.</summary>
    public sealed class CommsDef
    {
        public string Id = "";
        public string Name = "";
        public readonly List<SenderFilter> From = new List<SenderFilter>();
        /// <summary>"root", or the id of a submenu line.</summary>
        public string Menu = CommsCatalog.RootMenu;
        /// <summary>Its place in its menu, from 1, which is also its number key.</summary>
        public int Order;
        public CommsAction Action = CommsAction.Reply;
        public double Charge;
        public bool NeedsRange;
        /// <summary>The least standing, in per cent, with the station's faction before the line shows.</summary>
        public double NeedsStanding;
        public readonly List<string> Reply = new List<string>();
        /// <summary>For trade: what the station says when it cannot fill an order, by reason. Text can use {good}.</summary>
        public readonly Dictionary<string, string> Refuse = new Dictionary<string, string>();
    }

    /// <summary>
    /// The comms menu, read from the Comms folders of the base game and the mods (Docs/ContactFiles.md). Each file is one line.
    /// Nothing is dropped: a missing or bad value is reported and filled in. If no comms file can be read at all, the built-in
    /// menu (the same as the base game's files) is used, so comms always works.
    /// </summary>
    public sealed class CommsCatalog
    {
        public const string Folder = "Comms";
        public const string RootMenu = "root";
        /// <summary>A menu holds at most nine lines, one per number key.</summary>
        public const int MaxPerMenu = 9;

        /// <summary>The reasons a trade can be refused, as the refuse- keys write them.</summary>
        public static readonly string[] RefuseReasons = { "not-sold", "no-stock", "over-limit", "not-bought", "no-room" };

        /// <summary>What a station says for each reason when no file says otherwise.</summary>
        public static readonly Dictionary<string, string> DefaultRefuse = new Dictionary<string, string>
        {
            { "not-sold", "The station does not sell {good}." },
            { "no-stock", "The station does not have that much {good}." },
            { "over-limit", "The price rose above your limit." },
            { "not-bought", "The station does not buy {good}." },
            { "no-room", "The station has no room for that much {good}." },
        };

        public static readonly string[] Placeholders = { "from", "star", "faction", "you" };
        private static readonly string[] ActionNames = { "reply", "station-info", "prices", "trade", "docking", "designer", "submenu" };

        private static readonly string[] KnownKeys =
        {
            "id", "name", "parent", "from", "menu", "order", "action", "charge", "needs-range", "needs-standing", "reply",
            "refuse-not-sold", "refuse-no-stock", "refuse-over-limit", "refuse-not-bought", "refuse-no-room"
        };

        private readonly List<CommsDef> _all = new List<CommsDef>();
        private readonly List<string> _problems = new List<string>();

        /// <summary>Every line, in order of menu and then order.</summary>
        public IList<CommsDef> All { get { return _all; } }
        public IList<string> Problems { get { return _problems; } }

        /// <summary>True when no file could be read and the built-in menu is in use.</summary>
        public bool IsBuiltIn { get; private set; }

        public CommsDef Find(string id)
        {
            foreach (CommsDef d in _all) if (d.Id == id) return d;
            return null;
        }

        /// <summary>The lines of one menu, in order.</summary>
        public List<CommsDef> Menu(string menuId)
        {
            var list = new List<CommsDef>();
            foreach (CommsDef d in _all) if (d.Menu == menuId) list.Add(d);
            return list;
        }

        /// <summary>The first line with an action, or null. Used to find a station's trade line, for its refusal words.</summary>
        public CommsDef FirstWith(CommsAction action)
        {
            foreach (CommsDef d in _all) if (d.Action == action) return d;
            return null;
        }

        public static CommsCatalog LoadFolder(string root)
        {
            return Load(ContactFile.ReadBaseAndMods(root, Folder));
        }

        public static CommsCatalog Load(IList<KeyValuePair<string, string>> files)
        {
            if (files == null || files.Count == 0)
            {
                CommsCatalog b = BuiltIn();
                b._problems.Add("No comms files were found, so the built-in comms menu is used.");
                return b;
            }
            var cat = new CommsCatalog();
            foreach (KeyValuePair<string, ContactFile> kv in ContactLoader.Read(files, KnownKeys, true, cat._problems))
                cat._all.Add(cat.Build(kv.Key, kv.Value));
            cat.Arrange();
            return cat;
        }

        /// <summary>The base game's comms menu, built in, for when no comms file can be read.</summary>
        public static CommsCatalog BuiltIn()
        {
            var cat = new CommsCatalog { IsBuiltIn = true };
            cat._all.Add(new CommsDef { Id = "docking-permission", Name = "Landing permission", Order = 1, Action = CommsAction.Docking });
            cat._all[0].Reply.Add("Docking is not available yet.");
            cat._all.Add(new CommsDef { Id = "current-prices", Name = "Current prices", Order = 2, Action = CommsAction.Prices, Charge = 5.0 });
            var trade = new CommsDef { Id = "trade", Name = "Trade", Order = 3, Action = CommsAction.Trade, NeedsRange = true };
            foreach (KeyValuePair<string, string> kv in DefaultRefuse) trade.Refuse[kv.Key] = kv.Value;
            cat._all.Add(trade);
            cat._all.Add(new CommsDef { Id = "people-and-services", Name = "People and services", Order = 4, Action = CommsAction.Submenu });
            cat._all.Add(new CommsDef { Id = "station-info", Name = "Station info", Menu = "people-and-services", Order = 1, Action = CommsAction.StationInfo });
            var designer = new CommsDef { Id = "shipyard-designer", Name = "Shipyard designer", Menu = "people-and-services", Order = 2, Action = CommsAction.Designer, NeedsRange = true };
            designer.From.Add(new SenderFilter { Economy = "shipyard" });
            designer.Reply.Add("The designer is open to you.");
            cat._all.Add(designer);
            return cat;
        }

        private CommsDef Build(string id, ContactFile c)
        {
            var d = new CommsDef { Id = id };
            string where = c.Path + " (" + id + ")";

            d.Name = c.Get("name");
            if (d.Name.Length == 0) { d.Name = id; _problems.Add(where + ": no name, so the id is used."); }
            d.From.AddRange(ContactLoader.ReadFrom(c, where, _problems));

            string menu = c.Get("menu").Trim().ToLowerInvariant();
            d.Menu = menu.Length > 0 ? menu : RootMenu;

            string action = c.Get("action").Trim().ToLowerInvariant();
            int ai = Array.IndexOf(ActionNames, action);
            if (ai >= 0) d.Action = (CommsAction)ai;
            else if (action.Length > 0) _problems.Add(where + ": unknown action '" + action + "', so reply is used.");

            double v;
            if (c.Has("order"))
            {
                if (ContactFile.TryNumber(c.Get("order"), out v) && v >= 1.0 && v == Math.Floor(v)) d.Order = (int)v;
                else _problems.Add(where + ": order '" + c.Get("order") + "' is not a whole number from 1, so it goes after the others.");
            }
            if (c.Has("charge"))
            {
                if (ContactFile.TryNumber(c.Get("charge"), out v) && v >= 0.0) d.Charge = v;
                else _problems.Add(where + ": charge '" + c.Get("charge") + "' is not a number, so 0 is used.");
            }
            string range = c.Get("needs-range").Trim().ToLowerInvariant();
            if (range == "true") d.NeedsRange = true;
            else if (range.Length > 0 && range != "false") _problems.Add(where + ": needs-range '" + range + "' is not true or false, so false is used.");
            if (c.Has("needs-standing"))
            {
                if (ContactFile.TryPercent(c.Get("needs-standing"), out v)) d.NeedsStanding = FactionRelations.Clamp(v);
                else _problems.Add(where + ": needs-standing '" + c.Get("needs-standing") + "' is not a percentage, so 0% is used.");
            }

            foreach (string r in c.All("reply")) d.Reply.Add(r);
            if ((d.Action == CommsAction.Reply || d.Action == CommsAction.Docking || d.Action == CommsAction.Designer) && d.Reply.Count == 0)
            {
                d.Reply.Add(d.Action == CommsAction.Docking ? "Docking is not available yet."
                          : d.Action == CommsAction.Designer ? "The designer is open to you." : "This is {from}. We hear you.");
                _problems.Add(where + ": no reply, so a standard one is used.");
            }
            foreach (string reason in RefuseReasons)
            {
                string text = c.Get("refuse-" + reason);
                d.Refuse[reason] = text.Length > 0 ? text : DefaultRefuse[reason];
            }

            foreach (string r in d.Reply) ContactLoader.CheckPlaceholders(r, Placeholders, where, _problems);
            foreach (string r in d.Refuse.Values) ContactLoader.CheckPlaceholders(r, new[] { "good" }, where, _problems);
            return d;
        }

        // Lines whose menu does not exist go to the first screen. Lines with no order, or an order already taken, go to the next
        // free place. A menu holds nine lines; any more are reported and kept, but no number key reaches them.
        private void Arrange()
        {
            foreach (CommsDef d in _all)
            {
                if (d.Menu == RootMenu) continue;
                CommsDef parent = Find(d.Menu);
                if (parent == null || parent.Action != CommsAction.Submenu)
                {
                    _problems.Add("Comms line '" + d.Id + "' names menu '" + d.Menu + "', which is not a submenu line, so it goes on the first screen.");
                    d.Menu = RootMenu;
                }
            }

            var menus = new List<string>();
            foreach (CommsDef d in _all) if (!menus.Contains(d.Menu)) menus.Add(d.Menu);
            foreach (string menu in menus)
            {
                List<CommsDef> lines = Menu(menu);
                lines.Sort((a, b) => a.Order != b.Order ? (a.Order == 0 ? 1 : b.Order == 0 ? -1 : a.Order.CompareTo(b.Order)) : string.CompareOrdinal(a.Id, b.Id));
                var taken = new HashSet<int>();
                foreach (CommsDef d in lines)
                {
                    if (d.Order > 0 && taken.Add(d.Order)) continue;
                    int was = d.Order;
                    int next = 1;
                    while (taken.Contains(next)) next++;
                    d.Order = next;
                    taken.Add(next);
                    if (was > 0) _problems.Add("Comms line '" + d.Id + "' has order " + was + ", which is taken, so it is " + next + ".");
                }
                foreach (CommsDef d in lines)
                    if (d.Order > MaxPerMenu) _problems.Add("Comms line '" + d.Id + "' is number " + d.Order + " in its menu, but only nine fit on the number keys.");
            }
            _all.Sort((a, b) => a.Menu != b.Menu ? string.CompareOrdinal(a.Menu, b.Menu) : a.Order.CompareTo(b.Order));
        }

        /// <summary>The words a station uses to refuse a trade for a reason, with {good} filled in.</summary>
        public string RefuseText(string reason, string goodName)
        {
            CommsDef trade = FirstWith(CommsAction.Trade);
            string text;
            if (trade == null || !trade.Refuse.TryGetValue(reason, out text)) text = DefaultRefuse.ContainsKey(reason) ? DefaultRefuse[reason] : "";
            return text.Replace("{good}", goodName ?? "");
        }
    }
}
