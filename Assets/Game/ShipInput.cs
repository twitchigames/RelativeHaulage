using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>The controls. Works with either Unity input system, so it does not matter which your project uses.</summary>
public enum Ctl
{
    PitchDown, PitchUp, YawLeft, YawRight, RollLeft, RollRight,
    ThrottleUp, ThrottleDown, ThrottleZero,
    PointPrograde, PointRetrograde,
    TimeSlower, TimeFaster,
    TargetAtNose, TargetNext, TargetPrevious, TargetClear,
    FilterToggle, FilterReset, Autopilot, BrakeToTarget, Comms,
    RearView, Help, Mute, DebugOverlay, LegacyComms
}

/// <summary>Keys the comms menu reads while it is open.</summary>
public enum MenuKey { Enter, Backspace, Escape, Tab, Max }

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
            case Ctl.TimeSlower: return Key.Comma;
            case Ctl.TimeFaster: return Key.Period;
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
            case Ctl.Mute: return Key.F2;
            case Ctl.DebugOverlay: return Key.F3;
            case Ctl.LegacyComms: return Key.P;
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
            case Ctl.TimeSlower: return KeyCode.Comma;
            case Ctl.TimeFaster: return KeyCode.Period;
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
            case Ctl.Mute: return KeyCode.F2;
            case Ctl.DebugOverlay: return KeyCode.F3;
            case Ctl.LegacyComms: return KeyCode.P;
            default: return KeyCode.Space;
        }
    }

    private static bool RawHeld(Ctl c) { return Input.GetKey(Map(c)); }
#endif

    // "Pressed" is worked out here, once per frame, from whether the key is held now and was not held last frame.
    // This means a single tap is always exactly one press, however many scripts ask about it in a frame.
    private const int Count = (int)Ctl.LegacyComms + 1;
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

    /// <summary>The number key (0 to 9) pressed this frame, or -1 if none was. Only the comms menu reads these.</summary>
    public static int PressedDigit()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb == null) return -1;
        for (int i = 0; i < 10; i++)
        {
            Key k = i == 0 ? Key.Digit0 : (Key)((int)Key.Digit1 + i - 1);   // the digit keys run 1 to 9, then 0
            if (kb[k].wasPressedThisFrame) return i;
        }
        return -1;
#else
        for (int i = 0; i < 10; i++) if (Input.GetKeyDown(KeyCode.Alpha0 + i)) return i;
        return -1;
#endif
    }

    /// <summary>The mouse position in screen pixels, with the origin at the bottom left.</summary>
    public static Vector2 MouseScreenPosition()
    {
#if ENABLE_INPUT_SYSTEM
        Mouse m = Mouse.current;
        return m != null ? m.position.ReadValue() : Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    /// <summary>True on the frame the left mouse button went down.</summary>
    public static bool PressedMouse()
    {
#if ENABLE_INPUT_SYSTEM
        Mouse m = Mouse.current;
        return m != null && m.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    /// <summary>The mouse wheel this frame: positive for up, zero if it did not move. Only the direction is given.</summary>
    public static int WheelSteps()
    {
#if ENABLE_INPUT_SYSTEM
        Mouse m = Mouse.current;
        return m != null ? (int)Mathf.Sign(m.scroll.ReadValue().y) * (Mathf.Abs(m.scroll.ReadValue().y) > 0.01f ? 1 : 0) : 0;
#else
        float y = Input.mouseScrollDelta.y;
        return Mathf.Abs(y) > 0.01f ? (int)Mathf.Sign(y) : 0;
#endif
    }

    /// <summary>True on the frame a comms menu key went down.</summary>
    public static bool PressedMenuKey(MenuKey key)
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb == null) return false;
        switch (key)
        {
            case MenuKey.Enter: return kb[Key.Enter].wasPressedThisFrame || kb[Key.NumpadEnter].wasPressedThisFrame;
            case MenuKey.Backspace: return kb[Key.Backspace].wasPressedThisFrame;
            case MenuKey.Escape: return kb[Key.Escape].wasPressedThisFrame;
            case MenuKey.Max: return kb[Key.Equals].wasPressedThisFrame || kb[Key.NumpadPlus].wasPressedThisFrame;   // the = and + key
            default: return kb[Key.Tab].wasPressedThisFrame;
        }
#else
        switch (key)
        {
            case MenuKey.Enter: return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            case MenuKey.Backspace: return Input.GetKeyDown(KeyCode.Backspace);
            case MenuKey.Escape: return Input.GetKeyDown(KeyCode.Escape);
            case MenuKey.Max: return Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus);   // the = and + key
            default: return Input.GetKeyDown(KeyCode.Tab);
        }
#endif
    }

    /// <summary>-1, 0 or +1 from a pair of keys.</summary>
    public static float Axis(Ctl negative, Ctl positive)
    {
        float v = 0f;
        if (Held(positive)) v += 1f;
        if (Held(negative)) v -= 1f;
        return v;
    }
}
