using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// Makes a small picture of every kind of part, with the same shapes and materials as in the design. One is made each frame, so
/// that the designer does not have to wait for all of them.
/// </summary>
public sealed class PartPictures : IDisposable
{
    /// <summary>Only the parts that sit for their picture are on this layer. No other camera may show it.</summary>
    public const int Layer = 29;   // not 30, which the station models have in flight

    private const int Pixels = 160, Smoothing = 4;
    private const float ViewAngle = 20f, Margin = 1.06f;
    private static readonly Color Background = HudStyle.Track;
    private static readonly Quaternion FromFront = Quaternion.Euler(24f, 145f, 0f), FromBehind = Quaternion.Euler(24f, 35f, 0f);

    // Details are made to stand on a wall, with their foot to the back. Here they stand on the ground.
    private static readonly DesignPlacement Standing = DesignPlacement.Facing(Vec3.Zero, new Vec3(0, 1, 0), new Vec3(0, 0, -1));

    private readonly DesignerMaterials _materials;
    private readonly Camera _camera;
    private readonly Dictionary<string, RenderTexture> _made = new Dictionary<string, RenderTexture>();
    private readonly PaintBook _unpainted = new PaintBook();

    public PartPictures(DesignerMaterials materials)
    {
        _materials = materials;
        _camera = new GameObject("Part pictures camera").AddComponent<Camera>();
        _camera.enabled = false;   // it is only used by hand
        _camera.cullingMask = 1 << Layer;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = Background;
        _camera.fieldOfView = ViewAngle;
        _camera.allowHDR = false;
    }

    /// <summary>Whether a picture was made this frame, so that more may follow.</summary>
    public bool IsBusy { get; private set; }

    /// <summary>The picture of a kind of part, or null if it is not made yet.</summary>
    public Texture Of(string type)
    {
        RenderTexture picture;
        return _made.TryGetValue(type, out picture) && picture.IsCreated() ? picture : null;
    }

    /// <summary>
    /// Call once a frame. It makes the first picture of every section, which stands for the section, and all of the
    /// section that is open.
    /// </summary>
    public void MakeNext(string section)
    {
        PartType next = PartGroups.All.Select(group => PartsLibrary.All.First(type => type.Group == group)).Concat(PartsLibrary.All.Where(type => type.Group == section)).FirstOrDefault(type => Of(type.Id) == null);
        IsBusy = next != null;
        if (next == null) return;
        RenderTexture old;
        if (_made.TryGetValue(next.Id, out old)) UnityEngine.Object.Destroy(old);   // the graphics card has lost it
        _made[next.Id] = Make(next);
    }

    private RenderTexture Make(PartType type)
    {
        Dictionary<string, double> options = type.Complete(null);
        PartShape shape = type.Shape(options, 0);
        var part = new PlacedPart(new DesignPart("picture", type.Id, options, null), shape, type.IsDetail ? Standing : DesignPlacement.Identity, shape.Faces, 1);
        double size = shape.Reach * 4.0;   // small parts get as much detail as large ones
        List<PaintedLayer> layers = PaintedMesh.Build(DesignSurface.Of(new[] { part }).Faces, _unpainted, size, true);
        var mesh = new Mesh();
        DesignMesh.Fill(mesh, layers);
        var model = new GameObject("Part picture") { layer = Layer };
        model.AddComponent<MeshFilter>().sharedMesh = mesh;
        model.AddComponent<MeshRenderer>().sharedMaterials = layers.Select(layer => _materials.Get(layer.Style, layer.Colour)).ToArray();
        Frame(mesh, BlowsBackward(type, shape) ? FromBehind : FromFront);
        RenderTexture sharp = RenderTexture.GetTemporary(Pixels, Pixels, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, Smoothing);
        _camera.targetTexture = sharp;
        _camera.Render();
        _camera.targetTexture = null;
        var picture = new RenderTexture(Pixels, Pixels, 0) { name = type.Id };   // a copy without depth and smoothing takes far less memory
        Graphics.Blit(sharp, picture);
        RenderTexture.ReleaseTemporary(sharp);
        UnityEngine.Object.DestroyImmediate(model);   // at once, or it would be in the next picture too
        UnityEngine.Object.Destroy(mesh);
        return picture;
    }

    /// <summary>Whether this is an engine with its jet at the back, which is what there is to see of it. A sail and a scoop work at the front.</summary>
    private static bool BlowsBackward(PartType type, PartShape shape) { return type.Group == PartGroups.Engines && (shape.Socket("front") != null || type.Keeps == PartKeeps.Forward); }

    /// <summary>Moves the camera so that the part just fills the picture.</summary>
    private void Frame(Mesh mesh, Quaternion look)
    {
        Quaternion back = Quaternion.Inverse(look);
        Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
        foreach (Vector3 corner in mesh.vertices)
        {
            Vector3 seen = back * corner;
            low = Vector3.Min(low, seen);
            high = Vector3.Max(high, seen);
        }
        float half = Mathf.Max(high.x - low.x, high.y - low.y) * 0.5f * Margin, distance = half / Mathf.Tan(ViewAngle * 0.5f * Mathf.Deg2Rad) + (high.z - low.z) * 0.5f;
        _camera.transform.SetPositionAndRotation(look * ((low + high) * 0.5f + Vector3.back * distance), look);
        _camera.nearClipPlane = distance * 0.01f;
        _camera.farClipPlane = distance * 3f;
    }

    public void Dispose()
    {
        foreach (RenderTexture picture in _made.Values) UnityEngine.Object.Destroy(picture);
        _made.Clear();
        if (_camera != null) UnityEngine.Object.Destroy(_camera.gameObject);
    }
}
