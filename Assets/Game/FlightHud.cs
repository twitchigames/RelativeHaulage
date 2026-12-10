using System;
using System.Text;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>On-screen readouts: both clocks, speed, gamma, throttle, assists and the nearest star.</summary>
public class FlightHud : MonoBehaviour
{
    private const double DaysPerYear = 365.25;

    private ShipController _ship;
    private GUIStyle _style;
    private GUIStyle _helpStyle;
    private GUIStyle _statusStyle;
    private readonly StringBuilder _sb = new StringBuilder();

    private void Start()
    {
        _ship = GetComponent<ShipController>();
        if (GetComponent<CommsPanel>() == null) gameObject.AddComponent<CommsPanel>();
    }

    private static string Bar(float level)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(level) * 10f), 0, 10);
        return "[" + new string('#', n) + new string('-', 10 - n) + "]";
    }

    // Light-years are unreadable up close, so switch to AU and then kilometres.
    public static string Distance(double ly)
    {
        double au = ly * 63241.0770843;
        if (ly >= 0.1) return ly.ToString("G4") + " ly";
        if (au >= 0.1) return au.ToString("G4") + " AU";
        return (au * 149597870.7).ToString("G4") + " km";
    }

    // A Doppler factor and what it makes the 2.725 K background look like.
    private static string CmbText(double d)
    {
        double t = Spectrum.CmbTemperatureK * d;
        string temp = t >= 1000.0 ? (t / 1000.0).ToString("G3") + " kK" : t >= 1.0 ? t.ToString("G3") + " K" : (t * 1000.0).ToString("G3") + " mK";
        return "x" + d.ToString("G3") + " (" + temp + ")";
    }

    private string Pointing()
    {
        if (_ship.AutopilotOn)
        {
            string phase = _ship.AutopilotPhase ?? "HOLDING";
            return "AUTOPILOT  " + phase;
        }
        if (_ship.Assist == PointAssist.Off) return "manual";
        string name = _ship.Assist == PointAssist.Prograde ? "PROGRADE"
                    : _ship.Assist == PointAssist.Retrograde ? "RETROGRADE" : "TARGET";
        name += " vs " + _ship.PointingReferenceName;
        if (_ship.AssistAngleDegrees < 0.0) return name + " (no motion to point at)";
        return name + "  " + _ship.AssistAngleDegrees.ToString("F1") + " deg off";
    }

    private void OnGUI()
    {
        if (_ship == null || _ship.Ship == null) return;
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label);
            _style.fontSize = 15;
            _style.normal.textColor = new Color(0.85f, 0.95f, 1f);
            _helpStyle = new GUIStyle(_style);
            _helpStyle.fontSize = 13;
            _helpStyle.normal.textColor = new Color(0.6f, 0.7f, 0.8f);
            _statusStyle = new GUIStyle(_style);
            _statusStyle.fontSize = 18;
            _statusStyle.fontStyle = FontStyle.Bold;
            _statusStyle.alignment = TextAnchor.MiddleCenter;
            _statusStyle.normal.textColor = new Color(1f, 0.85f, 0.4f);
        }

        ShipState s = _ship.Ship;
        string clockName;
        Star clockStar = ClockStar(s, out clockName);
        double local = StarClock.Reading(clockStar, s);
        double gap = local - s.ProperTime;

        _sb.Length = 0;
        _sb.AppendLine("SHIP CLOCK    " + GameCalendar.FormatDate(GameCalendar.FromYears(s.ProperTime, _ship.startYear)));
        _sb.AppendLine("LOCAL DATE    " + GameCalendar.FormatDate(GameCalendar.FromYears(local, _ship.startYear)) + "   (" + clockName + " clock)");
        double lag;
        double seen = StarClock.Observed(clockStar, s, out lag);
        _sb.AppendLine("SEEN DATE     " + GameCalendar.FormatDate(GameCalendar.FromYears(seen, _ship.startYear)) + "   (" + clockName + " clock as received, light lag " + GameCalendar.FormatDuration(lag) + ")");
        _sb.AppendLine("TIME GAP      " + GameCalendar.FormatDuration(gap) + "   (" + clockName + " minus ship)");
        _sb.AppendLine("              year:month:day:hour:minute:second");
        _sb.AppendLine();
        _sb.AppendLine("SPEED vs SOL  " + s.Speed.ToString("F8") + " c   (" + (s.Speed * 299792.458).ToString("G5") + " km/s)");
        double cmbSpeed = Targeting.RelativeSpeed(s, ShipController.CmbFrame);
        _sb.AppendLine("SPEED vs CMB  " + cmbSpeed.ToString("F8") + " c   (" + (cmbSpeed * 299792.458).ToString("G5") + " km/s)");
        {
            // The CMB Doppler factor ahead, to the side and behind, for checking the glow against the formula
            // D = 1 / (gamma (1 - beta cos)). gamma + gamma beta is the factor ahead.
            Vec4 cmbInShip = s.ToShipFrame(ShipController.CmbFrame);
            double g = cmbInShip.T, gb = cmbInShip.Space.Length;
            _sb.AppendLine("CMB SKY       ahead " + CmbText(g + gb) + "   side " + CmbText(1.0 / g) + "   behind " + CmbText(1.0 / (g + gb)));
        }
        _sb.AppendLine("GAMMA         " + s.Gamma.ToString("G6") + (s.Gamma > 10.0 ? "   (" + System.Math.Log10(2.0 * s.Gamma * s.Gamma).ToString("F2") + " nines)" : ""));
        {
            ShieldEffect shield = _ship.GetComponent<ShieldEffect>();
            if (shield != null)
            {
                float load = shield.Load(s.Gamma, _ship.maxGamma);   // the shield is under load whichever way the nose points
                int filled = Mathf.RoundToInt(load * 20f);
                string bar = new string('#', filled) + new string('-', 20 - filled);
                string power = FormatPower(shield.PowerPerSquareMetre(s.Gamma));
                string note = s.Gamma <= shield.startGamma ? "   (no impacts yet)" : "";
                _sb.AppendLine("SHIELD        [" + bar + "] " + (load * 100f).ToString("F0") + " %   " + power + note);
            }
        }
        if (_ship.Power != null)
        {
            PowerSystem pw = _ship.Power;
            string state = pw.State == PowerState.Normal ? "normal"
                         : pw.State == PowerState.CapacitorDraw ? "ALARM: capacitor covering an overdraw"
                         : pw.State == PowerState.SafeMode ? "SAFE MODE: capacitor cannot cover the overdraw"
                         : "LIFE SUPPORT FAILED";
            _sb.AppendLine("POWER         " + FormatWatts(pw.OutputWatts) + " out, " + FormatWatts(pw.LoadWatts) + " load (shield " + FormatWatts(pw.ShieldWatts)
                           + ")   " + state);
            _sb.AppendLine("CAPACITOR     " + Bar((float)pw.CapacitorFraction) + " " + (pw.CapacitorFraction * 100.0).ToString("F0") + " %"
                           + "   REACTOR  " + (pw.OutputWatts / pw.Settings.ReactorWatts * 100.0).ToString("F1") + " % of new, "
                           + pw.YearsUntilDeath.ToString("F0") + " ship years to life-support limit"
                           + "   top speed it can hold: gamma " + pw.SustainableGamma(_ship.maxGamma).ToString("G4"));
        }
        _sb.AppendLine("RAPIDITY      " + s.Rapidity.ToString("F4"));
        _sb.AppendLine("THROTTLE      " + Bar(_ship.Throttle) + " " + (_ship.Throttle * 100f).ToString("F0")
                       + "%  (" + _ship.AccelerationG.ToString("F1") + " g)");
        _sb.AppendLine("POINTING      " + Pointing());
        _sb.AppendLine("AUTO-BRAKE    " + (_ship.AutoBrake ? (_ship.AutoBrakeToTarget ? "ON  (to rest relative to the target)" : "ON  (to rest)") : "off"));
        _sb.AppendLine();
        _sb.AppendLine("FROM SOL      " + Distance(s.Position.Length));
        _sb.AppendLine("NEAREST       " + NearestStar(s));
        _sb.AppendLine("STATION       " + StationLine());
        if (_ship.Hold != null)
        {
            double now = s.ProperTime;
            _sb.AppendLine("CARGO         food " + _ship.Hold.FoodFresh(now) + (_ship.Hold.FoodSpoiled(now) > 0 ? " (+" + _ship.Hold.FoodSpoiled(now) + " spoiled)" : "")
                           + "   isotopes " + _ship.Hold.Isotopes + "   machinery " + _ship.Hold.Count(Good.Machinery, now) + "   electronics " + _ship.Hold.Count(Good.Electronics, now) + "   hold " + _ship.Hold.Used + "/" + _ship.Hold.Capacity
                           + "   credits " + _ship.Hold.Credits.ToString("F0"));
        }
        _sb.AppendLine("TARGET        " + TargetLine(s));
        ClosingLines(s);
        _sb.AppendLine("TIME RATE     " + _ship.TimeRateLabel + "   (, . to change)"
                       + (_ship.AutopilotOn ? "   (autopilot is using a player preset)" : ""));
        if (_ship.AutopilotOn)
            _sb.AppendLine("ETA           " + ShipTimeText(_ship.AutopilotShipYearsLeft * 31557600.0) + " ship time.  Arrive "
                           + GameCalendar.FormatDate(GameCalendar.FromYears(_ship.AutopilotArrivalLocalYears, _ship.startYear)) + " (" + clockName + " clock)");

        GUI.Label(new Rect(14f, 10f, 960f, 420f), _sb.ToString(), _style);

        if (!string.IsNullOrEmpty(_ship.StatusMessage) && Time.time < _ship.StatusUntil)
            GUI.Label(new Rect(0f, Screen.height * 0.72f, Screen.width, 30f), _ship.StatusMessage, _statusStyle);

        GUI.Label(new Rect(14f, Screen.height - 30f, Screen.width - 28f, 24f), "F1 help and controls   C comms   Z spectrum filter   R reset", _helpStyle);
    }

    private static string ShipTimeText(double seconds)
    {
        if (seconds < 120.0) return seconds.ToString("G3") + " s";
        if (seconds < 7200.0) return (seconds / 60.0).ToString("G3") + " min";
        if (seconds < 172800.0) return (seconds / 3600.0).ToString("G3") + " hours";
        return (seconds / 86400.0).ToString("G3") + " days";
    }

    // The nearest station, wherever it is, with its distance, relative speed and whether trade is possible.
    private string StationLine()
    {
        int i; double d;
        if (!_ship.NearestStation(out i, out d)) return "-";

        double rel = _ship.StationRelativeSpeed(i);
        string relText = rel >= 1000.0 ? (rel / 1000.0).ToString("G4") + " km/s" : rel.ToString("G4") + " m/s";

        string state;
        if (_ship.InContact(i)) state = "IN CONTACT";
        else if (d <= _ship.contactRangeAu * ShipController.AuInLightYears)
            state = "too fast: slow below " + _ship.contactSpeedMetersPerSecond.ToString("G4") + " m/s";
        else state = "out of range (" + _ship.contactRangeAu.ToString("G3") + " AU)";

        return _ship.Stations[i].Name + "  " + Distance(d) + "  relative " + relText + "  [" + state + "]";
    }

    private string TargetLine(ShipState s)
    {
        if (!_ship.HasTarget) return "none  (click a star, or press T)";
        return _ship.TargetName + "  " + Distance(Targeting.Distance(s, _ship.Target)) + "  (where it is now)";
    }

    // The full speed relative to the target, then how much of it is along the line to the target and how much is across it.
    // Closing at zero with sideways speed left means the ship is passing the target, not stopped.
    private void ClosingLines(ShipState s)
    {
        if (!_ship.HasTarget) { _sb.AppendLine("REL SPEED     -"); return; }
        double total, closing, sideways;
        Targeting.RelativeMotion(s, _ship.Target, out total, out closing, out sideways);
        _sb.AppendLine("REL SPEED     " + total.ToString("F8") + " c   (" + SpeedKms(total) + ")");
        _sb.AppendLine("              closing " + SpeedKms(Math.Abs(closing)) + (closing >= 0.0 ? " approaching" : " receding")
                       + "    sideways " + SpeedKms(sideways));
    }

    private static string SpeedKms(double c)
    {
        return (c * 299792.458).ToString("G5") + " km/s";
    }

    // The star whose clock is shown: the target if there is one, otherwise the nearest star.
    private Star ClockStar(ShipState s, out string name)
    {
        if (_ship.HasTarget) { name = _ship.TargetName; return _ship.Target; }

        StarCatalogue cat = _ship.Stars;
        int limit = Math.Min(cat.Count, 3000);
        int best = 0;
        double bestDist = double.MaxValue;
        for (int i = 0; i < limit; i++)
        {
            double d = (cat[i].PositionAt(s.Time) - s.Position).Length;
            if (d < bestDist) { bestDist = d; best = i; }
        }
        name = cat[best].Name != null ? cat[best].Name : "HYG " + cat[best].HygId;
        return cat[best];
    }

    private string NearestStar(ShipState s)
    {
        StarCatalogue cat = _ship.Stars;
        if (cat == null) return "no star data";

        int limit = Math.Min(cat.Count, 3000);
        int best = -1;
        double bestDist = double.MaxValue;
        for (int i = 0; i < limit; i++)
        {
            double d = (cat[i].PositionAt(s.Time) - s.Position).Length;
            if (d < bestDist) { bestDist = d; best = i; }
        }
        if (best < 0) return "-";

        string name = cat[best].Name != null ? cat[best].Name : "HYG " + cat[best].HygId;
        double radius = Optics.StellarRadius(cat[best].AbsoluteMagnitude, cat[best].ColourIndex);
        string inside = bestDist <= radius ? "  (INSIDE THE STAR)" : "";
        return name + "  " + Distance(bestDist) + inside;
    }

    // Total power with an SI prefix.
    private static string FormatWatts(double w)
    {
        string[] units = { "W", "kW", "MW", "GW", "TW", "PW" };
        int u = 0;
        while (w >= 1000.0 && u < units.Length - 1) { w /= 1000.0; u++; }
        return w.ToString(w < 10 ? "F2" : "F1") + " " + units[u];
    }

    // Power per square metre with an SI prefix.
    private static string FormatPower(double w)
    {
        if (w < 1e-3) return "0 W/m2";
        string[] units = { "W", "kW", "MW", "GW", "TW", "PW" };
        int u = 0;
        while (w >= 1000.0 && u < units.Length - 1) { w /= 1000.0; u++; }
        return w.ToString(w < 10 ? "F1" : "F0") + " " + units[u] + "/m2";
    }
}
