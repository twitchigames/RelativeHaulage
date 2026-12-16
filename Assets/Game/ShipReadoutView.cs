using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The content of the Pings and Trade pages of the ship readout, as plain rows of text. The panel in <see cref="HudPanels"/>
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
    }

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

    public void Bind(ShipController ship) { _ship = ship; }

    /// <summary>Take what the player pressed this frame. Tab pages forward unless the comms order screen is using it to switch field.</summary>
    public void ReadInput(bool tabIsFree)
    {
        if (tabIsFree && ShipInput.PressedMenuKey(MenuKey.Tab)) Readout.Next();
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
        if (_gatherStamp != _rowsStamp || page != _rowsPage || target != _rowsTarget)
        {
            _rowsStamp = _gatherStamp;
            _rowsPage = page;
            _rowsTarget = target;
            _cachedRows.Clear();
            if (page == ReadoutPage.Pings) BuildPings(_cachedRows);
            else if (page == ReadoutPage.Trade) BuildTrades(_cachedRows);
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
