using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>Draws the buttons of the designer. Left: what to build or paint with. Right: how. Top: the pages, undo and the name.</summary>
public sealed partial class DesignerPanels
{
    // All sizes are for a 900 pixel tall screen and scale with the height, like the panels in flight.
    private const float Side = 250f, Top = 52f, Bottom = 34f, Pad = 12f, Row = 32f, Gap = 6f;
    private static readonly Color Ink = new Color(0.9f, 0.93f, 0.97f), Soft = new Color(0.76f, 0.82f, 0.89f), Head = new Color(0.5f, 0.85f, 1f), Picked = new Color(0.45f, 0.8f, 1f);

    // The second design for hexagons, as it lies on the sheet of a style.
    private static readonly Rect BrushPicture = new Rect(0.25f, 0.75f, 0.25f, 0.25f);

    private readonly DesignerScreen _screen;
    private readonly PartHandles _handles;
    private readonly PartGizmo _gizmo;
    private readonly Texture2D _panel;
    private GUIStyle _label, _soft, _head, _button, _field, _box, _small, _number;
    private Vector2 _leftScroll, _rightScroll;
    private List<FactionFolder> _factions;
    private readonly HashSet<string> _folded = new HashSet<string>();   // the groups of parts that are closed
    private string _sliding;              // the option whose slider is being moved, as part and option
    private float _slidingValue;

    public DesignerPanels(DesignerScreen screen)
    {
        _screen = screen;
        _handles = new PartHandles(screen);
        _gizmo = new PartGizmo(screen);
        _panel = new Texture2D(1, 1);
        _panel.SetPixel(0, 0, new Color(0.05f, 0.07f, 0.11f, 0.95f));
        _panel.Apply();
    }

    private DesignerState State { get { return _screen.State; } }
    private static float Scale { get { return DesignView.Scale; } }
    private static float Width { get { return Screen.width / Scale; } }
    private const float Height = DesignView.Height;

    /// <summary>Whether a place on the screen, counted from the bottom left, is under a panel.</summary>
    public bool Covers(Vector2 at)
    {
        float x = at.x / Scale, y = Height - at.y / Scale;
        return x < Side || x > Width - Side || y < Top || y > Height - Bottom || x < 0f || y < 0f || _handles.Covers(new Vector2(x, y)) || _gizmo.HoldsMouse;
    }

    /// <summary>The part of the screen between the panels, as shares of it, counted from the bottom left.</summary>
    public static Rect Free { get { return new Rect(Side / Width, Bottom / Height, 1f - 2f * Side / Width, 1f - (Top + Bottom) / Height); } }

    /// <summary>Reads the list of saved factions again the next time it is shown.</summary>
    public void ForgetFactions() { _factions = null; }

    public void Draw()
    {
        EnsureStyles();
        Matrix4x4 before = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
        DrawHandles(new Rect(Side, Top, Width - Side * 2f, Height - Top - Bottom));
        DrawTop();
        DrawBottom();
        DrawSide(new Rect(0f, Top, Side, Height - Top - Bottom), ref _leftScroll, true);
        DrawSide(new Rect(Width - Side, Top, Side, Height - Top - Bottom), ref _rightScroll, false);
        GUI.matrix = before;
    }

    private void DrawHandles(Rect free)
    {
        PlacedPart part = _screen.ChosenPart;
        if (part == null || State.Tool != HandleTool.Size) _handles.Hide();
        if (part == null || State.Tool == HandleTool.Size) _gizmo.Hide();
        if (part == null) return;
        if (State.Tool == HandleTool.Size) _handles.Draw(part, free, _screen.View);
        else _gizmo.Draw(part, State.Tool == HandleTool.Turn, free, _screen.View);
    }

    private void EnsureStyles()
    {
        if (_label != null) return;
        _label = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, normal = { textColor = Ink } };
        _soft = new GUIStyle(_label) { fontSize = 15, normal = { textColor = Soft } };
        _head = new GUIStyle(_label) { fontSize = 16, fontStyle = FontStyle.Bold, normal = { textColor = Head } };
        _button = new GUIStyle(GUI.skin.button) { fontSize = 16, wordWrap = true };
        _small = new GUIStyle(_button) { fontSize = 13, alignment = TextAnchor.LowerCenter, wordWrap = false, padding = new RectOffset(0, 0, 0, 5) };
        _number = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        _field = new GUIStyle(GUI.skin.textField) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
        _box = new GUIStyle(GUI.skin.box) { normal = { background = _panel } };
    }

    private bool Button(string text, bool picked = false, bool enabled = true, params GUILayoutOption[] size)
    {
        Color colour = GUI.backgroundColor;
        bool was = GUI.enabled;
        if (picked) GUI.backgroundColor = Picked;
        GUI.enabled = was && enabled;
        bool pressed = GUILayout.Button(text, _button, size.Length > 0 ? size : new[] { GUILayout.Height(Row) });
        GUI.enabled = was;
        GUI.backgroundColor = colour;
        return pressed;
    }

    private void Heading(string text) { GUILayout.Space(Gap); GUILayout.Label(text, _head); }

    // ---- Top and bottom ----

    private void DrawTop()
    {
        GUI.Box(new Rect(0f, 0f, Width, Top), GUIContent.none, _box);
        GUILayout.BeginArea(new Rect(Pad, 9f, Width - Pad * 2f, Top - 14f));
        GUILayout.BeginHorizontal();
        foreach (DesignerPage page in new[] { DesignerPage.Build, DesignerPage.Paint, DesignerPage.Decals, DesignerPage.Save })
            if (Button(page.ToString(), State.Page == page, true, GUILayout.Width(84f), GUILayout.Height(Row))) { State.Page = page; State.NewPart = null; }
        GUILayout.Space(Pad * 2f);
        if (Button("Undo", false, _screen.Session.CanUndo, GUILayout.Width(74f), GUILayout.Height(Row))) _screen.Undo();
        if (Button("Redo", false, _screen.Session.CanRedo, GUILayout.Width(74f), GUILayout.Height(Row))) _screen.Redo();
        if (Button("Show all", false, true, GUILayout.Width(90f), GUILayout.Height(Row))) _screen.LookAtAll();
        GUILayout.FlexibleSpace();
        GUILayout.Label("Name", _label, GUILayout.Width(50f), GUILayout.Height(Row));
        _screen.Session.Rename(GUILayout.TextField(_screen.Session.Name, 64, _field, GUILayout.Width(260f), GUILayout.Height(Row - 2f)));
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    private void DrawBottom()
    {
        var bar = new Rect(0f, Height - Bottom, Width, Bottom);
        GUI.Box(bar, GUIContent.none, _box);
        string help = State.Page == DesignerPage.Paint ? "Left click paints.   D next design.   Alt and click picks up paint." : State.Page == DesignerPage.Decals ? DecalHelp : State.Page == DesignerPage.Build ? "Click a part to choose it.   1 size, 2 move, 3 turn.   + and - change the size.   R turns a step.   M mirrors.   Delete removes.   Esc lets go." : "";
        GUI.Label(new Rect(Pad, bar.y + 5f, Width - Pad * 2f, Bottom), State.Message.Length > 0 ? State.Message : help + "   Right drag turns the view, middle drag moves it, the wheel zooms.", State.Message.Length > 0 ? _label : _soft);
    }

    private void DrawSide(Rect place, ref Vector2 scroll, bool left)
    {
        GUI.Box(place, GUIContent.none, _box);
        GUILayout.BeginArea(new Rect(place.x + Pad, place.y + Gap, place.width - Pad * 1.5f, place.height - Gap * 2f));
        scroll = GUILayout.BeginScrollView(scroll);
        switch (State.Page)
        {
            case DesignerPage.Build: if (left) DrawParts(); else DrawChosen(); break;
            case DesignerPage.Paint: if (left) DrawBrushes(); else DrawPaintOptions(); break;
            case DesignerPage.Decals: if (left) DrawDecals(); else DrawDecalOptions(); break;
            case DesignerPage.Save: if (left) DrawFactions(); else DrawSave(); break;
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    // ---- Build ----

    private void DrawParts()
    {
        foreach (IGrouping<string, PartType> group in PartsLibrary.All.GroupBy(part => part.Group))
        {
            GUILayout.Space(Gap);
            bool isFolded = _folded.Contains(group.Key);
            if (GUILayout.Button((isFolded ? "+  " : "\u2212  ") + group.Key, _head))
            {
                if (isFolded) _folded.Remove(group.Key); else _folded.Add(group.Key);
            }
            if (isFolded) continue;
            foreach (PartType part in group) if (Button(part.Name, State.NewPart == part.Id)) State.PickPart(part.Id);
        }
    }

    private void DrawChosen()
    {
        if (State.NewPart != null) { DrawNewPart(); return; }
        DesignPart part = _screen.Session.Part(State.Chosen);
        if (part == null)
        {
            Heading("Build");
            GUILayout.Label("Pick a part on the left. It snaps to the closest free joint.", _label);
            GUILayout.Label("Or click a part of your design to change it.", _label);
            GUILayout.Space(Gap);
            GUILayout.Label(_screen.Session.Parts.Count + " parts", _soft);
            return;
        }
        PartType type = PartsLibrary.Find(part.Type);
        Dictionary<string, double> sizes = type.Complete(part.Options);
        Heading(type.Name);
        DrawTools(part);
        if (State.Tool == HandleTool.Size) foreach (PartOption option in type.Options) DrawSize(option, sizes[option.Key]);
        else DrawAxes(part);
        GUILayout.Space(Gap);
        if (State.Tool != HandleTool.Move && Button("Turn a step", false, part.At != null)) _screen.TurnPart(1);
        if (Button("Mirror to the other side", false, part.At != null)) _screen.MirrorChosen();
        if (Button("Add another like this")) _screen.CopyChosen();
        if (Button("Remove")) _screen.RemoveChosen();
        if (part.At != null) GUILayout.Label("Remove also takes away what hangs on it. Undo brings it back.", _soft);
    }

    private void DrawTools(DesignPart part)
    {
        GUILayout.BeginHorizontal();
        foreach (HandleTool tool in new[] { HandleTool.Size, HandleTool.Move, HandleTool.Turn })
            if (Button(tool.ToString(), State.Tool == tool)) State.Tool = tool;
        GUILayout.EndHorizontal();
        GUILayout.Space(Gap);
    }

    private void DrawAxes(DesignPart part)
    {
        GUILayout.Label(part.At == null ? "The first part stays in the middle. Build the others round it."
            : State.Tool == HandleTool.Move ? "Drag an arrow. Hold Shift to move freely." : "Drag a circle. It goes in steps of 15 degrees. Hold Shift to turn freely.", _label);
        GUILayout.Label("Along the axes of", _soft);
        GUILayout.BeginHorizontal();
        if (Button("the part", State.Axes == AdjustAxes.Part)) State.Axes = AdjustAxes.Part;
        if (Button(_screen.Session.Kind == DesignKind.Ship ? "the ship" : "the station", State.Axes == AdjustAxes.Design)) State.Axes = AdjustAxes.Design;
        GUILayout.EndHorizontal();
        if (Button("Put it back", false, part.At != null && part.At.Shift != null)) _screen.PutBackChosen();
    }

    private void DrawSize(PartOption option, double now)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(option.Name, _label, GUILayout.Width(74f), GUILayout.Height(Row));
        if (Button("\u2212", false, PartSizing.CanShrink(option, now), GUILayout.Width(Row), GUILayout.Height(Row))) _screen.ResizeChosen(option, PartSizing.Next(option, now, -1));
        GUILayout.Label(now.ToString("0.#"), _number, GUILayout.Height(Row));
        if (Button("+", false, PartSizing.CanGrow(option, now), GUILayout.Width(Row), GUILayout.Height(Row))) _screen.ResizeChosen(option, PartSizing.Next(option, now, 1));
        GUILayout.EndHorizontal();
    }

    private void DrawNewPart()
    {
        PartType type = PartsLibrary.Find(State.NewPart);
        Heading("New: " + type.Name);
        Dictionary<string, double> now = type.Complete(State.NewOptions);
        foreach (PartOption option in type.Options)
        {
            // A joint that was not set fits itself to the part it goes on.
            bool fitsItself = option.Key == type.FitOption && !State.NewOptions.ContainsKey(option.Key);
            float changed;
            if (Slider("new", option, (float)now[option.Key], out changed, fitsItself ? "fits itself" : null)) State.NewOptions[option.Key] = changed;
        }
        GUILayout.Space(Gap);
        if (Button("Turn")) _screen.TurnPart(1);
        if (!type.IsDetail && Button("Anywhere on a surface", State.OnSurface)) State.OnSurface = !State.OnSurface;
        bool onSurface = _screen.GoesOnSurface(type);
        if (onSurface && Button("In the middle of a plate", State.ToMiddle)) State.ToMiddle = !State.ToMiddle;
        if (Button(onSurface ? "Fill all matching plates" : "Fill all matching joints", State.FillAlike)) State.FillAlike = !State.FillAlike;
        if (Button("Let go")) State.NewPart = null;
        GUILayout.Label("Green fits. Red runs through another part.", _soft);
    }

    /// <summary>Returns true once, when the player lets go of the slider: a part is too much work to make again for every step.</summary>
    private bool Slider(string part, PartOption option, float value, out float changed, string shownAs = null)
    {
        string id = part + " " + option.Key;
        bool sliding = _sliding == id;
        float shown = sliding ? _slidingValue : value;
        GUILayout.Label(option.Name + ": " + (shownAs != null && !sliding ? shownAs : shown.ToString("0.#")), _label);
        float moved = (float)option.Nearest(GUILayout.HorizontalSlider(shown, (float)option.Min, (float)option.Max, GUILayout.Height(20f)));
        if (!Mathf.Approximately(moved, shown)) { _sliding = id; _slidingValue = moved; sliding = true; }
        changed = _slidingValue;
        if (!sliding || GUIUtility.hotControl != 0) return false;
        _sliding = null;
        return true;
    }

    // ---- Paint ----

    private void DrawBrushes()
    {
        Heading("Brush");
        for (int i = 0; i < DesignerBrush.All.Count; i += 2)
        {
            GUILayout.BeginHorizontal();
            DrawBrush(DesignerBrush.All[i]);
            if (i + 1 < DesignerBrush.All.Count) DrawBrush(DesignerBrush.All[i + 1]);
            GUILayout.EndHorizontal();
        }
        Heading("Colour");
        DrawColours(State.Colour, colour => State.Colour = colour);
    }

    private void DrawBrush(DesignerBrush brush)
    {
        const float Wide = 103f, High = 92f, Picture = 62f;
        Color colour = GUI.backgroundColor;
        if (State.Brush == brush) GUI.backgroundColor = Picked;
        Rect place = GUILayoutUtility.GetRect(Wide, High, GUILayout.Width(Wide), GUILayout.Height(High));
        if (GUI.Button(place, brush.Name, _small)) State.PickBrush(brush);
        GUI.backgroundColor = colour;
        Texture2D picture = brush.IsEraser ? null : DesignerMaterials.Picture(brush.Style, "base");
        if (picture == null) return;
        Color tint = GUI.color;
        GUI.color = DesignerMaterials.ToColour(brush.Colour);
        GUI.DrawTextureWithTexCoords(new Rect(place.x + (Wide - Picture) * 0.5f, place.y + 5f, Picture, Picture), picture, BrushPicture, false);
        GUI.color = tint;
    }

    private void DrawColours(int now, System.Action<int> pick)
    {
        const int InARow = 6;
        const float Size = 32f;
        for (int i = 0; i < DesignerBrush.Colours.Length; i += InARow)
        {
            GUILayout.BeginHorizontal();
            for (int k = i; k < i + InARow; k++)
            {
                Rect place = GUILayoutUtility.GetRect(Size, Size, GUILayout.Width(Size), GUILayout.Height(Size));
                if (DesignerBrush.Colours[k] == now) GUI.DrawTexture(new Rect(place.x - 2f, place.y - 2f, Size + 4f, Size + 4f), Texture2D.whiteTexture);
                Color colour = GUI.color;
                GUI.color = DesignerMaterials.ToColour(DesignerBrush.Colours[k]);
                GUI.DrawTexture(place, Texture2D.whiteTexture);
                GUI.color = colour;
                if (GUI.Button(place, GUIContent.none, GUIStyle.none)) pick(DesignerBrush.Colours[k]);
            }
            GUILayout.EndHorizontal();
        }
        GUILayout.Label("Your own colour", _label);
        int mixed = 0;
        foreach (int shift in new[] { 16, 8, 0 })
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(shift == 16 ? "Red" : shift == 8 ? "Green" : "Blue", _soft, GUILayout.Width(52f));
            mixed |= Mathf.RoundToInt(GUILayout.HorizontalSlider(now >> shift & 255, 0f, 255f, GUILayout.Height(20f))) << shift;
            GUILayout.EndHorizontal();
        }
        if (mixed != now) pick(mixed);
    }

    private void DrawPaintOptions()
    {
        Heading("Paint");
        if (Button("One plate", State.Scope == PaintScope.OneFace)) State.Scope = PaintScope.OneFace;
        if (Button("The whole surface", State.Scope == PaintScope.Whole)) State.Scope = PaintScope.Whole;
        if (Button("Everything alike", State.Scope == PaintScope.Alike)) State.Scope = PaintScope.Alike;
        Heading("Mirror");
        if (Button("Left and right", State.MirrorX)) State.MirrorX = !State.MirrorX;
        if (Button("Up and down", State.MirrorY)) State.MirrorY = !State.MirrorY;
        if (Button("Front and back", State.MirrorZ)) State.MirrorZ = !State.MirrorZ;
        GUILayout.Space(Gap);
        GUILayout.Label("Materials join by themselves: windows get a frame, and lamps get a housing.", _soft);
    }

    // ---- Save ----

    private void DrawFactions()
    {
        Heading("Start");
        if (Button("New station")) _screen.StartNew(DesignKind.Station);
        if (Button("New ship")) _screen.StartNew(DesignKind.Ship);
        if (Button("Example station")) _screen.OpenSample("station");
        if (Button("Example ship")) _screen.OpenSample("ship");
        if (_screen.Session.HasUnsavedChanges) GUILayout.Label("Your design is not saved yet. Save it first if you want to keep it.", _soft);
        Heading("My factions");
        if (_factions == null) _factions = FactionFiles.LoadAll();
        if (_factions.Count == 0) GUILayout.Label("None yet.", _soft);
        foreach (FactionFolder faction in _factions)
        {
            GUILayout.Label(faction.Details.Name + ", " + faction.Details.HomeStar, _label);
            foreach (string use in faction.SavedUses()) if (Button("Open " + use)) { _screen.OpenSaved(faction, use); return; }
        }
    }

    private void DrawSave()
    {
        Heading("Save as my faction");
        GUILayout.Label("Faction name", _label);
        State.FactionName = GUILayout.TextField(State.FactionName, 64, _field, GUILayout.Height(Row));
        GUILayout.Label("Home star", _label);
        State.HomeStar = GUILayout.TextField(State.HomeStar, 64, _field, GUILayout.Height(Row));
        if (_screen.Session.Kind == DesignKind.Station)
        {
            GUILayout.Label("This station is for", _label);
            foreach (EconomyDef economy in GoodsCatalog.Economies.Where(e => FactionFolder.IsUse(e.Id))) if (Button(economy.Name, State.Use == economy.Id)) State.Use = economy.Id;
            if (GoodsCatalog.EconomyIndex(FactionFolder.ShipyardUse) < 0 && Button("Shipyard", State.Use == FactionFolder.ShipyardUse)) State.Use = FactionFolder.ShipyardUse;
        }
        Heading("Faction colour");
        DrawColours(State.FactionColour, colour => State.FactionColour = colour);
        GUILayout.Space(Gap);
        if (Button("Save", false, State.FactionName.Trim().Length > 0 && State.HomeStar.Trim().Length > 0)) _screen.Save();
    }

    public void Dispose()
    {
        Object.Destroy(_panel);
    }
}
