using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>A small drawing of every kind of tiling. Places in a drawing go from 0 to 1, to the right and down.</summary>
public static class TilingIcons
{
    private const float Third = 1f / 3f;
    private static readonly Color Ink = new Color(0.75f, 0.85f, 0.95f);

    /// <summary>Lines in pairs of places.</summary>
    private static readonly Dictionary<PartTiling, Vector2[]> Lines = new Dictionary<PartTiling, Vector2[]>
    {
        { PartTiling.Hexagons, Honeycomb() },
        { PartTiling.Squares, new[] { P(0, Third), P(1, Third), P(0, 2 * Third), P(1, 2 * Third), P(Third, 0), P(Third, 1), P(2 * Third, 0), P(2 * Third, 1) } },
        { PartTiling.Bricks, new[] { P(0, Third), P(1, Third), P(0, 2 * Third), P(1, 2 * Third), P(0.5f, 0), P(0.5f, Third), P(0.25f, Third), P(0.25f, 2 * Third), P(0.75f, Third), P(0.75f, 2 * Third), P(0.5f, 2 * Third), P(0.5f, 1) } },
        { PartTiling.Planks, new[] { P(0, 0.25f), P(1, 0.25f), P(0, 0.5f), P(1, 0.5f), P(0, 0.75f), P(1, 0.75f), P(0.7f, 0), P(0.7f, 0.25f), P(0.3f, 0.25f), P(0.3f, 0.5f), P(0.7f, 0.5f), P(0.7f, 0.75f), P(0.3f, 0.75f), P(0.3f, 1) } },
        { PartTiling.Bands, new[] { P(0, 0.25f), P(1, 0.25f), P(0, 0.5f), P(1, 0.5f), P(0, 0.75f), P(1, 0.75f) } },
        { PartTiling.Triangles, new[] { P(0, 0.5f), P(1, 0.5f), P(0, 0.5f), P(0.25f, 0), P(0.25f, 0), P(0.75f, 1), P(0.75f, 0), P(0.25f, 1), P(0.75f, 0), P(1, 0.5f), P(0, 0.5f), P(0.25f, 1), P(1, 0.5f), P(0.75f, 1) } },
        { PartTiling.Diamonds, new[] { P(0, 0.5f), P(0.5f, 0), P(0, 0.5f), P(0.5f, 1), P(0.5f, 0), P(1, 0.5f), P(0.5f, 1), P(1, 0.5f), P(0, 0), P(1, 1), P(1, 0), P(0, 1) } },
        { PartTiling.Scales, Scales() },
        { PartTiling.Smooth, new Vector2[0] }
    };

    private static Vector2 P(float x, float y) { return new Vector2(x, y); }

    private static Vector2[] Honeycomb()
    {
        const float Inner = 0.28f, Outer = 0.5f;
        var lines = new List<Vector2>();
        for (int i = 0; i < 6; i++)
        {
            Vector2 a = Round(i), b = Round(i + 1);
            lines.AddRange(new[] { P(0.5f, 0.5f) + a * Inner, P(0.5f, 0.5f) + b * Inner, P(0.5f, 0.5f) + a * Inner, P(0.5f, 0.5f) + a * Outer });
        }
        return lines.ToArray();
    }

    private static Vector2 Round(int sixth) { return new Vector2(Mathf.Sin(sixth * Mathf.PI / 3f), Mathf.Cos(sixth * Mathf.PI / 3f)); }

    private static Vector2[] Scales()
    {
        const int Pieces = 6;
        var lines = new List<Vector2>();
        foreach (Vector2 top in new[] { P(0.25f, 0), P(0.75f, 0), P(0.5f, Third), P(0.25f, 2 * Third), P(0.75f, 2 * Third) })
            for (int i = 0; i < Pieces; i++)
                foreach (int k in new[] { i, i + 1 }) lines.Add(top + new Vector2(-Mathf.Cos(k * Mathf.PI / Pieces) * 0.25f, Mathf.Sin(k * Mathf.PI / Pieces) * Third));
        return lines.ToArray();
    }

    public static void Draw(PartTiling tiling, Rect place)
    {
        const float Thin = 1.4f, Edge = 2f;
        Vector2[] lines = Lines[tiling];
        for (int i = 0; i + 1 < lines.Length; i += 2) HandleInk.Line(On(place, lines[i]), On(place, lines[i + 1]), Thin, Ink);
        HandleInk.Path(new[] { On(place, P(0, 0)), On(place, P(1, 0)), On(place, P(1, 1)), On(place, P(0, 1)), On(place, P(0, 0)) }, Edge, i => Ink);
    }

    private static Vector2 On(Rect place, Vector2 at) { return new Vector2(place.x + at.x * place.width, place.y + at.y * place.height); }
}
