using PadForge.Core.Profiles;

namespace PadForge.Engine.AutoSwitch;

public sealed record ProfileCandidate(string FileName, Profile Profile);

public static class AutoSwitchResolver
{
    /// <summary>
    /// Profile to use for <paramref name="device"/> while <paramref name="foregroundExe"/> is active:
    /// the first profile (by file name) listing that exe whose source match fits the device. Null = no match.
    /// </summary>
    public static ProfileCandidate? Resolve(IEnumerable<ProfileCandidate> profiles, string? foregroundExe, InputDeviceInfo? device)
    {
        if (string.IsNullOrEmpty(foregroundExe)) return null;
        return profiles
            .Where(c => c.Profile.AutoSwitch?.Processes.Any(p => string.Equals(
                Path.GetFileName(p), foregroundExe, StringComparison.OrdinalIgnoreCase)) == true)
            .Where(c => device is null ? IsAnyDevice(c.Profile.Source.Match) : device.Matches(c.Profile.Source.Match))
            .OrderBy(c => c.FileName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    private static bool IsAnyDevice(DeviceMatch m) => m.Vid is null && m.Pid is null && m.Name is null && m.Api is null;
}
