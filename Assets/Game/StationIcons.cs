using System;
using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// Draws each nearby station as a slowly turning wireframe Platonic solid, at the place in the sky where the ship sees it.
/// The shape says what the station is: a tetrahedron for a mine, a cube for a trade post, an octahedron for industry,
/// a dodecahedron for a farm, and an icosahedron for a shipyard. SkyView works out where each one is and calls Add; this
/// class only draws.
/// </summary>
public sealed class StationIcons
{
    private struct Icon
    {
        public Vector2 Position;
        public float Radius;
        public PlatonicSolid Solid;
        public Color Colour;
        public string Label;
        public float Phase;
    }

    private readonly List<Icon> _icons = new List<Icon>();

    public float SpinDegreesPerSecond = 25f;
    public float LineThickness = 1.6f;

    public static Color ColourFor(SolidKind kind)
    {
        switch (kind)
        {
            case SolidKind.Tetrahedron: return new Color(1f, 0.55f, 0.25f);    // mine
            case SolidKind.Cube: return new Color(1f, 0.85f, 0.4f);            // trade
            case SolidKind.Octahedron: return new Color(0.5f, 0.75f, 1f);      // industry
            case SolidKind.Dodecahedron: return new Color(0.45f, 0.95f, 0.5f); // farm
            default: return new Color(0.85f, 0.55f, 1f);                       // shipyard
        }
    }

    public void Clear() { _icons.Clear(); }

    public int Count { get { return _icons.Count; } }

    public void Add(Vector2 position, float radiusPixels, SolidKind kind, string label, int stationIndex)
    {
        _icons.Add(new Icon
        {
            Position = position,
            Radius = radiusPixels,
            Solid = PlatonicSolid.Of(kind),
            Colour = ColourFor(kind),
            Label = label,
            Phase = (stationIndex * 137.5f) % 360f,
        });
    }

    public void Draw(Texture2D softDisc, Action<Vector2, string, Color> drawLabel)
    {
        Color saved = GUI.color;
        float spin = Time.unscaledTime * SpinDegreesPerSecond;

        for (int n = 0; n < _icons.Count; n++)
        {
            Icon icon = _icons[n];

            // A soft glow behind it, so it reads against the stars.
            GUI.color = new Color(icon.Colour.r, icon.Colour.g, icon.Colour.b, 0.18f);
            float g = icon.Radius * 2.2f;
            GUI.DrawTexture(new Rect(icon.Position.x - g, icon.Position.y - g, g * 2f, g * 2f), softDisc);

            Quaternion q = Quaternion.AngleAxis(spin + icon.Phase, new Vector3(0.3f, 1f, 0.2f).normalized) * Quaternion.Euler(20f, 0f, 0f);
            PlatonicSolid s = icon.Solid;

            var pts = new Vector2[s.Vertices.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                Vector3 v = q * new Vector3((float)s.Vertices[i].X, (float)s.Vertices[i].Y, (float)s.Vertices[i].Z);
                pts[i] = icon.Position + new Vector2(v.x, -v.y) * icon.Radius;
            }

            var facing = new bool[s.FaceNormals.Length];
            for (int f = 0; f < facing.Length; f++)
            {
                Vector3 fn = q * new Vector3((float)s.FaceNormals[f].X, (float)s.FaceNormals[f].Y, (float)s.FaceNormals[f].Z);
                facing[f] = fn.z > 0f;   // the viewer is on the +z side
            }

            // Far edges first and dim, near edges on top.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int e = 0; e < s.EdgeCount; e++)
                {
                    bool near = false;
                    foreach (int f in s.EdgeFaces[e]) if (facing[f]) { near = true; break; }
                    if (near != (pass == 1)) continue;
                    Color c = icon.Colour;
                    c.a = near ? 1f : 0.3f;
                    DrawLine(pts[s.Edges[e, 0]], pts[s.Edges[e, 1]], LineThickness, c);
                }
            }

            if (icon.Radius >= 30f && icon.Label != null && drawLabel != null)
                drawLabel(new Vector2(icon.Position.x, icon.Position.y + icon.Radius + 16f), icon.Label, icon.Colour);
        }
        GUI.color = saved;
    }

    private static void DrawLine(Vector2 a, Vector2 b, float thickness, Color colour)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.5f) return;
        Matrix4x4 saved = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
        GUI.color = colour;
        GUI.DrawTexture(new Rect(a.x, a.y - thickness * 0.5f, len, thickness), Texture2D.whiteTexture);
        GUI.matrix = saved;
    }
}
