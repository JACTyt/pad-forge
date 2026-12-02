using System.Diagnostics;
using System.Text.Json;
using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Hosting;
using PadForge.Core.KeyboardMouse;
using PadForge.Core.Mapping;
using PadForge.Core.Profiles;
using PadForge.Engine.AutoSwitch;
using PadForge.Engine.Runtime;

namespace PadForge.Engine.Hosting;

/// <summary>
/// The emulation host: owns the engine, device assignments (auto-start on hot-plug), per-device active profiles and
/// auto-switching by foreground process. Thread-safe; used in-process (portable) and inside the background agent.
/// </summary>
public sealed class EmulationService : IEmulationHost
{
    public const string DefaultProfileName = "Default";
    private static readonly TimeSpan ProbeIdleTimeout = TimeSpan.FromSeconds(5);

    private sealed record ActiveProfile(string? FileName, string Name, string? AutoExe);

    private readonly Lock _lock = new();
    private readonly EmulationEngine _engine;
    private readonly ProfileStore _profiles;
    private readonly string _keyboardProfiles;
    private readonly string _settingsPath;
    private readonly string _mode;
    private readonly EmulationSettings _settings;
    private readonly Dictionary<string, ActiveProfile> _active = new();
    private readonly Dictionary<string, (IInputDevice Device, long LastUsed)> _probes = new();
    private readonly ForegroundProcessWatcher? _foreground;
    private readonly Timer? _hotplugTimer;
    private string? _foregroundExe;
    private bool _disposed;

    public EmulationService(EmulationEngine engine, ProfileStore profiles, string settingsPath, string mode,
        bool watchForeground = true, TimeSpan? hotplugInterval = null)
    {
        _engine = engine;
        _profiles = profiles;
        _keyboardProfiles = Path.Combine(profiles.Directory, KeyboardMouseLayout.ProfilesFolder);
        _settingsPath = settingsPath;
        _mode = mode;
        _settings = LoadSettings(settingsPath);
        _engine.PollingRateHz = _settings.PollingRateHz;

        if (watchForeground)
        {
            _foreground = new ForegroundProcessWatcher();
            _foreground.Changed += OnForegroundChanged;
        }
        if (hotplugInterval is { } interval)
            _hotplugTimer = new Timer(_ => PollDevices(), null, TimeSpan.Zero, interval);
        Input.KeyboardMouseProvider.EmergencyStop += OnKeyboardEmergencyStop;
    }

    /// <summary>Panic combo: stop keyboard &amp; mouse emulation and remember it as disabled.</summary>
    public void OnKeyboardEmergencyStop()
    {
        lock (_lock)
        {
            if (_disposed) return;
            var a = AssignmentFor(Input.KeyboardMouseProvider.DeviceId);
            SaveAssignment(a with { Enabled = false });
            if (Find(a.DeviceId) is { } session) StopSession(session);
            Trace.TraceInformation($"PadForge: keyboard & mouse emulation stopped by {Input.KeyboardMouseProvider.EmergencyCombo}.");
        }
    }

    /// <summary>Default wiring: XInput + DirectInput, ViGEmBus, HidHide, data from <paramref name="paths"/>.</summary>
    public static EmulationService CreateDefault(AppPaths paths, string mode) =>
        new(EngineFactory.CreateDefault(paths),
            new ProfileStore(paths.ProfilesDirectory),
            Path.Combine(paths.DataDirectory, "emulation.json"),
            mode,
            watchForeground: true,
            hotplugInterval: TimeSpan.FromSeconds(2));

    public event Action? ShutdownRequested;

    public EmulationEngine Engine => _engine;

    // ---------- queries ----------

    public HostStatus GetStatus()
    {
        lock (_lock)
        {
            var hider = _engine.Hider;
            var hidHide = hider?.IsAvailable == true;
            return new HostStatus(
                _mode,
                _engine.Backends.Select(b => new BackendDto(b.Name, b.UnavailableReason)).ToList(),
                hidHide,
                hidHide ? hider!.HiddenByUs : [],
                SupportedTargets(),
                _engine.MeasuredHz,
                _foregroundExe);
        }
    }

    public IReadOnlyList<DeviceDto> GetDevices()
    {
        lock (_lock)
        {
            var hidHide = _engine.Hider?.IsAvailable == true;
            return _engine.Inputs.Enumerate()
                .Select(d => new DeviceDto(d.Id, d.Name, d.Api, d.VidPid, d.CanHide && hidHide))
                .ToList();
        }
    }

    public IReadOnlyList<SessionDto> GetSessions(bool includeStates)
    {
        lock (_lock) return _engine.Sessions.Select(s => ToDto(s, includeStates)).ToList();
    }

    public SessionDto? GetSession(string deviceId, bool includeStates)
    {
        lock (_lock) return Find(deviceId) is { } s ? ToDto(s, includeStates) : null;
    }

    public DeviceAssignment GetAssignment(string deviceId)
    {
        lock (_lock) return AssignmentFor(deviceId);
    }

    public int GetPollingRate()
    {
        lock (_lock) return _settings.PollingRateHz;
    }

    // ---------- commands ----------

    public SessionDto? Apply(DeviceAssignment assignment)
    {
        lock (_lock)
        {
            var session = Find(assignment.DeviceId);
            if (!assignment.Enabled)
            {
                SaveAssignment(assignment);
                if (session is not null) StopSession(session);
                return null;
            }

            if (session is not null && session.VirtualPad.Kind == assignment.Target && HideState(session) == assignment.Hide
                && Equals(session.VirtualPad.Model, EffectiveModel(assignment, assignment.Target)))
            {
                SaveAssignment(assignment);
                Reapply(session);
                return ToDto(Find(assignment.DeviceId)!, false);
            }

            if (session is not null) StopSession(session);
            try
            {
                var started = StartSession(assignment);
                SaveAssignment(assignment);
                return ToDto(started, false);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ProfileValidationException or IOException)
            {
                SaveAssignment(assignment with { Enabled = false });
                throw new InvalidOperationException(ex.Message, ex);
            }
        }
    }

    public void StopAll()
    {
        lock (_lock)
        {
            foreach (var s in _engine.Sessions.ToList()) _engine.StopSession(s);
            _active.Clear();
            _engine.Stop();
        }
    }

    public void SetPollingRate(int hz)
    {
        lock (_lock)
        {
            _engine.PollingRateHz = hz;
            _settings.PollingRateHz = _engine.PollingRateHz;
            SaveSettings();
        }
    }

    public string? RestoreHiddenDevices()
    {
        lock (_lock) return _engine.RestoreHiddenDevices(out var error) ? null : error;
    }

    public void SendTestFeedback(string deviceId, FeedbackCommand command)
    {
        lock (_lock) Find(deviceId)?.SendTestFeedback(command);
    }

    public PadStateDto? ReadDevice(string deviceId)
    {
        lock (_lock)
        {
            if (Find(deviceId) is { } session)
                return session.GetStats().Status == SessionStatus.Running ? PadStateDto.From(session.GetStats().Raw) : null;

            if (!_probes.TryGetValue(deviceId, out var probe))
            {
                if (_engine.Inputs.Open(deviceId) is not { } device) return null;
                probe = (device, 0);
            }
            var state = new PadState();
            if (!probe.Device.TryRead(ref state))
            {
                probe.Device.Dispose();
                _probes.Remove(deviceId);
                return null;
            }
            _probes[deviceId] = (probe.Device, Stopwatch.GetTimestamp());
            return PadStateDto.From(state);
        }
    }

    public void OnProfileSaved(string fileName)
    {
        lock (_lock)
        {
            foreach (var session in _engine.Sessions.ToList())
            {
                var active = _active.GetValueOrDefault(session.SourceId);
                if (active?.FileName == fileName || AssignmentFor(session.SourceId).ProfileFile == fileName || active?.AutoExe is not null)
                    Reapply(session);
            }
        }
    }

    public void Shutdown()
    {
        StopAll();
        ShutdownRequested?.Invoke();
    }

    // ---------- hot-plug & auto-switch ----------

    /// <summary>Starts emulation for connected devices whose assignment is enabled; closes idle probes.</summary>
    public void PollDevices()
    {
        lock (_lock)
        {
            if (_disposed) return;
            foreach (var (id, probe) in _probes.ToList())
            {
                if (Stopwatch.GetElapsedTime(probe.LastUsed) > ProbeIdleTimeout)
                {
                    probe.Device.Dispose();
                    _probes.Remove(id);
                }
            }

            var pending = _settings.Assignments.Where(a => a.Enabled && Find(a.DeviceId) is null).ToList();
            if (pending.Count == 0) return;

            IReadOnlyList<InputDeviceInfo> present;
            try
            {
                present = _engine.Inputs.Enumerate();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Trace.TraceWarning($"PadForge: enumeration failed: {ex.Message}");
                return;
            }

            foreach (var a in pending.Where(a => present.Any(d => d.Id == a.DeviceId)))
            {
                try
                {
                    StartSession(a);
                }
                catch (Exception ex) when (ex is InvalidOperationException or ProfileValidationException or IOException)
                {
                    Trace.TraceWarning($"PadForge: auto-start of {a.DeviceId} failed: {ex.Message}");
                }
            }
        }
    }

    /// <summary>Feeds the foreground exe (also used by tests and by hosts without a watcher).</summary>
    public void OnForegroundChanged(string? exe)
    {
        lock (_lock)
        {
            if (_disposed) return;
            _foregroundExe = exe;
            foreach (var session in _engine.Sessions.ToList()) ApplyAutoSwitch(session);
        }
    }

    // ---------- internals (call under _lock) ----------

    private EmulationSession? Find(string deviceId) => _engine.Sessions.FirstOrDefault(s => s.SourceId == deviceId);

    private static bool HideState(EmulationSession s) => s.HiddenInstanceId is not null || s.HideWarning is not null;

    private IReadOnlyList<VirtualPadKind> SupportedTargets() =>
        Enum.GetValues<VirtualPadKind>()
            .Where(k => _engine.Backends.Any(b => b.UnavailableReason is null && b.Supports(k)))
            .ToList();

    private DeviceAssignment AssignmentFor(string deviceId) =>
        _settings.Assignments.FirstOrDefault(a => a.DeviceId == deviceId) ?? new DeviceAssignment { DeviceId = deviceId };

    private EmulationSession StartSession(DeviceAssignment a)
    {
        var (profile, active) = BaseProfile(a, a.Target);
        var session = _engine.StartSession(a.DeviceId, CompiledProfile.Compile(profile));
        _active[a.DeviceId] = active;
        _engine.Start();
        ApplyAutoSwitch(session);
        return Find(a.DeviceId) ?? session;
    }

    private void StopSession(EmulationSession session)
    {
        _engine.StopSession(session);
        _active.Remove(session.SourceId);
        if (_engine.Sessions.Count == 0) _engine.Stop();
    }

    private void Reapply(EmulationSession session)
    {
        var (profile, active) = BaseProfile(AssignmentFor(session.SourceId), session.VirtualPad.Kind);
        ApplyProfile(session, profile, active);
        if (Find(session.SourceId) is { } current) ApplyAutoSwitch(current);
    }

    private void ApplyAutoSwitch(EmulationSession session)
    {
        var deviceId = session.SourceId;
        if (IsKeyboard(deviceId)) return; // gamepad profiles (and their auto-switch) never apply to the keyboard
        var current = _active.GetValueOrDefault(deviceId);
        try
        {
            var candidates = _profiles.LoadAll()
                .Where(r => r.Profile is not null)
                .Select(r => new ProfileCandidate(Path.GetFileName(r.Path), r.Profile!));
            var match = AutoSwitchResolver.Resolve(candidates, _foregroundExe, session.Device);
            if (match is not null)
            {
                if (current?.AutoExe == _foregroundExe && current?.FileName == match.FileName) return;
                var profile = match.Profile;
                profile.HideSource = AssignmentFor(deviceId).Hide;
                profile.Model = EffectiveModel(AssignmentFor(deviceId), profile.Target);
                ApplyProfile(session, profile, new ActiveProfile(match.FileName, profile.Name, _foregroundExe));
            }
            else if (current?.AutoExe is not null)
            {
                // Leaving the game: restore the base mapping but keep the virtual pad type (no re-plug on alt-tab).
                var (profile, active) = BaseProfile(AssignmentFor(deviceId), session.VirtualPad.Kind);
                ApplyProfile(session, profile, active);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ProfileValidationException or IOException)
        {
            Trace.TraceWarning($"PadForge: auto-switch for {deviceId} failed: {ex.Message}");
        }
    }

    /// <summary>Hot-swaps the profile, or recreates the virtual pad when the target kind or hiding differs.</summary>
    private void ApplyProfile(EmulationSession session, Profile profile, ActiveProfile active)
    {
        var compiled = CompiledProfile.Compile(profile);
        if (profile.Target == session.VirtualPad.Kind && profile.HideSource == HideState(session)
            && Equals(profile.Model, session.VirtualPad.Model))
        {
            session.SetProfile(compiled);
        }
        else
        {
            _engine.StopSession(session);
            _engine.StartSession(session.SourceId, compiled);
        }
        _active[session.SourceId] = active;
    }

    /// <summary>The assignment's model when it fits the pad kind actually emulated (e.g. not after auto-switching to DS4).</summary>
    private static PadModel? EffectiveModel(DeviceAssignment a, VirtualPadKind target) =>
        a.Model is { } m && m.Kind == target && ControllerModels.IsCompatible(target, m) ? m : null;

    private static bool IsKeyboard(string deviceId) => deviceId == Input.KeyboardMouseProvider.DeviceId;

    private (Profile Profile, ActiveProfile Active) BaseProfile(DeviceAssignment a, VirtualPadKind target)
    {
        if (IsKeyboard(a.DeviceId)) return KeyboardProfile(a, target);
        Profile profile;
        if (a.ProfileFile is null || !File.Exists(Path.Combine(_profiles.Directory, a.ProfileFile)))
        {
            // No profile, or it was deleted (possibly while shared by several pads): fall back to "buttons as is".
            profile = new Profile { Name = DefaultProfileName };
            a = a with { ProfileFile = null };
        }
        else
        {
            var loaded = ProfileStore.Load(Path.Combine(_profiles.Directory, a.ProfileFile));
            profile = loaded.Profile ?? throw new InvalidOperationException($"Profile '{a.ProfileFile}': {loaded.Error}");
        }
        profile.Target = target;
        profile.HideSource = a.Hide;
        profile.Model = EffectiveModel(a, target);
        return (profile, new ActiveProfile(a.ProfileFile, profile.Name, null));
    }

    /// <summary>
    /// The keyboard uses keyboard profiles (profiles/keyboard): the chosen one drives the keys → pad layout, and the
    /// pad itself gets a pass-through mapping. A missing file (or an old gamepad profile name) falls back to the default.
    /// </summary>
    private (Profile Profile, ActiveProfile Active) KeyboardProfile(DeviceAssignment a, VirtualPadKind target)
    {
        var file = a.ProfileFile;
        var path = file is null ? null : Path.Combine(_keyboardProfiles, file);
        if (path is not null && !File.Exists(path))
        {
            file = null;
            path = null;
        }
        if (_engine.Inputs.Find<Input.KeyboardMouseProvider>() is { } keyboard) keyboard.ActiveLayoutPath = path ?? keyboard.LayoutPath;

        var name = path is null ? DefaultProfileName : KeyboardMouseLayout.Load(path).Name ?? Path.GetFileNameWithoutExtension(path);
        var profile = new Profile { Name = name, Target = target, HideSource = a.Hide, Model = EffectiveModel(a, target) };
        return (profile, new ActiveProfile(file, name, null));
    }

    private SessionDto ToDto(EmulationSession s, bool includeStates)
    {
        var stats = s.GetStats();
        var active = _active.GetValueOrDefault(s.SourceId);
        return new SessionDto(
            s.SourceId,
            s.Device?.Name,
            s.VirtualPad.Kind,
            s.VirtualPad.XInputSlot,
            stats.Status == SessionStatus.WaitingForDevice,
            stats.Frames,
            stats.Submits,
            stats.LastLatencyMs,
            stats.MaxLatencyMs,
            s.HiddenInstanceId,
            s.HideWarning,
            active?.Name,
            active?.FileName,
            active?.AutoExe,
            stats.LastFeedback,
            includeStates ? PadStateDto.From(stats.Raw) : null,
            includeStates ? PadStateDto.From(stats.Mapped) : null);
    }

    private void SaveAssignment(DeviceAssignment a)
    {
        _settings.Assignments.RemoveAll(x => x.DeviceId == a.DeviceId);
        _settings.Assignments.Add(a);
        SaveSettings();
    }

    private static EmulationSettings LoadSettings(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<EmulationSettings>(File.ReadAllText(path), ProfileSerializer.Options)
                       ?? new EmulationSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"PadForge: emulation settings ignored: {ex.Message}");
        }
        return new EmulationSettings();
    }

    private void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
            var tmp = _settingsPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_settings, ProfileSerializer.Options));
            File.Move(tmp, _settingsPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"PadForge: emulation settings not saved: {ex.Message}");
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
        }
        Input.KeyboardMouseProvider.EmergencyStop -= OnKeyboardEmergencyStop;
        _hotplugTimer?.Dispose();
        _foreground?.Dispose();
        lock (_lock)
        {
            foreach (var (_, probe) in _probes) probe.Device.Dispose();
            _probes.Clear();
        }
        _engine.Dispose();
    }
}
