using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>Shows a design in the scene, with one object for each part, so that painting only has to make one part again.</summary>
public sealed class DesignModel
{
    private sealed class PartObject
    {
        public GameObject Object;
        public MeshRenderer Renderer;
        public Mesh Mesh;
        public SurfacePart Shown;    // as it is in the design now
        public SurfacePart Drawn;    // as it was when the mesh was made
    }

    private readonly Transform _root;
    private readonly int _layer;
    private readonly DesignerMaterials _materials;
    private readonly Dictionary<string, PartObject> _parts = new Dictionary<string, PartObject>();

    public DesignModel(Transform root, int layer, DesignerMaterials materials)
    {
        _root = root;
        _layer = layer;
        _materials = materials;
    }

    /// <summary>The space the whole design takes up.</summary>
    public Bounds Bounds
    {
        get
        {
            bool any = false;
            var all = new Bounds(Vector3.zero, Vector3.one * 100f);
            foreach (PartObject part in _parts.Values)
            {
                if (any) all.Encapsulate(part.Renderer.bounds);
                else all = part.Renderer.bounds;
                any = true;
            }
            return all;
        }
    }

    /// <summary>Shows a design after parts were added, removed or changed. Parts that only moved are moved, and only changed ones are made again.</summary>
    public void Show(Surface surface, PaintBook book, double size, bool withTrims = true)
    {
        var gone = new HashSet<string>(_parts.Keys);
        foreach (SurfacePart part in surface.Parts)
        {
            gone.Remove(part.Id);
            PartObject item;
            if (!_parts.TryGetValue(part.Id, out item)) _parts[part.Id] = item = MakeObject(part.Id);
            if (item.Shown == part) continue;
            bool onlyMoved = item.Drawn != null && part.IsMoved(item.Drawn);
            item.Shown = part;
            if (onlyMoved) Move(item); else Paint(item, book, size, withTrims);
        }
        foreach (string id in gone) Remove(id);
    }

    private PartObject MakeObject(string id)
    {
        var item = new GameObject(id) { layer = _layer };
        item.transform.SetParent(_root, false);
        var mesh = new Mesh { name = id };
        mesh.MarkDynamic();
        item.AddComponent<MeshFilter>().sharedMesh = mesh;
        return new PartObject { Object = item, Mesh = mesh, Renderer = item.AddComponent<MeshRenderer>() };
    }

    /// <summary>Puts the mesh, which was made for another place, where the part is now.</summary>
    private static void Move(PartObject part)
    {
        DesignPlacement way = part.Shown.Placement.Of(part.Drawn.Placement.Inverse());
        part.Object.transform.SetLocalPositionAndRotation(DesignMesh.ToUnity(way.At), Quaternion.LookRotation(DesignMesh.ToUnity(way.Z), DesignMesh.ToUnity(way.Y)));
    }

    /// <summary>Makes some parts again, after they were painted.</summary>
    public void Repaint(IEnumerable<string> parts, PaintBook book, double size)
    {
        foreach (string id in parts)
        {
            PartObject part;
            if (_parts.TryGetValue(id, out part)) Paint(part, book, size, true);
        }
    }

    private void Paint(PartObject part, PaintBook book, double size, bool withTrims)
    {
        List<PaintedLayer> layers = PaintedMesh.Build(part.Shown.Faces, book, size, withTrims);
        DesignMesh.Fill(part.Mesh, layers);
        part.Drawn = part.Shown;
        part.Object.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        part.Renderer.sharedMaterials = layers.Select(layer => _materials.Get(layer.Style, layer.Colour)).ToArray();
    }

    private void Remove(string id)
    {
        Object.Destroy(_parts[id].Mesh);
        Object.Destroy(_parts[id].Object);
        _parts.Remove(id);
    }

    public void Clear() { foreach (string id in _parts.Keys.ToList()) Remove(id); }
}
