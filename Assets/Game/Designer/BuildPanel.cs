using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>The Build page of the designer: the parts as pictures on the left, and icons for the tools in the corner of the view.</summary>
public sealed partial class DesignerPanels
{
    private const int PartsInARow = 3, SectionsInARow = 4;
    private const float PartSize = 66f, PartGap = 4f, Icon = 48f, IconGap = 6f, Frame = 2f, GroupGap = 18f, SectionSize = 52f;
    private static readonly Color Box = new Color(0.13f, 0.18f, 0.25f), BoxUnder = new Color(0.25f, 0.45f, 0.62f), Outline = new Color(0.24f, 0.31f, 0.4f);

    private Rect _tools;           // where the icons are, so that a click on them does not go to the design
    private string _hint;     // the name of what the mouse is on

    // ---- The parts ----

    private void DrawParts()
    {
        Heading(State.Section);
        DrawGroup(PartsLibrary.All.Where(part => part.Group == State.Section).ToList());
    }

    private void DrawGroup(List<PartType> parts)
    {
        int rows = (parts.Count + PartsInARow - 1) / PartsInARow;
        Rect place = GUILayoutUtility.GetRect(PartsInARow * (PartSize + PartGap), rows * (PartSize + PartGap));
        for (int i = 0; i < parts.Count; i++)
        {
            var box = new Rect(place.x + i % PartsInARow * (PartSize + PartGap), place.y + i / PartsInARow * (PartSize + PartGap), PartSize, PartSize);
            Texture picture = _screen.Pictures.Of(parts[i].Id);
            if (IconButton(box, State.NewPart == parts[i].Id, parts[i].Name, inside => { if (picture != null) GUI.DrawTexture(inside, picture); })) State.PickPart(parts[i].Id);
        }
    }

    /// <summary>A box with a picture in it and a bright edge when it is picked. Its name shows up while the mouse is on it.</summary>
    private bool IconButton(Rect box, bool picked, string name, Action<Rect> draw)
    {
        bool isUnder = box.Contains(Event.current.mousePosition);
        if (Event.current.type == EventType.Repaint)
        {
            if (isUnder) _hint = name;
            Fill(box, picked ? Picked : isUnder ? BoxUnder : Outline);
            var inside = new Rect(box.x + Frame, box.y + Frame, box.width - Frame * 2f, box.height - Frame * 2f);
            Fill(inside, Box);
            draw(inside);
        }
        return GUI.Button(box, GUIContent.none, GUIStyle.none);
    }

    private static void Fill(Rect place, Color colour)
    {
        Color before = GUI.color;
        GUI.color = colour;
        GUI.DrawTexture(place, Texture2D.whiteTexture);
        GUI.color = before;
    }

    // ---- The tools ----

    /// <summary>The sections of parts, at the top of the left panel. The decals are one of them, although they have a page of their own.</summary>
    private void DrawSections()
    {
        if (SectionsHigh == 0f) return;
        bool onDecals = State.Page == DesignerPage.Decals;
        for (int i = 0; i < PartGroups.All.Count; i++)
        {
            string section = PartGroups.All[i];
            Texture picture = _screen.Pictures.Of(PartsLibrary.All.First(part => part.Group == section).Id);
            if (IconButton(SectionBox(i), !onDecals && State.Section == section, section, inside => { if (picture != null) GUI.DrawTexture(inside, picture); })) OpenSection(section);
        }
        if (IconButton(SectionBox(PartGroups.All.Count), onDecals, "Decals", DrawDecalIcon) && !onDecals) { _screen.LetGo(); State.Page = DesignerPage.Decals; }
    }

    private void OpenSection(string section)
    {
        if (State.Section != section || State.Page == DesignerPage.Decals) _leftScroll = Vector2.zero;
        State.Page = DesignerPage.Build;
        State.Section = section;
    }

    /// <summary>How much of the left panel the sections take.</summary>
    private float SectionsHigh { get { return State.Page == DesignerPage.Build || State.Page == DesignerPage.Decals ? Gap + (PartGroups.All.Count / SectionsInARow + 1) * (SectionSize + PartGap) : 0f; } }

    private static Rect SectionBox(int index) { return new Rect(Pad + index % SectionsInARow * (SectionSize + PartGap), Top + Gap + index / SectionsInARow * (SectionSize + PartGap), SectionSize, SectionSize); }

    private void DrawDecalIcon(Rect inside)
    {
        const string Mark = "Star";
        if (Decals.Sheet != null) GUI.DrawTextureWithTexCoords(Shrunk(inside, 6f), Decals.Sheet, CellOf(DecalSheet.Marks.Contains(Mark) ? Mark : DecalSheet.Marks[0]));
    }

    private static Rect Shrunk(Rect place, float by) { return new Rect(place.x + by, place.y + by, place.width - by * 2f, place.height - by * 2f); }

    private void DrawTools()
    {
        _tools = new Rect();
        if (State.Page != DesignerPage.Build) return;
        float left = Side + IconGap * 2f, top = Height - Bottom - Icon - IconGap * 2f, x = left;
        DrawTool(ref x, top, HandleTool.Size, "Size  (1)", DesignerIcons.Size);
        DrawTool(ref x, top, HandleTool.Move, "Move  (2)   " + AxesHint, DesignerIcons.Move);
        DrawTool(ref x, top, HandleTool.Turn, "Turn  (3)   " + AxesHint, DesignerIcons.Turn);
        if (State.NewPart != null) DrawPlacing(ref x, top, PartsLibrary.Find(State.NewPart));
        DrawTilings(ref x, top);
        _tools = Rect.MinMaxRect(left, top, x, top + Icon);
    }

    /// <summary>How the part in hand is placed.</summary>
    private void DrawPlacing(ref float x, float top, PartType type)
    {
        bool onSurface = _screen.GoesOnSurface(type);
        x += GroupGap;
        if (NextIcon(ref x, top, State.FillAlike, onSurface ? "Fill all matching plates" : "Fill all matching joints", DesignerIcons.Fill)) State.FillAlike = !State.FillAlike;
        if (!type.IsDetail && NextIcon(ref x, top, State.OnSurface, "Anywhere on a surface", DesignerIcons.OnSurface)) State.OnSurface = !State.OnSurface;
        if (onSurface && NextIcon(ref x, top, State.ToMiddle, "In the middle of a plate", DesignerIcons.ToMiddle)) State.ToMiddle = !State.ToMiddle;
    }

    /// <summary>The tiles that the part in hand or the chosen one can have, and whether they are fine or coarse.</summary>
    private void DrawTilings(ref float x, float top)
    {
        PartType type = _screen.CurrentType;
        PartOption tiling = type != null ? type.Options.FirstOrDefault(o => o.Key == PartsLibrary.TilingKey) : null;
        if (tiling == null) return;
        Dictionary<string, double> now = type.Complete(_screen.CurrentOptions);
        x += GroupGap;
        foreach (PartChoice choice in tiling.Choices)
            if (NextIcon(ref x, top, now[tiling.Key] == choice.Number, choice.Name, inside => TilingIcons.Draw((PartTiling)choice.Number, Shrunk(inside, 7f)))) _screen.SetOption(tiling, choice.Number);
        PartOption plates = type.Options.FirstOrDefault(o => o.Key == PartsLibrary.PlatesKey);
        if (plates == null) return;
        x += GroupGap;
        double size = now[plates.Key];
        if (NextIcon(ref x, top, false, "Larger tiles", inside => DesignerIcons.Tiles(inside, 2, size > plates.Min))) _screen.SetOption(plates, plates.Nearest(size - plates.Step));
        if (NextIcon(ref x, top, false, "Smaller tiles", inside => DesignerIcons.Tiles(inside, 5, size < plates.Max))) _screen.SetOption(plates, plates.Nearest(size + plates.Step));
    }

    private string AxesHint { get { return State.Axes == AdjustAxes.Part ? "along the part, X for the whole design, hold Shift for no steps" : "along the whole design, X for the part, hold Shift for no steps"; } }

    private void DrawTool(ref float x, float top, HandleTool tool, string name, Action<Rect> draw)
    {
        if (!NextIcon(ref x, top, State.NewPart == null && State.Tool == tool, name, draw)) return;
        State.NewPart = null;
        State.Tool = tool;
    }

    private bool NextIcon(ref float x, float top, bool picked, string name, Action<Rect> draw)
    {
        var box = new Rect(x, top, Icon, Icon);
        x += Icon + IconGap;
        return IconButton(box, picked, name, draw);
    }

    /// <summary>Shows the name of what the mouse is on, next to the mouse.</summary>
    private void DrawHint()
    {
        if (Event.current.type != EventType.Repaint || _hint == null) return;
        var text = new GUIContent(_hint);
        Vector2 size = _hintStyle.CalcSize(text), at = Event.current.mousePosition;
        var place = new Rect(at.x + 16f, Mathf.Clamp(at.y - size.y - 6f, Top, Height - Bottom - size.y), size.x, size.y);
        Fill(new Rect(place.x - 1f, place.y - 1f, place.width + 2f, place.height + 2f), Outline);
        GUI.Label(place, text, _hintStyle);
        _hint = null;
    }
}

/// <summary>The small drawings on the tools of the Build page. They look like the handles they stand for.</summary>
public static class DesignerIcons
{
    private static readonly Color Ink = new Color(0.75f, 0.85f, 0.95f);

    public static void Size(Rect box)
    {
        const float Half = 7f, Thick = 4.5f;
        Vector2 minus = box.center - new Vector2(11f, 0f), plus = box.center + new Vector2(11f, 0f);
        HandleInk.Line(minus - new Vector2(Half, 0f), minus + new Vector2(Half, 0f), Thick, HandleInk.Calm);
        HandleInk.Line(plus - new Vector2(Half, 0f), plus + new Vector2(Half, 0f), Thick, HandleInk.Calm);
        HandleInk.Line(plus - new Vector2(0f, Half), plus + new Vector2(0f, Half), Thick, HandleInk.Calm);
    }

    public static void Move(Rect box)
    {
        Vector2 from = box.center + new Vector2(-4f, 5f);
        Vector2[] ends = { new Vector2(17f, 6f), new Vector2(0f, -19f), new Vector2(-12f, 11f) };
        for (int i = 0; i < ends.Length; i++)
        {
            Vector2 along = ends[i].normalized, across = new Vector2(-along.y, along.x), to = from + ends[i] - along * 5f;
            HandleInk.Line(from, to, 2.5f, HandleInk.Axes[i]);
            HandleInk.Triangle(to + along * 8f, to + across * 5f, to - across * 5f, HandleInk.Axes[i]);
        }
    }

    public static void Turn(Rect box)
    {
        const float Round = 17f, Flat = 6f;
        Ring(box.center, Round, Flat, 0f, HandleInk.Axes[1]);
        Ring(box.center, Flat, Round, 15f, HandleInk.Axes[0]);
        Ring(box.center, Round, Round, 0f, HandleInk.Axes[2]);
    }

    private static void Ring(Vector2 centre, float wide, float high, float degrees, Color colour)
    {
        const int Pieces = 36;
        var places = new Vector2[Pieces + 1];
        for (int i = 0; i <= Pieces; i++)
        {
            float angle = 2f * Mathf.PI * i / Pieces;
            places[i] = centre + (Vector2)(Quaternion.Euler(0f, 0f, degrees) * new Vector3(Mathf.Cos(angle) * wide, Mathf.Sin(angle) * high, 0f));
        }
        HandleInk.Path(places, 2f, i => colour);
    }

    /// <summary>Many of the same.</summary>
    public static void Fill(Rect box)
    {
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) Square(box.center + new Vector2(x, y) * 12f, 4f, Ink);
    }

    /// <summary>Something that stands on a slope.</summary>
    public static void OnSurface(Rect box)
    {
        Vector2 left = box.center + new Vector2(-17f, 13f), right = box.center + new Vector2(17f, 3f), along = (right - left).normalized, up = new Vector2(along.y, -along.x), foot = (left + right) * 0.5f;
        HandleInk.Line(left, right, 3f, Ink);
        HandleInk.Line(foot, foot + up * 17f, 8f, HandleInk.Calm);
    }

    /// <summary>A dot in the middle of a plate.</summary>
    public static void ToMiddle(Rect box)
    {
        const float Half = 14f;
        Vector2 c = box.center;
        HandleInk.Path(new[] { c + new Vector2(-Half, -Half), c + new Vector2(Half, -Half), c + new Vector2(Half, Half), c + new Vector2(-Half, Half), c + new Vector2(-Half, -Half) }, 2.5f, i => Ink);
        Square(c, 4.5f, HandleInk.Calm);
    }

    /// <summary>A square divided into so many by so many tiles.</summary>
    public static void Tiles(Rect box, int inARow, bool isAllowed)
    {
        const float Across = 28f;
        float tile = Across / inARow;
        for (int x = 0; x < inARow; x++) for (int y = 0; y < inARow; y++)
            Square(box.center + new Vector2(x - (inARow - 1) * 0.5f, y - (inARow - 1) * 0.5f) * tile, tile * 0.5f - 1.5f, isAllowed ? Ink : HandleInk.Off);
    }

    private static void Square(Vector2 centre, float half, Color colour) { HandleInk.Line(centre - new Vector2(half, 0f), centre + new Vector2(half, 0f), half * 2f, colour); }
}
