using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;
using RelativisticTrader.Core;

/// <summary>
/// Puts a station from the designer in the scene, for StationModelLoader. DesignLevels works out the shape on another thread,
/// and the meshes are made here over several frames, so that the flight does not stutter.
/// </summary>
public static class StationDesignLoader
{
    /// <summary>Keeps the work short in every frame. One step, such as a piece, can still take longer.</summary>
    private sealed class FrameShare
    {
        private const float MostMilliseconds = 3f;
        private float _started = Time.realtimeSinceStartup;

        /// <summary>Waits for the next frame if enough was done in this one.</summary>
        public async Task Wait()
        {
            if ((Time.realtimeSinceStartup - _started) * 1000f < MostMilliseconds) return;
            await Awaitable.NextFrameAsync();
            _started = Time.realtimeSinceStartup;
        }
    }

    // A usual station leaves less than this behind while it is built. For a giant one, a stutter is better than running out of memory.
    private const long MostUncollectedBytes = 600L * 1024 * 1024;
    private static int _building;

    /// <summary>
    /// Waits for a design that is built on another thread. Memory is not cleaned up meanwhile: the building uses it up so fast
    /// that Unity cannot clean up bit by bit, and stops the whole game for 40 milliseconds or more instead.
    /// </summary>
    private static async Task<T> WithoutCleaningUp<T>(Task<T> building)
    {
        long before = GC.GetTotalMemory(false);
        _building++;
        SetCleaningUp(false);
        try
        {
            while (!building.IsCompleted && GC.GetTotalMemory(false) - before < MostUncollectedBytes) await Awaitable.NextFrameAsync();
        }
        finally
        {
            _building--;
            if (_building == 0) SetCleaningUp(true);
        }
        return await building;
    }

    private static void SetCleaningUp(bool on)
    {
        if (Application.isEditor) return;   // the editor does not allow it
        GarbageCollector.GCMode = on ? GarbageCollector.Mode.Enabled : GarbageCollector.Mode.Disabled;
    }

    /// <summary>Everything that was made for one design and that Unity does not free by itself.</summary>
    private sealed class Made : IDisposable
    {
        public readonly DesignerMaterials Materials = new DesignerMaterials();
        public readonly DecalMaterials DecalMaterials;
        public readonly List<Mesh> Meshes = new List<Mesh>();
        private readonly DecalPictures _pictures;

        public Made(string path)
        {
            _pictures = new DecalPictures(FactionFolder.DecalsPathOfDesign(path));
            DecalMaterials = new DecalMaterials(_pictures);
        }

        /// <summary>Reads the players' own pictures on the decals, so that nothing has to wait for them while the model is made.</summary>
        public Task ReadPictures(List<List<DesignPiece>> levels)
        {
            return _pictures.Ready(levels.SelectMany(level => level).SelectMany(piece => piece.Decals).Where(layer => layer.Picture != null).Select(layer => layer.Picture));
        }

        public void Dispose()
        {
            foreach (Mesh mesh in Meshes) UnityEngine.Object.Destroy(mesh);
            Meshes.Clear();
            Materials.Dispose();
            DecalMaterials.Dispose();
            _pictures.Dispose();
        }
    }

    /// <summary>
    /// Makes every level of a design under the root of a model, and returns the renderers of each. There are none if the design
    /// is damaged, which is written to the log, or if the model was taken out of the scene in the meantime.
    /// </summary>
    public static async Task<List<Renderer[]>> Load(string path, LoadedStationModel loaded)
    {
        var levels = new List<Renderer[]>();
        try
        {
            List<List<DesignPiece>> pieces = await WithoutCleaningUp(Task.Run(() => Read(path)));
            await DesignerMaterials.Prepare(pieces.SelectMany(level => level).SelectMany(piece => piece.Layers).Select(layer => layer.Style), DecalMaterials.Files);
            if (loaded.Root == null) return levels;

            var made = new Made(path);
            loaded.Owned.Add(made);
            await made.ReadPictures(pieces);
            if (loaded.Root == null) return levels;
            if (!made.Materials.IsReady) throw new InvalidOperationException("the materials of the designer are missing from the game.");
            var share = new FrameShare();
            for (int i = 0; i < pieces.Count; i++)
            {
                var level = new GameObject("LOD" + i).transform;
                level.SetParent(loaded.Root.transform, false);
                var renderers = new List<Renderer>();
                var pivots = new Dictionary<DesignSpin, Transform>();
                foreach (DesignPiece piece in pieces[i])
                {
                    Transform parent = ParentOf(piece, level, pivots, loaded);
                    if (piece.Layers.Count > 0) renderers.Add(Show(piece, parent, made));
                    if (piece.Decals.Count > 0) ShowDecals(piece, parent, made, renderers);
                    await share.Wait();
                    if (loaded.Root == null) return new List<Renderer[]>();
                }
                levels.Add(renderers.ToArray());
            }
            loaded.Triangles = pieces[0].SelectMany(piece => piece.Layers).Sum(layer => layer.Triangles.Count / 3);
            return levels;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Station design " + path + " cannot be used, so the station gets another model: " + e.Message);
            return new List<Renderer[]>();
        }
    }

    private static List<List<DesignPiece>> Read(string path)
    {
        List<List<DesignPiece>> levels;
        string problem;
        if (!DesignLevels.TryBuild(File.ReadAllText(path), out levels, out problem)) throw new FormatException(problem);
        return levels;
    }

    /// <summary>What a piece hangs on: the level itself, or an object on the axis that it turns round, shared by all pieces with the same spin.</summary>
    private static Transform ParentOf(DesignPiece piece, Transform level, Dictionary<DesignSpin, Transform> pivots, LoadedStationModel loaded)
    {
        if (piece.Spin == null) return level;
        Transform pivot;
        if (pivots.TryGetValue(piece.Spin, out pivot)) return pivot;
        pivot = new GameObject(piece.Name + " axis").transform;
        pivot.SetParent(level, false);
        pivot.localPosition = DesignMesh.ToUnity(piece.Spin.Centre);
        pivots[piece.Spin] = pivot;
        loaded.Turning.Add(new TurningObject(pivot, piece.Spin));
        return pivot;
    }

    private static Renderer Show(DesignPiece piece, Transform parent, Made made)
    {
        var mesh = new Mesh { name = piece.Name };
        made.Meshes.Add(mesh);
        DesignMesh.Fill(mesh, piece.Layers);
        mesh.UploadMeshData(true);   // it never changes again, so the copy in main memory can go

        var item = new GameObject(piece.Name);
        item.transform.SetParent(parent, false);
        PutInDesign(item.transform, piece);
        item.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = item.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = piece.Layers.Select(layer => made.Materials.Get(layer.Style, layer.Colour)).ToArray();
        return renderer;
    }

    private static void ShowDecals(DesignPiece piece, Transform parent, Made made, List<Renderer> renderers)
    {
        Mesh mesh;
        MeshRenderer renderer = DecalModel.Make(piece.Name + " decals", piece.Decals, parent, made.DecalMaterials, out mesh);
        if (renderer == null) return;   // its pictures are missing, and the log says which
        made.Meshes.Add(mesh);
        PutInDesign(renderer.transform, piece);
        renderers.Add(renderer);
    }

    /// <summary>The meshes are in the axes of the whole design, so one that hangs on an axis is moved back by the place of the axis.</summary>
    private static void PutInDesign(Transform item, DesignPiece piece)
    {
        if (piece.Spin != null) item.localPosition = -DesignMesh.ToUnity(piece.Spin.Centre);
    }
}

/// <summary>An object in a station from the designer that turns by itself, such as a living ring.</summary>
public sealed class TurningObject
{
    private readonly Transform _pivot;
    private readonly Vector3 _axis;
    private readonly float _degreesPerSecond;
    private float _degrees;

    public TurningObject(Transform pivot, DesignSpin spin)
    {
        _pivot = pivot;
        _axis = DesignMesh.ToUnity(spin.Axis);
        _degreesPerSecond = -(float)spin.RadiansPerSecond * Mathf.Rad2Deg;   // the way to Unity is a mirror image, which turns the other way round
    }

    public void Turn(float seconds)
    {
        _degrees = Mathf.Repeat(_degrees + _degreesPerSecond * seconds, 360f);
        _pivot.localRotation = Quaternion.AngleAxis(_degrees, _axis);
    }
}
