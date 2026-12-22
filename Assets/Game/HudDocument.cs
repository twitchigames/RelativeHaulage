using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Makes the UI Toolkit documents that the cockpit and the designer draw their panels in.</summary>
public static class HudDocument
{
    /// <summary>Panel settings for a layout that is 900 high and scales with the height of the screen, the same as HudLayout does.</summary>
    public static PanelSettings MakeSettings()
    {
        PanelSettings settings = ScriptableObject.CreateInstance<PanelSettings>();
        settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        settings.referenceResolution = new Vector2Int(1600, 900);
        settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        settings.match = 1f;
        ThemeStyleSheet theme = Resources.Load<ThemeStyleSheet>("UnityThemes/UnityDefaultRuntimeTheme");
        // The panels draw themselves and need no theme, but Unity warns if none is set, so an empty one stands in.
        settings.themeStyleSheet = theme != null ? theme : ScriptableObject.CreateInstance<ThemeStyleSheet>();
        return settings;
    }

    public static void Place(VisualElement element, Rect place)
    {
        element.style.position = Position.Absolute;
        element.style.left = place.x;
        element.style.top = place.y;
        element.style.width = place.width;
        element.style.height = place.height;
    }
}
