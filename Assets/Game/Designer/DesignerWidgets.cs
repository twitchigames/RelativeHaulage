using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// A piece of the designer's interface that is made again only when what it depends on changes. Everything else about it, such as
/// which button is picked, is brought up to date once a frame.
/// </summary>
public sealed class LiveArea : VisualElement
{
    private readonly Func<object> _dependsOn;
    private readonly Action<LiveArea> _make;
    private readonly List<Action> _upkeep = new List<Action>();
    private object _madeFor;

    public LiveArea(Func<object> dependsOn, Action<LiveArea> make)
    {
        _dependsOn = dependsOn;
        _make = make;
        pickingMode = PickingMode.Ignore;
        style.flexShrink = 0f;
    }

    /// <summary>Does something now and then once a frame, for as long as this content is there.</summary>
    public void Keep(Action upkeep) { _upkeep.Add(upkeep); }

    public void Refresh()
    {
        object now = _dependsOn();
        if (_madeFor == null || !now.Equals(_madeFor))
        {
            Clear();
            _upkeep.Clear();
            _madeFor = now;
            _make(this);
        }
        // A button may be the last one of its content, so the list can be replaced while it is gone through.
        for (int i = 0; i < _upkeep.Count; i++) _upkeep[i]();
    }
}

/// <summary>A box to click, with cut corners like the casing of the cockpit panels. It lights up under the mouse and when it is picked.</summary>
public class HudBox : VisualElement
{
    private const float Cut = 5f;
    private static readonly Color Lit = new Color(0.07f, 0.23f, 0.15f, 1f);

    private bool _isPicked, _isUnder;

    /// <summary>What the box is for. It is shown next to the mouse. Null if the box says so itself.</summary>
    public string Hint;

    public HudBox(Action press)
    {
        style.flexShrink = 0f;
        focusable = false;
        this.AddManipulator(new Clickable(press));
        RegisterCallback<PointerEnterEvent>(e => SetUnder(true));
        RegisterCallback<PointerLeaveEvent>(e => SetUnder(false));
        generateVisualContent += DrawBox;
    }

    public bool IsPicked { get { return _isPicked; } }

    public void Show(bool isPicked, bool isEnabled = true)
    {
        if (isPicked == _isPicked && isEnabled == enabledSelf) return;
        _isPicked = isPicked;
        SetEnabled(isEnabled);
        Restyle();
    }

    private void SetUnder(bool isUnder) { _isUnder = isUnder; Restyle(); }

    protected virtual void Restyle() { MarkDirtyRepaint(); }

    protected Color InkNow { get { return !enabledSelf ? HudStyle.Rim : _isPicked || _isUnder ? HudStyle.Bright : HudStyle.Mid; } }

    private void DrawBox(MeshGenerationContext context)
    {
        Painter2D p = context.painter2D;
        float w = contentRect.width + resolvedStyle.paddingLeft + resolvedStyle.paddingRight, h = contentRect.height + resolvedStyle.paddingTop + resolvedStyle.paddingBottom;
        const float Half = 0.75f;   // of the edge, so that it is not cut off
        p.fillColor = _isPicked || (_isUnder && enabledSelf) ? Lit : HudStyle.Track;
        p.strokeColor = !enabledSelf ? HudStyle.Track : _isPicked ? HudStyle.Bright : _isUnder ? HudStyle.Mid : HudStyle.Rim;
        p.lineWidth = _isPicked ? 2f : 1.2f;
        p.BeginPath();
        p.MoveTo(new Vector2(Cut, Half));
        p.LineTo(new Vector2(w - Half, Half));
        p.LineTo(new Vector2(w - Half, h - Cut));
        p.LineTo(new Vector2(w - Cut, h - Half));
        p.LineTo(new Vector2(Half, h - Half));
        p.LineTo(new Vector2(Half, Cut));
        p.ClosePath();
        p.Fill();
        p.Stroke();
    }
}

/// <summary>A button with a word on it.</summary>
public sealed class HudButton : HudBox
{
    public const float High = 30f;
    private readonly Label _label;

    public HudButton(string text, Action press, float width = 0f) : base(press)
    {
        const float LetterSpacing = 1.4f;
        style.height = High;
        style.justifyContent = Justify.Center;
        if (width > 0f) style.width = width;
        _label = HudStyle.Text(text.ToUpperInvariant(), 11f, HudStyle.Mid, HudStyle.Title, TextAnchor.MiddleCenter, LetterSpacing);
        Add(_label);
    }

    protected override void Restyle() { base.Restyle(); _label.style.color = InkNow; }
}

/// <summary>A box with a picture or a small drawing in it, and maybe a name under that.</summary>
public sealed class HudIcon : HudBox
{
    public const float NameHigh = 20f;
    private const float Edge = 4f;
    private readonly Image _picture;
    private readonly Label _name;

    public HudIcon(float wide, float high, string hint, Action press, string name = null) : base(press)
    {
        Hint = hint;
        style.width = wide;
        style.height = high;
        _picture = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
        float under = name != null ? NameHigh : Edge, side = Mathf.Min(wide - Edge * 2f, high - Edge - under);
        HudDocument.Place(_picture, new Rect((wide - side) * 0.5f, Edge, side, side));
        Add(_picture);
        if (name == null) return;
        _name = HudStyle.MonoLabel(name, 13f, HudStyle.Mid, TextAnchor.MiddleCenter);
        HudDocument.Place(_name, new Rect(2f, high - NameHigh, wide - 4f, NameHigh - 2f));
        Add(_name);
    }

    /// <summary>An icon that is drawn with lines.</summary>
    public HudIcon(float size, string hint, Action press, Action<HandleInk, Rect> draw) : this(size, size, hint, press)
    {
        generateVisualContent += context => draw(new HandleInk(context.painter2D, Vector2.zero), new Rect(0f, 0f, size, size));
    }

    public void ShowPicture(Texture picture) { if (_picture.image != picture) _picture.image = picture; }

    /// <summary>A part of a larger picture, counted from its bottom left, in a colour.</summary>
    public void ShowPicture(Texture picture, Rect part, Color colour)
    {
        ShowPicture(picture);
        if (picture == null) return;
        if (_picture.uv != part) _picture.uv = part;
        if (_picture.tintColor != colour) _picture.tintColor = colour;
    }

    protected override void Restyle()
    {
        const float Faint = 0.4f;
        base.Restyle();
        style.opacity = enabledSelf ? 1f : Faint;
        if (_name != null) _name.style.color = InkNow;
    }
}

/// <summary>A bar to drag from the lowest to the highest value.</summary>
public sealed class HudSlider : VisualElement
{
    private const float KnobWide = 10f, KnobHigh = 18f, BarHigh = 4f;
    private readonly float _low, _high;
    private readonly Action<float> _change;
    private float _value;

    public HudSlider(float low, float high, Action<float> change)
    {
        _low = low;
        _high = high;
        _change = change;
        style.height = KnobHigh + 2f;
        style.flexGrow = 1f;
        RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) { this.CapturePointer(e.pointerId); Take(e.localPosition.x); e.StopPropagation(); } });
        RegisterCallback<PointerMoveEvent>(e => { if (this.HasPointerCapture(e.pointerId)) Take(e.localPosition.x); });
        RegisterCallback<PointerUpEvent>(e => this.ReleasePointer(e.pointerId));
        generateVisualContent += Draw;
    }

    public void Show(float value)
    {
        value = Mathf.Clamp(value, _low, _high);
        if (value == _value) return;
        _value = value;
        MarkDirtyRepaint();
    }

    private void Take(float x)
    {
        float length = contentRect.width - KnobWide, value = Mathf.Lerp(_low, _high, (x - KnobWide * 0.5f) / Mathf.Max(1f, length));
        if (value == _value) return;
        Show(value);
        _change(value);
    }

    private void Draw(MeshGenerationContext context)
    {
        float w = contentRect.width, middle = contentRect.height * 0.5f, at = KnobWide * 0.5f + (w - KnobWide) * Mathf.InverseLerp(_low, _high, _value);
        var ink = new HandleInk(context.painter2D, Vector2.zero);
        ink.Line(new Vector2(0f, middle), new Vector2(w, middle), BarHigh, HudStyle.Rim);
        ink.Line(new Vector2(0f, middle), new Vector2(at, middle), BarHigh, HudStyle.Mid);
        ink.Line(new Vector2(at, middle - KnobHigh * 0.5f), new Vector2(at, middle + KnobHigh * 0.5f), KnobWide, HudStyle.Bright);
    }
}

/// <summary>A field to type a line of text in.</summary>
public sealed class HudField : TextField
{
    private const float High = 28f;

    public HudField(int longest, Action<string> change)
    {
        maxLength = longest;
        style.height = High;
        style.marginLeft = style.marginRight = style.marginTop = style.marginBottom = 0f;
        style.flexGrow = 1f;
        style.flexShrink = 1f;
        VisualElement input = this.Q(textInputUssName);
        input.style.flexGrow = 1f;
        input.style.flexDirection = FlexDirection.Row;
        input.style.alignItems = Align.Center;
        input.style.backgroundColor = HudStyle.Track;
        input.style.color = HudStyle.Bright;
        input.style.fontSize = 16f;
        if (HudStyle.Mono != null) input.style.unityFont = HudStyle.Mono;
        input.style.unityTextAlign = TextAnchor.MiddleLeft;
        input.style.paddingLeft = input.style.paddingRight = 7f;
        input.style.borderLeftWidth = input.style.borderRightWidth = input.style.borderTopWidth = input.style.borderBottomWidth = 1f;
        styleSheets.Add(Resources.Load<StyleSheet>("Designer/Field"));
        SetEdge(input, HudStyle.Rim);
        RegisterCallback<FocusInEvent>(e => SetEdge(input, HudStyle.Bright));
        RegisterCallback<FocusOutEvent>(e => SetEdge(input, HudStyle.Rim));
        this.RegisterValueChangedCallback(e => change(e.newValue));
    }

    private static void SetEdge(VisualElement input, Color colour)
    {
        input.style.borderLeftColor = input.style.borderRightColor = input.style.borderTopColor = input.style.borderBottomColor = colour;
    }

    public void Show(string text) { if (value != text) SetValueWithoutNotify(text); }
}

/// <summary>A tall content in a window that is less tall. The wheel moves it, and so does the thin bar at its right.</summary>
public sealed class HudScroll : VisualElement
{
    private const float BarWide = 5f, BarRoom = 9f, WheelStep = 66f, ShortestKnob = 24f;
    private readonly VisualElement _knob = new VisualElement();
    private float _offset, _grabbed;

    public readonly VisualElement Content = new VisualElement();

    public HudScroll()
    {
        style.flexGrow = 1f;
        style.flexShrink = 1f;
        style.flexBasis = 0f;
        style.overflow = Overflow.Hidden;
        Content.style.position = Position.Absolute;
        Content.style.left = 0f;
        Content.style.right = BarRoom;
        Add(Content);
        _knob.style.backgroundColor = HudStyle.Mid;
        Add(_knob);
        RegisterCallback<WheelEvent>(e => { MoveTo(_offset + Mathf.Clamp(e.delta.y, -1f, 1f) * WheelStep); e.StopPropagation(); });
        _knob.RegisterCallback<PointerDownEvent>(e => { _knob.CapturePointer(e.pointerId); _grabbed = e.localPosition.y; });
        _knob.RegisterCallback<PointerMoveEvent>(e => { if (_knob.HasPointerCapture(e.pointerId)) MoveTo((this.WorldToLocal(e.position).y - _grabbed) / Mathf.Max(1f, High - KnobHigh) * Most); });
        _knob.RegisterCallback<PointerUpEvent>(e => _knob.ReleasePointer(e.pointerId));
        RegisterCallback<GeometryChangedEvent>(e => MoveTo(_offset));
        Content.RegisterCallback<GeometryChangedEvent>(e => MoveTo(_offset));
    }

    private float High { get { return Real(layout.height); } }
    private float ContentHigh { get { return Real(Content.layout.height); } }
    private float Most { get { return Mathf.Max(0f, ContentHigh - High); } }
    private float KnobHigh { get { return Mathf.Max(ShortestKnob, High * High / Mathf.Max(1f, ContentHigh)); } }

    private static float Real(float size) { return float.IsNaN(size) ? 0f : size; }   // nothing has a size before the first layout

    public void ToTop() { MoveTo(0f); }

    private void MoveTo(float offset)
    {
        _offset = Mathf.Clamp(offset, 0f, Most);
        Content.style.top = -_offset;
        _knob.style.display = Most > 0f ? DisplayStyle.Flex : DisplayStyle.None;
        if (Most > 0f) HudDocument.Place(_knob, new Rect(layout.width - BarWide, (High - KnobHigh) * _offset / Most, BarWide, KnobHigh));
    }
}
