using PadForge.Core.Profiles;

namespace PadForge.Core.Mapping;

internal readonly record struct CompiledRule(ControlRef From, ControlRef To, float? Threshold, bool Invert);

internal sealed record CompiledLayer(ControlRef Hold, CompiledRule[] Rules);

/// <summary>Profile pre-parsed into flat arrays for the allocation-free hot path.</summary>
public sealed class CompiledProfile
{
    public const float DefaultButtonThreshold = 0.5f;
    public const float LayerHoldThreshold = 0.5f;

    public Profile Profile { get; }
    internal CompiledRule[] Rules { get; }
    internal CompiledLayer[] Layers { get; }

    private CompiledProfile(Profile profile, CompiledRule[] rules, CompiledLayer[] layers)
    {
        Profile = profile;
        Rules = rules;
        Layers = layers;
    }

    public static CompiledProfile Default { get; } = Compile(new Profile());

    /// <summary>Validates and compiles. Throws <see cref="ProfileValidationException"/>.</summary>
    public static CompiledProfile Compile(Profile profile)
    {
        var errors = ProfileSerializer.Validate(profile);
        if (errors.Count > 0) throw new ProfileValidationException(errors);

        var layers = profile.Layers
            .Select(l => new CompiledLayer(ControlRef.Parse(l.Hold), CompileRules(l.Map)))
            .ToArray();
        return new CompiledProfile(profile, CompileRules(profile.Map), layers);
    }

    private static CompiledRule[] CompileRules(List<MapRule> rules) =>
        rules.Select(r => new CompiledRule(ControlRef.Parse(r.From), ControlRef.Parse(r.To), r.Threshold, r.Invert))
            .ToArray();
}
