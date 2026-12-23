using System.Threading.Tasks;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// A way to see the station models before the game uses them. Put it on an empty object in a scene, set the faction folder
/// and the kind of station, and press Play: the model that the game would use for that faction and kind appears in front of
/// the camera, turning slowly, with its level-of-detail group working. What it found, and any fallback it had to use, is
/// written to the console. The wireframe sky and icons are drawn over the top of it for now.
/// </summary>
public class StationModelPreview : MonoBehaviour
{
    [Tooltip("Faction Folder: the folder under Stations to show, named for the star the faction spawns from, such as Sol or Procyon. Leave empty to see what a faction with no folder of its own would borrow.")]
    public string factionFolder = "Sol";

    [Tooltip("Kind: the economy the station belongs to, such as farm, habitat, industrial, mining, shipyard or trade. A kind with no model shows the trade model.")]
    public string kind = "trade";

    [Tooltip("Borrow Key: picks which faction is borrowed from when the folder is empty or has no model. The game uses the faction's own number.")]
    public int borrowKey = 2;

    [Tooltip("Distance: how far in front of the camera the model sits, in metres.")]
    public float distance = 300f;

    [Tooltip("Fit Size: scales the model so its longest side is this many metres, whatever size the file is. Zero keeps the file's own size.")]
    public float fitSize = 100f;

    [Tooltip("Scale: multiplies the size of the model on top of Fit Size.")]
    public float scale = 1f;

    [Tooltip("Spin: degrees a second the model turns about its up axis.")]
    public float spin = 6f;

    [Tooltip("Switch Heights: the screen height (as a fraction of the screen) below which each level gives way to the next, most detailed first. The last level is shown right down to nothing.")]
    public float[] switchHeights = { 0.35f, 0.12f };

    [Tooltip("Force Level: show this level of detail all the time, from 0 for the most detailed. Minus one lets distance choose.")]
    public int forceLevel = -1;

    [Tooltip("Add Light: adds a directional light so the model can be seen in a scene with none.")]
    public bool addLight = true;

    private LoadedStationModel _loaded;
    private bool _busy;

    private async void Start()
    {
        await Show();
    }

    /// <summary>Loads the model again, after changing the fields above while playing.</summary>
    [ContextMenu("Reload")]
    public async void Reload()
    {
        await Show();
    }

    private async Task Show()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            if (_loaded != null) { _loaded.Dispose(); _loaded = null; }

            StationModelCatalogue catalogue = StationModelCatalogue.LoadFolder(Application.streamingAssetsPath);
            StationModel model;
            string folder = string.IsNullOrEmpty(factionFolder) ? null : factionFolder;
            if (!catalogue.TryResolve(folder, kind, borrowKey, out model))
            {
                Debug.LogWarning("StationModelPreview: no model for folder '" + factionFolder + "' kind '" + kind + "'. Folders found: " + string.Join(", ", new System.Collections.Generic.List<string>(catalogue.Folders).ToArray()));
                return;
            }

            _loaded = await StationModelLoader.Load(model, "Station model", transform, switchHeights);
            if (_loaded == null) { Debug.LogWarning("StationModelPreview: the files for " + model.Folder + "/" + model.Kind + " could not be loaded."); return; }

            Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            Vector3 place = cam != null ? cam.transform.position + cam.transform.forward * distance : transform.position;
            _loaded.Root.transform.position = place;

            float extent = LongestSide(_loaded.Group.GetLODs()[0].renderers);
            float fit = fitSize > 0f && extent > 0f ? fitSize / extent : 1f;
            _loaded.Root.transform.localScale = Vector3.one * (scale * fit);
            if (forceLevel >= 0) _loaded.Group.ForceLOD(Mathf.Min(forceLevel, _loaded.Levels - 1));

            Debug.Log("StationModelPreview: showing " + model.Folder + "/" + model.Kind
                + (model.Borrowed ? " (borrowed)" : "") + (model.Substituted ? " (trade model standing in)" : "")
                + ", " + _loaded.Levels + " levels, " + _loaded.Triangles + " triangles in the first, " + extent.ToString("0.##") + " units long in the file.");

            if (addLight && FindAnyObjectByType<Light>() == null)
            {
                var lightObject = new GameObject("Preview light");
                lightObject.transform.SetParent(transform, false);
                lightObject.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
                lightObject.AddComponent<Light>().type = LightType.Directional;
            }
        }
        finally { _busy = false; }
    }

    private static float LongestSide(Renderer[] renderers)
    {
        bool any = false;
        Bounds bounds = new Bounds();
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
        }
        return any ? Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)) : 0f;
    }

    private void Update()
    {
        if (_loaded == null || _loaded.Root == null) return;
        _loaded.Root.transform.Rotate(Vector3.up, spin * Time.deltaTime, Space.Self);
        _loaded.Spin.Turn(Time.deltaTime, Time.deltaTime);
    }

    private void OnDestroy()
    {
        if (_loaded != null) _loaded.Dispose();
    }
}
