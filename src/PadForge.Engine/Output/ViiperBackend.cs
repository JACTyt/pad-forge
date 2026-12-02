using System.Diagnostics;
using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Profiles;
using Viiper.Client;
using Viiper.Client.Devices.Dualsense;
using Viiper.Client.Devices.Ns2pro;
using Viiper.Client.Types;

namespace PadForge.Engine.Output;

/// <summary>Seam over the VIIPER API so the backend can be tested without a server.</summary>
public interface IViiperConnection : IDisposable
{
    Task<bool> PingAsync(CancellationToken ct);
    Task<uint> GetOrCreateBusAsync(CancellationToken ct);
    Task<string> AddDeviceAsync(uint bus, string type, CancellationToken ct);
    Task<IViiperDeviceStream> ConnectAsync(uint bus, string deviceId, int outputSize, CancellationToken ct);
    Task RemoveDeviceAsync(uint bus, string deviceId, CancellationToken ct);
}

/// <summary>Stream of one virtual device: input packets out, raw output packets (rumble, LEDs) in.</summary>
public interface IViiperDeviceStream : IDisposable
{
    Task SendAsync(IBinarySerializable input, CancellationToken ct);
    event Action<byte[]>? Output;
    event Action? Disconnected;
}

/// <summary>Real connection to a local VIIPER server (default localhost:3242) via the MIT Viiper.Client library.</summary>
public sealed class ViiperConnection(string host = "localhost", int port = 3242, string password = "") : IViiperConnection
{
    private readonly ViiperClient _client = new(host, port, password);

    public async Task<bool> PingAsync(CancellationToken ct)
    {
        try
        {
            await _client.PingAsync(ct).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }

    public async Task<uint> GetOrCreateBusAsync(CancellationToken ct)
    {
        var buses = await _client.BusListAsync(ct).ConfigureAwait(false);
        if (buses.Buses is { Length: > 0 } existing) return existing[0];
        return (await _client.BusCreateAsync(null, ct).ConfigureAwait(false)).BusID;
    }

    public async Task<string> AddDeviceAsync(uint bus, string type, CancellationToken ct) =>
        (await _client.BusDeviceAddAsync(bus, new DeviceCreateRequest { Type = type }, ct).ConfigureAwait(false)).DevID;

    public async Task<IViiperDeviceStream> ConnectAsync(uint bus, string deviceId, int outputSize, CancellationToken ct) =>
        new Stream(await _client.ConnectDeviceAsync(bus, deviceId, ct).ConfigureAwait(false), outputSize);

    public Task RemoveDeviceAsync(uint bus, string deviceId, CancellationToken ct) =>
        _client.BusDeviceRemoveAsync(bus, deviceId, ct);

    public void Dispose() => _client.Dispose();

    private sealed class Stream : IViiperDeviceStream
    {
        private readonly ViiperDevice _device;

        public Stream(ViiperDevice device, int outputSize)
        {
            _device = device;
            _device.OnOutput = async stream =>
            {
                var buffer = new byte[outputSize];
                await stream.ReadExactlyAsync(buffer).ConfigureAwait(false);
                Output?.Invoke(buffer);
            };
            _device.OnDisconnect = () => Disconnected?.Invoke();
        }

        public event Action<byte[]>? Output;
        public event Action? Disconnected;

        public Task SendAsync(IBinarySerializable input, CancellationToken ct) => _device.SendAsync(input, ct);

        public void Dispose() => _device.Dispose();
    }
}

/// <summary>
/// VIIPER backend (USB/IP): virtual DualSense and Nintendo Switch 2 Pro Controller. Needs the VIIPER server and the
/// signed usbip-win2 driver. Availability is probed in the background (a refused localhost connect can take ~2 s on
/// Windows).
/// </summary>
public sealed class ViiperBackend : IOutputBackend
{
    public const string DownloadUrl = "https://github.com/Alia5/VIIPER/releases";
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(5);

    private readonly IViiperConnection _connection;
    private readonly Timer _probe;
    private volatile string? _unavailableReason = "VIIPER: checking…";
    private uint? _bus;

    public ViiperBackend(IViiperConnection? connection = null, TimeSpan? probeInterval = null)
    {
        _connection = connection ?? new ViiperConnection();
        _probe = new Timer(_ => Probe(), null, TimeSpan.Zero, probeInterval ?? TimeSpan.FromSeconds(5));
    }

    public string Name => "VIIPER";

    public string? UnavailableReason => _unavailableReason;

    public bool Supports(VirtualPadKind kind) => kind is VirtualPadKind.DualSense or VirtualPadKind.Switch2Pro;

    /// <summary>Runs one availability check now (also used by tests).</summary>
    public void Probe()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        bool ok;
        try
        {
            ok = _connection.PingAsync(cts.Token).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            ok = false;
        }
        _unavailableReason = ok ? null : "VIIPER server is not running (install: winget install Alia5.VIIPER).";
    }

    public IVirtualPad Create(VirtualPadKind kind)
    {
        if (!Supports(kind)) throw new NotSupportedException($"{Name} cannot emulate {kind}.");
        if (_unavailableReason is { } reason) throw new InvalidOperationException(reason);

        var (type, outputSize) = kind == VirtualPadKind.Switch2Pro ? ("ns2pro", Ns2pro.OutputSize) : ("dualsense", Dualsense.OutputSize);
        using var cts = new CancellationTokenSource(CallTimeout);
        try
        {
            var bus = _bus ??= _connection.GetOrCreateBusAsync(cts.Token).GetAwaiter().GetResult();
            var deviceId = _connection.AddDeviceAsync(bus, type, cts.Token).GetAwaiter().GetResult();
            // VIIPER removes a device that gets no stream within ~5 s, so connect right away.
            var stream = _connection.ConnectAsync(bus, deviceId, outputSize, cts.Token).GetAwaiter().GetResult();
            return kind == VirtualPadKind.Switch2Pro
                ? new ViiperPad(kind, stream, () => Remove(bus, deviceId),
                    s => Switch2ProReports.ToInput(s), bytes => Switch2ProReports.ToFeedback(Read(bytes, Ns2proOutput.Read)))
                : new ViiperPad(kind, stream, () => Remove(bus, deviceId),
                    s => DualSenseReports.ToInput(s), bytes => DualSenseReports.ToFeedback(Read(bytes, DualsenseOutput.Read)));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not InvalidOperationException)
        {
            _bus = null;
            throw new InvalidOperationException($"VIIPER: {ex.Message}", ex);
        }
    }

    private static T Read<T>(byte[] bytes, Func<BinaryReader, T> read)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        return read(reader);
    }

    private void Remove(uint bus, string deviceId)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            _connection.RemoveDeviceAsync(bus, deviceId, cts.Token).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Trace.TraceWarning($"PadForge: VIIPER device {deviceId} removal failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _probe.Dispose();
        _connection.Dispose();
    }

    /// <summary>
    /// A VIIPER virtual pad. <see cref="Submit"/> only stores the latest state; a background sender coalesces and
    /// streams it, so a slow server can never stall the real-time loop.
    /// </summary>
    private sealed class ViiperPad : IVirtualPad
    {
        private readonly IViiperDeviceStream _stream;
        private readonly Action _remove;
        private readonly Func<PadState, IBinarySerializable> _toInput;
        private readonly Lock _lock = new();
        private readonly SemaphoreSlim _pending = new(0, 1);
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _sender;
        private PadState _latest;

        public ViiperPad(VirtualPadKind kind, IViiperDeviceStream stream, Action remove,
            Func<PadState, IBinarySerializable> toInput, Func<byte[], FeedbackCommand?> toFeedback)
        {
            Kind = kind;
            _stream = stream;
            _remove = remove;
            _toInput = toInput;
            _stream.Output += bytes =>
            {
                try
                {
                    if (toFeedback(bytes) is { } fb) Feedback?.Invoke(fb);
                }
                catch (Exception ex) when (ex is EndOfStreamException or IOException or ArgumentException)
                {
                    Trace.TraceWarning($"PadForge: VIIPER output report ignored: {ex.Message}");
                }
            };
            _sender = Task.Run(SendLoop);
        }

        public VirtualPadKind Kind { get; }
        public int? XInputSlot => null;
        public event Action<FeedbackCommand>? Feedback;

        public void Submit(in PadState state)
        {
            lock (_lock) _latest = state;
            if (_pending.CurrentCount == 0)
            {
                try
                {
                    _pending.Release();
                }
                catch (SemaphoreFullException)
                {
                    // Already signalled; the sender will pick up the latest state.
                }
            }
        }

        private async Task SendLoop()
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    await _pending.WaitAsync(_stop.Token).ConfigureAwait(false);
                    PadState state;
                    lock (_lock) state = _latest;
                    await _stream.SendAsync(_toInput(state), _stop.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    Trace.TraceWarning($"PadForge: VIIPER send failed: {ex.Message}");
                    await Task.Delay(100).ConfigureAwait(false);
                }
            }
        }

        public void Dispose()
        {
            _stop.Cancel();
            _sender.Wait(TimeSpan.FromSeconds(1));
            _stream.Dispose();
            _remove();
            _stop.Dispose();
            _pending.Dispose();
        }
    }
}
