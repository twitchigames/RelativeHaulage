using UnityEngine;
using UnityEngine.UIElements;
using RelativisticTrader.Core;

/// <summary>The Paint page. Left: the material and its colour. Right: how much a click paints.</summary>
public sealed partial class DesignerPanels
{
    // The second design for hexagons, as it lies on the sheet of a style.
    private static readonly Rect BrushPicture = new Rect(0.25f, 0.75f, 0.25f, 0.25f);

    private void MakeBrushes(LiveArea area)
    {
        const float Wide = 114f, High = 92f;
        AddHeading(area, "Brush");
        VisualElement row = AddRow(area);
        foreach (DesignerBrush brush in DesignerBrush.All)
        {
            DesignerBrush own = brush;
            var box = new HudIcon(Wide, High, null, () => State.PickBrush(own), own.Name);
            box.style.marginRight = box.style.marginBottom = Space;
            if (own.IsEraser) box.generateVisualContent += context => DesignerIcons.Clear(new HandleInk(context.painter2D, Vector2.zero), new Vector2(Wide, High - HudIcon.NameHigh) * 0.5f);
            else box.ShowPicture(DesignerMaterials.Picture(own.Style, "base"), BrushPicture, DesignerMaterials.ToColour(own.Colour));
            row.Add(box);
            area.Keep(() => box.Show(State.Brush == own));
        }
        AddHeading(area, "Colour");
        AddColours(area, () => State.Colour, colour => State.Colour = colour);
    }

    private void MakePaintOptions(LiveArea area)
    {
        AddHeading(area, "Paint");
        AddScope(area, "One plate", PaintScope.OneFace);
        AddScope(area, "The whole surface", PaintScope.Whole);
        AddScope(area, "Everything alike", PaintScope.Alike);
        AddHeading(area, "Mirror");
        Add(area, area, "Left and right", () => State.MirrorX = !State.MirrorX, () => State.MirrorX);
        Add(area, area, "Up and down", () => State.MirrorY = !State.MirrorY, () => State.MirrorY);
        Add(area, area, "Front and back", () => State.MirrorZ = !State.MirrorZ, () => State.MirrorZ);
        AddText(area, "Materials join by themselves: windows get a frame, and lamps get a housing.", true);
    }

    private void AddScope(LiveArea area, string name, PaintScope scope) { Add(area, area, name, () => State.Scope = scope, () => State.Scope == scope); }
}
