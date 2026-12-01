using PadForge.Core.Feedback;

namespace PadForge.Engine.Output;

/// <summary>
/// DualShock 4 USB output report 0x05:
/// [id 0x05] flags, 0x04, 0x00, weak motor, strong motor, R, G, B, flash on, flash off, ...
/// Flags: 0x01 = rumble valid, 0x02 = lightbar valid. Fields without their flag keep the previous value.
/// </summary>
public static class Ds4OutputReport
{
    private const byte ReportId = 0x05;
    private const byte FlagRumble = 0x01;
    private const byte FlagLightbar = 0x02;

    public static bool TryParse(ReadOnlySpan<byte> report, in FeedbackCommand previous, out FeedbackCommand command)
    {
        command = previous;
        var body = report.Length > 0 && report[0] == ReportId ? report[1..] : report;
        if (body.Length < 8) return false;

        var flags = body[0];
        var low = previous.LowFreq;
        var high = previous.HighFreq;
        var lightbar = previous.Lightbar;

        if ((flags & FlagRumble) != 0)
        {
            high = body[3] / 255f; // weak / right motor
            low = body[4] / 255f;  // strong / left motor
        }
        if ((flags & FlagLightbar) != 0)
            lightbar = new RgbColor(body[5], body[6], body[7]);

        command = previous with { LowFreq = low, HighFreq = high, Lightbar = lightbar };
        return true;
    }
}
