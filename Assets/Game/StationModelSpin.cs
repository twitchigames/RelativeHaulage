using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// Turns the rings, wheels and drills of one station model, at every level of detail alike. TurningParts says which parts
/// turn and how fast.
/// </summary>
public sealed class StationModelSpin
{
    private sealed class Part
    {
        public Transform Node;
        public Quaternion Rest;      // how the file has it
        public Vector3 Axis;
        public double RadiansPerSecond;
        public double Angle;
    }

    private readonly List<Part> _parts = new List<Part>();
    private readonly Dictionary<string, double> _speeds = new Dictionary<string, double>();

    /// <summary>Finds the turning parts of one level of detail. Call it for the most detailed level first: its sizes set the speeds.</summary>
    public void AddLevel(Transform level)
    {
        var nodes = new List<Transform>();
        Vec3 axis;
        foreach (Transform node in level.GetComponentsInChildren<Transform>(true))
            if (TurningParts.TryAxis(node.name, out axis) && !IsCarried(node, level)) nodes.Add(node);

        foreach (Transform node in nodes.OrderBy(n => n.name.Length))   // a whole part comes before its pieces
        {
            TurningParts.TryAxis(node.name, out axis);
            string whole = TurningParts.WholeOf(node.name, nodes.Select(n => n.name));
            if (!_speeds.ContainsKey(whole)) _speeds[whole] = TurningParts.RadiansPerSecond(RadiusOf(node, axis));
            _parts.Add(new Part
            {
                Node = node,
                Rest = node.localRotation,
                // The file is right-handed and Unity is left-handed: glTFast mirrors x, and a mirror image turns the other way round.
                Axis = new Vector3((float)axis.X, -(float)axis.Y, -(float)axis.Z),
                RadiansPerSecond = _speeds[whole]
            });
        }
    }

    private static bool IsCarried(Transform node, Transform level)
    {
        Vec3 axis;
        for (Transform above = node.parent; above != null && above != level; above = above.parent)
            if (TurningParts.TryAxis(above.name, out axis) && TurningParts.IsCarriedBy(node.name, above.name)) return true;
        return false;
    }

    /// <summary>Moves every part on by one frame.</summary>
    public void Turn(double shipSeconds, double realSeconds)
    {
        foreach (Part part in _parts)
        {
            part.Angle = (part.Angle + TurningParts.Step(part.RadiansPerSecond, shipSeconds, realSeconds)) % (2.0 * System.Math.PI);
            part.Node.localRotation = part.Rest * Quaternion.AngleAxis((float)part.Angle * Mathf.Rad2Deg, part.Axis);
        }
    }

    // How far the part and everything on it reaches from its axis, in metres of the file.
    private static double RadiusOf(Transform node, Vec3 axis)
    {
        double radius = 0.0;
        Vector3 scale = node.lossyScale;
        foreach (MeshFilter filter in node.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds bounds = InSpaceOf(node, filter);
            radius = System.Math.Max(radius, TurningParts.RadiusAbout(axis, ToVec3(Vector3.Scale(bounds.min, scale)), ToVec3(Vector3.Scale(bounds.max, scale))));
        }
        return radius;
    }

    private static Bounds InSpaceOf(Transform node, MeshFilter filter)
    {
        Bounds own = filter.sharedMesh.bounds;
        if (filter.transform == node) return own;
        Matrix4x4 toNode = node.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        var bounds = new Bounds(toNode.MultiplyPoint3x4(own.center), Vector3.zero);
        for (int corner = 0; corner < 8; corner++)
        {
            var side = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
            bounds.Encapsulate(toNode.MultiplyPoint3x4(own.center + Vector3.Scale(own.extents, side)));
        }
        return bounds;
    }

    private static Vec3 ToVec3(Vector3 v) { return new Vec3(v.x, v.y, v.z); }
}
