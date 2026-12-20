using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// Goes between the design and the panels: where a point of the design is on the panels, and what the mouse looks at. Places on
/// the panels are counted from the top left, for a screen that is 900 high.
/// </summary>
public sealed class DesignView
{
    public const float Height = 900f;

    private readonly Camera _camera;

    public DesignView(Camera camera) { _camera = camera; }

    public static float Scale { get { return Mathf.Max(0.1f, Screen.height / Height); } }

    /// <summary>
    /// Where the mouse is on the panels. The event of OnGUI is no use for a drag: while a button is down it leaves out small movements.
    /// </summary>
    public static Vector2 Mouse
    {
        get
        {
            Vector2 at = UnityEngine.InputSystem.Mouse.current != null ? UnityEngine.InputSystem.Mouse.current.position.ReadValue() : Vector2.zero;
            return new Vector2(at.x / Scale, Height - at.y / Scale);
        }
    }

    /// <summary>The place on the panels of a point in the design. Z is how far it is in front of the camera.</summary>
    public Vector3 ToPanel(Vec3 point)
    {
        Vector3 at = _camera.WorldToScreenPoint(DesignMesh.ToUnity(point));
        return new Vector3(at.x / Scale, Height - at.y / Scale, at.z);
    }

    /// <summary>What the player sees as up, in the axes of the design.</summary>
    public Vec3 Up { get { return DesignMesh.ToDesign(_camera.transform.up); } }

    /// <summary>The look from the eye through a place on the panels, in the axes of the design.</summary>
    public void LookThrough(Vector2 panel, out Vec3 eye, out Vec3 look)
    {
        Ray ray = _camera.ScreenPointToRay(new Vector3(panel.x * Scale, (Height - panel.y) * Scale, 0f));
        eye = DesignMesh.ToDesign(ray.origin);
        look = DesignMesh.ToDesign(ray.direction);
    }

    /// <summary>How many metres one unit on the panels is at the distance of a point.</summary>
    public double MetresPerUnit(Vec3 point)
    {
        float depth = _camera.WorldToScreenPoint(DesignMesh.ToUnity(point)).z;
        return 2f * depth * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / (_camera.pixelHeight / Scale);
    }
}
