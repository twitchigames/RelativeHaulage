using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using RelativisticTrader.Core;

/// <summary>
/// Puts the real 3D model of a station in the scene where the ship sees it, instead of the wireframe icon. SkyView works out
/// where each station is and asks here whether to show its model. A model is loaded the first time it is wanted and put away
/// when the ship has been away from it for a while.
///
/// The models are drawn by a camera of their own into a picture the size of the main-view window, with the same field of
/// view as the sky, so they sit exactly where the sky puts the station and the window clips them. SkyView draws that picture
/// after the stars and before the icons and the HUD. The model sits camera-relative and scaled down: its distance and its
/// size are both multiplied by RenderScale, which looks the same from the ship but keeps the camera's depth range small.
/// The model is not given any relativistic effects, which is why it only shows when the ship is slow.
/// </summary>
public sealed class StationModelView : IPadSource
{
    private sealed class Entry
    {
        public bool Loading;
        public bool Failed;
        public bool Showing;
        public LoadedStationModel Loaded;
        public float FitScale = 1f;
        public Vector3 LocalCentre;     // the middle of the model's bounds, in the model's own units, so it can be put on the station
        public float RadiusMetres;      // half the model's bounding diagonal once fitted, in real metres
        public float LastWanted;
        public Vector3 LightLocal = new Vector3(0.3f, -0.5f, -0.8f);   // which way the star's light runs, in the model's own axes
    }

    // Settings, from SkyView's inspector.
    public float RangeKm = 50000f;
    public float MaxSpeedMetresPerSecond = 10000f;
    public float StationSizeKm = 100f;
    public float RenderScale = 0.001f;
    public float[] SwitchHeights = { 0.35f, 0.12f };
    public float KeepSeconds = 20f;

    private readonly ShipController _ship;
    private readonly StationModelCatalogue _catalogue;
    private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();
    // The layer the models are on. Only the model camera draws it, and the main camera leaves it out.
    private const int ModelLayer = 30;

    private readonly Transform _root;
    private readonly Camera _camera;
    private RenderTexture _texture;
    private readonly Light _light;   // the star's light on the models; on only while the model camera draws
    private readonly List<Light> _muted = new List<Light>();
    private bool _anyShowing;
    private float _near, _far;   // the clip planes the models on show this frame need
    private Quaternion _attitude = Quaternion.identity;   // how the galaxy's axes sit in the camera's view this frame

    public StationModelView(ShipController ship)
    {
        _ship = ship;
        _catalogue = StationModelCatalogue.LoadFolder(Application.streamingAssetsPath);
        _root = new GameObject("Station models").transform;

        var cameraObject = new GameObject("Station model camera");
        cameraObject.transform.SetParent(_root, false);
        _camera = cameraObject.AddComponent<Camera>();
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = new Color(0f, 0f, 0f, 0f);   // clear, so the stars show round the model
        _camera.cullingMask = 1 << ModelLayer;
        _camera.allowHDR = false;
        _camera.depth = -50f;
        _camera.enabled = false;
        if (Camera.main != null) Camera.main.cullingMask &= ~(1 << ModelLayer);

        // The models have a light of their own, standing in for the star the station orbits. While the model camera draws, every
        // other light in the scene is switched off, so nothing fixed to the world can light a model from a different side as
        // the ship turns; and this one is off for every other camera.
        var lightObject = new GameObject("Station model light");
        lightObject.transform.SetParent(_root, false);
        _light = lightObject.AddComponent<Light>();
        _light.type = LightType.Directional;
        _light.shadows = LightShadows.Soft;
        _light.enabled = false;
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        RenderPipelineManager.endCameraRendering += OnEndCamera;
    }

    private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
    {
        bool ours = camera == _camera;
        _light.enabled = ours;
        if (!ours) return;
        _muted.Clear();
        foreach (Light other in Object.FindObjectsByType<Light>())
            if (other != _light && other.enabled) { other.enabled = false; _muted.Add(other); }
    }

    private void OnEndCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera != _camera) return;
        foreach (Light other in _muted) if (other != null) other.enabled = true;
        _muted.Clear();
        _light.enabled = false;
    }

    /// <summary>Frees the picture the models are drawn into.</summary>
    public void Dispose()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        RenderPipelineManager.endCameraRendering -= OnEndCamera;
        _camera.targetTexture = null;
        if (_texture != null) { _texture.Release(); Object.Destroy(_texture); _texture = null; }
        foreach (KeyValuePair<int, Entry> pair in _entries)
            if (pair.Value.Loaded != null) pair.Value.Loaded.Dispose();
        _entries.Clear();
        if (_root != null) Object.Destroy(_root.gameObject);
    }

    /// <summary>Draws the models, if any are on show, over the whole of the window, which is width by height pixels.</summary>
    public void Draw(float width, float height)
    {
        if (!_anyShowing || _texture == null) return;
        Color saved = GUI.color;
        GUI.color = Color.white;   // the stars before it left the GUI tinted
        GUI.DrawTexture(new Rect(0f, 0f, width, height), _texture, ScaleMode.StretchToFill, true);
        GUI.color = saved;
    }

    /// <summary>
    /// Call once a frame before asking about any station: puts every model out of sight and frees the ones not wanted for a
    /// while. width and height are the main-view window's size in pixels, and verticalFovDegrees is the sky's field of view.
    /// The ship's attitude is how the models are turned: a station keeps one orientation in the galaxy, so when the ship
    /// pitches or yaws it is seen from another side of the view, not turned to face the ship.
    /// </summary>
    public void BeginFrame(float width, float height, float verticalFovDegrees, ShipState ship, bool rearView)
    {
        _attitude = Attitude(ship, rearView);
        // A picture the size of the window, so the models are drawn at the sky's own scale and the window clips them.
        int w = Mathf.Max(16, Mathf.RoundToInt(width)), h = Mathf.Max(16, Mathf.RoundToInt(height));
        if (_texture == null || _texture.width != w || _texture.height != h)
        {
            _camera.targetTexture = null;
            if (_texture != null) { _texture.Release(); Object.Destroy(_texture); }
            _texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            _texture.antiAliasing = 4;
            _texture.Create();
            _camera.targetTexture = _texture;
        }
        _camera.fieldOfView = verticalFovDegrees;
        float far = Mathf.Max(100f, RangeKm * 1000f * RenderScale * 1.5f);
        _camera.farClipPlane = far;
        _camera.nearClipPlane = Mathf.Max(0.01f, far * 1e-5f);
        _camera.enabled = false;   // switched on again by the first station that shows
        _anyShowing = false;
        _near = float.MaxValue;
        _far = 0f;

        List<int> drop = null;
        foreach (KeyValuePair<int, Entry> pair in _entries)
        {
            Entry e = pair.Value;
            if (e.Loaded != null && e.Loaded.Root != null) e.Loaded.Root.SetActive(false);
            if (!e.Loading && Time.time - e.LastWanted > KeepSeconds)
            {
                if (drop == null) drop = new List<int>();
                drop.Add(pair.Key);
            }
        }
        if (drop != null)
            foreach (int key in drop)
            {
                if (_entries[key].Loaded != null) _entries[key].Loaded.Dispose();
                _entries.Remove(key);
            }
    }

    /// <summary>
    /// The landing pads of a station whose model is loaded, as the galaxy's axes see them, in metres from the station's middle.
    /// A pad is a node called SOCKET_pad_N in the model. Its up is the node's own z axis, turned if need be to point the same
    /// way as the model's up, because the file's handedness may have flipped it. A station that keeps one orientation in the
    /// galaxy, so the pads do not move with the ship. False if the model is not loaded or has no pads.
    /// </summary>
    public bool TryGetPads(int station, List<LandingPad> pads)
    {
        pads.Clear();
        Entry e;
        if (!_entries.TryGetValue(station, out e) || e.Loaded == null || e.Loaded.Root == null) return false;
        Transform root = e.Loaded.Root.transform;
        foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
        {
            if (!node.name.StartsWith("SOCKET_pad")) continue;
            Vector3 local = (root.InverseTransformPoint(node.position) - e.LocalCentre) * e.FitScale;
            Vector3 up = root.InverseTransformDirection(node.forward).normalized;
            if (up.y < 0f) up = -up;
            // Model axes to the galaxy's: x is x, the model's y is the galaxy's z, and the model's z is the galaxy's minus y.
            pads.Add(new LandingPad(new Vec3(local.x, -local.z, local.y), new Vec3(up.x, -up.z, up.y)));
        }
        return pads.Count > 0;
    }

    /// <summary>
    /// Asks for a station's model. dir is where the ship sees the station, in the ship's own axes (the way the sky has them,
    /// with the view along minus z), and distanceMetres is how far away it looks. Returns true if the model is on show, so
    /// the caller can leave out the icon.
    /// </summary>
    public bool TryShow(int station, Vec3 dir, double distanceMetres, bool rearView)
    {
        if (distanceMetres <= 0.0) return false;

        Entry e;
        if (!_entries.TryGetValue(station, out e))
        {
            if (distanceMetres > RangeKm * 1000.0) return false;
            e = new Entry { LastWanted = Time.time };
            _entries[station] = e;
        }

        // Inside the range and slow enough. Once showing it holds on a little past the limits, so it does not flicker at the edge.
        double speed = _ship.StationRelativeSpeed(station);
        double range = RangeKm * 1000.0, slow = MaxSpeedMetresPerSecond;
        if (e.Showing) { range *= 1.1; slow *= 1.2; }
        bool wanted = distanceMetres <= range && speed <= slow;
        if (!wanted) { e.Showing = false; return false; }

        e.LastWanted = Time.time;
        if (e.Failed) return false;
        if (e.Loaded == null)
        {
            if (!e.Loading) Load(station, e);
            return false;   // the icon stays until the model has arrived
        }

        double dx = dir.X, dy = dir.Y, dz = dir.Z;
        if (rearView) { dx = -dx; dz = -dz; }
        var view = new Vector3((float)dx, (float)dy, (float)-dz).normalized;   // the ship looks along -z, and Unity along +z
        float placed = (float)(distanceMetres * RenderScale);
        float radius = e.RadiusMetres * RenderScale;

        // Wholly behind the ship: nothing to draw. A station is big, so its middle can be behind while the ship is inside it.
        if (placed * view.z + radius <= 0f) { e.Showing = false; return false; }

        // The model's middle goes on the station, and it turns about its middle.
        float scale = e.FitScale * RenderScale;
        Quaternion turn = _camera.transform.rotation * _attitude;
        Transform t = e.Loaded.Root.transform;
        t.localScale = Vector3.one * scale;
        t.rotation = turn;
        t.position = _camera.transform.TransformPoint(view * placed) - turn * (e.LocalCentre * scale);

        // The light runs from the star the station orbits, so the shadows fall away from it and stay where they are on the
        // station however the ship turns. It follows the station's orientation.
        _light.transform.rotation = _camera.transform.rotation * _attitude * Quaternion.LookRotation(e.LightLocal);

        // Clip planes to fit what is on show: out in space the model is far away and all of it is far, but inside it the
        // walls are a few metres off. Fitting them keeps the depth buffer fine enough to tell near surfaces apart.
        const float closest = 0.002f;   // 2 metres at the default render scale
        float nearNeeded = placed <= radius ? closest : Mathf.Max(closest, (placed - radius) * 0.5f);
        _near = Mathf.Min(_near, nearNeeded);
        _far = Mathf.Max(_far, (placed + radius) * 1.05f);
        _camera.nearClipPlane = _near;
        _camera.farClipPlane = Mathf.Max(_far, _near * 10f);
        e.Loaded.Root.SetActive(true);
        e.Showing = true;
        _anyShowing = true;
        _camera.enabled = true;
        return true;
    }

    /// <summary>
    /// The galaxy's axes as the ship sees them, as a turn for a model. The model's up is the galaxy's z axis. The ship's own axes
    /// are in the galaxy's coordinates, so where a galaxy axis lands in the ship is the dot product with each of them. The ship
    /// is right-handed and looks down minus z, Unity is left-handed and looks down plus z, so z is flipped on the way across.
    /// </summary>
    private static Quaternion Attitude(ShipState ship, bool rearView)
    {
        if (ship == null) return Quaternion.identity;
        Vec3 e0 = ship.Axis(0).Space, e1 = ship.Axis(1).Space, e2 = ship.Axis(2).Space;
        Vector3 x = GalaxyAxis(e0, e1, e2, 0), y = GalaxyAxis(e0, e1, e2, 1), z = GalaxyAxis(e0, e1, e2, 2);
        Quaternion q = Quaternion.LookRotation(-y, z);   // the model's forward is the galaxy's minus y, and its up the galaxy's z
        return rearView ? Quaternion.Euler(0f, 180f, 0f) * q : q;
    }

    private static double Component(Vec3 v, int k) { return k == 0 ? v.X : (k == 1 ? v.Y : v.Z); }

    private static Vector3 GalaxyAxis(Vec3 e0, Vec3 e1, Vec3 e2, int k)
    {
        float flip = k == 2 ? -1f : 1f;
        return new Vector3((float)Component(e0, k) * flip, (float)Component(e1, k) * flip, -(float)Component(e2, k) * flip);
    }

    private static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
    }

    private async void Load(int station, Entry entry)
    {
        entry.Loading = true;
        try
        {
            Station st = _ship.Stations[station];
            string kind = st.Shipyard ? "shipyard" : Market.EconomyDefOf(station).Id;
            int founder = _ship.Ownership != null ? _ship.Ownership.FoundingFaction(station) : -1;
            string folder = founder >= 0 && _ship.Factions != null && !string.IsNullOrEmpty(_ship.Factions[founder].HomeStar) ? _ship.Factions[founder].HomeStar : null;

            StationModel model;
            if (!_catalogue.TryResolve(folder, kind, founder >= 0 ? founder : 0, out model)) { entry.Failed = true; return; }

            LoadedStationModel loaded = await StationModelLoader.Load(model, st.Name, _root, SwitchHeights);
            if (loaded == null) { entry.Failed = true; return; }
            if (!_entries.ContainsKey(station) || _entries[station] != entry) { loaded.Dispose(); return; }   // it was dropped while loading

            // Measured at the origin, where floats are exact, on the model's own layer so no other camera can catch it
            // in the moment it is there. It goes back out of sight before any camera draws.
            // The star's light runs along the station's offset from its star. The model's own axes are the galaxy's with
            // up as z and forward as minus y (see Attitude), so x stays, y becomes z, and z becomes minus y.
            Vec3 o = st.Offset;
            Vector3 toward = new Vector3((float)o.X, (float)o.Z, -(float)o.Y);
            if (toward.sqrMagnitude > 0f) entry.LightLocal = toward.normalized;

            SetLayer(loaded.Root.transform, ModelLayer);
            Vector3 parked = loaded.Root.transform.position;
            loaded.Root.transform.position = Vector3.zero;
            float longest = 0f;
            bool any = false;
            Bounds bounds = new Bounds();
            foreach (Renderer r in loaded.Group.GetLODs()[0].renderers)
            {
                if (r == null) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            if (any) longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            entry.FitScale = longest > 0f ? StationSizeKm * 1000f / longest : 1f;
            entry.LocalCentre = any ? bounds.center : Vector3.zero;
            entry.RadiusMetres = any ? 0.5f * bounds.size.magnitude * entry.FitScale : StationSizeKm * 500f;
            loaded.Root.transform.position = parked;
            loaded.Root.SetActive(false);
            entry.Loaded = loaded;
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("Station model for station " + station + " failed: " + ex.Message);
            entry.Failed = true;
        }
        finally { entry.Loading = false; }
    }
}
