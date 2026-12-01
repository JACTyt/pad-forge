using PadForge.Core.Feedback;
using PadForge.Core.Profiles;
using PadForge.Engine.AutoSwitch;

namespace PadForge.Engine.Tests;

public class AutoSwitchResolverTests
{
    private static readonly InputDeviceInfo Ds4 =
        new("dinput:x", "Wireless Controller", "dinput", 0x054C, 0x09CC, FeedbackCapabilities.None);

    private static ProfileCandidate P(string file, string exe, string? vid = null) =>
        new(file, new Profile
        {
            Name = file,
            AutoSwitch = new AutoSwitchSettings { Processes = [exe] },
            Source = new SourceSelector { Match = new DeviceMatch { Vid = vid } },
        });

    [Fact]
    public void MatchesExeCaseInsensitive_AndFullPaths()
    {
        var profiles = new[] { P("a.json", @"C:\Games\EldenRing.exe") };
        Assert.Equal("a.json", AutoSwitchResolver.Resolve(profiles, "eldenring.exe", Ds4)?.FileName);
    }

    [Fact]
    public void NoMatch_ForOtherExe_OrNoForeground()
    {
        var profiles = new[] { P("a.json", "eldenring.exe") };
        Assert.Null(AutoSwitchResolver.Resolve(profiles, "explorer.exe", Ds4));
        Assert.Null(AutoSwitchResolver.Resolve(profiles, null, Ds4));
    }

    [Fact]
    public void SourceMatch_FiltersDevices()
    {
        var profiles = new[] { P("xbox.json", "game.exe", vid: "045E"), P("sony.json", "game.exe", vid: "054C") };
        Assert.Equal("sony.json", AutoSwitchResolver.Resolve(profiles, "game.exe", Ds4)?.FileName);
    }

    [Fact]
    public void DisconnectedDevice_OnlyMatchesAnyDeviceProfiles()
    {
        var profiles = new[] { P("sony.json", "game.exe", vid: "054C"), P("any.json", "game.exe") };
        Assert.Equal("any.json", AutoSwitchResolver.Resolve(profiles, "game.exe", null)?.FileName);
    }

    [Fact]
    public void Ties_ResolvedByFileName()
    {
        var profiles = new[] { P("b.json", "game.exe"), P("a.json", "game.exe") };
        Assert.Equal("a.json", AutoSwitchResolver.Resolve(profiles, "game.exe", Ds4)?.FileName);
    }
}
