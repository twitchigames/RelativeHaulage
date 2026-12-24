using UnityEngine;

/// <summary>
/// A help card with a first trade to try and the controls. It opens when the game starts and toggles with F1.
/// It is an overlay only: the ship keeps flying and time does not stop while it is open.
/// </summary>
public class HelpCard : MonoBehaviour
{
    [Tooltip("Show At Start: Show the card when the game starts.")]
    public bool showAtStart = true;

    private bool _open;
    private GUIStyle _title, _head, _body, _small, _boxStyle;
    private Texture2D _panel;

    private void Start()
    {
        _open = showAtStart;
        _panel = new Texture2D(1, 1);
        _panel.SetPixel(0, 0, new Color(0.03f, 0.05f, 0.09f, 0.88f));
        _panel.Apply();
    }

    private void OnDestroy() { if (_panel != null) Destroy(_panel); }

    private void Update()
    {
        if (ShipInput.Pressed(Ctl.Help)) _open = !_open;
    }

    private void EnsureStyles()
    {
        if (_title != null) return;
        _title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
        _title.normal.textColor = new Color(0.85f, 0.95f, 1f);
        _head = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
        _head.normal.textColor = new Color(0.5f, 0.85f, 1f);
        _body = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = true };
        _body.normal.textColor = new Color(0.9f, 0.93f, 0.97f);
        _small = new GUIStyle(_body) { fontSize = 12 };
        _small.normal.textColor = new Color(0.65f, 0.72f, 0.8f);
        _boxStyle = new GUIStyle(GUI.skin.box);
        _boxStyle.normal.background = _panel;
    }

    private void OnGUI()
    {
        if (!_open) return;
        EnsureStyles();
        GUI.depth = -1;   // above everything

        float w = Mathf.Min(Screen.width - 40f, 980f);
        float h = Mathf.Min(Screen.height - 40f, 640f);
        Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        GUI.Box(r, GUIContent.none, _boxStyle);

        GUILayout.BeginArea(new Rect(r.x + 18f, r.y + 14f, r.width - 36f, r.height - 28f));
        GUILayout.Label("RELATIVISTIC CARGO TRADER", _title);
        GUILayout.Label("The faster you go, the slower your clock runs compared with everyone else's. Arrive while it still matters.", _body);
        GUILayout.Space(8f);

        GUILayout.BeginHorizontal();

        // Left column: the first trade.
        GUILayout.BeginVertical(GUILayout.Width((w - 36f) * 0.48f));
        GUILayout.Label("YOUR FIRST TRADE", _head);
        GUILayout.Label("Buy <b>machinery</b> at Earth Station. Sell it at the Proxima c Outpost, 4.2 light-years away.", _body);
        GUILayout.Space(4f);
        GUILayout.Label("1.  Earth Station is dead ahead. Double-click it to target it (or press <b>]</b> until it is the target).", _body);
        GUILayout.Label("2.  Press <b>P</b>, then <b>1</b>. The autopilot flies there, speeds up time on its own, and stops you at the station.", _body);
        GUILayout.Label("3.  Trading only works close in, so wait until the autopilot has stopped you beside the station. Press <b>C</b> for comms, then <b>3</b> for trade. Buy machinery.", _body);
        GUILayout.Label("4.  Double-click Proxima Centauri in the sky (or aim at it and press <b>T</b>). Press <b>P</b>, <b>1</b> again. It stops about 1 AU from the star.", _body);
        GUILayout.Label("5.  Target the Proxima c Outpost (double-click it, or press <b>]</b>), then <b>P</b>, <b>1</b> once more. Open <b>C</b> and sell.", _body);
        GUILayout.Space(4f);
        GUILayout.Label("Prices you see are pings from the station, as old as the light that carried them. The <b>Pings</b> page of the ship readout (press <b>Tab</b>) shows what each station last told you. Food spoils on the way, so machinery is the safe bet.", _small);
        GUILayout.EndVertical();

        GUILayout.Space(16f);

        // Right column: controls.
        GUILayout.BeginVertical();
        GUILayout.Label("CONTROLS", _head);
        GUILayout.Label("<b>Fly</b>   W/S pitch   A/D yaw   Q/E roll\n          Shift / Ctrl throttle up / down   X cut throttle", _body);
        GUILayout.Label("<b>Reaction drives</b>   hold H forward   N back   J left   L right   I up   K down\n          (local engines, any speed; they draw power only while firing)", _body);
        GUILayout.Label("<b>Assists</b>   F point prograde   B point retrograde", _body);
        GUILayout.Label("<b>Time</b>   , slower   . faster   (the autopilot manages this itself)", _body);
        GUILayout.Label("<b>Target</b>   double-click a star or station   T star at the nose   [ ] cycle   Y clear\n              P autopilot menu: 1 fly to target, 2 stop relative to it, 3 off", _body);
        GUILayout.Label("<b>Look</b>   hold V to look back   Z spectrum filter   U reset the filter window", _body);
        GUILayout.Label("<b>Other</b>   C comms and trading (number keys pick, Esc goes back)   Tab flips the ship readout (ship, pings, trade, news; click a station name to target it, X to forget it)   F2 mute   F3 debug readouts   F1 this card", _body);
        GUILayout.Space(6f);
        GUILayout.Label("Time does not stop while this card is open.", _small);
        GUILayout.EndVertical();

        GUILayout.EndHorizontal();

        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Got it  (F1 brings this back)", GUILayout.Height(30f))) _open = false;
        GUILayout.EndArea();
    }
}
