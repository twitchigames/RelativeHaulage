using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>The Decals page. Left: what to put on the surface. Right: how large, how it is turned and in which colour.</summary>
public sealed partial class DesignerPanels
{
    private const string DecalHelp = "Click chooses a decal, drag moves it.   Ctrl and the wheel change the size.   Ctrl D copies.   M mirrors.   R turns.   Delete removes.";
    private const int MarksInARow = 4, PicturesInARow = 3;

    private DecalTool Decals { get { return _screen.Decals; } }

    // ---- Left ----

    private void DrawDecals()
    {
        Heading("Write a text");
        GUILayout.BeginHorizontal();
        string typed = GUILayout.TextField(Decals.Text, DecalSheet.LongestText, _field, GUILayout.Height(Row));
        if (typed != Decals.Text) Decals.Write(typed);
        if (Button("Use", IsInHand(DecalSource.Text, Decals.Text), DecalSheet.IsText(Decals.Text), GUILayout.Width(52f), GUILayout.Height(Row))) Decals.PickText();
        GUILayout.EndHorizontal();
        Heading("Marks");
        DrawGrid(DecalSheet.Marks, MarksInARow, DrawMark);
        DrawPictures();
    }

    private bool IsInHand(DecalSource source, string name) { return Decals.InHand != null && Decals.InHand.Source == source && Decals.InHand.Name == name; }

    private static void DrawGrid(IReadOnlyList<string> names, int inARow, Action<string> draw)
    {
        for (int i = 0; i < names.Count; i += inARow)
        {
            GUILayout.BeginHorizontal();
            for (int k = i; k < Math.Min(i + inARow, names.Count); k++) draw(names[k]);
            GUILayout.EndHorizontal();
        }
    }

    private void DrawMark(string mark)
    {
        const float Size = 48f, Edge = 8f;
        Rect place = PictureButton(Size, Size, "", IsInHand(DecalSource.Mark, mark), () => Decals.PickMark(mark));
        if (Decals.Sheet != null) GUI.DrawTextureWithTexCoords(new Rect(place.x + Edge, place.y + Edge, Size - Edge * 2f, Size - Edge * 2f), Decals.Sheet, CellOf(mark));
    }

    private static Rect CellOf(string mark)
    {
        DecalStamp cell = DecalSheet.PictureOf(mark);
        return new Rect((float)cell.From.U, (float)cell.From.V, (float)(cell.To.U - cell.From.U), (float)(cell.To.V - cell.From.V));
    }

    private Rect PictureButton(float wide, float high, string text, bool picked, Action pick)
    {
        Color colour = GUI.backgroundColor;
        if (picked) GUI.backgroundColor = Picked;
        Rect place = GUILayoutUtility.GetRect(wide, high, GUILayout.Width(wide), GUILayout.Height(high));
        if (GUI.Button(place, text, _small)) pick();
        GUI.backgroundColor = colour;
        return place;
    }

    private void DrawPictures()
    {
        Heading("My pictures");
        string folder = FactionFolder.DecalsPathFor(FactionFiles.Root, State.FactionName);
        if (folder != Decals.Pictures.Folder && Event.current.type == EventType.Layout) Decals.LookForPictures(State.FactionName);
        if (folder == null || !FactionNameIsSettled) DrawFactionName();
        if (folder == null) return;
        DrawGrid(Decals.Pictures.Names, PicturesInARow, DrawPicture);
        if (Decals.Pictures.Problem != null) GUILayout.Label(Decals.Pictures.Problem, _soft);
        foreach (string name in Decals.Pictures.Names)
        {
            string problem = Decals.Pictures.ProblemWith(name);
            if (problem != null) GUILayout.Label(name + " " + problem, _soft);
        }
        GUILayout.Label("Put PNG pictures in this folder:", _label);
        GUILayout.Label(folder, _soft);
        if (Button("Open the folder")) State.Message = DecalPictures.Open(folder) ?? "";
        if (Button("Look for new pictures")) Decals.LookForPictures(State.FactionName);
        GUILayout.Label("At most " + DecalPictureFile.LargestSide + " by " + DecalPictureFile.LargestSide + " pixels and " + DecalPictureFile.MostBytes / (1024 * 1024) + " MB.", _soft);
    }

    // While the name is being typed the field has to stay, although the name can be used from the first letter on.
    private bool FactionNameIsSettled { get { return GUI.GetNameOfFocusedControl() != FactionNameField; } }
    private const string FactionNameField = "faction of the pictures";

    private void DrawFactionName()
    {
        GUILayout.Label("Pictures belong to your faction. Type its name first:", _label);
        GUI.SetNextControlName(FactionNameField);
        State.FactionName = GUILayout.TextField(State.FactionName, 64, _field, GUILayout.Height(Row));
    }

    private void DrawPicture(string name)
    {
        const float Wide = 66f, High = 78f, Picture = 50f;
        Texture2D picture = Decals.Pictures.Get(name);
        string title = System.IO.Path.GetFileNameWithoutExtension(name);
        Rect place = PictureButton(Wide, High, title.Length > 9 ? title.Substring(0, 8) + "\u2026" : title, IsInHand(DecalSource.Picture, name), () => Decals.PickPicture(name));
        if (picture != null) GUI.DrawTexture(new Rect(place.x + (Wide - Picture) * 0.5f, place.y + 5f, Picture, Picture), picture, ScaleMode.ScaleToFit);
    }

    // ---- Right ----

    private void DrawDecalOptions()
    {
        Decal now = Decals.Current;
        if (now == null)
        {
            Heading("Decals");
            GUILayout.Label("Pick something on the left. Then click on your design to put it there.", _label);
            GUILayout.Label("Or click a decal to change it.", _label);
            GUILayout.Space(Gap);
            GUILayout.Label(_screen.Session.Decals.Count + " decals", _soft);
            return;
        }
        bool isNew = Decals.InHand != null;
        Heading((isNew ? "New: " : "") + (now.Source == DecalSource.Picture ? System.IO.Path.GetFileNameWithoutExtension(now.Name) : now.Name));
        DrawDecalNumber("Size", now.Size.ToString(now.Size < 10.0 ? "0.0" : "0", CultureInfo.InvariantCulture) + " m", Decals.StepSize);
        // Small sizes need finer steps than large ones, so the slider goes by the logarithm.
        float low = (float)Math.Log(Decals.SmallestSize), high = (float)Math.Log(Decals.LargestSize);
        DrawDecalSlider((float)Math.Log(now.Size), low, high, value => Decals.Resize(Math.Exp(value)));
        if (now.Source == DecalSource.Mark && DecalSheet.CanStretch(now.Name))
        {
            DrawDecalNumber("Length", now.Width.ToString("0", CultureInfo.InvariantCulture) + " m", steps => Decals.Stretch(now.Wide + steps));
            DrawDecalSlider((float)now.Wide, 1f, (float)Decal.WidestShape, value => Decals.Stretch(value));
        }
        DrawDecalNumber("Turn", (-now.Turn).ToString("0", CultureInfo.InvariantCulture) + "\u00b0", Decals.StepTurn);
        DrawDecalSlider((float)-now.Turn, -180f, 180f, value => Decals.TurnTo(-value));
        if (Button("Both sides", Decals.BothSides)) Decals.BothSides = !Decals.BothSides;
        if (isNew) { if (Button("Let go")) Decals.LetGo(); }
        else
        {
            if (Button("Mirror to the other side")) Decals.Mirror();
            if (Button("Add another like this")) Decals.Copy();
            if (Button("Remove")) Decals.Remove();
        }
        if (Decals.Current == null) return;
        Heading("Colour");
        DrawColours(now.Colour, Decals.Recolour);
        if (now.Source == DecalSource.Picture) GUILayout.Label("White keeps the picture as it is.", _soft);
    }

    private void DrawDecalNumber(string name, string value, Action<int> step)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(name, _label, GUILayout.Width(74f), GUILayout.Height(Row));
        if (Button("\u2212", false, true, GUILayout.Width(Row), GUILayout.Height(Row))) step(-1);
        GUILayout.Label(value, _number, GUILayout.Height(Row));
        if (Button("+", false, true, GUILayout.Width(Row), GUILayout.Height(Row))) step(1);
        GUILayout.EndHorizontal();
    }

    private void DrawDecalSlider(float value, float low, float high, Action<float> change)
    {
        float moved = SteadySlider(value, low, high);
        if (!Mathf.Approximately(moved, value)) change(moved);
    }

    private int _heldSlider;              // the control number of the slider that the mouse holds, or 0
    private float _heldAt, _heldValue;    // where the mouse took it, and which value it had there

    /// <summary>
    /// A slider that also follows a slow hand. Unity sends no drag events while the mouse moves only one or two pixels at a time,
    /// so its own slider stands still then. This one looks where the mouse is for as long as it is held.
    /// </summary>
    private float SteadySlider(float value, float low, float high)
    {
        int id = GUIUtility.GetControlID(FocusType.Passive);
        Rect place = GUILayoutUtility.GetRect(GUIContent.none, GUI.skin.horizontalSlider, GUILayout.Height(20f));
        bool wasFree = GUIUtility.hotControl == 0;
        Event now = Event.current;
        float mouse = now.mousePosition.x;
        bool isPress = now.type == EventType.MouseDown, showsMouse = now.type == EventType.Repaint || now.rawType == EventType.MouseUp;
        float moved = GUI.HorizontalSlider(place, value, low, high);
        if (isPress && wasFree && GUIUtility.hotControl != 0)
        {
            _heldSlider = id;
            _heldAt = mouse;
            _heldValue = moved;
            return moved;
        }
        if (_heldSlider != id) return moved;
        if (GUIUtility.hotControl == 0) _heldSlider = 0;
        if (!showsMouse) return value;
        GUIStyle knob = GUI.skin.horizontalSliderThumb;
        float length = place.width - GUI.skin.horizontalSlider.padding.horizontal - (knob.fixedWidth > 0f ? knob.fixedWidth : knob.padding.horizontal);
        return Mathf.Clamp(_heldValue + (mouse - _heldAt) * (high - low) / length, low, high);
    }
}
