using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using PadForge.Core.Feedback;
using PadForge.Core.Hosting;

namespace PadForge.Ipc;

/// <summary><see cref="IEmulationHost"/> backed by the background agent. Calls are synchronous and serialized.</summary>
public sealed class PipeClient : IEmulationHost
{
    private readonly string _pipeName;
    private readonly TimeSpan _timeout;
    private readonly Lock _lock = new();
    private NamedPipeClientStream? _pipe;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private long _nextId;

    private PipeClient(string pipeName, TimeSpan timeout)
    {
        _pipeName = pipeName;
        _timeout = timeout;
    }

    /// <summary>Connects to a running agent; null if none answers within <paramref name="connectTimeout"/>.</summary>
    public static PipeClient? TryConnect(string pipeName, TimeSpan connectTimeout, TimeSpan? callTimeout = null)
    {
        var client = new PipeClient(pipeName, callTimeout ?? TimeSpan.FromSeconds(5));
        try
        {
            client.Connect(connectTimeout);
            client.Invoke<string>("Ping");
            return client;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            client.Dispose();
            return null;
        }
    }

    private void Connect(TimeSpan timeout)
    {
        CloseConnection();
        var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
        pipe.Connect((int)timeout.TotalMilliseconds);
        _pipe = pipe;
        _reader = new StreamReader(pipe, new UTF8Encoding(false), leaveOpen: true);
        _writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
    }

    private void CloseConnection()
    {
        _reader?.Dispose();
        _writer?.Dispose();
        _pipe?.Dispose();
        _reader = null;
        _writer = null;
        _pipe = null;
    }

    private T Invoke<T>(string method, params object?[] args)
    {
        lock (_lock)
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    if (_pipe is not { IsConnected: true }) Connect(TimeSpan.FromSeconds(1));
                    return Call<T>(method, args);
                }
                catch (Exception ex) when (ex is IOException or TimeoutException or ObjectDisposedException)
                {
                    CloseConnection();
                    if (attempt >= 1) throw new HostUnavailableException("The PadForge background agent is not responding.", ex);
                }
            }
        }
    }

    private T Call<T>(string method, object?[] args)
    {
        var id = ++_nextId;
        var request = new IpcRequest(id, method,
            args.Select(a => JsonSerializer.SerializeToElement(a, IpcProtocol.Json)).ToArray());
        _writer!.WriteLine(IpcProtocol.Serialize(request));

        var read = _reader!.ReadLineAsync();
        if (!read.Wait(_timeout)) throw new TimeoutException($"{method}: no response from the agent.");
        var line = read.Result ?? throw new IOException("The agent closed the connection.");

        var response = JsonSerializer.Deserialize<IpcResponse>(line, IpcProtocol.Json)
                       ?? throw new IOException("Empty response.");
        if (response.Id != id) throw new IOException("Out-of-order response.");
        if (response.Error is not null) throw new InvalidOperationException(response.Error);
        return response.Result is { ValueKind: not JsonValueKind.Null } result
            ? result.Deserialize<T>(IpcProtocol.Json)!
            : default!;
    }

    public HostStatus GetStatus() => Invoke<HostStatus>(nameof(GetStatus));
    public IReadOnlyList<DeviceDto> GetDevices() => Invoke<List<DeviceDto>>(nameof(GetDevices));
    public IReadOnlyList<SessionDto> GetSessions(bool includeStates) => Invoke<List<SessionDto>>(nameof(GetSessions), includeStates);
    public SessionDto? GetSession(string deviceId, bool includeStates) => Invoke<SessionDto?>(nameof(GetSession), deviceId, includeStates);
    public DeviceAssignment GetAssignment(string deviceId) => Invoke<DeviceAssignment>(nameof(GetAssignment), deviceId);
    public SessionDto? Apply(DeviceAssignment assignment) => Invoke<SessionDto?>(nameof(Apply), assignment);
    public void StopAll() => Invoke<object?>(nameof(StopAll));
    public int GetPollingRate() => Invoke<int>(nameof(GetPollingRate));
    public void SetPollingRate(int hz) => Invoke<object?>(nameof(SetPollingRate), hz);
    public string? RestoreHiddenDevices() => Invoke<string?>(nameof(RestoreHiddenDevices));
    public void SendTestFeedback(string deviceId, FeedbackCommand command) => Invoke<object?>(nameof(SendTestFeedback), deviceId, command);
    public PadStateDto? ReadDevice(string deviceId) => Invoke<PadStateDto?>(nameof(ReadDevice), deviceId);
    public void OnProfileSaved(string fileName) => Invoke<object?>(nameof(OnProfileSaved), fileName);

    public void Shutdown()
    {
        try
        {
            Invoke<object?>(nameof(Shutdown));
        }
        catch (HostUnavailableException)
        {
            // Already gone.
        }
    }

    public void Dispose()
    {
        lock (_lock) CloseConnection();
    }
}
