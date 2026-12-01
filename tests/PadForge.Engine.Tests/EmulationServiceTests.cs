using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Hosting;
using PadForge.Core.Profiles;
using PadForge.Engine.Hosting;
using PadForge.Engine.Runtime;

namespace PadForge.Engine.Tests;

public sealed class EmulationServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "padforge-svc-" + Guid.NewGuid().ToString("N"));
    private readonly FakeProvider _provider = new();
    private readonly FakeBackend _backend = new();

    private sealed class FakeProvider(string api = "fake") : IInputProvider
    {
        public readonly Dictionary<string, FakeInput> Devices = new();
        public string Api => api;
        public IReadOnlyList<InputDeviceInfo> Enumerate() => Devices.Values.Where(d => d.Connected).Select(d => d.Info).ToList();
        public IInputDevice? Open(string id) => Devices.TryGetValue(id, out var d) && d.Connected ? d : null;
        public void Dispose() { }
    }

    private sealed class FakeBackend : IOutputBackend
    {
        public readonly List<FakeVirtualPad> Created = [];
        public string Name => "fake";
        public string? UnavailableReason => null;
        public bool Supports(VirtualPadKind kind) => kind is VirtualPadKind.Xbox360 or VirtualPadKind.DualShock4;

        public IVirtualPad Create(VirtualPadKind kind)
        {
            var pad = new FakeVirtualPad(kind);
            Created.Add(pad);
            return pad;
        }

        public void Dispose() { }
    }

    private FakeInput AddDevice(string id = "fake:0")
    {
        var d = new FakeInput(FeedbackCapabilities.Gamepad);
        _provider.Devices[id] = d;
        return d;
    }

    private EmulationService CreateService() =>
        new(new EmulationEngine(new InputRegistry([_provider]), [_backend]),
            new ProfileStore(Path.Combine(_dir, "profiles")),
            Path.Combine(_dir, "emulation.json"),
            "test",
            watchForeground: false);

    private string SaveProfile(Profile p) => Path.GetFileName(new ProfileStore(Path.Combine(_dir, "profiles")).Save(p));

    [Fact]
    public void Apply_StartsAndStops_AndPersistsAssignment()
    {
        AddDevice();
        using (var svc = CreateService())
        {
            var dto = svc.Apply(new DeviceAssignment { DeviceId = "fake:0", Target = VirtualPadKind.DualShock4, Enabled = true });
            Assert.Equal(VirtualPadKind.DualShock4, dto!.Kind);
            Assert.Single(svc.GetSessions(false));

            Assert.Null(svc.Apply(svc.GetAssignment("fake:0") with { Enabled = false }));
            Assert.Empty(svc.GetSessions(false));
            svc.Apply(svc.GetAssignment("fake:0") with { Enabled = true });
        }

        using var reloaded = CreateService();
        var a = reloaded.GetAssignment("fake:0");
        Assert.True(a.Enabled);
        Assert.Equal(VirtualPadKind.DualShock4, a.Target);
    }

    [Fact]
    public void Apply_DisconnectedDevice_Throws_AndDoesNotRememberEnabled()
    {
        using var svc = CreateService();
        Assert.Throws<InvalidOperationException>(() => svc.Apply(new DeviceAssignment { DeviceId = "fake:9", Enabled = true }));
        Assert.False(svc.GetAssignment("fake:9").Enabled);
    }

    [Fact]
    public void PollDevices_AutoStartsRememberedDevice_OnHotPlug()
    {
        var device = AddDevice();
        using (var svc = CreateService())
            svc.Apply(new DeviceAssignment { DeviceId = "fake:0", Enabled = true });

        device.Connected = false;
        using var restarted = CreateService();
        restarted.PollDevices();
        Assert.Empty(restarted.GetSessions(false));

        device.Connected = true;
        restarted.PollDevices();
        Assert.Single(restarted.GetSessions(false));
    }

    [Fact]
    public void ProfileChange_SameTarget_HotSwapsWithoutNewVirtualPad()
    {
        AddDevice();
        var file = SaveProfile(new Profile { Name = "Swap", Map = [new MapRule { From = "a", To = "b" }] });
        using var svc = CreateService();
        svc.Apply(new DeviceAssignment { DeviceId = "fake:0", Enabled = true });

        var dto = svc.Apply(svc.GetAssignment("fake:0") with { ProfileFile = file });

        Assert.Single(_backend.Created);
        Assert.Equal("Swap", dto!.ActiveProfileName);
    }

    [Fact]
    public void AutoSwitch_AppliesGameProfile_AndRevertsMappingButKeepsPadType()
    {
        var device = AddDevice();
        SaveProfile(new Profile
        {
            Name = "Game",
            Target = VirtualPadKind.DualShock4,
            AutoSwitch = new AutoSwitchSettings { Processes = ["game.exe"] },
            Map = [new MapRule { From = "a", To = "y" }],
        });
        using var svc = CreateService();
        svc.Apply(new DeviceAssignment { DeviceId = "fake:0", Target = VirtualPadKind.Xbox360, Enabled = true });

        svc.OnForegroundChanged("game.exe");
        var inGame = svc.GetSession("fake:0", false)!;
        Assert.Equal(VirtualPadKind.DualShock4, inGame.Kind);
        Assert.Equal("game.exe", inGame.AutoExe);

        svc.OnForegroundChanged("explorer.exe");
        var outside = svc.GetSession("fake:0", false)!;
        Assert.Null(outside.AutoExe);
        Assert.Equal(VirtualPadKind.DualShock4, outside.Kind); // no re-plug on alt-tab
        Assert.Equal(2, _backend.Created.Count);
        Assert.NotNull(device);
    }

    [Fact]
    public void KeyboardEmergencyStop_StopsKbmSession_AndDisablesAutoStart()
    {
        var kbm = new FakeProvider("kbm");
        kbm.Devices[Input.KeyboardMouseProvider.DeviceId] = new FakeInput(FeedbackCapabilities.None);
        AddDevice();
        using var svc = new EmulationService(new EmulationEngine(new InputRegistry([_provider, kbm]), [_backend]),
            new ProfileStore(Path.Combine(_dir, "profiles")), Path.Combine(_dir, "emulation.json"), "test", watchForeground: false);
        svc.Apply(new DeviceAssignment { DeviceId = Input.KeyboardMouseProvider.DeviceId, Enabled = true });
        svc.Apply(new DeviceAssignment { DeviceId = "fake:0", Enabled = true });

        svc.OnKeyboardEmergencyStop();
        svc.PollDevices(); // must not auto-restart it

        Assert.Equal(["fake:0"], svc.GetSessions(false).Select(s => s.DeviceId));
        Assert.False(svc.GetAssignment(Input.KeyboardMouseProvider.DeviceId).Enabled);
    }

    [Fact]
    public void ReadDevice_WorksWithAndWithoutSession()
    {
        var device = AddDevice();
        device.Next.Set(PadButton.North, true);
        using var svc = CreateService();

        Assert.True(svc.ReadDevice("fake:0")!.ToPadState().IsPressed(PadButton.North));
        Assert.Null(svc.ReadDevice("fake:404"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }
}
