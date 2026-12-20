using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Keeps the graphics card calm while designing. It never draws more pictures than the screen can show, and far fewer while
/// the player does nothing. The mouse and the keys are still read all the time, so the first movement is seen at once.
/// </summary>
public sealed class DesignerPace : IDisposable
{
    private const float QuietAfter = 1f;   // seconds without any input
    private const int QuietInterval = 4, AwayInterval = 12;   // draw one picture in so many
    private const int QuietRate = 60;                         // how often a second the input is read then

    private readonly int _syncBefore = QualitySettings.vSyncCount, _rateBefore = Application.targetFrameRate;
    private float _lastInput;

    /// <summary>Call once a frame. isMoving tells that something moves by itself.</summary>
    public void Update(bool isMoving)
    {
        if (isMoving || HasInput()) _lastInput = Time.unscaledTime;
        bool isQuiet = Time.unscaledTime - _lastInput > QuietAfter;
        // Waiting for the screen only slows down pictures that are drawn. Between them, a fixed rate has to do it.
        QualitySettings.vSyncCount = isQuiet ? 0 : 1;
        Application.targetFrameRate = QuietRate;
        OnDemandRendering.renderFrameInterval = !isQuiet ? 1 : Application.isFocused ? QuietInterval : AwayInterval;
    }

    private static bool HasInput()
    {
        Mouse mouse = Mouse.current;
        Keyboard keys = Keyboard.current;
        return (keys != null && keys.anyKey.isPressed) || (mouse != null && (mouse.delta.ReadValue() != Vector2.zero || mouse.scroll.ReadValue() != Vector2.zero
            || mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed));
    }

    public void Dispose()
    {
        OnDemandRendering.renderFrameInterval = 1;
        QualitySettings.vSyncCount = _syncBefore;
        Application.targetFrameRate = _rateBefore;
    }
}
