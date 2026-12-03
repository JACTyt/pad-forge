using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PadForge.App.Services;
using PadForge.Core;
using PadForge.Core.Mapping;
using PadForge.Core.Profiles;
using PadForge.Core.Hosting;

namespace PadForge.App.ViewModels;

public sealed record TargetOption(VirtualPadKind Kind, string Name, bool IsAvailable)
{
    public override string ToString() => Name;
}

public sealed record SourceOption(ControlRef Control, string Name)
{
    public override string ToString() => Name;
}

public sealed record DeviceOption(DeviceDto Device)
{
    public bool Matches(DeviceMatch m) =>
        (m.Api is null || string.Equals(m.Api, Device.Api, StringComparison.OrdinalIgnoreCase))
        && (m.Vid is null || Device.VidPid.StartsWith(m.Vid + ":", StringComparison.OrdinalIgnoreCase))
        && (m.Pid is null || Device.VidPid.EndsWith(":" + m.Pid, StringComparison.OrdinalIgnoreCase))
        && (m.Name is null || Device.Name.Contains(m.Name, StringComparison.OrdinalIgnoreCase));

    public override string ToString() => $"{Device.Name} ({DisplayNames.ApiDisplayName(Device.Api)})";
}

/// <summary>One target control of the virtual pad and the physical control that drives it.</summary>
public sealed partial class BindingItemViewModel(ControlRef target, string label, double x, double y) : ObservableObject
{
    public ControlRef Target { get; } = target;
    public string Label { get; } = label;
    public double X { get; } = x;
    public double Y { get; } = y;
    public bool IsAxis => Target.Kind == ControlKind.Axis;
    public string TargetTitle => L.F("Ціль: {0}", Label);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SourceShort), nameof(IsRemapped), nameof(Tip))]
    private SourceOption? _source;

    [ObservableProperty]
    private float? _threshold;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRemapped), nameof(Tip))]
    private bool _invert;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isActive;

    public string Tip => $"{Label} ← {Source?.Name ?? "—"}";

    public string SourceShort => Source is null || Source.Control == ControlRef.None ? "—" : Source.Control.ToName();
    public bool IsRemapped => Source?.Control != Target || Invert || Threshold is not null;

    public double ThresholdValue
    {
        get => Threshold ?? 0;
        set
        {
            Threshold = value <= 0 ? null : (float)Math.Round(value, 2);
            OnPropertyChanged();
        }
    }

    public TargetBinding ToBinding() => new(Target, Source?.Control ?? ControlRef.None, Threshold, Invert);
}

public sealed partial class StickEditorViewModel : ObservableObject
{
    private readonly CurveSpec _originalCurve;

    public StickEditorViewModel(string title, StickSettings s)
    {
        Title = title;
        _originalCurve = s.Curve;
        Deadzone = s.Deadzone;
        OuterDeadzone = s.OuterDeadzone;
        IsAxial = s.Shape == DeadzoneShape.Axial;
        InvertX = s.InvertX;
        InvertY = s.InvertY;
        CurveIndex = s.Curve.Kind switch { CurveKind.Exponent => 1, CurveKind.Points => 2, _ => 0 };
        Exponent = s.Curve.Kind == CurveKind.Exponent ? s.Curve.Exponent : 1.5;
    }

    public string Title { get; }
    public IReadOnlyList<string> CurveKinds { get; } = [L.T("Лінійна"), L.T("Експонента"), L.T("Власні точки (з JSON)")];

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Curve))] private double _deadzone;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Curve))] private double _outerDeadzone;
    [ObservableProperty] private bool _isAxial;
    [ObservableProperty] private bool _invertX;
    [ObservableProperty] private bool _invertY;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Curve), nameof(IsExponent))] private int _curveIndex;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Curve))] private double _exponent;
    [ObservableProperty] private double _liveMagnitude = -1;

    public bool IsExponent => CurveIndex == 1;

    public CurveSpec Curve => CurveIndex switch
    {
        1 => CurveSpec.Exp((float)Math.Max(0.1, Exponent)),
        2 => _originalCurve.Kind == CurveKind.Points ? _originalCurve : CurveSpec.Linear,
        _ => CurveSpec.Linear,
    };

    public void WriteTo(StickSettings s)
    {
        s.Deadzone = (float)Math.Round(Deadzone, 3);
        s.OuterDeadzone = (float)Math.Round(OuterDeadzone, 3);
        s.Shape = IsAxial ? DeadzoneShape.Axial : DeadzoneShape.Radial;
        s.Curve = Curve;
        s.InvertX = InvertX;
        s.InvertY = InvertY;
    }
}

/// <summary>Visual profile editor: target pad layout with learn mode, sticks/triggers, feedback and auto-switch.</summary>
public sealed partial class ProfileEditorViewModel : ObservableObject, IDisposable
{
    private readonly AppServices _services;
    private readonly string _path;
    private readonly Profile _original;
    private readonly IReadOnlyList<MapRule> _extraRules;
    private readonly Action<bool> _close;
    private readonly DispatcherTimer _timer;
    private bool _hasLive;
    private PadState _live;
    private PadState _learnBaseline;
    private long _learnStarted;

    public ProfileEditorViewModel(AppServices services, string path, Profile profile, Action<bool> close,
        VirtualPadKind? embeddedTarget = null, string? deviceId = null)
    {
        _services = services;
        _path = path;
        _original = profile;
        _close = close;

        Name = profile.Name;
        Targets = Enum.GetValues<VirtualPadKind>().Select(k => new TargetOption(k, k.ToDisplayName(), true)).ToList();
        IsEmbedded = embeddedTarget is not null;
        var target = embeddedTarget ?? profile.Target;
        SelectedTarget = Targets.First(t => t.Kind == target);
        HideSource = profile.HideSource;
        foreach (var p in profile.AutoSwitch?.Processes ?? []) Processes.Add(p);

        SourceOptions = [new SourceOption(ControlRef.None, L.T("— вимкнено"))];
        foreach (var c in ControlRef.All) SourceOptions.Add(new SourceOption(c, DescribeSource(c)));

        var table = MappingTable.FromRules(profile.Map, MappingTable.TargetsFor(profile.Target));
        _extraRules = table.ExtraRules;
        BuildBindings(target, MappingTable.FromRules(profile.Map, MappingTable.TargetsFor(target)).Bindings);

        LeftStick = new StickEditorViewModel(L.T("Лівий стік"), profile.Sticks.Left);
        RightStick = new StickEditorViewModel(L.T("Правий стік"), profile.Sticks.Right);
        LeftTriggerDeadzone = profile.Triggers.Left.Deadzone;
        RightTriggerDeadzone = profile.Triggers.Right.Deadzone;

        var f = profile.Feedback;
        RumbleScale = f.RumbleScale;
        LowFreqScale = f.LowFreqScale;
        HighFreqScale = f.HighFreqScale;
        TriggerToMain = f.TriggerToMain;
        WatchdogSeconds = f.WatchdogSeconds;
        OverrideLightbar = f.Lightbar is not null;
        Lightbar = f.Lightbar ?? "#2050FF";

        AdvancedInfo = BuildAdvancedInfo(profile);

        try
        {
            foreach (var d in services.Host.GetDevices()) Devices.Add(new DeviceOption(d));
        }
        catch (InvalidOperationException ex)
        {
            LearnStatus = ex.Message;
        }
        SelectedDevice = Devices.FirstOrDefault(d => d.Device.Id == deviceId)
                         ?? Devices.FirstOrDefault(d => d.Matches(profile.Source.Match)) ?? Devices.FirstOrDefault();

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Input, (_, _) => Tick());
        _timer.Start();
    }

    public string FileName => Path.GetFileName(_path);

    /// <summary>Shown inside a device page: target comes from the device; header and hide option are hidden.</summary>
    public bool IsEmbedded { get; }
    public Avalonia.Thickness OuterMargin => IsEmbedded ? new Avalonia.Thickness(0, 12, 0, 0) : new Avalonia.Thickness(32, 24);
    public string FileLabel => L.F("Файл: {0}", FileName);
    public IReadOnlyList<TargetOption> Targets { get; }
    public ObservableCollection<SourceOption> SourceOptions { get; }
    public ObservableCollection<BindingItemViewModel> Buttons { get; } = [];
    public ObservableCollection<BindingItemViewModel> Analogs { get; } = [];
    public ObservableCollection<string> Processes { get; } = [];
    public ObservableCollection<string> RunningProcesses { get; } = [];
    public ObservableCollection<DeviceOption> Devices { get; } = [];
    public StickEditorViewModel LeftStick { get; }
    public StickEditorViewModel RightStick { get; }
    public string AdvancedInfo { get; }
    public bool HasAdvancedInfo => AdvancedInfo.Length > 0;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private TargetOption _selectedTarget = null!;
    [ObservableProperty] private bool _hideSource;
    [ObservableProperty] private string _newProcess = "";
    [ObservableProperty] private string? _selectedRunningProcess;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasSelection))] private BindingItemViewModel? _selected;
    [ObservableProperty] private DeviceOption? _selectedDevice;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(LearnCommand))] private bool _isLearning;
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(LearnCommand))] private bool _isLearningAll;
    [ObservableProperty] private string _learnStatus = L.T("Оберіть контрол на схемі, натисніть «Навчити» і натисніть кнопку або відхиліть стік на фізичному контролері.");
    [ObservableProperty] private double _leftTriggerDeadzone;
    [ObservableProperty] private double _rightTriggerDeadzone;
    [ObservableProperty] private double _liveLeftTrigger = -1;
    [ObservableProperty] private double _liveRightTrigger = -1;
    [ObservableProperty] private double _rumbleScale;
    [ObservableProperty] private double _lowFreqScale;
    [ObservableProperty] private double _highFreqScale;
    [ObservableProperty] private double _triggerToMain;
    [ObservableProperty] private double _watchdogSeconds;
    [ObservableProperty] private bool _overrideLightbar;
    [ObservableProperty] private string _lightbar = "";
    [ObservableProperty] private string? _error;

    public bool HasSelection => Selected is not null;

    // ---------- layout ----------

    partial void OnSelectedTargetChanged(TargetOption value)
    {
        if (Buttons.Count == 0 && Analogs.Count == 0) return;
        var current = Buttons.Concat(Analogs).Select(b => b.ToBinding()).ToDictionary(b => b.Target);
        var targets = MappingTable.TargetsFor(value.Kind);
        BuildBindings(value.Kind, targets.Select(t => current.GetValueOrDefault(t) ?? new TargetBinding(t, t)).ToList());
    }

    private void BuildBindings(VirtualPadKind kind, IReadOnlyList<TargetBinding> bindings)
    {
        Selected = null;
        Buttons.Clear();
        Analogs.Clear();
        foreach (var b in bindings)
        {
            var (label, x, y) = PadLayout.Describe(kind, b.Target);
            var item = new BindingItemViewModel(b.Target, label, x, y)
            {
                Source = SourceOptions.First(o => o.Control == b.Source),
                Threshold = b.Threshold,
                Invert = b.Invert,
            };
            (b.Target.Kind == ControlKind.Axis ? Analogs : Buttons).Add(item);
        }
    }

    [RelayCommand]
    private void Select(BindingItemViewModel item)
    {
        if (Selected is not null) Selected.IsSelected = false;
        Selected = item;
        item.IsSelected = true;
        IsLearning = false;
        if (IsLearningAll) StopLearnAll();
    }

    [RelayCommand]
    private void ResetSelected()
    {
        if (Selected is null) return;
        Selected.Source = SourceOptions.First(o => o.Control == Selected.Target);
        Selected.Threshold = null;
        Selected.Invert = false;
    }

    [RelayCommand]
    private void ResetAll()
    {
        foreach (var b in Buttons.Concat(Analogs))
        {
            b.Source = SourceOptions.First(o => o.Control == b.Target);
            b.Threshold = null;
            b.Invert = false;
        }
    }

    // ---------- learn mode & live input ----------

    partial void OnSelectedDeviceChanged(DeviceOption? value)
    {
        _hasLive = false;
        _live = default;
    }

    [RelayCommand(CanExecute = nameof(CanLearn))]
    private void Learn()
    {
        if (Selected is null || !_hasLive)
        {
            LearnStatus = !_hasLive ? L.T("Немає фізичного пристрою для навчання.") : L.T("Спершу оберіть контрол на схемі.");
            return;
        }
        _learnBaseline = _live;
        _learnStarted = Stopwatch.GetTimestamp();
        IsLearning = true;
        LearnStatus = L.F("«{0}»: натисніть кнопку або відхиліть стік на фізичному контролері… (10 с)", Selected.Label);
    }

    private bool CanLearn() => !IsLearning && !IsLearningAll;

    // ---------- remap everything, step by step ----------

    private readonly List<BindingItemViewModel> _learnAllQueue = [];
    private int _learnAllIndex;
    private PadState _restState;
    private bool _awaitingRelease;

    [RelayCommand]
    private void LearnAll()
    {
        if (!_hasLive)
        {
            LearnStatus = L.T("Немає фізичного пристрою для навчання.");
            return;
        }
        _learnAllQueue.Clear();
        _learnAllQueue.AddRange(Buttons); // buttons, then triggers (same list)
        _learnAllQueue.AddRange(Analogs); // stick axes last
        _restState = _live;
        _learnAllIndex = -1;
        IsLearning = false;
        IsLearningAll = true;
        NextLearnStep();
    }

    [RelayCommand]
    private void SkipLearnStep()
    {
        if (IsLearningAll) NextLearnStep();
    }

    [RelayCommand]
    private void StopLearnAll()
    {
        if (!IsLearningAll) return;
        IsLearningAll = false;
        LearnStatus = L.F("Перемапування зупинено: {0} з {1}. Не забудьте зберегти профіль.",
            Math.Max(0, _learnAllIndex), _learnAllQueue.Count);
    }

    private void NextLearnStep()
    {
        _learnAllIndex++;
        if (Selected is not null) Selected.IsSelected = false;
        if (_learnAllIndex >= _learnAllQueue.Count)
        {
            IsLearningAll = false;
            Selected = null;
            LearnStatus = L.T("Перемапування завершено. Перевірте схему і збережіть профіль.");
            return;
        }
        var item = _learnAllQueue[_learnAllIndex];
        Selected = item;
        item.IsSelected = true;
        _awaitingRelease = true; // wait for the previous control to return to rest before listening
        LearnStatus = L.F("{0}/{1} «{2}»: {3}", _learnAllIndex + 1, _learnAllQueue.Count, item.Label, LearnHint(item.Target));
    }

    private static string LearnHint(ControlRef target) => target.Kind switch
    {
        ControlKind.Axis when target.Index is (byte)PadAxis.LeftX or (byte)PadAxis.RightX => L.T("відхиліть стік вправо"),
        ControlKind.Axis => L.T("відхиліть стік вгору"),
        _ => L.T("натисніть на контролері"),
    };

    /// <summary>True when every control is back where it was when the remap started.</summary>
    private static bool IsAtRest(in PadState s, in PadState rest)
    {
        if (s.Buttons != rest.Buttons) return false;
        if (Math.Abs(s.LeftTrigger - rest.LeftTrigger) > 0.3f || Math.Abs(s.RightTrigger - rest.RightTrigger) > 0.3f) return false;
        for (var i = 0; i < PadState.AxisCount; i++)
        {
            if (Math.Abs(s.Axes[i] - rest.Axes[i]) > 0.3f) return false;
        }
        return true;
    }

    private void LearnAllTick()
    {
        if (Selected is not { } item) return;
        if (_awaitingRelease)
        {
            if (!IsAtRest(_live, _restState)) return;
            _awaitingRelease = false;
            _learnBaseline = _live;
            return;
        }
        if (LearnDetector.Detect(_learnBaseline, _live, item.Target) is not { } detected) return;

        item.Source = SourceOptions.First(o => o.Control == detected);
        item.Threshold = null;
        // Full axis: the user pushed right / up, so a negative move means the axis is reversed.
        item.Invert = detected.IsSigned && _live.Axes[detected.Index] - _learnBaseline.Axes[detected.Index] < 0;
        NextLearnStep();
    }

    private void Tick()
    {
        if (SelectedDevice is not { } device) return;
        PadStateDto? state;
        try
        {
            state = _services.Host.ReadDevice(device.Device.Id);
        }
        catch (InvalidOperationException ex)
        {
            state = null;
            LearnStatus = ex.Message;
        }
        if (state is null)
        {
            if (_hasLive) LearnStatus = L.T("Пристрій відключено.");
            _hasLive = false;
            IsLearning = false;
            IsLearningAll = false;
            return;
        }
        _live = state.ToPadState();
        _hasLive = true;

        LeftStick.LiveMagnitude = Math.Min(1, Math.Sqrt(Sq(_live.Get(PadAxis.LeftX)) + Sq(_live.Get(PadAxis.LeftY))));
        RightStick.LiveMagnitude = Math.Min(1, Math.Sqrt(Sq(_live.Get(PadAxis.RightX)) + Sq(_live.Get(PadAxis.RightY))));
        LiveLeftTrigger = _live.LeftTrigger;
        LiveRightTrigger = _live.RightTrigger;
        foreach (var b in Buttons.Concat(Analogs))
        {
            var src = b.Source?.Control ?? ControlRef.None;
            b.IsActive = src.Kind != ControlKind.None && Math.Abs(src.Read(_live)) >= 0.5f;
        }

        if (IsLearningAll)
        {
            LearnAllTick();
            return;
        }
        if (!IsLearning || Selected is null) return;
        if (Stopwatch.GetElapsedTime(_learnStarted) > TimeSpan.FromSeconds(10))
        {
            IsLearning = false;
            LearnStatus = L.T("Час вийшов — нічого не натиснуто.");
            return;
        }
        if (LearnDetector.Detect(_learnBaseline, _live, Selected.Target) is { } detected)
        {
            Selected.Source = SourceOptions.First(o => o.Control == detected);
            IsLearning = false;
            LearnStatus = $"«{Selected.Label}» ← {DescribeSource(detected)}";
        }
    }

    private static double Sq(double v) => v * v;

    // ---------- auto-switch ----------

    [RelayCommand]
    private void RefreshRunningProcesses()
    {
        RunningProcesses.Clear();
        var names = Process.GetProcesses()
            .Where(p =>
            {
                try
                {
                    return p.MainWindowHandle != IntPtr.Zero;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            })
            .Select(p => p.ProcessName + ".exe")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase);
        foreach (var n in names) RunningProcesses.Add(n);
    }

    partial void OnSelectedRunningProcessChanged(string? value)
    {
        if (value is not null) NewProcess = value;
    }

    [RelayCommand]
    private void AddProcess()
    {
        var exe = NewProcess.Trim();
        if (exe.Length == 0) return;
        if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";
        if (!Processes.Contains(exe, StringComparer.OrdinalIgnoreCase)) Processes.Add(exe);
        NewProcess = "";
    }

    [RelayCommand]
    private void RemoveProcess(string exe) => Processes.Remove(exe);

    // ---------- save ----------

    [RelayCommand]
    private void Save()
    {
        Error = null;
        try
        {
            var p = ProfileSerializer.Deserialize(ProfileSerializer.Serialize(_original)); // deep copy keeps unknown parts
            p.Name = Name.Trim();
            p.Target = SelectedTarget.Kind;
            p.HideSource = HideSource;
            p.AutoSwitch = Processes.Count > 0 ? new AutoSwitchSettings { Processes = Processes.ToList() } : null;
            p.Map = MappingTable.ToRules(Buttons.Concat(Analogs).Select(b => b.ToBinding()), _extraRules);
            LeftStick.WriteTo(p.Sticks.Left);
            RightStick.WriteTo(p.Sticks.Right);
            p.Triggers.Left.Deadzone = (float)Math.Round(LeftTriggerDeadzone, 3);
            p.Triggers.Right.Deadzone = (float)Math.Round(RightTriggerDeadzone, 3);
            p.Feedback.RumbleScale = (float)Math.Round(RumbleScale, 2);
            p.Feedback.LowFreqScale = (float)Math.Round(LowFreqScale, 2);
            p.Feedback.HighFreqScale = (float)Math.Round(HighFreqScale, 2);
            p.Feedback.TriggerToMain = (float)Math.Round(TriggerToMain, 2);
            p.Feedback.WatchdogSeconds = (float)Math.Round(WatchdogSeconds, 1);
            p.Feedback.Lightbar = OverrideLightbar ? Lightbar.Trim() : null;

            _services.Profiles.Save(p, FileName);
            _services.Host.OnProfileSaved(FileName);
            _close(true);
        }
        catch (ProfileValidationException ex)
        {
            Error = string.Join(Environment.NewLine, ex.Errors);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Error = ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel() => _close(false);

    // ---------- helpers ----------

    private static string BuildAdvancedInfo(Profile p)
    {
        var parts = new List<string>();
        var extra = MappingTable.FromRules(p.Map, MappingTable.TargetsFor(p.Target)).ExtraRules;
        if (extra.Count > 0)
            parts.Add(L.T("Додаткові правила з JSON (збережуться без змін): ") +
                      string.Join(", ", extra.Select(r => $"{r.From} → {r.To}")));
        if (p.Layers.Count > 0)
            parts.Add(L.F("Шари (shift-layers): {0} — редагуються в JSON і збережуться без змін.", p.Layers.Count));
        return string.Join(Environment.NewLine, parts);
    }

    public static string DescribeSource(ControlRef c) => c.Kind switch
    {
        ControlKind.None => L.T("— вимкнено"),
        ControlKind.Button => (PadButton)c.Index switch
        {
            PadButton.South => "A / ✕ (south)",
            PadButton.East => "B / ○ (east)",
            PadButton.West => "X / □ (west)",
            PadButton.North => "Y / △ (north)",
            PadButton.LeftShoulder => "LB / L1",
            PadButton.RightShoulder => "RB / R1",
            PadButton.Back => "Back / Share",
            PadButton.Start => "Start / Options",
            PadButton.LeftStick => "LS / L3",
            PadButton.RightStick => "RS / R3",
            PadButton.Guide => "Guide / PS",
            PadButton.DpadUp => "D-pad ↑",
            PadButton.DpadDown => "D-pad ↓",
            PadButton.DpadLeft => "D-pad ←",
            PadButton.DpadRight => "D-pad →",
            PadButton.Touchpad => L.T("Тачпад (клік)"),
            PadButton.Misc => "Share (Xbox) / Mic",
            _ => L.F("Кнопка {0}", c.Index),
        },
        ControlKind.Trigger => c.Index == 0 ? "LT / L2" : "RT / R2",
        ControlKind.Axis => L.F("Вісь {0}", c.ToName()) + c.Half switch
        {
            AxisHalf.Positive => L.T(" (лише +)"),
            AxisHalf.Negative => L.T(" (лише −)"),
            AxisHalf.Unipolar => L.T(" (як тригер 0..1)"),
            _ => "",
        },
        _ => c.ToName(),
    };

    public void Dispose()
    {
        _timer.Stop();
    }
}
