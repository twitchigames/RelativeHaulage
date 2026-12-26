using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using RelativisticTrader.Core;

/// <summary>
/// The cockpit panels, drawn with UI Toolkit around the sky window: the clocks, the battery, shield and throttle gauges,
/// the ship readout and the relative speed panel. The ship produces plain readouts and the panels only draw them. Where
/// each panel sits comes from <see cref="HudLayout"/>. The target icon panel is not here yet.
/// </summary>
public class HudPanels : MonoBehaviour
{
    [Tooltip("Title Font: Orbitron Regular, for panel titles. Found by itself in the editor from Assets/Game/Fonts if left empty. A built game needs it set here.")]
    public Font titleFont;
    [Tooltip("Title Bold Font: Orbitron Bold. Found by itself in the editor from Assets/Game/Fonts if left empty.")]
    public Font titleBoldFont;
    [Tooltip("Mono Font: Share Tech Mono, for numbers. Found by itself in the editor from Assets/Game/Fonts if left empty. A built game needs it set here.")]
    public Font monoFont;
    [Tooltip("Panel Settings: Optional. Leave empty and one is made at start-up, scaled to a 1600 by 900 layout. Assign a Panel Settings asset to take over.")]
    public PanelSettings panelSettings;

    private ShipController _ship;
    private FlightHud _hud;
    private ShieldEffect _shield;
    private PanelSettings _runtimeSettings;
    private UIDocument _doc;
    private bool _built;
    private bool _warnedNoRoot;

    private readonly CasedPanel[] _frames = new CasedPanel[8];
    private readonly Rect[] _placed = new Rect[8];
    private readonly VisualElement[] _strips = new VisualElement[4];
    private readonly Rect[] _stripPlaced = new Rect[4];

    // Time panel.
    private Label _timeNote, _shipClock, _targetKey, _targetClock;
    private Star _clockStar;   // a struct, so whether it has been set is kept separately
    private bool _hasClockStar;
    private float _nextClockStar;

    // Numbers and words on the panels are rewritten about 20 times a second, not every frame: that is as fast as digits can be
    // read, and each rewrite builds strings. Bars, the icon and clicks still run every frame, and a change of target rewrites
    // the text at once.
    private const float TextSeconds = 0.05f;
    private bool _textTick;
    private float _nextTextTick;
    private int _lastTargetKey = -2;

    // Gauges.
    private GaugeBar _batteryBar, _drainBar, _capacitorBar, _shieldBar, _throttleBar;
    private Label _batteryOut, _batteryDrain, _shieldLoad, _shieldNote, _throttlePct, _throttleG;

    // Ship readout.
    private Label _credits, _holdText;
    private GaugeBar _holdBar;
    private VisualElement _cargoRows;
    private string _cargoSignature = "";
    private readonly List<CargoRow> _rows = new List<CargoRow>();

    private struct CargoRow { public Label Name; public GaugeBar Bar; public Label Count; }

    // The ship readout pages: Ship, Pings, Trade and News. Tab flips through them.
    private const int ListRows = 7;
    private static readonly string[] PageNames = { "SHIP", "PINGS", "TRADE", "NEWS" };
    private ShipReadoutView _readout;
    private VisualElement _shipPage, _listPage;
    private Label _pageNote;
    private readonly List<Label> _pageTabs = new List<Label>();
    private readonly List<Label> _listMark = new List<Label>();
    private readonly List<Label> _listName = new List<Label>();
    private readonly List<Label> _listInfo = new List<Label>();
    private readonly List<ShipReadoutView.Row> _listRows = new List<ShipReadoutView.Row>();

    // Target panel.
    private TargetIcon _icon;
    private Label _tgtName, _tgtSub, _tgtInfo1, _tgtInfo2;
    // The hail icon in the target panel's corner: shown while hails are unread, and a click opens the hails screen.
    private Label _hailIcon;
    // The hails screen covers the target panel like comms does, but is separate from it.
    private HailsScreen _hailsScreen;
    private VisualElement _hailsBox;
    private readonly List<Label> _hailsLabels = new List<Label>();
    private readonly List<CommsView.Line> _hailsLines = new List<CommsView.Line>();

    // The comms panel takes over the target panel's space while it is open.
    private const int CommsLineCount = 23;
    private static readonly Color HoverFill = new Color(0.07f, 0.23f, 0.15f, 1f);   // a plain Color, as the style fields take one
    private CommsView _comms;
    private VisualElement _commsBox;
    private readonly List<Label> _commsLabels = new List<Label>();
    private readonly List<CommsView.Line> _commsLines = new List<CommsView.Line>();

    // Relative speed panel.
    private Label _relBig, _relC, _relClosing, _relSideways, _distance, _autopilot;
    private bool _relBigSmall;

    private void Start()
    {
        _ship = GetComponent<ShipController>();
        _hud = GetComponent<FlightHud>();
        _shield = GetComponent<ShieldEffect>();
        LoadFonts();

        PanelSettings ps = panelSettings;
        if (ps == null)
        {
            ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1600, 900);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 1f;   // follow the screen height, the same as HudLayout does
            ThemeStyleSheet theme = Resources.Load<ThemeStyleSheet>("UnityThemes/UnityDefaultRuntimeTheme");
            // The panels draw themselves and need no theme, but Unity warns if none is set, so an empty one stands in.
            if (theme == null) theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
            ps.themeStyleSheet = theme;
            _runtimeSettings = ps;
        }
        _doc = gameObject.AddComponent<UIDocument>();
        _doc.panelSettings = ps;
    }

    private void OnDestroy()
    {
        if (_runtimeSettings != null) Destroy(_runtimeSettings);
    }

    private void LoadFonts()
    {
#if UNITY_EDITOR
        if (titleFont == null) titleFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Fonts/Orbitron-Regular.ttf");
        if (titleBoldFont == null) titleBoldFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Fonts/Orbitron-Bold.ttf");
        if (monoFont == null) monoFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Fonts/ShareTechMono-Regular.ttf");
#endif
        if (titleFont == null || monoFont == null)
            Debug.LogWarning("HudPanels: the fonts are not set, so the panels use the default font. Assign them on the HudPanels component.");
        HudStyle.Title = titleFont;
        HudStyle.TitleBold = titleBoldFont != null ? titleBoldFont : titleFont;
        HudStyle.Mono = monoFont;
    }

    private void Update()
    {
        if (_ship == null || _ship.Ship == null) return;
        if (!_built)
        {
            VisualElement root = _doc != null ? _doc.rootVisualElement : null;
            if (root == null)
            {
                if (!_warnedNoRoot) { Debug.LogWarning("HudPanels: the UI document has no root yet."); _warnedNoRoot = true; }
                return;
            }
            Build(root);
            _built = true;
        }
        Place();

        int targetKey = _ship.HasTarget ? (_ship.TargetIsStation ? 1000000 + _ship.TargetStationIndex : _ship.TargetIndex) : -1;
        _textTick = Time.unscaledTime >= _nextTextTick || targetKey != _lastTargetKey;
        if (_textTick) _nextTextTick = Time.unscaledTime + TextSeconds;
        _lastTargetKey = targetKey;

        Refresh();
    }

    // ---------------- building ----------------

    private static VisualElement Row()
    {
        VisualElement v = new VisualElement();
        v.pickingMode = PickingMode.Ignore;
        v.style.flexDirection = FlexDirection.Row;
        v.style.alignItems = Align.Center;
        v.style.flexShrink = 0f;
        return v;
    }

    private static VisualElement Column()
    {
        VisualElement v = new VisualElement();
        v.pickingMode = PickingMode.Ignore;
        v.style.flexDirection = FlexDirection.Column;
        return v;
    }

    private static void Pad(VisualElement v, float top, float right, float bottom, float left)
    {
        v.style.paddingTop = top; v.style.paddingRight = right; v.style.paddingBottom = bottom; v.style.paddingLeft = left;
    }

    private CasedPanel Frame(VisualElement root, HudPanel panel)
    {
        CasedPanel f = new CasedPanel();
        root.Add(f);
        _frames[(int)panel] = f;
        return f;
    }

    private void Build(VisualElement root)
    {
        root.style.position = Position.Absolute;
        root.style.left = 0f; root.style.top = 0f; root.style.right = 0f; root.style.bottom = 0f;
        root.pickingMode = PickingMode.Ignore;

        // The backdrop: four strips round the sky window, so the sky shows through between them.
        for (int i = 0; i < _strips.Length; i++)
        {
            VisualElement strip = new VisualElement();
            strip.pickingMode = PickingMode.Ignore;
            strip.style.position = Position.Absolute;
            strip.style.backgroundColor = HudStyle.Backdrop;
            root.Add(strip);
            _strips[i] = strip;
        }

        CasedPanel main = Frame(root, HudPanel.Main);
        main.HoleInScreen = true;

        BuildTime(Frame(root, HudPanel.Time));
        BuildTarget(Frame(root, HudPanel.Target));
        BuildBattery(Frame(root, HudPanel.Battery));
        BuildShield(Frame(root, HudPanel.Shield));
        BuildThrottle(Frame(root, HudPanel.Throttle));
        BuildShip(Frame(root, HudPanel.Ship));
        BuildRelSpeed(Frame(root, HudPanel.RelSpeed));
    }

    private void BuildTime(CasedPanel f)
    {
        VisualElement c = f.Content;
        Pad(c, 9f, 14f, 9f, 14f);

        VisualElement head = Row();
        head.style.justifyContent = Justify.SpaceBetween;
        head.Add(HudStyle.TitleLabel("TIME"));
        _timeNote = HudStyle.MonoLabel("", 13f, HudStyle.Bright, TextAnchor.MiddleRight);
        head.Add(_timeNote);
        c.Add(head);
        c.Add(HudStyle.Hairline(7f, 9f));

        c.Add(ClockRow("SHIP", out _shipClock, out Label shipKey, 5f));
        c.Add(ClockRow("TARGET", out _targetClock, out _targetKey, 0f));
    }

    private VisualElement ClockRow(string key, out Label value, out Label keyLabel, float marginBottom)
    {
        VisualElement r = Row();
        r.style.marginBottom = marginBottom;
        keyLabel = HudStyle.Text(key, 11f, HudStyle.Mid, HudStyle.Title, TextAnchor.MiddleLeft, 2.2f);
        keyLabel.style.width = 80f;
        keyLabel.style.flexShrink = 0f;
        value = HudStyle.MonoLabel("", 17f, HudStyle.Bright, TextAnchor.MiddleRight);
        value.style.flexGrow = 1f;
        r.Add(keyLabel);
        r.Add(value);
        return r;
    }

    // A box with a title on the left, a bar area in the middle and two lines of values on the right.
    private VisualElement GaugeBox(CasedPanel f, string title, out VisualElement barArea, out Label line1, out Label line2)
    {
        VisualElement c = f.Content;
        c.style.flexDirection = FlexDirection.Row;
        c.style.alignItems = Align.Center;
        Pad(c, 5f, 12f, 5f, 12f);

        Label t = HudStyle.TitleLabel(title);
        t.style.width = 92f;
        t.style.flexShrink = 0f;
        c.Add(t);

        barArea = Column();
        barArea.style.flexGrow = 1f;
        barArea.style.justifyContent = Justify.Center;
        barArea.style.marginRight = 12f;
        c.Add(barArea);

        VisualElement values = Column();
        values.style.width = 122f;
        values.style.flexShrink = 0f;
        line1 = HudStyle.MonoLabel("", 11f, HudStyle.Bright, TextAnchor.MiddleRight);
        line2 = HudStyle.MonoLabel("", 11f, HudStyle.Dim, TextAnchor.MiddleRight);
        values.Add(line1);
        values.Add(line2);
        c.Add(values);
        return c;
    }

    private void BuildTarget(CasedPanel f)
    {
        VisualElement c = f.Content;
        Pad(c, 12f, 16f, 12f, 16f);
        c.Add(HudStyle.TitleLabel("TARGET"));

        _icon = new TargetIcon();
        _icon.style.flexGrow = 1f;
        c.Add(_icon);

        _tgtName = HudStyle.Text("", 19f, HudStyle.Bright, HudStyle.Mono, TextAnchor.MiddleCenter, 1.5f);
        _tgtSub = HudStyle.Text("", 12f, HudStyle.Dim, HudStyle.Mono, TextAnchor.MiddleCenter, 1.5f);
        _tgtSub.style.marginTop = 3f;
        _tgtInfo1 = HudStyle.Text("", 12f, HudStyle.Mid, HudStyle.Mono, TextAnchor.MiddleCenter, 1f);
        _tgtInfo1.style.marginTop = 8f;
        _tgtInfo2 = HudStyle.Text("", 12f, HudStyle.Mid, HudStyle.Mono, TextAnchor.MiddleCenter, 1f);
        c.Add(_tgtName);
        c.Add(_tgtSub);
        c.Add(_tgtInfo1);
        c.Add(_tgtInfo2);

        _hailIcon = HudStyle.MonoLabel("", 13f, HudStyle.Warn, TextAnchor.MiddleRight);
        _hailIcon.style.position = Position.Absolute;
        _hailIcon.style.top = 10f;
        _hailIcon.style.right = 14f;
        _hailIcon.style.display = DisplayStyle.None;
        c.Add(_hailIcon);

        // The comms panel and the hails screen each cover all of it, and are shown only while open.
        _commsBox = LineBox("COMMS", _commsLabels);
        c.Add(_commsBox);
        _hailsBox = LineBox("HAILS", _hailsLabels);
        c.Add(_hailsBox);
    }

    // A screen of clickable text lines that covers the target panel, hidden until shown.
    private VisualElement LineBox(string title, List<Label> labels)
    {
        var box = new VisualElement();
        box.pickingMode = PickingMode.Ignore;
        box.style.position = Position.Absolute;
        box.style.left = 0f; box.style.top = 0f; box.style.right = 0f; box.style.bottom = 0f;
        box.style.backgroundColor = HudStyle.ScreenFill;
        box.style.display = DisplayStyle.None;
        Pad(box, 12f, 16f, 12f, 16f);
        box.Add(HudStyle.TitleLabel(title));
        box.Add(HudStyle.Hairline(6f, 8f));
        for (int i = 0; i < CommsLineCount; i++)
        {
            Label l = HudStyle.MonoLabel("", 15f, HudStyle.Mid, TextAnchor.MiddleLeft);
            l.style.height = 20f;
            l.style.flexShrink = 0f;
            box.Add(l);
            labels.Add(l);
        }
        return box;
    }

    private void RefreshComms()
    {
        _commsLines.Clear();
        _comms.BuildLines(_commsLines);
        int hover = DrawLines(_commsLabels, _commsLines);
        // A click on a line does what its number key would do. Lines are placed from the lines just built, so they match what was clicked.
        if (hover >= 0 && ShipInput.PressedMouse()) _comms.Click(_commsLines[hover].Choice);
    }

    private void RefreshHails()
    {
        _hailsLines.Clear();
        _hailsScreen.BuildLines(_hailsLines);
        int hover = DrawLines(_hailsLabels, _hailsLines);
        if (hover >= 0 && ShipInput.PressedMouse()) _hailsScreen.Click(_hailsLines[hover].Choice);
    }

    // Writes lines into a screen's labels, highlighting the clickable line under the mouse, and says which one that is (or -1).
    private int DrawLines(List<Label> labels, List<CommsView.Line> lines)
    {
        int hover = FindHoveredLine(labels, lines);
        for (int i = 0; i < labels.Count; i++)
        {
            if (i >= lines.Count) { HudStyle.SetText(labels[i], ""); labels[i].style.backgroundColor = Color.clear; continue; }
            CommsView.Line line = lines[i];
            HudStyle.SetText(labels[i], line.Text);
            labels[i].style.color = i == hover ? HudStyle.Bright
                                  : line.Style == CommsView.LineStyle.Bright ? HudStyle.Bright
                                  : line.Style == CommsView.LineStyle.Dim ? HudStyle.Dim
                                  : line.Style == CommsView.LineStyle.Warn ? HudStyle.Warn
                                  : line.Style == CommsView.LineStyle.Disabled ? HudStyle.Rim
                                  : HudStyle.Mid;
            labels[i].style.backgroundColor = i == hover ? HoverFill : Color.clear;
        }
        return hover;
    }

    // The mouse in the panel's own scaled units. The mouse comes in screen pixels. False when there is no panel yet.
    private bool MouseInPanel(out Vector2 p)
    {
        p = Vector2.zero;
        VisualElement root = _doc != null ? _doc.rootVisualElement : null;
        if (root == null || root.panel == null) return false;
        Vector2 mouse = ShipInput.MouseScreenPosition();
        p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(mouse.x, Screen.height - mouse.y));
        return true;
    }

    // The hail icon: the number of unread hails, brighter under the mouse. A click opens the hails screen. The target never changes.
    private void RefreshHailIcon()
    {
        int unread = _ship.Messages != null ? _ship.Messages.UnreadCount(HailWatcher.Category) : 0;
        if (unread == 0) { _hailIcon.style.display = DisplayStyle.None; return; }
        _hailIcon.style.display = DisplayStyle.Flex;
        HudStyle.SetText(_hailIcon, "HAIL " + unread);
        Vector2 p;
        bool over = MouseInPanel(out p) && _hailIcon.worldBound.Contains(p);
        _hailIcon.style.color = over ? HudStyle.Bright : HudStyle.Warn;
        _hailIcon.style.backgroundColor = over ? HoverFill : Color.clear;
        if (over && ShipInput.PressedMouse()) _hailsScreen.Open();
    }

    // Which clickable line the mouse is over, or -1.
    private int FindHoveredLine(List<Label> labels, List<CommsView.Line> lines)
    {
        Vector2 p;
        if (!MouseInPanel(out p)) return -1;
        for (int i = 0; i < labels.Count && i < lines.Count; i++)
        {
            if (lines[i].Choice == CommsView.NoChoice) continue;
            if (labels[i].worldBound.Contains(p)) return i;
        }
        return -1;
    }

    private void BuildBattery(CasedPanel f)
    {
        VisualElement area;
        GaugeBox(f, "BATTERY", out area, out _batteryOut, out _batteryDrain);
        _batteryBar = new GaugeBar(HudStyle.BatteryColour, false);
        _batteryBar.style.height = 13f;
        _drainBar = new GaugeBar(HudStyle.GreenColour, false);
        _drainBar.style.height = 5f;
        _drainBar.style.marginTop = 3f;
        // The capacitor bar sits above the battery bar and shows only while the capacitor is covering an overdraw.
        _capacitorBar = new GaugeBar(t => HudStyle.Warn, true);
        _capacitorBar.style.height = 5f;
        _capacitorBar.style.marginBottom = 3f;
        _capacitorBar.style.display = DisplayStyle.None;
        area.Add(_capacitorBar);
        area.Add(_batteryBar);
        area.Add(_drainBar);
    }

    private void BuildShield(CasedPanel f)
    {
        VisualElement area;
        GaugeBox(f, "SHIELD", out area, out _shieldLoad, out _shieldNote);
        _shieldBar = new GaugeBar(HudStyle.ShieldColour, true);
        _shieldBar.style.height = 13f;
        area.Add(_shieldBar);
    }

    private void BuildThrottle(CasedPanel f)
    {
        VisualElement area;
        GaugeBox(f, "THROTTLE", out area, out _throttlePct, out _throttleG);
        _throttleBar = new GaugeBar(HudStyle.GreenColour, false);
        _throttleBar.style.height = 13f;
        area.Add(_throttleBar);
    }

    private void BuildShip(CasedPanel f)
    {
        VisualElement c = f.Content;
        c.style.flexDirection = FlexDirection.Column;
        Pad(c, 9f, 20f, 9f, 20f);

        // The page names along the top, the current one bright. The note on the right says how to flip and where a list is scrolled to.
        VisualElement head = Row();
        head.style.justifyContent = Justify.SpaceBetween;
        VisualElement tabs = Row();
        for (int i = 0; i < PageNames.Length; i++)
        {
            Label tab = HudStyle.TitleLabel(PageNames[i]);
            tab.style.marginRight = 22f;
            tabs.Add(tab);
            _pageTabs.Add(tab);
        }
        _pageNote = HudStyle.MonoLabel("", 12f, HudStyle.Dim, TextAnchor.MiddleRight);
        head.Add(tabs);
        head.Add(_pageNote);
        c.Add(head);
        c.Add(HudStyle.Hairline(7f, 6f));

        _shipPage = Row();
        _shipPage.style.flexGrow = 1f;
        c.Add(_shipPage);

        _listPage = Column();
        _listPage.style.flexGrow = 1f;
        _listPage.style.overflow = Overflow.Hidden;
        _listPage.style.display = DisplayStyle.None;
        for (int i = 0; i < ListRows; i++)
        {
            VisualElement row = Row();
            row.style.height = 20f;
            Label mark = ListCell(14f, 26f, TextAnchor.MiddleCenter);
            Label name = ListCell(14f, 210f, TextAnchor.MiddleLeft);
            Label info = ListCell(14f, 0f, TextAnchor.MiddleLeft);
            info.style.flexGrow = 1f;
            info.style.flexShrink = 1f;
            row.Add(mark); row.Add(name); row.Add(info);
            _listPage.Add(row);
            _listMark.Add(mark); _listName.Add(name); _listInfo.Add(info);
        }
        c.Add(_listPage);

        VisualElement left = Column();
        left.style.width = 236f;
        left.style.flexShrink = 0f;
        left.style.marginRight = 32f;
        left.Add(HudStyle.TitleLabel("CREDITS"));
        _credits = HudStyle.MonoLabel("", 32f, HudStyle.Bright, TextAnchor.MiddleLeft);
        left.Add(_credits);
        Label holdTitle = HudStyle.TitleLabel("HOLD");
        holdTitle.style.marginTop = 12f;
        left.Add(holdTitle);
        VisualElement holdRow = Row();
        _holdBar = new GaugeBar(HudStyle.GreenColour, false);
        _holdBar.style.flexGrow = 1f;
        _holdBar.style.height = 12f;
        _holdBar.style.marginRight = 10f;
        _holdText = HudStyle.MonoLabel("", 16f, HudStyle.Bright, TextAnchor.MiddleRight);
        holdRow.Add(_holdBar);
        holdRow.Add(_holdText);
        left.Add(holdRow);
        _shipPage.Add(left);

        VisualElement right = Column();
        right.style.flexGrow = 1f;
        right.style.flexShrink = 1f;
        right.Add(HudStyle.TitleLabel("CARGO"));
        right.Add(HudStyle.Hairline(7f, 2f));
        _cargoRows = Column();
        _cargoRows.style.flexGrow = 1f;
        _cargoRows.style.overflow = Overflow.Hidden;
        right.Add(_cargoRows);
        _shipPage.Add(right);
    }

    private static Label ListCell(float size, float width, TextAnchor align)
    {
        Label l = HudStyle.MonoLabel("", size, HudStyle.Mid, align);
        if (width > 0f) l.style.width = width;
        l.style.flexShrink = 0f;
        l.style.whiteSpace = WhiteSpace.NoWrap;
        l.style.overflow = Overflow.Hidden;
        return l;
    }

    private void BuildRelSpeed(CasedPanel f)
    {
        VisualElement c = f.Content;
        Pad(c, 8f, 16f, 8f, 16f);
        c.Add(HudStyle.TitleLabel("REL SPEED"));
        c.Add(HudStyle.Hairline(7f, 7f));

        VisualElement big = Row();
        big.style.justifyContent = Justify.SpaceBetween;
        _relBig = HudStyle.MonoLabel("", 30f, HudStyle.Bright, TextAnchor.MiddleLeft);
        _relBig.style.flexShrink = 1f;   // give way to the c figure rather than run over it
        _relC = HudStyle.MonoLabel("", 12f, HudStyle.Dim, TextAnchor.MiddleRight);
        _relC.style.flexShrink = 0f;
        _relC.style.marginLeft = 8f;
        big.Add(_relBig);
        big.Add(_relC);
        c.Add(big);

        _relClosing = HudStyle.MonoLabel("", 13f, HudStyle.Bright, TextAnchor.MiddleLeft);
        _relClosing.style.marginTop = 4f;
        _relSideways = HudStyle.MonoLabel("", 13f, HudStyle.Bright, TextAnchor.MiddleLeft);
        c.Add(_relClosing);
        c.Add(_relSideways);

        VisualElement spacer = new VisualElement();
        spacer.pickingMode = PickingMode.Ignore;
        spacer.style.height = 9f;
        spacer.style.flexShrink = 0f;
        c.Add(spacer);
        c.Add(ClockRowLike("DISTANCE", out _distance, 4f));
        c.Add(ClockRowLike("AUTOPILOT", out _autopilot, 0f));
    }

    private VisualElement ClockRowLike(string key, out Label value, float marginBottom)
    {
        Label keyLabel;
        VisualElement r = ClockRow(key, out value, out keyLabel, marginBottom);
        keyLabel.style.width = 100f;
        value.style.fontSize = 16f;
        return r;
    }

    // ---------------- placing ----------------

    private static void PlaceElement(VisualElement e, Rect r)
    {
        e.style.left = r.x;
        e.style.top = r.y;
        e.style.width = r.width;
        e.style.height = r.height;
    }

    // Moves the panels to where HudLayout says, in layout units. Only touches a panel whose rectangle has changed.
    private void Place()
    {
        float s = HudLayout.Scale;
        for (int i = 0; i < _frames.Length; i++)
        {
            if (_frames[i] == null) continue;
            Rect r = HudLayout.PanelRect((HudPanel)i);
            Rect u = new Rect(r.x / s, r.y / s, r.width / s, r.height / s);
            if (u == _placed[i]) continue;
            _placed[i] = u;
            PlaceElement(_frames[i], u);
        }

        Rect v = HudLayout.View;
        float sw = Screen.width / s, sh = Screen.height / s;
        Rect view = new Rect(v.x / s, v.y / s, v.width / s, v.height / s);
        Rect[] strip =
        {
            new Rect(0f, 0f, sw, view.y),
            new Rect(0f, view.yMax, sw, sh - view.yMax),
            new Rect(0f, view.y, view.x, view.height),
            new Rect(view.xMax, view.y, sw - view.xMax, view.height),
        };
        for (int i = 0; i < _strips.Length; i++)
        {
            if (strip[i] == _stripPlaced[i]) continue;
            _stripPlaced[i] = strip[i];
            PlaceElement(_strips[i], strip[i]);
        }
    }

    // ---------------- readouts ----------------

    // Speed in km/s without an exponent, which would not fit in the panel: more decimals when it is slow, thousands separators when it is fast.
    private static string Kms(double c)
    {
        double v = c * 299792.458;
        string text = v < 1.0 ? v.ToString("F3") : v < 100.0 ? v.ToString("F2") : v < 10000.0 ? v.ToString("F1") : v.ToString("N0");
        return text + " km/s";
    }

    private void Refresh()
    {
        ShipState s = _ship.Ship;
        double shipYears = s.ProperTime;

        // Time: the ship clock, and the clock of the target (or of the nearest star when there is no target).
        HudStyle.SetText(_timeNote, _ship.TimeRateLabel);

        // The time rate tints the casings and its own note.
        Color rate = TimeRates.All[Mathf.Clamp(_ship.timeRateIndex, 0, TimeRates.All.Length - 1)].Colour;
        Color bracket = Color.Lerp(rate, Color.white, 0.35f);
        for (int i = 0; i < _frames.Length; i++) if (_frames[i] != null) _frames[i].SetTint(rate, bracket);
        _timeNote.style.color = bracket;
        if (_textTick)
        {
            HudStyle.SetText(_shipClock, GameCalendar.FormatDate(GameCalendar.FromYears(shipYears, _ship.startYear)));
            if (_hud != null && (_ship.HasTarget || !_hasClockStar || Time.unscaledTime >= _nextClockStar))
            {
                string ignored;
                _clockStar = _hud.ClockStar(s, out ignored);
                _hasClockStar = true;
                _nextClockStar = Time.unscaledTime + 0.5f;
            }
            if (_hasClockStar)
                HudStyle.SetText(_targetClock, GameCalendar.FormatDate(GameCalendar.FromYears(StarClock.Reading(_clockStar, s), _ship.startYear)));
            HudStyle.SetText(_targetKey, _ship.HasTarget ? "TARGET" : "NEAREST");
        }

        // Battery: the bar is the reactor's output against what it made new, the thin bar is how much of that the ship is drawing.
        PowerSystem pw = _ship.Power;
        if (pw != null)
        {
            _batteryBar.Set((float)(pw.OutputWatts / pw.Settings.ReactorWatts));
            _drainBar.Set(pw.OutputWatts > 0.0 ? (float)(pw.LoadWatts / pw.OutputWatts) : 1f);
            if (_textTick)
            {
                HudStyle.SetText(_batteryOut, "OUT " + FlightHud.FormatWatts(pw.OutputWatts));
                HudStyle.SetText(_batteryDrain, "DRAIN " + FlightHud.FormatWatts(pw.LoadWatts));
            }
            _batteryDrain.style.color = pw.State == PowerState.Normal ? HudStyle.Dim : HudStyle.Warn;
            bool capacitorInUse = pw.State == PowerState.CapacitorDraw || pw.State == PowerState.SafeMode;
            _capacitorBar.style.display = capacitorInUse ? DisplayStyle.Flex : DisplayStyle.None;
            if (capacitorInUse) _capacitorBar.Set((float)pw.CapacitorFraction);
        }

        // Shield.
        if (_shield != null)
        {
            float load = _shield.Load(s.Gamma, _ship.maxGamma);
            _shieldBar.Set(load);
            if (_textTick)
            {
                HudStyle.SetText(_shieldLoad, "LOAD " + (load * 100f).ToString("F0") + " %");
                HudStyle.SetText(_shieldNote, s.Gamma <= _shield.startGamma ? "no impacts yet" : FlightHud.FormatPower(_shield.PowerPerSquareMetre(s.Gamma)));
            }
        }

        // Throttle.
        _throttleBar.Set(Mathf.Abs(_ship.Throttle));
        if (_textTick)
        {
            HudStyle.SetText(_throttlePct, (Mathf.Abs(_ship.Throttle) * 100f).ToString("F0") + " %");
            HudStyle.SetText(_throttleG, _ship.AccelerationG.ToString("F1") + " g"
                                         + (_ship.ReactionLevel > 0f ? "  +" + _ship.ReactionAccelerationG.ToString("F1") + " RCS" : ""));
        }

        RefreshShip(shipYears);
        RefreshRelSpeed(s);
        RefreshTarget(s);
    }

    private void RefreshTarget(ShipState s)
    {
        if (_comms == null) _comms = GetComponent<CommsView>();
        bool commsOpen = _comms != null && _comms.Menu.IsOpen;
        if (_hailsScreen == null) _hailsScreen = new HailsScreen(_ship);
        _hailsScreen.ReadInput(commsOpen);
        _commsBox.style.display = commsOpen ? DisplayStyle.Flex : DisplayStyle.None;
        _hailsBox.style.display = _hailsScreen.IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
        if (commsOpen) { _hailIcon.style.display = DisplayStyle.None; RefreshComms(); return; }
        if (_hailsScreen.IsOpen) { _hailIcon.style.display = DisplayStyle.None; RefreshHails(); return; }
        RefreshHailIcon();

        _icon.Tick();
        if (!_ship.HasTarget)
        {
            _icon.ShowNone();
            HudStyle.SetText(_tgtName, "NO TARGET");
            _tgtName.style.color = HudStyle.Dim;
            HudStyle.SetText(_tgtSub, "");
            HudStyle.SetText(_tgtInfo1, "");
            HudStyle.SetText(_tgtInfo2, "");
            return;
        }
        _tgtName.style.color = HudStyle.Bright;
        if (!_textTick) return;

        if (_ship.TargetIsStation)
        {
            int i = _ship.TargetStationIndex;
            Station st = _ship.Stations[i];

            // The colour is the owner as of the last signal from the station, the same as its icon in the sky.
            double dist = Targeting.Distance(s, _ship.Target);
            int owner = _ship.Ownership != null ? _ship.Ownership.OwnerOf(i, System.Math.Max(s.Time - dist, st.FoundedYears)) : -1;
            _icon.ShowStation(PlatonicSolid.ForStation(Market.EconomyOf(i), st.Shipyard), StationIcons.ColourFor(owner), i);

            HudStyle.SetText(_tgtName, st.Name.ToUpperInvariant());
            HudStyle.SetText(_tgtSub, _ship.StarName(st.HostIndex).ToUpperInvariant());
            HudStyle.SetText(_tgtInfo1, Market.EconomyDefOf(i).Name.ToUpperInvariant() + (st.Shipyard ? "  SHIPYARD" : ""));
            HudStyle.SetText(_tgtInfo2, "");
        }
        else
        {
            // A star, in its own colour. The numbers are rough estimates from its brightness and colour.
            Star star = _ship.Target;
            double temperature = Optics.EffectiveTemperature(star.ColourIndex);
            double radiusSolar = Optics.StellarRadius(star.AbsoluteMagnitude, star.ColourIndex) / Optics.SolarRadiusLy;
            double luminositySolar = System.Math.Pow(10.0, -0.4 * (star.AbsoluteMagnitude - 4.83));
            _icon.ShowStar(SkyView.BlackbodyColour(temperature), radiusSolar);

            HudStyle.SetText(_tgtName, _ship.TargetName.ToUpperInvariant());
            HudStyle.SetText(_tgtSub, "STAR");
            HudStyle.SetText(_tgtInfo1, "SURFACE " + temperature.ToString("N0") + " K");
            HudStyle.SetText(_tgtInfo2, "R\u2609: " + NumberFormat.Plain(radiusSolar, 3) + "   L\u2609: " + NumberFormat.Plain(luminositySolar, 3));
        }
    }

    // Which page of the ship readout shows, the list rows on the list pages, and the clicks on them.
    private void RefreshReadout()
    {
        if (_readout == null) { _readout = new ShipReadoutView(); _readout.Bind(_ship); }
        if (_comms == null) _comms = GetComponent<CommsView>();

        // Tab switches field on the comms order screen, so it only flips pages when that screen is not up.
        bool ordering = _comms != null && _comms.Menu.IsOpen && _comms.Menu.Page == MenuPage.Order;
        _readout.ReadInput(!ordering);
        ShipReadout ro = _readout.Readout;

        // The mouse in panel units, and whether it went down this frame. A click on a page name opens that page.
        VisualElement root = _doc != null ? _doc.rootVisualElement : null;
        bool havePoint = root != null && root.panel != null;
        Vector2 p = Vector2.zero;
        if (havePoint)
        {
            Vector2 mouse = ShipInput.MouseScreenPosition();
            p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(mouse.x, Screen.height - mouse.y));
        }
        bool click = ShipInput.PressedMouse();
        int overTab = -1;
        for (int i = 0; havePoint && i < _pageTabs.Count; i++)
            if (_pageTabs[i].worldBound.Contains(p)) overTab = i;
        if (click && overTab >= 0) { ro.Set((ReadoutPage)overTab); click = false; }

        ReadoutPage page = ro.Page;
        bool isList = page == ReadoutPage.Pings || page == ReadoutPage.Trade || page == ReadoutPage.News;

        // The News tab shows how many news items are unread, so new news is noticed on any page.
        int unreadNews = _readout.UnreadNews;
        HudStyle.SetText(_pageTabs[(int)ReadoutPage.News], unreadNews > 0 ? "NEWS " + unreadNews : "NEWS");
        for (int i = 0; i < _pageTabs.Count; i++)
            _pageTabs[i].style.color = i == (int)ReadoutPage.News && unreadNews > 0 && i != (int)page ? HudStyle.Warn
                                     : i == (int)page || i == overTab ? HudStyle.Bright : HudStyle.Dim;
        _shipPage.style.display = page == ReadoutPage.Ship ? DisplayStyle.Flex : DisplayStyle.None;
        _listPage.style.display = isList ? DisplayStyle.Flex : DisplayStyle.None;
        if (!isList) { HudStyle.SetText(_pageNote, "TAB"); return; }

        _readout.BuildRows(page, _listRows);
        ro.Clamp(_listRows.Count, ListRows);

        // The wheel over the panel.
        if (havePoint)
        {
            int wheel = ShipInput.WheelSteps();
            if (wheel != 0 && _frames[(int)HudPanel.Ship].worldBound.Contains(p)) ro.ScrollBy(-wheel, _listRows.Count, ListRows);
        }

        for (int i = 0; i < ListRows; i++)
        {
            int at = ro.Scroll + i;
            if (at >= _listRows.Count)
            {
                HudStyle.SetText(_listMark[i], ""); HudStyle.SetText(_listName[i], ""); HudStyle.SetText(_listInfo[i], "");
                _listMark[i].style.backgroundColor = Color.clear; _listName[i].style.backgroundColor = Color.clear;
                continue;
            }
            ShipReadoutView.Row row = _listRows[at];
            bool overMark = havePoint && row.MarkStation >= 0 && _listMark[i].worldBound.Contains(p);
            bool overName = havePoint && (row.NameStation >= 0 || row.Action != 0) && _listName[i].worldBound.Contains(p);

            // A message row has no mark or name, so its text takes the whole width.
            DisplayStyle cells = row.MarkStation < 0 && string.IsNullOrEmpty(row.Name) ? DisplayStyle.None : DisplayStyle.Flex;
            _listMark[i].style.display = cells;
            _listName[i].style.display = cells;
            HudStyle.SetText(_listMark[i], row.MarkStation >= 0 ? row.Mark : "");
            HudStyle.SetText(_listName[i], row.Name ?? "");
            HudStyle.SetText(_listInfo[i], row.Info ?? "");
            _listMark[i].style.color = overMark ? HudStyle.Warn : HudStyle.Mid;
            _listMark[i].style.backgroundColor = overMark ? HoverFill : Color.clear;
            _listName[i].style.color = overName || (row.NameStation >= 0 && !row.Dim) ? HudStyle.Bright : (row.Dim ? HudStyle.Dim : HudStyle.Bright);
            _listName[i].style.backgroundColor = overName ? HoverFill : Color.clear;
            _listInfo[i].style.color = row.Warn ? HudStyle.Warn : (row.Dim ? HudStyle.Dim : HudStyle.Mid);

            if (click && overMark) { _readout.ClickMark(row.MarkStation); click = false; }
            else if (click && overName && row.Action != 0) { _readout.ClickAction(row.Action); click = false; }
            else if (click && overName) { _readout.ClickName(row.NameStation); click = false; }
        }

        string note = "TAB";
        if (_listRows.Count > ListRows)
            note = (ro.Scroll + 1) + "-" + System.Math.Min(ro.Scroll + ListRows, _listRows.Count) + " OF " + _listRows.Count + "  WHEEL   TAB";
        HudStyle.SetText(_pageNote, note);
    }

    private void RefreshShip(double shipYears)
    {
        RefreshReadout();

        CargoHold hold = _ship.Hold;
        if (hold == null || !_textTick) return;

        HudStyle.SetText(_credits, hold.Credits.ToString("N0") + " cr");
        _holdBar.Set(hold.Capacity > 0 ? hold.Used / (float)hold.Capacity : 0f);
        HudStyle.SetText(_holdText, hold.Used + " / " + hold.Capacity);

        // Only the goods in the hold are listed. The rows are rebuilt when that list changes.
        List<Good> held = hold.HeldGoods();
        string signature = "";
        for (int i = 0; i < held.Count; i++) signature += held[i].Id + ";";
        if (signature != _cargoSignature)
        {
            _cargoSignature = signature;
            _cargoRows.Clear();
            _rows.Clear();
            for (int i = 0; i < held.Count; i++)
            {
                VisualElement row = Row();
                row.style.marginTop = 8f;
                Label name = HudStyle.MonoLabel(held[i].Name.ToUpperInvariant(), 15f, HudStyle.Bright, TextAnchor.MiddleLeft);
                name.style.width = 118f;
                name.style.flexShrink = 0f;
                GaugeBar bar = new GaugeBar(HudStyle.GreenColour, false);
                bar.style.flexGrow = 1f;
                bar.style.height = 9f;
                bar.style.marginLeft = 12f;
                bar.style.marginRight = 12f;
                Label count = HudStyle.MonoLabel("", 16f, HudStyle.Bright, TextAnchor.MiddleRight);
                count.style.width = 34f;
                count.style.flexShrink = 0f;
                row.Add(name); row.Add(bar); row.Add(count);
                _cargoRows.Add(row);
                _rows.Add(new CargoRow { Name = name, Bar = bar, Count = count });
            }
        }

        for (int i = 0; i < held.Count && i < _rows.Count; i++)
        {
            int total = hold.Total(held[i]);
            bool spoiled = hold.Spoiled(held[i], shipYears) > 0;
            _rows[i].Bar.Set(hold.Capacity > 0 ? total / (float)hold.Capacity : 0f);
            HudStyle.SetText(_rows[i].Count, total.ToString());
            Color col = spoiled ? HudStyle.Warn : HudStyle.Bright;   // some of it has spoiled
            _rows[i].Name.style.color = col;
            _rows[i].Count.style.color = col;
        }
    }

    private void RefreshRelSpeed(ShipState s)
    {
        bool target = _ship.HasTarget;
        if (target != !_relBigSmall) { _relBigSmall = !target; _relBig.style.fontSize = target ? 30f : 20f; }
        if (!_textTick) return;

        if (!target)
        {
            HudStyle.SetText(_relBig, "NO TARGET LOCK");
            HudStyle.SetText(_relC, "");
            HudStyle.SetText(_relClosing, "closing   -");
            HudStyle.SetText(_relSideways, "sideways  -");
            HudStyle.SetText(_distance, "-");
        }
        else
        {
            double total, closing, sideways;
            Targeting.RelativeMotion(s, _ship.Target, out total, out closing, out sideways);
            HudStyle.SetText(_relBig, Kms(total));
            HudStyle.SetText(_relC, total.ToString("F8") + " c");
            HudStyle.SetText(_relClosing, "closing   " + Kms(System.Math.Abs(closing)) + (closing >= 0.0 ? " approaching" : " receding"));
            HudStyle.SetText(_relSideways, "sideways  " + Kms(sideways));
            HudStyle.SetText(_distance, FlightHud.Distance(Targeting.Distance(s, _ship.Target)));
        }

        string state = "off";
        if (_ship.AutopilotOn) state = ((_ship.AutopilotStopOnly ? "BRAKE " : "AUTO ") + (_ship.AutopilotPhase ?? "")).Trim();
        HudStyle.SetText(_autopilot, state);
    }
}
