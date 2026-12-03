using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PadForge.App.Services;
using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Hosting;
using PadForge.Core.KeyboardMouse;
using PadForge.Core.Profiles;

namespace PadForge.App.ViewModels;

/// <summary>Emulation target choice shown as a tile.</summary>
public sealed partial class TargetCardViewModel(VirtualPadKind kind, bool available) : ObservableObject
{
    public VirtualPadKind Kind { get; } = kind;
    public string Name { get; } = kind.ToDisplayName();
    public bool IsAvailable { get; } = available;

    public string Note => !IsAvailable
        ? Kind is VirtualPadKind.DualSense or VirtualPadKind.Switch2Pro ? L.T("потрібен VIIPER") : L.T("у розробці")
        : IsExperimental ? L.T("експериментально") : "";

    /// <summary>Xbox Series X|S is an Xbox 360 pad with the Series VID:PID — works for XInput games, not a GIP device.</summary>
    public bool IsExperimental => Kind == VirtualPadKind.XboxSeries;

    /// <summary>Hover text: what the game gets with this type and what it needs; unavailable types also say why.</summary>
    public string Tip
    {
        get
        {
            var about = Kind switch
            {
                VirtualPadKind.Xbox360 => L.T("Xbox 360 через ViGEmBus. Найсумісніший варіант: XInput, вібрація; працює майже в усіх іграх для ПК."),
                VirtualPadKind.XboxSeries => L.T("Експериментально: Xbox 360 з ідентифікатором Xbox Series (045E:0B12). Ігри бачать XInput, Steam — «Xbox Series X Controller». Без кнопки Share та імпульсних тригерів."),
                VirtualPadKind.DualShock4 => L.T("DualShock 4 через ViGEmBus. Значки PlayStation у грах, тачпад, світлова панель і вібрація; для ігор з підтримкою DS4 та PS Remote Play."),
                VirtualPadKind.DualSense => L.T("DualSense (PS5) через VIIPER. Значки PlayStation, тачпад, гіроскоп, світлова панель і вібрація."),
                VirtualPadKind.Switch2Pro => L.T("Nintendo Switch 2 Pro Controller через VIIPER. Розкладка Nintendo: A праворуч, B знизу; ZL/ZR цифрові."),
                _ => Name,
            };
            return IsAvailable ? about : $"{about}\n\n{Note}";
        }
    }

    [ObservableProperty] private bool _isSelected;
}

/// <summary>An entry of the "model" drop-down: a specific controller id, or null for the type's stock identity.</summary>
public sealed record ModelOption(PadModel? Model, string Name, string VidPid)
{
    public override string ToString() => Name;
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

/// <summary>A profile as listed on a device page.</summary>
public sealed record ProfileRow(string? FileName, string Name, string Target, string? Auto, bool IsAssigned, bool IsDefault)
{
    public bool HasAuto => Auto is not null;

    /// <summary>Keyboard profile (only ever listed for the keyboard &amp; mouse).</summary>
    public bool IsKeyboard { get; init; }

    /// <summary>Gamepad profile bound to one controller model; otherwise global.</summary>
    public bool IsLocal { get; init; }

    public bool CanChangeScope => !IsDefault && !IsKeyboard;
    public bool IsGlobal => CanChangeScope && !IsLocal;

    /// <summary>Other controllers that use this profile too, e.g. "Pad 2, Pad 3".</summary>
    public string? SharedWith { get; init; }

    public bool IsShared => SharedWith is not null;

    public string ScopeTip => IsLocal
        ? L.T("Лише для цієї моделі контролера. Натисніть, щоб зробити глобальним.")
        : L.T("Глобальний: доступний усім геймпадам. Натисніть, щоб прив’язати до цієї моделі.");
}

/// <summary>Another controller that uses a profile (for sharing info and scope checks).</summary>
public sealed record ProfileUser(string Name, string VidPid);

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
    [ObservableProperty] private bool _hasPressed;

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
        HasPressed = Pressed.Count > 0;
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
    private readonly Func<string, IReadOnlyList<ProfileUser>> _profileUsers;
    private readonly Action<string> _profileDeleted;
    private readonly DispatcherTimer _testTimer;
    private DeviceAssignment _assignment;
    private bool _suppress;
    private bool _shown;

    public DeviceDetailViewModel(AppServices services, DeviceDto device, IReadOnlyList<DeviceDto> entries,
        IReadOnlyList<VirtualPadKind> supported, Action<DeviceDto> switchInput, Action helpChanged,
        Func<string, IReadOnlyList<ProfileUser>>? profileUsers = null, Action<string>? profileDeleted = null)
    {
        _services = services;
        _switchInput = switchInput;
        _helpChanged = helpChanged;
        _profileUsers = profileUsers ?? (_ => []);
        _profileDeleted = profileDeleted ?? (_ => { });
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

        foreach (var k in new[] { VirtualPadKind.Xbox360, VirtualPadKind.XboxSeries, VirtualPadKind.DualShock4, VirtualPadKind.DualSense, VirtualPadKind.Switch2Pro })
            Targets.Add(new TargetCardViewModel(k, supported.Contains(k)) { IsSelected = k == _assignment.Target });
        RebuildModels();

        HeroKind = _assignment.Target;
        _suppress = true;
        IsEmulating = _assignment.Enabled;
        Hide = _assignment.Hide && device.CanHide;
        _suppress = false;

        ReloadProfiles();
        RebuildKeyboardEditor();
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

    public string HideHint => Device.CanHide
        ? L.T("Гра бачитиме лише віртуальний контролер. Steam і програми, запущені раніше, — перезапустіть.")
        : IsKeyboardMouse ? L.T("Клавіатура й миша не приховуються.")
        : Device.Api == "xinput" ? L.T("Кілька однакових XInput-падів — не можна визначити, який ховати. Використайте DirectInput-вхід.")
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
    [ObservableProperty] private KeyboardMouseEditorViewModel? _keyboardEditor;

    /// <summary>Set by the view: file picker for profile import.</summary>
    public Func<Task<IReadOnlyList<string>>>? PickFiles { get; set; }

    [ObservableProperty] private bool _isEmulating;
    [ObservableProperty] private bool _hide;
    [ObservableProperty] private bool _isOn;
    [ObservableProperty] private bool _isWaiting;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _activeProfile = "";
    [ObservableProperty] private string? _autoExe;
    /// <summary>Setting a non-null value pops up an error toast (every time, even if the text repeats).</summary>
    public string? Error
    {
        get;
        set
        {
            field = value;
            if (value is not null) Toasts.Error(value, Name);
        }
    }

    /// <summary>Setting a non-null value pops up a confirmation toast.</summary>
    public string? Message
    {
        get;
        set
        {
            field = value;
            if (value is not null) Toasts.Success(value);
        }
    }
    [ObservableProperty] private string _testStats = "";
    [ObservableProperty] private int _selectedTab;

    // ---------- profile picker on the Mapping tab ----------
    private bool _syncingProfile;

    /// <summary>The profile picked in the Mapping tab's drop-down; choosing another one assigns it.</summary>
    [ObservableProperty] private ProfileRow? _selectedProfileRow;

    /// <summary>Text of the rename box (pre-filled with the current name).</summary>
    [ObservableProperty] private string _renameText = "";

    public bool CanRename => SelectedProfileRow is { IsDefault: false };

    partial void OnSelectedProfileRowChanged(ProfileRow? value)
    {
        OnPropertyChanged(nameof(CanRename));
        RenameText = value?.Name ?? "";
        if (_syncingProfile || value is null || value.IsAssigned) return;
        // Let the drop-down finish its selection before the list is rebuilt.
        var file = value.FileName;
        Dispatcher.UIThread.Post(() => Assign(file));
    }

    private void SyncSelectedProfile()
    {
        _syncingProfile = true;
        SelectedProfileRow = Profiles.FirstOrDefault(p => p.IsAssigned) ?? Profiles.FirstOrDefault();
        _syncingProfile = false;
    }

    [RelayCommand]
    private void RenameProfile()
    {
        if (SelectedProfileRow is not { IsDefault: false, FileName: { } file } row) return;
        var name = RenameText.Trim();
        if (name.Length == 0 || name == row.Name) return;
        if (Profiles.Any(p => p != row && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            Error = L.F("Профіль «{0}» уже існує.", name);
            return;
        }
        try
        {
            if (IsKeyboardMouse)
            {
                var path = Path.Combine(KeyboardProfilesDirectory, file);
                var layout = KeyboardMouseLayout.Load(path);
                layout.Name = name;
                layout.Save(path);
            }
            else
            {
                var loaded = ProfileStore.Load(Path.Combine(_services.Profiles.Directory, file));
                if (loaded.Profile is not { } profile)
                {
                    Error = loaded.Error;
                    return;
                }
                profile.Name = name;
                _services.Profiles.Save(profile, file); // same file: assignments keep pointing at it
                _services.Host.OnProfileSaved(file);
                if (Editor is not null) Editor.Name = name; // keep unsaved edits in the open editor
            }
            Toasts.Success(L.F("Перейменовано: «{0}».", name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
                                       or ProfileValidationException)
        {
            Error = ex.Message;
        }
        ReloadProfiles();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditor))]
    private ProfileEditorViewModel? _editor;

    public bool HasEditor => Editor is not null;
    public bool HasAuto => AutoExe is not null;
    partial void OnAutoExeChanged(string? value) => OnPropertyChanged(nameof(HasAuto));

    // ---------- test page readouts ----------
    [ObservableProperty] private bool _hasVirtual;
    [ObservableProperty] private string _latencyText = "—";
    [ObservableProperty] private string _framesText = "—";
    [ObservableProperty] private double _feedbackLow;
    [ObservableProperty] private double _feedbackHigh;
    [ObservableProperty] private string? _lightbar;
    partial void OnHeroKindChanged(VirtualPadKind value) => OnPropertyChanged(nameof(TargetName));

    [RelayCommand]
    private void StartEmulation() => IsEmulating = true;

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
            Error = card.Kind is VirtualPadKind.DualSense or VirtualPadKind.Switch2Pro
                ? L.F("Для віртуального {0} потрібен VIIPER — див. «Драйвери».", card.Name)
                : L.T("Цей тип ще в розробці — див. «Довідка».");
            return;
        }
        foreach (var t in Targets) t.IsSelected = t == card;
        HeroKind = card.Kind;
        // A model belongs to one protocol: switching the type drops a model the new type cannot pose as.
        var model = _assignment.Model is { } m && m.Kind == card.Kind ? m : null;
        Push(_assignment with { Target = card.Kind, Model = model });
        RebuildModels();
        RebuildEditor();
    }

    // ---------- experimental: pose as a specific model ----------

    private bool _syncingModel;

    public System.Collections.ObjectModel.ObservableCollection<ModelOption> ModelOptions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasModelChoice))]
    private ModelOption? _selectedModel;

    /// <summary>The model picker is shown for types whose protocol other controllers share (Xbox 360, DualShock 4).</summary>
    public bool HasModelChoice => ModelOptions.Count > 1;

    /// <summary>"Xbox 360" or "Xbox 360 · Logitech F310", for headers.</summary>
    public string TargetName => _assignment.Model is { } m && m.Kind == HeroKind ? $"{HeroKind.ToDisplayName()} · {m.Name}" : HeroKind.ToDisplayName();

    private void RebuildModels()
    {
        _syncingModel = true;
        ModelOptions.Clear();
        var kind = _assignment.Target;
        var stock = ControllerModels.DefaultId(kind);
        ModelOptions.Add(new ModelOption(null, L.F("Стандартний {0}", kind.ToDisplayName()),
            stock is { } id ? $"{id.Vid:X4}:{id.Pid:X4}" : ""));
        foreach (var m in ControllerModels.For(kind)) ModelOptions.Add(new ModelOption(m, m.Name, m.VidPid));
        SelectedModel = ModelOptions.FirstOrDefault(o => o.Model == _assignment.Model) ?? ModelOptions[0];
        _syncingModel = false;
        OnPropertyChanged(nameof(HasModelChoice));
        OnPropertyChanged(nameof(TargetName));
    }

    partial void OnSelectedModelChanged(ModelOption? value)
    {
        if (_syncingModel || value is null || value.Model == _assignment.Model) return;
        Push(_assignment with { Model = value.Model });
        OnPropertyChanged(nameof(TargetName));
        if (_assignment.Enabled)
            Toasts.Info(L.F("Віртуальний пад перепідключено як «{0}».", value.Name));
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
        // The keyboard has its own profiles (edited on the Keys tab); gamepad profiles never apply to it.
        if (IsKeyboardMouse || _assignment.ProfileFile is not { } file)
        {
            Editor = null;
            return;
        }
        var path = Path.Combine(_services.Profiles.Directory, file);
        if (!File.Exists(path))
        {
            Editor = null;
            return;
        }
        var loaded = ProfileStore.Load(path);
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

    /// <summary>"Default" has nothing to edit: create a profile for this controller model and assign it.</summary>
    [RelayCommand]
    private void CreateProfileForDevice()
    {
        if (IsKeyboardMouse)
        {
            SelectedTab = TabKeys;
            return;
        }
        var name = UniqueName(Name);
        var path = _services.Profiles.Save(new Profile
        {
            Name = name,
            Target = _assignment.Target,
            Source = new SourceSelector { Match = DeviceMatch.ForModel(Device.VidPid) },
        });
        Assign(Path.GetFileName(path));
        SelectedTab = TabMapping;
    }

    // ---------- profiles ----------

    private string KeyboardProfilesDirectory => Path.Combine(_services.Profiles.Directory, KeyboardMouseLayout.ProfilesFolder);

    /// <summary>Folder of the profiles this device can use.</summary>
    private string ProfilesDirectory => IsKeyboardMouse ? KeyboardProfilesDirectory : _services.Profiles.Directory;

    /// <summary>Keyboard profile file in use, or null for the default one.</summary>
    private string? ActiveKeyboardProfilePath =>
        _assignment.ProfileFile is { } f && File.Exists(Path.Combine(KeyboardProfilesDirectory, f))
            ? Path.Combine(KeyboardProfilesDirectory, f)
            : null;

    private void RebuildKeyboardEditor()
    {
        if (!IsKeyboardMouse) return;
        KeyboardEditor = new KeyboardMouseEditorViewModel(_services, () => { }, embedded: true, path: ActiveKeyboardProfilePath);
    }

    private void ReloadProfiles()
    {
        Profiles.Clear();
        if (IsKeyboardMouse)
        {
            var active = ActiveKeyboardProfilePath;
            Profiles.Add(new ProfileRow(null, L.T("За замовчуванням"), L.T("профіль клавіатури"), null, active is null, true)
                { IsKeyboard = true });
            foreach (var (file, layout) in KeyboardMouseLayout.LoadAll(KeyboardProfilesDirectory))
            {
                Profiles.Add(new ProfileRow(file, layout.Name ?? Path.GetFileNameWithoutExtension(file),
                    L.F("клавіш: {0}", layout.Bindings.Count), null, active is not null && _assignment.ProfileFile == file, false)
                    { IsKeyboard = true });
            }
        }
        else
        {
            var assignedExists = _assignment.ProfileFile is { } af && File.Exists(Path.Combine(_services.Profiles.Directory, af));
            Profiles.Add(new ProfileRow(null, L.T("За замовчуванням"), L.T("кнопки як є"), null, !assignedExists, true));
            foreach (var r in _services.Profiles.LoadAll().Where(r => r.Profile is not null))
            {
                var p = r.Profile!;
                var file = Path.GetFileName(r.Path);
                var assigned = _assignment.ProfileFile == file;
                // Global profiles and the ones bound to this controller model; never another model's.
                if (!assigned && !p.Source.Match.Fits(Device.VidPid, Device.Name, Device.Api)) continue;
                var users = _profileUsers(file);
                Profiles.Add(new ProfileRow(file, p.Name, p.Target.ToDisplayName(),
                    p.AutoSwitch?.Processes is { Count: > 0 } procs ? string.Join(", ", procs) : null, assigned, false)
                {
                    IsLocal = !p.Source.Match.IsAnyDevice(),
                    SharedWith = users.Count > 0 ? string.Join(", ", users.Select(u => u.Name)) : null,
                });
            }
        }
        if (!_services.Host.GetSessions(false).Any(s => s.DeviceId == Device.Id)) ActiveProfile = AssignedProfileName();
        SyncSelectedProfile();
    }

    private void Assign(string? file)
    {
        Push(_assignment with { ProfileFile = file });
        ReloadProfiles();
        RebuildEditor();
        RebuildKeyboardEditor();
    }

    [RelayCommand]
    private void UseProfile(ProfileRow row) => Assign(row.FileName);

    [RelayCommand]
    private void EditProfile(ProfileRow row)
    {
        if (IsKeyboardMouse)
        {
            if (!row.IsAssigned) Assign(row.FileName);
            SelectedTab = TabKeys;
            return;
        }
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
        if (IsKeyboardMouse)
        {
            // Start from the layout in use, so tweaking a copy is one click away.
            var layout = KeyboardMouseLayout.Load(ActiveKeyboardProfilePath
                                                  ?? Path.Combine(_services.Paths.DataDirectory, KeyboardMouseLayout.FileName));
            layout.Name = UniqueName(L.T("Профіль клавіатури"));
            var file = ProfileStore.ToFileName(layout.Name);
            layout.Save(Path.Combine(KeyboardProfilesDirectory, file));
            Assign(file);
            SelectedTab = TabKeys;
            return;
        }
        var path = _services.Profiles.Save(new Profile { Name = UniqueName(L.T("Новий профіль")), Target = _assignment.Target });
        Assign(Path.GetFileName(path));
        SelectedTab = TabMapping;
    }

    [RelayCommand]
    private void DuplicateProfile(ProfileRow row)
    {
        if (row.FileName is null) return;
        if (IsKeyboardMouse)
        {
            var layout = KeyboardMouseLayout.Load(Path.Combine(KeyboardProfilesDirectory, row.FileName));
            layout.Name = UniqueName(row.Name + L.T(" (копія)"));
            layout.Save(Path.Combine(KeyboardProfilesDirectory, ProfileStore.ToFileName(layout.Name)));
            ReloadProfiles();
            return;
        }
        var loaded = ProfileStore.Load(Path.Combine(_services.Profiles.Directory, row.FileName)).Profile;
        if (loaded is null) return;
        loaded.Name = UniqueName(loaded.Name + L.T(" (копія)"));
        _services.Profiles.Save(loaded);
        ReloadProfiles();
    }

    /// <summary>Global ↔ bound to this controller model.</summary>
    [RelayCommand]
    private void ToggleScope(ProfileRow row)
    {
        if (!row.CanChangeScope || row.FileName is null) return;
        var loaded = ProfileStore.Load(Path.Combine(_services.Profiles.Directory, row.FileName));
        if (loaded.Profile is not { } profile)
        {
            Error = loaded.Error;
            return;
        }

        if (row.IsLocal)
        {
            profile.Source.Match = new DeviceMatch();
        }
        else
        {
            var local = DeviceMatch.ForModel(Device.VidPid);
            if (local.IsAnyDevice())
            {
                Error = L.T("Модель цього контролера невідома, тому профіль може бути лише глобальним.");
                return;
            }
            if (_profileUsers(row.FileName).FirstOrDefault(u => !local.Fits(u.VidPid, null, null)) is { } other)
            {
                Error = L.F("Профіль використовує «{0}» іншої моделі, тому він має лишатися глобальним.", other.Name);
                return;
            }
            profile.Source.Match = local;
        }

        try
        {
            _services.Profiles.Save(profile, row.FileName);
            _services.Host.OnProfileSaved(row.FileName);
            Toasts.Success(row.IsLocal ? L.F("«{0}» тепер глобальний.", row.Name) : L.F("«{0}» тепер лише для цієї моделі.", row.Name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
                                       or ProfileValidationException)
        {
            Error = ex.Message;
        }
        ReloadProfiles();
    }

    [RelayCommand]
    private void DeleteProfile(ProfileRow row)
    {
        if (row.FileName is null) return;
        if (row.IsAssigned) Assign(null);
        Shell.MoveToRecycleBin(Path.Combine(ProfilesDirectory, row.FileName));
        // Other pads that shared it go back to "buttons as is" instead of failing to start.
        if (!IsKeyboardMouse) _profileDeleted(row.FileName);
        Message = L.F("«{0}» переміщено в кошик.", row.Name);
        ReloadProfiles();
        RebuildKeyboardEditor();
    }

    [RelayCommand]
    private void OpenJson(ProfileRow row)
    {
        if (row.FileName is not null) Shell.Open(Path.Combine(ProfilesDirectory, row.FileName));
    }

    [RelayCommand]
    private void OpenProfilesFolder()
    {
        Directory.CreateDirectory(ProfilesDirectory);
        Shell.Open(ProfilesDirectory);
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
                var json = await File.ReadAllTextAsync(file);
                if (IsKeyboardMouse != IsKeyboardProfileJson(json))
                {
                    Error = IsKeyboardMouse
                        ? L.F("{0}: це профіль геймпада — його не можна застосувати до клавіатури.", Path.GetFileName(file))
                        : L.F("{0}: це профіль клавіатури — його не можна застосувати до геймпада.", Path.GetFileName(file));
                    continue;
                }
                if (IsKeyboardMouse)
                {
                    var layout = System.Text.Json.JsonSerializer.Deserialize<KeyboardMouseLayout>(json, ProfileSerializer.Options)
                                 ?? throw new System.Text.Json.JsonException(L.T("Порожній файл."));
                    layout.Name = UniqueName(layout.Name ?? Path.GetFileNameWithoutExtension(file));
                    layout.Save(Path.Combine(KeyboardProfilesDirectory, ProfileStore.ToFileName(layout.Name)));
                    names.Add(layout.Name);
                    continue;
                }
                var p = ProfileSerializer.Deserialize(json);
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

    /// <summary>Keyboard profiles carry key "bindings"; gamepad profiles never do.</summary>
    private static bool IsKeyboardProfileJson(string json)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
                   && doc.RootElement.EnumerateObject().Any(p => string.Equals(p.Name, "bindings", StringComparison.OrdinalIgnoreCase));
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    private string UniqueName(string baseName)
    {
        HashSet<string> taken, files;
        if (IsKeyboardMouse)
        {
            var all = KeyboardMouseLayout.LoadAll(KeyboardProfilesDirectory);
            taken = all.Select(x => x.Layout.Name ?? "").ToHashSet(StringComparer.OrdinalIgnoreCase);
            files = all.Select(x => x.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            var all = _services.Profiles.LoadAll();
            taken = all.Select(r => r.Profile?.Name ?? "").ToHashSet(StringComparer.OrdinalIgnoreCase);
            files = all.Select(r => Path.GetFileName(r.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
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
                HasVirtual = false;
                LatencyText = FramesText = "—";
                FeedbackLow = FeedbackHigh = 0;
                Lightbar = null;
                return;
            }
            HasVirtual = s.Mapped is not null;
            if (s.Raw is not null) Physical.Update(s.Raw.ToPadState());
            if (s.Mapped is not null)
            {
                Virtual.Update(s.Mapped.ToPadState());
                Live.Update(s.Mapped.ToPadState());
            }
            var fb = s.LastFeedback;
            LatencyText = L.F("{0:F2} мс", s.LastLatencyMs);
            FramesText = s.Frames.ToString("N0");
            FeedbackLow = fb.LowFreq;
            FeedbackHigh = fb.HighFreq;
            Lightbar = fb.Lightbar?.ToString();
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
            Error = ex.Message;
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
