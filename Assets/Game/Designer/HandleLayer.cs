using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>What the mouse does on the panels in this frame. Places are counted from the top left, for a screen that is 900 high.</summary>
public struct DesignerMouse
{
    public Vector2 At;
    public bool IsDown, WasPressed, IsShiftDown;
    /// <summary>Whether it is over the design, and not on a panel or an icon.</summary>
    public bool IsFree;
}

/// <summary>Lies over the view of the design. The handles of the chosen part are drawn and written on it.</summary>
public sealed class HandleLayer : VisualElement
{
    private const float TextWide = 200f, TextHigh = 24f;
    private readonly List<Label> _labels = new List<Label>();
    private readonly Action<HandleInk> _draw;
    private Vector2 _origin;
    private int _used;
    private bool _wasDrawn;

    public HandleLayer(Action<HandleInk> draw)
    {
        _draw = draw;
        pickingMode = PickingMode.Ignore;
        style.overflow = Overflow.Hidden;
        generateVisualContent += context => _draw(new HandleInk(context.painter2D, _origin));
    }

    /// <summary>Starts a new picture. The handles move with the view, so while there are any they are drawn again every frame.</summary>
    public void Begin(Rect place, bool hasHandles)
    {
        _origin = place.position;
        HudDocument.Place(this, place);
        _used = 0;
        if (hasHandles || _wasDrawn) MarkDirtyRepaint();
        _wasDrawn = hasHandles;
    }

    /// <summary>Text with a dark edge, so that it can be read on any background.</summary>
    public void Write(string text, Vector2 centre, Color colour)
    {
        if (_used == _labels.Count) _labels.Add(MakeLabel());
        Label label = _labels[_used++];
        HudStyle.SetText(label, text);
        label.style.color = colour;
        label.style.display = DisplayStyle.Flex;
        HudDocument.Place(label, new Rect(centre.x - _origin.x - TextWide * 0.5f, centre.y - _origin.y - TextHigh * 0.5f, TextWide, TextHigh));
    }

    private Label MakeLabel()
    {
        Label label = HudStyle.MonoLabel("", 18f, Color.white, TextAnchor.MiddleCenter);
        label.style.textShadow = new TextShadow { color = Color.black, offset = new Vector2(1f, 1f), blurRadius = 3f };
        Add(label);
        return label;
    }

    /// <summary>Hides the texts of the last picture that this one does not need.</summary>
    public void End() { for (int i = _used; i < _labels.Count; i++) _labels[i].style.display = DisplayStyle.None; }
}
