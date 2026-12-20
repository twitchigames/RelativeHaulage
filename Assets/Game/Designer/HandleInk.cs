using System.Collections.Generic;
using UnityEngine;

/// <summary>Draws smooth lines and shapes over the design, for the handles of a part. Only while OnGUI repaints, in the sizes of the panels.</summary>
public static class HandleInk
{
    public static readonly Color Calm = new Color(0.42f, 0.78f, 1f), Off = new Color(0.5f, 0.55f, 0.6f, 0.6f), Shade = new Color(0f, 0f, 0f, 0.55f);
    /// <summary>Red for X, green for Y and blue for Z.</summary>
    public static readonly Color[] Axes = { new Color(1f, 0.33f, 0.28f), new Color(0.45f, 0.9f, 0.3f), new Color(0.35f, 0.6f, 1f) };
    private const float Soft = 1f;   // how wide the edge of a line fades out

    private static Material _ink;
    private static GUIStyle _text;

    private static void Begin(int mode)
    {
        if (_ink == null)
        {
            _ink = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            _ink.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _ink.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _ink.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            _ink.SetInt("_ZWrite", 0);
            _ink.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        }
        _ink.SetPass(0);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0f, Screen.width / DesignView.Scale, Screen.height / DesignView.Scale, 0f);
        GL.Begin(mode);
    }

    private static void End() { GL.End(); GL.PopMatrix(); }

    private static void Point(Vector2 at, Color colour, float strength)
    {
        colour.a *= strength;
        GL.Color(colour);
        GL.Vertex3(at.x, at.y, 0f);
    }

    public static void Line(Vector2 from, Vector2 to, float thick, Color colour) { Path(new[] { from, to }, thick, i => colour); }

    /// <summary>A line through places, with a colour for every piece.</summary>
    public static void Path(IReadOnlyList<Vector2> places, float thick, System.Func<int, Color> colourOf)
    {
        Begin(GL.QUADS);
        for (int i = 0; i + 1 < places.Count; i++)
        {
            Vector2 a = places[i], b = places[i + 1], along = (b - a).normalized, side = new Vector2(-along.y, along.x);
            Color colour = colourOf(i);
            float half = thick * 0.5f;
            Band(a, b, side * -(half + Soft), side * -half, 0f, 1f, colour);
            Band(a, b, side * -half, side * half, 1f, 1f, colour);
            Band(a, b, side * half, side * (half + Soft), 1f, 0f, colour);
        }
        End();
    }

    private static void Band(Vector2 a, Vector2 b, Vector2 near, Vector2 far, float nearStrength, float farStrength, Color colour)
    {
        Point(a + near, colour, nearStrength);
        Point(b + near, colour, nearStrength);
        Point(b + far, colour, farStrength);
        Point(a + far, colour, farStrength);
    }

    public static void Triangle(Vector2 a, Vector2 b, Vector2 c, Color colour)
    {
        Begin(GL.TRIANGLES);
        Point(a, colour, 1f);
        Point(b, colour, 1f);
        Point(c, colour, 1f);
        End();
    }

    /// <summary>White or coloured text with a dark copy under it, so that it can be read on any background.</summary>
    public static void Text(string text, Vector2 centre, Color colour)
    {
        if (_text == null) _text = new GUIStyle { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
        Color before = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(centre.x - 98.5f, centre.y - 18.5f, 200f, 40f), text, _text);
        GUI.color = colour;
        GUI.Label(new Rect(centre.x - 100f, centre.y - 20f, 200f, 40f), text, _text);
        GUI.color = before;
    }
}
