using PadForge.Engine.Hiding;

namespace PadForge.Engine.Tests;

public sealed class DeviceHiderTests : IDisposable
{
    private const string Self = @"\Device\HarddiskVolume3\PadForge\PadForge.exe";
    private const string Ds4 = @"HID\VID_054C&PID_09CC\7&2A&0&0000";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "padforge-hider-" + Guid.NewGuid().ToString("N"));
    private string Journal => Path.Combine(_dir, "hidhide-journal.json");

    private sealed class FakeStore : IHidHideStore
    {
        public List<string> Blacklist = [];
        public List<string> Whitelist = [];
        public bool Active;

        public bool IsAvailable => true;
        public IReadOnlyList<string> GetBlacklist() => Blacklist.ToList();
        public void SetBlacklist(IEnumerable<string> ids) => Blacklist = ids.ToList();
        public IReadOnlyList<string> GetWhitelist() => Whitelist.ToList();
        public void SetWhitelist(IEnumerable<string> paths) => Whitelist = paths.ToList();
        public bool GetActive() => Active;
        public void SetActive(bool active) => Active = active;
    }

    [Fact]
    public void Hide_BlacklistsDevice_WhitelistsSelf_Activates()
    {
        var store = new FakeStore();
        var hider = new DeviceHider(store, Journal, Self);

        hider.Hide(Ds4);

        Assert.Equal([Ds4], store.Blacklist);
        Assert.Equal([Self], store.Whitelist);
        Assert.True(store.Active);
        Assert.Equal([Ds4], hider.HiddenByUs);
    }

    [Fact]
    public void RestoreAll_RevertsOnlyOurChanges()
    {
        var store = new FakeStore
        {
            Blacklist = [@"HID\OTHER\1"],
            Whitelist = [@"\Device\HarddiskVolume1\Steam\steam.exe"],
        };
        var hider = new DeviceHider(store, Journal, Self);
        hider.Hide(Ds4);

        hider.RestoreAll();

        Assert.Equal([@"HID\OTHER\1"], store.Blacklist);
        Assert.Equal([@"\Device\HarddiskVolume1\Steam\steam.exe"], store.Whitelist);
        Assert.False(store.Active);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void RestoreAll_AfterCrash_UsesJournalFromDisk()
    {
        var store = new FakeStore();
        new DeviceHider(store, Journal, Self).Hide(Ds4);

        // New process, new instance: only the journal survives.
        new DeviceHider(store, Journal, Self).RestoreAll();

        Assert.Empty(store.Blacklist);
        Assert.Empty(store.Whitelist);
        Assert.False(store.Active);
    }

    [Fact]
    public void PreExistingEntries_AreNotJournaled_AndSurviveRestore()
    {
        var store = new FakeStore { Blacklist = [Ds4], Whitelist = [Self], Active = true };
        var hider = new DeviceHider(store, Journal, Self);

        hider.Hide(Ds4);
        hider.Unhide(Ds4);
        hider.RestoreAll();

        Assert.Equal([Ds4], store.Blacklist);
        Assert.Equal([Self], store.Whitelist);
        Assert.True(store.Active);
    }

    [Fact]
    public void Unhide_RemovesDeviceButKeepsWhitelist()
    {
        var store = new FakeStore();
        var hider = new DeviceHider(store, Journal, Self);
        hider.Hide(Ds4);

        hider.Unhide(Ds4);

        Assert.Empty(store.Blacklist);
        Assert.Equal([Self], store.Whitelist);
        Assert.Empty(hider.HiddenByUs);
    }

    [Fact]
    public void MultiString_RoundTrip()
    {
        var bytes = MultiString.Encode(["a", "", @"HID\X"]);

        Assert.Equal("a\0HID\\X\0\0", System.Text.Encoding.Unicode.GetString(bytes));
        Assert.Equal(["a", @"HID\X"], MultiString.Decode(bytes));
        Assert.Empty(MultiString.Decode([]));
    }

    [Theory]
    [InlineData(@"\\?\hid#vid_054c&pid_09cc&mi_03#7&2a&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}",
        @"HID\VID_054C&PID_09CC&MI_03\7&2A&0&0000")]
    [InlineData(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&09cc#9&1&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}",
        @"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&09CC\9&1&0000")]
    [InlineData("", null)]
    [InlineData(@"\\?\garbage", null)]
    public void InstanceId_FromInterfacePath(string path, string? expected)
    {
        Assert.Equal(expected, DeviceInstanceId.FromInterfacePath(path));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }
}
