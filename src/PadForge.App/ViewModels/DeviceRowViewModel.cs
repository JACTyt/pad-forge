using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using PadForge.App.Services;
using PadForge.Core.Hosting;
using PadForge.Engine.Hosting;

namespace PadForge.App.ViewModels;

/// <summary>
/// One physical controller in the device list. Windows often exposes the same pad twice (XInput and DirectInput,
/// same VID:PID) — those entries are merged here and the user picks the input on the device page.
/// </summary>
public sealed partial class DeviceRowViewModel : ObservableObject
{
    private readonly AppServices _services;
    private bool _suppress;
    private long _localUntil;

    public DeviceRowViewModel(AppServices services, string key, IReadOnlyList<DeviceDto> entries)
    {
        _services = services;
        Key = key;
        _entries = entries;
        Current = entries[0];
    }

    public string Key { get; }

    private IReadOnlyList<DeviceDto> _entries;
    public IReadOnlyList<DeviceDto> Entries => _entries;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Name), nameof(Icon), nameof(IsKeyboardMouse))]
    private DeviceDto _current;

    /// <summary>Input chosen by the user on the device page (wins over automatic choice while no session runs).</summary>
    public string? PreferredId { get; set; }

    public bool IsKeyboardMouse => Current.Api == "kbm";

    public string Name => IsKeyboardMouse ? L.T("Клавіатура й миша")
        : Entries.FirstOrDefault(e => e.Api == "dinput")?.Name ?? Current.Name;

    public Geometry? Icon => Icons.Get(IsKeyboardMouse ? "KeyboardOutline" : "GamepadVariantOutline");

    [ObservableProperty] private bool _isEmulating;
    [ObservableProperty] private bool _isConnected = true;
    [ObservableProperty] private bool _isOn;
    [ObservableProperty] private bool _isWaiting;
    [ObservableProperty] private string _target = "";
    [ObservableProperty] private string _profile = "";
    [ObservableProperty] private string? _autoExe;
    [ObservableProperty] private string? _error;

    public bool HasAuto => AutoExe is not null;
    partial void OnAutoExeChanged(string? value) => OnPropertyChanged(nameof(HasAuto));

    public bool HasProfile => Profile.Length > 0;
    partial void OnProfileChanged(string value) => OnPropertyChanged(nameof(HasProfile));

    /// <summary>Raised when the active input entry changes (the device page must be rebuilt).</summary>
    public event Action<DeviceRowViewModel>? CurrentChanged;

    public void SetEntries(IReadOnlyList<DeviceDto> entries)
    {
        _entries = entries;
        OnPropertyChanged(nameof(Entries));
        OnPropertyChanged(nameof(Name));
    }

    /// <summary>Picks the active entry: the one emulating, else the enabled one, else the user's choice, else XInput.</summary>
    public void Update(IReadOnlyList<SessionDto> sessions, IReadOnlyDictionary<string, DeviceAssignment> assignments)
    {
        var session = sessions.FirstOrDefault(s => Entries.Any(e => e.Id == s.DeviceId));
        var next = session is not null ? Entries.First(e => e.Id == session.DeviceId)
            : Entries.FirstOrDefault(e => assignments.TryGetValue(e.Id, out var a) && a.Enabled)
              ?? Entries.FirstOrDefault(e => e.Id == PreferredId)
              ?? Entries.FirstOrDefault(e => e.Api == "xinput")
              ?? Entries[0];
        if (next.Id != Current.Id)
        {
            Current = next;
            CurrentChanged?.Invoke(this);
        }

        if (Environment.TickCount64 > _localUntil)
        {
            _suppress = true;
            IsEmulating = session is not null || (assignments.TryGetValue(Current.Id, out var cur) && cur.Enabled);
            _suppress = false;
        }

        IsOn = session is { WaitingForDevice: false };
        IsWaiting = session is { WaitingForDevice: true };
        Target = session?.Kind.ToDisplayName() ?? (IsConnected ? L.T("Вимкнено") : L.T("Відключено"));
        Profile = session is null ? "" : ProfileName(session);
        AutoExe = session?.AutoExe;
    }

    partial void OnIsEmulatingChanged(bool value)
    {
        if (_suppress) return;
        Error = null;
        _localUntil = Environment.TickCount64 + 3000; // keep the user's choice while lists catch up
        try
        {
            var a = _services.Host.GetAssignment(Current.Id);
            _services.Host.Apply(a with { Enabled = value });
        }
        catch (InvalidOperationException ex)
        {
            Error = ex.Message;
            _suppress = true;
            IsEmulating = false;
            _suppress = false;
        }
    }

    public static string ProfileName(SessionDto s) =>
        s.ActiveProfileFile is null && s.ActiveProfileName == EmulationService.DefaultProfileName
            ? L.T("За замовчуванням")
            : s.ActiveProfileName ?? "";
}
