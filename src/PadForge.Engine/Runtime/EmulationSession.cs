using System.Diagnostics;
using System.Runtime.InteropServices;
using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Mapping;

namespace PadForge.Engine.Runtime;

public enum SessionStatus
{
    Running,
    WaitingForDevice,
}

/// <summary>Snapshot of a session for UI/CLI. All latency values are mapping-layer latency.</summary>
public readonly record struct SessionStats(
    SessionStatus Status,
    long Frames,
    long Submits,
    double LastLatencyMs,
    double MaxLatencyMs,
    PadState Raw,
    PadState Mapped,
    FeedbackCommand LastFeedback);

/// <summary>
/// One "physical → virtual" pair. <see cref="Tick"/> runs on the engine thread;
/// feedback arrives on the backend thread.
/// </summary>
public sealed class EmulationSession : IDisposable
{
    private static readonly TimeSpan ReopenInterval = TimeSpan.FromSeconds(1);

    private readonly Func<IInputDevice?> _openInput;
    private readonly IVirtualPad _virtual;
    private readonly Lock _inputLock = new();

    private IInputDevice? _input;
    private volatile CompiledProfile _profile;
    private RumbleWatchdog _watchdog;
    private TimeSpan? _lastReopenAttempt;

    private PadState _raw;
    private PadState _mapped;
    private bool _hasSubmitted;
    private long _frames;
    private long _submits;
    private long _lastLatencyTicks;
    private long _maxLatencyTicks;
    private FeedbackCommand _lastFeedback;

    public EmulationSession(string sourceId, Func<IInputDevice?> openInput, IVirtualPad virtualPad, CompiledProfile profile)
    {
        SourceId = sourceId;
        _openInput = openInput;
        _virtual = virtualPad;
        _profile = profile;
        _watchdog = new RumbleWatchdog(TimeSpan.FromSeconds(profile.Profile.Feedback.WatchdogSeconds));
        _input = openInput();
        _virtual.Feedback += OnFeedback;
    }

    public string SourceId { get; }

    /// <summary>Device nodes hidden via HidHide for this session (the opened node first); empty if none.</summary>
    public IReadOnlyList<string> HiddenInstanceIds { get; internal set; } = [];

    /// <summary>The opened device's hidden node, if hidden.</summary>
    public string? HiddenInstanceId => HiddenInstanceIds.Count > 0 ? HiddenInstanceIds[0] : null;

    /// <summary>Why <c>hideSource</c> could not be honored, if it couldn't.</summary>
    public string? HideWarning { get; internal set; }
    public IVirtualPad VirtualPad => _virtual;
    public InputDeviceInfo? Device => _input?.Info;
    public CompiledProfile Profile => _profile;

    /// <summary>Hot-swaps the profile (same target kind) without recreating the virtual pad.</summary>
    public void SetProfile(CompiledProfile profile)
    {
        if (profile.Profile.Target != _virtual.Kind)
            throw new InvalidOperationException("Target kind changed: the session must be recreated.");
        lock (_inputLock)
        {
            _profile = profile;
            _watchdog = new RumbleWatchdog(TimeSpan.FromSeconds(profile.Profile.Feedback.WatchdogSeconds));
        }
    }

    internal void Tick(TimeSpan now)
    {
        var input = _input;
        if (input is null)
        {
            if (_lastReopenAttempt is { } last && now - last < ReopenInterval) return;
            _lastReopenAttempt = now;
            var reopened = _openInput();
            if (reopened is null) return;
            lock (_inputLock) _input = input = reopened;
        }

        var start = Stopwatch.GetTimestamp();
        if (!input.TryRead(ref _raw))
        {
            lock (_inputLock)
            {
                _input = null;
                input.Dispose();
            }
            _raw = default;
            _mapped = default;
            _virtual.Submit(default); // release everything the game sees
            return;
        }

        var mapped = MappingEngine.Apply(_raw, _profile);
        _frames++;
        if (!_hasSubmitted || !SameState(mapped, _mapped))
        {
            _virtual.Submit(mapped);
            _mapped = mapped;
            _hasSubmitted = true;
            _submits++;
        }

        var elapsed = Stopwatch.GetTimestamp() - start;
        _lastLatencyTicks = elapsed;
        if (elapsed > _maxLatencyTicks) _maxLatencyTicks = elapsed;

        bool stop;
        lock (_inputLock) stop = _watchdog.ShouldStop(now);
        if (stop) SendToDevice(FeedbackCommand.Off);
    }

    private static bool SameState(in PadState a, in PadState b) =>
        MemoryMarshal.AsBytes(new ReadOnlySpan<PadState>(in a))
            .SequenceEqual(MemoryMarshal.AsBytes(new ReadOnlySpan<PadState>(in b)));

    private void OnFeedback(FeedbackCommand fromGame)
    {
        lock (_inputLock)
        {
            var input = _input;
            if (input is null) return;
            var cmd = FeedbackTranslator.Translate(fromGame, input.Info.Feedback, _profile.Profile.Feedback);
            _watchdog.OnFeedback(cmd, Stopwatch.GetElapsedTime(0));
            _lastFeedback = cmd;
            input.SetFeedback(cmd);
        }
    }

    /// <summary>Sends feedback straight to the physical device (tester). Guarded by the rumble watchdog.</summary>
    public void SendTestFeedback(in FeedbackCommand cmd)
    {
        lock (_inputLock) _watchdog.OnFeedback(cmd, Stopwatch.GetElapsedTime(0));
        SendToDevice(cmd);
    }

    private void SendToDevice(in FeedbackCommand cmd)
    {
        lock (_inputLock)
        {
            _lastFeedback = cmd;
            _input?.SetFeedback(cmd);
        }
    }

    public SessionStats GetStats()
    {
        var toMs = 1000.0 / Stopwatch.Frequency;
        return new SessionStats(
            _input is null ? SessionStatus.WaitingForDevice : SessionStatus.Running,
            Interlocked.Read(ref _frames),
            Interlocked.Read(ref _submits),
            Interlocked.Read(ref _lastLatencyTicks) * toMs,
            Interlocked.Read(ref _maxLatencyTicks) * toMs,
            _raw,
            _mapped,
            _lastFeedback);
    }

    public void Dispose()
    {
        _virtual.Feedback -= OnFeedback;
        lock (_inputLock)
        {
            _input?.Dispose();
            _input = null;
        }
        _virtual.Dispose();
    }
}
