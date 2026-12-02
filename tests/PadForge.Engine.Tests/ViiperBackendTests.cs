using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Profiles;
using PadForge.Engine.Output;
using Viiper.Client;
using Viiper.Client.Devices.Dualsense;
using Ns2 = Viiper.Client.Devices.Ns2pro;

namespace PadForge.Engine.Tests;

public sealed class ViiperBackendTests
{
    private sealed class FakeStream : IViiperDeviceStream
    {
        public readonly List<IBinarySerializable> Sent = [];
        public readonly SemaphoreSlim SentSignal = new(0);
        public bool Disposed;

        public event Action<byte[]>? Output;
        public event Action? Disconnected;

        public Task SendAsync(IBinarySerializable input, CancellationToken ct)
        {
            lock (Sent) Sent.Add(input);
            SentSignal.Release();
            return Task.CompletedTask;
        }

        public void RaiseOutput(IBinarySerializable o)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) o.Write(w);
            Output?.Invoke(ms.ToArray());
        }
        public void RaiseDisconnected() => Disconnected?.Invoke();
        public void Dispose() => Disposed = true;
    }

    private sealed class FakeConnection : IViiperConnection
    {
        public bool Up = true;
        public readonly List<string> Calls = [];
        public readonly FakeStream Stream = new();

        public Task<bool> PingAsync(CancellationToken ct) => Task.FromResult(Up);

        public Task<uint> GetOrCreateBusAsync(CancellationToken ct)
        {
            Calls.Add("bus");
            return Task.FromResult(7u);
        }

        public Task<string> AddDeviceAsync(uint bus, string type, CancellationToken ct)
        {
            Calls.Add($"add {bus} {type}");
            return Task.FromResult("1");
        }

        public Task<IViiperDeviceStream> ConnectAsync(uint bus, string deviceId, int outputSize, CancellationToken ct)
        {
            Calls.Add($"connect {bus} {deviceId}");
            return Task.FromResult<IViiperDeviceStream>(Stream);
        }

        public Task RemoveDeviceAsync(uint bus, string deviceId, CancellationToken ct)
        {
            Calls.Add($"remove {bus} {deviceId}");
            return Task.CompletedTask;
        }

        public void Dispose() { }
    }

    private static ViiperBackend Backend(FakeConnection c)
    {
        var b = new ViiperBackend(c, TimeSpan.FromHours(1));
        b.Probe();
        return b;
    }

    [Fact]
    public void Availability_FollowsPing()
    {
        var c = new FakeConnection { Up = false };
        using var backend = Backend(c);
        Assert.NotNull(backend.UnavailableReason);
        Assert.Throws<InvalidOperationException>(() => backend.Create(VirtualPadKind.DualSense));

        c.Up = true;
        backend.Probe();
        Assert.Null(backend.UnavailableReason);
        Assert.True(backend.Supports(VirtualPadKind.DualSense));
        Assert.True(backend.Supports(VirtualPadKind.Switch2Pro));
        Assert.False(backend.Supports(VirtualPadKind.Xbox360));
    }

    [Fact]
    public async Task Create_AddsAndConnectsDualSense_StreamsState_RemovesOnDispose()
    {
        var c = new FakeConnection();
        using var backend = Backend(c);

        var pad = backend.Create(VirtualPadKind.DualSense);
        Assert.Equal(["bus", "add 7 dualsense", "connect 7 1"], c.Calls);

        var s = new PadState();
        s.Set(PadButton.South, true);
        pad.Submit(s);
        Assert.True(await c.Stream.SentSignal.WaitAsync(TimeSpan.FromSeconds(5)));
        lock (c.Stream.Sent) Assert.Equal((uint)Button.Cross, ((DualsenseInput)c.Stream.Sent[^1]).Buttons);

        FeedbackCommand? fb = null;
        pad.Feedback += f => fb = f;
        c.Stream.RaiseOutput(new DualsenseOutput { Rumblelarge = 255, Rumblesmall = 0, Ledred = 1, Ledgreen = 2, Ledblue = 3, Playerleds = 0 });
        Assert.Equal(1f, fb!.Value.LowFreq);
        Assert.Equal(new RgbColor(1, 2, 3), fb.Value.Lightbar);

        pad.Dispose();
        Assert.True(c.Stream.Disposed);
        Assert.Equal("remove 7 1", c.Calls[^1]);
    }

    [Fact]
    public void Report_MapsButtonsDpadTriggersAndSticks()
    {
        var s = new PadState { LeftTrigger = 1f, RightTrigger = 0.05f };
        s.Set(PadButton.Guide, true);
        s.Set(PadButton.Touchpad, true);
        s.Set(PadButton.Back, true);
        s.Set(PadButton.DpadUp, true);
        s.Set(PadButton.DpadRight, true);
        s.Set(PadAxis.LeftX, 1f);
        s.Set(PadAxis.LeftY, 1f); // up
        s.Set(PadAxis.RightX, -1f);

        var r = DualSenseReports.ToInput(s);

        Assert.Equal((uint)(Button.PS | Button.Touchpad | Button.Create | Button.L2), r.Buttons);
        Assert.Equal((byte)(D.PadUp | D.PadRight), r.Dpad);
        Assert.Equal(255, r.Triggerl2);
        Assert.Equal(13, r.Triggerr2);
        Assert.Equal(127, r.Sticklx);
        Assert.Equal(DualSenseReports.StickYDown ? -127 : 127, r.Stickly);
        Assert.Equal(-127, r.Stickrx);
        Assert.Equal((short)Default.AccelZRaw, r.Accelz); // no motion sensor → resting gravity
    }

    [Fact]
    public async Task Create_Switch2Pro_AddsNs2proDevice_StreamsState_ForwardsRumble()
    {
        var c = new FakeConnection();
        using var backend = Backend(c);

        var pad = backend.Create(VirtualPadKind.Switch2Pro);
        Assert.Equal(VirtualPadKind.Switch2Pro, pad.Kind);
        Assert.Equal(["bus", "add 7 ns2pro", "connect 7 1"], c.Calls);

        var s = new PadState();
        s.Set(PadButton.East, true); // positional: the right face button is A on a Nintendo pad
        pad.Submit(s);
        Assert.True(await c.Stream.SentSignal.WaitAsync(TimeSpan.FromSeconds(5)));
        lock (c.Stream.Sent) Assert.Equal((uint)Ns2.Button.A, ((Ns2.Ns2proInput)c.Stream.Sent[^1]).Buttons);

        FeedbackCommand? fb = null;
        pad.Feedback += f => fb = f;
        var left = new byte[16];
        left[3] = 255;
        c.Stream.RaiseOutput(new Ns2.Ns2proOutput { Leftrumble = left, Rightrumble = new byte[16], Flags = 1, Playerledmask = 0 });
        Assert.Equal(1f, fb!.Value.LowFreq);
        Assert.Equal(0f, fb.Value.HighFreq);

        fb = null;
        c.Stream.RaiseOutput(new Ns2.Ns2proOutput { Leftrumble = left, Rightrumble = new byte[16], Flags = 2, Playerledmask = 1 });
        Assert.Null(fb); // LED-only packet: rumble untouched

        pad.Dispose();
        Assert.Equal("remove 7 1", c.Calls[^1]);
    }

    [Fact]
    public void Switch2ProReport_NintendoLayout_DigitalTriggers_12BitSticks()
    {
        var s = new PadState { LeftTrigger = 0.5f, RightTrigger = 0.05f };
        s.Set(PadButton.South, true);
        s.Set(PadButton.North, true);
        s.Set(PadButton.Guide, true);
        s.Set(PadButton.Misc, true);
        s.Set(PadButton.Paddle1, true);
        s.Set(PadButton.DpadLeft, true);
        s.Set(PadAxis.LeftX, 1f);
        s.Set(PadAxis.LeftY, 1f); // up
        s.Set(PadAxis.RightX, -1f);

        var r = Switch2ProReports.ToInput(s);

        Assert.Equal((uint)(Ns2.Button.B | Ns2.Button.X | Ns2.Button.Home | Ns2.Button.Capture | Ns2.Button.GL
                            | Ns2.Button.Left | Ns2.Button.ZL), r.Buttons);
        Assert.Equal(0xFFF, r.Lx);
        Assert.Equal(Switch2ProReports.StickYUp ? 0xFFF : 0x001, r.Ly);
        Assert.Equal(0x001, r.Rx);
        Assert.Equal(0x800, r.Ry); // centred
    }
}
