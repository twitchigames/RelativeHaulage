using System;
using System.Collections.Generic;

namespace RelativisticTrader.Core
{
    /// <summary>The screens of the comms menu.</summary>
    public enum MenuPage { Root, Submenu, Goods, Side, Order, Autopilot }

    /// <summary>What a menu press asks the game to do. Sending a request is the game's job, because it needs the ship and the station.</summary>
    public enum MenuAction { None, SendStationInfo, SendPrices, SendDocking, SendReply, AutopilotFly, AutopilotStop, AutopilotOff }

    /// <summary>
    /// The comms menu as a plain state machine: which screen is showing and what the player has typed. The game reads the number keys
    /// and draws the state; it never decides what a key means. Number keys only count while the menu is open. Zero, or Esc,
    /// goes back a screen.
    ///
    /// The first screen and any submenus are built from the comms files (<see cref="CommsCatalog"/>): each line's order is its
    /// number key and its action says what the key does. The base game's files give:
    /// Root: 1 docking permission, 2 current prices, 3 trade, 4 people and services.
    /// People and services: 1 station info.
    /// Everything here is about the station being talked to. Hails have their own screen in the target panel.
    /// Trade: a numbered list of the station's goods, then 1 buy or 2 sell, then the order: a quantity and, for a buy, a price limit.
    /// Autopilot, opened by its own key and not from the root: 1 fly to the target, 2 stop relative to the target, 3 switch the autopilot
    /// off. It is about the ship and not a station, so it needs no station, and a choice closes the menu.
    /// </summary>
    public sealed class CommsMenu
    {
        public const int MaxDigits = 9;

        public bool IsOpen { get; private set; }
        public MenuPage Page { get; private set; }

        /// <summary>The good picked on the trade list.</summary>
        public Good Picked { get; private set; }
        public bool Buying { get; private set; }

        /// <summary>The quantity and price limit as typed, digits only.</summary>
        public string Quantity { get; private set; }
        public string Limit { get; private set; }

        /// <summary>True when typing goes to the price limit, false when it goes to the quantity.</summary>
        public bool EditingLimit { get; private set; }

        public CommsMenu() : this(null) { }

        public CommsMenu(CommsCatalog catalog)
        {
            Quantity = "";
            Limit = "";
            Catalog = catalog;
            MenuId = CommsCatalog.RootMenu;
        }

        private CommsCatalog _catalog;

        /// <summary>The comms lines the menu is built from. Null means the built-in menu.</summary>
        public CommsCatalog Catalog
        {
            get { return _catalog; }
            set { _catalog = value ?? CommsCatalog.BuiltIn(); }
        }

        /// <summary>Which lines show for the station being talked to, such as by its economy or the player's standing. All by default.</summary>
        public Func<CommsDef, bool> IsShown = d => true;

        /// <summary>The menu showing on the first screen or a submenu: "root", or a submenu line's id.</summary>
        public string MenuId { get; private set; }

        /// <summary>The line picked for the last action, so the game knows its charge and words.</summary>
        public CommsDef Chosen { get; private set; }

        /// <summary>The lines of the menu showing, in order, that show for this station.</summary>
        public List<CommsDef> VisibleLines()
        {
            var list = new List<CommsDef>();
            string menu = Page == MenuPage.Submenu ? MenuId : CommsCatalog.RootMenu;
            foreach (CommsDef d in _catalog.Menu(menu)) if (IsShown(d)) list.Add(d);
            return list;
        }

        /// <summary>The submenu line being shown, or null on the first screen.</summary>
        public CommsDef CurrentSubmenu { get { return Page == MenuPage.Submenu ? _catalog.Find(MenuId) : null; } }

        // The menu the trade line was picked from, so Back from the goods list returns there.
        private string _tradeMenu = CommsCatalog.RootMenu;

        private bool _tradeEnabled = true;

        /// <summary>
        /// Whether the trade option works. The game sets it from the ship's range to the station. While it is off the trade number does
        /// nothing, and turning it off in the middle of an order sends the menu back to the first screen.
        /// </summary>
        public bool TradeEnabled
        {
            get { return _tradeEnabled; }
            set
            {
                _tradeEnabled = value;
                if (!value && (Page == MenuPage.Goods || Page == MenuPage.Side || Page == MenuPage.Order))
                {
                    ShowMenu(CommsCatalog.RootMenu);
                    ClearOrder();
                }
            }
        }

        public void Open()
        {
            IsOpen = true;
            Page = MenuPage.Root;
            MenuId = CommsCatalog.RootMenu;
            ClearOrder();
        }

        public void Close() { IsOpen = false; }

        /// <summary>The comms key. It opens the menu, closes it, or from the Autopilot page goes to the comms screens.</summary>
        public void Toggle()
        {
            if (!IsOpen) Open();
            else if (Page == MenuPage.Autopilot) Open();
            else Close();
        }

        /// <summary>Open on the Autopilot page.</summary>
        public void OpenAutopilot()
        {
            IsOpen = true;
            Page = MenuPage.Autopilot;
            ClearOrder();
        }

        /// <summary>The autopilot key. It opens the Autopilot page, or closes the menu if that page is already showing.</summary>
        public void ToggleAutopilot()
        {
            if (IsOpen && Page == MenuPage.Autopilot) Close(); else OpenAutopilot();
        }

        /// <summary>One screen back. From the first screen it closes the menu.</summary>
        public void Back()
        {
            switch (Page)
            {
                case MenuPage.Order: Page = MenuPage.Side; break;
                case MenuPage.Side: Page = MenuPage.Goods; break;
                case MenuPage.Goods: ShowMenu(_tradeMenu); break;
                case MenuPage.Submenu:
                {
                    CommsDef sub = _catalog.Find(MenuId);
                    ShowMenu(sub != null ? sub.Menu : CommsCatalog.RootMenu);
                    break;
                }
                default: Close(); break;
            }
        }

        /// <summary>
        /// A number key from 0 to 9. The goods and their suggested price limits are those of the station being talked to, in the order
        /// the trade list shows them. On the order screen digits are typed into the fields instead, so use <see cref="TypeDigit"/> there.
        /// </summary>
        public MenuAction Press(int digit, IList<Good> goods, IList<double> suggestedLimits)
        {
            if (!IsOpen || digit < 0 || digit > 9) return MenuAction.None;
            if (digit == 0) { Back(); return MenuAction.None; }

            switch (Page)
            {
                case MenuPage.Autopilot:
                    if (digit < 1 || digit > 3) return MenuAction.None;
                    Close();
                    return digit == 1 ? MenuAction.AutopilotFly : (digit == 2 ? MenuAction.AutopilotStop : MenuAction.AutopilotOff);

                case MenuPage.Root:
                case MenuPage.Submenu:
                    return PressLine(digit);

                case MenuPage.Goods:
                    if (goods != null && digit <= goods.Count)
                    {
                        Picked = goods[digit - 1];
                        _suggested = suggestedLimits != null && digit <= suggestedLimits.Count ? suggestedLimits[digit - 1] : 0.0;
                        Page = MenuPage.Side;
                    }
                    return MenuAction.None;

                case MenuPage.Side:
                    if (digit == 1 || digit == 2)
                    {
                        Buying = digit == 1;
                        Quantity = "1";
                        Limit = Buying && _suggested > 0.0 ? ((long)Math.Ceiling(_suggested)).ToString() : "";
                        EditingLimit = false;
                        Page = MenuPage.Order;
                    }
                    return MenuAction.None;

                default:
                    return MenuAction.None;
            }
        }

        private double _suggested;

        private void ShowMenu(string menuId)
        {
            MenuId = string.IsNullOrEmpty(menuId) ? CommsCatalog.RootMenu : menuId;
            Page = MenuId == CommsCatalog.RootMenu ? MenuPage.Root : MenuPage.Submenu;
        }

        // A number key on the first screen or a submenu: the line with that order, if it shows, does what its action says. A line
        // that needs range does nothing while the ship is out of range.
        private MenuAction PressLine(int digit)
        {
            CommsDef line = null;
            foreach (CommsDef d in VisibleLines()) if (d.Order == digit) { line = d; break; }
            if (line == null) return MenuAction.None;
            if (line.NeedsRange && !_tradeEnabled) return MenuAction.None;
            Chosen = line;
            switch (line.Action)
            {
                case CommsAction.Docking: return MenuAction.SendDocking;
                case CommsAction.Prices: return MenuAction.SendPrices;
                case CommsAction.StationInfo: return MenuAction.SendStationInfo;
                case CommsAction.Reply: return MenuAction.SendReply;
                case CommsAction.Trade: _tradeMenu = MenuId; Page = MenuPage.Goods; return MenuAction.None;
                case CommsAction.Submenu: ShowMenu(line.Id); return MenuAction.None;
            }
            return MenuAction.None;
        }

        /// <summary>Type a digit into the field being edited on the order screen. A lone zero is replaced, and a field holds at most nine digits.</summary>
        public void TypeDigit(int digit)
        {
            if (!IsOpen || Page != MenuPage.Order || digit < 0 || digit > 9) return;
            string field = EditingLimit ? Limit : Quantity;
            if (field.Length >= MaxDigits) return;
            field = field == "0" ? digit.ToString() : field + digit;
            if (EditingLimit) Limit = field; else Quantity = field;
        }

        public void Backspace()
        {
            if (!IsOpen || Page != MenuPage.Order) return;
            if (EditingLimit) { if (Limit.Length > 0) Limit = Limit.Substring(0, Limit.Length - 1); }
            else if (Quantity.Length > 0) Quantity = Quantity.Substring(0, Quantity.Length - 1);
        }

        /// <summary>Put a quantity into the quantity field, such as the most the player can buy or sell. Below zero counts as zero.</summary>
        public void SetQuantity(long quantity)
        {
            if (!IsOpen || Page != MenuPage.Order) return;
            Quantity = Math.Max(0L, Math.Min(quantity, 999999999L)).ToString();
        }

        /// <summary>Choose which field typing goes to, such as when the player clicks one. A sale has no limit field.</summary>
        public void FocusField(bool limit)
        {
            if (!IsOpen || Page != MenuPage.Order) return;
            if (limit && !Buying) return;
            EditingLimit = limit;
        }

        /// <summary>Move typing between the quantity and the price limit. A sale has no limit, so it stays on the quantity.</summary>
        public void SwitchField()
        {
            if (!IsOpen || Page != MenuPage.Order || !Buying) return;
            EditingLimit = !EditingLimit;
        }

        /// <summary>The order as typed, if it can be sent: a quantity above zero and, for a buy, a limit above zero.</summary>
        public bool TryOrder(out int quantity, out double limitPerUnit)
        {
            quantity = 0; limitPerUnit = 0.0;
            if (!IsOpen || Page != MenuPage.Order) return false;
            long q, l = 0;
            if (!long.TryParse(Quantity, out q) || q <= 0 || q > int.MaxValue) return false;
            if (Buying && (!long.TryParse(Limit, out l) || l <= 0)) return false;
            quantity = (int)q;
            limitPerUnit = l;
            return true;
        }

        /// <summary>Back to the first screen after an order has been sent.</summary>
        public void CompleteOrder()
        {
            ShowMenu(CommsCatalog.RootMenu);
            ClearOrder();
        }

        private void ClearOrder()
        {
            Picked = default(Good);
            Buying = false;
            Quantity = "";
            Limit = "";
            EditingLimit = false;
            _suggested = 0.0;
        }
    }
}
