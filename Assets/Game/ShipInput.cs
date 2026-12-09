using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>The controls. Works with either Unity input system, so it does not matter which your project uses.</summary>
public enum Ctl
{
    PitchDown, PitchUp, YawLeft, YawRight, RollLeft, RollRight,
    ThrottleUp, ThrottleDown, ThrottleZero,
    PointPrograde, PointRetrograde, AutoBrake,
    TimeSlower, TimeFaster, ResetShip,
    TargetAtNose, TargetNext, TargetPrevious, TargetClear,
    FilterToggle, FilterReset, Autopilot, BrakeToTarget, Comms,
    RearView, Help, Mute
}

public static class ShipInput
{
    // To change a key, edit its line in the Map function below.
#if ENABLE_INPUT_SYSTEM
    private static Key Map(Ctl c)
    {
        switch (c)
        {
            case Ctl.PitchDown: return Key.W;
            case Ctl.PitchUp: return Key.S;
            case Ctl.YawLeft: return Key.A;
            case Ctl.YawRight: return Key.D;
            case Ctl.RollLeft: return Key.Q;
            case Ctl.RollRight: return Key.E;
            case Ctl.ThrottleUp: return Key.LeftShift;
            case Ctl.ThrottleDown: return Key.LeftCtrl;
            case Ctl.ThrottleZero: return Key.X;
            case Ctl.PointPrograde: return Key.F;
            case Ctl.PointRetrograde: return Key.B;
            case Ctl.AutoBrake: return Key.G;
            case Ctl.TimeSlower: return Key.Comma;
            case Ctl.TimeFaster: return Key.Period;
            case Ctl.ResetShip: return Key.R;
            case Ctl.TargetAtNose: return Key.T;
            case Ctl.TargetNext: return Key.RightBracket;
            case Ctl.TargetPrevious: return Key.LeftBracket;
            case Ctl.TargetClear: return Key.Y;
            case Ctl.FilterToggle: return Key.Z;
            case Ctl.FilterReset: return Key.U;
            case Ctl.Comms: return Key.C;
            case Ctl.Autopilot: return Key.N;
            case Ctl.BrakeToTarget: return Key.H;
            case Ctl.RearView: return Key.V;
            case Ctl.Help: return Key.F1;
            case Ctl.Mute: return Key.M;
            default: return Key.Space;
        }
    }

    private static bool RawHeld(Ctl c)
    {
        Keyboard kb = Keyboard.current;
        return kb != null && kb[Map(c)].isPressed;
    }
#else
    private static KeyCode Map(Ctl c)
    {
        switch (c)
        {
            case Ctl.PitchDown: return KeyCode.W;
            case Ctl.PitchUp: return KeyCode.S;
            case Ctl.YawLeft: return KeyCode.A;
            case Ctl.YawRight: return KeyCode.D;
            case Ctl.RollLeft: return KeyCode.Q;
            case Ctl.RollRight: return KeyCode.E;
            case Ctl.ThrottleUp: return KeyCode.LeftShift;
            case Ctl.ThrottleDown: return KeyCode.LeftControl;
            case Ctl.ThrottleZero: return KeyCode.X;
            case Ctl.PointPrograde: return KeyCode.F;
            case Ctl.PointRetrograde: return KeyCode.B;
            case Ctl.AutoBrake: return KeyCode.G;
            case Ctl.TimeSlower: return KeyCode.Comma;
            case Ctl.TimeFaster: return KeyCode.Period;
            case Ctl.ResetShip: return KeyCode.R;
            case Ctl.TargetAtNose: return KeyCode.T;
            case Ctl.TargetNext: return KeyCode.RightBracket;
            case Ctl.TargetPrevious: return KeyCode.LeftBracket;
            case Ctl.TargetClear: return KeyCode.Y;
            case Ctl.FilterToggle: return KeyCode.Z;
            case Ctl.FilterReset: return KeyCode.U;
            case Ctl.Comms: return KeyCode.C;
            case Ctl.Autopilot: return KeyCode.N;
            case Ctl.BrakeToTarget: return KeyCode.H;
            case Ctl.RearView: return KeyCode.V;
            case Ctl.Help: return KeyCode.F1;
            case Ctl.Mute: return KeyCode.M;
            default: return KeyCode.Space;
        }
    }

    private static bool RawHeld(Ctl c) { return Input.GetKey(Map(c)); }
#endif

    // "Pressed" is worked out here, once per frame, from whether the key is held now and was not held last frame.
    // This means a single tap is always exactly one press, however many scripts ask about it in a frame.
    private const int Count = (int)Ctl.Mute + 1;
    private static readonly bool[] _held = new bool[Count];
    private static readonly bool[] _pressed = new bool[Count];
    private static int _frame = -1;

    private static void Refresh()
    {
        if (_frame == Time.frameCount) return;
        _frame = Time.frameCount;
        for (int i = 0; i < Count; i++)
        {
            bool now = RawHeld((Ctl)i);
            _pressed[i] = now && !_held[i];
            _held[i] = now;
        }
    }

    public static bool Held(Ctl c) { Refresh(); return _held[(int)c]; }
    public static bool Pressed(Ctl c) { Refresh(); return _pressed[(int)c]; }

    /// <summary>-1, 0 or +1 from a pair of keys.</summary>
    public static float Axis(Ctl negative, Ctl positive)
    {
        float v = 0f;
        if (Held(positive)) v += 1f;
        if (Held(negative)) v -= 1f;
        return v;
    }
}
