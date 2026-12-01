using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using PadForge.Core.Feedback;
using PadForge.Core.Hosting;

namespace PadForge.Ipc;

/// <summary>Serves an <see cref="IEmulationHost"/> over a named pipe that only the current user can open.</summary>
public sealed class PipeServer(IEmulationHost host, string pipeName)
{
    public async Task RunAsync(CancellationToken cancellation)
    {
        var clients = new List<Task>();
        while (!cancellation.IsCancellationRequested)
        {
            var pipe = CreatePipe();
            try
            {
                await pipe.WaitForConnectionAsync(cancellation).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await pipe.DisposeAsync().ConfigureAwait(false);
                break;
            }
            clients.RemoveAll(t => t.IsCompleted);
            clients.Add(Task.Run(() => ServeAsync(pipe, cancellation), CancellationToken.None));
        }
        await Task.WhenAll(clients).ConfigureAwait(false);
    }

    // CurrentUserOnly: the pipe's ACL allows only the current user, and clients verify the server's owner.
    private NamedPipeServerStream CreatePipe() =>
        new(pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken cancellation)
    {
        await using var _ = pipe;
        // Pending pipe reads do not reliably observe the token: closing the pipe aborts them on shutdown.
        await using var abort = cancellation.Register(pipe.Dispose);
        using var reader = new StreamReader(pipe, new UTF8Encoding(false), leaveOpen: true);
        await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        try
        {
            while (!cancellation.IsCancellationRequested && pipe.IsConnected)
            {
                var line = await reader.ReadLineAsync(cancellation).ConfigureAwait(false);
                if (line is null) break;
                var response = Handle(line);
                await writer.WriteLineAsync(IpcProtocol.Serialize(response).AsMemory(), cancellation).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
            // Client went away or the agent is stopping.
        }
    }

    internal IpcResponse Handle(string line)
    {
        IpcRequest? request = null;
        try
        {
            request = JsonSerializer.Deserialize<IpcRequest>(line, IpcProtocol.Json)
                      ?? throw new JsonException("Empty request.");
            var result = Dispatch(request);
            return new IpcResponse(request.Id, JsonSerializer.SerializeToElement(result, IpcProtocol.Json), null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (ex is not InvalidOperationException) Trace.TraceWarning($"PadForge IPC: {ex}");
            return new IpcResponse(request?.Id ?? 0, null, ex.Message);
        }
    }

    private object? Dispatch(IpcRequest r)
    {
        T Arg<T>(int i) => r.Args.Length > i
            ? r.Args[i].Deserialize<T>(IpcProtocol.Json)!
            : throw new JsonException($"{r.Method}: missing argument {i}.");

        switch (r.Method)
        {
            case nameof(IEmulationHost.GetStatus): return host.GetStatus();
            case nameof(IEmulationHost.GetDevices): return host.GetDevices();
            case nameof(IEmulationHost.GetSessions): return host.GetSessions(Arg<bool>(0));
            case nameof(IEmulationHost.GetSession): return host.GetSession(Arg<string>(0), Arg<bool>(1));
            case nameof(IEmulationHost.GetAssignment): return host.GetAssignment(Arg<string>(0));
            case nameof(IEmulationHost.Apply): return host.Apply(Arg<DeviceAssignment>(0));
            case nameof(IEmulationHost.StopAll): host.StopAll(); return null;
            case nameof(IEmulationHost.GetPollingRate): return host.GetPollingRate();
            case nameof(IEmulationHost.SetPollingRate): host.SetPollingRate(Arg<int>(0)); return null;
            case nameof(IEmulationHost.RestoreHiddenDevices): return host.RestoreHiddenDevices();
            case nameof(IEmulationHost.SendTestFeedback): host.SendTestFeedback(Arg<string>(0), Arg<FeedbackCommand>(1)); return null;
            case nameof(IEmulationHost.ReadDevice): return host.ReadDevice(Arg<string>(0));
            case nameof(IEmulationHost.OnProfileSaved): host.OnProfileSaved(Arg<string>(0)); return null;
            case nameof(IEmulationHost.Shutdown): host.Shutdown(); return null;
            case "Ping": return "pong";
            default: throw new InvalidOperationException($"Unknown method '{r.Method}'.");
        }
    }
}
