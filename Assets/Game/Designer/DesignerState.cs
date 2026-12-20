using System.Collections.Generic;
using RelativisticTrader.Core;

public enum DesignerPage { Build, Paint, Decals, Save }

/// <summary>What the handles round the chosen part do.</summary>
public enum HandleTool { Size, Move, Turn }

/// <summary>A brush: a style with the colour it starts with.</summary>
public sealed class DesignerBrush
{
    public readonly string Name;
    public readonly PaintStyle Style;
    public readonly int Colour;
    /// <summary>This brush takes paint away, so that a face gets the look of its part back.</summary>
    public readonly bool IsEraser;

    private DesignerBrush(string name, PaintStyle style, int colour, bool isEraser = false) { Name = name; Style = style; Colour = colour; IsEraser = isEraser; }

    private const int Black = 0x3c3f45, Graphite = 0x777b84, Grey = 0xb9bec6, White = 0xffffff, Red = 0xd32a20, Yellow = 0xffd21f;

    public static readonly IReadOnlyList<DesignerBrush> All = new[]
    {
        new DesignerBrush("Light armour", PaintStyle.Armor, White), new DesignerBrush("Dark armour", PaintStyle.Armor, Black),
        new DesignerBrush("Red armour", PaintStyle.Armor, Red), new DesignerBrush("Reinforced", PaintStyle.Reinforced, Graphite),
        new DesignerBrush("Windows", PaintStyle.Windows, Black), new DesignerBrush("Residential", PaintStyle.Residential, Graphite),
        new DesignerBrush("Industrial", PaintStyle.Industrial, Graphite), new DesignerBrush("Greenhouse", PaintStyle.Greenhouse, Grey),
        new DesignerBrush("Radiator", PaintStyle.Radiator, Graphite), new DesignerBrush("Hazard", PaintStyle.Hazard, Yellow),
        new DesignerBrush("Light", PaintStyle.Light, White), new DesignerBrush("Smooth", PaintStyle.Smooth, Grey),
        new DesignerBrush("First look", PaintStyle.Smooth, Grey, true)
    };

    public static readonly int[] Colours = { Black, Graphite, Grey, White, Red, 0xe9b13c, 0xff9a2e, Yellow, 0x3fa65a, 0x3f7fd0, 0xa9dcff, 0x9a5a3a };
}

/// <summary>What the player has picked on the screen of the designer. The panels change it and the designer acts on it.</summary>
public sealed class DesignerState
{
    public DesignerPage Page = DesignerPage.Build;

    /// <summary>Whether rings and cylinders turn, to see how it looks. Nothing can be changed while they do.</summary>
    public bool IsSpinning;

    // Building
    /// <summary>The section of parts that is open, from PartGroups.</summary>
    public string Section = PartGroups.Structure;
    /// <summary>The kind of part that is about to be placed, or null.</summary>
    public string NewPart;
    public Dictionary<string, double> NewOptions = new Dictionary<string, double>();
    public int ExtraTurn;
    /// <summary>Put the new part on every joint like the one it goes on.</summary>
    public bool FillAlike;
    /// <summary>Put the new part where the mouse is on a surface, and not on a joint. Details always go there.</summary>
    public bool OnSurface;
    /// <summary>Put it in the middle of the plate under the mouse.</summary>
    public bool ToMiddle;
    /// <summary>The part that is chosen, or null.</summary>
    public string Chosen;
    public HandleTool Tool = HandleTool.Size;
    /// <summary>Whether a part is moved and turned along its own axes or along those of the whole design.</summary>
    public AdjustAxes Axes = AdjustAxes.Part;

    // Painting
    public DesignerBrush Brush = DesignerBrush.All[0];
    public int Colour = DesignerBrush.All[0].Colour;
    public PaintScope Scope = PaintScope.OneFace;
    public bool MirrorX, MirrorY, MirrorZ;

    // Saving
    public string FactionName = "";
    public string HomeStar = "";
    /// <summary>Whether everything is filled in that a faction needs.</summary>
    public bool CanSave { get { return FactionName.Trim().Length > 0 && HomeStar.Trim().Length > 0; } }
    public string Use = "trade";
    public int FactionColour = 0xe9b13c;

    /// <summary>A line of text for the player, such as why something could not be done.</summary>
    public string Message = "";

    public void PickPart(string type)
    {
        NewPart = NewPart == type ? null : type;
        NewOptions.Clear();
        ExtraTurn = 0;
        Chosen = null;
    }

    public void PickBrush(DesignerBrush brush)
    {
        Brush = brush;
        Colour = brush.Colour;
    }
}
