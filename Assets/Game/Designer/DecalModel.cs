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
        if (_made.TryGetValue(key, out material) && material.GetTexture(BaseMap) == picture) return material;
        if (material != null) UnityEngine.Object.Destroy(material);   // the player has put another picture in the place of this one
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

    /// <summary>The decals of one part as they are in the scene, and what they were made from.</summary>
    private sealed class Shown
    {
        public List<(DecalPatch patch, int storey)> Stacked;
        public MeshRenderer Renderer;   // null if none of the pictures can be shown
        public Mesh Mesh;
    }

    private readonly Dictionary<string, Shown> _shown = new Dictionary<string, Shown>();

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

    /// <summary>Shows these decals instead of the ones before. Parts on which nothing changed are left alone.</summary>
    public void Show(IReadOnlyList<DecalPatch> patches, double size)
    {
        Dictionary<string, List<(DecalPatch patch, int storey)>> byPart = DecalMesh.Stacked(patches);
        foreach (string part in _shown.Keys.Where(part => !byPart.ContainsKey(part)).ToArray()) Remove(part);
        foreach (KeyValuePair<string, List<(DecalPatch patch, int storey)>> part in byPart)
        {
            Shown before;
            if (_shown.TryGetValue(part.Key, out before))
            {
                if (before.Stacked.SequenceEqual(part.Value)) continue;
                Remove(part.Key);
            }
            var made = new Shown { Stacked = part.Value };
            made.Renderer = Make(part.Key + " decals", DecalMesh.LayersOf(part.Key, part.Value, size), _root, _materials, out made.Mesh);
            if (made.Renderer != null) made.Renderer.gameObject.layer = _layer;
            _shown[part.Key] = made;
        }
        _materials.KeepOnly(new HashSet<Material>(_shown.Values.Where(part => part.Renderer != null).SelectMany(part => part.Renderer.sharedMaterials)));
    }

    private void Remove(string part)
    {
        Shown shown = _shown[part];
        _shown.Remove(part);
        if (shown.Renderer == null) return;
        UnityEngine.Object.Destroy(shown.Mesh);
        UnityEngine.Object.Destroy(shown.Renderer.gameObject);
    }

    /// <summary>Shows how the decals stand some seconds after the parts under them began to turn. 0 puts them back.</summary>
    public void Turn(IReadOnlyDictionary<string, DesignSpin> spins, float seconds)
    {
        foreach (KeyValuePair<string, Shown> part in _shown)
        {
            DesignSpin spin;
            if (part.Value.Renderer != null && spins.TryGetValue(part.Key, out spin)) DesignMesh.Turn(part.Value.Renderer.transform, Vector3.zero, Quaternion.identity, spin, seconds);
        }
    }

    /// <summary>Takes everything away, so that it is made again, for example with new pictures.</summary>
    public void Clear() { foreach (string part in _shown.Keys.ToArray()) Remove(part); }

    public void Dispose() { Clear(); }
}
