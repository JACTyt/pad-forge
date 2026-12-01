using PadForge.Core;
using PadForge.Core.Feedback;
using Viiper.Client.Devices.Dualsense;

namespace PadForge.Engine.Output;

/// <summary>
/// <see cref="PadState"/> ↔ VIIPER DualSense packets. Pure and allocation-light; unit-tested.
/// </summary>
public static class DualSenseReports
{
    /// <summary>
    /// DualSense USB reports grow Y downwards; VIIPER's int8 sticks map −128 → raw 0 (top).
    /// The VIIPER docs don't state the sign explicitly — flip here if a real device shows inverted Y.
    /// </summary>
    public const bool StickYDown = true;

    private const float DigitalTriggerThreshold = 0.1f;
    private const float StandardGravity = 9.80665f;

    private static readonly (PadButton From, Button To)[] ButtonMap =
    [
        (PadButton.South, Button.Cross),
        (PadButton.East, Button.Circle),
        (PadButton.West, Button.Square),
        (PadButton.North, Button.Triangle),
        (PadButton.LeftShoulder, Button.L1),
        (PadButton.RightShoulder, Button.R1),
        (PadButton.Back, Button.Create),
        (PadButton.Start, Button.Options),
        (PadButton.LeftStick, Button.L3),
        (PadButton.RightStick, Button.R3),
        (PadButton.Guide, Button.PS),
        (PadButton.Touchpad, Button.Touchpad),
        (PadButton.Misc, Button.MicMute),
    ];

    public static DualsenseInput ToInput(in PadState s)
    {
        uint b = 0;
        foreach (var (from, to) in ButtonMap)
        {
            if (s.IsPressed(from)) b |= (uint)to;
        }
        if (s.LeftTrigger > DigitalTriggerThreshold) b |= (uint)Button.L2;
        if (s.RightTrigger > DigitalTriggerThreshold) b |= (uint)Button.R2;

        byte dpad = 0;
        if (s.IsPressed(PadButton.DpadUp)) dpad |= (byte)D.PadUp;
        if (s.IsPressed(PadButton.DpadDown)) dpad |= (byte)D.PadDown;
        if (s.IsPressed(PadButton.DpadLeft)) dpad |= (byte)D.PadLeft;
        if (s.IsPressed(PadButton.DpadRight)) dpad |= (byte)D.PadRight;

        var (ax, ay, az) = s.Accel == default
            // No motion sensor on the source: report a controller lying still (gravity only).
            ? ((short)Default.AccelXRaw, (short)Default.AccelYRaw, (short)Default.AccelZRaw)
            : (Clamp16(s.Accel.X * StandardGravity * Dualsense.AccelCountsPerMS2),
               Clamp16(s.Accel.Y * StandardGravity * Dualsense.AccelCountsPerMS2),
               Clamp16(s.Accel.Z * StandardGravity * Dualsense.AccelCountsPerMS2));

        return new DualsenseInput
        {
            Accelx = ax,
            Accely = ay,
            Accelz = az,
            Sticklx = Axis(s.Get(PadAxis.LeftX)),
            Stickly = Axis(StickYDown ? -s.Get(PadAxis.LeftY) : s.Get(PadAxis.LeftY)),
            Stickrx = Axis(s.Get(PadAxis.RightX)),
            Stickry = Axis(StickYDown ? -s.Get(PadAxis.RightY) : s.Get(PadAxis.RightY)),
            Buttons = b,
            Dpad = dpad,
            Triggerl2 = Unit(s.LeftTrigger),
            Triggerr2 = Unit(s.RightTrigger),
            Touch1active = (byte)(s.Touch0.Active ? 1 : 0),
            Touch1x = TouchX(s.Touch0.X),
            Touch1y = TouchY(s.Touch0.Y),
            Touch2active = (byte)(s.Touch1.Active ? 1 : 0),
            Touch2x = TouchX(s.Touch1.X),
            Touch2y = TouchY(s.Touch1.Y),
            Gyrox = Clamp16(s.Gyro.X * Dualsense.GyroCountsPerDps),
            Gyroy = Clamp16(s.Gyro.Y * Dualsense.GyroCountsPerDps),
            Gyroz = Clamp16(s.Gyro.Z * Dualsense.GyroCountsPerDps),
        };
    }

    /// <summary>Rumble (large = low-frequency motor) and lightbar from the game.</summary>
    public static FeedbackCommand ToFeedback(DualsenseOutput o) =>
        new(o.Rumblelarge / 255f, o.Rumblesmall / 255f, Lightbar: new RgbColor(o.Ledred, o.Ledgreen, o.Ledblue));

    public static sbyte Axis(float v) => (sbyte)Math.Clamp(MathF.Round(v * 127f), -128f, 127f);

    private static byte Unit(float v) => (byte)MathF.Round(Math.Clamp(v, 0f, 1f) * 255f);

    private static ushort TouchX(float v) => (ushort)MathF.Round(Math.Clamp(v, 0f, 1f) * (ushort)Touchpad.MaxX);

    private static ushort TouchY(float v) => (ushort)MathF.Round(Math.Clamp(v, 0f, 1f) * (ushort)Touchpad.MaxY);

    private static short Clamp16(double v) => (short)Math.Clamp(Math.Round(v), short.MinValue, short.MaxValue);
}
