using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Profiles;

namespace PadForge.Engine;

/// <param name="Id">Stable id: "xinput:0", "dinput:{instance-guid}".</param>
/// <param name="Api">"xinput", "dinput", "hid".</param>
/// <param name="InstanceId">PnP device instance id (e.g. <c>HID\VID_054C&amp;PID_09CC\...</c>) used for hiding; null if unknown.</param>
public sealed record InputDeviceInfo(
    string Id,
    string Name,
    string Api,
    ushort? Vid,
    ushort? Pid,
    FeedbackCapabilities Feedback,
    string? InstanceId = null)
{
    public bool CanHide => InstanceId is not null;

    public bool Matches(DeviceMatch m) =>
        (m.Api is null || string.Equals(m.Api, Api, StringComparison.OrdinalIgnoreCase))
        && (m.Vid is null || (Vid is { } v && Convert.ToUInt16(m.Vid, 16) == v))
        && (m.Pid is null || (Pid is { } p && Convert.ToUInt16(m.Pid, 16) == p))
        && (m.Name is null || Name.Contains(m.Name, StringComparison.OrdinalIgnoreCase));

    public string VidPid => Vid is { } v && Pid is { } p ? $"{v:X4}:{p:X4}" : "----:----";
}

/// <summary>Opened physical device. Read from the engine thread; feedback may arrive from any thread.</summary>
public interface IInputDevice : IDisposable
{
    InputDeviceInfo Info { get; }

    /// <summary>Reads the current state into <paramref name="state"/>. False = device disconnected.</summary>
    bool TryRead(ref PadState state);

    void SetFeedback(in FeedbackCommand command);
}

public interface IInputProvider : IDisposable
{
    string Api { get; }
    IReadOnlyList<InputDeviceInfo> Enumerate();
    /// <summary>Null when the device is not present.</summary>
    IInputDevice? Open(string id);
}

/// <summary>Virtual controller visible to games.</summary>
public interface IVirtualPad : IDisposable
{
    VirtualPadKind Kind { get; }

    /// <summary>XInput slot taken by this pad (0..3), if any — readers must skip it.</summary>
    int? XInputSlot { get; }

    /// <summary>The specific model (VID:PID) this pad poses as; null = the kind's stock identity.</summary>
    PadModel? Model => null;

    void Submit(in PadState state);

    /// <summary>Raised on the backend's thread when the game sends rumble/LED.</summary>
    event Action<FeedbackCommand>? Feedback;
}

public interface IOutputBackend : IDisposable
{
    string Name { get; }

    /// <summary>Null when available, otherwise a human-readable reason (driver missing, etc.).</summary>
    string? UnavailableReason { get; }

    bool Supports(VirtualPadKind kind);

    IVirtualPad Create(VirtualPadKind kind);

    /// <summary>Creates a pad posing as <paramref name="model"/> (same protocol, other VID:PID) when the backend can.</summary>
    IVirtualPad Create(VirtualPadKind kind, PadModel? model) => Create(kind);
}
