using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The content of the Pings, Trade and News pages of the ship readout, as plain rows of text. The panel in <see cref="HudPanels"/>
/// draws the rows and reports clicks back here. Pings are as old as the light that carried them, so nothing here is live
/// knowledge of a station: it is what the last signal said.
/// </summary>
public sealed class ShipReadoutView
{
    /// <summary>One row of a list page. Each of the three cells can be clicked on its own when its station is not -1.</summary>
    public struct Row
    {
        public string Mark;     // the X that removes a station from the list
        public string Name;     // the station (clicking it targets it) or the good
        public string Info;
        public int MarkStation;
        public int NameStation;
        public bool Dim;
        public bool Warn;
        /// <summary>What clicking the name cell does when there is no station: 0 nothing, or one of the Action values.</summary>
        public int Action;
    }

    /// <summary>A row action: flip the news between arrival order and event order.</summary>
    public const int ActionToggleNewsOrder = 1;

    /// <summary>Characters per line of news text on the News page.</summary>
    private const int NewsWrapChars = 70;

    /// <summary>The state of the pages: which one shows and how far the list is scrolled.</summary>
    public readonly ShipReadout Readout = new ShipReadout();

    private const float RefreshSeconds = 0.25f;

    private ShipController _ship;
    private float _built = -100f;
    private int _builtKnown = -1;

    // The rows are only rebuilt when something they show has changed: the gathered pings, the page, or the targeted station.
    private int _gatherStamp;
    private int _rowsStamp = -1;
    private ReadoutPage _rowsPage;
    private int _rowsTarget = -2;
    private readonly List<Row> _cachedRows = new List<Row>();
    private readonly List<int> _stations = new List<int>();
    private readonly List<MarketPing> _pings = new List<MarketPing>();
    private readonly List<MarketPing> _before = new List<MarketPing>();
    private readonly List<double> _lags = new List<double>();

    // The News page: sorted by when the event happened, or by when the news reached the ship (issue #15).
    private bool _newsByEvent;
    private int _rowsLogVersion = -1;
    private bool _rowsByEvent;
    // News that was unread when the page showed it, so it keeps its NEW mark while the page stays open.
    private readonly HashSet<Message> _freshNews = new HashSet<Message>();

    /// <summary>Whether the News page is sorted by event date (true) or by arrival (false).</summary>
    public bool NewsByEvent { get { return _newsByEvent; } }

    public void ToggleNewsOrder() { _newsByEvent = !_newsByEvent; }

    /// <summary>News that has reached the ship and not been read yet.</summary>
    public int UnreadNews { get { return _ship != null && _ship.Messages != null ? _ship.Messages.UnreadCount(NewsWatcher.Category) : 0; } }

    public void Bind(ShipController ship) { _ship = ship; }

    /// <summary>Take what the player pressed this frame. Tab pages forward unless the comms order screen is using it to switch field.</summary>
    public void ReadInput(bool tabIsFree)
    {
        if (tabIsFree && ShipInput.PressedMenuKey(MenuKey.Tab)) Readout.Next();
        if (Readout.Page != ReadoutPage.News) _freshNews.Clear();
    }

    /// <summary>Forget the pings held so the next rows are worked out afresh, such as after a station is removed.</summary>
    public void Invalidate() { _built = -100f; }

    // The latest ping from each known station, worked out a few times a second rather than every frame.
    private void Gather()
    {
        IReadOnlyList<int> known = _ship.KnownStations;
        if (Time.unscaledTime - _built < RefreshSeconds && known.Count == _builtKnown) return;
        _built = Time.unscaledTime;
        _builtKnown = known.Count;
        _gatherStamp++;

        _stations.Clear(); _pings.Clear(); _before.Clear(); _lags.Clear();
        for (int k = 0; k < known.Count; k++)
        {
            int st = known[k];
            double lag;
            double seen = StarClock.Observed(_ship.Stations.Body(st), _ship.Ship, out lag);
            MarketPing p = Market.LatestPing(st, seen, _ship.Inventory);
            _stations.Add(st);
            _pings.Add(p);
            _before.Add(p.Exists ? Market.PingFor(st, p.Month - 1) : p);
            _lags.Add(lag);
        }
    }

    /// <summary>The rows of a list page, in full. The panel shows a window of them.</summary>
    public void BuildRows(ReadoutPage page, List<Row> rows)
    {
        rows.Clear();
        if (_ship == null || _ship.Ship == null || _ship.Stations == null) return;
        Gather();

        int target = _ship.TargetIsStation ? _ship.TargetStationIndex : -1;
        int logVersion = _ship.Messages != null ? _ship.Messages.Version : 0;
        if (_gatherStamp != _rowsStamp || page != _rowsPage || target != _rowsTarget || logVersion != _rowsLogVersion || _newsByEvent != _rowsByEvent)
        {
            _rowsStamp = _gatherStamp;
            _rowsPage = page;
            _rowsTarget = target;
            _rowsLogVersion = logVersion;
            _rowsByEvent = _newsByEvent;
            _cachedRows.Clear();
            if (page == ReadoutPage.Pings) BuildPings(_cachedRows);
            else if (page == ReadoutPage.Trade) BuildTrades(_cachedRows);
            else if (page == ReadoutPage.News) BuildNews(_cachedRows);
        }
        rows.AddRange(_cachedRows);
    }

    private void BuildPings(List<Row> rows)
    {
        if (_stations.Count == 0)
        {
            rows.Add(new Row { Info = "No stations known. Target a star to find its stations.", MarkStation = -1, NameStation = -1, Dim = true });
            return;
        }
        for (int k = 0; k < _stations.Count; k++)
        {
            int st = _stations[k];
            Station station = _ship.Stations[st];
            MarketPing p = _pings[k];
            bool targeted = _ship.TargetIsStation && _ship.TargetStationIndex == st;
            string kind = Market.EconomyDefOf(st).Name.ToUpperInvariant() + (station.Shipyard ? ", SHIPYARD" : "");
            string age = p.Exists ? "ping " + GameCalendar.FormatDuration(_lags[k]) + " old" : "no ping yet";
            rows.Add(new Row
            {
                Mark = "X", Name = (targeted ? ">" : " ") + station.Name.ToUpperInvariant(), Info = kind + "   " + age,
                MarkStation = st, NameStation = st, Dim = !p.Exists
            });

            // The targeted station's prices sit under it. Trend is against the month before.
            if (!targeted || !p.Exists) continue;
            MarketPing before = _before[k];
            foreach (Good g in Market.AllGoods)
            {
                if (!p.TradesGood(g)) continue;
                string buy = p.Ask(g) > 0.0 ? "buy " + p.Ask(g).ToString("F1") + Trend(p.Ask(g), before.Exists ? before.Ask(g) : p.Ask(g)) : "not sold";
                string sell = p.Bid(g) > 0.0 ? "sell " + p.Bid(g).ToString("F1") + Trend(p.Bid(g), before.Exists ? before.Bid(g) : p.Bid(g)) : "not bought";
                rows.Add(new Row { Name = "  " + g.Name.ToUpperInvariant(), Info = buy + "   " + sell, MarkStation = -1, NameStation = -1, Dim = true });
            }
        }
    }

    private void BuildTrades(List<Row> rows)
    {
        List<BestTrade> best = TradeInsights.Best(Market.AllGoods, _stations, _pings);
        if (best.Count == 0)
        {
            rows.Add(new Row { Info = "No trades known yet: ping two stations that deal in the same good.", MarkStation = -1, NameStation = -1, Dim = true });
            return;
        }
        foreach (BestTrade t in best)
        {
            string info = "buy " + t.BuyPrice.ToString("F1") + " " + _ship.Stations[t.BuyStation].Name.ToUpperInvariant()
                        + "   sell " + t.SellPrice.ToString("F1") + " " + _ship.Stations[t.SellStation].Name.ToUpperInvariant()
                        + "   " + (t.Margin >= 0.0 ? "+" : "") + t.Margin.ToString("F1") + " each";
            rows.Add(new Row { Name = t.Good.Name.ToUpperInvariant(), Info = info, MarkStation = -1, NameStation = -1, Warn = t.Margin <= 0.0 });
        }
    }

    // Every news item that has reached the ship. Each shows the station it came from (click to target), the broadcaster and the
    // event date on the sender's clock, then the headline, the story and, under big news for a non-subscriber, the promo line.
    // Showing an item here marks it read; it keeps its NEW mark until the page is left.
    private void BuildNews(List<Row> rows)
    {
        rows.Add(new Row
        {
            Name = "ORDER", Info = _newsByEvent ? "by event date   (click for arrival)" : "by arrival   (click for event date)",
            MarkStation = -1, NameStation = -1, Dim = true, Action = ActionToggleNewsOrder
        });
        List<Message> news = _ship.Messages != null ? _ship.Messages.OfCategory(NewsWatcher.Category) : new List<Message>();
        if (news.Count == 0)
        {
            rows.Add(new Row { Info = "No news yet. Big news reaches everyone; the rest needs a subscription.", MarkStation = -1, NameStation = -1, Dim = true });
            return;
        }
        if (_newsByEvent) news.Sort((a, b) => b.EventAt.CompareTo(a.EventAt));

        foreach (Message m in news)
        {
            if (m.Unread) { _freshNews.Add(m); m.Unread = false; }
            string date = GameCalendar.FormatDate(GameCalendar.FromYears(m.EventClockYears, _ship.startYear)).Substring(0, 10);
            rows.Add(new Row
            {
                Name = (_freshNews.Contains(m) ? "NEW " : "") + m.SenderName.ToUpperInvariant(),
                Info = m.Network.ToUpperInvariant() + "   event " + date,
                MarkStation = -1, NameStation = m.Station, Dim = true
            });
            rows.Add(new Row { Info = m.Title, MarkStation = -1, NameStation = -1, Warn = m.Kind == "big" });
            foreach (string line in Wrap(m.Text, NewsWrapChars))
                if (line.Length > 0) rows.Add(new Row { Info = line, MarkStation = -1, NameStation = -1 });
            if (m.Promo.Length > 0)
                foreach (string line in Wrap(m.Promo, NewsWrapChars))
                    if (line.Length > 0) rows.Add(new Row { Info = line, MarkStation = -1, NameStation = -1, Dim = true });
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

    /// <summary>A click on a row's name cell when it has an action rather than a station.</summary>
    public void ClickAction(int action)
    {
        if (action == ActionToggleNewsOrder) ToggleNewsOrder();
    }

    /// <summary>A click on the X of a row removes its station from the list.</summary>
    public void ClickMark(int station)
    {
        if (station < 0) return;
        _ship.ForgetStation(station);
        Invalidate();
    }

    /// <summary>A click on a station's name targets it.</summary>
    public void ClickName(int station)
    {
        if (station >= 0) _ship.SetStationTarget(station);
    }

    private static string Trend(double now, double before)
    {
        double pct = before > 0.0 ? (now / before - 1.0) * 100.0 : 0.0;
        return " (" + (pct >= 0.0 ? "+" : "") + pct.ToString("F0") + "%)";
    }
}
