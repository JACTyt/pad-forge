using PadForge.Core;
using PadForge.Core.Feedback;
using Viiper.Client.Devices.Ns2pro;
using Ns2Output = Viiper.Client.Devices.Ns2pro.Output;

namespace PadForge.Engine.Output;

/// <summary>
/// <see cref="PadState"/> ↔ VIIPER Nintendo Switch 2 Pro Controller packets. Pure; unit-tested.
/// Buttons are positional, as everywhere in PadForge: South → B, East → A, West → Y, North → X (Nintendo layout).
/// </summary>
public static class Switch2ProReports
{
    /// <summary>
    /// Raw stick Y grows upwards on Nintendo controllers (0 = down, 0xFFF = up). The VIIPER docs don't state the sign —
    /// flip here if a real device shows inverted Y.
    /// </summary>
    public const bool StickYUp = true;

    private const float DigitalTriggerThreshold = 0.1f;
    private const float StickCenter = 0x800;
    private const float StickRange = 0x7FF;

    private static readonly (PadButton From, Button To)[] ButtonMap =
    [
        (PadButton.South, Button.B),
        (PadButton.East, Button.A),
        (PadButton.West, Button.Y),
        (PadButton.North, Button.X),
        (PadButton.LeftShoulder, Button.L),
        (PadButton.RightShoulder, Button.R),
        (PadButton.Back, Button.Minus),
        (PadButton.Start, Button.Plus),
        (PadButton.LeftStick, Button.LeftStick),
        (PadButton.RightStick, Button.RightStick),
        (PadButton.Guide, Button.Home),
        (PadButton.Misc, Button.Capture),
        (PadButton.Paddle1, Button.GL),
        (PadButton.Paddle2, Button.GR),
        (PadButton.DpadUp, Button.Up),
        (PadButton.DpadDown, Button.Down),
        (PadButton.DpadLeft, Button.Left),
        (PadButton.DpadRight, Button.Right),
    ];

    public static Ns2proInput ToInput(in PadState s)
    {
        uint b = 0;
        foreach (var (from, to) in ButtonMap)
        {
            if (s.IsPressed(from)) b |= (uint)to;
        }
        // ZL/ZR are digital on this controller.
        if (s.LeftTrigger > DigitalTriggerThreshold) b |= (uint)Button.ZL;
        if (s.RightTrigger > DigitalTriggerThreshold) b |= (uint)Button.ZR;

        return new Ns2proInput
        {
            Buttons = b,
            Lx = Stick(s.Get(PadAxis.LeftX)),
            Ly = Stick(StickYUp ? s.Get(PadAxis.LeftY) : -s.Get(PadAxis.LeftY)),
            Rx = Stick(s.Get(PadAxis.RightX)),
            Ry = Stick(StickYUp ? s.Get(PadAxis.RightY) : -s.Get(PadAxis.RightY)),
            // Motion is sent as raw report counts whose scale VIIPER leaves to the host: not forwarded yet.
            Accelx = 0,
            Accely = 0,
            Accelz = 0,
            Gyrox = 0,
            Gyroy = 0,
            Gyroz = 0,
        };
    }

    /// <summary>12-bit stick value: −1..1 → 0x001..0xFFF around 0x800.</summary>
    public static ushort Stick(float v) => (ushort)Math.Clamp(MathF.Round(StickCenter + Math.Clamp(v, -1f, 1f) * StickRange), 0f, 0xFFF);

    /// <summary>
    /// Rumble from the game, or null when the packet carries no rumble (LED only). Switch 2 HD rumble is encoded per
    /// side as frequency/amplitude frames; PadForge only needs "how strong", so the strongest byte of each side is
    /// used as an approximation (left → low-frequency motor, right → high-frequency motor).
    /// </summary>
    public static FeedbackCommand? ToFeedback(Ns2proOutput o)
    {
        if ((o.Flags & (byte)Ns2Output.FlagRumble) == 0) return null;
        return new FeedbackCommand(Strength(o.Leftrumble), Strength(o.Rightrumble));
    }

    private static float Strength(byte[]? side) => side is { Length: > 0 } ? side.Max() / 255f : 0f;
}
