using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The forward shield, as the player sees it. Gas and dust between the stars arrive at nearly the speed of light, and the
/// load on the shield grows with the Lorentz factor. Here that shows as flashes on the screen where particles strike:
/// rare sparks at about half the speed of light, a steady patter at mid speeds, and a continuous white glow near the
/// top speed. Nothing is drawn when looking back. All the numbers are in the inspector.
/// </summary>
public class ShieldEffect : MonoBehaviour
{
    [Header("Shield flashes")]
    [Tooltip("Enable Effect: Turns the whole effect on or off.")]
    public bool enableEffect = true;
    [Tooltip("Strength: Overall strength of the effect, 0 to 1. Lower it if the flashes are too much.")]
    [Range(0f, 1f)] public float strength = 1f;
    [Tooltip("Start Gamma: The Lorentz factor where the first impacts appear. 1.15 is about 0.5c.")]
    public float startGamma = 1.15f;
    [Tooltip("Flashes Per Second At Max: Impacts per second at top speed. Rises with the square of the load below that.")]
    public float flashesPerSecondAtMax = 400f;
    [Tooltip("Ripple Seconds: How long each impact ripple lasts, in seconds.")]
    public float rippleSeconds = 0.5f;
    [Tooltip("Max Ripple Pixels: Typical ripple size at top speed, in pixels. Individual impacts range from a fifth of this to twice this.")]
    public float maxRipplePixels = 70f;
    [Tooltip("Max Glow: How strong the steady glow gets at top speed, 0 to 1.")]
    [Range(0f, 1f)] public float maxGlow = 0.45f;
    [Tooltip("Spread Degrees: How far from the direction of travel the impacts spread, in degrees. Smaller packs them tighter around prograde.")]
    public float spreadDegrees = 22f;

    private const int Capacity = 800;
    private readonly Vector2[] _pos = new Vector2[Capacity];
    private readonly float[] _size = new float[Capacity];
    private readonly float[] _bright = new float[Capacity];
    private readonly float[] _born = new float[Capacity];
    private int _next, _count;

    private ShipController _ship;
    private SkyView _sky;
    private Texture2D _soft, _ring;
    private float _intensity;
    private float _carry;
    private bool _hasPrograde;
    private Vector2 _progradeScreen;
    private float _progradeFacing;   // 1 when the nose is on the direction of travel, falling to 0 at 90 degrees off

    [Header("Shield instruments")]
    [Tooltip("Atoms Per Cm3: Gas density of interstellar space, in hydrogen atoms per cubic centimetre. Sets the shield power readout.")]
    public float atomsPerCm3 = 1f;

    /// <summary>How squarely the nose faces the direction of travel: 1 dead on, 0 side-on or turned away.</summary>
    public float Facing { get; private set; }

    /// <summary>The shield load, 0 to 1. On a log scale of gamma, from the first impacts (startGamma) to the top speed.</summary>
    public float Load(double gamma, double maxGamma)
    {
        if (gamma <= startGamma) return 0f;
        double lo = System.Math.Log10(startGamma), hi = System.Math.Log10(System.Math.Max(maxGamma, startGamma * 1.01));
        return Mathf.Clamp01((float)((System.Math.Log10(gamma) - lo) / (hi - lo)));
    }

    /// <summary>Power arriving on the front of the shield, in watts per square metre: atoms swept up per second in the ship's
    /// frame times the kinetic energy each one carries, (gamma - 1) times the proton rest energy.</summary>
    public double PowerPerSquareMetre(double gamma)
    {
        return PowerSystem.ImpactPowerPerSquareMetre(gamma, atomsPerCm3);
    }

    private void Start()
    {
        _ship = GetComponent<ShipController>();
        _sky = GetComponent<SkyView>();
        const int size = 64;
        _soft = new Texture2D(size, size, TextureFormat.RGBA32, false);
        _soft.wrapMode = TextureWrapMode.Clamp;
        _soft.filterMode = FilterMode.Bilinear;
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01(1f - r);
                _soft.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        _soft.Apply();

        // A thin soft ring, for the ripple.
        const int rs = 128;
        _ring = new Texture2D(rs, rs, TextureFormat.RGBA32, false);
        _ring.wrapMode = TextureWrapMode.Clamp;
        _ring.filterMode = FilterMode.Bilinear;
        float rc = (rs - 1) * 0.5f;
        for (int y = 0; y < rs; y++)
            for (int x = 0; x < rs; x++)
            {
                float r = Mathf.Sqrt((x - rc) * (x - rc) + (y - rc) * (y - rc)) / rc;
                float d = Mathf.Abs(r - 0.78f) / 0.2f;
                float a = Mathf.Clamp01(1f - d);
                if (r > 1f) a = 0f;
                _ring.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
        _ring.Apply();
    }

    private void OnDestroy() { if (_soft != null) Destroy(_soft); if (_ring != null) Destroy(_ring); }

    // The direction the ship is travelling through the interstellar medium (at rest in the galaxy frame), in ship axes.
    private bool TravelDirection(out Vec3 travel)
    {
        travel = Vec3.Zero;
        Vec4 gal = _ship.Ship.ToShipFrame(new Vec4(1.0, 0.0, 0.0, 0.0));
        double sp = gal.Space.Length;
        if (sp < 1e-9) return false;
        travel = gal.Space * (-1.0 / sp);
        return true;
    }

    private bool ToScreen(Vec3 d, out Vector2 p)
    {
        p = Vector2.zero;
        if (d.Z >= -1e-6) return false;   // forward is -z
        Rect view = HudLayout.View;   // positions are local to the main-view window
        float w = view.width, h = view.height;
        float fov = _sky != null ? _sky.verticalFovDegrees : 90f;
        float f = (h * 0.5f) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        p = new Vector2(w * 0.5f + (float)(d.X / -d.Z) * f, h * 0.5f - (float)(d.Y / -d.Z) * f);
        return true;
    }

    private void Update()
    {
        _intensity = 0f;
        _hasPrograde = false;
        Facing = 0f;
        if (_ship == null || _ship.Ship == null) return;

        double g = _ship.Ship.Gamma;
        Vec3 dir0;
        if (TravelDirection(out dir0)) Facing = Mathf.Clamp01((float)(-dir0.Z));   // only the flashes use this

        if (!enableEffect) return;
        if (ShipInput.Held(Ctl.RearView)) return;
        if (g <= startGamma) return;

        // Where the impacts come from: the direction of travel. When the nose is turned away from it, for example flipped
        // for the reverse burn, the shield is not facing the oncoming gas and nothing shows.
        Vec3 travel;
        if (!TravelDirection(out travel)) return;
        _progradeFacing = Mathf.Clamp01((float)(-travel.Z));   // cos of the angle between the nose and prograde
        if (_progradeFacing <= 0.05f) return;
        if (!ToScreen(travel, out _progradeScreen)) return;
        _hasPrograde = true;

        double lo = System.Math.Log10(startGamma), hi = System.Math.Log10(System.Math.Max(_ship.maxGamma, startGamma * 1.01));
        _intensity = Mathf.Clamp01((float)((System.Math.Log10(g) - lo) / (hi - lo))) * strength;

        float rate = flashesPerSecondAtMax * _intensity * _intensity * _progradeFacing;
        _carry += rate * Time.unscaledDeltaTime;
        int n = Mathf.Min((int)_carry, 40);
        _carry -= (int)_carry;
        for (int k = 0; k < n; k++) Spawn(travel);
    }

    private float Gaussian()
    {
        float u = Mathf.Max(1e-6f, Random.value), v = Random.value;
        return Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(2f * Mathf.PI * v);
    }

    private void Spawn(Vec3 travel)
    {
        Rect view = HudLayout.View;
        float w = view.width, h = view.height;

        // An angle off the direction of travel, mostly small. Impacts further out are fainter.
        float theta = Mathf.Abs(Gaussian()) * spreadDegrees * Mathf.Deg2Rad * Mathf.Lerp(0.6f, 1.3f, _intensity);
        theta = Mathf.Min(theta, 1.4f);
        float az = Random.value * Mathf.PI * 2f;
        Vec3 u = System.Math.Abs(travel.Y) < 0.9 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0);
        Vec3 p1 = new Vec3(travel.Y * u.Z - travel.Z * u.Y, travel.Z * u.X - travel.X * u.Z, travel.X * u.Y - travel.Y * u.X);
        p1 = p1 / p1.Length;
        Vec3 p2 = new Vec3(travel.Y * p1.Z - travel.Z * p1.Y, travel.Z * p1.X - travel.X * p1.Z, travel.X * p1.Y - travel.Y * p1.X);
        Vec3 dir = travel * Mathf.Cos(theta) + (p1 * Mathf.Cos(az) + p2 * Mathf.Sin(az)) * Mathf.Sin(theta);
        Vector2 pos;
        if (!ToScreen(dir, out pos)) return;
        if (pos.x < -50f || pos.x > w + 50f || pos.y < -50f || pos.y > h + 50f) return;

        float falloff = Mathf.Exp(-(theta * theta) / (2f * 0.5f * 0.5f));   // fainter away from prograde
        float size = Mathf.Lerp(0.15f, 1f, _intensity) * maxRipplePixels * Mathf.Pow(10f, Random.Range(-0.7f, 0.35f));
        float bright = Mathf.Lerp(0.35f, 1f, _intensity) * (0.4f + 0.6f * Random.value) * falloff;
        if (Random.value < 0.01f + 0.02f * _intensity) { size *= 2.5f; bright = Mathf.Max(bright, 0.8f * falloff); }   // the odd hard strike
        if (bright < 0.02f) return;
        ShipAudio.Impact(bright * (0.35f + 0.65f * _intensity) / Mathf.Sqrt(1f + 0.02f * flashesPerSecondAtMax * _intensity * _intensity), Mathf.Clamp01(size / (maxRipplePixels * 2.5f)));

        int i = _next;
        _pos[i] = pos; _size[i] = size; _bright[i] = bright; _born[i] = Time.unscaledTime;
        _next = (_next + 1) % Capacity;
        _count = Mathf.Min(Capacity, _count + 1);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!enableEffect || _soft == null) return;
        GUI.depth = 1;   // in front of the sky, behind the HUD
        Rect view = HudLayout.View;
        GUI.BeginClip(view);   // the flashes stay inside the window
        Color old = GUI.color;

        // The steady glow, building from about the middle of the speed range, centred on the direction of travel.
        float glow = maxGlow * Mathf.Pow(_intensity, 2.5f) * _progradeFacing;
        if (glow > 0.003f && _hasPrograde)
        {
            glow *= 0.88f + 0.12f * Mathf.PerlinNoise(Time.unscaledTime * 18f, 0.37f);
            float diag = Mathf.Sqrt(view.width * view.width + view.height * view.height);
            Color gc = Color.Lerp(new Color(0.55f, 0.75f, 1f), Color.white, _intensity);
            gc.a = glow;
            GUI.color = gc;
            float r = diag * 0.7f;
            GUI.DrawTexture(new Rect(_progradeScreen.x - r, _progradeScreen.y - r, r * 2f, r * 2f), _soft);
        }

        Color tint = Color.Lerp(new Color(0.6f, 0.8f, 1f), Color.white, _intensity);
        for (int k = 0; k < _count; k++)
        {
            float age = Time.unscaledTime - _born[k];
            if (age < 0f || age > rippleSeconds) continue;
            float t = age / rippleSeconds;   // 0 at impact, 1 when gone

            // The impact spot: bright, small, gone in the first third.
            if (t < 0.35f)
            {
                float a = 1f - t / 0.35f;
                float s0 = _size[k] * 0.35f;
                tint.a = Mathf.Clamp01(_bright[k] * a);
                GUI.color = tint;
                GUI.DrawTexture(new Rect(_pos[k].x - s0 * 0.5f, _pos[k].y - s0 * 0.5f, s0, s0), _soft);
            }

            // The ripple: a ring that spreads outward and fades.
            float rs = _size[k] * (0.25f + 0.95f * Mathf.Sqrt(t));
            tint.a = Mathf.Clamp01(_bright[k] * 0.8f * (1f - t) * (1f - t));
            GUI.color = tint;
            GUI.DrawTexture(new Rect(_pos[k].x - rs, _pos[k].y - rs, rs * 2f, rs * 2f), _ring);
        }
        GUI.color = old;
        GUI.EndClip();
    }
}
