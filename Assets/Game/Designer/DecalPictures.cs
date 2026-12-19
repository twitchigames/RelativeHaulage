using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The pictures that a player has put in the Decals folder of a faction. They are read the first time they are used, after
/// DecalPictureFile has checked them. A damaged one is left out and never stops the game.
/// </summary>
public sealed class DecalPictures : IDisposable
{
    private const int SharpAtAnAngle = 8;
    private const int CompressedBlock = 4;   // only pictures with sides of whole blocks can be compressed

    private sealed class Entry
    {
        public string Path;
        public Texture2D Picture;
        public string Problem;
    }

    private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
    private readonly List<string> _names = new List<string>();

    /// <summary>The folder that new pictures are read from, or null if there is none yet.</summary>
    public string Folder { get; private set; }
    /// <summary>The pictures in the folder, for a player to pick from.</summary>
    public IReadOnlyList<string> Names { get { return _names; } }
    /// <summary>Something about the folder as a whole that the player should know, or null.</summary>
    public string Problem { get; private set; }

    public DecalPictures(string folder = null) { Folder = folder; }

    /// <summary>
    /// Looks in a folder, or in the same one again. Pictures that are still needed but are not there, because the player is
    /// giving the design to another faction, stay. Copy puts them in the new folder.
    /// </summary>
    public void Look(string folder, ICollection<string> needed)
    {
        Folder = folder;
        _names.Clear();
        Problem = null;
        try
        {
            if (folder != null && Directory.Exists(folder))
                foreach (string path in Directory.GetFiles(folder))
                    if (DecalPictureFile.IsName(Path.GetFileName(path))) _names.Add(Path.GetFileName(path));
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Problem = "The folder could not be read: " + e.Message; }
        _names.Sort(StringComparer.OrdinalIgnoreCase);
        if (_names.Count > DecalPictureFile.MostPictures)
        {
            _names.RemoveRange(DecalPictureFile.MostPictures, _names.Count - DecalPictureFile.MostPictures);
            Problem = "Only the first " + DecalPictureFile.MostPictures + " pictures are shown.";
        }
        foreach (string name in new List<string>(_entries.Keys))
        {
            bool mustStay = needed.Contains(name) && _entries[name].Picture != null && !IsInFolder(name);
            if (!mustStay) Forget(name);
        }
    }

    private bool IsInFolder(string name) { return Folder != null && File.Exists(Path.Combine(Folder, name)); }

    /// <summary>The picture with this name, or null if it is missing or damaged.</summary>
    public Texture2D Get(string name) { return Find(name).Picture; }

    /// <summary>Why a picture cannot be shown, or null.</summary>
    public string ProblemWith(string name) { return Find(name).Problem; }

    private Entry Find(string name)
    {
        Entry entry;
        if (_entries.TryGetValue(name, out entry)) return entry;
        entry = new Entry();
        _entries[name] = entry;
        if (Folder == null || !DecalPictureFile.IsName(name)) { entry.Problem = "is missing."; return entry; }
        entry.Path = Path.Combine(Folder, name);
        try { entry.Problem = Read(entry); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { entry.Problem = "could not be read."; }
        if (entry.Problem != null) Debug.LogWarning("Decal picture " + entry.Path + " " + entry.Problem);
        return entry;
    }

    private static string Read(Entry entry)
    {
        var file = new FileInfo(entry.Path);
        if (!file.Exists) return "is missing.";
        string problem = file.Length > DecalPictureFile.MostBytes ? DecalPictureFile.TooManyBytes : null;
        if (problem != null) return problem;
        byte[] content = File.ReadAllBytes(entry.Path);
        problem = DecalPictureFile.ProblemWith(content);
        if (problem != null) return problem;
        var picture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = file.Name, wrapMode = TextureWrapMode.Clamp, anisoLevel = SharpAtAnAngle };
        if (!picture.LoadImage(content)) { UnityEngine.Object.Destroy(picture); return "is damaged."; }
        FillUnseen(picture);
        bool canCompress = picture.width % CompressedBlock == 0 && picture.height % CompressedBlock == 0;
        if (canCompress) picture.Compress(true);
        picture.Apply(!canCompress, true);   // the copy in main memory is not needed any more
        entry.Picture = picture;
        return null;
    }

    /// <summary>
    /// Gives the pixels that cannot be seen the mean colour of the others. Programs leave them black or white, and that would
    /// shine through at the edges when the picture is drawn smaller.
    /// </summary>
    private static void FillUnseen(Texture2D picture)
    {
        Color32[] pixels = picture.GetPixels32();
        double r = 0.0, g = 0.0, b = 0.0, weight = 0.0;
        foreach (Color32 p in pixels) { r += p.r * p.a; g += p.g * p.a; b += p.b * p.a; weight += p.a; }
        if (weight > 0.0)
        {
            var mean = new Color32((byte)(r / weight), (byte)(g / weight), (byte)(b / weight), 0);
            for (int i = 0; i < pixels.Length; i++) if (pixels[i].a == 0) pixels[i] = mean;
            picture.SetPixels32(pixels);
        }
        picture.Apply(true);
    }

    /// <summary>Copies the pictures that a design needs to the folder of its faction, unless they are there already.</summary>
    public bool TryCopy(string folder, IEnumerable<string> needed, out string problem)
    {
        problem = null;
        try
        {
            foreach (string name in needed)
            {
                string from = Find(name).Path, to = Path.Combine(folder, name);
                if (from == null || !File.Exists(from) || File.Exists(to)) continue;
                Directory.CreateDirectory(folder);
                File.Copy(from, to);
            }
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            problem = "The pictures could not be copied: " + e.Message;
            return false;
        }
    }

    /// <summary>Shows a folder in the file manager of the computer, and makes it first if it is not there. Returns a problem for the player, or null.</summary>
    public static string Open(string folder)
    {
        try { Directory.CreateDirectory(folder); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return "The folder could not be made: " + e.Message; }
        Application.OpenURL(new Uri(folder).AbsoluteUri);
        return null;
    }

    private void Forget(string name)
    {
        if (_entries[name].Picture != null) UnityEngine.Object.Destroy(_entries[name].Picture);
        _entries.Remove(name);
    }

    public void Dispose() { foreach (string name in new List<string>(_entries.Keys)) Forget(name); }
}
