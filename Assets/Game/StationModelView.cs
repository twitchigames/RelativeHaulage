using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// Puts the real 3D model of a station in the scene where the ship sees it, instead of the wireframe icon. SkyView works out
/// where each station is and asks here whether to show its model. A model is loaded the first time it is wanted and put away
/// when the ship has been away from it for a while.
///
/// The model sits camera-relative and scaled down. Everything, its distance and its size, is multiplied by RenderScale, which
/// looks the same from the ship but keeps the depth range small enough for the camera. The sky is drawn into the main-view
/// window, which is smaller than the screen, so the model is put on the ray through the very pixel where the sky puts the
/// station, and the camera's field of view is set to give the sky's pixels per unit of angle. The model is not given any
/// relativistic effects, which is why it only shows when the ship is slow. Stars and icons are still drawn over the top of it.
/// </summary>
public sealed class StationModelView
{
    private sealed class Entry
    {
        public bool Loading;
        public bool Failed;
        public bool Showing;
        public LoadedStationModel Loaded;
        public float FitScale = 1f;
        public float LastWanted;
    }

    // Settings, from SkyView's inspector.
    public float RangeKm = 50000f;
    public float MaxSpeedMetresPerSecond = 10000f;
    public float StationSizeKm = 100f;
    public float RenderScale = 0.001f;
    public float SpinDegreesPerSecond = 2f;
    public float[] SwitchHeights = { 0.35f, 0.12f };
    public float KeepSeconds = 20f;

    private readonly ShipController _ship;
    private readonly StationModelCatalogue _catalogue;
    private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();
    private readonly Transform _root;
    private readonly Camera _camera;
    private bool _lightChecked;

    public StationModelView(ShipController ship)
    {
        _ship = ship;
        _catalogue = StationModelCatalogue.LoadFolder(Application.streamingAssetsPath);
        _root = new GameObject("Station models").transform;
        _camera = Camera.main;
    }

    /// <summary>
    /// Call once a frame before asking about any station: puts every model out of sight and frees the ones not wanted for a
    /// while. focalPixels is the sky's focal length in pixels, the number that turns a tangent of angle into pixels.
    /// </summary>
    public void BeginFrame(float focalPixels)
    {
        if (!_lightChecked)
        {
            _lightChecked = true;
            if (Object.FindAnyObjectByType<Light>() == null)
            {
                var lightObject = new GameObject("Station model light");
                lightObject.transform.SetParent(_root, false);
                lightObject.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
                lightObject.AddComponent<Light>().type = LightType.Directional;
            }
        }

        if (_camera != null)
        {
            // The full-screen camera gets the sky's pixels per unit of angle, so a model is as big as the icon's true size says.
            _camera.fieldOfView = 2f * Mathf.Atan(Screen.height / (2f * Mathf.Max(1f, focalPixels))) * Mathf.Rad2Deg;
            float far = Mathf.Max(100f, RangeKm * 1000f * RenderScale * 1.5f);
            _camera.farClipPlane = far;
            _camera.nearClipPlane = Mathf.Max(0.01f, far * 1e-5f);
        }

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
    /// Asks for a station's model. screenPosition is the screen pixel (from the top left, as the GUI has it) where the sky puts
    /// the station, and distanceMetres is how far away it looks. Returns true if the model is on screen, so the caller can
    /// leave out the icon.
    /// </summary>
    public bool TryShow(int station, Vector2 screenPosition, double distanceMetres)
    {
        if (_camera == null || distanceMetres <= 0.0) return false;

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

        // On the ray through the pixel where the sky draws the station. Screen y counts from the bottom, the GUI's from the top.
        Ray ray = _camera.ScreenPointToRay(new Vector3(screenPosition.x, Screen.height - screenPosition.y, 0f));
        float placed = (float)(distanceMetres * RenderScale);

        Transform t = e.Loaded.Root.transform;
        t.position = _camera.transform.position + ray.direction * placed;   // the ray starts on the near plane, so measure from the camera itself
        t.localScale = Vector3.one * (e.FitScale * RenderScale);
        t.Rotate(Vector3.up, SpinDegreesPerSecond * Time.deltaTime, Space.Self);
        e.Loaded.Root.SetActive(true);
        e.Showing = true;
        return true;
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
