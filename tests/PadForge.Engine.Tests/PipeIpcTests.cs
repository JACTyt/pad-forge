using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Hosting;
using PadForge.Core.Profiles;
using PadForge.Ipc;

namespace PadForge.Engine.Tests;

public sealed class PipeIpcTests
{
    private sealed class StubHost : IEmulationHost
    {
        public DeviceAssignment? Applied;
        public FeedbackCommand? Feedback;
        public bool ShutdownCalled;

        public HostStatus GetStatus() => new("stub", [new BackendDto("ViGEmBus", null)], true, ["HID\\X"],
            [VirtualPadKind.Xbox360, VirtualPadKind.DualShock4], 999.5, "game.exe");

        public IReadOnlyList<DeviceDto> GetDevices() => [new DeviceDto("dinput:1", "Pad", "dinput", "054C:09CC", true)];

        public IReadOnlyList<SessionDto> GetSessions(bool includeStates) => [Session(includeStates)];
        public SessionDto? GetSession(string deviceId, bool includeStates) => deviceId == "dinput:1" ? Session(includeStates) : null;
        public DeviceAssignment GetAssignment(string deviceId) => new() { DeviceId = deviceId, Target = VirtualPadKind.DualShock4 };

        public SessionDto? Apply(DeviceAssignment assignment)
        {
            if (assignment.DeviceId == "missing") throw new InvalidOperationException("Device 'missing' is not connected.");
            Applied = assignment;
            return assignment.Enabled ? Session(false) : null;
        }

        public void StopAll() { }
        public int GetPollingRate() => 500;
        public void SetPollingRate(int hz) { }
        public string? RestoreHiddenDevices() => null;
        public void SendTestFeedback(string deviceId, FeedbackCommand command) => Feedback = command;

        public PadStateDto? ReadDevice(string deviceId)
        {
            var s = new PadState();
            s.Set(PadButton.Guide, true);
            s.Set(PadAxis.RightY, -0.5f);
            return PadStateDto.From(s);
        }

        public void OnProfileSaved(string fileName) { }
        public void Shutdown() => ShutdownCalled = true;
        public void Dispose() { }

        private static SessionDto Session(bool states)
        {
            var raw = new PadState { LeftTrigger = 0.25f };
            return new SessionDto("dinput:1", "Pad", VirtualPadKind.DualShock4, null, false, 10, 5, 0.01, 0.05,
                "HID\\X", null, "Game", "game.json", "game.exe", new FeedbackCommand(0.5f, 0f, Lightbar: new RgbColor(1, 2, 3)),
                states ? PadStateDto.From(raw) : null, null);
        }
    }

    [Fact]
    public async Task RoundTrip_OverRealNamedPipe()
    {
        var host = new StubHost();
        var name = "PadForge.Test." + Guid.NewGuid().ToString("N");
        using var cts = new CancellationTokenSource();
        var server = new PipeServer(host, name).RunAsync(cts.Token);

        using (var client = PipeClient.TryConnect(name, TimeSpan.FromSeconds(5)))
        {
            Assert.NotNull(client);

            var status = client.GetStatus();
            Assert.Equal("stub", status.Mode);
            Assert.Equal([VirtualPadKind.Xbox360, VirtualPadKind.DualShock4], status.SupportedTargets);
            Assert.Equal(999.5, status.MeasuredHz);

            Assert.Equal("054C:09CC", client.GetDevices().Single().VidPid);

            var session = client.GetSession("dinput:1", includeStates: true)!;
            Assert.Equal(0.25f, session.Raw!.LeftTrigger);
            Assert.Equal(new RgbColor(1, 2, 3), session.LastFeedback.Lightbar);
            Assert.Null(client.GetSession("other", includeStates: false));

            var applied = client.Apply(new DeviceAssignment { DeviceId = "dinput:1", Target = VirtualPadKind.DualShock4, Hide = true, Enabled = true });
            Assert.NotNull(applied);
            Assert.Equal(VirtualPadKind.DualShock4, host.Applied!.Target);
            Assert.True(host.Applied.Hide);

            var ex = Assert.Throws<InvalidOperationException>(() => client.Apply(new DeviceAssignment { DeviceId = "missing", Enabled = true }));
            Assert.Contains("not connected", ex.Message);

            var state = client.ReadDevice("dinput:1")!.ToPadState();
            Assert.True(state.IsPressed(PadButton.Guide));
            Assert.Equal(-0.5f, state.Get(PadAxis.RightY));

            client.SendTestFeedback("dinput:1", new FeedbackCommand(0.8f, 0.1f));
            Assert.Equal(0.8f, host.Feedback!.Value.LowFreq);

            Assert.Equal(500, client.GetPollingRate());
            Assert.Null(client.RestoreHiddenDevices());
            client.Shutdown();
            Assert.True(host.ShutdownCalled);
        }

        await cts.CancelAsync();
        await server.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void TryConnect_NoServer_ReturnsNull()
    {
        Assert.Null(PipeClient.TryConnect("PadForge.Test.none." + Guid.NewGuid().ToString("N"), TimeSpan.FromMilliseconds(200)));
    }
}
