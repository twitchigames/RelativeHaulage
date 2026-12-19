using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The card that pops up next to the chosen part: plus and minus for every size, and what can be done with the part. A long
/// part also has a plus and a minus at both of its ends, to make it longer to that side.
/// </summary>
public sealed class PartCard
{
    private const float Wide = 250f, Edge = 10f, Row = 36f, Round = 36f, Away = 26f, EndSize = 34f;
    private const int StepsWithShift = 5;

    private readonly DesignerScreen _screen;
    private readonly List<Rect> _covered = new List<Rect>();
    private Texture2D _back, _line;
    private GUIStyle _title, _name, _value, _button, _sign;

    public PartCard(DesignerScreen screen) { _screen = screen; }

    /// <summary>Whether a place is on the card. Places are in the sizes of the panels, counted from the top left.</summary>
    public bool Covers(Vector2 at)
    {
        foreach (Rect place in _covered) if (place.Contains(at)) return true;
        return false;
    }

    /// <summary>Draws the card inside free, the space between the panels. toPanel turns a place in the scene into a place on the screen.</summary>
    public void Draw(Rect free, System.Func<Vec3, Vector3> toPanel)
    {
        bool isLayout = Event.current.type == EventType.Layout;
        if (isLayout) _covered.Clear();
        PlacedPart part = _screen.ChosenPart;
        if (part == null) return;
        EnsureStyles();
        PartType type = PartsLibrary.Find(part.Part.Type);
        Dictionary<string, double> sizes = type.Complete(part.Part.Options);

        Rect around;
        if (!TryGetOutline(part, toPanel, out around)) return;
        float high = Edge * 2f + 26f + type.Options.Count * Row + Row * 2f + 14f;
        List<Rect> ends = EndPlaces(part, type, toPanel);
        Rect card = FindRoom(around, high, free, ends);
        if (isLayout) { _covered.Add(card); _covered.AddRange(ends); }
        if (ends.Count > 0) DrawEnds(part, type, sizes, ends);
        DrawCard(card, type, sizes, part.Part.At != null);
    }

    /// <summary>A place beside, under or above the part where the card hides neither the part nor the buttons at its ends.</summary>
    private static Rect FindRoom(Rect part, float high, Rect free, List<Rect> ends)
    {
        float middleX = part.center.x - Wide * 0.5f, middleY = part.center.y - high * 0.5f, below = part.yMax + Away, above = part.yMin - Away - high, right = part.xMax + Away, left = part.xMin - Away - Wide;
        var choices = new[]
        {
            new Vector2(right, middleY), new Vector2(left, middleY), new Vector2(middleX, below), new Vector2(middleX, above),
            new Vector2(free.xMax - Wide - Edge, free.yMin + Edge)   // a very large part leaves no room: then the corner
        };
        Rect card = default(Rect);
        foreach (Vector2 choice in choices)
        {
            card = new Rect(choice.x, choice.y, Wide, high);
            bool inside = card.xMin >= free.xMin + Edge && card.xMax <= free.xMax - Edge, hidesEnd = false;
            card.y = Mathf.Clamp(card.y, free.yMin + Edge, Mathf.Max(free.yMin + Edge, free.yMax - high - Edge));
            foreach (Rect end in ends) hidesEnd |= end.Overlaps(card);
            if (inside && !hidesEnd && !part.Overlaps(card)) return card;
        }
        return card;
    }

    private void DrawCard(Rect card, PartType type, Dictionary<string, double> sizes, bool hangs)
    {
        GUI.DrawTexture(card, _back);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 3f), _line);
        float x = card.x + Edge, y = card.y + Edge, wide = card.width - Edge * 2f;
        GUI.Label(new Rect(x, y, wide, 26f), type.Name, _title);
        y += 28f;
        foreach (PartOption option in type.Options)
        {
            double now = sizes[option.Key];
            GUI.Label(new Rect(x, y, 76f, Row), option.Name, _name);
            if (Sign(new Rect(x + 78f, y, Round, Round - 4f), "\u2212", PartSizing.CanShrink(option, now))) Step(option, now, -1);
            GUI.Label(new Rect(x + 78f + Round, y, wide - 78f - Round * 2f, Row - 4f), now.ToString("0"), _value);
            if (Sign(new Rect(x + wide - Round, y, Round, Round - 4f), "+", PartSizing.CanGrow(option, now))) Step(option, now, 1);
            y += Row;
        }
        y += 6f;
        float half = (wide - 6f) * 0.5f;
        if (Action(new Rect(x, y, half, Row - 4f), "Turn", hangs)) _screen.TurnPart(1);
        if (Action(new Rect(x + half + 6f, y, half, Row - 4f), "Mirror", hangs)) _screen.MirrorChosen();
        y += Row;
        if (Action(new Rect(x, y, half, Row - 4f), "Copy", true)) _screen.CopyChosen();
        if (Action(new Rect(x + half + 6f, y, half, Row - 4f), "Remove", true)) _screen.RemoveChosen();
    }

    private void Step(PartOption option, double now, int direction)
    {
        _screen.ResizeChosen(option.Key, PartSizing.Next(option, now, direction * StepCount));
    }

    private static int StepCount { get { return Event.current.shift ? StepsWithShift : 1; } }

    // ---- The ends of a long part ----

    /// <summary>Where the buttons go: first at the one end and then at the other. Empty for a part that is not long.</summary>
    private static List<Rect> EndPlaces(PlacedPart part, PartType type, System.Func<Vec3, Vector3> toPanel)
    {
        var places = new List<Rect>();
        PartSocket one, other;
        if (PartSizing.LengthOf(type) == null || !PartSizing.TryGetEnds(part.Shape, out one, out other)) return places;
        Vector3 a = toPanel(part.Placement.Point(one.At)), b = toPanel(part.Placement.Point(other.At));
        if (a.z <= 0f || b.z <= 0f) return places;
        Vector2 outward = ((Vector2)a - (Vector2)b).normalized * EndSize * 1.4f;
        foreach (Vector2 middle in new[] { (Vector2)a + outward, (Vector2)b - outward }) places.Add(new Rect(middle.x - EndSize - 1f, middle.y - EndSize * 0.5f, EndSize * 2f + 2f, EndSize));
        return places;
    }

    private void DrawEnds(PlacedPart part, PartType type, Dictionary<string, double> sizes, List<Rect> places)
    {
        PartOption length = PartSizing.LengthOf(type);
        PartSocket one, other;
        PartSizing.TryGetEnds(part.Shape, out one, out other);
        DrawEnd(places[0], length, sizes[length.Key], other.Name);
        DrawEnd(places[1], length, sizes[length.Key], one.Name);
    }

    private void DrawEnd(Rect place, PartOption length, double now, string still)
    {
        GUI.DrawTexture(new Rect(place.x - 2f, place.y - 2f, place.width + 4f, place.height + 4f), _back);
        if (Sign(new Rect(place.x, place.y, EndSize, EndSize), "\u2212", PartSizing.CanShrink(length, now))) _screen.StretchChosen(length, PartSizing.Next(length, now, -StepCount), still);
        if (Sign(new Rect(place.x + EndSize + 2f, place.y, EndSize, EndSize), "+", PartSizing.CanGrow(length, now))) _screen.StretchChosen(length, PartSizing.Next(length, now, StepCount), still);
    }

    // ---- Drawing ----

    private static bool TryGetOutline(PlacedPart part, System.Func<Vec3, Vector3> toPanel, out Rect outline)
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

    private bool Sign(Rect place, string sign, bool enabled) { return Pressed(place, sign, _sign, enabled); }
    private bool Action(Rect place, string text, bool enabled) { return Pressed(place, text, _button, enabled); }

    private static bool Pressed(Rect place, string text, GUIStyle style, bool enabled)
    {
        bool was = GUI.enabled;
        GUI.enabled = was && enabled;
        bool pressed = GUI.Button(place, text, style);
        GUI.enabled = was;
        return pressed;
    }

    private void EnsureStyles()
    {
        if (_title != null) return;
        Color ink = new Color(0.92f, 0.95f, 0.98f);
        _back = Plain(new Color(0.05f, 0.08f, 0.13f, 0.94f));
        _line = Plain(new Color(0.3f, 0.75f, 1f, 1f));
        Texture2D button = Plain(new Color(0.15f, 0.22f, 0.31f, 1f)), under = Plain(new Color(0.22f, 0.42f, 0.58f, 1f)), pressed = Plain(new Color(0.3f, 0.75f, 1f, 1f));
        _title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, normal = { textColor = ink } };
        _name = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleLeft, normal = { textColor = ink } };
        _value = new GUIStyle(_name) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        _button = new GUIStyle
        {
            fontSize = 16, alignment = TextAnchor.MiddleCenter, normal = { background = button, textColor = ink },
            hover = { background = under, textColor = Color.white }, active = { background = pressed, textColor = Color.black }
        };
        _sign = new GUIStyle(_button) { fontSize = 26, fontStyle = FontStyle.Bold };
    }

    private readonly List<Texture2D> _made = new List<Texture2D>();

    private Texture2D Plain(Color colour)
    {
        var picture = new Texture2D(1, 1);
        picture.SetPixel(0, 0, colour);
        picture.Apply();
        _made.Add(picture);
        return picture;
    }

    public void Dispose() { foreach (Texture2D picture in _made) Object.Destroy(picture); }
}
