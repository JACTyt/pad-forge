using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PadForge.App.Services;
using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Hosting;
using PadForge.Core.Profiles;

namespace PadForge.App.ViewModels;

/// <summary>Emulation target choice shown as a tile.</summary>
public sealed partial class TargetCardViewModel(VirtualPadKind kind, bool available) : ObservableObject
{
    public VirtualPadKind Kind { get; } = kind;
    public string Name { get; } = kind.ToDisplayName();
    public bool IsAvailable { get; } = available;

    public string Note => IsAvailable ? ""
        : Kind == VirtualPadKind.DualSense ? L.T("потрібен VIIPER")
        : L.T("у розробці");

    [ObservableProperty] private bool _isSelected;
}

public sealed partial class InputOption(DeviceDto device) : ObservableObject
{
    public DeviceDto Device { get; } = device;
    public string Label { get; } = DisplayNames.ApiDisplayName(device.Api);

    public string Tip => Device.Api == "xinput"
        ? L.T("XInput: правильна розкладка і вібрація з коробки.")
        : L.T("DirectInput: можна сховати оригінал (HidHide); кнопки, можливо, доведеться перепризначити.");

    [ObservableProperty] private bool _isSelected;
}

public sealed record ProfileRow(string? FileName, string Name, string Target, string? Auto, bool IsAssigned, bool IsDefault)
{
    public bool HasAuto => Auto is not null;
}

/// <summary>Live view of one pad state (sticks, triggers, pressed buttons).</summary>
public sealed partial class PadSnapshot : ObservableObject
{
    [ObservableProperty] private uint _buttons;
    [ObservableProperty] private double _leftX;
    [ObservableProperty] private double _leftY;
    [ObservableProperty] private double _rightX;
    [ObservableProperty] private double _rightY;
    [ObservableProperty] private double _leftTrigger;
    [ObservableProperty] private double _rightTrigger;

    public ObservableCollection<string> Pressed { get; } = [];

    private uint _lastButtons = uint.MaxValue;

    public void Update(in PadState s)
    {
        LeftX = s.Get(PadAxis.LeftX);
        LeftY = s.Get(PadAxis.LeftY);
        RightX = s.Get(PadAxis.RightX);
        RightY = s.Get(PadAxis.RightY);
        LeftTrigger = s.LeftTrigger;
        RightTrigger = s.RightTrigger;
        Buttons = s.Buttons;
        if (s.Buttons == _lastButtons) return;
        _lastButtons = s.Buttons;
        Pressed.Clear();
        for (var i = 0; i < PadState.ButtonCount; i++)
        {
            if (s.IsPressed(i)) Pressed.Add(Enum.IsDefined((PadButton)i) ? ((PadButton)i).ToString() : "button" + i);
        }
    }
}

/// <summary>
/// A device's page: what to emulate, mapping (the assigned profile's editor), profiles, live test and — for the
/// keyboard &amp; mouse — key bindings.
/// </summary>
public sealed partial class DeviceDetailViewModel : ObservableObject, IDisposable
{
    public const int TabEmulation = 0, TabMapping = 1, TabProfiles = 2, TabTest = 3, TabKeys = 4;

    private readonly AppServices _services;
    private readonly Action<DeviceDto> _switchInput;
    private readonly Action _helpChanged;
    private readonly DispatcherTimer _testTimer;
    private DeviceAssignment _assignment;
    private bool _suppress;
    private bool _shown;

    public DeviceDetailViewModel(AppServices services, DeviceDto device, IReadOnlyList<DeviceDto> entries,
        IReadOnlyList<VirtualPadKind> supported, Action<DeviceDto> switchInput, Action helpChanged)
    {
        _services = services;
        _switchInput = switchInput;
        _helpChanged = helpChanged;
        Device = device;
        foreach (var e in entries) Inputs.Add(new InputOption(e) { IsSelected = e.Id == device.Id });

        try
        {
            _assignment = services.Host.GetAssignment(device.Id);
        }
        catch (InvalidOperationException ex)
        {
            _assignment = new DeviceAssignment { DeviceId = device.Id };
            Error = ex.Message;
        }

        foreach (var k in new[] { VirtualPadKind.Xbox360, VirtualPadKind.DualShock4, VirtualPadKind.DualSense, VirtualPadKind.XboxSeries })
            Targets.Add(new TargetCardViewModel(k, supported.Contains(k)) { IsSelected = k == _assignment.Target });

        HeroKind = _assignment.Target;
        _suppress = true;
        IsEmulating = _assignment.Enabled;
        Hide = _assignment.Hide && device.CanHide;
        _suppress = false;

        if (IsKeyboardMouse) KeyboardEditor = new KeyboardMouseEditorViewModel(services, () => { }, embedded: true);
        ReloadProfiles();
        RebuildEditor();
        _testTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => UpdateTest());
    }

    public DeviceDto Device { get; }
    public string Name => DisplayName ?? (IsKeyboardMouse ? L.T("Клавіатура й миша") : Device.Name);

    /// <summary>Friendly name of the physical controller (from the device list).</summary>
    public string? DisplayName { get; init; }
    public bool IsKeyboardMouse => Device.Api == "kbm";
    public string Subtitle => IsKeyboardMouse ? "KB+M" : $"{DisplayNames.ApiDisplayName(Device.Api)} · {Device.VidPid}";
    public Geometry? Icon => Icons.Get(IsKeyboardMouse ? "KeyboardOutline" : "GamepadVariantOutline");
    public bool CanHide => Device.CanHide;

    public string HideHint => Device.CanHide ? L.T("Гра бачитиме лише віртуальний контролер.")
        : IsKeyboardMouse ? L.T("Клавіатура й миша не приховуються.")
        : Device.Api == "xinput" ? L.T("Для XInput недоступно — використайте DirectInput-вхід.")
        : L.T("Потрібен HidHide.");

    public string EmergencyCombo => Engine.Input.KeyboardMouseProvider.EmergencyCombo;

    public ObservableCollection<TargetCardViewModel> Targets { get; } = [];
    public ObservableCollection<InputOption> Inputs { get; } = [];
    public bool HasInputChoice => Inputs.Count > 1;

    /// <summary>Live state for the hero illustration: what the game sees while emulating, else the raw pad.</summary>
    public PadSnapshot Live { get; } = new();

    [ObservableProperty] private VirtualPadKind _heroKind;
    public ObservableCollection<ProfileRow> Profiles { get; } = [];
    public PadSnapshot Physical { get; } = new();
    public PadSnapshot Virtual { get; } = new();
    public KeyboardMouseEditorViewModel? KeyboardEditor { get; }

    /// <summary>Set by the view: file picker for profile import.</summary>
    public Func<Task<IReadOnlyList<string>>>? PickFiles { get; set; }

    [ObservableProperty] private bool _isEmulating;
    [ObservableProperty] private bool _hide;
    [ObservableProperty] private bool _isOn;
    [ObservableProperty] private bool _isWaiting;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _activeProfile = "";
    [ObservableProperty] private string? _autoExe;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _message;
    [ObservableProperty] private string _testStats = "";
    [ObservableProperty] private int _selectedTab;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditor))]
    private ProfileEditorViewModel? _editor;

    public bool HasEditor => Editor is not null;
    public bool HasAuto => AutoExe is not null;
    partial void OnAutoExeChanged(string? value) => OnPropertyChanged(nameof(HasAuto));

    public PageHelp.Topic HelpTopic => SelectedTab switch
    {
        TabMapping => PageHelp.Topic.ProfileEditor,
        TabProfiles => PageHelp.Topic.Profiles,
        TabTest => PageHelp.Topic.Tester,
        TabKeys => PageHelp.Topic.KeyboardEditor,
        _ => PageHelp.Topic.DeviceEmulation,
    };

    partial void OnSelectedTabChanged(int value)
    {
        _helpChanged();
        if (IsLiveTab(value) && _shown) _testTimer.Start();
        else _testTimer.Stop();
    }

    public void OnShown()
    {
        _shown = true;
        if (IsLiveTab(SelectedTab)) _testTimer.Start();
    }

    public void OnHidden()
    {
        _shown = false;
        _testTimer.Stop();
    }

    private static bool IsLiveTab(int tab) => tab is TabEmulation or TabTest;

    /// <summary>Moves this controller's settings to another input (XInput ↔ DirectInput) of the same pad.</summary>
    [RelayCommand]
    private void SelectInput(InputOption option)
    {
        if (option.Device.Id == Device.Id) return;
        try
        {
            _services.Host.Apply(_assignment with { Enabled = false });
            var moved = _assignment with
            {
                DeviceId = option.Device.Id,
                Hide = _assignment.Hide && option.Device.CanHide,
            };
            _services.Host.Apply(moved);
            _switchInput(option.Device);
        }
        catch (InvalidOperationException ex)
        {
            Error = ex.Message;
        }
    }

    // ---------- emulation ----------

    partial void OnIsEmulatingChanged(bool value) => Push(_assignment with { Enabled = value });
    partial void OnHideChanged(bool value) => Push(_assignment with { Hide = value });

    [RelayCommand]
    private void SelectTarget(TargetCardViewModel card)
    {
        if (!card.IsAvailable)
        {
            Error = card.Kind == VirtualPadKind.DualSense
                ? L.T("Для віртуального DualSense потрібен VIIPER — див. «Драйвери».")
                : L.T("Цей тип ще в розробці — див. «Довідка».");
            return;
        }
        foreach (var t in Targets) t.IsSelected = t == card;
        HeroKind = card.Kind;
        Push(_assignment with { Target = card.Kind });
        RebuildEditor();
    }

    /// <summary>Saves the assignment; the host starts, restarts or stops emulation to match.</summary>
    private void Push(DeviceAssignment next)
    {
        if (_suppress) return;
        Error = null;
        try
        {
            var session = _services.Host.Apply(next);
            _assignment = next;
            if (session?.HideWarning is { } w) Error = L.F("Не приховано: {0}", w);
            Update(session);
        }
        catch (InvalidOperationException ex)
        {
            Error = ex.Message;
            _assignment = next with { Enabled = false };
            _suppress = true;
            IsEmulating = false;
            _suppress = false;
        }
    }

    public void Update(SessionDto? s)
    {
        IsOn = s is { WaitingForDevice: false };
        IsWaiting = s is { WaitingForDevice: true };
        if (s is not null && !IsEmulating)
        {
            _suppress = true;
            IsEmulating = true;
            _suppress = false;
        }
        Status = s is null
            ? (IsEmulating ? L.T("Запуск…") : L.T("Вимкнено"))
            : s.WaitingForDevice
                ? L.T("Очікую на пристрій…")
                : $"→ {s.Kind.ToDisplayName()}" + (s.XInputSlot is { } n ? $" · XInput #{n + 1}" : "") +
                  (s.HiddenInstanceId is not null ? " · " + L.T("оригінал приховано") : "") +
                  " · " + L.F("{0:F2} мс", s.LastLatencyMs);
        ActiveProfile = s is null ? AssignedProfileName() : DeviceRowViewModel.ProfileName(s);
        AutoExe = s?.AutoExe;
    }

    private string AssignedProfileName() =>
        _assignment.ProfileFile is null ? L.T("За замовчуванням")
            : Profiles.FirstOrDefault(p => p.FileName == _assignment.ProfileFile)?.Name ?? _assignment.ProfileFile;

    // ---------- mapping (assigned profile editor) ----------

    private void RebuildEditor()
    {
        if (_assignment.ProfileFile is not { } file)
        {
            Editor = null;
            return;
        }
        var loaded = ProfileStore.Load(Path.Combine(_services.Profiles.Directory, file));
        if (loaded.Profile is null)
        {
            Editor = null;
            Error = loaded.Error;
            return;
        }
        Editor = new ProfileEditorViewModel(_services, loaded.Path, loaded.Profile, OnEditorClosed,
            embeddedTarget: _assignment.Target, deviceId: Device.Id);
    }

    private void OnEditorClosed(bool saved)
    {
        Message = saved ? L.T("Збережено.") : null;
        ReloadProfiles();
        RebuildEditor();
    }

    /// <summary>"Default" has nothing to edit: create a profile for this device and assign it.</summary>
    [RelayCommand]
    private void CreateProfileForDevice()
    {
        var name = UniqueName(Name);
        var path = _services.Profiles.Save(new Profile { Name = name, Target = _assignment.Target });
        Assign(Path.GetFileName(path));
        SelectedTab = TabMapping;
    }

    // ---------- profiles ----------

    private void ReloadProfiles()
    {
        Profiles.Clear();
        Profiles.Add(new ProfileRow(null, L.T("За замовчуванням"), L.T("кнопки як є"), null, _assignment.ProfileFile is null, true));
        foreach (var r in _services.Profiles.LoadAll().Where(r => r.Profile is not null))
        {
            var p = r.Profile!;
            var file = Path.GetFileName(r.Path);
            Profiles.Add(new ProfileRow(file, p.Name, p.Target.ToDisplayName(),
                p.AutoSwitch?.Processes is { Count: > 0 } procs ? string.Join(", ", procs) : null,
                _assignment.ProfileFile == file, false));
        }
        if (!_services.Host.GetSessions(false).Any(s => s.DeviceId == Device.Id)) ActiveProfile = AssignedProfileName();
    }

    private void Assign(string? file)
    {
        Push(_assignment with { ProfileFile = file });
        ReloadProfiles();
        RebuildEditor();
    }

    [RelayCommand]
    private void UseProfile(ProfileRow row) => Assign(row.FileName);

    [RelayCommand]
    private void EditProfile(ProfileRow row)
    {
        if (row.IsDefault)
        {
            CreateProfileForDevice();
            return;
        }
        if (!row.IsAssigned) Assign(row.FileName);
        SelectedTab = TabMapping;
    }

    [RelayCommand]
    private void NewProfile()
    {
        var path = _services.Profiles.Save(new Profile { Name = UniqueName(L.T("Новий профіль")), Target = _assignment.Target });
        Assign(Path.GetFileName(path));
        SelectedTab = TabMapping;
    }

    [RelayCommand]
    private void DuplicateProfile(ProfileRow row)
    {
        if (row.FileName is null) return;
        var loaded = ProfileStore.Load(Path.Combine(_services.Profiles.Directory, row.FileName)).Profile;
        if (loaded is null) return;
        loaded.Name = UniqueName(loaded.Name + L.T(" (копія)"));
        _services.Profiles.Save(loaded);
        ReloadProfiles();
    }

    [RelayCommand]
    private void DeleteProfile(ProfileRow row)
    {
        if (row.FileName is null) return;
        if (row.IsAssigned) Assign(null);
        Shell.MoveToRecycleBin(Path.Combine(_services.Profiles.Directory, row.FileName));
        Message = L.F("«{0}» переміщено в кошик.", row.Name);
        ReloadProfiles();
    }

    [RelayCommand]
    private void OpenJson(ProfileRow row)
    {
        if (row.FileName is not null) Shell.Open(Path.Combine(_services.Profiles.Directory, row.FileName));
    }

    [RelayCommand]
    private void OpenProfilesFolder()
    {
        Directory.CreateDirectory(_services.Profiles.Directory);
        Shell.Open(_services.Profiles.Directory);
    }

    [RelayCommand]
    private async Task ImportProfiles()
    {
        if (PickFiles is null) return;
        var names = new List<string>();
        foreach (var file in await PickFiles())
        {
            try
            {
                var p = ProfileSerializer.Deserialize(await File.ReadAllTextAsync(file));
                if (Profiles.Any(r => string.Equals(r.Name, p.Name, StringComparison.OrdinalIgnoreCase))) p.Name = UniqueName(p.Name);
                _services.Profiles.Save(p);
                names.Add(p.Name);
            }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or ProfileValidationException)
            {
                Error = $"{Path.GetFileName(file)}: {ex.Message}";
            }
        }
        if (names.Count > 0) Message = L.F("Імпортовано: {0}", string.Join(", ", names));
        ReloadProfiles();
    }

    private string UniqueName(string baseName)
    {
        var taken = _services.Profiles.LoadAll().Select(r => r.Profile?.Name ?? "").ToHashSet(StringComparer.OrdinalIgnoreCase);
        var files = _services.Profiles.LoadAll().Select(r => Path.GetFileName(r.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = baseName;
        for (var n = 2; taken.Contains(name) || files.Contains(ProfileStore.ToFileName(name)); n++) name = $"{baseName} {n}";
        return name;
    }

    // ---------- test ----------

    private void UpdateTest()
    {
        try
        {
            if (_services.Host.GetSession(Device.Id, includeStates: true) is not { } s)
            {
                if (_services.Host.ReadDevice(Device.Id) is { } raw)
                {
                    Physical.Update(raw.ToPadState());
                    Live.Update(raw.ToPadState());
                }
                TestStats = L.T("Емуляція вимкнена — показано лише фізичний стан.");
                return;
            }
            if (s.Raw is not null) Physical.Update(s.Raw.ToPadState());
            if (s.Mapped is not null)
            {
                Virtual.Update(s.Mapped.ToPadState());
                Live.Update(s.Mapped.ToPadState());
            }
            var fb = s.LastFeedback;
            TestStats = L.F("{0:F3} мс · кадрів {1:N0}", s.LastLatencyMs, s.Frames) +
                        $" · rumble {fb.LowFreq:P0}/{fb.HighFreq:P0}" + (fb.Lightbar is { } c ? $" · {c}" : "");
        }
        catch (InvalidOperationException ex)
        {
            TestStats = ex.Message;
        }
    }

    private void Rumble(FeedbackCommand cmd)
    {
        try
        {
            _services.Host.SendTestFeedback(Device.Id, cmd);
        }
        catch (InvalidOperationException ex)
        {
            TestStats = ex.Message;
        }
    }

    [RelayCommand]
    private void RumbleLow() => Rumble(new FeedbackCommand(0.8f, 0f));

    [RelayCommand]
    private void RumbleHigh() => Rumble(new FeedbackCommand(0f, 0.8f));

    [RelayCommand]
    private void RumbleStop() => Rumble(FeedbackCommand.Off);

    public void Dispose()
    {
        _testTimer.Stop();
        Editor?.Dispose();
    }
}
