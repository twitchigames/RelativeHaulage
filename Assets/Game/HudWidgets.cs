using System;
using UnityEngine;
using UnityEngine.UIElements;
using RelativisticTrader.Core;

/// <summary>Colours and text helpers shared by the cockpit panels.</summary>
public static class HudStyle
{
    public static readonly Color Bright = new Color32(0x7d, 0xff, 0xb0, 255);
    public static readonly Color Mid = new Color32(0x3f, 0xcf, 0x80, 255);
    public static readonly Color Dim = new Color32(0x3f, 0xae, 0x6b, 255);

    public static readonly Color Rim = new Color32(0x1c, 0x7a, 0x45, 255);
    public static readonly Color Track = new Color32(0x0a, 0x1a, 0x10, 255);
    public static readonly Color ScreenFill = new Color32(0x03, 0x09, 0x05, 255);
    public static readonly Color Casing = new Color32(0x0c, 0x1a, 0x14, 255);
    public static readonly Color Backdrop = new Color32(0x02, 0x07, 0x06, 255);
    public static readonly Color Warn = new Color32(0xff, 0x8a, 0x1f, 255);

    public static Font Title;       // Orbitron, for the panel titles
    public static Font TitleBold;   // Orbitron Bold
    public static Font Mono;        // Share Tech Mono, for the numbers

    /// <summary>Takes the fonts from Resources. Without them the panels use the default font.</summary>
    public static void LoadFonts()
    {
        HudFonts fonts = Resources.Load<HudFonts>(HudFonts.ResourceName);
        if (fonts == null) { Debug.LogWarning("The fonts of the panels are missing from Resources, so the panels use the default font."); return; }
        Title = fonts.title;
        TitleBold = fonts.titleBold;
        Mono = fonts.mono;
    }

    /// <summary>A single line of text with no margins or padding, ready to drop into a row.</summary>
    public static Label Text(string text, float size, Color colour, Font font, TextAnchor align, float letterSpacing)
    {
        Label l = new Label(text);
        l.pickingMode = PickingMode.Ignore;
        l.style.fontSize = size;
        l.style.color = colour;
        if (font != null) l.style.unityFont = font;
        l.style.unityTextAlign = align;
        l.style.letterSpacing = letterSpacing;
        l.style.whiteSpace = WhiteSpace.NoWrap;
        l.style.overflow = Overflow.Hidden;
        l.style.marginLeft = 0f; l.style.marginRight = 0f; l.style.marginTop = 0f; l.style.marginBottom = 0f;
        l.style.paddingLeft = 0f; l.style.paddingRight = 0f; l.style.paddingTop = 0f; l.style.paddingBottom = 0f;
        return l;
    }

    /// <summary>A panel title: small spaced capitals in Orbitron.</summary>
    public static Label TitleLabel(string text)
    {
        return Text(text, 11f, Mid, Title, TextAnchor.MiddleLeft, 2.2f);
    }

    /// <summary>A number or short phrase in Share Tech Mono.</summary>
    public static Label MonoLabel(string text, float size, Color colour, TextAnchor align)
    {
        return Text(text, size, colour, Mono, align, 0f);
    }

    /// <summary>A thin dark-green line across a panel, under its title.</summary>
    public static VisualElement Hairline(float marginTop, float marginBottom)
    {
        VisualElement v = new VisualElement();
        v.pickingMode = PickingMode.Ignore;
        v.style.height = 1f;
        v.style.flexShrink = 0f;
        v.style.backgroundColor = Rim;
        v.style.marginTop = marginTop;
        v.style.marginBottom = marginBottom;
        return v;
    }

    public static void SetText(Label l, string text)
    {
        if (l != null && l.text != text) l.text = text;
    }

    /// <summary>Blends along a list of colour stops. positions run from 0 to 1.</summary>
    public static Color Blend(float t, float[] positions, Color[] colours)
    {
        if (t <= positions[0]) return colours[0];
        for (int i = 1; i < positions.Length; i++)
        {
            if (t <= positions[i])
            {
                float k = (t - positions[i - 1]) / Mathf.Max(1e-6f, positions[i] - positions[i - 1]);
                return Color.Lerp(colours[i - 1], colours[i], k);
            }
        }
        return colours[colours.Length - 1];
    }

    private static readonly float[] Stops = { 0f, 0.45f, 1f };
    private static readonly Color[] BatteryColours = { new Color32(0xd6, 0x2d, 0x20, 255), new Color32(0xff, 0x8a, 0x1f, 255), new Color32(0xff, 0xe9, 0x4a, 255) };
    private static readonly Color[] ShieldColours = { new Color32(0x06, 0x20, 0x4a, 255), new Color32(0x16, 0x64, 0xc4, 255), new Color32(0x7f, 0xd0, 0xff, 255) };

    /// <summary>Red when low, through orange, to yellow when full.</summary>
    public static Color BatteryColour(float t) { return Blend(t, Stops, BatteryColours); }

    /// <summary>Dark blue to light blue.</summary>
    public static Color ShieldColour(float t) { return Blend(t, Stops, ShieldColours); }

    /// <summary>A flat green.</summary>
    public static Color GreenColour(float t) { return new Color32(0x3f, 0xe0, 0x7e, 255); }
}

/// <summary>
/// A panel in a chamfered dark green-grey casing like the edge of a CRT, with a flat screen inside and bright corner
/// brackets. Put the contents in <see cref="Content"/>. A panel with a hole shows what is behind its screen, which is how
/// the main view lets the sky through.
/// </summary>
public class CasedPanel : VisualElement
{
    public const float Chamfer = 10f;
    public const float Pad = 7f;

    public readonly VisualElement Content;
    public bool HoleInScreen;

    /// <summary>The colour of the thin line round the screen. Time warp will tint this.</summary>
    public Color RimColour = HudStyle.Rim;

    /// <summary>The colour of the corner brackets.</summary>
    public Color BracketColour = HudStyle.Bright;

    /// <summary>Change the casing's light colours, such as to show the time rate. Redraws only when they change.</summary>
    public void SetTint(Color rim, Color bracket)
    {
        if (rim == RimColour && bracket == BracketColour) return;
        RimColour = rim;
        BracketColour = bracket;
        MarkDirtyRepaint();
    }

    public CasedPanel()
    {
        pickingMode = PickingMode.Ignore;
        style.position = Position.Absolute;

        Content = new VisualElement();
        Content.pickingMode = PickingMode.Ignore;
        Content.style.position = Position.Absolute;
        Content.style.left = Pad; Content.style.top = Pad; Content.style.right = Pad; Content.style.bottom = Pad;
        Content.style.overflow = Overflow.Hidden;
        Add(Content);

        generateVisualContent += Draw;
    }

    private static void Box(Painter2D p, float x, float y, float w, float h)
    {
        p.MoveTo(new Vector2(x, y));
        p.LineTo(new Vector2(x + w, y));
        p.LineTo(new Vector2(x + w, y + h));
        p.LineTo(new Vector2(x, y + h));
        p.ClosePath();
    }

    private static void Bracket(Painter2D p, Vector2 corner, float dx, float dy, float len)
    {
        p.BeginPath();
        p.MoveTo(new Vector2(corner.x, corner.y + dy * len));
        p.LineTo(corner);
        p.LineTo(new Vector2(corner.x + dx * len, corner.y));
        p.Stroke();
    }

    private void Draw(MeshGenerationContext mgc)
    {
        Painter2D p = mgc.painter2D;
        float w = contentRect.width, h = contentRect.height;
        if (w < 4f * Pad || h < 4f * Pad) return;
        float c = Mathf.Min(Chamfer, Mathf.Min(w, h) * 0.3f);
        float sx = Pad, sy = Pad, sw = w - Pad * 2f, sh = h - Pad * 2f;

        // The casing: the chamfered outline with the screen cut out of it.
        p.fillColor = HudStyle.Casing;
        p.BeginPath();
        p.MoveTo(new Vector2(c, 0f));
        p.LineTo(new Vector2(w - c, 0f));
        p.LineTo(new Vector2(w, c));
        p.LineTo(new Vector2(w, h - c));
        p.LineTo(new Vector2(w - c, h));
        p.LineTo(new Vector2(c, h));
        p.LineTo(new Vector2(0f, h - c));
        p.LineTo(new Vector2(0f, c));
        p.ClosePath();
        Box(p, sx, sy, sw, sh);
        p.Fill(FillRule.OddEven);

        // The outer edge.
        p.strokeColor = RimColour;
        p.lineWidth = 1.5f;
        p.BeginPath();
        p.MoveTo(new Vector2(c, 0f));
        p.LineTo(new Vector2(w - c, 0f));
        p.LineTo(new Vector2(w, c));
        p.LineTo(new Vector2(w, h - c));
        p.LineTo(new Vector2(w - c, h));
        p.LineTo(new Vector2(c, h));
        p.LineTo(new Vector2(0f, h - c));
        p.LineTo(new Vector2(0f, c));
        p.ClosePath();
        p.Stroke();

        // The screen.
        if (!HoleInScreen)
        {
            p.fillColor = HudStyle.ScreenFill;
            p.BeginPath();
            Box(p, sx, sy, sw, sh);
            p.Fill();
        }
        p.strokeColor = RimColour;
        p.lineWidth = 1f;
        p.BeginPath();
        Box(p, sx, sy, sw, sh);
        p.Stroke();

        // Bright corner brackets on the screen.
        float len = Mathf.Min(12f, Mathf.Min(sw, sh) * 0.3f);
        p.strokeColor = BracketColour;
        p.lineWidth = 2f;
        Bracket(p, new Vector2(sx, sy), 1f, 1f, len);
        Bracket(p, new Vector2(sx + sw, sy), -1f, 1f, len);
        Bracket(p, new Vector2(sx, sy + sh), 1f, -1f, len);
        Bracket(p, new Vector2(sx + sw, sy + sh), -1f, -1f, len);
    }
}

/// <summary>The dark ground behind the panels: four strips round a window, so that what lies behind the window shows through.</summary>
public class HudBackdrop : VisualElement
{
    private readonly VisualElement[] _strips = new VisualElement[4];
    private Rect _outer, _window;

    public HudBackdrop()
    {
        pickingMode = PickingMode.Ignore;
        for (int i = 0; i < _strips.Length; i++)
        {
            _strips[i] = new VisualElement { pickingMode = PickingMode.Ignore };
            _strips[i].style.backgroundColor = HudStyle.Backdrop;
            Add(_strips[i]);
        }
    }

    public void Place(Rect outer, Rect window)
    {
        if (outer == _outer && window == _window) return;
        _outer = outer;
        _window = window;
        HudDocument.Place(_strips[0], Rect.MinMaxRect(outer.xMin, outer.yMin, outer.xMax, window.yMin));
        HudDocument.Place(_strips[1], Rect.MinMaxRect(outer.xMin, window.yMax, outer.xMax, outer.yMax));
        HudDocument.Place(_strips[2], Rect.MinMaxRect(outer.xMin, window.yMin, window.xMin, window.yMax));
        HudDocument.Place(_strips[3], Rect.MinMaxRect(window.xMax, window.yMin, outer.xMax, window.yMax));
    }
}

/// <summary>A horizontal gauge: a dark track with a coloured fill up to a level, the colour changing along the bar.</summary>
public class GaugeBar : VisualElement
{
    private readonly Func<float, Color> _colour;
    private readonly bool _ghost;
    private float _level;
    private int _litShown = -1;

    // The fill is drawn in bands at least this wide, and never more than this many, so a bar costs a few dozen shapes, not hundreds.
    private const float BandPixels = 4f;
    private const int MaxBands = 96;

    private static int BandCount(float width)
    {
        return Mathf.Clamp(Mathf.CeilToInt((width - 2f) / BandPixels), 1, MaxBands);
    }

    /// <param name="colour">The colour at a position along the bar, 0 at the left and 1 at the right.</param>
    /// <param name="ghost">Also draw the whole bar, dimly, behind the fill, so the scale can be seen.</param>
    public GaugeBar(Func<float, Color> colour, bool ghost)
    {
        _colour = colour;
        _ghost = ghost;
        pickingMode = PickingMode.Ignore;
        generateVisualContent += Draw;
    }

    public void Set(float level)
    {
        level = Mathf.Clamp01(level);
        _level = level;
        // Redraw only when the number of lit bands changes, which is the most the eye can see.
        int lit = Mathf.RoundToInt(level * BandCount(contentRect.width));
        if (lit == _litShown) return;
        _litShown = lit;
        MarkDirtyRepaint();
    }

    private static void Box(Painter2D p, float x, float y, float w, float h)
    {
        p.BeginPath();
        p.MoveTo(new Vector2(x, y));
        p.LineTo(new Vector2(x + w, y));
        p.LineTo(new Vector2(x + w, y + h));
        p.LineTo(new Vector2(x, y + h));
        p.ClosePath();
    }

    private void Draw(MeshGenerationContext mgc)
    {
        Painter2D p = mgc.painter2D;
        float w = contentRect.width, h = contentRect.height;
        if (w < 4f || h < 3f) return;

        p.fillColor = HudStyle.Track;
        Box(p, 0f, 0f, w, h);
        p.Fill();

        // The fill is drawn as bands, each its own colour, which gives the gradient. Neighbouring bands of the same colour,
        // such as a flat-coloured bar, are drawn as one shape.
        float inner = w - 2f;
        int n = BandCount(w);
        float sw = inner / n;
        int lit = Mathf.RoundToInt(_level * n);
        int runStart = 0;
        Color runColour = Color.clear;
        bool inRun = false;
        for (int i = 0; i <= n; i++)
        {
            bool on = i < lit;
            bool draw = i < n && (on || _ghost);
            Color col = Color.clear;
            if (draw)
            {
                col = _colour((i + 0.5f) / n);
                if (!on) col.a = 0.3f;
            }
            if (inRun && (!draw || col != runColour))
            {
                p.fillColor = runColour;
                Box(p, 1f + runStart * sw, 1f, (i - runStart) * sw + 0.4f, h - 2f);
                p.Fill();
                inRun = false;
            }
            if (draw && !inRun)
            {
                runStart = i;
                runColour = col;
                inRun = true;
            }
        }

        p.strokeColor = HudStyle.Rim;
        p.lineWidth = 1f;
        Box(p, 0.5f, 0.5f, w - 1f, h - 1f);
        p.Stroke();
    }
}

/// <summary>
/// The big picture in the target panel: a slowly turning wireframe solid in the owner's colour for a station, or a lit
/// disc in the star's own colour for a star. Draws nothing when there is no target.
/// </summary>
public class TargetIcon : VisualElement
{
    private enum Mode { None, Station, Star }

    private Mode _mode = Mode.None;
    private float _starFraction = 0.2f;
    private PlatonicSolid _solid;
    private SolidKind _kind;
    private Color _colour = Color.white;
    private float _phase;
    private int _stationIndex = -1;

    // A turning icon is redrawn this often. Every redraw rebuilds the wireframe's mesh, which is the costliest thing the HUD
    // does, and a slow turn looks the same at 20 a second as at 60.
    private const float TurnRedrawSeconds = 1f / 20f;
    private float _lastTurnRedraw;

    // Working space for DrawStation, kept so a redraw does not allocate.
    private Vector2[] _points = new Vector2[0];
    private bool[] _facing = new bool[0];

    public TargetIcon()
    {
        pickingMode = PickingMode.Ignore;
        generateVisualContent += Draw;
    }

    public void ShowNone()
    {
        if (_mode == Mode.None) return;
        _mode = Mode.None;
        MarkDirtyRepaint();
    }

    public void ShowStation(SolidKind kind, Color colour, int stationIndex)
    {
        // This is called every frame while a station is targeted, so do nothing unless something about it changed.
        if (_mode == Mode.Station && _kind == kind && _colour == colour && _stationIndex == stationIndex) return;
        _mode = Mode.Station;
        _kind = kind;
        _solid = PlatonicSolid.Of(kind);
        _colour = colour;
        _stationIndex = stationIndex;
        _phase = (stationIndex * 137.5f) % 360f;
        MarkDirtyRepaint();
    }

    /// <summary>A star disc whose size follows the star's radius in solar radii, on a log scale.</summary>
    public void ShowStar(Color colour, double radiusSolar)
    {
        float t = Mathf.Clamp01((float)((System.Math.Log10(System.Math.Max(radiusSolar, 1e-3)) + 1.0) / 4.0));   // 0.1 to 1000 solar radii
        float fraction = 0.08f + 0.18f * t;
        if (_mode == Mode.Star && _colour == colour && Mathf.Approximately(_starFraction, fraction)) return;
        _mode = Mode.Star;
        _colour = colour;
        _starFraction = fraction;
        MarkDirtyRepaint();
    }

    private static void Disc(Painter2D p, Vector2 centre, float radius, Color colour)
    {
        const int sides = 40;
        p.fillColor = colour;
        p.BeginPath();
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            Vector2 pt = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
        }
        p.ClosePath();
        p.Fill();
    }

    private void Draw(MeshGenerationContext mgc)
    {
        if (_mode == Mode.None) return;
        Painter2D p = mgc.painter2D;
        float w = contentRect.width, h = contentRect.height;
        if (w < 8f || h < 8f) return;
        Vector2 centre = new Vector2(w * 0.5f, h * 0.5f);
        float size = Mathf.Min(w, h);

        if (_mode == Mode.Star) DrawStar(p, centre, size * _starFraction);
        else DrawStation(p, centre, size * 0.40f);
    }

    // A disc that is darker at the edge and brighter in the middle, with a faint glow round it.
    private void DrawStar(Painter2D p, Vector2 centre, float radius)
    {
        const int glowSteps = 6;
        for (int i = 0; i < glowSteps; i++)
        {
            float k = i / (float)(glowSteps - 1);                  // 0 outermost, 1 innermost
            Color c = _colour;
            c.a = Mathf.Lerp(0.02f, 0.10f, k);
            Disc(p, centre, radius * Mathf.Lerp(1.9f, 1.08f, k), c);
        }

        const int bodySteps = 10;
        Color limb = Color.Lerp(Color.black, _colour, 0.55f);
        Color core = Color.Lerp(_colour, Color.white, 0.35f);
        for (int i = 0; i < bodySteps; i++)
        {
            float k = i / (float)(bodySteps - 1);                  // 0 at the edge, 1 in the middle
            Color c = Color.Lerp(limb, core, Mathf.Sqrt(k));
            c.a = 1f;
            Disc(p, centre, radius * (1f - k * 0.93f), c);
        }
    }

    // The same turning wireframe as the station icons in the sky, drawn big.
    private void DrawStation(Painter2D p, Vector2 centre, float radius)
    {
        float spin = Time.unscaledTime * 25f;
        Quaternion q = Quaternion.AngleAxis(spin + _phase, new Vector3(0.3f, 1f, 0.2f).normalized) * Quaternion.Euler(20f, 0f, 0f);
        PlatonicSolid s = _solid;

        if (_points.Length != s.Vertices.Length) _points = new Vector2[s.Vertices.Length];
        if (_facing.Length != s.FaceNormals.Length) _facing = new bool[s.FaceNormals.Length];
        Vector2[] pts = _points;
        bool[] facing = _facing;

        for (int i = 0; i < pts.Length; i++)
        {
            Vector3 v = q * new Vector3((float)s.Vertices[i].X, (float)s.Vertices[i].Y, (float)s.Vertices[i].Z);
            pts[i] = centre + new Vector2(v.x, -v.y) * radius;
        }

        for (int f = 0; f < facing.Length; f++)
        {
            Vector3 fn = q * new Vector3((float)s.FaceNormals[f].X, (float)s.FaceNormals[f].Y, (float)s.FaceNormals[f].Z);
            facing[f] = fn.z > 0f;   // the viewer is on the +z side
        }

        // Two strokes, not one per edge: the far edges first and dim, then the near edges on top. Each is a single path of
        // separate segments, which costs far less to turn into a mesh than thirty small strokes.
        p.lineWidth = 2.8f;
        for (int pass = 0; pass < 2; pass++)
        {
            Color c = _colour;
            c.a = pass == 1 ? 1f : 0.3f;
            p.strokeColor = c;
            p.BeginPath();
            bool any = false;
            for (int e = 0; e < s.EdgeCount; e++)
            {
                bool near = false;
                foreach (int f in s.EdgeFaces[e]) if (facing[f]) { near = true; break; }
                if (near != (pass == 1)) continue;
                p.MoveTo(pts[s.Edges[e, 0]]);
                p.LineTo(pts[s.Edges[e, 1]]);
                any = true;
            }
            if (any) p.Stroke();
        }
    }

    /// <summary>Called every frame: a station icon turns, so it needs redrawing, but only as often as the turn can be seen.</summary>
    public void Tick()
    {
        if (_mode != Mode.Station) return;
        float now = Time.unscaledTime;
        if (now - _lastTurnRedraw < TurnRedrawSeconds) return;
        _lastTurnRedraw = now;
        MarkDirtyRepaint();
    }
}
