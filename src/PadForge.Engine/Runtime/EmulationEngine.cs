using System.Diagnostics;
using PadForge.Core.Mapping;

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

    public EmulationEngine(InputRegistry inputs, IEnumerable<IOutputBackend> backends, int pollingRateHz = 1000)
    {
        _inputs = inputs;
        _backends = backends.ToArray();
        PollingRateHz = pollingRateHz;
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
        }, backend.Create(target), profile);

        lock (_sessionsLock) _sessions = [.. _sessions, session];
        return session;
    }

    public void StopSession(EmulationSession session)
    {
        lock (_sessionsLock)
        {
            _sessions = _sessions.Where(s => s != session).ToArray();
            session.Dispose();
        }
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
        foreach (var b in _backends) b.Dispose();
        _inputs.Dispose();
    }
}
