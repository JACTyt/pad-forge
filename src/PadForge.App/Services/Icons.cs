using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace PadForge.App.Services;

/// <summary>Looks up icon geometries from Icons.axaml (Material Design Icons, Apache 2.0).</summary>
public static class Icons
{
    public static Geometry? Get(string name) =>
        Application.Current?.TryGetResource("Icon." + name, ThemeVariant.Default, out var value) == true
            ? value as Geometry
            : null;
}

/// <summary>UI theme: follow Windows, or force light/dark.</summary>
public static class Themes
{
    public static IReadOnlyList<string> Codes { get; } = ["system", "light", "dark"];

    public static void Apply(string? code)
    {
        if (Application.Current is not { } app) return;
        app.RequestedThemeVariant = code switch
        {
            "light" => ThemeVariant.Light,
            "dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }
}
