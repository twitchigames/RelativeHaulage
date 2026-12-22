using UnityEngine;

/// <summary>The small drawings on the tools of the Build page. They look like the handles they stand for.</summary>
public static class DesignerIcons
{
    private static readonly Color Ink = HudStyle.Bright;

    public static void Size(HandleInk ink, Rect box)
    {
        const float Half = 7f, Thick = 4.5f;
        Vector2 minus = box.center - new Vector2(11f, 0f), plus = box.center + new Vector2(11f, 0f);
        ink.Line(minus - new Vector2(Half, 0f), minus + new Vector2(Half, 0f), Thick, HandleInk.Calm);
        ink.Line(plus - new Vector2(Half, 0f), plus + new Vector2(Half, 0f), Thick, HandleInk.Calm);
        ink.Line(plus - new Vector2(0f, Half), plus + new Vector2(0f, Half), Thick, HandleInk.Calm);
    }

    public static void Move(HandleInk ink, Rect box)
    {
        Vector2 from = box.center + new Vector2(-4f, 5f);
        Vector2[] ends = { new Vector2(17f, 6f), new Vector2(0f, -19f), new Vector2(-12f, 11f) };
        for (int i = 0; i < ends.Length; i++)
        {
            Vector2 along = ends[i].normalized, across = new Vector2(-along.y, along.x), to = from + ends[i] - along * 5f;
            ink.Line(from, to, 2.5f, HandleInk.Axes[i]);
            ink.Triangle(to + along * 8f, to + across * 5f, to - across * 5f, HandleInk.Axes[i]);
        }
    }

    public static void Turn(HandleInk ink, Rect box)
    {
        const float Round = 17f, Flat = 6f;
        Ring(ink, box.center, Round, Flat, 0f, HandleInk.Axes[1]);
        Ring(ink, box.center, Flat, Round, 15f, HandleInk.Axes[0]);
        Ring(ink, box.center, Round, Round, 0f, HandleInk.Axes[2]);
    }

    private static void Ring(HandleInk ink, Vector2 centre, float wide, float high, float degrees, Color colour)
    {
        const int Pieces = 36;
        var places = new Vector2[Pieces + 1];
        for (int i = 0; i <= Pieces; i++)
        {
            float angle = 2f * Mathf.PI * i / Pieces;
            places[i] = centre + (Vector2)(Quaternion.Euler(0f, 0f, degrees) * new Vector3(Mathf.Cos(angle) * wide, Mathf.Sin(angle) * high, 0f));
        }
        ink.Path(places, 2f, colour);
    }

    /// <summary>An empty plate with a line through it.</summary>
    public static void Clear(HandleInk ink, Vector2 centre)
    {
        const float Size = 26f, Thick = 2f;
        var corners = new Vector2[7];
        for (int i = 0; i < corners.Length; i++) corners[i] = centre + Size * new Vector2(Mathf.Sin(i * Mathf.PI / 3f), Mathf.Cos(i * Mathf.PI / 3f));
        ink.Path(corners, Thick, Ink);
        ink.Line((corners[4] + corners[5]) * 0.5f, (corners[1] + corners[2]) * 0.5f, Thick, Ink);
    }

    /// <summary>A minus or a plus.</summary>
    public static void Sign(HandleInk ink, Vector2 centre, bool isPlus)
    {
        const float Half = 6f, Thick = 3f;
        ink.Line(centre - new Vector2(Half, 0f), centre + new Vector2(Half, 0f), Thick, Ink);
        if (isPlus) ink.Line(centre - new Vector2(0f, Half), centre + new Vector2(0f, Half), Thick, Ink);
    }

    /// <summary>Many of the same.</summary>
    public static void Fill(HandleInk ink, Rect box)
    {
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) ink.Square(box.center + new Vector2(x, y) * 12f, 4f, Ink);
    }

    /// <summary>Something that stands on a slope.</summary>
    public static void OnSurface(HandleInk ink, Rect box)
    {
        Vector2 left = box.center + new Vector2(-17f, 13f), right = box.center + new Vector2(17f, 3f), along = (right - left).normalized, up = new Vector2(along.y, -along.x), foot = (left + right) * 0.5f;
        ink.Line(left, right, 3f, Ink);
        ink.Line(foot, foot + up * 17f, 8f, HandleInk.Calm);
    }

    /// <summary>A dot in the middle of a plate.</summary>
    public static void ToMiddle(HandleInk ink, Rect box)
    {
        const float Half = 14f;
        Vector2 c = box.center;
        ink.Path(new[] { c + new Vector2(-Half, -Half), c + new Vector2(Half, -Half), c + new Vector2(Half, Half), c + new Vector2(-Half, Half), c + new Vector2(-Half, -Half) }, 2.5f, Ink);
        ink.Square(c, 4.5f, HandleInk.Calm);
    }

    /// <summary>A square divided into so many by so many tiles.</summary>
    public static void Tiles(HandleInk ink, Rect box, int inARow)
    {
        const float Across = 28f;
        float tile = Across / inARow;
        for (int x = 0; x < inARow; x++) for (int y = 0; y < inARow; y++)
            ink.Square(box.center + new Vector2(x - (inARow - 1) * 0.5f, y - (inARow - 1) * 0.5f) * tile, tile * 0.5f - 1.5f, Ink);
    }
}
