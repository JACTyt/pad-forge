using System.Text.Json;
using System.Text.RegularExpressions;

namespace PadForge.Core.Profiles;

public sealed class ProfileValidationException(IReadOnlyList<string> errors)
    : Exception("Invalid profile: " + string.Join("; ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}

public static partial class ProfileSerializer
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Parses and validates. Throws <see cref="JsonException"/> or <see cref="ProfileValidationException"/>.</summary>
    public static Profile Deserialize(string json)
    {
        var profile = JsonSerializer.Deserialize<Profile>(json, Options)
                      ?? throw new JsonException("Profile is null.");
        var errors = Validate(profile);
        if (errors.Count > 0) throw new ProfileValidationException(errors);
        return profile;
    }

    public static string Serialize(Profile profile) => JsonSerializer.Serialize(profile, Options);

    public static IReadOnlyList<string> Validate(Profile p)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(p.Name)) errors.Add("name is required.");
        if (p.Version is < 1 or > Profile.CurrentVersion)
            errors.Add($"version {p.Version} is not supported (max {Profile.CurrentVersion}).");

        CheckHex(p.Source.Match.Vid, "source.match.vid", errors);
        CheckHex(p.Source.Match.Pid, "source.match.pid", errors);

        CheckStick(p.Sticks.Left, "sticks.left", errors);
        CheckStick(p.Sticks.Right, "sticks.right", errors);
        CheckUnit(p.Triggers.Left.Deadzone, "triggers.left.deadzone", errors, exclusiveMax: true);
        CheckUnit(p.Triggers.Right.Deadzone, "triggers.right.deadzone", errors, exclusiveMax: true);

        CheckRules(p.Map, "map", errors);
        for (var i = 0; i < p.Layers.Count; i++)
        {
            var layer = p.Layers[i];
            if (!ControlRef.TryParse(layer.Hold, out var hold) || hold.Kind is ControlKind.None or ControlKind.Macro)
                errors.Add($"layers[{i}].hold: unknown control '{layer.Hold}'.");
            CheckRules(layer.Map, $"layers[{i}].map", errors);
        }

        var f = p.Feedback;
        CheckRange(f.RumbleScale, 0f, 2f, "feedback.rumbleScale", errors);
        CheckRange(f.LowFreqScale, 0f, 2f, "feedback.lowFreqScale", errors);
        CheckRange(f.HighFreqScale, 0f, 2f, "feedback.highFreqScale", errors);
        CheckRange(f.TriggerScale, 0f, 2f, "feedback.triggerScale", errors);
        CheckRange(f.TriggerToMain, 0f, 1f, "feedback.triggerToMain", errors);
        CheckRange(f.WatchdogSeconds, 0f, 60f, "feedback.watchdogSeconds", errors);
        if (f.Lightbar is not null && !ColorRegex().IsMatch(f.Lightbar))
            errors.Add($"feedback.lightbar: '{f.Lightbar}' is not #RRGGBB.");

        return errors;
    }

    private static void CheckRules(List<MapRule> rules, string path, List<string> errors)
    {
        for (var i = 0; i < rules.Count; i++)
        {
            var r = rules[i];
            if (!ControlRef.TryParse(r.From, out var from) || from.Kind is ControlKind.None or ControlKind.Macro)
                errors.Add($"{path}[{i}].from: unknown control '{r.From}'.");
            if (!ControlRef.TryParse(r.To, out _) && !string.Equals(r.To, "none", StringComparison.OrdinalIgnoreCase))
                errors.Add($"{path}[{i}].to: unknown control '{r.To}'.");
            if (r.Threshold is { } t) CheckUnit(t, $"{path}[{i}].threshold", errors, exclusiveMax: false);
        }
    }

    private static void CheckStick(StickSettings s, string path, List<string> errors)
    {
        CheckUnit(s.Deadzone, path + ".deadzone", errors, exclusiveMax: true);
        CheckUnit(s.OuterDeadzone, path + ".outerDeadzone", errors, exclusiveMax: true);
        if (s.Deadzone + s.OuterDeadzone >= 1f)
            errors.Add($"{path}: deadzone + outerDeadzone must be < 1.");
    }

    private static void CheckUnit(float v, string path, List<string> errors, bool exclusiveMax)
    {
        if (float.IsNaN(v) || v < 0f || (exclusiveMax ? v >= 1f : v > 1f))
            errors.Add($"{path}: {v} is out of range 0..1{(exclusiveMax ? " (exclusive)" : "")}.");
    }

    private static void CheckRange(float v, float min, float max, string path, List<string> errors)
    {
        if (float.IsNaN(v) || v < min || v > max) errors.Add($"{path}: {v} is out of range {min}..{max}.");
    }

    private static void CheckHex(string? v, string path, List<string> errors)
    {
        if (v is not null && !HexIdRegex().IsMatch(v)) errors.Add($"{path}: '{v}' is not a 4-digit hex id.");
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorRegex();

    [GeneratedRegex("^[0-9A-Fa-f]{4}$")]
    private static partial Regex HexIdRegex();
}
