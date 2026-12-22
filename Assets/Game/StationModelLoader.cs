using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.Rendering;
using RelativisticTrader.Core;

/// <summary>
/// A station model that has been loaded into the scene: one object holding a child for each level of detail, and a level of
/// detail group that switches between them. Dispose it to take the model out of the scene and free what it loaded.
/// </summary>
public sealed class LoadedStationModel : IDisposable
{
    public GameObject Root;
    public LODGroup Group;
    public int Levels;
    public int Triangles;
    internal readonly List<IDisposable> Owned = new List<IDisposable>();
    internal readonly List<TurningObject> Turning = new List<TurningObject>();

    /// <summary>Moves on the parts that turn by themselves, at every level alike. Only designs have them.</summary>
    public void Turn(float seconds)
    {
        foreach (TurningObject part in Turning) part.Turn(seconds);
    }

    public void Dispose()
    {
        if (Root != null) UnityEngine.Object.Destroy(Root);
        foreach (IDisposable owned in Owned) owned.Dispose();   // frees the meshes, materials and textures the model used
        Owned.Clear();
    }
}

/// <summary>
/// Loads station models at run time from the files that StationModelCatalogue found. .glb and .gltf files go through glTFast,
/// and .obj files through a small reader that gives a plain mesh. A design goes through StationDesignLoader. The game does the work, not the editor, so a mod's models
/// load the same way as the base game's.
/// </summary>
public static class StationModelLoader
{
    /// <summary>
    /// Loads every level of detail of a model as a child of parent. The model starts parked far below the scene, so that a
    /// half-loaded model at the file's own size is never seen, and the caller moves it into place. switchHeights are the screen heights (as a fraction of the
    /// screen) below which each level gives way to the next one, most detailed first. Returns null if no level could be loaded.
    /// </summary>
    public static async Task<LoadedStationModel> Load(StationModel model, string name, Transform parent, float[] switchHeights)
    {
        var loaded = new LoadedStationModel();
        loaded.Root = new GameObject(name);
        loaded.Root.transform.SetParent(parent, false);
        loaded.Root.transform.position = new Vector3(0f, -1e7f, 0f);   // parked far out of sight while it loads, at the file's own size; the caller places it

        List<Renderer[]> levels = model.IsDesign ? await StationDesignLoader.Load(model.Paths[0], loaded) : new List<Renderer[]>();
        for (int i = 0; i < model.Paths.Length && !model.IsDesign; i++)   // a model has a file for each level
        {
            var level = new GameObject("LOD" + i);
            level.transform.SetParent(loaded.Root.transform, false);
            bool ok = await LoadInto(model.Paths[i], level.transform, loaded);
            Renderer[] renderers = ok ? level.GetComponentsInChildren<Renderer>() : new Renderer[0];
            if (renderers.Length == 0) { UnityEngine.Object.Destroy(level); continue; }
            levels.Add(renderers);
            foreach (Renderer r in renderers)
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || levels.Count != 1) continue;   // only the first level is counted
                for (int s = 0; s < f.sharedMesh.subMeshCount; s++) loaded.Triangles += (int)(f.sharedMesh.GetIndexCount(s) / 3);
            }
        }

        if (levels.Count == 0) { loaded.Dispose(); return null; }

        var lods = new LOD[levels.Count];
        for (int i = 0; i < lods.Length; i++)
        {
            float height = i < switchHeights.Length && i < lods.Length - 1 ? switchHeights[i] : 0f;   // the last level is shown right down to nothing
            lods[i] = new LOD(Mathf.Clamp01(height), levels[i]);
        }
        loaded.Group = loaded.Root.AddComponent<LODGroup>();
        loaded.Group.SetLODs(lods);
        loaded.Group.RecalculateBounds();
        loaded.Levels = lods.Length;
        return loaded;
    }

    // glTFast makes no mipmaps unless asked, so distant stations came out grainy. Mipmaps cost about a third more texture memory
    // and, for jpeg and png textures, a little time when a model loads.
    private static readonly ImportSettings TextureSettings = new ImportSettings { GenerateMipMaps = true, AnisotropicFilterLevel = 4 };

    private static async Task<bool> LoadInto(string path, Transform parent, LoadedStationModel loaded)
    {
        try
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".obj") return LoadObj(path, parent);

            var import = new GltfImport();
            loaded.Owned.Add(import);
            if (!await import.LoadFile(path, null, TextureSettings))
            {
                Debug.LogWarning("Station model " + path + " could not be loaded.");
                return false;
            }
            return await import.InstantiateMainSceneAsync(parent);
        }
        catch (Exception e)
        {
            Debug.LogWarning("Station model " + path + " failed: " + e.Message);
            return false;
        }
    }

    private static bool LoadObj(string path, Transform parent)
    {
        ObjModel obj = ObjModel.Parse(File.ReadAllText(path));
        if (obj.Triangles.Length == 0) return false;
        if (obj.SkippedFaces > 0) Debug.LogWarning("Station model " + path + " had " + obj.SkippedFaces + " faces that were skipped.");

        // .obj is right-handed and Unity is left-handed: mirror x and turn every triangle round.
        int count = obj.VertexCount;
        var vertices = new Vector3[count];
        for (int i = 0; i < count; i++) vertices[i] = new Vector3(-obj.Positions[i * 3], obj.Positions[i * 3 + 1], obj.Positions[i * 3 + 2]);
        var triangles = new int[obj.Triangles.Length];
        for (int i = 0; i < triangles.Length; i += 3)
        {
            triangles[i] = obj.Triangles[i];
            triangles[i + 1] = obj.Triangles[i + 2];
            triangles[i + 2] = obj.Triangles[i + 1];
        }

        var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
        mesh.indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        if (obj.Uvs != null)
        {
            var uvs = new Vector2[count];
            for (int i = 0; i < count; i++) uvs[i] = new Vector2(obj.Uvs[i * 2], obj.Uvs[i * 2 + 1]);
            mesh.uv = uvs;
        }
        if (obj.Normals != null)
        {
            var normals = new Vector3[count];
            for (int i = 0; i < count; i++) normals[i] = new Vector3(-obj.Normals[i * 3], obj.Normals[i * 3 + 1], obj.Normals[i * 3 + 2]);
            mesh.normals = normals;
        }
        else mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var part = new GameObject(mesh.name);
        part.transform.SetParent(parent, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        Material material = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.defaultMaterial : null;
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
        return true;
    }
}
