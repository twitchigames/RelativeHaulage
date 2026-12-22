using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using RelativisticTrader.Core;

/// <summary>The Decals page. Left: what to put on the surface. Right: how large, how it is turned and in which colour.</summary>
public sealed partial class DesignerPanels
{
    private const string DecalHelp = "Click chooses a decal, drag moves it.   Ctrl and the wheel change the size.   Ctrl D copies.   M mirrors.   R turns.   Delete removes.";

    private HudField _pictureFaction;   // the field for the name of the faction that the pictures belong to, or null

    private DecalTool Decals { get { return _screen.Decals; } }

    // ---- Left ----

    private void MakeDecals(LiveArea area)
    {
        AddHeading(area, "Write a text");
        VisualElement row = AddRow(area);
        row.style.flexWrap = Wrap.NoWrap;
        HudField text = AddField(area, row, DecalSheet.LongestText, () => Decals.Text, Decals.Write);
        text.style.marginBottom = 0f;
        text.style.marginRight = Space;
        Add(area, row, "Use", Decals.PickText, () => IsInHand(DecalSource.Text, Decals.Text), () => DecalSheet.IsText(Decals.Text), 58f);
        AddHeading(area, "Marks");
        VisualElement marks = AddRow(area);
        foreach (string mark in DecalSheet.Marks)
        {
            string own = mark;
            HudIcon box = AddBox(marks, SectionSize, own, () => Decals.PickMark(own));
            box.ShowPicture(Decals.Sheet, CellOf(own), Color.white);
            area.Keep(() => box.Show(IsInHand(DecalSource.Mark, own)));
        }
        AddHeading(area, "My pictures");
        AddPart(area, () => PictureFolder == null || IsTypingIn(_pictureFaction), MakePictureFaction);
        AddPart(area, () => (PictureFolder, Decals.Pictures.Version, string.Join("/", Decals.Pictures.Names)), MakePictures);
    }

    /// <summary>A piece of an area that is made again on its own.</summary>
    private static void AddPart(LiveArea area, Func<object> dependsOn, Action<LiveArea> make)
    {
        var part = new LiveArea(dependsOn, make);
        area.Add(part);
        area.Keep(part.Refresh);
    }

    private bool IsInHand(DecalSource source, string name) { return Decals.InHand != null && Decals.InHand.Source == source && Decals.InHand.Name == name; }

    private static Rect CellOf(string mark)
    {
        DecalStamp cell = DecalSheet.PictureOf(mark);
        return new Rect((float)cell.From.U, (float)cell.From.V, (float)(cell.To.U - cell.From.U), (float)(cell.To.V - cell.From.V));
    }

    /// <summary>The folder for the pictures of the faction, or null as long as its name cannot be used.</summary>
    private string PictureFolder { get { return FactionFolder.DecalsPathFor(FactionFiles.Root, State.FactionName); } }

    // While the name is being typed the field has to stay, although the name can be used from the first letter on.
    private void MakePictureFaction(LiveArea area)
    {
        _pictureFaction = null;
        if (PictureFolder != null) return;
        AddText(area, "Pictures belong to your faction. Type its name first:");
        _pictureFaction = AddField(area, area, LongestName, () => State.FactionName, name => State.FactionName = name);
    }

    private void MakePictures(LiveArea area)
    {
        string folder = PictureFolder;
        if (folder != Decals.Pictures.Folder) Decals.LookForPictures(State.FactionName);
        if (folder == null) return;
        VisualElement row = AddRow(area);
        foreach (string name in Decals.Pictures.Names) AddPicture(area, row, name);
        if (Decals.Pictures.Problem != null) AddText(area, Decals.Pictures.Problem, true);
        foreach (string name in Decals.Pictures.Names)
        {
            string problem = Decals.Pictures.ProblemWith(name);
            if (problem != null) AddText(area, name + " " + problem, true);
        }
        AddText(area, "Put PNG pictures in this folder:");
        AddText(area, folder, true);
        Add(area, area, "Open the folder", () => State.Message = DecalPictures.Open(folder) ?? "");
        Add(area, area, "Look for new pictures", () => Decals.LookForPictures(State.FactionName));
        AddText(area, "At most " + DecalPictureFile.LargestSide + " by " + DecalPictureFile.LargestSide + " pixels and " + DecalPictureFile.MostBytes / (1024 * 1024) + " MB.", true);
    }

    private void AddPicture(LiveArea area, VisualElement to, string name)
    {
        const float High = PartSize + 16f;
        string title = System.IO.Path.GetFileNameWithoutExtension(name);
        var box = new HudIcon(PartSize, High, name, () => Decals.PickPicture(name), title.Length > 9 ? title.Substring(0, 8) + "\u2026" : title);
        box.style.marginRight = box.style.marginBottom = BoxGap;
        box.ShowPicture(Decals.Pictures.Get(name));
        to.Add(box);
        area.Keep(() => box.Show(IsInHand(DecalSource.Picture, name)));
    }

    // ---- Right ----

    private static bool CanStretch(Decal decal) { return decal.Source == DecalSource.Mark && DecalSheet.CanStretch(decal.Name); }

    private object DecalOptionsDependOn()
    {
        Decal now = Decals.Current;
        return (State.Page, now != null, Decals.InHand != null, now != null ? now.Source : default(DecalSource), now != null && CanStretch(now));
    }

    private void MakeDecalOptions(LiveArea area)
    {
        Decal start = Decals.Current;
        if (start == null) { MakeDecalStart(area); return; }
        bool isNew = Decals.InHand != null;
        AddHeading(area, isNew ? "New decal" : "Decal");
        Label name = AddText(area, "");
        area.Keep(() => HudStyle.SetText(name, NameOf(Decals.Current)));
        // Small sizes need finer steps than large ones, so the slider goes by the logarithm.
        AddDecalNumber(area, "Size", d => d.Size.ToString(d.Size < 10.0 ? "0.0" : "0", CultureInfo.InvariantCulture) + " m", Decals.StepSize,
            (float)Math.Log(Decals.SmallestSize), (float)Math.Log(Decals.LargestSize), d => (float)Math.Log(d.Size), value => Decals.Resize(Math.Exp(value)));
        if (CanStretch(start))
            AddDecalNumber(area, "Length", d => d.Width.ToString("0", CultureInfo.InvariantCulture) + " m", steps => Decals.Stretch(Decals.Current.Wide + steps),
                1f, (float)Decal.WidestShape, d => (float)d.Wide, value => Decals.Stretch(value));
        AddDecalNumber(area, "Turn", d => (-d.Turn).ToString("0", CultureInfo.InvariantCulture) + "\u00b0", Decals.StepTurn, -180f, 180f, d => (float)-d.Turn, value => Decals.TurnTo(-value));
        Add(area, area, "Both sides", () => Decals.BothSides = !Decals.BothSides, () => Decals.BothSides).style.marginTop = Space;
        if (isNew) Add(area, area, "Let go", Decals.LetGo);
        else
        {
            Add(area, area, "Mirror", Decals.Mirror);
            Add(area, area, "Add another", Decals.Copy);
            Add(area, area, "Remove", Decals.Remove);
        }
        AddHeading(area, "Colour");
        AddColours(area, () => Decals.Current != null ? Decals.Current.Colour : 0, Decals.Recolour);
        if (start.Source == DecalSource.Picture) AddText(area, "White keeps the picture as it is.", true);
    }

    private static string NameOf(Decal decal) { return decal == null ? "" : decal.Source == DecalSource.Picture ? System.IO.Path.GetFileNameWithoutExtension(decal.Name) : decal.Name; }

    private void MakeDecalStart(LiveArea area)
    {
        AddHeading(area, "Decals");
        AddText(area, "Pick something on the left. Then click on your design to put it there.");
        AddText(area, "Or click a decal to change it.");
        Label count = AddText(area, "", true);
        area.Keep(() => HudStyle.SetText(count, _screen.Session.Decals.Count + " decals"));
    }

    private static void AddSign(VisualElement to, bool isPlus, Action press) { to.Add(new HudIcon(Row, null, press, (ink, box) => DesignerIcons.Sign(ink, box.center, isPlus))); }

    /// <summary>A number of the decal in hand or the chosen one, with a minus and a plus, and a slider under it.</summary>
    private void AddDecalNumber(LiveArea area, string name, Func<Decal, string> text, Action<int> step, float low, float high, Func<Decal, float> now, Action<float> change)
    {
        VisualElement row = AddRow(area);
        row.style.marginTop = Space;
        AddText(row, name).style.width = 70f;
        AddSign(row, false, () => step(-1));
        Label value = HudStyle.MonoLabel("", 17f, HudStyle.Bright, TextAnchor.MiddleCenter);
        value.style.flexGrow = 1f;
        row.Add(value);
        AddSign(row, true, () => step(1));
        var slider = new HudSlider(low, high, change);
        area.Add(slider);
        area.Keep(() => { if (Decals.Current == null) return; HudStyle.SetText(value, text(Decals.Current)); slider.Show(now(Decals.Current)); });
    }
}
