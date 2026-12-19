using UnityEngine;

/// <summary>Moves a camera round a design: turn, slide and zoom.</summary>
public sealed class DesignerCamera
{
    private const float DegreesPerPixel = 0.3f, SteepestDegrees = 88f, ZoomPerStep = 0.15f;
    private const float ClosestShare = 0.02f, FurthestShare = 6f;    // of the size of the design
    private const float FitShare = 0.75f;                             // the corners of a design hardly ever reach the ball round it

    private readonly Camera _camera;
    private Vector3 _target;
    private float _yaw = 155f, _pitch = 18f, _distance = 10f, _size = 10f;

    public DesignerCamera(Camera camera) { _camera = camera; Place(); }

    /// <summary>Looks at all of a design.</summary>
    public void Fit(Bounds bounds)
    {
        SetSize(bounds);
        _target = bounds.center;
        float half = _camera.fieldOfView * 0.5f * Mathf.Deg2Rad, narrowest = Mathf.Min(half, Mathf.Atan(Mathf.Tan(half) * _camera.aspect));
        _distance = _size * 0.5f / Mathf.Sin(narrowest) * FitShare;
        Place();
    }

    /// <summary>Takes in that the design has grown or shrunk, without moving.</summary>
    public void SetSize(Bounds bounds) { _size = Mathf.Max(1f, bounds.size.magnitude); Place(); }

    /// <summary>Looks straight at a place.</summary>
    public void LookAt(Vector3 place, Vector3 facing, float width)
    {
        _target = place;
        _distance = Mathf.Max(width * 4f, _size * ClosestShare);
        _yaw = Mathf.Atan2(-facing.x, -facing.z) * Mathf.Rad2Deg;
        _pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(facing.y, -1f, 1f)) * Mathf.Rad2Deg, -SteepestDegrees, SteepestDegrees);
        Place();
    }

    public void Turn(Vector2 pixels)
    {
        _yaw += pixels.x * DegreesPerPixel;
        _pitch = Mathf.Clamp(_pitch - pixels.y * DegreesPerPixel, -SteepestDegrees, SteepestDegrees);
        Place();
    }

    /// <summary>Slides so that what is under the mouse stays under it.</summary>
    public void Slide(Vector2 pixels)
    {
        float metresPerPixel = 2f * _distance * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, _camera.pixelHeight);
        _target -= (_camera.transform.right * pixels.x + _camera.transform.up * pixels.y) * metresPerPixel;
        Place();
    }

    /// <summary>Moves along with something in the scene, so that it seems to stay where it is.</summary>
    public void Follow(Vector3 moved) { _target += moved; Place(); }

    public void Zoom(float steps)
    {
        _distance = Mathf.Clamp(_distance * Mathf.Exp(-steps * ZoomPerStep), _size * ClosestShare, _size * FurthestShare);
        Place();
    }

    private void Place()
    {
        Quaternion turn = Quaternion.Euler(_pitch, _yaw, 0f);
        _camera.transform.SetPositionAndRotation(_target - turn * Vector3.forward * _distance, turn);
        _camera.nearClipPlane = Mathf.Max(0.05f, _distance * 0.02f);
        _camera.farClipPlane = _distance + _size * 2f;
    }
}
