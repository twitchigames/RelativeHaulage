using System;
using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The arrows that move the chosen part and the circles that turn it round its middle: red for X, green for Y and blue for Z.
/// They keep their size on the screen. A drag goes in steps, and without steps while Shift is held.
/// </summary>
public sealed class PartGizmo
{
    private const float CircleSize = 105f, ArrowStart = 22f, ArrowEnd = 120f, HeadLong = 22f, HeadWide = 10f, Near = 10f;   // on a 900 pixel tall screen
    private const int Pieces = 72;                  // of a circle
    private const double TurnStep = Math.PI / 12.0; // 15 degrees
    private const double MoveShare = 0.05;          // a step is at most this share of the size of the part
    private const float ShortestArrow = 0.2f;       // an arrow that points at the eye cannot be dragged

    private static readonly Color Picked = new Color(1f, 0.85f, 0.2f);

    private readonly DesignerScreen _screen;

    /// <summary>A drag from the moment the button went down.</summary>
    private sealed class Drag
    {
        public string Part;
        public bool IsTurn;
        public int Axis;
        public Vec3 Along, Centre;        // as they were when it began
        public double Start, Sofar, Step, Shown;
        public Vector2 Pressed, PerRadian; // for a circle seen from its edge: how the grabbed place moves on the panels
        public bool IsEdgeOn;
        public readonly object Hold = new object();
    }

    private Drag _drag;
    private int _under = -1;

    public PartGizmo(DesignerScreen screen) { _screen = screen; }

    public bool HoldsMouse { get { return _drag != null || _under >= 0; } }

    public void Hide() { _drag = null; _under = -1; }

    /// <summary>Follows the mouse. The handles can only be grabbed while the mouse is free, which means over the design.</summary>
    public void Update(PlacedPart part, bool isTurn, DesignerMouse mouse, DesignView view)
    {
        if (_drag != null && (_drag.Part != part.Part.Id || _drag.IsTurn != isTurn || !mouse.IsDown)) _drag = null;
        Vec3 centre = part.Placement.Point(part.Shape.Centre);
        if (view.ToPanel(centre).z <= 0f) { Hide(); return; }
        double unit = view.MetresPerUnit(centre);
        Vec3[] axes = AxesOf(part);
        _under = _drag != null ? _drag.Axis : !mouse.IsFree ? -1 : Find(mouse.At, isTurn, axes, centre, unit, view);
        if (mouse.WasPressed && _under >= 0) Begin(mouse.At, part, isTurn, axes, centre, unit, view);
        else if (_drag != null) Follow(mouse.At, mouse.IsShiftDown, view);
    }

    public void Draw(HandleInk ink, PlacedPart part, bool isTurn, DesignView view)
    {
        Vec3 centre = part.Placement.Point(part.Shape.Centre);
        if (view.ToPanel(centre).z <= 0f) return;
        double unit = view.MetresPerUnit(centre);
        Vec3[] axes = AxesOf(part);
        for (int i = 0; i < 3; i++)
            if (isTurn) DrawCircle(ink, axes[i], centre, unit, ColourOf(i), view); else DrawArrows(ink, axes[i], centre, unit, ColourOf(i), view);
    }

    /// <summary>How far the part has been dragged, above the handles.</summary>
    public void Write(HandleLayer layer, PlacedPart part, DesignView view)
    {
        const float Above = 45f;
        if (_drag == null) return;
        string text = _drag.IsTurn ? (_drag.Shown * 180.0 / Math.PI).ToString("0.#") + "\u00b0" : _drag.Shown.ToString("0.##") + " m";
        layer.Write(text, (Vector2)view.ToPanel(part.Placement.Point(part.Shape.Centre)) - new Vector2(0f, CircleSize + Above), Picked);
    }

    /// <summary>The axes of the part, or of the whole design. While a circle is dragged they stay as they were, so that it does not turn under the mouse.</summary>
    private Vec3[] AxesOf(PlacedPart part)
    {
        Vec3[] axes = _screen.State.Axes == AdjustAxes.Part ? new[] { part.Placement.X, part.Placement.Y, part.Placement.Z } : new[] { new Vec3(1, 0, 0), new Vec3(0, 1, 0), new Vec3(0, 0, 1) };
        if (_drag != null && _drag.IsTurn) axes[_drag.Axis] = _drag.Along;
        return axes;
    }

    private Color ColourOf(int axis) { return (_drag != null ? _drag.Axis : _under) == axis ? Picked : HandleInk.Axes[axis]; }

    // ---- The shapes ----

    private static Vector2[] CircleOf(Vec3 axis, Vec3 centre, double unit, DesignView view)
    {
        var places = new Vector2[Pieces + 1];
        for (int i = 0; i <= Pieces; i++) places[i] = view.ToPanel(HandleDrag.OnCircle(centre, axis, CircleSize * unit, AngleOf(i)));
        return places;
    }

    private static double AngleOf(int piece) { return 2.0 * Math.PI * piece / Pieces; }

    private static bool TryGetArrow(Vec3 axis, int side, Vec3 centre, double unit, DesignView view, out Vector2 from, out Vector2 to)
    {
        from = view.ToPanel(centre + axis * (side * ArrowStart * unit));
        to = view.ToPanel(centre + axis * (side * ArrowEnd * unit));
        return (to - from).magnitude > (ArrowEnd - ArrowStart) * ShortestArrow;
    }

    private static int Find(Vector2 mouse, bool isTurn, Vec3[] axes, Vec3 centre, double unit, DesignView view)
    {
        int best = -1;
        float closest = Near;
        for (int i = 0; i < 3; i++)
        {
            float away = float.MaxValue;
            if (isTurn)
            {
                Vector2[] circle = CircleOf(axes[i], centre, unit, view);
                for (int k = 0; k < Pieces; k++) away = Mathf.Min(away, Away(mouse, circle[k], circle[k + 1]));
            }
            else
                foreach (int side in new[] { -1, 1 })
                {
                    Vector2 from, to;
                    if (TryGetArrow(axes[i], side, centre, unit, view, out from, out to)) away = Mathf.Min(away, Away(mouse, from, to));
                }
            if (away < closest) { closest = away; best = i; }
        }
        return best;
    }

    private static float Away(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        return (p - (a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(1e-6f, d.sqrMagnitude)))).magnitude;
    }

    // ---- Dragging ----

    private void Begin(Vector2 mouse, PlacedPart part, bool isTurn, Vec3[] axes, Vec3 centre, double unit, DesignView view)
    {
        if (part.Part.At == null) { _screen.State.Message = "The first part stays in the middle. Build the others round it."; return; }
        var drag = new Drag { Part = part.Part.Id, IsTurn = isTurn, Axis = _under, Along = axes[_under], Centre = centre, Pressed = mouse };
        drag.Step = isTurn ? TurnStep : HandleDrag.NeatStep(Math.Max(0.1, part.Shape.Reach * 2.0 * MoveShare));
        Vec3 eye, look;
        view.LookThrough(mouse, out eye, out look);
        if (!isTurn) { if (!HandleDrag.TryAlong(eye, look, centre, drag.Along, out drag.Start)) return; }
        else if (!HandleDrag.TryAngle(eye, look, centre, drag.Along, out drag.Start)) BeginEdgeOn(drag, unit, view);
        _screen.State.Message = "";
        _drag = drag;
    }

    private static void BeginEdgeOn(Drag drag, double unit, DesignView view)
    {
        const double Little = 0.01;
        Vector2[] circle = CircleOf(drag.Along, drag.Centre, unit, view);
        int grabbed = 0;
        double nearest = double.MaxValue;
        for (int i = 0; i < Pieces; i++)
        {
            // Of the two sides of the circle that lie over each other, the one in front counts.
            Vector3 at = view.ToPanel(HandleDrag.OnCircle(drag.Centre, drag.Along, CircleSize * unit, AngleOf(i)));
            double score = (circle[i] - drag.Pressed).magnitude + at.z / unit * 0.1;
            if (score < nearest) { nearest = score; grabbed = i; }
        }
        Vector2 further = view.ToPanel(HandleDrag.OnCircle(drag.Centre, drag.Along, CircleSize * unit, AngleOf(grabbed) + Little));
        drag.PerRadian = (further - circle[grabbed]) / (float)Little;
        drag.IsEdgeOn = true;
    }

    private void Follow(Vector2 mouse, bool isFree, DesignView view)
    {
        Vec3 eye, look;
        view.LookThrough(mouse, out eye, out look);
        double now;
        if (!_drag.IsTurn) { if (HandleDrag.TryAlong(eye, look, _drag.Centre, _drag.Along, out now)) _drag.Sofar = now - _drag.Start; }
        else if (_drag.IsEdgeOn) _drag.Sofar = Vector2.Dot(mouse - _drag.Pressed, _drag.PerRadian) / Mathf.Max(1f, _drag.PerRadian.sqrMagnitude);
        else if (HandleDrag.TryAngle(eye, look, _drag.Centre, _drag.Along, out now)) { _drag.Sofar += HandleDrag.Between(_drag.Start, now); _drag.Start = now; }

        double wanted = isFree ? _drag.Sofar : HandleDrag.Snapped(_drag.Sofar, _drag.Step);
        if (wanted == _drag.Shown) return;
        _drag.Shown = wanted;
        if (_drag.IsTurn) _screen.TurnChosen(_drag.Along, wanted, _drag.Hold); else _screen.MoveChosen(_drag.Along * wanted, _drag.Hold);
    }

    // ---- Drawing ----

    private static void DrawCircle(HandleInk ink, Vec3 axis, Vec3 centre, double unit, Color colour, DesignView view)
    {
        const float Behind = 0.35f;   // how clear the far side is
        Vector2[] places = CircleOf(axis, centre, unit, view);
        float middle = view.ToPanel(centre).z;
        var inFront = new bool[Pieces];
        for (int i = 0; i < Pieces; i++) inFront[i] = view.ToPanel(HandleDrag.OnCircle(centre, axis, CircleSize * unit, AngleOf(i))).z <= middle;
        ink.Path(places, 6f, i => inFront[i] ? HandleInk.Shade : Color.clear);
        ink.Path(places, 3f, i => inFront[i] ? colour : new Color(colour.r, colour.g, colour.b, Behind));
    }

    private static void DrawArrows(HandleInk ink, Vec3 axis, Vec3 centre, double unit, Color colour, DesignView view)
    {
        foreach (int side in new[] { -1, 1 })
        {
            Vector2 from, to;
            if (!TryGetArrow(axis, side, centre, unit, view, out from, out to)) continue;
            Vector2 along = (to - from).normalized, across = new Vector2(-along.y, along.x);
            ink.Line(from, to, 7f, HandleInk.Shade);
            ink.Triangle(to + along * (HeadLong + 3f), to + across * (HeadWide + 3f) - along * 2f, to - across * (HeadWide + 3f) - along * 2f, HandleInk.Shade);
            ink.Line(from, to, 4f, colour);
            ink.Triangle(to + along * HeadLong, to + across * HeadWide, to - across * HeadWide, colour);
        }
    }
}
