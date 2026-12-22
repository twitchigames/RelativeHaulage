using System;
using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The comms panel's behaviour. C opens it on the targeted station, in the space of the target panel. A numbered menu sends requests
/// and each answer comes back after the light delay, so the ship keeps flying and the menu stays usable while one is awaited.
/// The state of the menu lives in Core (CommsMenu) and the timing and the replies in Core too (CommsLink, CommsReplies). This class
/// reads the keys, sends the requests, settles the replies and turns it all into lines for HudPanels to draw.
/// </summary>
public class CommsView : MonoBehaviour
{
    public enum LineStyle { Normal, Dim, Warn, Bright, Disabled }

    /// <summary>A line that cannot be clicked.</summary>
    public const int NoChoice = -1000;
    /// <summary>Clickable lines that are not a number: send the order, fill the maximum, and pick a field to type into.</summary>
    public const int ChoiceSend = -2, ChoiceMax = -3, ChoiceQuantity = -4, ChoiceLimit = -5, ChoiceOpenHails = -6;
    /// <summary>A hail's sender line: ChoiceHailSender - n targets the sender of the n-th hail shown, newest first.</summary>
    public const int ChoiceHailSender = -100;

    public struct Line
    {
        public string Text;
        public LineStyle Style;
        /// <summary>What clicking the line does: a number from 0 to 9 as if that key were pressed, or one of the Choice values. NoChoice if it is not clickable.</summary>
        public int Choice;
        public Line(string text, LineStyle style, int choice = NoChoice) { Text = text; Style = style; Choice = choice; }
    }

    [Tooltip("Replies Shown: How many of the latest replies the panel keeps and shows under the menu.")]
    public int repliesShown = 3;
    [Tooltip("Hail Wrap Chars: Hail text is broken into lines of at most this many characters to fit the panel.")]
    public int hailWrapChars = 40;

    public CommsMenu Menu { get; private set; }
    public CommsLink Link { get; private set; }

    private struct ReplyEntry { public int Station; public string StationName; public string Title; public List<string> Lines; public bool Failed; }

    private ShipController _ship;
    private readonly List<ReplyEntry> _log = new List<ReplyEntry>();   // newest first
    private string _note = "";
    private float _noteUntil;
    // Hails that were unread when the hails page showed them, so they keep their NEW mark while the page stays open.
    private readonly HashSet<Message> _freshHails = new HashSet<Message>();

    private void Awake()
    {
        Menu = new CommsMenu();
        Link = new CommsLink();
    }

    private void Start()
    {
        _ship = GetComponent<ShipController>();
        // The menu's lines come from the comms files. Each shows only at stations its from lines allow, and only with enough standing.
        if (_ship != null) Menu.Catalog = _ship.CommsFiles;
        Menu.IsShown = Shown;
    }

    private bool Shown(CommsDef d)
    {
        int st = TalkingTo;
        if (st < 0 || _ship.Ship == null) return true;
        double t = _ship.Ship.Time;
        if (!SenderFilter.AnyMatches(d.From, st, t, s => _ship.StarName(_ship.Stations[s].HostIndex),
                                     s => Market.EconomyDefOf(s).Id, _ship.FactionNameOf)) return false;
        return d.NeedsStanding <= 0.0 || _ship.StandingWith(_ship.OwnerOf(st, t)) >= d.NeedsStanding;
    }

    // A comms line's reply text with its placeholders filled, as the station stood when it heard the request.
    private string FillReply(string text, int st, double heardAt)
    {
        return (text ?? "")
            .Replace("{from}", _ship.Stations[st].Name)
            .Replace("{star}", _ship.StarName(_ship.Stations[st].HostIndex))
            .Replace("{faction}", _ship.FactionNameOf(st, heardAt))
            .Replace("{you}", _ship.AddressTermFor(st, heardAt));
    }

    private CommsDef LineOf(CommsRequest r) { return Menu.Catalog.Find(r.OptionId); }

    /// <summary>The station being talked to: the targeted one, or -1 when none is.</summary>
    private int TalkingTo { get { return _ship != null && _ship.TargetIsStation ? _ship.TargetStationIndex : -1; } }

    private void Update()
    {
        if (_ship == null || _ship.Ship == null || _ship.Stations == null) return;

        if (ShipInput.Pressed(Ctl.Comms)) Menu.Toggle();
        if (!Menu.IsOpen || Menu.Page != MenuPage.Hails) _freshHails.Clear();
        int talkingTo = TalkingTo;
        Menu.TradeEnabled = talkingTo >= 0 && DistanceKm(talkingTo) <= _ship.tradeRangeKm;
        if (Menu.IsOpen) ReadKeys();

        foreach (CommsRequest r in Link.CollectReplies(_ship.Ship)) Settle(r);
    }

    private void ReadKeys()
    {
        if (ShipInput.PressedMenuKey(MenuKey.Escape)) { Menu.Back(); return; }
        if (Menu.Page == MenuPage.Hails)
        {
            if (ShipInput.PressedDigit() == 0) Menu.Back();
            return;
        }
        int st = TalkingTo;
        if (st < 0) return;

        int digit = ShipInput.PressedDigit();
        if (digit >= 0)
        {
            if (Menu.Page == MenuPage.Order) Menu.TypeDigit(digit);
            else Choose(digit, st);
        }
        if (ShipInput.PressedMenuKey(MenuKey.Backspace)) Menu.Backspace();
        if (ShipInput.PressedMenuKey(MenuKey.Tab)) Menu.SwitchField();
        if (ShipInput.PressedMenuKey(MenuKey.Max) && Menu.Page == MenuPage.Order) FillMaxQuantity();
        if (ShipInput.PressedMenuKey(MenuKey.Enter) && Menu.Page == MenuPage.Order) SendOrder(st);
    }

    private void Choose(int digit, int st)
    {
        Good[] goods = Market.TradedGoods(st);
        double[] limits = SuggestedLimits(st, goods);
        Act(Menu.Press(digit, goods, limits), st);
    }

    /// <summary>A click on a line of the panel. A number acts as if that key were pressed.</summary>
    public void Click(int choice)
    {
        if (!Menu.IsOpen || choice == NoChoice) return;
        if (choice == 0) { Menu.Back(); return; }
        if (choice == ChoiceOpenHails) { Menu.OpenHails(); return; }
        if (choice <= ChoiceHailSender) { TargetHailSender(ChoiceHailSender - choice); return; }
        int st = TalkingTo;
        if (st < 0) return;

        switch (choice)
        {
            case ChoiceSend: if (Menu.Page == MenuPage.Order) SendOrder(st); return;
            case ChoiceMax: if (Menu.Page == MenuPage.Order) FillMaxQuantity(); return;
            case ChoiceQuantity: Menu.FocusField(false); return;
            case ChoiceLimit: Menu.FocusField(true); return;
        }
        if (choice >= 1 && choice <= 9 && Menu.Page != MenuPage.Order) Choose(choice, st);
    }

    // A hail never changes the target by itself: the player clicks the sender's name to target it.
    private void TargetHailSender(int index)
    {
        if (_ship.Messages == null) return;
        List<Message> hails = _ship.Messages.OfCategory(HailWatcher.Category);
        if (index < 0 || index >= hails.Count || hails[index].Station < 0) return;
        _ship.SetStationTarget(hails[index].Station);
    }

    private int UnreadHails { get { return _ship.Messages != null ? _ship.Messages.UnreadCount(HailWatcher.Category) : 0; } }

    // The latest ping that has reached the ship, which is the price the player last knew. Zero where none has.
    private MarketPing LatestPing(int st)
    {
        double lag;
        double seen = StarClock.Observed(_ship.Stations.Body(st), _ship.Ship, out lag);
        return Market.LatestPing(st, seen, _ship.Inventory);
    }

    private double[] SuggestedLimits(int st, Good[] goods)
    {
        MarketPing p = LatestPing(st);
        var limits = new double[goods.Length];
        for (int i = 0; i < goods.Length; i++) limits[i] = p.Exists ? p.Ask(goods[i]) : 0.0;
        return limits;
    }

    private void Act(MenuAction action, int st)
    {
        switch (action)
        {
            case MenuAction.SendDocking: Send(CommsKind.DockingPermission, st); break;
            case MenuAction.SendPrices: Send(CommsKind.Prices, st); break;
            case MenuAction.SendStationInfo: Send(CommsKind.StationInfo, st); break;
            case MenuAction.SendReply: Send(CommsKind.Reply, st); break;
        }
    }

    private void Send(CommsKind kind, int st)
    {
        CommsRequest r;
        string why;
        CommsDef line = Menu.Chosen;
        double charge = line != null ? line.Charge : CommsLink.ChargeFor(kind);
        string id = line != null ? line.Id : "";
        if (Link.TrySend(kind, st, _ship.Stations.Body(st), _ship.Ship, _ship.Hold, charge, id, out r, out why))
            Note(charge > 0.0 ? "REQUEST SENT   " + charge.ToString("F0") + " CR TAKEN" : "REQUEST SENT");
        else Note(why);
    }

    // The most the player can order. A buy is limited first by the credits (each unit is held at the price limit) and then by the free
    // room in the hold. A sale is everything of the good that is fresh and not already set aside for another sale.
    private void FillMaxQuantity()
    {
        CargoHold hold = _ship.Hold;
        if (hold == null) return;
        Good good = Menu.Picked;

        if (Menu.Buying)
        {
            long limit;
            if (!long.TryParse(Menu.Limit, out limit) || limit <= 0)
            {
                Note("SET A PRICE LIMIT FIRST");
                return;
            }
            long byCredits = (long)Math.Floor(hold.Credits / limit);
            long max = Math.Min(byCredits, (long)hold.Free);
            Menu.SetQuantity(max);
            Note(max <= 0 ? (byCredits <= 0 ? "NOT ENOUGH CREDITS" : "NO FREE ROOM IN THE HOLD")
                          : "MAX " + max + (max == byCredits ? "   LIMITED BY CREDITS" : "   LIMITED BY HOLD ROOM"));
        }
        else
        {
            int max = Math.Max(0, hold.Count(good, _ship.Ship.ProperTime) - hold.Reserved(good));
            Menu.SetQuantity(max);
            Note(max <= 0 ? "NOTHING TO SELL" : "MAX " + max);
        }
    }

    private double TradeRangeLy { get { return _ship.tradeRangeKm * 1000.0 / Units.MetersPerLightYear; } }

    private double DistanceKm(int st)
    {
        return (_ship.Stations.Body(st).PositionAt(_ship.Ship.Time) - _ship.Ship.Position).Length * Units.MetersPerLightYear / 1000.0;
    }

    // A distance in kilometres in the panel's capitals: 4.70M KM, 820,000 KM, 9,400 KM.
    private static string DistanceText(double km)
    {
        return DistanceFormat.FromKm(km).ToUpperInvariant();
    }

    private void SendOrder(int st)
    {
        int quantity;
        double limit;
        if (!Menu.TryOrder(out quantity, out limit))
        {
            Note(Menu.Buying ? "ENTER A QUANTITY AND A PRICE LIMIT" : "ENTER A QUANTITY");
            return;
        }
        CommsRequest r;
        string why;
        if (Link.TrySendTrade(st, _ship.Stations.Body(st), _ship.Ship, _ship.Hold, Menu.Picked, quantity, Menu.Buying, limit, TradeRangeLy, out r, out why))
        {
            Note("ORDER SENT");
            Menu.CompleteOrder();
        }
        else Note(why);
    }

    private void Note(string text)
    {
        _note = text.ToUpperInvariant();
        _noteUntil = Time.unscaledTime + 4f;
    }

    // ---------------- replies ----------------

    // Standing with the owner scales what a station charges and pays, as it does in the old trade window.
    private void Factors(int station, double galaxyTime, out double buy, out double sell)
    {
        buy = 1.0; sell = 1.0;
        if (_ship.Ownership == null || _ship.Relations == null) return;
        int owner = _ship.Ownership.OwnerOf(station, Math.Max(galaxyTime, _ship.Stations[station].FoundedYears));
        double standing = _ship.StandingWith(owner);
        buy = _ship.Relations.BuyFactor(standing);
        sell = _ship.Relations.SellFactor(standing);
    }

    private void Settle(CommsRequest r)
    {
        int st = r.Station;
        Star body = _ship.Stations.Body(st);
        double stationYears = CommsReplies.StationYearsAt(r, body);
        Station station = _ship.Stations[st];
        double buyFactor, sellFactor;
        Factors(st, r.ReceivedAt, out buyFactor, out sellFactor);

        var entry = new ReplyEntry { Station = st, StationName = station.Name.ToUpperInvariant(), Lines = new List<string>() };
        string date = GameCalendar.FormatDate(GameCalendar.FromYears(stationYears, _ship.startYear));

        switch (r.Kind)
        {
            case CommsKind.StationInfo:
            {
                int owner = _ship.Ownership != null ? _ship.Ownership.OwnerOf(st, Math.Max(r.ReceivedAt, station.FoundedYears)) : -1;
                CommsReply info = CommsReplies.StationInfo(r, stationYears, station.Name, _ship.StarName(station.HostIndex), station.Shipyard, owner);
                entry.Title = "STATION INFO   " + date;
                CommsDef infoLine = LineOf(r);
                if (infoLine != null) foreach (string text in infoLine.Reply) entry.Lines.Add(FillReply(text, st, r.ReceivedAt).ToUpperInvariant());
                entry.Lines.Add(info.StationName.ToUpperInvariant());
                entry.Lines.Add("STAR     " + info.HostName.ToUpperInvariant());
                entry.Lines.Add("ECONOMY  " + GoodsCatalog.Economies[info.Economy].Name.ToUpperInvariant() + (info.Shipyard ? "   SHIPYARD" : ""));
                entry.Lines.Add("OWNER    " + (info.Owner >= 0 ? _ship.Factions[info.Owner].Name.ToUpperInvariant() : "NOBODY"));
                break;
            }
            case CommsKind.Prices:
            {
                CommsReply prices = CommsReplies.Prices(r, stationYears, _ship.Inventory, buyFactor, sellFactor);
                entry.Title = "PRICES   " + date;
                foreach (PriceLine line in prices.Prices)
                    entry.Lines.Add(line.Good.ToString().ToUpperInvariant() + "  BUY " + (line.Ask > 0.0 ? line.Ask.ToString("F1") : "--")
                                    + " SELL " + (line.Bid > 0.0 ? line.Bid.ToString("F1") : "--") + " STK " + line.Stock.ToString("F0"));
                break;
            }
            case CommsKind.DockingPermission:
            {
                CommsDef dockLine = LineOf(r);
                string note = dockLine != null && dockLine.Reply.Count > 0 ? FillReply(string.Join(" ", dockLine.Reply.ToArray()), st, r.ReceivedAt) : null;
                CommsReply dock = CommsReplies.DockingPermission(r, stationYears, note);
                entry.Title = "DOCKING   " + date;
                entry.Lines.Add((dock.Granted ? "GRANTED" : "REFUSED") + "   " + dock.Note.ToUpperInvariant());
                break;
            }
            case CommsKind.Reply:
            {
                CommsDef line = LineOf(r);
                entry.Title = (line != null ? line.Name.ToUpperInvariant() : "REPLY") + "   " + date;
                if (line != null) foreach (string text in line.Reply) entry.Lines.Add(FillReply(text, st, r.ReceivedAt).ToUpperInvariant());
                break;
            }
            default:
            {
                CommsReply trade = CommsReplies.Trade(r, stationYears, _ship.Inventory, _ship.Hold, Link.ShipYearsAt(r.ReceivedAt), buyFactor, sellFactor,
                                                      (reason, good) => Menu.Catalog.RefuseText(reason, good));
                entry.Title = "TRADE   " + date;
                entry.Failed = !trade.Success;
                string good = trade.TradedGood.ToString().ToUpperInvariant();
                if (trade.Success)
                    entry.Lines.Add((trade.Bought ? "BOUGHT " : "SOLD ") + trade.Quantity + " " + good + " AT " + trade.UnitPrice.ToString("F1") + " EACH");
                else
                {
                    entry.Lines.Add("NOT TRADED   " + trade.Quantity + " " + good);
                    entry.Lines.Add(trade.Reason.ToUpperInvariant());
                    entry.Lines.Add(trade.Bought ? "THE CREDITS HELD WERE RETURNED" : "YOUR GOODS WERE RETURNED");
                }
                break;
            }
        }

        _log.Insert(0, entry);
        while (_log.Count > Mathf.Max(1, repliesShown)) _log.RemoveAt(_log.Count - 1);
    }

    // ---------------- what the panel shows ----------------

    private static string DelayText(double seconds)
    {
        if (seconds < 120.0) return NumberFormat.Plain(seconds, 3) + " S";
        if (seconds < 7200.0) return NumberFormat.Plain(seconds / 60.0, 3) + " MIN";
        if (seconds < 172800.0) return NumberFormat.Plain(seconds / 3600.0, 3) + " HOURS";
        if (seconds < Units.SecondsPerYear) return NumberFormat.Plain(seconds / 86400.0, 3) + " DAYS";
        return NumberFormat.Plain(seconds / Units.SecondsPerYear, 3) + " YEARS";
    }

    /// <summary>The lines the panel draws, top to bottom. Cleared and refilled by the caller each frame.</summary>
    public void BuildLines(List<Line> o)
    {
        if (Menu.Page == MenuPage.Hails) { BuildHails(o); return; }

        int st = TalkingTo;
        if (st < 0)
        {
            o.Add(new Line("NO STATION TARGETED", LineStyle.Warn));
            o.Add(new Line("TARGET A STATION TO TALK TO IT", LineStyle.Dim));
            o.Add(new Line("HAILS" + HailsNewText(), LineStyle.Normal, ChoiceOpenHails));
            o.Add(new Line("C OR ESC TO CLOSE", LineStyle.Dim, 0));
            AddReplies(o);
            return;
        }

        double oneWay = Targeting.Distance(_ship.Ship, _ship.Stations.Body(st)) * Units.SecondsPerYear;
        o.Add(new Line(_ship.Stations[st].Name.ToUpperInvariant(), LineStyle.Bright));
        o.Add(new Line("DELAY " + DelayText(oneWay) + " EACH WAY", LineStyle.Dim));
        if (Link.Pending > 0) o.Add(new Line("AWAITING REPLY (" + Link.Pending + ")", LineStyle.Warn));
        else o.Add(new Line("", LineStyle.Dim));
        o.Add(new Line("", LineStyle.Dim));

        switch (Menu.Page)
        {
            case MenuPage.Root:
            case MenuPage.Submenu:
            {
                // The lines come from the comms files. A line that needs range is greyed out while the ship is too far away.
                CommsDef sub = Menu.CurrentSubmenu;
                if (sub != null) o.Add(new Line(sub.Name.ToUpperInvariant(), LineStyle.Bright));
                bool someOutOfRange = false;
                foreach (CommsDef line in Menu.VisibleLines())
                {
                    if (line.Order > CommsCatalog.MaxPerMenu) continue;
                    string text = line.Order + "  " + line.Name.ToUpperInvariant();
                    if (line.Charge > 0.0) text += "   " + line.Charge.ToString("F0") + " CR";
                    if (line.Action == CommsAction.Hails) text += HailsNewText();
                    bool usable = !line.NeedsRange || Menu.TradeEnabled;
                    if (!usable) someOutOfRange = true;
                    o.Add(usable ? new Line(text, LineStyle.Normal, line.Order) : new Line(text, LineStyle.Disabled));
                }
                o.Add(sub != null ? new Line("0 OR ESC  BACK", LineStyle.Dim, 0) : new Line("C OR ESC TO CLOSE", LineStyle.Dim, 0));
                if (someOutOfRange)
                    o.Add(new Line("RANGE " + _ship.tradeRangeKm.ToString("N0") + " KM   NOW " + DistanceText(DistanceKm(st)), LineStyle.Warn));
                break;
            }

            case MenuPage.Goods:
            {
                o.Add(new Line("TRADE   PICK A GOOD", LineStyle.Bright));
                Good[] goods = Market.TradedGoods(st);
                MarketPing p = LatestPing(st);
                for (int i = 0; i < goods.Length && i < 9; i++)
                {
                    string price = p.Exists ? "BUY " + (p.Ask(goods[i]) > 0.0 ? p.Ask(goods[i]).ToString("F1") : "--")
                                              + "  SELL " + (p.Bid(goods[i]) > 0.0 ? p.Bid(goods[i]).ToString("F1") : "--")
                                            : "NO PRICE KNOWN";
                    o.Add(new Line((i + 1) + "  " + goods[i].ToString().ToUpperInvariant() + "   " + price, LineStyle.Normal, i + 1));
                }
                o.Add(new Line("0 OR ESC  BACK", LineStyle.Dim, 0));
                break;
            }

            case MenuPage.Side:
                o.Add(new Line(Menu.Picked.ToString().ToUpperInvariant(), LineStyle.Bright));
                o.Add(new Line("1  BUY", LineStyle.Normal, 1));
                o.Add(new Line("2  SELL", LineStyle.Normal, 2));
                o.Add(new Line("0 OR ESC  BACK", LineStyle.Dim, 0));
                break;

            default:
                o.Add(new Line((Menu.Buying ? "BUY   " : "SELL   ") + Menu.Picked.ToString().ToUpperInvariant(), LineStyle.Bright));
                o.Add(new Line((Menu.EditingLimit ? "  " : "> ") + "QUANTITY        " + Menu.Quantity + (Menu.EditingLimit ? "" : "_"), LineStyle.Normal, ChoiceQuantity));
                if (Menu.Buying)
                    o.Add(new Line((Menu.EditingLimit ? "> " : "  ") + "LIMIT PER UNIT  " + Menu.Limit + (Menu.EditingLimit ? "_" : ""), LineStyle.Normal, ChoiceLimit));
                o.Add(new Line("TYPE DIGITS   TAB SWITCH FIELD", LineStyle.Dim));
                o.Add(new Line("ENTER  SEND ORDER", LineStyle.Normal, ChoiceSend));
                o.Add(new Line("+  MAX QUANTITY", LineStyle.Normal, ChoiceMax));
                o.Add(new Line("ESC  BACK", LineStyle.Dim, 0));
                if (_ship.Hold != null)
                    o.Add(new Line("CREDITS " + _ship.Hold.Credits.ToString("N0") + "   FREE ROOM " + _ship.Hold.Free, LineStyle.Dim));
                break;
        }

        if (Time.unscaledTime < _noteUntil) o.Add(new Line(_note, LineStyle.Warn));
        AddReplies(o);
    }

    private string HailsNewText()
    {
        int n = UnreadHails;
        return n > 0 ? "   " + n + " NEW" : "";
    }

    // The hails page: every hail that has reached the ship, newest first, from any station. The sender's name is clickable and
    // targets it. Showing a hail here marks it read; it keeps its NEW mark until the page is left.
    private void BuildHails(List<Line> o)
    {
        const int MaxLines = 21;
        o.Add(new Line("HAILS", LineStyle.Bright));
        List<Message> hails = _ship.Messages != null ? _ship.Messages.OfCategory(HailWatcher.Category) : new List<Message>();
        if (hails.Count == 0) o.Add(new Line("NO HAILS RECEIVED", LineStyle.Dim));
        else o.Add(new Line("CLICK A NAME TO TARGET IT", LineStyle.Dim));
        o.Add(new Line("0 OR ESC  BACK", LineStyle.Dim, 0));

        for (int i = 0; i < hails.Count && o.Count < MaxLines; i++)
        {
            Message m = hails[i];
            if (m.Unread) { _freshHails.Add(m); m.Unread = false; }
            bool fresh = _freshHails.Contains(m);
            string date = GameCalendar.FormatDate(GameCalendar.FromYears(m.SenderClockYears, _ship.startYear));
            o.Add(new Line("", LineStyle.Dim));
            o.Add(new Line((fresh ? "NEW  " : "") + m.SenderName.ToUpperInvariant(), LineStyle.Bright, ChoiceHailSender - i));
            o.Add(new Line(m.Kind.ToUpperInvariant() + "   SENT " + date, LineStyle.Dim));
            foreach (string text in Wrap(m.Text, Mathf.Max(10, hailWrapChars)))
            {
                if (o.Count >= MaxLines) break;
                o.Add(new Line(text, m.Kind == "warning" ? LineStyle.Warn : LineStyle.Normal));
            }
        }
    }

    // Breaks text into lines of at most a width, at spaces where it can. Newlines in the text start new lines.
    private static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        foreach (string para in (text ?? "").Split('\n'))
        {
            string rest = para.Trim();
            while (rest.Length > width)
            {
                int cut = rest.LastIndexOf(' ', width);
                if (cut <= 0) cut = width;
                lines.Add(rest.Substring(0, cut).TrimEnd());
                rest = rest.Substring(cut).TrimStart();
            }
            lines.Add(rest);
        }
        return lines;
    }

    private void AddReplies(List<Line> o)
    {
        if (_log.Count == 0) return;
        o.Add(new Line("", LineStyle.Dim));
        o.Add(new Line("REPLIES", LineStyle.Dim));
        for (int i = 0; i < _log.Count; i++)
        {
            if (_log[i].Station != TalkingTo) o.Add(new Line(_log[i].StationName, LineStyle.Dim));
            o.Add(new Line(_log[i].Title, LineStyle.Bright));
            foreach (string text in _log[i].Lines) o.Add(new Line(text, _log[i].Failed ? LineStyle.Warn : LineStyle.Normal));
        }
    }
}
