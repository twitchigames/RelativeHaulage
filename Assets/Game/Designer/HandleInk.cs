using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Draws the lines and shapes of the icons and of the handles round a part, in the sizes of the panels.</summary>
public readonly struct HandleInk
{
    public static readonly Color Calm = HudStyle.Bright, Off = HudStyle.Rim, Shade = new Color(0f, 0f, 0f, 0.55f);
    /// <summary>Red for X, green for Y and blue for Z.</summary>
    public static readonly Color[] Axes = { new Color(1f, 0.33f, 0.28f), new Color(0.45f, 0.9f, 0.3f), new Color(0.35f, 0.6f, 1f) };

    private readonly Painter2D _painter;
    private readonly Vector2 _origin;

    /// <param name="origin">Where the element that is drawn on starts, so that places can be given on the whole screen.</param>
    public HandleInk(Painter2D painter, Vector2 origin) { _painter = painter; _origin = origin; }

    public void Line(Vector2 from, Vector2 to, float thick, Color colour) { Begin(thick, colour); Move(from); To(to); _painter.Stroke(); }

    /// <summary>Separate lines, given as pairs of places.</summary>
    public void Lines(IReadOnlyList<Vector2> pairs, float thick, Color colour)
    {
        if (pairs.Count == 0) return;
        Begin(thick, colour);
        for (int i = 0; i + 1 < pairs.Count; i += 2) { Move(pairs[i]); To(pairs[i + 1]); }
        _painter.Stroke();
    }

    /// <summary>A line through places in one colour.</summary>
    public void Path(IReadOnlyList<Vector2> places, float thick, Color colour) { Path(places, thick, piece => colour); }

    /// <summary>A line through places, with a colour for every piece. Neighbours of the same colour are drawn as one.</summary>
    public void Path(IReadOnlyList<Vector2> places, float thick, Func<int, Color> colourOf)
    {
        for (int from = 0, to; from + 1 < places.Count; from = to)
        {
            Color colour = colourOf(from);
            for (to = from + 1; to + 1 < places.Count && colourOf(to) == colour; to++) { }
            if (colour.a <= 0f) continue;
            Begin(thick, colour);
            Move(places[from]);
            for (int i = from + 1; i <= to; i++) To(places[i]);
            _painter.Stroke();
        }
    }

    public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color colour) { Fill(colour, a, b, c); }

    public void Square(Vector2 centre, float half, Color colour)
    {
        Fill(colour, centre + new Vector2(-half, -half), centre + new Vector2(half, -half), centre + new Vector2(half, half), centre + new Vector2(-half, half));
    }

    private void Fill(Color colour, params Vector2[] corners)
    {
        _painter.fillColor = colour;
        _painter.BeginPath();
        Move(corners[0]);
        for (int i = 1; i < corners.Length; i++) To(corners[i]);
        _painter.ClosePath();
        _painter.Fill();
    }

    private void Begin(float thick, Color colour)
    {
        _painter.lineWidth = thick;
        _painter.strokeColor = colour;
        _painter.lineJoin = LineJoin.Round;
        _painter.BeginPath();
    }

    private void Move(Vector2 to) { _painter.MoveTo(to - _origin); }
    private void To(Vector2 to) { _painter.LineTo(to - _origin); }
}
