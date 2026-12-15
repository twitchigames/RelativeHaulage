using System;
using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The comms panel, opened with C. It is the one screen for a station's prices, news and trading.
/// It never pauses the game; the ship keeps flying while it is open.
/// The contents are drawn by DrawContents, which takes any rectangle, so the same panel can later be
/// embedded in a cockpit dashboard instead of floating in a window.
/// </summary>
public class CommsPanel : MonoBehaviour
{
    private static bool _visible;
    private static Rect _window = new Rect(0f, 0f, 540f, 600f);
    private static bool _placed;

    private enum Tab { Prices, News, Trade }

    private ShipController _ship;
    private Tab _tab = Tab.Prices;
    private Vector2 _scroll;

    /// <summary>True when a screen point is over the open panel, so clicks do not fall through to the sky.</summary>
    public static bool IsOver(Vector2 p)
    {
        return _visible && _window.Contains(p);
    }

    private void Start()
    {
        _ship = GetComponent<ShipController>();
    }

    private void Update()
    {
        if (ShipInput.Pressed(Ctl.LegacyComms)) _visible = !_visible;   // C now opens the new comms panel
    }

    private void OnGUI()
    {
        if (!_visible || _ship == null || _ship.Ship == null) return;
        if (!_placed)
        {
            _window.x = Screen.width - _window.width - 20f;
            _window.y = 60f;
            _placed = true;
        }
        _window.height = Mathf.Min(600f, Screen.height - 90f);   // never taller than the screen; the contents scroll
        _window.y = Mathf.Clamp(_window.y, 0f, Mathf.Max(0f, Screen.height - _window.height));
        _window = GUI.Window(7421, _window, DrawWindow, "OLD COMMS   (P to close)");
    }

    private void DrawWindow(int id)
    {
        DrawContents(new Rect(10f, 24f, _window.width - 20f, _window.height - 34f));
        GUI.DragWindow(new Rect(0f, 0f, _window.width, 20f));
    }

    /// <summary>Draw the panel inside a rectangle. Everything the panel shows comes from here.</summary>
    public void DrawContents(Rect area)
    {
        GUILayout.BeginArea(area);
        _scroll = GUILayout.BeginScrollView(_scroll);

        int i;
        if (!PickStation(out i))
        {
            GUILayout.Label("No station to talk to.");
            GUILayout.EndScrollView();
        GUILayout.EndArea();
            return;
        }

        ShipState ship = _ship.Ship;
        Star body = _ship.Stations.Body(i);
        double dist = Targeting.Distance(ship, body);
        double lagSeconds = dist * Units.SecondsPerYear;      // one way, at the speed of light
        bool contact = _ship.InContact(i);

        double local = StarClock.Reading(body, ship);
        double lag;
        double seen = StarClock.Observed(body, ship, out lag);

        GUILayout.Label(_ship.Stations[i].Name + (_ship.TargetIsStation && _ship.TargetStationIndex == i ? "  (targeted)" : "  (nearest)"));
        DrawOwner(i, dist, contact);
        GUILayout.Label("Distance " + FlightHud.Distance(dist) + "   signal delay " + DelayText(lagSeconds) + " each way");
        GUILayout.Label("Station date " + GameCalendar.FormatDate(GameCalendar.FromYears(local, _ship.startYear)));
        GUILayout.Label("Last signal  " + GameCalendar.FormatDate(GameCalendar.FromYears(seen, _ship.startYear))
                        + "   (" + GameCalendar.FormatDuration(lag) + " old)");
        GUILayout.Label(contact ? "IN CONTACT: trading possible" : "Not in contact: trading needs " + _ship.contactRangeAu.ToString("G3")
                        + " AU and under " + _ship.contactSpeedMetersPerSecond.ToString("G4") + " m/s");

        GUILayout.Space(6f);
        _tab = (Tab)GUILayout.Toolbar((int)_tab, new[] { "Prices", "News", "Trade" });
        GUILayout.Space(6f);

        switch (_tab)
        {
            case Tab.Prices:
                DrawPrices();
                break;
            case Tab.News:
                GUILayout.Label("No news yet.\nNews will arrive here the same way, stamped with the station's date.");
                break;
            default:
                if (contact) DrawTrade(i, local);
                else GUILayout.Label("Fly to the station and come to rest beside it to trade.");
                break;
        }

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    // Prices as last received from each subscribed station. A ping is as old as the light that carried it. The stations listed
    // are the ones the player has found: those passed within a light-year, and those at stars that have been targeted.
    private void DrawPrices()
    {
        IList<int> known = _ship.KnownStations;

        GUILayout.Label("Known stations (X removes one from the list; target its star to find it again)");
        int remove = -1;
        for (int k = 0; k < known.Count; k++)
        {
            int st = known[k];
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("X", GUILayout.Width(26f))) remove = st;
            GUILayout.Label(_ship.Stations[st].Name + "   [" + Market.EconomyDefOf(st).Name + (_ship.Stations[st].Shipyard ? ", shipyard" : "") + "]");
            GUILayout.EndHorizontal();
        }
        if (remove >= 0) _ship.ForgetStation(remove);
        int n = known.Count;

        var pings = new MarketPing[n];
        var lags = new double[n];
        for (int k = 0; k < n; k++)
        {
            double lag;
            double seen = StarClock.Observed(_ship.Stations.Body(known[k]), _ship.Ship, out lag);
            pings[k] = Market.LatestPing(known[k], seen, _ship.Inventory);
            lags[k] = lag;
        }

        GUILayout.Space(6f);
        for (int k = 0; k < n; k++)
        {
            int st = known[k];
            MarketPing p = pings[k];
            if (!p.Exists) { GUILayout.Label(_ship.Stations[st].Name + ": no ping has reached you yet."); continue; }

            MarketPing before = Market.PingFor(st, p.Month - 1);
            GUILayout.Label(_ship.Stations[st].Name + "   ping of " + GameCalendar.FormatDate(GameCalendar.FromYears(p.StationYears, _ship.startYear))
                            + "   (" + GameCalendar.FormatDuration(lags[k]) + " old)");
            foreach (Good g in Market.AllGoods)
            {
                if (!p.TradesGood(g)) continue;   // this station does not deal in it
                string sellAt = p.Bid(g) > 0.0 ? "   sell at " + p.Bid(g).ToString("F1") + Trend(p.Bid(g), before.Exists ? before.Bid(g) : p.Bid(g)) : "   NOT BOUGHT HERE";
                string buyAt = p.Ask(g) > 0.0 ? "   buy at " + p.Ask(g).ToString("F1") + Trend(p.Ask(g), before.Exists ? before.Ask(g) : p.Ask(g)) : "   NOT SOLD HERE";
                GUILayout.Label("    " + g + buyAt + sellAt + "   credits per unit");
            }
        }

        GUILayout.Space(6f);
        GUILayout.Label("Best known trades (from the latest pings, which may be out of date):");
        foreach (Good g in Market.AllGoods)
        {
            int buy = -1, sell = -1;   // buy where the station charges least, sell where one pays most
            for (int k = 0; k < n; k++)
            {
                if (!pings[k].Exists || !pings[k].TradesGood(g)) continue;
                if (pings[k].Ask(g) > 0.0 && (buy < 0 || pings[k].Ask(g) < pings[buy].Ask(g))) buy = k;
                if (pings[k].Bid(g) > 0.0 && (sell < 0 || pings[k].Bid(g) > pings[sell].Bid(g))) sell = k;
            }
            if (buy < 0 || sell < 0 || buy == sell) { GUILayout.Label("    " + g + ": nothing to compare yet."); continue; }
            double margin = pings[sell].Bid(g) - pings[buy].Ask(g);
            GUILayout.Label("    " + g + ": buy at " + _ship.Stations[known[buy]].Name + " (" + pings[buy].Ask(g).ToString("F1") + "), sell at "
                            + _ship.Stations[known[sell]].Name + " (" + pings[sell].Bid(g).ToString("F1") + "), margin "
                            + margin.ToString("F1") + " per unit");
        }
    }

    // Buying and selling at the station's price right now. In contact the signal delay is a fraction of a second, so
    // this is the live price, not a ping.
    // Who owns the station, as of the last signal from it (which is the present when in contact), and how the player stands with them.
    private void DrawOwner(int station, double distance, bool contact)
    {
        if (_ship.Ownership == null) return;
        double signalTime = Math.Max(_ship.Ship.Time - distance, _ship.Stations[station].FoundedYears);
        double margin;
        int owner = _ship.Ownership.OwnerOf(station, signalTime, out margin);
        int founder = _ship.Ownership.FoundingFaction(station);
        string ownerName = owner >= 0 ? _ship.Factions[owner].Name : "nobody";
        string text = "Owner " + ownerName;
        if (owner >= 0 && founder >= 0 && founder != owner) text += "   (built by " + _ship.Factions[founder].Name + ")";
        if (_ship.Ownership.IsWarZone(station, signalTime)) text += "   WAR ZONE";
        if (owner >= 0) text += "   standing " + _ship.StandingWith(owner).ToString("F1");
        if (!contact) text += "   (as of the last signal)";
        GUILayout.Label(text);
    }

    private double _buyFactor = 1.0, _sellFactor = 1.0;

    private void DrawTrade(int station, double stationNow)
    {
        CargoHold hold = _ship.Hold;
        double ship = _ship.Ship.ProperTime;

        _buyFactor = _sellFactor = 1.0;
        if (_ship.Ownership != null)
        {
            int owner = _ship.Ownership.OwnerOf(station, _ship.Ship.Time);
            double standing = _ship.StandingWith(owner);
            _buyFactor = _ship.Relations.BuyFactor(standing);
            _sellFactor = _ship.Relations.SellFactor(standing);
            if (Math.Abs(standing) > 1e-9)
                GUILayout.Label("Standing " + standing.ToString("F1") + ": prices " + ((_buyFactor - 1.0) * 100.0).ToString("+0.0;-0.0") + "% when buying, "
                                + ((_sellFactor - 1.0) * 100.0).ToString("+0.0;-0.0") + "% when selling");
        }

        GUILayout.Label("Credits " + hold.Credits.ToString("F0") + "     Hold " + hold.Used + " / " + hold.Capacity);
        GUILayout.Space(4f);

        foreach (Good g in Market.TradedGoods(station))
        {
            StationInventory inv = _ship.Inventory;
            double mid = Market.PriceAt(station, g, stationNow, inv);
            double ask = Market.AskPrice(station, g, mid) * _buyFactor, bid = Market.BidPrice(station, g, mid) * _sellFactor;
            int have = hold.Count(g, ship);
            int canBuy = inv.MaxBuy(station, g, stationNow), canSell = inv.MaxSell(station, g, stationNow);
            bool buysIt = Market.Buys(station, g), sellsIt = Market.Sells(station, g);

            bool spoils = g.Def.Spoils;
            double quality = hold.Quality(g, ship);
            GUILayout.Label(g + "   buy at " + ask.ToString("F1") + "   sell at " + (bid * quality).ToString("F1")
                            + (spoils ? " (quality " + (quality * 100.0).ToString("F0") + "%)" : "")
                            + "   (you have " + have + ")");
            GUILayout.Label("    station stock " + inv.Stock(station, g, stationNow).ToString("F0") + " of " + inv.Capacity(station, g).ToString("F0")
                            + (!sellsIt ? "   DOES NOT SELL THIS" : canBuy == 0 ? "   OUT OF STOCK" : "") + (!buysIt ? "   DOES NOT BUY THIS" : canSell == 0 ? "   STORES FULL" : ""));
            if (spoils)
            {
                int spoiled = hold.Spoiled(g, ship);
                double days = hold.OldestFreshExpiresInDays(g, ship);
                GUILayout.Label("    loses value over " + hold.ShelfLifeDaysOf(g).ToString("F0") + " ship days"
                                + (days >= 0.0 ? "   oldest is worthless in " + days.ToString("F0") + " days" : "")
                                + (spoiled > 0 ? "   " + spoiled + " spoiled" : ""));
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Buy 1")) Trade(station, g, 1, true, stationNow, ship);
            if (GUILayout.Button("Buy 10")) Trade(station, g, 10, true, stationNow, ship);
            if (GUILayout.Button("Buy max")) Trade(station, g, ask > 0.0 ? Mathf.Min(Mathf.Min(hold.Free, (int)(hold.Credits / ask)), canBuy) : 0, true, stationNow, ship);
            if (GUILayout.Button("Sell 1")) Trade(station, g, 1, false, stationNow, ship);
            if (GUILayout.Button("Sell 10")) Trade(station, g, 10, false, stationNow, ship);
            if (GUILayout.Button("Sell all")) Trade(station, g, Mathf.Min(have, canSell), false, stationNow, ship);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
        }

        if (hold.SpoiledTotal(ship) > 0 && GUILayout.Button("Dump spoiled cargo"))
        {
            int n = hold.DumpSpoiled(ship);
            _ship.SetStatus("Dumped " + n + " spoiled units.");
        }
    }

    private void Trade(int station, Good good, int quantity, bool buying, double stationNow, double shipYears)
    {
        StationInventory inv = _ship.Inventory;
        string reason;
        if (quantity > 0)
        {
            if (buying && quantity > inv.MaxBuy(station, good, stationNow))
            {
                int n = inv.MaxBuy(station, good, stationNow);
                if (!Market.Sells(station, good)) { _ship.SetStatus("This station does not sell " + good + "."); return; }
                _ship.SetStatus(n <= 0 ? "The station is out of " + good + "." : "The station only has " + n + " " + good + " in stock.");
                return;
            }
            if (!buying && quantity > inv.MaxSell(station, good, stationNow))
            {
                int n = inv.MaxSell(station, good, stationNow);
                if (!Market.Buys(station, good)) { _ship.SetStatus("This station does not buy " + good + "."); return; }
                _ship.SetStatus(n <= 0 ? "The station's stores are full of " + good + "." : "The station can only take " + n + " more " + good + ".");
                return;
            }
        }
        double price = inv.UnitPrice(station, good, stationNow, quantity, buying) * (buying ? _buyFactor : _sellFactor);
        bool ok = buying ? _ship.Hold.TryBuy(good, quantity, price, shipYears, out reason)
                         : _ship.Hold.TrySell(good, quantity, price, shipYears, out reason);
        if (ok)
        {
            inv.Record(station, good, stationNow, quantity, buying);
            _ship.SetStatus((buying ? "Bought " : "Sold ") + quantity + " " + good + " at " + price.ToString("F1") + ".");
        }
        else _ship.SetStatus(reason);
    }

    private static string Trend(double now, double before)
    {
        double pct = before > 0.0 ? (now / before - 1.0) * 100.0 : 0.0;
        return " (" + (pct >= 0.0 ? "+" : "") + pct.ToString("F0") + "%)";
    }

    // The station being talked to: the targeted one, otherwise the nearest.
    private bool PickStation(out int index)
    {
        index = -1;
        if (_ship.Stations == null) return false;
        if (_ship.TargetIsStation) { index = _ship.TargetStationIndex; return true; }
        double d;
        return _ship.NearestStation(out index, out d);
    }

    private static string DelayText(double seconds)
    {
        if (seconds < 120.0) return seconds.ToString("G3") + " s";
        if (seconds < 7200.0) return (seconds / 60.0).ToString("G3") + " min";
        if (seconds < 172800.0) return (seconds / 3600.0).ToString("G3") + " hours";
        if (seconds < 31557600.0) return (seconds / 86400.0).ToString("G3") + " days";
        return (seconds / 31557600.0).ToString("G3") + " years";
    }
}
