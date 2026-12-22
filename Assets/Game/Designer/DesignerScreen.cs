using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using RelativisticTrader.Core;

/// <summary>What the designer needs from the flight while the ship flies on.</summary>
public interface IDesignerHost
{
    string ShipClock { get; }
    /// <summary>What the ship reports at the moment, such as an alarm, or an empty text.</summary>
    string ShipStatus { get; }
    /// <summary>What was being made at the last visit, or null. The designer leaves it here when it closes.</summary>
    DesignerWork Work { get; set; }
    /// <summary>Goes back to the cockpit.</summary>
    void Close();
}

/// <summary>A design with its undo steps, and everything picked on the screen.</summary>
public sealed class DesignerWork
{
    public readonly DesignerSession Session = new DesignerSession(new Design("New station", DesignKind.Station));
    public readonly DesignerState State = new DesignerState();
}

/// <summary>
/// The designer: build a station or a ship out of parts that snap together, paint it, and save it as part of a faction. It has
/// a scene of its own. This script makes everything it needs, reads the mouse and the keys, and passes on what the player does
/// to DesignerSession. DesignerPanels draws the buttons.
/// </summary>
public sealed class DesignerScreen : MonoBehaviour
{
    [Tooltip("Star Data: Drag Assets/Data/stars.bytes here. It is used to check the name of the faction's home star.")]
    public TextAsset starData;
    [Tooltip("Background: The colour behind the design.")]
    public Color background = new Color(0.016f, 0.02f, 0.032f);

    private const int ModelLayer = 0;
    private const string SamplesFolder = "Designs";
    private static readonly Color Aim = Clear(HudStyle.Bright, 0.1f), Chosen = Clear(HudStyle.Bright, 0.045f), Fits = Clear(HudStyle.Bright, 0.3f), Clashes = new Color(1f, 0.3f, 0.2f, 0.5f);

    private static Color Clear(Color colour, float strength) { return new Color(colour.r, colour.g, colour.b, strength); }

    /// <summary>The flight that goes on behind the designer, or null if the designer was started on its own.</summary>
    public static IDesignerHost HostOfNext;
    public IDesignerHost Host { get; private set; }

    private DesignerWork _work;
    public DesignerSession Session { get { return _work.Session; } }
    public DesignerState State { get { return _work.State; } }
    public DecalTool Decals { get; private set; }
    public DesignView View { get; private set; }
    public PartPictures Pictures { get; private set; }

    private StarCatalogue _stars;
    private Camera _camera;
    private Cubemap _surroundings;
    private DesignerCamera _orbit;
    private DesignerMaterials _materials;
    private DesignModel _model;
    private DesignerMarks _marks;
    private DesignerPanels _panels;
    private DesignerPace _pace;
    private int _shownVersion = -1, _spinsVersion = -1;
    private Dictionary<string, DesignSpin> _spins;   // what turns, by part
    private float _spinTime;                         // seconds since everything stood at rest
    private SurfaceFace _under;       // the face under the mouse
    private Snap _snap;               // where the new part would go
    private SurfaceFace _snapFace;    // the face it would stand on, or null if it goes on a joint
    private readonly DesignerKeys _keys = new DesignerKeys();
    private DesignPart _copiedPart;   // what Paste takes in hand: one of these two, or nothing
    private Decal _copiedDecal;
    private object _wheelHold;        // makes all turns of the wheel during one press of Control or Shift one step for undo
    private float _rightMoved;        // how far the mouse has moved since the right button went down
    private bool _painting;

    // Not in Awake: in flight this scene is made the active one just before Start, so that everything made here goes away with it.
    private void Start()
    {
        Host = HostOfNext;
        HostOfNext = null;
        bool isReturning = Host != null && Host.Work != null;
        _work = isReturning ? Host.Work : new DesignerWork();
        if (Host != null) Host.Work = _work;
        if (!GoodsCatalog.IsLoaded) GoodsCatalog.LoadFolder(Application.streamingAssetsPath);
        _stars = starData != null ? StarCatalogue.Load(starData.bytes) : null;
        _camera = MakeCamera();
        _orbit = new DesignerCamera(_camera);
        View = new DesignView(_camera);
        _pace = new DesignerPace();
        _materials = new DesignerMaterials();
        _model = new DesignModel(new GameObject("Design").transform, ModelLayer, _materials);
        _marks = new DesignerMarks(ModelLayer);
        Decals = new DecalTool(this, new GameObject("Decals").transform, ModelLayer, _marks);
        _panels = new DesignerPanels(this);
        _camera.rect = _panels.Free;
        Pictures = new PartPictures(_materials);
        if (!_materials.IsReady) State.Message = "The material pictures of the designer are missing from the project.";
        if (!isReturning) { OpenSample("station"); return; }
        Decals.LookForPictures(State.FactionName);
        ShowDesign();   // so that there is something to look at
        LookAtAll();
    }

    private Camera MakeCamera()
    {
        var made = new GameObject("Designer camera") { tag = "MainCamera" }.AddComponent<Camera>();
        made.gameObject.AddComponent<AudioListener>();
        made.clearFlags = CameraClearFlags.SolidColor;
        made.backgroundColor = background;
        made.fieldOfView = 45f;
        made.cullingMask &= ~(1 << PartPictures.Layer);
        made.allowHDR = false;   // the same as in flight, so that a design looks the same there
        UniversalAdditionalCameraData smooth = made.GetUniversalAdditionalCameraData();
        smooth.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        smooth.renderPostProcessing = true;   // the smooth edges are made there
        smooth.volumeLayerMask = 0;           // but none of the effects that are meant for the flight
        AddLight("Sun", new Vector3(38f, -130f, 0f), new Color(1f, 0.96f, 0.9f), 1.6f, LightShadows.Soft);
        AddLight("Fill", new Vector3(-20f, 60f, 0f), new Color(0.6f, 0.75f, 1f), 0.45f, LightShadows.None);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.3f, 0.32f, 0.36f);
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = _surroundings = MakeSurroundings();
        return made;
    }

    /// <summary>Something soft for metal to reflect: light from above and dark below. Without it, metal would be black on its shaded side.</summary>
    private static Cubemap MakeSurroundings()
    {
        const int Size = 16;
        Color above = new Color(0.5f, 0.55f, 0.62f), level = new Color(0.22f, 0.24f, 0.28f), below = new Color(0.07f, 0.075f, 0.09f);
        var cube = new Cubemap(Size, TextureFormat.RGBA32, true);
        foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
        {
            var pixels = new Color[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float height = face == CubemapFace.PositiveY ? 1f : face == CubemapFace.NegativeY ? -1f : 1f - 2f * (i / Size + 0.5f) / Size;   // the first row of a side is its top
                pixels[i] = height > 0f ? Color.Lerp(level, above, height) : Color.Lerp(level, below, -height);
            }
            cube.SetPixels(pixels, face);
        }
        cube.Apply(true);
        return cube;
    }

    private static void AddLight(string name, Vector3 turn, Color colour, float strength, LightShadows shadows)
    {
        Light light = new GameObject(name).AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(turn);
        light.color = colour;
        light.intensity = strength;
        light.shadows = shadows;
    }

    private void OnDestroy()
    {
        _pace.Dispose();
        _panels.Dispose();
        Pictures.Dispose();
        Destroy(_surroundings);
        _model.Clear();
        Decals.Dispose();
        _marks.Dispose();
        _materials.Dispose();
    }

    private void Update()
    {
        _panels.Update();
        _camera.rect = _panels.Free;   // follows the size of the window
        _pace.Update(State.IsSpinning || Pictures.IsBusy);
        Pictures.MakeNext(State.Section);
        ReadKeys();
        ReadMouse();
        ShowDesign();
        ShowMarks();
        Decals.Show(State.Page == DesignerPage.Decals);
        Spin();
        _marks.Draw(_camera);
    }

    private void Spin()
    {
        if (!State.IsSpinning && _spinTime == 0f) return;
        _spinTime = State.IsSpinning ? _spinTime + Time.deltaTime : 0f;
        if (_spinsVersion != Session.Version) { _spins = DesignSpin.AllOf(Session.Parts); _spinsVersion = Session.Version; }
        _model.Turn(_spins, _spinTime);
        Decals.Turn(_spins, _spinTime);
        if (_spins.Count > 0 || !State.IsSpinning) return;
        State.IsSpinning = false;
        State.Message = "Nothing here turns yet. Living rings and O'Neill cylinders do.";
    }

    // ---- What the player does ----

    private bool IsRemovePressed { get { return _keys.WasPressed(Key.Delete, Key.Backspace); } }

    /// <summary>The keys that mean the same in nearly every program.</summary>
    private void ReadControlKeys(bool shift)
    {
        if (_keys.WasPressed(Key.Z)) { if (shift) Redo(); else Undo(); }
        if (_keys.WasPressed(Key.Y)) Redo();
        if (_keys.WasPressed(Key.C)) CopyChosen();
        if (_keys.WasPressed(Key.X) && CopyChosen()) RemoveCurrent();
        if (_keys.WasPressed(Key.V)) Paste();
        if (_keys.WasPressed(Key.D)) Duplicate();
        if (_keys.WasPressed(Key.S)) SaveOrAsk();
    }

    /// <summary>Saves, or opens the page that asks for what is still missing.</summary>
    private void SaveOrAsk()
    {
        if (State.CanSave) { Save(); return; }
        State.Page = DesignerPage.Save;
        State.Message = "Type the name of your faction and its home star first.";
    }

    private void RemoveCurrent() { if (State.Page == DesignerPage.Decals) Decals.Remove(); else RemoveChosen(); }

    private void ReadKeys()
    {
        if (_panels.IsTyping) return;
        bool shift = DesignerKeys.IsShiftDown;
        if (DesignerKeys.IsControlDown) { ReadControlKeys(shift); return; }
        if (State.Page == DesignerPage.Decals) { ReadDecalKeys(shift); return; }
        if (_keys.WasPressed(Key.Escape)) LetGo();
        if (_keys.WasPressed(Key.R)) TurnPart(shift ? -1 : 1);
        if (State.Page == DesignerPage.Build && _keys.WasPressed(Key.Equals, Key.NumpadPlus)) StepSize(1);
        if (State.Page == DesignerPage.Build && _keys.WasPressed(Key.Minus, Key.NumpadMinus)) StepSize(-1);
        if (State.Page == DesignerPage.Build) ReadToolKeys();
        if (IsRemovePressed) RemoveChosen();
        if (_keys.WasPressed(Key.M)) MirrorChosen();
        if (_keys.WasPressed(Key.D) && State.Page == DesignerPage.Paint) NextDesign();
        if (_keys.WasPressed(Key.Home)) LookAtAll();
        if (_keys.WasPressed(Key.F) && _under != null) _orbit.LookAt(DesignMesh.ToUnity(_under.Centre), DesignMesh.ToUnity(_under.Normal), (float)_under.Radius * 2f);
    }

    private void ReadToolKeys()
    {
        if (_keys.WasPressed(Key.Digit1)) State.Tool = HandleTool.Size;
        if (_keys.WasPressed(Key.Digit2)) State.Tool = HandleTool.Move;
        if (_keys.WasPressed(Key.Digit3)) State.Tool = HandleTool.Turn;
        if (_keys.WasPressed(Key.X)) State.Axes = State.Axes == AdjustAxes.Part ? AdjustAxes.Design : AdjustAxes.Part;
        if (_keys.WasPressed(Key.J)) PutBackChosen();
    }

    private void ReadDecalKeys(bool shift)
    {
        if (_keys.WasPressed(Key.Escape)) Decals.LetGo();
        if (_keys.WasPressed(Key.R)) Decals.StepTurn(shift ? -1 : 1);
        if (_keys.WasPressed(Key.Equals, Key.NumpadPlus)) Decals.StepSize(1);
        if (_keys.WasPressed(Key.Minus, Key.NumpadMinus)) Decals.StepSize(-1);
        if (IsRemovePressed) Decals.Remove();
        if (_keys.WasPressed(Key.M)) Decals.Mirror();
        if (_keys.WasPressed(Key.Home)) LookAtAll();
    }

    private void ReadMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 at = mouse.position.ReadValue(), moved = mouse.delta.ReadValue();
        bool free = !_panels.HasMouse;
        ReadRightButton(mouse, free, moved);
        if (mouse.middleButton.isPressed && moved != Vector2.zero) _orbit.Slide(moved);
        ReadWheel(mouse, free);

        Aiming(free, at);
        if (mouse.leftButton.wasPressedThisFrame && free) Press();
        else if (_painting && mouse.leftButton.isPressed) PaintUnderMouse();
        if (mouse.leftButton.wasReleasedThisFrame) Decals.Release();
        if (_painting && mouse.leftButton.wasReleasedThisFrame) { _painting = false; Session.EndStroke(); }
    }

    /// <summary>The wheel zooms. With Control or Shift it changes the size of what is in hand or chosen.</summary>
    private void ReadWheel(Mouse mouse, bool free)
    {
        bool resizes = (DesignerKeys.IsControlDown || DesignerKeys.IsShiftDown) && HasCurrent;
        if (!resizes) _wheelHold = null;
        Vector2 scroll = mouse.scroll.ReadValue();
        float wheel = scroll.y != 0f || !resizes ? scroll.y : scroll.x;   // some systems make it a sideways wheel while Shift is down
        if (!free || wheel == 0f) return;
        int step = (int)Mathf.Sign(wheel);
        if (!resizes) { _orbit.Zoom(step); return; }
        if (_wheelHold == null) _wheelHold = new object();
        if (State.Page == DesignerPage.Decals) Decals.StepSize(step); else StepSize(step, _wheelHold);
    }

    /// <summary>Whether a part or a decal is in hand or chosen on the page that is open.</summary>
    private bool HasCurrent { get { return State.Page == DesignerPage.Decals ? Decals.Current != null : State.Page == DesignerPage.Build && CurrentType != null; } }

    /// <summary>True while the player holds a key to resize with the wheel, which counts as one step for undo.</summary>
    public bool IsWheelResizing { get { return _wheelHold != null; } }
    public bool IsPanelInUse { get { return _panels.IsInUse; } }

    /// <summary>A drag turns the view. A click without a drag empties the hand.</summary>
    private void ReadRightButton(Mouse mouse, bool free, Vector2 moved)
    {
        const float ClickPixels = 6f;   // a hand is never quite still
        if (mouse.rightButton.wasPressedThisFrame) _rightMoved = free ? 0f : float.MaxValue;
        if (mouse.rightButton.isPressed && moved != Vector2.zero) { _rightMoved += moved.magnitude; _orbit.Turn(moved); }
        if (mouse.rightButton.wasReleasedThisFrame && _rightMoved < ClickPixels * DesignView.Scale) LetGo();
    }

    /// <summary>Empties the hand: no new part, no chosen one and no decal.</summary>
    public void LetGo()
    {
        State.NewPart = null;
        State.Chosen = null;
        State.Message = "";
        Decals.LetGo();
    }

    /// <summary>Works out what the mouse points at.</summary>
    private void Aiming(bool free, Vector2 at)
    {
        _under = null;
        _snap = null;
        _snapFace = null;
        if (!free || State.IsSpinning) { Decals.Aim(null, Vec3.Zero); return; }
        Ray ray = _camera.ScreenPointToRay(State.Page == DesignerPage.Decals ? Decals.AimFrom(at) : at);
        Vec3 from = DesignMesh.ToDesign(ray.origin), direction = DesignMesh.ToDesign(ray.direction);
        double distance = 0.0;
        if (State.Page == DesignerPage.Build && State.NewPart != null)
            FindSnap(from, direction);
        else _under = Session.Surface.Hit(from, direction, out distance);
        if (State.Page == DesignerPage.Decals) Decals.Aim(_under, from + direction * distance);
        if (_under != null && State.Page == DesignerPage.Paint && !Surface.IsMain(_under)) _under = null;
    }

    /// <summary>Whether a new part of this kind stands on the surface under the mouse, instead of on a joint.</summary>
    public bool GoesOnSurface(PartType type) { return type.IsDetail || (State.OnSurface && type.FitKind == SocketKind.Port && Session.Bare.Parts.Count > 0); }

    private void FindSnap(Vec3 from, Vec3 direction)
    {
        if (!GoesOnSurface(PartsLibrary.Find(State.NewPart)))
        {
            _snap = DesignSnap.Find(Session.Bare, State.NewPart, State.NewOptions, SnapAim.Along(from, direction, null, State.ExtraTurn));
            return;
        }
        double distance;
        _snapFace = Session.Surface.Hit(from, direction, out distance);
        if (_snapFace != null) _snap = DesignDetail.Find(Session.Bare, State.NewPart, State.NewOptions, _snapFace, from + direction * distance, State.ToMiddle, State.ExtraTurn);
    }

    private void Press()
    {
        _panels.StopTyping();
        State.Message = "";
        _wheelHold = null;
        if (State.IsSpinning) { State.IsSpinning = false; return; }   // it has to stand still to be changed
        if (State.Page == DesignerPage.Paint)
        {
            if (Keyboard.current != null && Keyboard.current[Key.LeftAlt].isPressed) { PickUpPaint(); return; }
            _painting = true;
            Session.BeginStroke();
            PaintUnderMouse();
        }
        else if (State.Page == DesignerPage.Decals) Decals.Press(Mouse.current.position.ReadValue());
        else if (State.Page == DesignerPage.Build)
        {
            if (State.NewPart != null) PlacePart();
            else State.Chosen = _under != null ? _under.Part : null;
        }
    }

    // ---- Building ----

    public void PlacePart()
    {
        if (_snap == null) { State.Message = NoPlaceText(); return; }
        bool first = Session.Bare.Parts.Count == 0;
        Session.AddAll(State.NewPart, WhereNewPartGoes());
        if (_snap.Collides) State.Message = "This part runs through another one. Undo takes it back.";
        _snap = null;   // that place is taken now
        if (first) { ShowDesign(); LookAtAll(); }
    }

    private string NoPlaceText()
    {
        PartType type = PartsLibrary.Find(State.NewPart);
        if (Session.Bare.Parts.Count == 0) return type.IsDetail ? "Start with a larger part. " + type.Name + " stands on another part." : "";
        return GoesOnSurface(type) ? "Point at a part of your design. It will stand there." : "There is no free joint for this part.";
    }

    private List<Snap> WhereNewPartGoes()
    {
        var places = new List<Snap> { _snap };
        if (State.FillAlike && _snapFace != null) places.AddRange(DesignDetail.Fill(Session.Bare, State.NewPart, _snap, _snapFace, Session.Surface.Whole(_snapFace)));
        else if (State.FillAlike) places.AddRange(DesignSnap.Alike(Session.Bare, State.NewPart, _snap));
        return places;
    }

    public void TurnPart(int steps)
    {
        if (State.NewPart != null) State.ExtraTurn += steps;
        else if (Session.Part(State.Chosen) != null) Session.Turn(State.Chosen, steps);
    }

    public void RemoveChosen()
    {
        if (State.Page != DesignerPage.Build || Session.Part(State.Chosen) == null) return;
        Session.Remove(State.Chosen);
        State.Chosen = null;
    }

    public void MirrorChosen()
    {
        if (State.Page != DesignerPage.Build || Session.Part(State.Chosen) == null) return;
        if (!Session.Mirror(State.Chosen)) State.Message = "There is no free joint on the other side.";
    }

    /// <summary>Remembers the chosen part or decal, to paste it as often as the player likes. Returns whether there was one.</summary>
    private bool CopyChosen()
    {
        if (State.Page == DesignerPage.Decals && Decals.Chosen != null) { _copiedDecal = Decals.Chosen; _copiedPart = null; return true; }
        if (State.Page != DesignerPage.Build || ChosenPart == null) return false;
        _copiedPart = ChosenPart.Part;
        _copiedDecal = null;
        return true;
    }

    /// <summary>Takes a copy of what was remembered in hand, on the page where it belongs.</summary>
    private void Paste()
    {
        if (_copiedPart != null) { LetGo(); State.Page = DesignerPage.Build; TakeLike(_copiedPart); }
        else if (_copiedDecal != null) { LetGo(); State.Page = DesignerPage.Decals; Decals.TakeLike(_copiedDecal); }
    }

    /// <summary>Takes another one like the chosen part or decal in hand.</summary>
    private void Duplicate()
    {
        if (State.Page == DesignerPage.Decals) Decals.Copy();
        else if (State.Page == DesignerPage.Build && ChosenPart != null) TakeLike(ChosenPart.Part);
    }

    private void TakeLike(DesignPart part)
    {
        State.PickPart(part.Type);
        State.NewOptions = part.Options.ToDictionary(o => o.Key, o => o.Value);
    }

    /// <summary>
    /// Gives the chosen part another size. If still names one of its sockets, that end seems to stay where it is and the other
    /// one moves. Steps with the same hold are taken back as one.
    /// </summary>
    public void ResizeChosen(PartOption option, double value, string still = null, object hold = null)
    {
        DesignPart part = Session.Part(State.Chosen);
        if (part == null) return;
        Vector3 before = still != null ? EndOfChosen(still) : Vector3.zero;
        Dictionary<string, double> options = PartsLibrary.Find(part.Type).Complete(part.Options);
        options[option.Key] = value;
        Session.Resize(State.Chosen, options, hold);
        if (still != null) _orbit.Follow(EndOfChosen(still) - before);
    }

    /// <summary>Moves the chosen part away from where it was when the hold began, in the axes of the design.</summary>
    public void MoveChosen(Vec3 move, object hold)
    {
        string id = State.Chosen;
        Session.Shift(design => DesignSteps.MoveBy(design, id, move, AdjustAxes.Design), hold);
    }

    /// <summary>Turns the chosen part round its middle, from how it stood when the hold began. The axis is in the axes of the design.</summary>
    public void TurnChosen(Vec3 axis, double radians, object hold)
    {
        string id = State.Chosen;
        Session.Shift(design => DesignSteps.TurnBy(design, id, axis, radians, AdjustAxes.Design), hold);
    }

    /// <summary>Puts the chosen part back where its joint puts it.</summary>
    public void PutBackChosen()
    {
        DesignPart part = Session.Part(State.Chosen);
        if (part != null && part.At != null && part.At.Shift != null) Session.Shift(design => DesignSteps.ClearAdjustment(design, State.Chosen), null);
    }

    /// <summary>The chosen part as it stands in the design, or null.</summary>
    public PlacedPart ChosenPart
    {
        get { return State.Page == DesignerPage.Build && State.NewPart == null ? Session.Parts.FirstOrDefault(p => p.Part.Id == State.Chosen) : null; }
    }

    private Vector3 EndOfChosen(string socket)
    {
        PlacedPart part = ChosenPart;
        return DesignMesh.ToUnity(part.Placement.Point(part.Shape.Socket(socket).At));
    }

    private void StepSize(int steps, object hold = null)
    {
        PartType type = CurrentType;
        if (type == null) return;
        PartOption size = type.Options[0];   // the main size comes first
        SetOption(size, PartSizing.Next(size, type.Complete(CurrentOptions)[size.Key], steps), hold);
    }

    /// <summary>The kind of the part in hand, or else of the chosen one, or null.</summary>
    public PartType CurrentType { get { return PartsLibrary.Find(State.NewPart ?? (ChosenPart != null ? ChosenPart.Part.Type : null)); } }
    public IReadOnlyDictionary<string, double> CurrentOptions { get { return State.NewPart != null ? State.NewOptions : ChosenPart.Part.Options; } }

    /// <summary>Changes the part in hand, or else the chosen one.</summary>
    public void SetOption(PartOption option, double value, object hold = null)
    {
        if (CurrentType.Complete(CurrentOptions)[option.Key] == value) return;
        if (State.NewPart != null) State.NewOptions[option.Key] = value; else ResizeChosen(option, value, null, hold);
    }

    /// <summary>A point of the design in screen pixels from the bottom left. Z is how far it is in front of the camera.</summary>
    public Vector3 OnScreen(Vec3 point) { return _camera.WorldToScreenPoint(DesignMesh.ToUnity(point)); }

    // ---- Painting ----

    private List<SurfaceFace> Reach() { return Session.Reach(_under, State.Scope, State.MirrorX, State.MirrorY, State.MirrorZ); }

    private void PaintUnderMouse()
    {
        if (_under == null) return;
        Repaint(Session.Paint(Reach(), (face, now) => State.Brush.IsEraser ? (Paint?)null
            : now.Style == State.Brush.Style ? new Paint(State.Brush.Style, State.Colour, now.Design, now.Turn) : new Paint(State.Brush.Style, State.Colour)));
    }

    private void PickUpPaint()
    {
        if (_under == null) return;
        Paint paint = Session.Book.Shown(_under);
        DesignerBrush brush = DesignerBrush.All.FirstOrDefault(b => b.Style == paint.Style && !b.IsEraser);
        if (brush == null) return;
        State.PickBrush(brush);
        State.Colour = paint.Colour;
    }

    /// <summary>Gives what is under the mouse the next design of its style.</summary>
    public void NextDesign()
    {
        if (_under == null) return;
        Repaint(Session.Paint(Reach(), (face, now) => now.WithDesign((now.Design + 1) % PaintLayout.DesignCount(face.Corners))));
    }

    private void Repaint(IEnumerable<string> parts) { _model.Repaint(parts, Session.Book, Session.UsualSize); }

    // ---- Steps back ----

    public void Undo() { Repaint(Session.Undo()); }
    public void Redo() { Repaint(Session.Redo()); }

    // ---- Files ----

    public void StartNew(DesignKind kind)
    {
        Open(new Design(kind == DesignKind.Ship ? "New ship" : "New station", kind));
        State.Page = DesignerPage.Build;
        State.PickPart(kind == DesignKind.Ship ? "hull" : "ball");
    }

    public void OpenSample(string name)
    {
        string path = Path.Combine(Application.streamingAssetsPath, SamplesFolder, name + FactionFolder.DesignExtension), problem;
        Design design;
        if (!File.Exists(path)) State.Message = "The example '" + name + "' is missing.";
        else if (DesignFile.TryRead(File.ReadAllText(path), out design, out problem)) Open(design);
        else State.Message = problem;
    }

    public void Open(Design design)
    {
        Session.Open(design);
        State.NewPart = null;
        State.Chosen = null;
        State.Message = "";
        Decals.Forget(State.FactionName);
        State.Use = design.Kind == DesignKind.Ship ? FactionFolder.ShipUse : State.Use == FactionFolder.ShipUse ? "trade" : State.Use;
        ShowDesign();
        LookAtAll();
    }

    /// <summary>Saves the design as part of the faction on the save page. Returns whether it worked, and tells the player.</summary>
    public bool Save()
    {
        FactionFolder faction;
        string problem;
        object design;
        if (_stars == null) { State.Message = "The star data is missing, so the home star cannot be checked."; return false; }
        var details = new FactionDetails(State.FactionName, "#" + State.FactionColour.ToString("x6"), State.HomeStar);
        if (!FactionFolder.TryCreate(FactionFiles.Root, details, _stars, out faction, out problem)
            || !Json.TryParse(DesignFile.Write(Session.Design), out design, out problem)
            || !FactionFiles.TrySave(faction, State.Use, (Dictionary<string, object>)design, out problem)
            || !Decals.TrySavePictures(faction, out problem)) { State.Message = problem; return false; }
        Session.MarkSaved();
        State.Message = "Saved in " + faction.Path;
        _panels.ForgetFactions();
        return true;
    }

    public void OpenSaved(FactionFolder faction, string use)
    {
        Dictionary<string, object> saved;
        Design design;
        string problem;
        if (!FactionFiles.TryLoadDesign(faction, use, out saved, out problem) || !DesignFile.TryRead(Json.Write(saved), out design, out problem)) { State.Message = problem; return; }
        State.FactionName = faction.Details.Name;   // first, because the pictures of the decals are in its folder
        Open(design);
        State.HomeStar = faction.Details.HomeStar;
        State.FactionColour = System.Convert.ToInt32(faction.Details.Colour.Substring(1), 16);
        State.Use = use;
    }

    // ---- Showing ----

    public void LookAtAll() { _orbit.Fit(_model.Bounds); }

    private void ShowDesign()
    {
        if (_shownVersion == Session.Version) return;
        _shownVersion = Session.Version;
        _model.Show(Session.Surface, Session.Book, Session.UsualSize);
        _orbit.SetSize(_model.Bounds);
        if (Session.Part(State.Chosen) == null) State.Chosen = null;
    }

    private void ShowMarks()
    {
        if (State.Page == DesignerPage.Paint && _under != null) _marks.ShowFaces((Session.Surface, _under, State.Scope, State.MirrorX, State.MirrorY, State.MirrorZ), Reach, Aim);
        else if (State.Page == DesignerPage.Build && _under != null && State.NewPart == null) _marks.ShowFaces((Session.Surface, _under.Part), () => FacesOf(_under.Part), Chosen);
        else _marks.HideFaces();
        if (State.Page == DesignerPage.Build && State.Chosen != null) _marks.ShowPart((Session.Surface, State.Chosen), () => FacesOf(State.Chosen), Aim);
        else _marks.HidePart();
        if (_snap != null) ShowGhost();
        else _marks.HideGhost();
    }

    private void ShowGhost()
    {
        PartShape shape = PartsLibrary.Find(State.NewPart).Shape(_snap.Options, 1);
        _marks.ShowGhosts((Session.Surface, shape, _snap.Placement, State.FillAlike), shape, () => WhereNewPartGoes().Select(s => s.Placement), _snap.Collides ? Clashes : Fits);
    }

    private IEnumerable<SurfaceFace> FacesOf(string part) { return Session.Surface.Parts.First(p => p.Id == part).Faces; }
}
