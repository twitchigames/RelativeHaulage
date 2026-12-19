using System;
using System.Collections.Generic;
using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// Draws the stars as the ship sees them, plus the targeting markers. For each star it asks the physics core
/// for the apparent direction (so aberration is already in) and projects it to the screen. Uses plain on-screen
/// drawing so it works with any render pipeline. The proper shader version comes in a later step.
///
/// Targeting: hover a star to see its name, click it to target it, press T to target the star nearest the
/// nose cross. The target gets brackets on screen, or an arrow on the screen edge when it is out of view.
/// </summary>
public class SkyView : MonoBehaviour
{
    [Tooltip("Vertical Fov Degrees")]
    public float verticalFovDegrees = 90f;
    [Tooltip("Magnitude Limit: Stars fainter than this are not drawn.")]
    public float magnitudeLimit = 6.5f;
    [Tooltip("Nearest Stars To Consider")]
    public int nearestStarsToConsider = 3000;
    [Tooltip("Brightest Stars To Consider")]
    public int brightestStarsToConsider = 3000;
    [Tooltip("Rear View")]
    public bool rearView;

    [Header("Spectrum filter")]
    [Tooltip("Exposure Ignore Within Ly: " + "Stars closer than this, in light-years, are left out when the auto-exposure picks its brightest star. " +
             "They are allowed to saturate, so a nearby star cannot turn the rest of the sky down to black.")]
    public float exposureIgnoreWithinLy = 1f;

    [Header("Targeting")]
    [Tooltip("Pick Radius Pixels: How close to a star, in pixels, a click or hover counts as pointing at it.")]
    public float pickRadiusPixels = 14f;
    [Tooltip("Nose Target Radius Pixels: How far from the nose cross, in pixels, the T key looks for a star.")]
    public float noseTargetRadiusPixels = 80f;

    private const double LyPerParsec = 3.26156377716743;
    private static readonly Color TargetColour = new Color(0.35f, 0.9f, 1f);

    private struct Dot
    {
        public float X, Y, Size;
        [Tooltip("Colour")]
        public Color Colour;
        [Tooltip("Disc")]
        public bool Disc;
        [Tooltip("Distance")]
        public double Distance;
        [Tooltip("Star Index")]
        public int StarIndex;
    }

    // Stars are drawn from the farthest to the nearest, so a close star hides whatever is behind it.
    private sealed class FarToNear : System.Collections.Generic.IComparer<Dot>
    {
        public int Compare(Dot a, Dot b) { return b.Distance.CompareTo(a.Distance); }
    }
    private static readonly FarToNear _farToNear = new FarToNear();

    private enum TargetMode { None, OnScreen, OffScreen }

    private ShipController _ship;
    private SpectrumFilter _filter;

    // Auto-exposure for the spectrum filter. It only ever boosts: if the brightest star in the window is dimmer than
    // this magnitude (a little brighter than Sirius, the brightest star in normal view), the view is boosted so that
    // star shows at this magnitude. If the window already holds stars this bright, nothing changes, so visible light
    // at rest looks the same with the filter on or off.
    private const float ExposureTargetMagnitude = -1.5f;
    private float _exposureReference = float.NaN;

    /// <summary>
    /// How many magnitudes the spectrum filter is currently boosting the view by. Never negative, and zero when the
    /// filter is off or the window already holds bright stars. A boost of 5 magnitudes is a factor of 100 in brightness.
    /// </summary>
    public float ExposureBoostMagnitudes
    {
        get { return float.IsNaN(_exposureReference) ? 0f : Mathf.Max(0f, _exposureReference - ExposureTargetMagnitude); }
    }
    private int[] _candidates = new int[0];
    // Per candidate, kept between frames. Radius (ly) and temperature (K) come from the catalogue entry alone, so they are worked
    // out once. The emission time is where last frame's solve for the star's position ended, which starts this frame's close to
    // the answer.
    private double[] _radius = new double[0];
    private double[] _temperature = new double[0];
    private double[] _emission = new double[0];
    private Dot[] _dots = new Dot[0];
    private int _dotCount;

    [Header("Station icons")]
    [Tooltip("Show Station Icons: Draws each nearby station as a turning Platonic solid: a tetrahedron for a mine, a cube for a trade post, an octahedron for industry, a dodecahedron for a farm, a ring for a habitat and an icosahedron for a shipyard.")]
    public bool showStationIcons = true;
    [Tooltip("Station Icon Range Au: Stations are drawn when the ship is within this many AU of them.")]
    public float stationIconRangeAu = 5000f;
    [Tooltip("Station Size Km: How big a station is, as the width of the icon's bounding sphere in kilometres. The icon is drawn at its true angular size, so it only grows large when the ship is close.")]
    public float stationSizeKm = 100f;
    [Tooltip("Station Icon Min Pixels: The smallest the icon's radius is drawn, in pixels, from the autopilot's station standoff distance inwards, so a station you are near is always a marker you can see. The icon is twice this across. Beyond the standoff distance this minimum shrinks as Station Icon Fade Power says.")]
    public float stationIconMinPixels = 4f;
    [Tooltip("Station Icon Fade Power: How fast the smallest icon shrinks beyond the autopilot's station standoff distance: the minimum is multiplied by (standoff / distance) to this power. 1 is the true 1/distance fall-off, so it is a tenth at ten times the standoff distance. Smaller is gentler (0.5 is the square root) and 0 never shrinks. An icon under half a pixel is not drawn.")]
    public float stationIconFadePower = 0.18f;
    [Tooltip("Station Icon Max Pixels: The largest the icon is drawn, however close.")]
    public float stationIconMaxPixels = 400f;
    [Tooltip("Show Station Models: When the ship is close and slow, draws the station's real 3D model where its icon would be and leaves the icon out. The models are the files under StreamingAssets/Stations.")]
    public bool showStationModels = true;
    [Tooltip("Station Model Range Km: The model is shown when the ship is within this many kilometres of the station.")]
    public float stationModelRangeKm = 50000f;
    [Tooltip("Station Model Max Speed: The model is shown only when the ship's speed relative to the station is below this, in metres per second. The model has no relativistic effects, so it is only right when the ship is slow.")]
    public float stationModelMaxSpeed = 10000f;
    [Tooltip("Station Model Render Scale: Models and their distances are multiplied by this before they go to the camera, which looks the same but keeps the camera's depth range small. 0.001 turns a kilometre into a metre.")]
    public float stationModelRenderScale = 0.001f;
    [Tooltip("Station Model Spin: How fast the model turns, in degrees a second.")]
    public float stationModelSpin = 2f;
    [Tooltip("Station Model Switch Heights: The screen height, as a fraction of the screen, below which each level of detail gives way to the next, most detailed first.")]
    public float[] stationModelSwitchHeights = { 0.35f, 0.12f };
    private StationModelView _models;
    private readonly StationIcons _stationIcons = new StationIcons();
    private readonly List<int> _iconCandidates = new List<int>();
    private float _iconRefreshAt;

    [Header("CMB glow")]
    [Tooltip("Cmb Glow Decades: Makes the cosmic microwave background glow brighter (positive) or fainter (negative), in factors of ten. 0 is the physical scale; 1.5 is about 30 times brighter.")]
    [Range(-3f, 3f)] public float cmbGlowDecades = 0f;
    [Tooltip("Cmb Glow Floor: While the spectrum filter is on, the glow is never fainter than this (0 to 0.3). It lets the redshifted sky show as a dim red instead of black, where it is physically too faint to see. 0 is physical.")]
    [Range(0f, 0.3f)] public float cmbGlowFloor = 0.05f;
    [Tooltip("Hide Stars: Tick this to hide every star and look at the CMB glow alone. For checking the Doppler and aberration maths.")]
    public bool hideStars = false;

    private const int GlowW = 48, GlowH = 27;
    private Texture2D _glowTex;
    private Color32[] _glowPixels;
    private bool _glowOn;

    // Fine rings around the direction of travel. The part of the sky that is hot enough to see at very high speed is far
    // smaller than a cell of the low-resolution glow, so it is drawn as concentric discs instead.
    private const int RingCount = 90;
    private readonly Vector2[] _ringPos = new Vector2[RingCount];
    private readonly float[] _ringRadius = new float[RingCount];
    private readonly Color[] _ringColour = new Color[RingCount];
    private int _ringsDrawn;

    private bool _showPrograde, _showRetrograde;
    private Vector2 _progradePos, _retrogradePos;
    private GUIStyle _markerStyle, _labelStyle, _arrowStyle;

    // Close stars are drawn as soft-edged discs. Inside a star the whole screen washes with its colour.
    private Texture2D _discTexture;
    private Texture2D _softDisc;
    private bool _insideStar;
    private Color _surfaceColour;

    // The target marker, worked out each frame.
    private TargetMode _targetMode;
    private Vector2 _targetPos;
    private Vector2 _targetDirection;
    private float _targetAngle;
    private float _targetSize;
    private string _targetLabel;

    private void Start()
    {
        _ship = GetComponent<ShipController>();
        _filter = GetComponent<SpectrumFilter>();
        if (_filter == null) _filter = gameObject.AddComponent<SpectrumFilter>();
        if (GetComponent<ShieldEffect>() == null) gameObject.AddComponent<ShieldEffect>();
        if (GetComponent<ShipAudio>() == null) gameObject.AddComponent<ShipAudio>();
        if (GetComponent<HelpCard>() == null) gameObject.AddComponent<HelpCard>();
        _discTexture = MakeDiscTexture(256);
        _softDisc = MakeSoftDiscTexture(128);
        BuildCandidates();
    }

    private void OnDestroy()
    {
        if (_discTexture != null) Destroy(_discTexture);
        if (_softDisc != null) Destroy(_softDisc);
        if (_models != null) _models.Dispose();
    }

    // A white disc with a one-pixel soft edge. GUI.color tints it to the star's colour.
    // A disc whose opacity falls smoothly from the middle to the rim, for blending the CMB rings into one another.
    private static Texture2D MakeSoftDiscTexture(int size)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;   // 0 in the middle, 1 at the rim
                float a = Mathf.Clamp01((1f - r) / 0.7f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
        }
        t.Apply();
        return t;
    }

    private static Texture2D MakeDiscTexture(int size)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(c - dist)));
            }
        }
        t.Apply();
        return t;
    }

    // The stars worth testing each frame: the nearest ones, plus the intrinsically brightest.
    private void BuildCandidates()
    {
        StarCatalogue cat = _ship.Stars;
        if (cat == null) return;

        int near = Mathf.Min(nearestStarsToConsider, cat.Count);
        int rest = cat.Count - near;
        int bright = Mathf.Min(brightestStarsToConsider, rest);

        float[] keys = new float[rest];
        int[] items = new int[rest];
        for (int i = 0; i < rest; i++)
        {
            items[i] = near + i;
            keys[i] = cat[near + i].AbsoluteMagnitude;
        }
        Array.Sort(keys, items);   // brightest (most negative) first

        _candidates = new int[near + bright];
        for (int i = 0; i < near; i++) _candidates[i] = i;
        for (int i = 0; i < bright; i++) _candidates[near + i] = items[i];
        _dots = new Dot[_candidates.Length];

        _radius = new double[_candidates.Length];
        _temperature = new double[_candidates.Length];
        _emission = new double[_candidates.Length];
        for (int n = 0; n < _candidates.Length; n++)
        {
            Star s = cat[_candidates[n]];
            _radius[n] = Optics.StellarRadius(s.AbsoluteMagnitude, s.ColourIndex);
            _temperature[n] = Optics.EffectiveTemperature(s.ColourIndex);
            _emission[n] = double.NaN;
        }
    }

    // How wide a star's disc looks, in pixels. Aberration scales an angular size by about 1/Doppler:
    // accurate for small discs, approximate for very large ones at high speed.
    private static float DiscDiameter(double radius, double dist, double doppler, float f)
    {
        double angularRadius = Math.Asin(Math.Min(1.0, radius / dist)) / doppler;
        return (float)(2.0 * f * Math.Tan(Math.Min(angularRadius, 1.48)));   // 1.48 rad is about 85 degrees
    }

    private void LateUpdate()
    {
        rearView = ShipInput.Held(Ctl.RearView);   // look back only while the key is held

        _dotCount = 0;
        _insideStar = false;
        _showPrograde = _showRetrograde = false;
        _glowOn = false;
        _ringsDrawn = 0;
        _stationIcons.Clear();
        _targetMode = TargetMode.None;

        ShipState ship = _ship.Ship;
        StarCatalogue cat = _ship.Stars;
        if (ship == null || cat == null) return;

        Rect viewRect = HudLayout.View;   // the sky is drawn into the main-view window, in coordinates local to it
        float w = viewRect.width, h = viewRect.height;
        float f = (h * 0.5f) / Mathf.Tan(verticalFovDegrees * 0.5f * Mathf.Deg2Rad);

        bool filtering = _filter != null && _filter.Active;
        double bestMagnitude = double.MaxValue;
        if (!filtering) _exposureReference = float.NaN;

        for (int n = 0; n < _candidates.Length; n++)
        {
            Star star = cat[_candidates[n]];

            Vec3 dir; double doppler, dist;
            double emission = _emission[n];
            bool seen = Optics.TryApparentView(ship, star, ref emission, out dir, out doppler, out dist);
            _emission[n] = emission;
            if (!seen) continue;

            // Close stars have a visible size. The radius is estimated from the star's brightness and colour.
            double radius = _radius[n];

            // A blackbody stays a blackbody under a Doppler shift, at D times the temperature. That gives the
            // colour, and the same physics gives how much brighter or fainter the star looks.
            double temperature = _temperature[n];
            Color starColour = Color.white;
            if (dist <= radius)
            {
                double ignoredInside;
                starColour = StarLook(doppler, temperature, out ignoredInside);
                _insideStar = true;
                _surfaceColour = Color.Lerp(starColour, Color.white, 0.5f);
                _surfaceColour.a = 1f;
            }
            float discSize = DiscDiameter(radius, dist, doppler, f);

            float sx, sy;
            if (!Project(dir.X, dir.Y, dir.Z, w, h, f, out sx, out sy)) continue;
            float margin = Mathf.Max(20f, discSize * 0.5f + 20f);
            if (sx < -margin || sx > w + margin || sy < -margin || sy > h + margin) continue;

            // Apparent magnitude from absolute magnitude and the distance the light travelled.
            double mRest = star.AbsoluteMagnitude + 5.0 * Math.Log10(dist / LyPerParsec) - 5.0;
            double m;
            if (filtering)
            {
                double lnMean;
                starColour = StarLook(doppler, temperature, out lnMean);
                m = mRest - 1.0857362 * lnMean;                       // 2.5 / ln 10
                if (m < bestMagnitude && dist > exposureIgnoreWithinLy) bestMagnitude = m;
                m -= ExposureBoostMagnitudes;
            }
            else
            {
                m = mRest - 2.5 * Math.Log10(Optics.ObservedFluxFactor(doppler, temperature));
            }
            if (m > magnitudeLimit) continue;
            if (!filtering)
            {
                // The colour is only needed for a star that will be drawn, so it is worked out after the brightness cut.
                double ignored;
                starColour = StarLook(doppler, temperature, out ignored);
            }

            float brightness = Mathf.Clamp01((float)((magnitudeLimit - m) / (magnitudeLimit + 2.0)));
            float size = Mathf.Clamp(1.5f + (float)(magnitudeLimit - m) * 0.45f, 1.5f, 16f);

            Dot d;
            d.X = sx;
            d.Y = sy;
            d.Distance = dist;
            d.StarIndex = _candidates[n];
            if (discSize > size)
            {
                d.Size = discSize;
                d.Disc = true;
                d.Colour = Color.Lerp(starColour, Color.white, 0.4f);
            }
            else
            {
                d.Size = size;
                d.Disc = false;
                d.Colour = starColour * (0.35f + 0.65f * brightness);
            }
            d.Colour.a = 1f;
            _dots[_dotCount++] = d;
        }

        Array.Sort(_dots, 0, _dotCount, _farToNear);

        // Ease the exposure toward the brightest star in the window, so a change of window fades like an eye adapting.
        // (The first frame after switching on has no exposure yet and shows no boost.)
        if (filtering)
        {
            // With no distant star in the window to judge by, hold the exposure, or start with no boost at all.
            float target = bestMagnitude < double.MaxValue ? (float)bestMagnitude
                         : (float.IsNaN(_exposureReference) ? ExposureTargetMagnitude : _exposureReference);
            if (float.IsNaN(_exposureReference)) _exposureReference = target;
            else _exposureReference += (target - _exposureReference) * (1f - Mathf.Exp(-Time.deltaTime / 0.35f));
        }

        // T: target the star nearest the nose cross.
        if (ShipInput.Pressed(Ctl.TargetAtNose))
        {
            int hit = PickDot(new Vector2(w * 0.5f, h * 0.5f), noseTargetRadiusPixels);
            if (hit >= 0) _ship.SetTarget(_dots[hit].StarIndex);
            else _ship.SetStatus("No star near the nose cross to target.");
        }

        UpdateTargetMarker(ship, w, h, f);
        UpdateStationIcons(ship, w, h, f);
        UpdateGlow(ship, w, h, f);

        // Markers for the direction we are travelling and its opposite, as the ship sees them, measured against the
        // target if there is one and otherwise the galaxy frame.
        Vec3 galaxyMotion = ship.ToShipFrame(_ship.MotionReference).Space;
        double gl = galaxyMotion.Length;
        if (gl > 1e-9)
        {
            Vec3 pro = galaxyMotion * (-1.0 / gl);
            float x, y;
            if (Project(pro.X, pro.Y, pro.Z, w, h, f, out x, out y)) { _showPrograde = true; _progradePos = new Vector2(x, y); }
            if (Project(-pro.X, -pro.Y, -pro.Z, w, h, f, out x, out y)) { _showRetrograde = true; _retrogradePos = new Vector2(x, y); }
        }
    }

    // The cosmic microwave background as a faint glow over the whole sky. In the CMB's own frame it is a 2.725 K blackbody
    // from every direction. Moving through it, the light ahead is Doppler shifted up and the light behind down, so the sky in
    // each direction is a blackbody at 2.725 K times D(direction). The glow is drawn at low resolution and stretched.
    // Colour and opacity of the CMB in a direction whose Doppler factor is d.
    private Color32 GlowColour(double d, out bool visible)
    {
        Color colour; double lnMean;
        _filter.EvaluateCmb(d, out colour, out lnMean);
        if (double.IsNaN(lnMean) || double.IsNaN(colour.r) || double.IsNaN(colour.g) || double.IsNaN(colour.b))
        {
            colour = Color.white;
            lnMean = -1e9;
        }

        // Brightness on a log scale: nothing below about 1/3000 of the CMB's peak, a dim glow at the rest-frame brightness,
        // and saturating when it is far brighter (the furnace ahead of a very fast ship).
        double log10 = lnMean / Math.Log(10.0) + cmbGlowDecades;   // set in the inspector
        double a = Math.Max(0.0, Math.Min(1.0, (log10 + 3.5) / 6.0));
        a = Math.Pow(a, 1.5) * 0.8;
        if (_filter.Active) a = Math.Max(a, cmbGlowFloor);   // an artistic floor, so the faint redshifted sky still shows its colour
        visible = a > 0.004;
        return new Color32((byte)(colour.r * 255f), (byte)(colour.g * 255f), (byte)(colour.b * 255f), (byte)(a * 255.0));
    }

    private void UpdateGlow(ShipState ship, float w, float h, float f)
    {
        if (_filter == null) return;
        if (_glowTex == null)
        {
            _glowTex = new Texture2D(GlowW, GlowH, TextureFormat.RGBA32, false);
            _glowTex.filterMode = FilterMode.Bilinear;
            _glowTex.wrapMode = TextureWrapMode.Clamp;
            _glowPixels = new Color32[GlowW * GlowH];
        }

        // The ship's velocity relative to the CMB, seen from the ship: its speed and the direction it is travelling.
        Vec4 cmb = ship.ToShipFrame(ShipController.CmbFrame);
        double gamma = cmb.T;
        double spatial = cmb.Space.Length;   // gamma times beta
        Vec3 travel = spatial > 1e-12 ? cmb.Space * (-1.0 / spatial) : Vec3.Zero;

        bool any = false;
        for (int j = 0; j < GlowH; j++)
        {
            for (int i = 0; i < GlowW; i++)
            {
                double px = (i + 0.5) / GlowW * w, py = (j + 0.5) / GlowH * h;
                double X = (px - w * 0.5) / f, Y = -(py - h * 0.5) / f;
                Vec3 n = rearView ? new Vec3(-X, Y, 1.0) : new Vec3(X, Y, -1.0);
                n = n / n.Length;

                // The Doppler factor is 1 / (gamma (1 - beta cos)). Written that way it loses all its digits dead ahead at
                // high speed, because beta rounds to 1. Using gamma^2 = 1 + (gamma beta)^2 gives the same number without
                // the subtraction.
                double c = travel.Dot(n);
                double den = c > 0.0 ? (1.0 + spatial * spatial * (1.0 - c * c)) / (gamma + spatial * c)
                                     : gamma - spatial * c;
                double d = den > 0.0 ? 1.0 / den : 1e6;
                Color32 px32 = GlowColour(d, out bool visible);
                if (visible) any = true;

                int row = GlowH - 1 - j;   // texture rows run bottom to top
                _glowPixels[row * GlowW + i] = px32;
            }
        }

        _glowTex.SetPixels32(_glowPixels);
        _glowTex.Apply(false);
        _glowOn = any;

        // Rings around the prograde point.
        _ringsDrawn = 0;
        bool ringAny = false;
        if (spatial > 1e-3)
        {
            Vec3 u = Math.Abs(travel.Y) < 0.9 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0);
            Vec3 p = new Vec3(travel.Y * u.Z - travel.Z * u.Y, travel.Z * u.X - travel.X * u.Z, travel.X * u.Y - travel.Y * u.X);
            p = p / p.Length;   // perpendicular to the direction of travel
            float cx, cy;
            if (Project(travel.X, travel.Y, travel.Z, w, h, f, out cx, out cy))
            {
                double outer = 12.0 * Math.PI / 180.0, inner = 0.005 * Math.PI / 180.0;
                for (int k = 0; k < RingCount; k++)
                {
                    double theta = outer * Math.Pow(inner / outer, k / (double)(RingCount - 1));   // large to small
                    double ct = Math.Cos(theta), st = Math.Sin(theta);
                    double c = ct;
                    double den = (1.0 + spatial * spatial * st * st) / (gamma + spatial * c);
                    double d = 1.0 / den;
                    Color32 col = GlowColour(d, out bool vis);
                    float ex, ey;
                    Vec3 q = travel * ct + p * st;
                    float r = 1f;
                    if (Project(q.X, q.Y, q.Z, w, h, f, out ex, out ey))
                        r = Mathf.Max(1.5f, 1.25f * Mathf.Sqrt((ex - cx) * (ex - cx) + (ey - cy) * (ey - cy)));
                    float al = col.a / 255f;
                    _ringPos[_ringsDrawn] = new Vector2(cx, cy);
                    _ringRadius[_ringsDrawn] = r;
                    _ringColour[_ringsDrawn] = new Color(col.r / 255f * al, col.g / 255f * al, col.b / 255f * al, 1f);
                    if (vis) ringAny = true;
                    _ringsDrawn++;
                }
            }
        }
        if (_ringsDrawn > 0 && !ringAny) _ringsDrawn = 0;   // nothing visible there, so skip the discs
    }

    // Work out where the target marker goes. It sits on the star's apparent position, so it matches the sky.
    // If that is off screen, it becomes an arrow on the screen edge pointing the way to turn.
    // The stations near enough to draw, each placed where the ship sees it. The nearby list is refreshed a few times a
    // second, because searching every station each frame is not needed.
    private void UpdateStationIcons(ShipState ship, float w, float h, float f)
    {
        if (_models != null) _models.BeginFrame(w, h, verticalFovDegrees, ship, rearView);
        if (!showStationIcons || _ship.Stations == null) return;
        double rangeLy = stationIconRangeAu * Units.AuInLightYears;
        if (showStationModels && _models == null)
        {
            _models = new StationModelView(_ship);
            _models.BeginFrame(w, h, verticalFovDegrees, ship, rearView);
        }
        if (_models != null)
        {
            _models.RangeKm = showStationModels ? stationModelRangeKm : 0f;
            _models.MaxSpeedMetresPerSecond = stationModelMaxSpeed;
            _models.StationSizeKm = stationSizeKm;
            _models.RenderScale = stationModelRenderScale;
            _models.SpinDegreesPerSecond = stationModelSpin;
            _models.SwitchHeights = stationModelSwitchHeights;
        }

        if (Time.unscaledTime >= _iconRefreshAt)
        {
            _iconRefreshAt = Time.unscaledTime + 0.25f;
            _ship.Stations.WithinRange(ship, rangeLy * 2.0, _iconCandidates);
        }

        for (int k = 0; k < _iconCandidates.Count; k++)
        {
            int i = _iconCandidates[k];
            if (!_ship.Stations.IsFounded(i, ship.Time)) continue;
            Star body = _ship.Stations.Body(i);
            Vec3 dir; double doppler, dist;
            if (!Optics.TryApparentView(ship, body, out dir, out doppler, out dist)) continue;
            double d = Targeting.Distance(ship, body);
            if (d > rangeLy) continue;

            // The real model is drawn instead of the icon. It is asked before the projection, because a station is big: the
            // middle can be off the screen or behind the ship while part of it is in view.
            if (_models != null && _models.TryShow(i, dir, dist * Units.MetersPerLightYear, rearView)) continue;

            float sx, sy;
            if (!Project(dir.X, dir.Y, dir.Z, w, h, f, out sx, out sy)) continue;

            // The true angular size, including the way aberration enlarges things ahead and shrinks them behind.
            double radiusLy = 0.5 * stationSizeKm * 1000.0 / Units.MetersPerLightYear;
            double floorPixels = IconScale.MinRadiusPixels(d, _ship.StationStandoffKm * 1000.0 / Units.MetersPerLightYear, stationIconFadePower, stationIconMinPixels);
            float radius = Mathf.Clamp(0.5f * DiscDiameter(radiusLy, Math.Max(dist, radiusLy * 1.0001), doppler, f),
                                       (float)floorPixels, stationIconMaxPixels);
            if (radius < 0.5f) continue;   // too small to see
            Station st = _ship.Stations[i];
            // The colour is the owner as of the last signal from the station, which left d years ago, so a station that has
            // changed hands since still shows its old owner until the news arrives.
            int owner = _ship.Ownership != null ? _ship.Ownership.OwnerOf(i, Math.Max(ship.Time - d, st.FoundedYears)) : -1;
            _stationIcons.Add(new Vector2(sx, sy), radius, PlatonicSolid.ForStation(Market.EconomyOf(i), st.Shipyard), StationIcons.ColourFor(owner), _ship.TargetIsStation && _ship.TargetStationIndex == i ? null : st.Name, i);   // the target reticle already names the targeted station
        }
    }

    private void UpdateTargetMarker(ShipState ship, float w, float h, float f)
    {
        if (!_ship.HasTarget) return;

        Star star = _ship.Target;
        Vec3 dir; double doppler, dist;
        if (!Optics.TryApparentView(ship, star, out dir, out doppler, out dist)) return;   // right on top of it

        double radius = _ship.TargetIsStation ? 0.0 : Optics.StellarRadius(star.AbsoluteMagnitude, star.ColourIndex);
        _targetSize = Mathf.Max(30f, DiscDiameter(radius, dist, doppler, f) + 16f);
        _targetLabel = _ship.TargetName + "  " + FlightHud.Distance(Targeting.Distance(ship, star));

        const float inset = 36f;
        float sx, sy;
        bool inFront = Project(dir.X, dir.Y, dir.Z, w, h, f, out sx, out sy);
        if (inFront && sx >= inset && sx <= w - inset && sy >= inset && sy <= h - inset)
        {
            _targetMode = TargetMode.OnScreen;
            _targetPos = new Vector2(sx, sy);
            return;
        }

        // Off screen. The sideways part of the direction says which way to turn.
        double dx = rearView ? -dir.X : dir.X;
        double dz = rearView ? -dir.Z : dir.Z;
        Vector2 v = new Vector2((float)dx, (float)-dir.Y);        // screen x is right, screen y is down
        if (v.sqrMagnitude < 1e-12f) v = new Vector2(0f, 1f);     // straight behind: point down
        v.Normalize();

        float halfW = w * 0.5f - inset, halfH = h * 0.5f - inset;
        float tx = Mathf.Abs(v.x) > 1e-6f ? halfW / Mathf.Abs(v.x) : float.MaxValue;
        float ty = Mathf.Abs(v.y) > 1e-6f ? halfH / Mathf.Abs(v.y) : float.MaxValue;
        float t = Mathf.Min(tx, ty);

        _targetMode = TargetMode.OffScreen;
        _targetDirection = v;
        _targetPos = new Vector2(w * 0.5f, h * 0.5f) + v * t;
        _targetAngle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        if (dz >= -1e-6) _targetLabel += "  (behind)";
    }

    // The dot closest to a screen position, or -1 if none is within radiusPixels. Inside a disc counts as a direct hit.
    // Dots are sorted far to near, so on a tie the nearer star wins.
    private int PickDot(Vector2 p, float radiusPixels)
    {
        int best = -1;
        float bestScore = float.MaxValue;
        for (int i = 0; i < _dotCount; i++)
        {
            Dot d = _dots[i];
            float dx = d.X - p.x, dy = d.Y - p.y;
            float edge = d.Disc ? d.Size * 0.5f : 0f;
            float score = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dy * dy) - edge);
            if (score > radiusPixels) continue;
            if (score <= bestScore) { bestScore = score; best = i; }
        }
        return best;
    }

    // Pinhole projection. Forward is -z; the rear view turns the camera half a turn about the up axis.
    private bool Project(double dx, double dy, double dz, float w, float h, float f, out float sx, out float sy)
    {
        sx = 0f; sy = 0f;
        if (rearView) { dx = -dx; dz = -dz; }
        if (dz >= -1e-6) return false;
        sx = w * 0.5f + (float)(dx / -dz) * f;
        sy = h * 0.5f - (float)(dy / -dz) * f;
        return true;
    }

    // A star's colour as the ship sees it. With the spectrum filter on, that is the false colour of the window;
    // otherwise it is the true colour of the shifted blackbody. lnMean is only meaningful with the filter on.
    private Color StarLook(double doppler, double temperature, out double lnMean)
    {
        lnMean = 0.0;
        if (_filter != null && _filter.Active)
        {
            Color c;
            _filter.Evaluate(doppler, temperature, out c, out lnMean);
            return c;
        }
        return BlackbodyColour(temperature * doppler);
    }

    // The colour of a blackbody at a given temperature, as a chromaticity (brightness is handled separately).
    // A standard curve fit, good from about 1000 K to 40000 K. Outside that range the colour is held at the end value,
    // so a star shifted far into the infrared looks deep red (and is also faint), and one shifted far into the
    // ultraviolet looks blue-white.
    public static Color BlackbodyColour(double kelvin)
    {
        double t = Math.Max(1000.0, Math.Min(40000.0, kelvin)) / 100.0;
        double r, g, b;

        if (t <= 66.0) r = 255.0;
        else r = 329.698727446 * Math.Pow(t - 60.0, -0.1332047592);

        if (t <= 66.0) g = 99.4708025861 * Math.Log(t) - 161.1195681661;
        else g = 288.1221695283 * Math.Pow(t - 60.0, -0.0755148492);

        if (t >= 66.0) b = 255.0;
        else if (t <= 19.0) b = 0.0;
        else b = 138.5177312231 * Math.Log(t - 10.0) - 305.0447927307;

        return new Color(
            (float)(Math.Max(0.0, Math.Min(255.0, r)) / 255.0),
            (float)(Math.Max(0.0, Math.Min(255.0, g)) / 255.0),
            (float)(Math.Max(0.0, Math.Min(255.0, b)) / 255.0));
    }

    private void EnsureStyles()
    {
        if (_markerStyle != null) return;
        _markerStyle = new GUIStyle(GUI.skin.label);
        _markerStyle.alignment = TextAnchor.MiddleCenter;
        _markerStyle.fontSize = 16;
        _markerStyle.fontStyle = FontStyle.Bold;
        _markerStyle.wordWrap = false;
        _markerStyle.normal.textColor = Color.white;

        _labelStyle = new GUIStyle(_markerStyle);
        _labelStyle.fontSize = 14;

        _arrowStyle = new GUIStyle(_markerStyle);
        _arrowStyle.fontSize = 32;
    }

    private void OnGUI()
    {
        GUI.depth = 2;   // draw the sky behind the HUD and the shield flashes
        Rect view = HudLayout.View;
        GUI.BeginClip(view);   // inside the clip, drawing and the mouse position are local to the window, and nothing spills out of it
        DrawInView(view);
        GUI.EndClip();
    }

    private void DrawInView(Rect view)
    {
        Event e = Event.current;
        float vw = view.width, vh = view.height;
        Vector2 mouseScreen = e.mousePosition + view.position;   // the filter bar works in screen coordinates
        bool mouseInView = e.mousePosition.x >= 0f && e.mousePosition.y >= 0f && e.mousePosition.x <= vw && e.mousePosition.y <= vh;

        // A double click on a station or a star makes it the target. A single click does nothing, so a stray click cannot change the target.
        // A station wins over a star behind it, since its icon is drawn on top.
        if (e.type == EventType.MouseDown && e.button == 0 && e.clickCount >= 2 && _ship != null && _ship.Ship != null
            && mouseInView
            && !(_filter != null && _filter.IsOverBar(mouseScreen)))
        {
            int station = _stationIcons.Pick(e.mousePosition, pickRadiusPixels);
            if (station >= 0) _ship.SetStationTarget(station);
            else
            {
                int hit = PickDot(e.mousePosition, pickRadiusPixels);
                if (hit >= 0) _ship.SetTarget(_dots[hit].StarIndex);
            }
        }

        if (e.type != EventType.Repaint) return;
        EnsureStyles();

        Color old = GUI.color;
        Texture2D tex = Texture2D.whiteTexture;

        if (_glowOn)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0f, 0f, vw, vh), _glowTex);
        }

        for (int k = 0; k < _ringsDrawn; k++)
        {
            float r = _ringRadius[k];
            GUI.color = _ringColour[k];
            GUI.DrawTexture(new Rect(_ringPos[k].x - r, _ringPos[k].y - r, r * 2f, r * 2f), _softDisc);
        }

        for (int i = 0; i < _dotCount && !hideStars; i++)
        {
            Dot d = _dots[i];
            GUI.color = d.Colour;
            GUI.DrawTexture(new Rect(d.X - d.Size * 0.5f, d.Y - d.Size * 0.5f, d.Size, d.Size), d.Disc ? _discTexture : tex);
        }
        if (_models != null) _models.Draw(vw, vh);   // in front of the stars, behind the icons and the HUD
        _stationIcons.Draw(_softDisc, DrawLabel);

        // Inside a star, its surface fills the sky and hides everything behind it.
        if (_insideStar)
        {
            GUI.color = _surfaceColour;
            GUI.DrawTexture(new Rect(0f, 0f, vw, vh), tex);
        }

        // Centre marker: where the nose is pointing.
        GUI.color = new Color(0.8f, 0.9f, 1f, 0.9f);
        float cx = vw * 0.5f, cy = vh * 0.5f;
        GUI.DrawTexture(new Rect(cx - 16f, cy - 1f, 10f, 2f), tex);
        GUI.DrawTexture(new Rect(cx + 6f, cy - 1f, 10f, 2f), tex);
        GUI.DrawTexture(new Rect(cx - 1f, cy - 16f, 2f, 10f), tex);
        GUI.DrawTexture(new Rect(cx - 1f, cy + 6f, 2f, 10f), tex);
        GUI.color = old;

        if (_showPrograde) DrawMarker(_progradePos, "(+)", new Color(0.3f, 1f, 0.4f, 0.4f));
        if (_showRetrograde) DrawMarker(_retrogradePos, "(x)", new Color(1f, 0.5f, 0.3f, 0.4f));

        if (_ship != null && _ship.Ship != null && _ship.Stars != null)
        {
            if (mouseInView) DrawHover(e.mousePosition, mouseScreen);
            DrawTarget();
        }
        GUI.color = old;
    }

    private void DrawMarker(Vector2 p, string text, Color colour)
    {
        GUI.color = colour;
        GUI.Label(new Rect(p.x - 30f, p.y - 15f, 60f, 30f), text, _markerStyle);
        GUI.color = Color.white;
    }

    // A pale bracket and the name of whichever star the mouse is over.
    private void DrawHover(Vector2 mouse, Vector2 mouseScreen)
    {
        if (_filter != null && _filter.IsOverBar(mouseScreen)) return;
        int hit = PickDot(mouse, pickRadiusPixels);
        if (hit < 0) return;

        Dot d = _dots[hit];
        if (_ship.HasTarget && d.StarIndex == _ship.TargetIndex) return;   // the target has its own marker

        Color pale = new Color(0.85f, 0.85f, 0.85f, 0.9f);
        string text = _ship.StarName(d.StarIndex) + "  " +
                      FlightHud.Distance(Targeting.Distance(_ship.Ship, _ship.Stars[d.StarIndex]));
        if (d.Disc)
        {
            DrawLabel(mouse + new Vector2(0f, 26f), text, pale);   // a big disc: label by the cursor
        }
        else
        {
            float size = Mathf.Max(22f, d.Size + 10f);
            DrawBrackets(new Vector2(d.X, d.Y), size, pale);
            DrawLabel(new Vector2(d.X, d.Y + size * 0.5f + 12f), text, pale);
        }
    }

    private void DrawTarget()
    {
        if (_targetMode == TargetMode.None) return;

        if (_targetMode == TargetMode.OnScreen)
        {
            DrawBrackets(_targetPos, _targetSize, TargetColour);
            DrawLabel(new Vector2(_targetPos.x, _targetPos.y + _targetSize * 0.5f + 14f), _targetLabel, TargetColour);
            return;
        }

        // Off screen: an arrow on the edge, turned toward the target, with the label just inside it.
        Matrix4x4 saved = GUI.matrix;
        GUIUtility.RotateAroundPivot(_targetAngle, _targetPos);
        DrawOutlined(new Rect(_targetPos.x - 20f, _targetPos.y - 18f, 40f, 36f), ">", TargetColour, _arrowStyle);
        GUI.matrix = saved;

        DrawLabel(_targetPos - _targetDirection * 52f, _targetLabel, TargetColour);
    }

    // Four corner brackets around a point.
    private static void DrawBrackets(Vector2 p, float size, Color colour)
    {
        Texture2D tex = Texture2D.whiteTexture;
        float half = size * 0.5f, tick = Mathf.Min(10f, size * 0.3f), th = 2f;
        GUI.color = colour;
        GUI.DrawTexture(new Rect(p.x - half, p.y - half, tick, th), tex);              // top left
        GUI.DrawTexture(new Rect(p.x - half, p.y - half, th, tick), tex);
        GUI.DrawTexture(new Rect(p.x + half - tick, p.y - half, tick, th), tex);       // top right
        GUI.DrawTexture(new Rect(p.x + half - th, p.y - half, th, tick), tex);
        GUI.DrawTexture(new Rect(p.x - half, p.y + half - th, tick, th), tex);         // bottom left
        GUI.DrawTexture(new Rect(p.x - half, p.y + half - tick, th, tick), tex);
        GUI.DrawTexture(new Rect(p.x + half - tick, p.y + half - th, tick, th), tex);  // bottom right
        GUI.DrawTexture(new Rect(p.x + half - th, p.y + half - tick, th, tick), tex);
    }

    // A label centred on a point, kept on screen.
    private void DrawLabel(Vector2 centre, string text, Color colour)
    {
        Rect view = HudLayout.View;
        float x = Mathf.Clamp(centre.x, 190f, Mathf.Max(190f, view.width - 190f));
        float y = Mathf.Clamp(centre.y, 14f, Mathf.Max(14f, view.height - 14f));
        DrawOutlined(new Rect(x - 190f, y - 11f, 380f, 22f), text, colour, _labelStyle);
    }

    // Text with a dark outline, so it stays readable on a bright star as well as on black.
    private static void DrawOutlined(Rect r, string text, Color colour, GUIStyle style)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(r.x - 1f, r.y, r.width, r.height), text, style);
        GUI.Label(new Rect(r.x + 1f, r.y, r.width, r.height), text, style);
        GUI.Label(new Rect(r.x, r.y - 1f, r.width, r.height), text, style);
        GUI.Label(new Rect(r.x, r.y + 1f, r.width, r.height), text, style);
        GUI.color = colour;
        GUI.Label(r, text, style);
    }
}
