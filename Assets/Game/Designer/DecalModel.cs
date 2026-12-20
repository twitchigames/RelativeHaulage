using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using RelativisticTrader.Core;

/// <summary>
/// Makes a Unity material for every picture and colour of the decals in use. Decals are see-through, so what lies on top has to
/// be drawn later: every storey has a place of its own in the order of drawing.
/// </summary>
public sealed class DecalMaterials : IDisposable
{
    // A finished material from the project, so that a build of the game includes the shader with everything it needs.
    private const string TemplateName = "Designer/Decal", SheetName = "Designer/decals";
    /// <summary>The files that are loaded with the first decal, so that they can be read in the background before.</summary>
    public static readonly string[] Files = { TemplateName, SheetName };
    private const int FirstInOrder = (int)RenderQueue.Transparent - DecalMesh.MostStoreys;   // after all solid things, and before marks and lights

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColour = Shader.PropertyToID("_BaseColor");

    private readonly Material _template = Resources.Load<Material>(TemplateName);
    private readonly Texture2D _sheet = Resources.Load<Texture2D>(SheetName);
    private readonly DecalPictures _pictures;
    private readonly Dictionary<(string, int, int), Material> _made = new Dictionary<(string, int, int), Material>();

    /// <summary>The pictures are not disposed of together with the materials.</summary>
    public DecalMaterials(DecalPictures pictures) { _pictures = pictures; }

    /// <summary>The marks and letters that come with the game.</summary>
    public Texture2D Sheet { get { return _sheet; } }

    /// <summary>The material for a layer, or null if its picture is missing.</summary>
    public Material Get(DecalLayer layer)
    {
        Texture2D picture = layer.Picture == null ? _sheet : _pictures.Get(layer.Picture);
        if (picture == null || _template == null) return null;
        var key = (layer.Picture ?? "", layer.Colour, layer.Storey);
        Material material;
        if (_made.TryGetValue(key, out material)) return material;
        material = new Material(_template) { name = "Decal " + layer.Picture + " #" + layer.Colour.ToString("x6"), renderQueue = FirstInOrder + layer.Storey };
        material.SetColor(BaseColour, DesignerMaterials.ToColour(layer.Colour) * _template.GetColor(BaseColour));   // the template is a little grey, because no real paint is fully white
        material.SetTexture(BaseMap, picture);
        return _made[key] = material;
    }

    /// <summary>Lets go of the materials that are not in use any more. A slider for the colour makes a new one at every step.</summary>
    public void KeepOnly(ICollection<Material> used)
    {
        foreach ((string, int, int) key in _made.Keys.ToArray())
        {
            if (used.Contains(_made[key])) continue;
            UnityEngine.Object.Destroy(_made[key]);
            _made.Remove(key);
        }
    }

    public void Dispose() { KeepOnly(new Material[0]); }
}

/// <summary>Puts decals in the scene, with one object for each part that has some.</summary>
public sealed class DecalModel : IDisposable
{
    private readonly Transform _root;
    private readonly int _layer;
    private readonly DecalMaterials _materials;
    private readonly List<Mesh> _meshes = new List<Mesh>();
    private readonly List<GameObject> _objects = new List<GameObject>();

    public DecalModel(Transform root, int layer, DecalMaterials materials)
    {
        _root = root;
        _layer = layer;
        _materials = materials;
    }

    /// <summary>
    /// Makes one object with the decals of one part, from the layers that DecalMesh.Build gives. The mesh is in the axes of the whole
    /// design, and whoever calls this has to destroy it. Returns null if none of the pictures can be shown.
    /// </summary>
    public static MeshRenderer Make(string name, IReadOnlyList<DecalLayer> layers, Transform parent, DecalMaterials materials, out Mesh mesh)
    {
        mesh = null;
        List<DecalLayer> shown = layers.Where(layer => materials.Get(layer) != null).ToList();
        if (shown.Count == 0) return null;
        mesh = new Mesh { name = name };
        DesignMesh.Fill(mesh, shown.ConvertAll(layer => layer.Shape));
        var item = new GameObject(name) { layer = parent.gameObject.layer };
        item.transform.SetParent(parent, false);
        item.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = item.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = shown.ConvertAll(materials.Get).ToArray();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    /// <summary>Shows these decals instead of the ones before.</summary>
    public void Show(Dictionary<string, List<DecalLayer>> byPart)
    {
        Clear();
        var used = new HashSet<Material>();
        foreach (KeyValuePair<string, List<DecalLayer>> part in byPart)
        {
            Mesh mesh;
            MeshRenderer renderer = Make(part.Key + " decals", part.Value, _root, _materials, out mesh);
            if (renderer == null) continue;
            renderer.gameObject.layer = _layer;
            _meshes.Add(mesh);
            _objects.Add(renderer.gameObject);
            used.UnionWith(renderer.sharedMaterials);
        }
        _materials.KeepOnly(used);
    }

    private void Clear()
    {
        foreach (Mesh mesh in _meshes) UnityEngine.Object.Destroy(mesh);
        foreach (GameObject item in _objects) UnityEngine.Object.Destroy(item);
        _meshes.Clear();
        _objects.Clear();
    }

    public void Dispose() { Clear(); }
}
