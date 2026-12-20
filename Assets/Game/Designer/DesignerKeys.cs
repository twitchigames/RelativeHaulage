using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// Reads the keyboard. Unity names keys after their place on an American keyboard, where a German one has Y in the place of Z.
/// Letters are looked up by what is printed on them, so that Control and Z is the same for everyone.
/// </summary>
public sealed class DesignerKeys
{
    private readonly Dictionary<Key, KeyControl> _letters = new Dictionary<Key, KeyControl>();
    private Keyboard _keyboard;
    private string _layout;

    public static bool IsControlDown { get { return IsDown(Key.LeftCtrl, Key.RightCtrl) || IsDown(Key.LeftMeta, Key.RightMeta); } }
    public static bool IsShiftDown { get { return IsDown(Key.LeftShift, Key.RightShift); } }

    private static bool IsDown(Key left, Key right) { return Keyboard.current != null && (Keyboard.current[left].isPressed || Keyboard.current[right].isPressed); }

    /// <summary>Whether one of these keys went down in this frame.</summary>
    public bool WasPressed(params Key[] keys)
    {
        if (Keyboard.current == null) return false;
        foreach (Key key in keys) if (Find(key).wasPressedThisFrame) return true;
        return false;
    }

    private KeyControl Find(Key key)
    {
        Keyboard now = Keyboard.current;
        if (key < Key.A || key > Key.Z) return now[key];
        if (now != _keyboard || now.keyboardLayout != _layout)
        {
            _letters.Clear();
            _keyboard = now;
            _layout = now.keyboardLayout;
        }
        KeyControl found;
        if (!_letters.TryGetValue(key, out found)) _letters[key] = found = now.FindKeyOnCurrentKeyboardLayout(key.ToString()) ?? now[key];
        return found;
    }
}
