using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>The controls. They use Unity's Input System package; the project is set to use only that.</summary>
public enum Ctl
{
    PitchDown, PitchUp, YawLeft, YawRight, RollLeft, RollRight,
    ThrottleUp, ThrottleDown, ThrottleZero,
    PointPrograde, PointRetrograde,
    TimeSlower, TimeFaster,
    TargetAtNose, TargetNext, TargetPrevious, TargetClear,
    FilterToggle, FilterReset, AutopilotMenu, Comms,
    ReactionForward, ReactionBack, ReactionLeft, ReactionRight, ReactionUp, ReactionDown,
    RearView, Help, Mute, DebugOverlay
}

/// <summary>Keys the comms menu reads while it is open.</summary>
public enum MenuKey { Enter, Backspace, Escape, Tab, Max }

public static class ShipInput
{
    // To change a key, edit its line in the Map function below.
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
            case Ctl.AutopilotMenu: return Key.P;
            case Ctl.ReactionForward: return Key.H;
            case Ctl.ReactionBack: return Key.N;
            case Ctl.ReactionLeft: return Key.J;
            case Ctl.ReactionRight: return Key.L;
            case Ctl.ReactionUp: return Key.I;
            case Ctl.ReactionDown: return Key.K;
            case Ctl.RearView: return Key.V;
            case Ctl.Help: return Key.F1;
            case Ctl.Mute: return Key.F2;
            case Ctl.DebugOverlay: return Key.F3;
            default: throw new ArgumentOutOfRangeException("c", c, "No key is mapped for this control. Add it to ShipInput.Map.");
        }
    }

    private static bool RawHeld(Ctl c)
    {
        Key key = Map(c);   // looked up first so an unmapped control throws even when no keyboard is plugged in
        Keyboard kb = Keyboard.current;
        return kb != null && kb[key].isPressed;
    }

    // "Pressed" is worked out here, once per frame, from whether the key is held now and was not held last frame.
    // This means a single tap is always exactly one press, however many scripts ask about it in a frame.
    private static readonly int Count = Enum.GetValues(typeof(Ctl)).Length;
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
        Keyboard kb = Keyboard.current;
        if (kb == null) return -1;
        for (int i = 0; i < 10; i++)
        {
            Key k = i == 0 ? Key.Digit0 : (Key)((int)Key.Digit1 + i - 1);   // the digit keys run 1 to 9, then 0
            if (kb[k].wasPressedThisFrame) return i;
        }
        return -1;
    }

    /// <summary>The mouse position in screen pixels, with the origin at the bottom left.</summary>
    public static Vector2 MouseScreenPosition()
    {
        Mouse m = Mouse.current;
        return m != null ? m.position.ReadValue() : Vector2.zero;
    }

    /// <summary>True on the frame the left mouse button went down.</summary>
    public static bool PressedMouse()
    {
        Mouse m = Mouse.current;
        return m != null && m.leftButton.wasPressedThisFrame;
    }

    /// <summary>The mouse wheel this frame: positive for up, zero if it did not move. Only the direction is given.</summary>
    public static int WheelSteps()
    {
        Mouse m = Mouse.current;
        if (m == null) return 0;
        float y = m.scroll.ReadValue().y;
        return Mathf.Abs(y) > 0.01f ? (int)Mathf.Sign(y) : 0;
    }

    /// <summary>True on the frame a comms menu key went down.</summary>
    public static bool PressedMenuKey(MenuKey key)
    {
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
