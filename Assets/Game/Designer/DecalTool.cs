using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The Decals page of the designer without its buttons: what the player has in hand or has chosen, and what the mouse does with
/// it. It also shows the decals, on every page. DesignerScreen passes on the mouse and the keys.
/// </summary>
public sealed class DecalTool : IDisposable
{
    public const double TurnStep = 15.0;
    private const double StartShare = 0.03, SmallestShare = 0.001, LargestShare = 0.5;   // sizes, as shares of the usual size of a design
    private const double SizeStep = 1.1;
    private const float DragPixels = 5f;     // the mouse has to move this far before a click becomes a drag
    private const int White = 0xffffff;
    private static readonly Color FrameColour = new Color(0.2f, 0.85f, 1f, 0.95f);

    private readonly DesignerScreen _screen;
    private readonly DesignerMarks _marks;
    private readonly DecalMaterials _materials;
    private readonly DecalModel _model;

    private SurfaceFace _under;              // what the mouse points at, and where
    private Vec3 _place;
    private bool _pressed, _dragging;
    private Vector2 _pressedAt, _grab;       // where the button went down, and how far from there to the middle of the decal
    private object _hold;                    // the same object while one thing is being changed, so that undo takes it all back at once
    private string _holdFor;
    private object _shownFor;                // what the decals in the scene were made from
    private DecalPatch _chosenPatch;
    private int _shownPictures;

    public readonly DecalPictures Pictures = new DecalPictures();

    /// <summary>The decal that goes on the surface with the next click, without a place yet, or null.</summary>
    public Decal InHand { get; private set; }
    /// <summary>The id of the decal that is chosen, or 0.</summary>
    public int ChosenId { get; private set; }
    /// <summary>Whether the other side gets and changes the same decal.</summary>
    public bool BothSides;
    /// <summary>What is written in the field for a text.</summary>
    public string Text = "";

    public DecalTool(DesignerScreen screen, Transform root, int layer, DesignerMarks marks)
    {
        _screen = screen;
        _marks = marks;
        _materials = new DecalMaterials(Pictures);
        _model = new DecalModel(root, layer, _materials);
    }

    private DesignerSession Session { get { return _screen.Session; } }
    public Texture2D Sheet { get { return _materials.Sheet; } }
    public Decal Chosen { get { return Session.Decal(ChosenId); } }
    /// <summary>What the buttons change: the decal in hand, or else the chosen one, or null.</summary>
    public Decal Current { get { return InHand ?? Chosen; } }
    public double SmallestSize { get { return Session.UsualSize * SmallestShare; } }
    public double LargestSize { get { return Session.UsualSize * LargestShare; } }

    // ---- Picking ----

    public void PickMark(string mark) { Pick(DecalSource.Mark, mark, DecalSheet.StartWidthOf(mark)); }
    public void PickText() { if (DecalSheet.IsText(Text)) Pick(DecalSource.Text, Text, 1.0); }

    public void PickPicture(string name)
    {
        double shape = Pictures.ShapeOf(name);
        if (shape > 0.0 && Pictures.Get(name) != null) Pick(DecalSource.Picture, name, shape);
    }

    private void Pick(DecalSource source, string name, double wide)
    {
        bool isInHand = InHand != null && InHand.Source == source && InHand.Name == name;
        Decal before = Current;   // the next one starts like the last one
        LetGo();
        if (isInHand) return;
        int colour = source != DecalSource.Picture && before != null && before.Source != DecalSource.Picture ? before.Colour : White;
        double size = StartShare * Session.UsualSize / Math.Max(1.0, Math.Sqrt(wide) * 0.5);   // a long line starts lower than a round mark
        InHand = new Decal(0, null, source, name, null, size, wide, 0.0, colour);
    }

    public void LetGo() { InHand = null; ChosenId = 0; _dragging = false; }

    private void Choose(Decal decal)
    {
        LetGo();
        if (decal == null) return;
        ChosenId = decal.Id;
        if (decal.Source == DecalSource.Text) Text = decal.Name;
    }

    // ---- Changing ----

    /// <summary>Changes the decal in hand or the chosen one. what names the change: as long as it goes on it is one step for undo.</summary>
    private void Change(string what, Func<Decal, Decal> change)
    {
        if (InHand != null) { InHand = change(InHand); return; }
        if (Chosen == null) return;
        if (_hold == null || _holdFor != what) { _hold = new object(); _holdFor = what; }
        Session.ChangeDecal(ChosenId, change, BothSides, _hold);
    }

    public void Resize(double size) { Change("size", d => d.WithSize(Math.Max(SmallestSize, Math.Min(LargestSize, size)))); }
    public void StepSize(int steps) { if (Current != null) Resize(Current.Size * Math.Pow(SizeStep, steps)); }
    public void Stretch(double wide) { Change("length", d => d.WithWide(Math.Max(1.0, wide))); }
    public void TurnTo(double degrees) { Change("turn", d => d.WithTurn(degrees)); }
    /// <summary>Turns on to the next whole step, clockwise for a positive number.</summary>
    public void StepTurn(int steps) { if (Current != null) TurnTo((Math.Round(Current.Turn / TurnStep) - steps) * TurnStep); }
    public void Recolour(int colour) { Change("colour", d => d.WithColour(colour)); }

    /// <summary>Takes over what was typed, if it can be shown.</summary>
    public void Write(string text)
    {
        Text = DecalSheet.Writable(text);
        if (Current != null && Current.Source == DecalSource.Text && DecalSheet.IsText(Text)) Change("text", d => d.WithText(Text));
    }

    public void Remove()
    {
        if (Chosen != null) Session.RemoveDecal(ChosenId, BothSides);
        LetGo();
    }

    public void Mirror()
    {
        if (Chosen != null && !Session.MirrorDecal(ChosenId)) _screen.State.Message = "This decal has no place on the other side, or there is one already.";
    }

    /// <summary>Takes another decal like the chosen one in hand.</summary>
    public void Copy() { if (Chosen != null) TakeLike(Chosen); }

    public void TakeLike(Decal decal)
    {
        LetGo();
        InHand = decal.WithSpot(null, null);
    }

    // ---- The mouse ----

    /// <summary>The place on the screen to look at for a mouse at this place. While a decal is dragged, that is the middle of the decal.</summary>
    public Vector2 AimFrom(Vector2 mouse)
    {
        if (_pressed && !_dragging && ChosenId != 0 && (mouse - _pressedAt).magnitude > DragPixels) _dragging = true;
        return _dragging ? mouse + _grab : mouse;
    }

    /// <summary>Tells what the mouse points at: a face and a place on it, or null.</summary>
    public void Aim(SurfaceFace under, Vec3 place)
    {
        bool isNew = under != _under || !place.Equals(_place);
        _under = under;
        _place = place;
        if (_dragging && under != null && isNew) Change("place", d => Session.PutDecal(d, under, place, Eye, _screen.View.Up));
    }

    public void Press(Vector2 mouse)
    {
        if (InHand != null) { Place(); return; }
        Choose(_under != null ? Session.DecalAt(_under, _place) : null);
        _pressed = true;
        _pressedAt = mouse;
        if (Chosen != null) _grab = (Vector2)_screen.OnScreen(MiddleOf(Chosen)) - mouse;
    }

    public void Release() { _pressed = _dragging = false; }

    private Vec3 MiddleOf(Decal decal) { return Session.Parts.First(p => p.Part.Id == decal.Part).Placement.Point(decal.Spot.At); }

    /// <summary>The decal in hand where the mouse points, or null.</summary>
    private Decal AtMouse() { return InHand != null && _under != null ? Session.PutDecal(InHand, _under, _place, Eye, _screen.View.Up) : null; }

    private Vec3 Eye
    {
        get
        {
            Vec3 eye, look;
            _screen.View.LookThrough(Vector2.zero, out eye, out look);
            return eye;
        }
    }

    private void Place()
    {
        Decal decal = AtMouse();
        if (decal == null) return;
        int id = Session.AddDecal(decal, BothSides);
        if (id == 0) { _screen.State.Message = "A design can have " + DecalSteps.MostDecals + " decals, and this one has them all."; return; }
        Choose(Session.Decal(id));
    }

    // ---- Files ----

    private HashSet<string> PicturesInUse { get { return new HashSet<string>(Session.Decals.Where(d => d.Source == DecalSource.Picture).Select(d => d.Name)); } }

    /// <summary>Uses the pictures of the faction with this name, and looks again for new ones.</summary>
    public void LookForPictures(string faction)
    {
        Pictures.Look(FactionFolder.DecalsPathFor(FactionFiles.Root, faction), PicturesInUse);
        _model.Clear();
        _shownFor = null;
    }

    /// <summary>Starts over for another design. Pictures of the one before are forgotten, even those with the same names.</summary>
    public void Forget(string faction)
    {
        LetGo();
        Pictures.Dispose();
        LookForPictures(faction);
    }

    /// <summary>Pictures are read in the background. Shows the decals with those that are ready now, and tells about one that cannot be shown.</summary>
    private void ShowNewPictures()
    {
        if (_shownPictures == Pictures.Version) return;
        _shownPictures = Pictures.Version;
        HashSet<string> used = PicturesInUse;
        if (used.Count == 0) return;
        _model.Clear();
        _shownFor = null;
        string missing = used.FirstOrDefault(name => Pictures.ProblemWith(name) != null);
        if (missing != null) _screen.State.Message = "The picture " + missing + " " + Pictures.ProblemWith(missing);
    }

    /// <summary>Puts the pictures that the design uses in the folder of the faction it was saved in.</summary>
    public bool TrySavePictures(FactionFolder faction, out string problem)
    {
        if (!Pictures.TryCopy(faction.DecalsPath, PicturesInUse, out problem)) return false;
        LookForPictures(faction.Details.Name);
        return true;
    }

    // ---- Showing ----

    /// <summary>Call once a frame. It does nothing unless something was changed or the decal in hand has moved.</summary>
    public void Show(bool isOpen)
    {
        if (GUIUtility.hotControl == 0 && GUIUtility.keyboardControl == 0 && !_dragging && !_screen.IsWheelResizing) _hold = null;
        if (!isOpen) { InHand = null; Release(); }
        ShowNewPictures();
        bool holds = InHand != null && _under != null;
        object now = (Session.DecalVersion, holds ? InHand : null, holds ? _under : null, holds ? _place : Vec3.Zero, holds && BothSides, isOpen ? ChosenId : 0);
        if (!now.Equals(_shownFor))
        {
            _shownFor = now;
            List<DecalPatch> patches = Session.DecalPatches();
            _chosenPatch = isOpen && ChosenId != 0 ? patches.Find(p => p.Decal.Id == ChosenId) : null;
            if (holds) AddPreview(patches);
            _model.Show(patches, Session.UsualSize);
        }
        if (_chosenPatch != null) _marks.ShowPieces(_chosenPatch, () => _chosenPatch.Frame().Select(piece => piece.Corners), FrameColour);
        else _marks.HidePieces();
    }

    /// <summary>Turns the decals with the parts they lie on.</summary>
    public void Turn(IReadOnlyDictionary<string, DesignSpin> spins, float seconds) { _model.Turn(spins, seconds); }

    private void AddPreview(List<DecalPatch> patches)
    {
        Decal atMouse = AtMouse(), opposite = BothSides ? Session.Opposite(atMouse) : null;
        patches.Add(Session.TryOut(atMouse));
        if (opposite != null) patches.Add(Session.TryOut(opposite));
    }

    public void Dispose()
    {
        _model.Dispose();
        _materials.Dispose();
        Pictures.Dispose();
    }
}
