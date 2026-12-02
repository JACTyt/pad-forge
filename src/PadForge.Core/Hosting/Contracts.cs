using PadForge.Core.Feedback;
using PadForge.Core.Profiles;

namespace PadForge.Core.Hosting;

/// <summary>Remembered "emulate this device as …" choice, restored on start and on hot-plug.</summary>
public sealed record DeviceAssignment
{
    public string DeviceId { get; init; } = "";
    public VirtualPadKind Target { get; init; } = VirtualPadKind.Xbox360;
    /// <summary>Profile file name in the profiles folder; null = default mapping.</summary>
    public string? ProfileFile { get; init; }
    public bool Hide { get; init; }
    /// <summary>Emulate automatically whenever the device is connected.</summary>
    public bool Enabled { get; init; }

    /// <summary>Experimental: present the virtual pad as this specific model (same protocol, other VID:PID); null = stock.</summary>
    public PadModel? Model { get; init; }
}

/// <summary>Settings owned by the emulation host (persisted in <c>emulation.json</c>).</summary>
public sealed class EmulationSettings
{
    public int PollingRateHz { get; set; } = 1000;
    public List<DeviceAssignment> Assignments { get; set; } = [];
}

public sealed record DeviceDto(string Id, string Name, string Api, string VidPid, bool CanHide);

public sealed record BackendDto(string Name, string? UnavailableReason);

public sealed record HostStatus(
    string Mode,
    IReadOnlyList<BackendDto> Backends,
    bool HidHideAvailable,
    IReadOnlyList<string> HiddenDevices,
    IReadOnlyList<VirtualPadKind> SupportedTargets,
    double MeasuredHz,
    string? ForegroundExe);

/// <summary>Compact, JSON-friendly copy of <see cref="PadState"/> (buttons, axes, triggers).</summary>
public sealed record PadStateDto(uint Buttons, float[] Axes, float LeftTrigger, float RightTrigger)
{
    public static PadStateDto From(in PadState s)
    {
        var axes = new float[PadState.AxisCount];
        for (var i = 0; i < axes.Length; i++) axes[i] = s.Axes[i];
        return new PadStateDto(s.Buttons, axes, s.LeftTrigger, s.RightTrigger);
    }

    public PadState ToPadState()
    {
        var s = new PadState { Buttons = Buttons, LeftTrigger = LeftTrigger, RightTrigger = RightTrigger };
        for (var i = 0; i < PadState.AxisCount && i < Axes.Length; i++) s.Axes[i] = Axes[i];
        return s;
    }
}

public sealed record SessionDto(
    string DeviceId,
    string? DeviceName,
    VirtualPadKind Kind,
    int? XInputSlot,
    bool WaitingForDevice,
    long Frames,
    long Submits,
    double LastLatencyMs,
    double MaxLatencyMs,
    string? HiddenInstanceId,
    string? HideWarning,
    string? ActiveProfileName,
    string? ActiveProfileFile,
    string? AutoExe,
    FeedbackCommand LastFeedback,
    PadStateDto? Raw,
    PadStateDto? Mapped);

/// <summary>
/// Everything the UI needs from the emulation host. Implemented in-process (portable mode) and over a named pipe
/// (background agent). Errors surface as <see cref="InvalidOperationException"/>.
/// </summary>
public interface IEmulationHost : IDisposable
{
    HostStatus GetStatus();
    IReadOnlyList<DeviceDto> GetDevices();
    IReadOnlyList<SessionDto> GetSessions(bool includeStates);
    SessionDto? GetSession(string deviceId, bool includeStates);
    DeviceAssignment GetAssignment(string deviceId);

    /// <summary>Saves the assignment; starts, restarts or stops emulation to match <see cref="DeviceAssignment.Enabled"/>.</summary>
    SessionDto? Apply(DeviceAssignment assignment);

    void StopAll();
    int GetPollingRate();
    void SetPollingRate(int hz);

    /// <summary>Null on success, otherwise the reason.</summary>
    string? RestoreHiddenDevices();

    void SendTestFeedback(string deviceId, FeedbackCommand command);

    /// <summary>Current raw state of a physical device (for learn mode), or null if it is not connected.</summary>
    PadStateDto? ReadDevice(string deviceId);

    /// <summary>Re-applies profiles after a profile file changed.</summary>
    void OnProfileSaved(string fileName);

    /// <summary>Stops all emulation and ends the host process (agent) — no-op in-process.</summary>
    void Shutdown();
}
