using System.Text.Json;
using PadForge.Core.Profiles;

namespace PadForge.Core.KeyboardMouse;

/// <summary>Key/mouse button → pad control (button, half axis, trigger).</summary>
public sealed record KeyBinding(string Key, string To);

public enum MouseStick
{
    None,
    Left,
    Right,
}

public sealed class MouseStickSettings
{
    [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<MouseStick>))]
    public MouseStick Stick { get; set; } = MouseStick.Right;
    /// <summary>Multiplier: 1.0 ≈ full deflection at ~10 mouse counts per millisecond.</summary>
    public float Sensitivity { get; set; } = 1.0f;
    /// <summary>Minimum deflection once the mouse moves (beats in-game stick deadzones), 0..0.9.</summary>
    public float AntiDeadzone { get; set; } = 0.2f;
    /// <summary>Response exponent (1 = linear).</summary>
    public float Exponent { get; set; } = 1.0f;
    /// <summary>Smoothing time constant, ms.</summary>
    public float SmoothingMs { get; set; } = 15f;
    public bool InvertY { get; set; }
}

/// <summary>
/// How the keyboard and mouse drive the "physical" pad state of the keyboard/mouse input device.
/// Persisted as <c>keyboard-mouse.json</c>; regular profiles then apply on top, as for any controller.
/// </summary>
public sealed class KeyboardMouseLayout
{
    public const string FileName = "keyboard-mouse.json";

    public List<KeyBinding> Bindings { get; set; } = [];
    public MouseStickSettings Mouse { get; set; } = new();
    /// <summary>Key that pauses/resumes keyboard &amp; mouse emulation (e.g. "F8"); null = always on.</summary>
    public string? ToggleKey { get; set; }

    public static KeyboardMouseLayout CreateDefault() => new()
    {
        Bindings =
        [
            new("W", "ly+"), new("S", "ly-"), new("A", "lx-"), new("D", "lx+"),
            new("Space", "a"), new("LeftCtrl", "b"), new("R", "x"), new("F", "y"),
            new("Q", "lb"), new("E", "rb"),
            new("MouseRight", "lt"), new("MouseLeft", "rt"),
            new("LeftShift", "ls"), new("MouseMiddle", "rs"),
            new("Tab", "back"), new("Escape", "start"),
            new("Up", "dpad_up"), new("Down", "dpad_down"), new("Left", "dpad_left"), new("Right", "dpad_right"),
            new("WheelUp", "dpad_up"), new("WheelDown", "dpad_down"),
        ],
        ToggleKey = "F8",
    };

    public static KeyboardMouseLayout Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<KeyboardMouseLayout>(File.ReadAllText(path), ProfileSerializer.Options)
                       ?? CreateDefault();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning($"PadForge: keyboard layout ignored: {ex.Message}");
        }
        return CreateDefault();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, ProfileSerializer.Options));
        File.Move(tmp, path, overwrite: true);
    }
}
