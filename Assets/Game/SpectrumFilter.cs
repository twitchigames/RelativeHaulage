using System;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The spectrum filter. A bar shows the whole electromagnetic spectrum, radio to gamma, on a log scale, with two
/// draggable end stops. Whatever lies between the stops is stretched across the visible rainbow: the low end of the
/// window shows as red and the high end as violet. The filter works on the light the ship receives, after the
/// Doppler shift, so a star's spectrum slides along the bar as the ship speeds up or slows down.
///
/// Controls: Z turns the filter on and off, C puts the window back on visible light. Drag either end stop, drag
/// between them to slide the whole window, or click the bar to jump the nearer stop there.
/// </summary>
public class SpectrumFilter : MonoBehaviour
{
    public const double BarLowLog10 = 3.0;     // 1 kHz
    public const double BarHighLog10 = 23.0;   // 100 ZHz
    private const double VisibleLowLog10 = 14.60;    // about 750 nm
    private const double VisibleHighLog10 = 14.88;   // about 400 nm
    private const double MinWidthLog10 = 0.15;
    private const int Bins = 12;
    private const float HandleGrab = 10f;

    public bool Active { get; private set; }
    public double LowLog10 { get; private set; }
    public double HighLog10 { get; private set; }

    private struct Band
    {
        public string Name; public double Low, High; public Color Colour;
        public Band(string n, double l, double h, Color c) { Name = n; Low = l; High = h; Colour = c; }
    }

    private static readonly Band[] Bands =
    {
        new Band("RADIO",     3.0,  9.5,  new Color(0.55f, 0.45f, 0.35f)),
        new Band("MICRO",     9.5, 11.5,  new Color(0.55f, 0.40f, 0.50f)),
        new Band("INFRARED", 11.5, 14.6,  new Color(0.65f, 0.30f, 0.30f)),
        new Band("VIS",      14.6, 14.88, new Color(0.85f, 0.85f, 0.85f)),
        new Band("UV", 14.88, 16.5, new Color(0.45f, 0.35f, 0.70f)),
        new Band("X-RAY",    16.5, 19.5,  new Color(0.35f, 0.50f, 0.75f)),
        new Band("GAMMA",    19.5, 23.0,  new Color(0.35f, 0.65f, 0.60f)),
    };

    private enum Drag { None, Low, High, Slide }

    private readonly double[] _nu = new double[Bins];
    private readonly double[] _visibleNu = new double[Bins];
    private readonly double[] _ln = new double[Bins];
    private readonly Color[] _rainbow = new Color[Bins];
    private Drag _drag;
    private double _grabOffset;
    private GUIStyle _style, _bandStyle;
    private SkyView _sky;

    private void Awake()
    {
        _sky = GetComponent<SkyView>();
        ResetWindow();
        Spectrum.BinFrequencies(VisibleLowLog10, VisibleHighLog10, _visibleNu);
        for (int i = 0; i < Bins; i++) _rainbow[i] = Rainbow((i + 0.5) / Bins);
    }

    private void Update()
    {
        if (ShipInput.Pressed(Ctl.FilterToggle)) Active = !Active;
        if (ShipInput.Pressed(Ctl.FilterReset)) ResetWindow();
        Spectrum.BinFrequencies(LowLog10, HighLog10, _nu);
    }

    private void ResetWindow()
    {
        LowLog10 = VisibleLowLog10;
        HighLog10 = VisibleHighLog10;
    }

    /// <summary>
    /// How a star looks through the window. Returns its false colour (the window mapped to the rainbow) and
    /// the natural log of its mean brightness across the window, relative to its 550 nm light at rest.
    /// </summary>
    public void Evaluate(double doppler, double temperatureK, out Color colour, out double lnMean)
    {
        Spectrum.LogRadianceBins(_nu, doppler, temperatureK, _ln);

        double max = double.NegativeInfinity;
        for (int i = 0; i < Bins; i++) if (_ln[i] > max) max = _ln[i];

        double sum = 0.0, r = 0.0, g = 0.0, b = 0.0;
        for (int i = 0; i < Bins; i++)
        {
            double w = Math.Exp(_ln[i] - max);
            sum += w;
            r += w * _rainbow[i].r;
            g += w * _rainbow[i].g;
            b += w * _rainbow[i].b;
        }

        double peak = Math.Max(r, Math.Max(g, b));
        colour = peak > 0.0 ? new Color((float)(r / peak), (float)(g / peak), (float)(b / peak)) : Color.white;
        lnMean = max + Math.Log(sum / Bins);
    }

    /// <summary>
    /// How the CMB looks in a direction where it is Doppler shifted by D. With the filter on it is seen through the window;
    /// with it off, through visible light. Returns a colour and the natural log of its total brightness across the window
    /// (the bins added up, not averaged, so a window many decades wide does not dilute the glow), where zero is the
    /// CMB's peak brightness at one frequency as seen from rest.
    /// </summary>
    public void EvaluateCmb(double doppler, out Color colour, out double lnTotal)
    {
        Spectrum.LogCmbBins(Active ? _nu : _visibleNu, doppler, _ln);

        double max = double.NegativeInfinity;
        for (int i = 0; i < Bins; i++) if (_ln[i] > max) max = _ln[i];

        double sum = 0.0;
        for (int i = 0; i < Bins; i++) sum += Math.Exp(_ln[i] - max);
        lnTotal = max + Math.Log(sum);

        // The colour follows where the spectrum peaks, smoothly, rather than blending a dozen bins, which steps from one
        // colour to the next. For power per unit log frequency a blackbody peaks at h nu = 3.92 k T.
        double d = Math.Max(1e-6, Math.Min(1e6, doppler));
        double peakLog10 = Math.Log10(3.9207 / Spectrum.PlanckOverBoltzmann * Spectrum.CmbTemperatureK * d);
        double low = Active ? LowLog10 : VisibleLowLog10, high = Active ? HighLog10 : VisibleHighLog10;
        double u = Math.Max(0.0, Math.Min(1.0, (peakLog10 - low) / (high - low)));
        colour = Rainbow(u);
    }

    // A rainbow from red (u = 0, the low end of the window) to violet (u = 1).
    private static Color Rainbow(double u)
    {
        double wl = 700.0 - 320.0 * u;   // nm
        double r, g, b;
        if (wl < 440.0) { r = (440.0 - wl) / 60.0; g = 0.0; b = 1.0; }
        else if (wl < 490.0) { r = 0.0; g = (wl - 440.0) / 50.0; b = 1.0; }
        else if (wl < 510.0) { r = 0.0; g = 1.0; b = (510.0 - wl) / 20.0; }
        else if (wl < 580.0) { r = (wl - 510.0) / 70.0; g = 1.0; b = 0.0; }
        else if (wl < 645.0) { r = 1.0; g = (645.0 - wl) / 65.0; b = 0.0; }
        else { r = 1.0; g = 0.0; b = 0.0; }
        return new Color((float)r, (float)g, (float)b);
    }

    // ---------------- the bar ----------------

    // The bar sits at the bottom edge of the main-view window, centred.
    private float BarX0 { get { Rect v = HudLayout.View; return v.x + (v.width - BarWidth) * 0.5f; } }
    private float BarWidth { get { return Mathf.Min(900f, HudLayout.View.width - 60f); } }
    private float BarY { get { return HudLayout.View.yMax - BarHeight - 14f; } }
    private const float BarHeight = 18f;

    private float XFor(double log10) { return BarX0 + (float)((log10 - BarLowLog10) / (BarHighLog10 - BarLowLog10)) * BarWidth; }
    private double LogFor(float x) { return BarLowLog10 + (x - BarX0) / BarWidth * (BarHighLog10 - BarLowLog10); }

    /// <summary>True when a screen position is over the bar, so clicks there are not star clicks.</summary>
    public bool IsOverBar(Vector2 p)
    {
        if (!Active) return false;
        return p.x >= BarX0 - 14f && p.x <= BarX0 + BarWidth + 14f && p.y >= BarY - 12f && p.y <= BarY + BarHeight + 12f;
    }

    private void EnsureStyles()
    {
        if (_style != null) return;
        _style = new GUIStyle(GUI.skin.label);
        _style.fontSize = 13;
        _style.alignment = TextAnchor.MiddleCenter;
        _style.normal.textColor = new Color(0.85f, 0.95f, 1f);
        _bandStyle = new GUIStyle(_style);
        _bandStyle.fontSize = 11;
        if (HudStyle.Mono != null) _bandStyle.font = HudStyle.Mono;
        _bandStyle.normal.textColor = HudStyle.Bright;
    }

    private void OnGUI()
    {
        if (!Active) return;
        GUI.depth = 0;
        EnsureStyles();
        Event e = Event.current;

        HandleMouse(e);
        if (e.type != EventType.Repaint) return;

        Color old = GUI.color;
        Texture2D tex = Texture2D.whiteTexture;
        float x0 = BarX0, y = BarY;

        // A dark screen behind the bar with a thin rim and bright corner brackets, like the cockpit panels.
        Rect frame = new Rect(x0 - 12f, y - 12f, BarWidth + 24f, BarHeight + 24f);
        GUI.color = new Color(HudStyle.ScreenFill.r, HudStyle.ScreenFill.g, HudStyle.ScreenFill.b, 0.6f);
        GUI.DrawTexture(frame, tex);
        GUI.color = HudStyle.Rim;
        Outline(frame, 1f, tex);
        GUI.color = HudStyle.Bright;
        float len = 10f;
        Corner(frame.xMin, frame.yMin, 1f, 1f, len, tex);
        Corner(frame.xMax, frame.yMin, -1f, 1f, len, tex);
        Corner(frame.xMin, frame.yMax, 1f, -1f, len, tex);
        Corner(frame.xMax, frame.yMax, -1f, -1f, len, tex);

        // The bands, each a dim segment with a bright line along its top and a gap between neighbours.
        foreach (Band b in Bands)
        {
            float xa = XFor(b.Low), xb = XFor(b.High);
            GUI.color = new Color(b.Colour.r, b.Colour.g, b.Colour.b, 0.45f);
            GUI.DrawTexture(new Rect(xa + 1f, y, xb - xa - 2f, BarHeight), tex);
            GUI.color = new Color(b.Colour.r * 0.6f + 0.4f, b.Colour.g * 0.6f + 0.4f, b.Colour.b * 0.6f + 0.4f, 0.9f);
            GUI.DrawTexture(new Rect(xa + 1f, y, xb - xa - 2f, 1.5f), tex);
            GUI.color = Color.white;
            if (xb - xa > 34f) GUI.Label(new Rect(xa, y, xb - xa, BarHeight), b.Name, _bandStyle);
        }

        // A log ruler under the bar. Each decade of frequency has a long tick at its start (longer at every third: kHz, MHz,
        // GHz and so on), then ticks at 2 to 9 times that, which bunch up towards the right of the decade as on log paper.
        GUI.color = new Color(HudStyle.Dim.r, HudStyle.Dim.g, HudStyle.Dim.b, 0.85f);
        float ty = y + BarHeight + 1f;
        for (int d = (int)BarLowLog10; d <= (int)BarHighLog10; d++)
        {
            GUI.DrawTexture(new Rect(XFor(d) - 0.5f, ty, 1f, d % 3 == 0 ? 8f : 6f), tex);
            if (d >= (int)BarHighLog10) break;
            for (int k = 2; k <= 9; k++)
                GUI.DrawTexture(new Rect(XFor(d + Math.Log10(k)) - 0.5f, ty, 1f, k == 5 ? 4f : 3f), tex);
        }

        // The window, drawn as the rainbow it is mapped to, in a thin strip through the middle of the bar.
        float wl = XFor(LowLog10), wr = XFor(HighLog10);
        int slices = Mathf.Max(8, Mathf.Min(64, Mathf.RoundToInt(wr - wl)));
        for (int i = 0; i < slices; i++)
        {
            GUI.color = Rainbow((i + 0.5) / slices);
            GUI.DrawTexture(new Rect(wl + (wr - wl) * i / slices, y + 4f, (wr - wl) / slices + 0.5f, BarHeight - 8f), tex);
        }

        // End stops, shaped like brackets that face in towards the window.
        // The arms are shortened on a narrow window so the two stops never touch and make a box.
        float arm = Mathf.Clamp((wr - wl) * 0.5f - 5f, 0f, 7f);
        GUI.color = HudStyle.Bright;
        GUI.DrawTexture(new Rect(wl - 1.5f, y - 7f, 3f, BarHeight + 14f), tex);
        GUI.DrawTexture(new Rect(wr - 1.5f, y - 7f, 3f, BarHeight + 14f), tex);
        if (arm > 0.5f)
        {
            GUI.DrawTexture(new Rect(wl, y - 7f, arm, 2f), tex);
            GUI.DrawTexture(new Rect(wl, y + BarHeight + 5f, arm, 2f), tex);
            GUI.DrawTexture(new Rect(wr - arm, y - 7f, arm, 2f), tex);
            GUI.DrawTexture(new Rect(wr - arm, y + BarHeight + 5f, arm, 2f), tex);
        }
        GUI.color = old;
    }

    private static void Outline(Rect r, float t, Texture2D tex)
    {
        GUI.DrawTexture(new Rect(r.xMin, r.yMin, r.width, t), tex);
        GUI.DrawTexture(new Rect(r.xMin, r.yMax - t, r.width, t), tex);
        GUI.DrawTexture(new Rect(r.xMin, r.yMin, t, r.height), tex);
        GUI.DrawTexture(new Rect(r.xMax - t, r.yMin, t, r.height), tex);
    }

    // An L-shaped corner bracket whose corner is at (x, y) and whose arms run in the directions dx and dy.
    private static void Corner(float x, float y, float dx, float dy, float len, Texture2D tex)
    {
        GUI.DrawTexture(new Rect(dx > 0f ? x : x - len, dy > 0f ? y : y - 2f, len, 2f), tex);
        GUI.DrawTexture(new Rect(dx > 0f ? x : x - 2f, dy > 0f ? y : y - len, 2f, len), tex);
    }

    // How much the auto-exposure is boosting or dimming the view, as a brightness factor and in magnitudes.
    private string ExposureText()
    {
        float mag = _sky != null ? _sky.ExposureBoostMagnitudes : 0f;
        double factor = Math.Pow(10.0, 0.4 * mag);
        if (mag < 0.05f) return "EXPOSURE x1 (no boost)";
        return "EXPOSURE boosted x" + NumberFormat.Plain(factor, 3) + " (+" + mag.ToString("F1") + " mag)";
    }

    private void HandleMouse(Event e)
    {
        if (e.type == EventType.MouseDown && e.button == 0 && IsOverBar(e.mousePosition))
        {
            float mx = e.mousePosition.x;
            float wl = XFor(LowLog10), wr = XFor(HighLog10);
            float dl = Mathf.Abs(mx - wl), dr = Mathf.Abs(mx - wr);

            if (dl <= HandleGrab && dl <= dr) _drag = Drag.Low;
            else if (dr <= HandleGrab) _drag = Drag.High;
            else if (mx > wl && mx < wr) { _drag = Drag.Slide; _grabOffset = LogFor(mx) - LowLog10; }
            else
            {
                _drag = dl < dr ? Drag.Low : Drag.High;   // clicked outside the window: jump the nearer stop there
                ApplyDrag(mx);
            }
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && _drag != Drag.None)
        {
            ApplyDrag(e.mousePosition.x);
            e.Use();
        }
        else if (e.type == EventType.MouseUp && _drag != Drag.None)
        {
            _drag = Drag.None;
            e.Use();
        }
    }

    private void ApplyDrag(float mouseX)
    {
        double at = LogFor(mouseX);
        switch (_drag)
        {
            case Drag.Low:
                LowLog10 = Math.Max(BarLowLog10, Math.Min(HighLog10 - MinWidthLog10, at));
                break;
            case Drag.High:
                HighLog10 = Math.Min(BarHighLog10, Math.Max(LowLog10 + MinWidthLog10, at));
                break;
            case Drag.Slide:
                double width = HighLog10 - LowLog10;
                double low = Math.Max(BarLowLog10, Math.Min(BarHighLog10 - width, at - _grabOffset));
                LowLog10 = low;
                HighLog10 = low + width;
                break;
        }
    }

    private static string FormatFrequency(double hz)
    {
        string[] units = { "Hz", "kHz", "MHz", "GHz", "THz", "PHz", "EHz", "ZHz" };
        int k = Mathf.Clamp((int)Math.Floor(Math.Log10(hz) / 3.0), 0, units.Length - 1);
        return (hz / Math.Pow(1000.0, k)).ToString("G3") + " " + units[k];
    }

    private static string FormatLength(double m)
    {
        if (m >= 1000.0) return (m / 1000.0).ToString("G3") + " km";
        if (m >= 1.0) return m.ToString("G3") + " m";
        if (m >= 1e-3) return (m * 1e3).ToString("G3") + " mm";
        if (m >= 1e-6) return (m * 1e6).ToString("G3") + " um";
        if (m >= 1e-9) return (m * 1e9).ToString("G3") + " nm";
        if (m >= 1e-12) return (m * 1e12).ToString("G3") + " pm";
        return (m * 1e15).ToString("G3") + " fm";
    }
}
