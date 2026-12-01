using System.Numerics;
using System.Runtime.CompilerServices;

namespace PadForge.Core;

/// <summary>Semantic buttons of the normalized pad. Bit index in <see cref="PadState.Buttons"/>.</summary>
public enum PadButton
{
    South = 0,        // Xbox A, PS Cross
    East = 1,         // Xbox B, PS Circle
    West = 2,         // Xbox X, PS Square
    North = 3,        // Xbox Y, PS Triangle
    LeftShoulder = 4, // LB / L1
    RightShoulder = 5,// RB / R1
    Back = 6,         // Back/View / Share/Create
    Start = 7,        // Start/Menu / Options
    LeftStick = 8,    // LS / L3
    RightStick = 9,   // RS / R3
    Guide = 10,       // Xbox / PS
    DpadUp = 11,
    DpadDown = 12,
    DpadLeft = 13,
    DpadRight = 14,
    Touchpad = 15,    // PS touchpad click
    Misc = 16,        // Xbox Share / DualSense Mic
    Paddle1 = 17,
    Paddle2 = 18,
    Paddle3 = 19,
    Paddle4 = 20,
    // 21..31 — generic extra buttons (DirectInput devices with many buttons)
}

/// <summary>Signed axes in −1..1. Y axes: positive = up.</summary>
public enum PadAxis
{
    LeftX = 0,
    LeftY = 1,
    RightX = 2,
    RightY = 3,
    Aux0 = 4,
    Aux1 = 5,
    Aux2 = 6,
    Aux3 = 7,
}

/// <summary>Unsigned triggers in 0..1.</summary>
public enum PadTrigger
{
    Left = 0,
    Right = 1,
}

[InlineArray(PadState.AxisCount)]
public struct AxisBuffer
{
    private float _element;
}

public struct TouchPoint
{
    public bool Active;
    public byte Id;
    /// <summary>Normalized 0..1 across the touchpad surface.</summary>
    public float X, Y;
}

/// <summary>
/// Normalized pad state shared by every input reader and output backend.
/// Value type with no heap references — safe to copy in the hot loop.
/// </summary>
public struct PadState
{
    public const int ButtonCount = 32;
    public const int AxisCount = 8;
    public const int TriggerCount = 2;

    public uint Buttons;
    public AxisBuffer Axes;
    public float LeftTrigger;
    public float RightTrigger;

    /// <summary>Angular velocity, deg/s.</summary>
    public Vector3 Gyro;
    /// <summary>Acceleration, g.</summary>
    public Vector3 Accel;
    public TouchPoint Touch0;
    public TouchPoint Touch1;

    /// <summary>Battery level 0..1, or null when unknown.</summary>
    public float? Battery;

    public readonly bool IsPressed(PadButton b) => (Buttons & (1u << (int)b)) != 0;
    public readonly bool IsPressed(int bit) => (Buttons & (1u << bit)) != 0;

    public void Set(PadButton b, bool pressed) => Set((int)b, pressed);

    public void Set(int bit, bool pressed)
    {
        if (pressed) Buttons |= 1u << bit;
        else Buttons &= ~(1u << bit);
    }

    public readonly float Get(PadAxis a) => Axes[(int)a];
    public void Set(PadAxis a, float v) => Axes[(int)a] = Math.Clamp(v, -1f, 1f);

    public readonly float Get(PadTrigger t) => t == PadTrigger.Left ? LeftTrigger : RightTrigger;

    public void Set(PadTrigger t, float v)
    {
        v = Math.Clamp(v, 0f, 1f);
        if (t == PadTrigger.Left) LeftTrigger = v;
        else RightTrigger = v;
    }
}
