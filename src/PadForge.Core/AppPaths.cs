namespace PadForge.Core;

/// <summary>
/// Data locations. Portable mode is enabled by a <c>portable.txt</c> file next to the executable:
/// data then lives in <c>.\data</c> instead of <c>%APPDATA%\PadForge</c>.
/// </summary>
public sealed class AppPaths
{
    public const string PortableMarker = "portable.txt";

    public bool IsPortable { get; }
    public string DataDirectory { get; }
    public string ProfilesDirectory => Path.Combine(DataDirectory, "profiles");
    public string LogsDirectory => Path.Combine(DataDirectory, "logs");
    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    public AppPaths(string baseDirectory, string appDataDirectory)
    {
        IsPortable = File.Exists(Path.Combine(baseDirectory, PortableMarker));
        DataDirectory = IsPortable
            ? Path.Combine(baseDirectory, "data")
            : Path.Combine(appDataDirectory, "PadForge");
    }

    public static AppPaths Current { get; } = new(
        AppContext.BaseDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
}
