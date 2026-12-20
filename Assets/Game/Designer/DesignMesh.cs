using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using RelativisticTrader.Core;

/// <summary>
/// Turns painted layers into Unity meshes. The design is right-handed, like the station files, and Unity is left-handed: X is
/// turned round, and with it the order of the corners of every triangle.
/// </summary>
public static class DesignMesh
{
    public static Vector3 ToUnity(Vec3 v) { return new Vector3((float)-v.X, (float)v.Y, (float)v.Z); }
    public static Vec3 ToDesign(Vector3 v) { return new Vec3(-v.x, v.y, v.z); }

    /// <summary>Places something that turns with a part, some seconds after it stood at rest.</summary>
    public static void Turn(Transform item, Vector3 restAt, Quaternion restTurn, DesignSpin spin, float seconds)
    {
        // The way to Unity is a mirror image, which turns the other way round.
        Quaternion turn = Quaternion.AngleAxis(Mathf.Repeat(-(float)spin.RadiansPerSecond * Mathf.Rad2Deg * seconds, 360f), ToUnity(spin.Axis));
        Vector3 centre = ToUnity(spin.Centre);
        item.SetLocalPositionAndRotation(centre + turn * (restAt - centre), turn * restTurn);
    }

    /// <summary>Puts layers in a mesh, with one set of triangles for each material.</summary>
    public static void Fill(Mesh mesh, IReadOnlyList<PaintedLayer> layers)
    {
        var places = new List<Vector3>();
        var normals = new List<Vector3>();
        var pictures = new List<Vector2>();
        mesh.Clear();
        mesh.indexFormat = IndexFormat.UInt32;
        foreach (PaintedLayer layer in layers)
            for (int i = 0; i < layer.Places.Count; i++)
            {
                places.Add(ToUnity(layer.Places[i]));
                normals.Add(ToUnity(layer.Normals[i]));
                pictures.Add(new Vector2((float)layer.PicturePoints[i].U, (float)layer.PicturePoints[i].V));
            }
        mesh.SetVertices(places);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, pictures);
        mesh.subMeshCount = layers.Count;
        int first = 0;
        for (int l = 0; l < layers.Count; l++)
        {
            mesh.SetTriangles(Turned(layers[l].Triangles), l, false, first);
            first += layers[l].Places.Count;
        }
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();   // for the normal maps
    }

    private static int[] Turned(List<int> triangles)
    {
        var turned = new int[triangles.Count];
        for (int i = 0; i < turned.Length; i += 3)
        {
            turned[i] = triangles[i];
            turned[i + 1] = triangles[i + 2];
            turned[i + 2] = triangles[i + 1];
        }
        return turned;
    }
}
