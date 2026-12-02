using System.Text.Json.Serialization;

namespace PadForge.Core.Profiles;

[JsonConverter(typeof(JsonStringEnumConverter<VirtualPadKind>))]
public enum VirtualPadKind
{
    [JsonStringEnumMemberName("xbox360")] Xbox360,
    [JsonStringEnumMemberName("ds4")] DualShock4,
    [JsonStringEnumMemberName("dualsense")] DualSense,
    [JsonStringEnumMemberName("xboxone")] XboxOne,
    [JsonStringEnumMemberName("xboxseries")] XboxSeries,
    [JsonStringEnumMemberName("dinput")] GenericDInput,
    [JsonStringEnumMemberName("ns2pro")] Switch2Pro,
}

[JsonConverter(typeof(JsonStringEnumConverter<DeadzoneShape>))]
public enum DeadzoneShape
{
    [JsonStringEnumMemberName("radial")] Radial,
    [JsonStringEnumMemberName("axial")] Axial,
}

public sealed class Profile
{
    public const int CurrentVersion = 1;

    public string Name { get; set; } = "Default";
    public int Version { get; set; } = CurrentVersion;
    public SourceSelector Source { get; set; } = new();
    public VirtualPadKind Target { get; set; } = VirtualPadKind.Xbox360;
    public AutoSwitchSettings? AutoSwitch { get; set; }
    public bool HideSource { get; set; }
    public SticksSettings Sticks { get; set; } = new();
    public TriggersSettings Triggers { get; set; } = new();
    public List<MapRule> Map { get; set; } = [];
    public List<Layer> Layers { get; set; } = [];
    public FeedbackSettings Feedback { get; set; } = new();

    /// <summary>Runtime only (from the device assignment, never saved): the model the virtual pad poses as.</summary>
    [JsonIgnore]
    public PadModel? Model { get; set; }
}

public sealed class SourceSelector
{
    public DeviceMatch Match { get; set; } = new();
}

/// <summary>All set fields must match. Empty match = any device.</summary>
public sealed class DeviceMatch
{
    /// <summary>USB vendor id, hex (e.g. "054C").</summary>
    public string? Vid { get; set; }
    /// <summary>USB product id, hex (e.g. "09CC").</summary>
    public string? Pid { get; set; }
    /// <summary>Case-insensitive substring of the device name.</summary>
    public string? Name { get; set; }
    /// <summary>Input API: "xinput", "dinput", "hid".</summary>
    public string? Api { get; set; }

    /// <summary>True for a global profile (fits every gamepad); false for one bound to a controller model.</summary>
    public bool IsAnyDevice() => Vid is null && Pid is null && Name is null && Api is null;

    /// <summary>Profile bound to one controller model (VID:PID, e.g. "054C:09CC"); global when the id is unknown.</summary>
    public static DeviceMatch ForModel(string? vidPid)
    {
        var parts = vidPid?.Split(':');
        return parts is [{ Length: 4 } vid, { Length: 4 } pid] && vid.All(Uri.IsHexDigit) && pid.All(Uri.IsHexDigit)
            ? new DeviceMatch { Vid = vid.ToUpperInvariant(), Pid = pid.ToUpperInvariant() }
            : new DeviceMatch();
    }

    /// <summary>Same rules as the engine's device matching, for a device known only by VID:PID, name and API.</summary>
    public bool Fits(string? vidPid, string? name, string? api)
    {
        var parts = vidPid?.Split(':');
        string? vid = parts is [var v, _] ? v : null, pid = parts is [_, var p] ? p : null;
        return (Vid is null || string.Equals(Vid, vid, StringComparison.OrdinalIgnoreCase))
               && (Pid is null || string.Equals(Pid, pid, StringComparison.OrdinalIgnoreCase))
               && (Name is null || name?.Contains(Name, StringComparison.OrdinalIgnoreCase) == true)
               && (Api is null || string.Equals(Api, api, StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class AutoSwitchSettings
{
    public List<string> Processes { get; set; } = [];
}

public sealed class SticksSettings
{
    public StickSettings Left { get; set; } = new();
    public StickSettings Right { get; set; } = new();
}

public sealed class StickSettings
{
    /// <summary>Inner deadzone 0..1.</summary>
    public float Deadzone { get; set; } = 0.05f;
    /// <summary>Outer deadzone 0..1: values above (1 − outer) saturate to 1.</summary>
    public float OuterDeadzone { get; set; }
    public DeadzoneShape Shape { get; set; } = DeadzoneShape.Radial;
    public CurveSpec Curve { get; set; } = CurveSpec.Linear;
    public bool InvertX { get; set; }
    public bool InvertY { get; set; }
}

public sealed class TriggersSettings
{
    public TriggerSettings Left { get; set; } = new();
    public TriggerSettings Right { get; set; } = new();
}

public sealed class TriggerSettings
{
    public float Deadzone { get; set; }
    public CurveSpec Curve { get; set; } = CurveSpec.Linear;
}

public sealed class MapRule
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    /// <summary>
    /// Analog → button: activation threshold (default 0.5).
    /// Analog → analog: values below are zeroed.
    /// </summary>
    public float? Threshold { get; set; }
    /// <summary>Invert value for analog targets.</summary>
    public bool Invert { get; set; }
}

public sealed class Layer
{
    /// <summary>Control that activates the layer while held. Consumed (not forwarded).</summary>
    public string Hold { get; set; } = "";
    public List<MapRule> Map { get; set; } = [];
}

public sealed class FeedbackSettings
{
    /// <summary>Global rumble multiplier 0..2.</summary>
    public float RumbleScale { get; set; } = 1f;
    public float LowFreqScale { get; set; } = 1f;
    public float HighFreqScale { get; set; } = 1f;
    public float TriggerScale { get; set; } = 1f;
    /// <summary>Weight of trigger motors folded into main motors when the device has none (0..1).</summary>
    public float TriggerToMain { get; set; } = 0.5f;
    /// <summary>Lightbar override "#RRGGBB"; null = forward the game's color.</summary>
    public string? Lightbar { get; set; }
    /// <summary>Stop motors if the game hasn't refreshed rumble for this long. 0 = disabled.</summary>
    public float WatchdogSeconds { get; set; } = 2f;
}
