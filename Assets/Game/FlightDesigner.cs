using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using RelativisticTrader.Core;

/// <summary>
/// Opens the designer of a shipyard over the flight. The ship flies on and its clock keeps running: only the cockpit goes out of
/// sight, and the keys and the mouse go to the designer until the player comes back.
/// </summary>
public class FlightDesigner : MonoBehaviour, IDesignerHost
{
    private const string SceneName = "Designer";

    private readonly List<Behaviour> _hidden = new List<Behaviour>();   // what was on in the cockpit, and is switched on again afterwards
    private ShipController _ship;
    private Scene _flight, _designer;
    private bool _isOpen;

    public DesignerWork Work { get; set; }
    public string ShipClock { get { return GameCalendar.FormatDate(GameCalendar.FromYears(_ship.Ship.ProperTime, _ship.startYear)); } }
    public string ShipStatus { get { return Time.time < _ship.StatusUntil && _ship.StatusMessage != null ? _ship.StatusMessage : ""; } }

    private void Awake() { _ship = GetComponent<ShipController>(); }

    public void Open()
    {
        if (_isOpen) return;
        _isOpen = true;
        _flight = gameObject.scene;
        DesignerScreen.HostOfNext = this;
        SceneManager.sceneLoaded += TakeOver;
        SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
    }

    // The scene is there, but nothing in it has started yet.
    private void TakeOver(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneName) return;
        SceneManager.sceneLoaded -= TakeOver;
        _designer = scene;
        SceneManager.SetActiveScene(scene);
        ShipInput.IsBlocked = true;
        foreach (GameObject root in _flight.GetRootGameObjects())
            foreach (Behaviour each in root.GetComponentsInChildren<Behaviour>())
                if (each.enabled && IsSeen(each)) { each.enabled = false; _hidden.Add(each); }
    }

    // Everything that draws the cockpit or the sky, lights them, or listens where the designer has a listener of its own.
    private static bool IsSeen(Behaviour each)
    {
        return each is Camera || each is Light || each is AudioListener || each is SkyView || each is SpectrumFilter || each is ShieldEffect
            || each is FlightHud || each is HudPanels || each is HelpCard;
    }

    public void Close()
    {
        if (!_designer.isLoaded) return;
        SceneManager.SetActiveScene(_flight);
        SceneManager.UnloadSceneAsync(_designer).completed += done => Return();
    }

    private void Return()
    {
        foreach (Behaviour each in _hidden) if (each != null) each.enabled = true;
        _hidden.Clear();
        ShipInput.IsBlocked = false;
        _isOpen = false;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= TakeOver;
        if (_isOpen) ShipInput.IsBlocked = false;
    }
}
