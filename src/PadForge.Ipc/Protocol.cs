using System.Security.Principal;
using System.Text.Json;
using PadForge.Core.Profiles;

namespace PadForge.Ipc;

/// <summary>One request per line: <c>{"id":1,"method":"GetStatus","args":[...]}</c>.</summary>
public sealed record IpcRequest(long Id, string Method, JsonElement[] Args);

/// <summary>One response per line: either <c>result</c> or <c>error</c>.</summary>
public sealed record IpcResponse(long Id, JsonElement? Result, string? Error);

public static class IpcProtocol
{
    public static JsonSerializerOptions Json => ProfileSerializer.Options;

    /// <summary>Per-user pipe name (pipes are machine-global; the user SID keeps sessions apart).</summary>
    public static string PipeNameForCurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return "PadForge." + (identity.User?.Value ?? Environment.UserName);
    }

    public static string Serialize<T>(T value) =>
        JsonSerializer.Serialize(value, Json).ReplaceLineEndings(" ");
}

/// <summary>The background agent is not running or stopped responding.</summary>
public sealed class HostUnavailableException(string message, Exception? inner = null)
    : InvalidOperationException(message, inner);
