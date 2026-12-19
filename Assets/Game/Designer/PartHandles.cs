using System;
using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The round arrows that float next to the chosen part: the left one makes it smaller and the right one larger, a step for each
/// click and on and on while held. A long part has them at both of its ends, to change its length on that side.
/// </summary>
public sealed class PartHandles
{
    private const float Radius = 30f, Reach = 46f, SignSize = 30f;   // on a 900 pixel tall screen
    private const float FirstWait = 0.35f, NextWait = 0.11f;         // seconds between steps while held
    private const int StepsWithShift = 5;

    private static readonly Color Calm = new Color(0.42f, 0.78f, 1f), Under = Color.white, Off = new Color(0.5f, 0.55f, 0.6f, 0.6f);

    /// <summary>One pair of arrows: what it changes, and which end of the part seems to stay in place (null for the whole part).</summary>
    private sealed class Handle
    {
        public PartOption Option;
        public string Still;
        public Vector2 Centre;
    }

    private readonly DesignerScreen _screen;
    private readonly Texture2D _smaller = ArcPicture.Make(true), _larger = ArcPicture.Make(false);
    private List<Handle> _handles = new List<Handle>();
    private string _part;
    private GUIStyle _sign, _size;

    private Handle _held;
    private int _direction;
    private float _nextStep;
    private object _hold;     // the same object for as long as the button is down, so that undo takes it all back at once

    public PartHandles(DesignerScreen screen) { _screen = screen; }

    /// <summary>Whether a place is on the arrows. Places are in the sizes of the panels, counted from the top left.</summary>
    public bool Covers(Vector2 at) { return _held != null || Find(at) != null; }

    /// <summary>Draws the arrows inside free, the space between the panels. toPanel turns a place in the design into a place on the panels.</summary>
    public void Draw(Rect free, Func<Vec3, Vector3> toPanel)
    {
        PlacedPart part = _screen.ChosenPart;
        if (part == null) { _handles.Clear(); _part = null; _held = null; return; }
        EnsureStyles();
        Event now = Event.current;
        // While the mouse is on the arrows they stay put, so that one can click plus, plus, plus although the part grows.
        bool stay = _part == part.Part.Id && Covers(now.mousePosition);
        if (now.type == EventType.Layout && !stay) { _handles = Place(part, free, toPanel); _part = part.Part.Id; }
        ReadMouse(now);
        if (now.type != EventType.Repaint) return;
        Dictionary<string, double> sizes = PartsLibrary.Find(part.Part.Type).Complete(part.Part.Options);
        foreach (Handle handle in _handles) Draw(handle, sizes[handle.Option.Key], now.mousePosition);
    }

    // ---- The mouse ----

    private Handle Find(Vector2 at)
    {
        foreach (Handle handle in _handles) if ((at - handle.Centre).magnitude < Reach + SignSize * 0.5f) return handle;
        return null;
    }

    private void ReadMouse(Event now)
    {
        if (now.type == EventType.MouseDown && now.button == 0)
        {
            _held = Find(now.mousePosition);
            if (_held == null) return;
            _direction = now.mousePosition.x < _held.Centre.x ? -1 : 1;
            _hold = new object();
            Step(now.shift);
            _nextStep = Time.unscaledTime + FirstWait;
            now.Use();
        }
        else if (now.rawType == EventType.MouseUp) _held = null;
        else if (now.type == EventType.Repaint && _held != null && Time.unscaledTime >= _nextStep)
        {
            Step(now.shift);
            _nextStep = Time.unscaledTime + NextWait;
        }
    }

    private void Step(bool large)
    {
        PlacedPart part = _screen.ChosenPart;
        double now = PartsLibrary.Find(part.Part.Type).Complete(part.Part.Options)[_held.Option.Key], next = PartSizing.Next(_held.Option, now, _direction * (large ? StepsWithShift : 1));
        if (next != now) _screen.ResizeChosen(_held.Option, next, _held.Still, _hold);
    }

    // ---- Where they go ----

    private static List<Handle> Place(PlacedPart part, Rect free, Func<Vec3, Vector3> toPanel)
    {
        var handles = new List<Handle>();
        PartType type = PartsLibrary.Find(part.Part.Type);
        PartOption length = PartSizing.LengthOf(type), size = type.Options[0];   // the main size comes first
        PartSocket one, other;
        bool isLong = length != null && PartSizing.TryGetEnds(part.Shape, out one, out other);
        if (isLong)
        {
            PartSizing.TryGetEnds(part.Shape, out one, out other);
            Vector3 a = toPanel(part.Placement.Point(one.At)), b = toPanel(part.Placement.Point(other.At));
            Vector2 outward = ((Vector2)a - (Vector2)b).normalized * Reach * 1.2f;
            if (a.z > 0f) handles.Add(new Handle { Option = length, Still = other.Name, Centre = Inside(free, (Vector2)a + outward) });
            if (b.z > 0f) handles.Add(new Handle { Option = length, Still = one.Name, Centre = Inside(free, (Vector2)b - outward) });
        }
        Rect outline;
        if ((!isLong || size != length) && TryGetOutline(part, toPanel, out outline))
            handles.Add(new Handle { Option = size, Centre = Inside(free, new Vector2(outline.xMax + Reach * 0.4f, outline.yMin - Reach * 0.2f)) });
        return handles;
    }

    private static Vector2 Inside(Rect free, Vector2 at)
    {
        const float Room = Reach + SignSize * 0.5f;
        return new Vector2(Mathf.Clamp(at.x, free.xMin + Room, free.xMax - Room), Mathf.Clamp(at.y, free.yMin + Room, free.yMax - Room));
    }

    private static bool TryGetOutline(PlacedPart part, Func<Vec3, Vector3> toPanel, out Rect outline)
    {
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        foreach (PartFace face in part.Faces)
        {
            Vector3 at = toPanel(part.Placement.Point(face.Corners[0]));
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

    private void Draw(Handle handle, double size, Vector2 mouse)
    {
        bool isUnder = _held == handle || (_held == null && Find(mouse) == handle);
        int side = _held == handle ? _direction : mouse.x < handle.Centre.x ? -1 : 1;
        var place = new Rect(handle.Centre.x - Radius * 1.4f, handle.Centre.y - Radius * 1.4f, Radius * 2.8f, Radius * 2.8f);
        Color before = GUI.color;
        GUI.color = !PartSizing.CanShrink(handle.Option, size) ? Off : isUnder && side < 0 ? Under : Calm;
        GUI.DrawTexture(place, _smaller);
        Sign("\u2212", handle.Centre + new Vector2(-Radius * 1.25f, -Radius * 1.15f));
        GUI.color = !PartSizing.CanGrow(handle.Option, size) ? Off : isUnder && side > 0 ? Under : Calm;
        GUI.DrawTexture(place, _larger);
        Sign("+", handle.Centre + new Vector2(Radius * 1.25f, -Radius * 1.15f));
        GUI.color = Color.white;
        Text(size.ToString("0"), new Rect(handle.Centre.x - Radius, handle.Centre.y - 12f, Radius * 2f, 24f), _size);
        GUI.color = before;
    }

    private void Sign(string sign, Vector2 centre) { Text(sign, new Rect(centre.x - SignSize, centre.y - SignSize, SignSize * 2f, SignSize * 2f), _sign); }

    /// <summary>Text with a dark copy under it, so that it can be read on any background.</summary>
    private static void Text(string text, Rect place, GUIStyle style)
    {
        Color colour = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(place.x + 1.5f, place.y + 1.5f, place.width, place.height), text, style);
        GUI.color = colour;
        GUI.Label(place, text, style);
    }

    private void EnsureStyles()
    {
        if (_sign != null) return;
        _sign = new GUIStyle { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
        _size = new GUIStyle(_sign) { fontSize = 15 };
    }

    public void Dispose()
    {
        UnityEngine.Object.Destroy(_smaller);
        UnityEngine.Object.Destroy(_larger);
    }
}

/// <summary>Draws a half circle with an arrow head at both ends, white with a dark edge, so that it can take any colour.</summary>
public static class ArcPicture
{
    private const int Pixels = 168;
    private const float Circle = 60f, Line = 7f, HalfAngle = 0.95f, HeadLong = 17f, HeadWide = 13f, Shade = 5f;   // in pixels and radians

    public static Texture2D Make(bool left)
    {
        var picture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[Pixels * Pixels];
        for (int y = 0; y < Pixels; y++)
            for (int x = 0; x < Pixels; x++)
            {
                var at = new Vector2(x + 0.5f - Pixels * 0.5f, y + 0.5f - Pixels * 0.5f);
                if (left) at.x = -at.x;
                at.y = Mathf.Abs(at.y);   // the upper and the lower half are alike
                float outside = Mathf.Min(FromLine(at), FromHead(at)), white = Mathf.Clamp01(0.5f - outside), dark = Mathf.Clamp01(1f - outside / Shade) * 0.7f;
                pixels[y * Pixels + x] = new Color(white, white, white, Mathf.Max(white, dark));
            }
        picture.SetPixels(pixels);
        picture.Apply(true);
        return picture;
    }

    private static float FromLine(Vector2 at)
    {
        float angle = Mathf.Atan2(at.y, at.x);
        Vector2 closest = angle <= HalfAngle ? at.normalized * Circle : End * Circle;
        return (at - closest).magnitude - Line * 0.5f;
    }

    private static Vector2 End { get { return new Vector2(Mathf.Cos(HalfAngle), Mathf.Sin(HalfAngle)); } }

    private static float FromHead(Vector2 at)
    {
        Vector2 along = new Vector2(-End.y, End.x), from = at - End * Circle;
        float forward = Vector2.Dot(from, along), aside = Mathf.Abs(Vector2.Dot(from, End));
        float slope = Mathf.Sqrt(HeadLong * HeadLong + HeadWide * HeadWide);
        return Mathf.Max(-forward, (forward * HeadWide + aside * HeadLong - HeadLong * HeadWide) / slope);
    }
}
