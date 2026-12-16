using UnityEngine;

/// <summary>One time-rate preset: how many seconds of ship time pass per real second, what it is called, and the HUD colour it tints.</summary>
public readonly struct TimeRate
{
    public readonly double SecondsPerSecond;
    public readonly string Label;
    public readonly Color Colour;

    public TimeRate(double secondsPerSecond, string label, Color colour)
    {
        SecondsPerSecond = secondsPerSecond;
        Label = label;
        Colour = colour;
    }
}

/// <summary>The time-rate presets, slowest first. To add a rate, add a line here; nothing else needs to change.</summary>
public static class TimeRates
{
    public static readonly TimeRate[] All =
    {
        new TimeRate(1.0,        "1:1 (real time)", new Color32(0x1b, 0x8f, 0x5e, 255)),
        new TimeRate(10.0,       "x10",             new Color32(0x24, 0xf2, 0x8b, 255)),
        new TimeRate(100.0,      "x100",            new Color32(0x24, 0xf2, 0x24, 255)),
        new TimeRate(1000.0,     "x1000",           new Color32(0x8b, 0xf2, 0x24, 255)),
        new TimeRate(3600.0,     "1 s = 1 hour",    new Color32(0xf2, 0xf2, 0x24, 255)),
        new TimeRate(86400.0,    "1 s = 1 day",     new Color32(0xf2, 0xae, 0x24, 255)),
        new TimeRate(604800.0,   "1 s = 1 week",    new Color32(0xf2, 0x69, 0x24, 255)),
        new TimeRate(2629800.0,  "1 s = 1 month",   new Color32(0xf2, 0x24, 0x24, 255)),
        new TimeRate(31557600.0, "1 s = 1 year",    new Color32(0xf2, 0x24, 0xae, 255)),
    };
}
