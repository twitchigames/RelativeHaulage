using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using RelativisticTrader.Core;

/// <summary>Draws see-through shapes over a design: the faces a click would paint, the chosen part, and the part about to be placed.</summary>
public sealed class DesignerMarks
{
    private const string TemplateName = "Designer/Glass";
    private const float LiftShare = 0.0004f;   // of the distance to the camera, so that a mark does not flicker with the face under it

    private static readonly int BaseColour = Shader.PropertyToID("_BaseColor");

    private sealed class Mark
    {
        public readonly Mesh Mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
        public readonly MaterialPropertyBlock Look = new MaterialPropertyBlock();
        public bool Shown;
        public object Key;   // what the mesh was made from
    }

    private readonly Material _glass = Resources.Load<Material>(TemplateName);
    private readonly Mark _faces = new Mark(), _part = new Mark(), _ghost = new Mark(), _pieces = new Mark();
    private readonly int _layer;

    public DesignerMarks(int layer) { _layer = layer; }

    // A mark stays the same for many frames. Every key says what it is made from, and it is only made again when that changes.

    public void ShowFaces(object key, Func<IEnumerable<SurfaceFace>> faces, Color colour) { Show(_faces, key, () => Corners(faces()), colour); }
    public void ShowPart(object key, Func<IEnumerable<SurfaceFace>> faces, Color colour) { Show(_part, key, () => Corners(faces()), colour); }
    /// <summary>The same part in one or more places.</summary>
    public void ShowGhosts(object key, PartShape shape, Func<IEnumerable<DesignPlacement>> places, Color colour) { Show(_ghost, key, () => Corners(shape, places()), colour); }
    /// <summary>Flat pieces of any shape, such as the frame round a decal.</summary>
    public void ShowPieces(object key, Func<IEnumerable<Vec3[]>> corners, Color colour) { Show(_pieces, key, corners, colour); }
    public void HidePieces() { _pieces.Shown = false; }
    public void HideFaces() { _faces.Shown = false; }
    public void HidePart() { _part.Shown = false; }
    public void HideGhost() { _ghost.Shown = false; }

    private static IEnumerable<Vec3[]> Corners(IEnumerable<SurfaceFace> faces) { foreach (SurfaceFace face in faces) yield return face.Corners; }
    private static IEnumerable<Vec3[]> Corners(PartShape shape, IEnumerable<DesignPlacement> places)
    {
        foreach (DesignPlacement place in places) foreach (PartFace face in shape.Faces) yield return Array.ConvertAll(face.Corners, place.Point);
    }

    private static void Show(Mark mark, object key, Func<IEnumerable<Vec3[]>> faces, Color colour)
    {
        mark.Look.SetColor(BaseColour, colour);
        mark.Shown = true;
        if (key != null && key.Equals(mark.Key)) return;
        mark.Key = key;
        var places = new List<Vector3>();
        var triangles = new List<int>();
        foreach (Vec3[] corners in faces())
        {
            int first = places.Count;
            foreach (Vec3 corner in corners) places.Add(DesignMesh.ToUnity(corner));
            for (int i = 2; i < corners.Length; i++) { triangles.Add(first); triangles.Add(first + i); triangles.Add(first + i - 1); }
        }
        mark.Mesh.Clear();
        mark.Mesh.indexFormat = IndexFormat.UInt32;
        mark.Mesh.SetVertices(places);
        mark.Mesh.SetTriangles(triangles, 0);
    }

    /// <summary>Call once a frame.</summary>
    public void Draw(Camera camera)
    {
        if (_glass == null) return;
        foreach (Mark mark in new[] { _faces, _part, _ghost, _pieces })
        {
            if (!mark.Shown) continue;
            Vector3 towards = -camera.transform.forward * (Vector3.Distance(camera.transform.position, mark.Mesh.bounds.center) * LiftShare);
            Graphics.DrawMesh(mark.Mesh, Matrix4x4.Translate(towards), _glass, _layer, camera, 0, mark.Look, ShadowCastingMode.Off, false);
        }
    }

    public void Dispose()
    {
        foreach (Mark mark in new[] { _faces, _part, _ghost, _pieces }) UnityEngine.Object.Destroy(mark.Mesh);
    }
}
