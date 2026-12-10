using UnityEngine;
using RelativisticTrader.Core;

/// <summary>
/// The ship's sound, made up in code so no audio files are needed. A low rumble for the drive that follows the thrust,
/// and short electronic pings for particles striking the shield. Mute with F2. All volumes are in the inspector.
/// </summary>
public class ShipAudio : MonoBehaviour
{
    [Header("Sound")]
    [Tooltip("Enable Audio")]
    public bool enableAudio = true;
    [Tooltip("Master Volume")]
    [Range(0f, 1f)] public float masterVolume = 0.8f;
    [Range(0f, 1f)] [Tooltip("Engine Volume")] public float engineVolume = 0.7f;
    [Range(0f, 1f)] [Tooltip("Impact Volume")] public float impactVolume = 0.5f;
    [Range(0f, 1f)] [Tooltip("Alarm Volume: Loudness of the power alarm, 0 to 1.")] public float alarmVolume = 0.35f;
    [Tooltip("Rumble Hz: Rumble pitch in hertz at low thrust. It climbs a little with thrust.")]
    public float rumbleHz = 38f;
    [Tooltip("Extra Hits Per Second At Max: How many extra unseen hits per second at top speed, heard when the nose is turned away from the direction of travel.")]
    public float extraHitsPerSecondAtMax = 200f;
    [Range(0f, 1f)] [Tooltip("Sizzle Volume: Level of the continuous shield sizzle that builds up at high speed.")] public float sizzleVolume = 0.6f;

    private static ShipAudio _instance;

    private ShipController _ship;
    private AudioSource _source;
    private int _sampleRate = 48000;
    private bool _muted;

    // Written on the main thread, read on the audio thread. Plain floats are safe enough for these.
    private volatile float _thrust;
    private volatile float _load;   // shield load 0 to 1, whichever way the nose points
    private ShieldEffect _shield;
    private float _extraCarry;
    private volatile int _alarm;    // 0 none, 1 the capacitor is covering an overdraw, 2 safe mode
    private float _alarmPhase, _alarmClock;

    // Pings waiting to be started: a small ring buffer filled by the main thread, drained by the audio thread.
    private const int QueueSize = 128;
    private readonly float[] _qLoud = new float[QueueSize];
    private readonly float[] _qPitch = new float[QueueSize];
    private readonly int[] _qDelay = new int[QueueSize];
    private int _qWrite, _qRead;
    private readonly object _lock = new object();

    // Audio thread state.
    private const int Voices = 64;
    private readonly float[] _vFreq = new float[Voices];    // current frequency, falling as the zap goes
    private readonly float[] _vSweep = new float[Voices];   // multiplier per sample that pulls the frequency down
    private readonly float[] _vFloor = new float[Voices];   // where the sweep stops
    private readonly float[] _vPhase = new float[Voices];
    private readonly float[] _vIndex = new float[Voices];   // how metallic: depth of the frequency modulation
    private readonly float[] _vAmp = new float[Voices];
    private readonly float[] _vDecay = new float[Voices];
    private readonly float[] _vClick = new float[Voices];   // a brief crackle at the start
    private readonly float[] _vThump = new float[Voices];   // a low thud under the big hits
    private readonly int[] _vWait = new int[Voices];        // samples before the zap begins
    private float _sizzleAmp, _sizzleLow, _sizzleHigh, _flutter, _flutterTarget;
    private int _flutterCount;
    private float _engineAmp, _phaseA, _phaseB, _phaseC, _phaseWhir, _lowpass, _wobblePhase, _vibratoPhase;
    private uint _noise = 2463534242u;

    /// <summary>Start a ping. Loudness 0 to 1; size 0 to 1 (bigger impacts are lower and longer). Safe to call from the main thread.</summary>
    public static void Impact(float loudness, float size)
    {
        if (_instance == null || !_instance.enableAudio || _instance._muted) return;
        _instance.Enqueue(Mathf.Clamp01(loudness), Mathf.Clamp01(size));
    }

    private void Enqueue(float loud, float size)
    {
        lock (_lock)
        {
            int next = (_qWrite + 1) % QueueSize;
            if (next == _qRead) return;   // full: drop it
            _qLoud[_qWrite] = loud;
            _qPitch[_qWrite] = size;
            // Spread the start over the next few hundredths of a second, so hits that arrive together in a frame do not
            // land as one tick. That is what lets them overlap and layer instead of coming one after another.
            _qDelay[_qWrite] = Random.Range(0, (int)(0.035f * _sampleRate));
            _qWrite = next;
        }
    }

    private void Start()
    {
        _instance = this;
        _ship = GetComponent<ShipController>();
        _sampleRate = AudioSettings.outputSampleRate;
        _source = gameObject.AddComponent<AudioSource>();
        _source.spatialBlend = 0f;
        _source.loop = true;
        _source.playOnAwake = false;
        // A one second clip that the engine fills as it plays, which lets us make the sound in code.
        AudioClip clip = AudioClip.Create("ShipSound", _sampleRate, 2, _sampleRate, true, OnRead);
        _source.clip = clip;
        _source.Play();
    }

    private void OnDestroy() { if (_instance == this) _instance = null; }

    private void Update()
    {
        if (ShipInput.Pressed(Ctl.Mute)) _muted = !_muted;

        float thrust = 0f;
        if (_ship != null && _ship.Ship != null && _ship.maxAccelerationG > 0f)
            thrust = Mathf.Clamp01((float)(System.Math.Abs(_ship.AccelerationG) / _ship.maxAccelerationG));
        _thrust = (enableAudio && !_muted) ? thrust : 0f;

        // Shield load drives a steady sizzle under the pings, and hits that happen while the nose is turned away (the flashes
        // are only drawn where you are looking, but the shield is still being struck).
        if (_shield == null) _shield = GetComponent<ShieldEffect>();
        float load = 0f;
        if (_shield != null && _ship != null && _ship.Ship != null)
        {
            load = _shield.Load(_ship.Ship.Gamma, _ship.maxGamma);
            float unseen = 1f - _shield.Facing;
            if (enableAudio && !_muted && load > 0f && unseen > 0.05f)
            {
                _extraCarry += extraHitsPerSecondAtMax * load * load * unseen * Time.unscaledDeltaTime;
                int n = Mathf.Min((int)_extraCarry, 30);
                _extraCarry -= (int)_extraCarry;
                for (int k = 0; k < n; k++) Enqueue(Random.Range(0.15f, 0.7f) * (0.4f + 0.6f * load), Random.value * Random.value);
            }
        }
        _load = (enableAudio && !_muted) ? load : 0f;
        int alarmNow = 0;
        if (_ship != null && _ship.Power != null)
            alarmNow = _ship.Power.State == PowerState.CapacitorDraw ? 1 : _ship.Power.State == PowerState.SafeMode ? 2 : 0;
        _alarm = (enableAudio && !_muted) ? alarmNow : 0;
        if (_source != null) _source.volume = (enableAudio && !_muted) ? masterVolume : 0f;
    }

    // Runs on the audio thread. Fills data with interleaved stereo samples.
    private void OnRead(float[] data)
    {
        // Start any waiting pings.
        lock (_lock)
        {
            while (_qRead != _qWrite)
            {
                StartVoice(_qLoud[_qRead], _qPitch[_qRead], _qDelay[_qRead]);
                _qRead = (_qRead + 1) % QueueSize;
            }
        }

        float target = _thrust;
        float eng = engineVolume, imp = impactVolume;
        float dt = 1f / _sampleRate;
        float tau = 2f * Mathf.PI;

        for (int i = 0; i < data.Length; i += 2)
        {
            // Engine: a smooth low drone made of a few slightly detuned tones that beat against each other, with a soft
            // whir that climbs with thrust. Only a trace of noise, so it sounds like machinery and not wind.
            _engineAmp += (target - _engineAmp) * 0.0003f;
            float f0 = rumbleHz * (1f + 0.6f * _engineAmp);
            _phaseA += f0 * dt;           if (_phaseA > 1f) _phaseA -= 1f;
            _phaseB += f0 * 1.007f * dt;  if (_phaseB > 1f) _phaseB -= 1f;
            _phaseC += f0 * 0.5f * dt;    if (_phaseC > 1f) _phaseC -= 1f;
            _wobblePhase += 0.9f * dt;    if (_wobblePhase > 1f) _wobblePhase -= 1f;
            _vibratoPhase += 5.0f * dt;   if (_vibratoPhase > 1f) _vibratoPhase -= 1f;
            float swell = 0.85f + 0.15f * Mathf.Sin(_wobblePhase * tau);

            float drone = Mathf.Sin(_phaseA * tau) * 0.45f
                        + Mathf.Sin(_phaseB * tau) * 0.45f
                        + Mathf.Sin(_phaseC * tau) * 0.55f
                        + Mathf.Sin(_phaseA * tau * 2f) * 0.18f
                        + Mathf.Sin(_phaseB * tau * 3f) * 0.08f;

            // The whir: a quiet tone from about 140 Hz up to about 330 Hz with a little vibrato, fading in as thrust rises.
            float whirHz = (140f + 190f * _engineAmp) * (1f + 0.012f * Mathf.Sin(_vibratoPhase * tau));
            _phaseWhir += whirHz * dt; if (_phaseWhir > 1f) _phaseWhir -= 1f;
            float whir = Mathf.Sin(_phaseWhir * tau) * 0.5f + Mathf.Sin(_phaseWhir * tau * 2f) * 0.12f;
            whir *= _engineAmp * _engineAmp * 0.25f;

            _noise ^= _noise << 13; _noise ^= _noise >> 17; _noise ^= _noise << 5;
            float white = (_noise / 2147483648f) - 1f;
            _lowpass += (white - _lowpass) * 0.006f;   // very low, felt more than heard
            float engine = (drone * swell + whir + _lowpass * 0.6f) * _engineAmp * eng * 0.38f;

            // Shield zaps: a fast downward chirp with some metallic shimmer, a tiny crackle and a thud for big hits.
            float zaps = 0f;
            for (int v = 0; v < Voices; v++)
            {
                float a = _vAmp[v];
                if (a < 0.0005f) continue;
                if (_vWait[v] > 0) { _vWait[v]--; continue; }
                float fr = _vFreq[v];
                _vPhase[v] += fr * dt; if (_vPhase[v] > 1f) _vPhase[v] -= 1f;
                float p = _vPhase[v] * tau;
                float s = Mathf.Sin(p + _vIndex[v] * Mathf.Sin(p * 1.5f));
                float click = 0f;
                if (_vClick[v] > 0.001f)
                {
                    _noise ^= _noise << 13; _noise ^= _noise >> 17; _noise ^= _noise << 5;
                    click = ((_noise / 2147483648f) - 1f) * _vClick[v];
                    _vClick[v] *= 0.985f;
                }
                float thump = 0f;
                if (_vThump[v] > 0.001f)
                {
                    thump = Mathf.Sin(_vPhase[v] * tau * 0.06f) * _vThump[v];
                    _vThump[v] *= 0.9992f;
                }
                zaps += (s * 0.6f + click * 0.5f) * a + thump;
                _vAmp[v] = a * _vDecay[v];
                if (fr > _vFloor[v]) _vFreq[v] = fr * _vSweep[v];
                _vIndex[v] *= 0.9996f;
            }
            zaps *= imp * 0.3f;

            // The shield sizzle: a band of crackling noise whose level and flutter rise steeply with the shield load, so that
            // near top speed the individual zaps sit on a bed of continuous energy.
            float ld = _load;
            _sizzleAmp += (ld * ld - _sizzleAmp) * 0.0004f;
            if (--_flutterCount <= 0) { _flutterCount = 300 + (int)(_noise & 0x3FF); _flutterTarget = 0.5f + 0.5f * ((_noise >> 10 & 0xFFFF) / 65535f); }
            _flutter += (_flutterTarget - _flutter) * 0.01f;
            _noise ^= _noise << 13; _noise ^= _noise >> 17; _noise ^= _noise << 5;
            float nz = (_noise / 2147483648f) - 1f;
            _sizzleLow += (nz - _sizzleLow) * 0.03f;
            _sizzleHigh += (nz - _sizzleHigh) * 0.35f;
            float sizzle = (_sizzleHigh - _sizzleLow) * _sizzleAmp * _flutter * sizzleVolume * imp * 0.55f;

            // Power alarm: slow beeps while the capacitor covers an overdraw, fast two-tone beeps in safe mode.
            float alarm = 0f;
            int al = _alarm;
            if (al > 0)
            {
                _alarmClock += dt;
                float period = al == 1 ? 1.0f : 0.4f;
                if (_alarmClock > period) _alarmClock -= period;
                float on = _alarmClock < period * 0.35f ? 1f : 0f;
                float hz = al == 1 ? 880f : (_alarmClock < period * 0.175f ? 1200f : 800f);
                _alarmPhase += hz * dt; if (_alarmPhase > 1f) _alarmPhase -= 1f;
                alarm = Mathf.Sin(_alarmPhase * tau) * on * alarmVolume * 0.4f;
            }

            float mix = engine + zaps + sizzle + alarm;
            if (mix > 1f) mix = 1f; else if (mix < -1f) mix = -1f;
            data[i] = mix;
            data[i + 1] = mix;
        }
    }

    private void StartVoice(float loud, float size, int delay)
    {
        // Take a free voice, or the quietest one.
        int pick = 0; float quietest = float.MaxValue;
        for (int v = 0; v < Voices; v++)
        {
            if (_vAmp[v] < 0.0005f) { pick = v; quietest = -1f; break; }
            if (_vAmp[v] < quietest) { quietest = _vAmp[v]; pick = v; }
        }
        _noise ^= _noise << 13; _noise ^= _noise >> 17; _noise ^= _noise << 5;
        float r = (_noise & 0xFFFF) / 65535f;

        // Small hits: a short, high, bright zip. Big hits: a lower, longer zap with a thud under it.
        float start = Mathf.Lerp(4200f, 1500f, size) * (0.85f + 0.3f * r);
        float end = start * Mathf.Lerp(0.18f, 0.3f, size);
        float sweepSeconds = Mathf.Lerp(0.035f, 0.11f, size);
        float seconds = Mathf.Lerp(0.07f, 0.26f, size);

        _vWait[pick] = delay;
        _vFreq[pick] = start;
        _vFloor[pick] = end;
        _vSweep[pick] = Mathf.Exp(Mathf.Log(end / start) / (sweepSeconds * _sampleRate));
        _vPhase[pick] = 0f;
        _vIndex[pick] = Mathf.Lerp(1.6f, 3.0f, size);
        _vAmp[pick] = loud;
        _vDecay[pick] = Mathf.Exp(-6.9f / (seconds * _sampleRate));   // down 60 dB over the zap
        _vClick[pick] = 0.8f;
        _vThump[pick] = size > 0.5f ? loud * (size - 0.5f) * 1.2f : 0f;
    }
}
