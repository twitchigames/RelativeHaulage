using System;
using UnityEngine;
using UnityEngine.UIElements;
using RelativisticTrader.Core;

/// <summary>
/// The interface of the designer, made of the same cased panels as the cockpit. Left: what to build or paint with. Right: how.
/// Top: the pages, undo and the name. The design itself is seen through the window in the middle.
/// </summary>
public sealed partial class DesignerPanels : IDisposable
{
    // All sizes are for a 900 pixel tall screen and scale with the height, like the panels in flight.
    private const float Margin = 10f, Gap = 8f, Side = 288f, TopHigh = 58f, BottomHigh = 42f;
    private const float PadAcross = 12f, PadDown = 9f, Row = HudButton.High, Space = 6f;
    private const float Around = CasedPanel.Pad;

    private readonly DesignerScreen _screen;
    private readonly PartHandles _handles;
    private readonly PartGizmo _gizmo;

    private readonly GameObject _object;
    private readonly PanelSettings _settings;
    private readonly VisualElement _root;
    private readonly HudBackdrop _backdrop = new HudBackdrop();
    private readonly CasedPanel _view = new CasedPanel { HoleInScreen = true }, _top = new CasedPanel(), _left = new CasedPanel(), _right = new CasedPanel(), _bottom = new CasedPanel();
    private readonly HudScroll _leftScroll = new HudScroll(), _rightScroll = new HudScroll();
    private readonly LiveArea[] _areas;
    private readonly HandleLayer _handleLayer;
    private readonly Label _help, _hint;
    private DesignerMouse _mouse;

    public DesignerPanels(DesignerScreen screen)
    {
        _screen = screen;
        _handles = new PartHandles(screen);
        _gizmo = new PartGizmo(screen);
        _handleLayer = new HandleLayer(DrawHandles);
        HudStyle.LoadFonts();
        _settings = HudDocument.MakeSettings();
        _object = new GameObject("Designer panels");
        _object.SetActive(false);   // the document makes its root when it wakes up, and needs the settings then
        UIDocument document = _object.AddComponent<UIDocument>();
        document.panelSettings = _settings;
        document.sortingOrder = SortingOrder;
        _object.SetActive(true);
        _root = document.rootVisualElement;
        _root.pickingMode = PickingMode.Ignore;

        foreach (VisualElement each in new VisualElement[] { _handleLayer, _backdrop, _view, _top, _left, _right, _bottom }) _root.Add(each);
        foreach (CasedPanel each in new[] { _top, _left, _right }) SetPadding(each.Content);
        SetPadding(_bottom.Content, 0f);
        _help = HudStyle.MonoLabel("", 15f, HudStyle.Mid, TextAnchor.MiddleLeft);
        _help.style.flexGrow = 1f;
        _bottom.Content.Add(_help);

        LiveArea top = new LiveArea(() => _screen.Host != null, MakeTop), sections = new LiveArea(() => IsBuilding, MakeSections),
            left = new LiveArea(LeftDependsOn, MakeLeft), right = new LiveArea(RightDependsOn, MakeRight), tools = new LiveArea(ToolsDependOn, MakeTools);
        _areas = new[] { top, sections, left, right, tools };
        top.style.flexGrow = 1f;
        _top.Content.Add(top);
        _left.Content.Add(sections);
        _left.Content.Add(_leftScroll);
        _leftScroll.Content.Add(left);
        _right.Content.Add(_rightScroll);
        _rightScroll.Content.Add(right);
        tools.style.position = Position.Absolute;
        tools.style.left = tools.style.bottom = IconGap;
        _view.Content.Add(tools);

        _hint = HudStyle.MonoLabel("", 15f, HudStyle.Bright, TextAnchor.MiddleLeft);
        _hint.style.position = Position.Absolute;
        _hint.style.backgroundColor = HudStyle.ScreenFill;
        SetPadding(_hint, 4f, 8f);
        SetEdge(_hint, HudStyle.Mid);
        _root.Add(_hint);
        Place();
    }

    private const int SortingOrder = 10;   // above the panels of the cockpit

    private DesignerState State { get { return _screen.State; } }
    private static float Width { get { return Screen.width / DesignView.Scale; } }
    private const float Height = DesignView.Height;

    /// <summary>The Build page has no panel on the right, so that there is more room for the design.</summary>
    private bool HasRight { get { return State.Page != DesignerPage.Build; } }
    private bool IsBuilding { get { return State.Page == DesignerPage.Build || State.Page == DesignerPage.Decals; } }

    // ---- Where everything is ----

    private Rect ViewPanel
    {
        get
        {
            const float Above = Margin + TopHigh + Gap;
            float left = Margin + Side + Gap, right = HasRight ? Margin + Side + Gap : Margin;
            return new Rect(left, Above, Width - left - right, Height - Above - Margin - BottomHigh - Gap);
        }
    }

    /// <summary>The window through which the design is seen.</summary>
    private Rect Window { get { Rect r = ViewPanel; return new Rect(r.x + Around, r.y + Around, r.width - Around * 2f, r.height - Around * 2f); } }

    /// <summary>The same window as shares of the screen, counted from the bottom left.</summary>
    public Rect Free { get { Rect w = Window; return new Rect(w.x / Width, 1f - w.yMax / Height, w.width / Width, w.height / Height); } }

    private void Place()
    {
        Rect view = ViewPanel;
        HudDocument.Place(_view, view);
        HudDocument.Place(_top, new Rect(Margin, Margin, Width - Margin * 2f, TopHigh));
        HudDocument.Place(_left, new Rect(Margin, view.y, Side, view.height));
        HudDocument.Place(_right, new Rect(Width - Margin - Side, view.y, Side, view.height));
        HudDocument.Place(_bottom, new Rect(Margin, Height - Margin - BottomHigh, Width - Margin * 2f, BottomHigh));
        _right.style.display = HasRight ? DisplayStyle.Flex : DisplayStyle.None;
        _backdrop.Place(new Rect(0f, 0f, Width, Height), Window);
    }

    /// <summary>Whether the mouse is on something of the interface, so that it means nothing for the design.</summary>
    public bool HasMouse { get { return !_mouse.IsFree || _handles.Covers(_mouse.At) || _gizmo.HoldsMouse; } }

    /// <summary>Whether something is being typed, so that keys are letters and not commands.</summary>
    public bool IsTyping { get { return _root.focusController != null && _root.focusController.focusedElement != null; } }

    /// <summary>Whether something is being typed, or a button or slider is held. Until it ends, it is one change.</summary>
    public bool IsInUse { get { return IsTyping || _root.panel.GetCapturingElement(PointerId.mousePointerId) != null; } }

    public void StopTyping()
    {
        if (IsTyping) _root.focusController.focusedElement.Blur();
    }

    private bool IsTypingIn(VisualElement field)
    {
        var focused = IsTyping ? _root.focusController.focusedElement as VisualElement : null;
        return field != null && focused != null && (field == focused || field.Contains(focused));
    }

    // ---- Every frame ----

    /// <summary>Call once a frame, before the design reads the mouse.</summary>
    public void Update()
    {
        Place();
        ReadMouse();
        UpdateHandles();
        foreach (LiveArea area in _areas) area.Refresh();
        ShowHelp();
        ShowHint();
    }

    private void ReadMouse()
    {
        UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
        _mouse = new DesignerMouse { At = DesignView.Mouse, IsShiftDown = DesignerKeys.IsShiftDown };
        if (mouse == null) return;
        _mouse.IsDown = mouse.leftButton.isPressed;
        _mouse.WasPressed = mouse.leftButton.wasPressedThisFrame;
        _mouse.IsFree = Window.Contains(_mouse.At) && _root.panel.Pick(_mouse.At) == null;
    }

    private PlacedPart HandledPart { get { return State.IsSpinning ? null : _screen.ChosenPart; } }

    private void UpdateHandles()
    {
        PlacedPart part = HandledPart;
        bool isSize = State.Tool == HandleTool.Size;
        if (part == null || !isSize) _handles.Hide(); else _handles.Update(part, Window, _mouse, _screen.View);
        if (part == null || isSize) _gizmo.Hide(); else _gizmo.Update(part, State.Tool == HandleTool.Turn, _mouse, _screen.View);
        part = HandledPart;   // it is another one after a change
        _handleLayer.Begin(Window, part != null);
        if (part != null && isSize) _handles.Write(_handleLayer, part);
        else if (part != null) _gizmo.Write(_handleLayer, part, _screen.View);
        _handleLayer.End();
    }

    private void DrawHandles(HandleInk ink)
    {
        PlacedPart part = HandledPart;
        if (part == null) return;
        if (State.Tool == HandleTool.Size) _handles.Draw(ink, part); else _gizmo.Draw(ink, part, State.Tool == HandleTool.Turn, _screen.View);
    }

    private void ShowHelp()
    {
        const string ViewHelp = "   Right drag turns the view, middle drag moves it.";
        string ship = _screen.Host != null ? _screen.Host.ShipStatus : "", message = ship.Length > 0 ? "SHIP: " + ship : State.Message;   // an alarm of the ship comes first
        bool hasMessage = message.Length > 0;
        HudStyle.SetText(_help, hasMessage ? message : HelpOfPage + ViewHelp);
        Color colour = hasMessage ? HudStyle.Warn : HudStyle.Mid;
        if (_help.style.color != colour) _help.style.color = colour;
    }

    private string HelpOfPage
    {
        get
        {
            switch (State.Page)
            {
                case DesignerPage.Build: return BuildHelp;
                case DesignerPage.Paint: return "Left click paints.   D next design.   Alt and click picks up paint.";
                case DesignerPage.Decals: return DecalHelp;
                default: return "Give your faction a name and a home star, then save.";
            }
        }
    }

    /// <summary>Shows what the box under the mouse is for, next to the mouse.</summary>
    private void ShowHint()
    {
        const float Aside = 16f, Above = 34f;
        VisualElement under = _root.panel.Pick(_mouse.At);
        while (under != null && !(under is HudBox)) under = under.parent;
        string text = under != null ? ((HudBox)under).Hint : null;
        _hint.style.display = text != null ? DisplayStyle.Flex : DisplayStyle.None;
        if (text == null) return;
        HudStyle.SetText(_hint, text);
        float wide = float.IsNaN(_hint.layout.width) ? 0f : _hint.layout.width;
        _hint.style.left = Mathf.Clamp(_mouse.At.x + Aside, Margin, Mathf.Max(Margin, Width - Margin - wide));
        _hint.style.top = Mathf.Max(Margin, _mouse.At.y - Above);
    }

    // ---- The top ----

    private void MakeTop(LiveArea area)
    {
        const float PageWide = 84f, ToolWide = 84f, NameWide = 230f, Apart = 22f;
        area.style.flexDirection = FlexDirection.Row;
        area.style.alignItems = Align.Center;
        foreach (DesignerPage page in new[] { DesignerPage.Build, DesignerPage.Paint, DesignerPage.Save })   // the decals are a section of the Build page
        {
            DesignerPage own = page;
            Add(area, area, page.ToString(), () => Open(own), () => State.Page == own || (own == DesignerPage.Build && State.Page == DesignerPage.Decals), null, PageWide);
        }
        area.Add(Blank(Apart));
        Add(area, area, "Undo", _screen.Undo, null, () => _screen.Session.CanUndo, ToolWide);
        Add(area, area, "Redo", _screen.Redo, null, () => _screen.Session.CanRedo, ToolWide);
        Add(area, area, "Show all", _screen.LookAtAll, null, null, ToolWide + 16f);
        Add(area, area, "Spin", () => State.IsSpinning = !State.IsSpinning, () => State.IsSpinning, null, ToolWide);
        VisualElement push = Blank(0f);
        push.style.flexGrow = 1f;
        area.Add(push);
        Label title = HudStyle.TitleLabel("NAME");
        title.style.marginRight = 10f;
        area.Add(title);
        var name = new HudField(LongestName, _screen.Session.Rename) { style = { width = NameWide, flexGrow = 0f } };
        area.Add(name);
        area.Keep(() => name.Show(_screen.Session.Name));
        if (_screen.Host != null) MakeFlightCorner(area);
    }

    /// <summary>While the ship flies on behind the designer: its clock, and the way back.</summary>
    private void MakeFlightCorner(LiveArea area)
    {
        const float ClockWide = 210f, BackWide = 124f;
        area.Add(Blank(Space * 3f));
        area.Add(HudStyle.TitleLabel("SHIP"));
        Label clock = HudStyle.MonoLabel("", 16f, HudStyle.Bright, TextAnchor.MiddleRight);
        clock.style.width = ClockWide;
        clock.style.marginRight = Space * 2f;
        area.Add(clock);
        area.Keep(() => HudStyle.SetText(clock, _screen.Host.ShipClock));
        Add(area, area, "To the ship", _screen.Host.Close, null, null, BackWide);
    }

    private void Open(DesignerPage page)
    {
        State.Page = page;
        State.NewPart = null;
    }

    // ---- The sides ----

    private object LeftDependsOn()
    {
        switch (State.Page)
        {
            case DesignerPage.Build: return (State.Page, State.Section);
            case DesignerPage.Save: return (State.Page, _factionsRead, _screen.Session.HasUnsavedChanges);
            default: return State.Page;
        }
    }

    private void MakeLeft(LiveArea area)
    {
        _leftScroll.ToTop();
        switch (State.Page)
        {
            case DesignerPage.Build: MakeParts(area); break;
            case DesignerPage.Paint: MakeBrushes(area); break;
            case DesignerPage.Decals: MakeDecals(area); break;
            default: MakeFactions(area); break;
        }
    }

    private object RightDependsOn()
    {
        switch (State.Page)
        {
            case DesignerPage.Decals: return DecalOptionsDependOn();
            case DesignerPage.Save: return (State.Page, _screen.Session.Kind);
            default: return State.Page;
        }
    }

    private void MakeRight(LiveArea area)
    {
        _rightScroll.ToTop();
        switch (State.Page)
        {
            case DesignerPage.Paint: MakePaintOptions(area); break;
            case DesignerPage.Decals: MakeDecalOptions(area); break;
            case DesignerPage.Save: MakeSave(area); break;
        }
    }

    // ---- What all pages are made of ----

    private const int LongestName = 64;

    private static void SetPadding(VisualElement element, float down = PadDown, float across = PadAcross)
    {
        element.style.paddingTop = element.style.paddingBottom = down;
        element.style.paddingLeft = element.style.paddingRight = across;
    }

    private static void SetEdge(VisualElement element, Color colour)
    {
        element.style.borderLeftWidth = element.style.borderRightWidth = element.style.borderTopWidth = element.style.borderBottomWidth = 1f;
        element.style.borderLeftColor = element.style.borderRightColor = element.style.borderTopColor = element.style.borderBottomColor = colour;
    }

    private static VisualElement Blank(float wide) { return new VisualElement { pickingMode = PickingMode.Ignore, style = { width = wide, flexShrink = 0f } }; }

    /// <summary>A row in which things lie next to each other, and go on in the next line when it is full.</summary>
    private static VisualElement AddRow(VisualElement to)
    {
        var row = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center, flexShrink = 0f } };
        to.Add(row);
        return row;
    }

    private static void AddHeading(VisualElement to, string text)
    {
        Label title = HudStyle.TitleLabel(text.ToUpperInvariant());
        if (to.childCount > 0) title.style.marginTop = 14f;
        to.Add(title);
        to.Add(HudStyle.Hairline(6f, 8f));
    }

    private static Label AddText(VisualElement to, string text, bool isSoft = false)
    {
        Label label = HudStyle.MonoLabel(text, 15f, isSoft ? HudStyle.Dim : HudStyle.Mid, TextAnchor.UpperLeft);
        label.style.whiteSpace = WhiteSpace.Normal;
        label.style.marginTop = label.style.marginBottom = 3f;
        label.style.flexShrink = 0f;
        to.Add(label);
        return label;
    }

    /// <summary>Puts a button somewhere in an area. isPicked and isEnabled are asked again every frame.</summary>
    private static HudButton Add(LiveArea area, VisualElement to, string text, Action press, Func<bool> isPicked = null, Func<bool> isEnabled = null, float wide = 0f)
    {
        var button = new HudButton(text, press, wide);
        if (to.resolvedStyle.flexDirection == FlexDirection.Row || to.style.flexDirection == FlexDirection.Row) button.style.marginRight = Space; else button.style.marginBottom = Space;
        to.Add(button);
        if (isPicked != null || isEnabled != null) area.Keep(() => button.Show(isPicked != null && isPicked(), isEnabled == null || isEnabled()));
        return button;
    }

    private static HudField AddField(LiveArea area, VisualElement to, int longest, Func<string> now, Action<string> change)
    {
        var field = new HudField(longest, change);
        field.style.marginBottom = Space;
        to.Add(field);
        area.Keep(() => field.Show(now()));
        return field;
    }

    private static readonly int[] ColourShifts = { 16, 8, 0 };   // red, green and blue in a number

    private static void AddColours(LiveArea area, Func<int> now, Action<int> pick)
    {
        const float Size = 35f, Apart = 5f;
        VisualElement row = AddRow(area);
        foreach (int colour in DesignerBrush.Colours)
        {
            int own = colour;
            var box = new HudIcon(Size, null, () => pick(own), (ink, inside) => ink.Square(inside.center, Size * 0.5f - 5f, DesignerMaterials.ToColour(own)));
            box.style.marginRight = box.style.marginBottom = Apart;
            row.Add(box);
            area.Keep(() => box.Show(now() == own));
        }
        AddText(area, "Your own colour");
        foreach (int shift in ColourShifts)
        {
            int own = shift;
            VisualElement line = AddRow(area);
            Label name = AddText(line, own == 16 ? "Red" : own == 8 ? "Green" : "Blue", true);
            name.style.width = 52f;
            var slider = new HudSlider(0f, 255f, value => pick((now() & ~(255 << own)) | Mathf.RoundToInt(value) << own));
            line.Add(slider);
            area.Keep(() => slider.Show(now() >> own & 255));
        }
    }

    public void Dispose()
    {
        UnityEngine.Object.Destroy(_object);
        UnityEngine.Object.Destroy(_settings);
    }
}
