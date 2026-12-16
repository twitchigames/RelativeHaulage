using UnityEngine;

/// <summary>
/// The cockpit panels and where they sit. Turns the screen size into one rectangle per panel, from the layout in the
/// concept mockup: the main view at the top left, a column on the right for the clocks and the target, and a bottom row
/// for the gauges, the ship readout and the relative speed panel.
/// Everything is in screen pixels with the origin at the top left, the same as the on-screen GUI uses.
/// The sizes below are for a 900 pixel tall screen and scale with the screen height. The main view and the ship readout
/// take up whatever width is left, so the layout fits any screen shape.
/// </summary>
public enum HudPanel { Main, Time, Target, Battery, Shield, Throttle, Ship, RelSpeed }

[System.Serializable]
public class HudMetrics
{
    [Tooltip("Margin: The gap between the panels and the edge of the screen, in pixels on a 900 pixel tall screen.")]
    public float margin = 14f;
    [Tooltip("Gap: The gap between neighbouring panels, in pixels on a 900 pixel tall screen.")]
    public float gap = 12f;
    [Tooltip("Right Column Width: Width of the column holding the clocks and the target icon panel, in pixels on a 900 pixel tall screen.")]
    public float rightColumnWidth = 360f;
    [Tooltip("Time Panel Height: Height of the clocks panel at the top of the right column, in pixels on a 900 pixel tall screen.")]
    public float timePanelHeight = 120f;
    [Tooltip("Bottom Row Height: Height of the row holding the gauges, the ship readout and the relative speed panel, in pixels on a 900 pixel tall screen.")]
    public float bottomRowHeight = 196f;
    [Tooltip("Gauge Block Width: Width of the three stacked gauge boxes (battery, shield, throttle), in pixels on a 900 pixel tall screen.")]
    public float gaugeBlockWidth = 540f;
    [Tooltip("Rel Speed Width: Width of the relative speed panel at the bottom right, in pixels on a 900 pixel tall screen.")]
    public float relSpeedWidth = 360f;
    [Tooltip("Casing Padding: The thickness of the panel casing around the screen inside it, in pixels on a 900 pixel tall screen. The sky is drawn inside the main panel's casing.")]
    public float casingPadding = 7f;
}

public class HudLayout : MonoBehaviour
{
    [Tooltip("Metrics: The proportions of the panels. All sizes are for a 900 pixel tall screen and scale with the screen height.")]
    public HudMetrics metrics = new HudMetrics();

    private static HudLayout _active;
    private static readonly HudMetrics _fallback = new HudMetrics();

    private static HudMetrics Metrics { get { return _active != null ? _active.metrics : _fallback; } }

    private void OnEnable() { _active = this; }
    private void OnDisable() { if (_active == this) _active = null; }

    /// <summary>The window the sky is drawn into: the main panel without its casing.</summary>
    public static Rect View
    {
        get
        {
            Rect r = PanelRect(HudPanel.Main);
            float pad = Metrics.casingPadding * Scale;
            float w = Mathf.Max(1f, r.width - pad * 2f), h = Mathf.Max(1f, r.height - pad * 2f);
            return new Rect(r.x + pad, r.y + pad, w, h);
        }
    }

    /// <summary>Screen pixels per layout unit. The layout is drawn for a 900 pixel tall screen and scales with the height.</summary>
    public static float Scale { get { return Mathf.Max(0.1f, Screen.height / 900f); } }

    /// <summary>The outer rectangle of a panel, casing included.</summary>
    public static Rect PanelRect(HudPanel panel)
    {
        HudMetrics m = Metrics;
        float s = Scale;
        float W = Screen.width, H = Screen.height;
        float margin = m.margin * s, gap = m.gap * s;
        float rightW = m.rightColumnWidth * s, bottomH = m.bottomRowHeight * s;
        float topH = Mathf.Max(1f, H - margin * 2f - gap - bottomH);
        float mainW = Mathf.Max(1f, W - margin * 2f - gap - rightW);

        float colX = margin + mainW + gap;
        float timeH = Mathf.Min(m.timePanelHeight * s, topH * 0.5f);
        float rowY = margin + topH + gap;
        float gaugeW = m.gaugeBlockWidth * s, relW = m.relSpeedWidth * s;
        float gaugeH = Mathf.Max(1f, (bottomH - gap * 2f) / 3f);
        float shipW = Mathf.Max(1f, W - margin * 2f - gap * 2f - gaugeW - relW);

        switch (panel)
        {
            case HudPanel.Main: return new Rect(margin, margin, mainW, topH);
            case HudPanel.Time: return new Rect(colX, margin, rightW, timeH);
            case HudPanel.Target: return new Rect(colX, margin + timeH + gap, rightW, Mathf.Max(1f, topH - timeH - gap));
            case HudPanel.Battery: return new Rect(margin, rowY, gaugeW, gaugeH);
            case HudPanel.Shield: return new Rect(margin, rowY + gaugeH + gap, gaugeW, gaugeH);
            case HudPanel.Throttle: return new Rect(margin, rowY + (gaugeH + gap) * 2f, gaugeW, gaugeH);
            case HudPanel.Ship: return new Rect(margin + gaugeW + gap, rowY, shipW, bottomH);
            default: return new Rect(W - margin - relW, rowY, relW, bottomH);
        }
    }
}
