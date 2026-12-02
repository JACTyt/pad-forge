using System.Text.Json;
using PadForge.Core.Profiles;

namespace PadForge.Core.Tests;

public class ProfileTests
{
    private static string ExamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "profiles", name);

    [Fact]
    public void DesignDocExample_Parses()
    {
        var p = ProfileSerializer.Deserialize(File.ReadAllText(ExamplePath("elden-ring-ds4-as-xbox360.json")));

        Assert.Equal(VirtualPadKind.Xbox360, p.Target);
        Assert.Equal("054C", p.Source.Match.Vid);
        Assert.Equal(["eldenring.exe"], p.AutoSwitch!.Processes);
        Assert.True(p.HideSource);
        Assert.Equal(CurveKind.Linear, p.Sticks.Left.Curve.Kind);
        Assert.Equal(CurveKind.Exponent, p.Sticks.Right.Curve.Kind);
        Assert.Equal(1.6f, p.Sticks.Right.Curve.Exponent, 4);
        Assert.Equal(3, p.Map.Count);
        Assert.Equal(0.05f, p.Map[2].Threshold);
        Assert.Single(p.Layers);
        Assert.Equal("#2050FF", p.Feedback.Lightbar);
    }

    [Fact]
    public void RoundTrip_PreservesContent()
    {
        var original = ProfileSerializer.Deserialize(File.ReadAllText(ExamplePath("elden-ring-ds4-as-xbox360.json")));
        original.Sticks.Left.Curve = CurveSpec.FromPoints([(0.3f, 0.1f)]);

        var copy = ProfileSerializer.Deserialize(ProfileSerializer.Serialize(original));

        Assert.Equal(ProfileSerializer.Serialize(original), ProfileSerializer.Serialize(copy));
        Assert.Equal(CurveKind.Points, copy.Sticks.Left.Curve.Kind);
    }

    [Fact]
    public void TargetSerializesAsLowercaseName()
    {
        var json = ProfileSerializer.Serialize(new Profile { Target = VirtualPadKind.DualShock4 });
        Assert.Contains("\"target\": \"ds4\"", json);
    }

    [Theory]
    [InlineData("""{ "name": "x", "version": 1, "map": [ { "from": "nope", "to": "a" } ] }""", "map[0].from")]
    [InlineData("""{ "name": "x", "version": 1, "map": [ { "from": "a", "to": "nope" } ] }""", "map[0].to")]
    [InlineData("""{ "name": "x", "version": 9 }""", "version")]
    [InlineData("""{ "name": "x", "version": 1, "sticks": { "left": { "deadzone": 1.5 } } }""", "sticks.left.deadzone")]
    [InlineData("""{ "name": "x", "version": 1, "feedback": { "lightbar": "blue" } }""", "feedback.lightbar")]
    [InlineData("""{ "name": "x", "version": 1, "source": { "match": { "vid": "54C" } } }""", "source.match.vid")]
    [InlineData("""{ "name": "x", "version": 1, "layers": [ { "hold": "macro:x", "map": [] } ] }""", "layers[0].hold")]
    public void InvalidProfile_ReportsPath(string json, string expectedPath)
    {
        var ex = Assert.Throws<ProfileValidationException>(() => ProfileSerializer.Deserialize(json));
        Assert.Contains(ex.Errors, e => e.StartsWith(expectedPath));
    }

    [Theory]
    [InlineData("""{ "name": "x", "version": 1, "sticks": { "left": { "curve": "cubic" } } }""")]
    [InlineData("""{ "name": "x", "version": 1, "sticks": { "left": { "curve": { "exp": 0 } } } }""")]
    [InlineData("""{ "name": "x", "version": 1, "target": "gamecube" }""")]
    public void MalformedJson_Throws(string json)
    {
        Assert.Throws<JsonException>(() => ProfileSerializer.Deserialize(json));
    }

    [Fact]
    public void Store_SaveAndLoadAll()
    {
        var dir = Path.Combine(Path.GetTempPath(), "padforge-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ProfileStore(dir);
            var path = store.Save(new Profile { Name = "My: profile?" });
            File.WriteAllText(Path.Combine(dir, "broken.json"), "{ not json");

            Assert.Equal("My_ profile_.json", Path.GetFileName(path));
            var all = store.LoadAll();
            Assert.Equal(2, all.Count);
            Assert.Contains(all, r => r.Profile?.Name == "My: profile?");
            Assert.Contains(all, r => r.Profile is null && r.Error is not null);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void AppPaths_PortableMarkerSwitchesDataDirectory()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "padforge-paths-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(baseDir);
        try
        {
            Assert.False(new AppPaths(baseDir, @"C:\AppData").IsPortable);
            Assert.Equal(Path.Combine(@"C:\AppData", "PadForge"), new AppPaths(baseDir, @"C:\AppData").DataDirectory);

            File.WriteAllText(Path.Combine(baseDir, AppPaths.PortableMarker), "");
            var portable = new AppPaths(baseDir, @"C:\AppData");
            Assert.True(portable.IsPortable);
            Assert.Equal(Path.Combine(baseDir, "data", "profiles"), portable.ProfilesDirectory);
        }
        finally
        {
            Directory.Delete(baseDir, recursive: true);
        }
    }

    [Fact]
    public void DeviceMatch_ForModel_BindsToVidPid_AndFitsOnlyThatModel()
    {
        var local = DeviceMatch.ForModel("054c:09cc");
        Assert.False(local.IsAnyDevice());
        Assert.Equal(("054C", "09CC"), (local.Vid, local.Pid));
        Assert.True(local.Fits("054C:09CC", "Wireless Controller", "dinput"));
        Assert.False(local.Fits("045E:028E", "Xbox Controller", "xinput"));

        var global = new DeviceMatch();
        Assert.True(global.IsAnyDevice());
        Assert.True(global.Fits("045E:028E", "Xbox Controller", "xinput"));
    }

    [Fact]
    public void DeviceMatch_ForModel_UnknownId_IsGlobal()
    {
        Assert.True(DeviceMatch.ForModel("----:----").IsAnyDevice());
        Assert.True(DeviceMatch.ForModel(null).IsAnyDevice());
    }

    [Fact]
    public void DeviceMatch_HelpersAreNotSerialized()
    {
        var json = ProfileSerializer.Serialize(new Profile { Name = "x" });
        Assert.DoesNotContain("isAnyDevice", json, StringComparison.OrdinalIgnoreCase);
    }
}
