using UnityEngine;

/// <summary>
/// The fonts of the cockpit panels. The asset lies in Resources, so that a built game has them too: the panels are made while
/// the game runs, and nobody can drag a font onto them.
/// </summary>
public sealed class HudFonts : ScriptableObject
{
    public const string ResourceName = "HudFonts";

    [Tooltip("Title: Orbitron Regular, for the panel titles.")]
    public Font title;
    [Tooltip("Title Bold: Orbitron Bold.")]
    public Font titleBold;
    [Tooltip("Mono: Share Tech Mono, for the numbers.")]
    public Font mono;
}
