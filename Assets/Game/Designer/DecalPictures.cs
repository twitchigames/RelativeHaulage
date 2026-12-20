using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using RelativisticTrader.Core;

/// <summary>
/// The pictures that a player has put in the Decals folder of a faction. They are read in the background from the first
/// time they are asked for, after DecalPictureFile has checked them. A damaged one is left out and never stops the game.
/// </summary>
public sealed class DecalPictures : IDisposable
{
    private const int SharpAtAnAngle = 8;
    private const int LargestShown = 1024;   // larger pictures are halved, because pressing them together instead takes a tenth of a second

    private sealed class Entry
    {
        public string Path;
        public (long, DateTime)? Stamp;
        public Texture2D Picture;
        public double Shape;
        public string Problem;
        public Task Reading;
    }

    private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
    private readonly List<string> _names = new List<string>();
    private readonly SemaphoreSlim _oneAtATime = new SemaphoreSlim(1);

    /// <summary>The folder that new pictures are read from, or null if there is none yet.</summary>
    public string Folder { get; private set; }
    /// <summary>The pictures in the folder, for a player to pick from.</summary>
    public IReadOnlyList<string> Names { get { return _names; } }
    /// <summary>Something about the folder as a whole that the player should know, or null.</summary>
    public string Problem { get; private set; }

    public DecalPictures(string folder = null) { Folder = folder; }

    /// <summary>
    /// Looks in a folder, or in the same one again. Pictures that are still needed but are not there, because the player is
    /// giving the design to another faction, stay. Copy puts them in the new folder. Files that did not change are not read again.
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
            if (mustStay || IsUnchanged(name, _entries[name])) continue;
            Forget(name);
        }
    }

    private bool IsUnchanged(string name, Entry entry)
    {
        if (Folder == null || entry.Stamp == null) return false;
        string path = Path.Combine(Folder, name);
        if (!entry.Stamp.Equals(StampOf(path))) return false;
        entry.Path = path;   // it may be a copy in the folder of another faction
        return true;
    }

    private bool IsInFolder(string name) { return Folder != null && File.Exists(Path.Combine(Folder, name)); }

    /// <summary>The picture with this name, or null if it is missing, damaged or not read yet.</summary>
    public Texture2D Get(string name) { return Find(name).Picture; }

    /// <summary>Why a picture cannot be shown, or null. It is null too while it is being read.</summary>
    public string ProblemWith(string name) { return Find(name).Problem; }

    /// <summary>How many times as wide as high a picture is, or 0 as long as it is not there.</summary>
    public double ShapeOf(string name) { return Find(name).Shape; }

    /// <summary>Goes up whenever a picture is ready, or turns out to have a problem.</summary>
    public int Version { get; private set; }

    /// <summary>Waits until all of these can be shown or have a problem.</summary>
    public Task Ready(IEnumerable<string> names) { return Task.WhenAll(names.Distinct().Select(name => Find(name).Reading).ToArray()); }

    private Entry Find(string name)
    {
        Entry entry;
        if (_entries.TryGetValue(name, out entry)) return entry;
        entry = new Entry();
        _entries[name] = entry;
        if (Folder != null && DecalPictureFile.IsName(name)) entry.Path = Path.Combine(Folder, name);
        entry.Stamp = StampOf(entry.Path);
        entry.Reading = Read(name, entry);
        return entry;
    }

    /// <summary>Tells one content of a file from another: its size and when it was written. Null if there is no file.</summary>
    private static (long, DateTime)? StampOf(string path)
    {
        if (path == null) return null;
        var file = new FileInfo(path);
        return file.Exists ? (file.Length, file.LastWriteTimeUtc) : ((long, DateTime)?)null;
    }

    /// <summary>Reads a picture in the background, one after the other, so that the game does not stutter.</summary>
    private async Task Read(string name, Entry entry)
    {
        if (entry.Stamp == null) entry.Problem = "is missing.";
        else
        {
            await _oneAtATime.WaitAsync();
            try
            {
                if (IsStillWanted(name, entry)) entry.Problem = await Task.Run(() => DecalPictureFile.ProblemIn(entry.Path));
                if (entry.Problem == null && IsStillWanted(name, entry)) entry.Problem = await Decode(name, entry);
            }
            catch (Exception e) { entry.Problem = "could not be read: " + e.Message; }
            finally { _oneAtATime.Release(); }
        }
        if (!IsStillWanted(name, entry))
        {
            if (entry.Picture != null) UnityEngine.Object.Destroy(entry.Picture);
            return;
        }
        if (entry.Problem != null) Debug.LogWarning("Decal picture " + (entry.Path ?? name) + " " + entry.Problem);
        Version++;
    }

    private bool IsStillWanted(string name, Entry entry)
    {
        Entry now;
        return _entries.TryGetValue(name, out now) && now == entry;
    }

    private static async Task<string> Decode(string name, Entry entry)
    {
        Color32[] seen;
        int wide, high;
        // Unity takes the file apart on another thread, which it does not do in any other way.
        using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(new Uri(entry.Path).AbsoluteUri, false))
        {
            await request.SendWebRequest();
            Texture2D read = request.result == UnityWebRequest.Result.Success ? DownloadHandlerTexture.GetContent(request) : null;
            if (read == null) return "is damaged.";
            wide = read.width;
            high = read.height;
            seen = read.GetPixels32();
            UnityEngine.Object.Destroy(read);
        }
        entry.Shape = (double)wide / high;
        byte[] pixels = await Task.Run(() => DecalPixels.Prepare(Bytes(seen), ref wide, ref high, LargestShown));
        var picture = new Texture2D(wide, high, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, anisoLevel = SharpAtAnAngle };
        picture.SetPixelData(pixels, 0);
        picture.Apply(true, true);   // the copy in main memory is not needed any more
        entry.Picture = picture;
        return null;
    }

    private static byte[] Bytes(Color32[] pixels)
    {
        var bytes = new byte[pixels.Length * 4];
        for (int i = 0, to = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            bytes[to++] = p.r;
            bytes[to++] = p.g;
            bytes[to++] = p.b;
            bytes[to++] = p.a;
        }
        return bytes;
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
