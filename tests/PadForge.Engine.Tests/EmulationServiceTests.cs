using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Hosting;
using PadForge.Core.KeyboardMouse;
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

        public IVirtualPad Create(VirtualPadKind kind) => Create(kind, null);

        public IVirtualPad Create(VirtualPadKind kind, PadModel? model)
        {
            var pad = new FakeVirtualPad(kind, model);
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

    private (EmulationService Service, Input.KeyboardMouseProvider Keyboard) CreateServiceWithKeyboard()
    {
        // The fake "kbm" provider serves the sessions; the real provider is only consulted for the active layout path.
        var kbm = new FakeProvider("kbm");
        kbm.Devices[Input.KeyboardMouseProvider.DeviceId] = new FakeInput(FeedbackCapabilities.None);
        var keyboard = new Input.KeyboardMouseProvider(Path.Combine(_dir, KeyboardMouseLayout.FileName));
        var svc = new EmulationService(new EmulationEngine(new InputRegistry([_provider, kbm, keyboard]), [_backend]),
            new ProfileStore(Path.Combine(_dir, "profiles")), Path.Combine(_dir, "emulation.json"), "test", watchForeground: false);
        return (svc, keyboard);
    }

    private string SaveKeyboardProfile(string name)
    {
        var file = ProfileStore.ToFileName(name);
        new KeyboardMouseLayout { Name = name }.Save(Path.Combine(_dir, "profiles", KeyboardMouseLayout.ProfilesFolder, file));
        return file;
    }

    [Fact]
    public void GamepadsAndKeyboard_EmulateInParallel_GamepadsShareOneProfile()
    {
        AddDevice("fake:0");
        AddDevice("fake:1");
        var shared = SaveProfile(new Profile { Name = "Shared", Map = [new MapRule { From = "a", To = "b" }] });
        var keys = SaveKeyboardProfile("Shooter");
        var (svc, _) = CreateServiceWithKeyboard();
        using (svc)
        {
            svc.Apply(new DeviceAssignment { DeviceId = "fake:0", ProfileFile = shared, Enabled = true });
            svc.Apply(new DeviceAssignment { DeviceId = "fake:1", ProfileFile = shared, Target = VirtualPadKind.DualShock4, Enabled = true });
            svc.Apply(new DeviceAssignment { DeviceId = Input.KeyboardMouseProvider.DeviceId, ProfileFile = keys, Enabled = true });

            var sessions = svc.GetSessions(false).ToDictionary(s => s.DeviceId);
            Assert.Equal(3, sessions.Count);
            Assert.Equal(3, _backend.Created.Count);
            Assert.Equal("Shared", sessions["fake:0"].ActiveProfileName);
            Assert.Equal("Shared", sessions["fake:1"].ActiveProfileName);
            Assert.Equal(VirtualPadKind.DualShock4, sessions["fake:1"].Kind);
            Assert.Equal("Shooter", sessions[Input.KeyboardMouseProvider.DeviceId].ActiveProfileName);

            // Stopping one pad leaves the others running.
            svc.Apply(svc.GetAssignment("fake:0") with { Enabled = false });
            Assert.Equal(2, svc.GetSessions(false).Count);
        }
    }

    [Fact]
    public void Keyboard_UsesKeyboardProfiles_NotGamepadProfiles()
    {
        var gamepadProfile = SaveProfile(new Profile { Name = "Pad only", Map = [new MapRule { From = "a", To = "y" }] });
        var keys = SaveKeyboardProfile("Racing");
        var (svc, keyboard) = CreateServiceWithKeyboard();
        using (svc)
        {
            svc.Apply(new DeviceAssignment { DeviceId = Input.KeyboardMouseProvider.DeviceId, ProfileFile = keys, Enabled = true });
            Assert.Equal(Path.Combine(_dir, "profiles", KeyboardMouseLayout.ProfilesFolder, keys), keyboard.ActiveLayoutPath);

            // A gamepad profile cannot be applied to the keyboard: it falls back to the default keyboard profile.
            var dto = svc.Apply(svc.GetAssignment(Input.KeyboardMouseProvider.DeviceId) with { ProfileFile = gamepadProfile });
            Assert.Equal(EmulationService.DefaultProfileName, dto!.ActiveProfileName);
            Assert.Null(dto.ActiveProfileFile);
            Assert.Equal(keyboard.LayoutPath, keyboard.ActiveLayoutPath);
        }
    }

    [Fact]
    public void GamepadAutoSwitch_DoesNotTouchKeyboard()
    {
        SaveProfile(new Profile { Name = "Game", AutoSwitch = new AutoSwitchSettings { Processes = ["game.exe"] } });
        var (svc, _) = CreateServiceWithKeyboard();
        using (svc)
        {
            svc.Apply(new DeviceAssignment { DeviceId = Input.KeyboardMouseProvider.DeviceId, Enabled = true });
            svc.OnForegroundChanged("game.exe");
            Assert.Null(svc.GetSession(Input.KeyboardMouseProvider.DeviceId, false)!.AutoExe);
        }
    }

    [Fact]
    public void Model_ReachesBackend_ChangingItReplugs_ForeignModelIgnored()
    {
        AddDevice();
        var f310 = ControllerModels.For(VirtualPadKind.Xbox360).First(m => m.Vid == 0x046D);
        using var svc = CreateService();

        svc.Apply(new DeviceAssignment { DeviceId = "fake:0", Model = f310, Enabled = true });
        Assert.Equal(f310, _backend.Created[^1].Model);

        // Same model again: hot path, no new virtual pad.
        svc.Apply(svc.GetAssignment("fake:0") with { ProfileFile = null });
        Assert.Single(_backend.Created);

        // Stock identity: re-plug without a model.
        svc.Apply(svc.GetAssignment("fake:0") with { Model = null });
        Assert.Equal(2, _backend.Created.Count);
        Assert.Null(_backend.Created[^1].Model);

        // A DS4-class model never reaches an Xbox 360 pad.
        var ds4Model = ControllerModels.For(VirtualPadKind.DualShock4)[0];
        svc.Apply(svc.GetAssignment("fake:0") with { Model = ds4Model });
        Assert.Null(_backend.Created[^1].Model);
        Assert.Equal(VirtualPadKind.Xbox360, svc.GetSession("fake:0", false)!.Kind);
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
