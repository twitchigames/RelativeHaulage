using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using RelativisticTrader.Core;

/// <summary>The Build page: the parts as pictures on the left, and icons for the tools in the corner of the view.</summary>
public sealed partial class DesignerPanels
{
    private const float PartSize = 75f, SectionSize = 55f, BoxGap = 5f, Icon = 48f, IconGap = 8f, GroupGap = 18f;

    // ---- The parts ----

    /// <summary>The sections of parts, at the top of the left panel. The decals are one of them, although they have a page of their own.</summary>
    private void MakeSections(LiveArea area)
    {
        if (!IsBuilding) return;
        VisualElement row = AddRow(area);
        foreach (string section in PartGroups.All)
        {
            string own = section, first = PartsLibrary.All.First(part => part.Group == own).Id;
            HudIcon box = AddBox(row, SectionSize, own, () => OpenSection(own));
            area.Keep(() => { box.Show(State.Page == DesignerPage.Build && State.Section == own); box.ShowPicture(_screen.Pictures.Of(first)); });
        }
        const string Mark = "Star";
        HudIcon decals = AddBox(row, SectionSize, "Decals", OpenDecals);
        decals.ShowPicture(Decals.Sheet, CellOf(DecalSheet.Marks.Contains(Mark) ? Mark : DecalSheet.Marks[0]), HudStyle.Bright);
        area.Keep(() => decals.Show(State.Page == DesignerPage.Decals));
        area.Add(HudStyle.Hairline(4f, 10f));
    }

    private static HudIcon AddBox(VisualElement to, float size, string hint, Action press)
    {
        var box = new HudIcon(size, size, hint, press);
        box.style.marginRight = box.style.marginBottom = BoxGap;
        to.Add(box);
        return box;
    }

    private void OpenSection(string section)
    {
        State.Page = DesignerPage.Build;
        State.Section = section;
    }

    private void OpenDecals()
    {
        if (State.Page == DesignerPage.Decals) return;
        _screen.LetGo();
        State.Page = DesignerPage.Decals;
    }

    private void MakeParts(LiveArea area)
    {
        AddHeading(area, State.Section);
        VisualElement row = AddRow(area);
        foreach (PartType part in PartsLibrary.All.Where(part => part.Group == State.Section))
        {
            string own = part.Id;
            HudIcon box = AddBox(row, PartSize, part.Name, () => State.PickPart(own));
            area.Keep(() => { box.Show(State.NewPart == own); box.ShowPicture(_screen.Pictures.Of(own)); });
        }
    }

    // ---- The tools ----

    private string AxesHint { get { return State.Axes == AdjustAxes.Part ? "along the part, X for the whole design, hold Shift for no steps" : "along the whole design, X for the part, hold Shift for no steps"; } }

    private object ToolsDependOn()
    {
        PartType type = State.Page == DesignerPage.Build ? _screen.CurrentType : null;
        return (State.Page == DesignerPage.Build, State.NewPart, type != null ? type.Id : null, State.OnSurface);
    }

    private void MakeTools(LiveArea area)
    {
        if (State.Page != DesignerPage.Build) return;
        area.style.flexDirection = FlexDirection.Row;
        AddTool(area, HandleTool.Size, () => "Size  (1)", DesignerIcons.Size);
        AddTool(area, HandleTool.Move, () => "Move  (2)   " + AxesHint, DesignerIcons.Move);
        AddTool(area, HandleTool.Turn, () => "Turn  (3)   " + AxesHint, DesignerIcons.Turn);
        if (State.NewPart != null) AddPlacing(area, PartsLibrary.Find(State.NewPart));
        PartType type = _screen.CurrentType;
        if (type != null) AddTilings(area, type);
    }

    private static HudIcon AddIcon(LiveArea area, string hint, Action press, Action<HandleInk, Rect> draw, Func<bool> isPicked = null, Func<bool> isEnabled = null)
    {
        var box = new HudIcon(Icon, hint, press, draw);
        box.style.marginRight = IconGap;
        area.Add(box);
        area.Keep(() => box.Show(isPicked != null && isPicked(), isEnabled == null || isEnabled()));
        return box;
    }

    private void AddTool(LiveArea area, HandleTool tool, Func<string> hint, Action<HandleInk, Rect> draw)
    {
        HudIcon box = AddIcon(area, null, () => { State.NewPart = null; State.Tool = tool; }, draw, () => State.NewPart == null && State.Tool == tool);
        area.Keep(() => box.Hint = hint());
    }

    /// <summary>How the part in hand is placed.</summary>
    private void AddPlacing(LiveArea area, PartType type)
    {
        bool onSurface = _screen.GoesOnSurface(type);
        area.Add(Blank(GroupGap));
        AddIcon(area, onSurface ? "Fill all matching plates" : "Fill all matching joints", () => State.FillAlike = !State.FillAlike, DesignerIcons.Fill, () => State.FillAlike);
        if (!type.IsDetail) AddIcon(area, "Anywhere on a surface", () => State.OnSurface = !State.OnSurface, DesignerIcons.OnSurface, () => State.OnSurface);
        if (onSurface) AddIcon(area, "In the middle of a plate", () => State.ToMiddle = !State.ToMiddle, DesignerIcons.ToMiddle, () => State.ToMiddle);
    }

    /// <summary>The tiles that the part in hand or the chosen one can have, and whether they are fine or coarse.</summary>
    private void AddTilings(LiveArea area, PartType type)
    {
        const float Edge = 9f;
        PartOption tiling = type.Options.FirstOrDefault(o => o.Key == PartsLibrary.TilingKey), plates = type.Options.FirstOrDefault(o => o.Key == PartsLibrary.PlatesKey);
        if (tiling == null) return;
        Func<PartOption, double> now = option => type.Complete(_screen.CurrentOptions)[option.Key];
        area.Add(Blank(GroupGap));
        foreach (PartChoice choice in tiling.Choices)
        {
            PartChoice own = choice;
            AddIcon(area, own.Name, () => _screen.SetOption(tiling, own.Number), (ink, box) => TilingIcons.Draw(ink, (PartTiling)own.Number, new Rect(box.x + Edge, box.y + Edge, box.width - Edge * 2f, box.height - Edge * 2f)), () => now(tiling) == own.Number);
        }
        if (plates == null) return;
        area.Add(Blank(GroupGap));
        AddIcon(area, "Larger tiles", () => _screen.SetOption(plates, plates.Nearest(now(plates) - plates.Step)), (ink, box) => DesignerIcons.Tiles(ink, box, 2), null, () => now(plates) > plates.Min);
        AddIcon(area, "Smaller tiles", () => _screen.SetOption(plates, plates.Nearest(now(plates) + plates.Step)), (ink, box) => DesignerIcons.Tiles(ink, box, 5), null, () => now(plates) < plates.Max);
    }

    private string BuildHelp
    {
        get
        {
            if (State.NewPart != null) return "Click to place it.   R turns.   Ctrl and the wheel change the size.   Right click lets go.";
            if (State.Chosen != null) return "Ctrl and the wheel change the size.   Ctrl D copies.   M mirrors.   R turns.   J puts it back on its joint.   Delete removes.";
            return "Pick a part on the left, or click a part of your design.";
        }
    }
}
