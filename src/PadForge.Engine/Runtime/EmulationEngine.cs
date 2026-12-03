using System.Diagnostics;
using PadForge.Core.Mapping;
using PadForge.Engine.Hiding;

namespace PadForge.Engine.Runtime;

/// <summary>
/// Real-time loop: polls every session at <see cref="PollingRateHz"/> on a dedicated high-priority thread.
/// Hostable both in the Windows service and in-process in the desktop app (portable mode).
/// </summary>
public sealed class EmulationEngine : IDisposable
{
    private readonly InputRegistry _inputs;
    private readonly IOutputBackend[] _backends;
    private readonly Lock _sessionsLock = new();
    private volatile EmulationSession[] _sessions = [];
    private Thread? _thread;
    private volatile bool _running;
    private double _measuredHz;

    private readonly DeviceHider? _hider;

    /// <summary>
    /// Held by the one engine that owns device hiding (the app or the agent). Others — e.g. the CLI started while the
    /// app runs — must not touch HidHide, or their start-up recovery / shutdown would unhide the owner's devices.
    /// A semaphore (no thread affinity); Windows frees it when the owner process dies, so recovery still runs.
    /// </summary>
    private readonly Semaphore? _hidingOwner;
    private const string HidingOwnerName = @"Local\PadForge.HidingOwner";

    public EmulationEngine(InputRegistry inputs, IEnumerable<IOutputBackend> backends, int pollingRateHz = 1000,
        DeviceHider? hider = null)
    {
        _inputs = inputs;
        _backends = backends.ToArray();
        _hider = hider;
        PollingRateHz = pollingRateHz;
        if (hider is not null)
        {
            var owner = new Semaphore(1, 1, HidingOwnerName);
            if (owner.WaitOne(0)) _hidingOwner = owner;
            else owner.Dispose();
        }
        // Crash recovery: revert hiding left over from a previous run (only when no live owner exists).
        TryHider(h => h.RestoreAll(), out _);
    }

    /// <summary>False while another PadForge process owns device hiding.</summary>
    public bool OwnsHiding => _hidingOwner is not null;

    public DeviceHider? Hider => _hider;

    private bool TryHider(Action<DeviceHider> action, out string? error)
    {
        error = null;
        if (_hider is null)
        {
            error = "Device hiding is not configured.";
            return false;
        }
        if (_hidingOwner is null)
        {
            error = "Another PadForge instance manages device hiding.";
            return false;
        }
        try
        {
            if (!_hider.IsAvailable)
            {
                error = "HidHide driver is not installed.";
                return false;
            }
            action(_hider);
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException
                                       or UnauthorizedAccessException or InvalidOperationException)
        {
            error = $"HidHide: {ex.Message}";
            Trace.TraceWarning($"PadForge: {error}");
            return false;
        }
    }

    public int PollingRateHz
    {
        get;
        set => field = Math.Clamp(value, 60, 1000);
    }

    public double MeasuredHz => Volatile.Read(ref _measuredHz);

    public IReadOnlyList<EmulationSession> Sessions => _sessions;
    public IReadOnlyList<IOutputBackend> Backends => _backends;
    public InputRegistry Inputs => _inputs;

    /// <summary>XInput slots taken by our virtual pads; input readers must not read them back.</summary>
    public IReadOnlySet<int> VirtualXInputSlots =>
        _sessions.Select(s => s.VirtualPad.XInputSlot).OfType<int>().ToHashSet();

    /// <summary>Creates the virtual pad on the first backend that supports the profile's target.</summary>
    public EmulationSession StartSession(string sourceId, CompiledProfile profile)
    {
        var target = profile.Profile.Target;
        var backend = _backends.FirstOrDefault(b => b.UnavailableReason is null && b.Supports(target))
                      ?? throw new InvalidOperationException(
                          $"No available output backend can emulate '{target}'. " +
                          string.Join(" ", _backends.Select(b => $"{b.Name}: {b.UnavailableReason ?? "unsupported target"}.")));

        if (_inputs.Open(sourceId) is not { } probe)
            throw new InvalidOperationException($"Input device '{sourceId}' is not connected.");

        var first = probe;
        var session = new EmulationSession(sourceId, () =>
        {
            var d = Interlocked.Exchange(ref first, null);
            return d ?? _inputs.Open(sourceId);
        }, backend.Create(target, profile.Profile.Model), profile);

        if (profile.Profile.HideSource) Hide(session, probe.Info);

        lock (_sessionsLock) _sessions = [.. _sessions, session];
        return session;
    }

    private void Hide(EmulationSession session, InputDeviceInfo info)
    {
        if (info.InstanceId is not { } instanceId)
        {
            session.HideWarning = $"{info.Api} device cannot be hidden yet.";
            return;
        }
        // The whole controller: its XInput node and every HID node, so no API still shows the original.
        var ids = Hiding.PnpTree.HideSet(instanceId);
        if (TryHider(h =>
            {
                foreach (var id in ids) h.Hide(id);
            }, out var error))
        {
            session.HiddenInstanceIds = ids;
        }
        else
        {
            session.HideWarning = error;
        }
    }

    public void StopSession(EmulationSession session)
    {
        lock (_sessionsLock)
        {
            _sessions = _sessions.Where(s => s != session).ToArray();
            session.Dispose();
        }
        var stillHidden = _sessions.SelectMany(s => s.HiddenInstanceIds).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var id in session.HiddenInstanceIds.Where(i => !stillHidden.Contains(i)))
            TryHider(h => h.Unhide(id), out _);
    }

    /// <summary>Emergency recovery: unhide every device PadForge has hidden.</summary>
    public bool RestoreHiddenDevices(out string? error)
    {
        var ok = TryHider(h => h.RestoreAll(), out error);
        if (ok)
        {
            foreach (var s in _sessions) s.HiddenInstanceIds = [];
        }
        return ok;
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _thread = new Thread(Loop)
        {
            Name = "PadForge realtime loop",
            IsBackground = true,
            Priority = ThreadPriority.Highest,
        };
        _thread.Start();
    }

    public void Stop()
    {
        _running = false;
        _thread?.Join();
        _thread = null;
    }

    private void Loop()
    {
        using var timer = new HighResolutionTimer();
        var windowStart = Stopwatch.GetTimestamp();
        long windowFrames = 0;
        var next = Stopwatch.GetTimestamp();

        while (_running)
        {
            var periodTicks = Stopwatch.Frequency / PollingRateHz;
            next += periodTicks;

            var now = Stopwatch.GetElapsedTime(0);
            lock (_sessionsLock)
            {
                foreach (var s in _sessions)
                {
                    try
                    {
                        s.Tick(now);
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException)
                    {
                        Trace.TraceError($"PadForge: session {s.SourceId} tick failed: {ex}");
                    }
                }
            }

            windowFrames++;
            var ts = Stopwatch.GetTimestamp();
            if (ts - windowStart >= Stopwatch.Frequency)
            {
                Volatile.Write(ref _measuredHz, windowFrames * (double)Stopwatch.Frequency / (ts - windowStart));
                windowStart = ts;
                windowFrames = 0;
            }

            var remaining = next - Stopwatch.GetTimestamp();
            if (remaining > 0)
                timer.Wait(remaining * TimeSpan.TicksPerSecond / Stopwatch.Frequency);
            else if (remaining < -periodTicks * 10)
                next = Stopwatch.GetTimestamp(); // fell far behind (e.g. system sleep): resync
        }
    }

    public void Dispose()
    {
        Stop();
        lock (_sessionsLock)
        {
            foreach (var s in _sessions) s.Dispose();
            _sessions = [];
        }
        TryHider(h => h.RestoreAll(), out _);
        if (_hidingOwner is not null)
        {
            _hidingOwner.Release();
            _hidingOwner.Dispose();
        }
        foreach (var b in _backends) b.Dispose();
        _inputs.Dispose();
    }
}
