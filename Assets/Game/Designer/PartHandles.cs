using System;
using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The minus and plus that float next to the chosen part: a step for each click, and on and on while held. A long part has them
/// at both of its ends, to change its length on that side.
/// </summary>
public sealed class PartHandles
{
    private const float Reach = 40f, SignSize = 32f;           // on a 900 pixel tall screen
    private const float FirstWait = 0.35f, NextWait = 0.17f;   // seconds between steps while held
    private const int StepsWithShift = 5;

    /// <summary>One minus and plus: what it changes, and which end of the part seems to stay in place (null for the whole part).</summary>
    private sealed class Handle
    {
        public PartOption Option;
        public string Still;
        public Vector2 Centre;
    }

    private readonly DesignerScreen _screen;
    private List<Handle> _handles = new List<Handle>();
    private string _part;
    private Vector2 _mouse;

    private Handle _held;
    private int _direction;
    private float _nextStep;
    private object _hold;     // the same object for as long as the button is down, so that undo takes it all back at once

    public PartHandles(DesignerScreen screen) { _screen = screen; }

    /// <summary>Whether a place is on the signs. Places are in the sizes of the panels, counted from the top left.</summary>
    public bool Covers(Vector2 at) { return _held != null || Find(at) != null; }

    public void Hide() { _handles.Clear(); _part = null; _held = null; }

    /// <summary>Places the signs for a part inside free, the space between the panels, and follows the mouse.</summary>
    public void Update(PlacedPart part, Rect free, DesignerMouse mouse, DesignView view)
    {
        // While the mouse is on the signs they stay put, so that one can click plus, plus, plus although the part grows.
        bool stay = _part == part.Part.Id && Covers(mouse.At);
        if (!stay) { _handles = Place(part, free, view); _part = part.Part.Id; }
        _mouse = mouse.At;
        if (!mouse.IsDown) _held = null;
        if (mouse.WasPressed && mouse.IsFree) Press(mouse);
        else if (_held != null && Time.unscaledTime >= _nextStep)
        {
            Step(mouse.IsShiftDown);
            _nextStep = Time.unscaledTime + NextWait;
        }
    }

    // ---- The mouse ----

    private Handle Find(Vector2 at)
    {
        foreach (Handle handle in _handles) if (Mathf.Abs(at.x - handle.Centre.x) < Reach + SignSize * 0.6f && Mathf.Abs(at.y - handle.Centre.y) < SignSize * 0.7f) return handle;
        return null;
    }

    private void Press(DesignerMouse mouse)
    {
        _held = Find(mouse.At);
        if (_held == null) return;
        _direction = mouse.At.x < _held.Centre.x ? -1 : 1;
        _hold = new object();
        Step(mouse.IsShiftDown);
        _nextStep = Time.unscaledTime + FirstWait;
    }

    private void Step(bool large)
    {
        PlacedPart part = _screen.ChosenPart;
        double now = PartsLibrary.Find(part.Part.Type).Complete(part.Part.Options)[_held.Option.Key], next = PartSizing.Next(_held.Option, now, _direction * (large ? StepsWithShift : 1));
        if (next != now) _screen.ResizeChosen(_held.Option, next, _held.Still, _hold);
    }

    // ---- Where they go ----

    private static List<Handle> Place(PlacedPart part, Rect free, DesignView view)
    {
        var handles = new List<Handle>();
        PartType type = PartsLibrary.Find(part.Part.Type);
        PartOption length = PartSizing.LengthOf(type), size = type.Options[0];   // the main size comes first
        PartSocket one = null, other = null;
        bool isLong = length != null && PartSizing.TryGetEnds(part.Shape, out one, out other);
        if (isLong)
        {
            Vector3 a = view.ToPanel(part.Placement.Point(one.At)), b = view.ToPanel(part.Placement.Point(other.At));
            Vector2 outward = ((Vector2)a - (Vector2)b).normalized * Reach * 1.4f;
            if (a.z > 0f) handles.Add(new Handle { Option = length, Still = other.Name, Centre = Inside(free, (Vector2)a + outward) });
            if (b.z > 0f) handles.Add(new Handle { Option = length, Still = one.Name, Centre = Inside(free, (Vector2)b - outward) });
        }
        Rect outline;
        if ((!isLong || size != length) && TryGetOutline(part, view, out outline))
            handles.Add(new Handle { Option = size, Centre = Inside(free, new Vector2(outline.center.x, outline.yMin - SignSize)) });
        return handles;
    }

    private static Vector2 Inside(Rect free, Vector2 at)
    {
        const float Aside = Reach + SignSize, Above = SignSize;
        return new Vector2(Mathf.Clamp(at.x, free.xMin + Aside, free.xMax - Aside), Mathf.Clamp(at.y, free.yMin + Above, free.yMax - Above));
    }

    private static bool TryGetOutline(PlacedPart part, DesignView view, out Rect outline)
    {
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        foreach (PartFace face in part.Faces)
        {
            Vector3 at = view.ToPanel(part.Placement.Point(face.Corners[0]));
            if (at.z <= 0f) continue;
            left = Mathf.Min(left, at.x);
            right = Mathf.Max(right, at.x);
            top = Mathf.Min(top, at.y);
            bottom = Mathf.Max(bottom, at.y);
        }
        outline = Rect.MinMaxRect(left, top, right, bottom);
        return left <= right;
    }

    // ---- Drawing ----

    private static double SizeOf(Handle handle, PlacedPart part) { return PartsLibrary.Find(part.Part.Type).Complete(part.Part.Options)[handle.Option.Key]; }

    /// <summary>The sizes, between the signs.</summary>
    public void Write(HandleLayer layer, PlacedPart part) { foreach (Handle handle in _handles) layer.Write(SizeOf(handle, part).ToString("0.#"), handle.Centre, Color.white); }

    public void Draw(HandleInk ink, PlacedPart part)
    {
        foreach (Handle handle in _handles)
        {
            double size = SizeOf(handle, part);
            bool isUnder = _held == handle || (_held == null && Find(_mouse) == handle);
            int side = _held == handle ? _direction : _mouse.x < handle.Centre.x ? -1 : 1;
            DrawSign(ink, handle.Centre - new Vector2(Reach, 0f), false, PartSizing.CanShrink(handle.Option, size), isUnder && side < 0);
            DrawSign(ink, handle.Centre + new Vector2(Reach, 0f), true, PartSizing.CanGrow(handle.Option, size), isUnder && side > 0);
        }
    }

    private static void DrawSign(HandleInk pen, Vector2 centre, bool isPlus, bool isAllowed, bool isUnder)
    {
        Color ink = !isAllowed ? HandleInk.Off : isUnder ? Color.white : HandleInk.Calm;
        foreach (bool isShade in new[] { true, false })   // a dark edge first, so that the sign can be read on anything
        {
            float half = SignSize * 0.36f + (isShade ? 2f : 0f), thick = isShade ? 10f : 6f;
            Color colour = isShade ? HandleInk.Shade : ink;
            pen.Line(centre - new Vector2(half, 0f), centre + new Vector2(half, 0f), thick, colour);
            if (isPlus) pen.Line(centre - new Vector2(0f, half), centre + new Vector2(0f, half), thick, colour);
        }
    }
}
