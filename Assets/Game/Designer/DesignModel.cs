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
        public Mesh Mesh;
        public List<SurfaceFace> Faces;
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
                if (any) all.Encapsulate(part.Mesh.bounds);
                else all = part.Mesh.bounds;
                any = true;
            }
            return all;
        }
    }

    /// <summary>Makes every part again, after parts were added, removed or changed.</summary>
    public void ShowAll(Surface surface, PaintBook book, double size, bool withTrims = true)
    {
        Clear();
        foreach (IGrouping<string, SurfaceFace> part in surface.Faces.GroupBy(face => face.Part))
        {
            var item = new GameObject(part.Key) { layer = _layer };
            item.transform.SetParent(_root, false);
            var mesh = new Mesh { name = part.Key };
            mesh.MarkDynamic();
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.AddComponent<MeshRenderer>();
            var made = new PartObject { Object = item, Mesh = mesh, Faces = part.ToList() };
            _parts[part.Key] = made;
            Paint(made, book, size, withTrims);
        }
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
        List<PaintedLayer> layers = PaintedMesh.Build(part.Faces, book, size, withTrims);
        DesignMesh.Fill(part.Mesh, layers);
        part.Object.GetComponent<MeshRenderer>().sharedMaterials = layers.Select(layer => _materials.Get(layer.Style, layer.Colour)).ToArray();
    }

    public void Clear()
    {
        foreach (PartObject part in _parts.Values)
        {
            Object.Destroy(part.Mesh);
            Object.Destroy(part.Object);
        }
        _parts.Clear();
    }
}
