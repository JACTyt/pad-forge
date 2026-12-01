using System.Text.Json;
using PadForge.Core;
using PadForge.Core.Profiles;

namespace PadForge.App.Services;

/// <summary>UI-only settings (<c>settings.json</c>). Emulation settings live with the host (<c>emulation.json</c>).</summary>
public sealed class AppSettings
{
    public bool StartMinimized { get; set; }
    public bool CloseToTray { get; set; } = true;
    /// <summary>"uk" or "en"; null = by Windows language.</summary>
    public string? Language { get; set; }
    /// <summary>"system", "light" or "dark".</summary>
    public string Theme { get; set; } = "system";
    /// <summary>The help/tutorial page has been shown once (first run).</summary>
    public bool HelpShown { get; set; }
}

public sealed class SettingsStore(AppPaths paths)
{
    public AppSettings Load()
    {
        try
        {
            if (File.Exists(paths.SettingsFile))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(paths.SettingsFile), ProfileSerializer.Options)
                       ?? new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning($"PadForge: settings ignored: {ex.Message}");
        }
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(paths.DataDirectory);
        var tmp = paths.SettingsFile + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, ProfileSerializer.Options));
        File.Move(tmp, paths.SettingsFile, overwrite: true);
    }
}
