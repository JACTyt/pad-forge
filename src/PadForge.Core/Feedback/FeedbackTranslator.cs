using PadForge.Core.Profiles;

namespace PadForge.Core.Feedback;

public readonly record struct RgbColor(byte R, byte G, byte B)
{
    public static RgbColor Parse(string hex) =>
        new(Convert.ToByte(hex.Substring(1, 2), 16),
            Convert.ToByte(hex.Substring(3, 2), 16),
            Convert.ToByte(hex.Substring(5, 2), 16));

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

/// <summary>Normalized feedback: all motor values 0..1.</summary>
public readonly record struct FeedbackCommand(
    float LowFreq,
    float HighFreq,
    float LeftTrigger = 0f,
    float RightTrigger = 0f,
    RgbColor? Lightbar = null,
    int? PlayerIndex = null)
{
    public static readonly FeedbackCommand Off = default;

    public bool AnyMotorOn => LowFreq > 0f || HighFreq > 0f || LeftTrigger > 0f || RightTrigger > 0f;
}

/// <summary>What the physical device can render.</summary>
public readonly record struct FeedbackCapabilities(bool MainMotors, bool TriggerMotors, bool Lightbar, bool PlayerLeds)
{
    public static readonly FeedbackCapabilities Gamepad = new(true, false, false, true);
    public static readonly FeedbackCapabilities XboxOne = new(true, true, false, false);
    public static readonly FeedbackCapabilities Sony = new(true, false, true, true);
    public static readonly FeedbackCapabilities None = default;
}

/// <summary>Translates feedback from the game (via the virtual pad) into commands for the physical device.</summary>
public static class FeedbackTranslator
{
    public static FeedbackCommand Translate(in FeedbackCommand fromGame, FeedbackCapabilities device, FeedbackSettings s)
    {
        var low = Math.Clamp(fromGame.LowFreq * s.RumbleScale * s.LowFreqScale, 0f, 1f);
        var high = Math.Clamp(fromGame.HighFreq * s.RumbleScale * s.HighFreqScale, 0f, 1f);
        var lt = Math.Clamp(fromGame.LeftTrigger * s.RumbleScale * s.TriggerScale, 0f, 1f);
        var rt = Math.Clamp(fromGame.RightTrigger * s.RumbleScale * s.TriggerScale, 0f, 1f);

        if (!device.TriggerMotors)
        {
            // 4 → 2 motors: fold trigger motors into the main motors on the same side.
            low = Math.Clamp(low + lt * s.TriggerToMain, 0f, 1f);
            high = Math.Clamp(high + rt * s.TriggerToMain, 0f, 1f);
            lt = 0f;
            rt = 0f;
        }

        if (!device.MainMotors)
        {
            low = 0f;
            high = 0f;
        }

        RgbColor? lightbar = null;
        if (device.Lightbar)
            lightbar = s.Lightbar is not null ? RgbColor.Parse(s.Lightbar) : fromGame.Lightbar;

        return new FeedbackCommand(low, high, lt, rt, lightbar, device.PlayerLeds ? fromGame.PlayerIndex : null);
    }
}

/// <summary>Stops "stuck" rumble when the game hasn't refreshed motors for <see cref="Timeout"/>.</summary>
public sealed class RumbleWatchdog(TimeSpan timeout)
{
    private TimeSpan _lastUpdate;
    private bool _motorsOn;

    public TimeSpan Timeout { get; } = timeout;

    public void OnFeedback(in FeedbackCommand cmd, TimeSpan now)
    {
        _lastUpdate = now;
        _motorsOn = cmd.AnyMotorOn;
    }

    /// <summary>True once per expiry: the caller must send <see cref="FeedbackCommand.Off"/>.</summary>
    public bool ShouldStop(TimeSpan now)
    {
        if (Timeout <= TimeSpan.Zero || !_motorsOn || now - _lastUpdate < Timeout) return false;
        _motorsOn = false;
        return true;
    }
}
