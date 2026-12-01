using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PadForge.App.Services;
using PadForge.Core.Hosting;
using PadForge.Core.Profiles;
using PadForge.Engine.Hosting;

namespace PadForge.App.ViewModels;

public sealed record TargetOption(VirtualPadKind Kind, string Name, bool IsAvailable)
{
    public override string ToString() => IsAvailable ? Name : $"{Name} — {L.T("у розробці")}";
}

public sealed partial class DeviceCardViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly Action? _openKeyboardEditor;
    private bool _suppress;

    public DeviceCardViewModel(AppServices services, DeviceDto device, ObservableCollection<ProfileOption> profiles,
        IReadOnlyList<VirtualPadKind> supportedTargets, Action? openKeyboardEditor)
    {
        _services = services;
        _openKeyboardEditor = openKeyboardEditor;
        Device = device;
        ProfileOptions = profiles;
        Targets = Enum.GetValues<VirtualPadKind>()
            .Where(k => k != VirtualPadKind.GenericDInput)
            .Select(k => new TargetOption(k, k.ToDisplayName(), supportedTargets.Contains(k)))
            .OrderByDescending(t => t.IsAvailable)
            .ToList();

        DeviceAssignment a;
        try
        {
            a = services.Host.GetAssignment(device.Id);
        }
        catch (InvalidOperationException ex)
        {
            a = new DeviceAssignment { DeviceId = device.Id };
            Error = ex.Message;
        }

        _suppress = true;
        SelectedTarget = Targets.FirstOrDefault(t => t.Kind == a.Target) ?? Targets.FirstOrDefault();
        SelectedProfile = profiles.FirstOrDefault(p => p.FileName == a.ProfileFile) ?? profiles.FirstOrDefault();
        Hide = a.Hide && CanHide;
        IsEmulating = a.Enabled;
        _suppress = false;
    }

    public DeviceDto Device { get; }
    public string Id => Device.Id;
    public bool IsKeyboardMouse => Device.Api == "kbm";
    public string Name => IsKeyboardMouse ? L.T("Клавіатура й миша") : Device.Name;

    public string Subtitle => IsKeyboardMouse
        ? L.F("Клавіші → кнопки, миша → стік · аварійне вимкнення: {0}", Engine.Input.KeyboardMouseProvider.EmergencyCombo)
        : $"{DisplayNames.ApiDisplayName(Device.Api)} · {Device.VidPid}";

    public IReadOnlyList<TargetOption> Targets { get; }
    public ObservableCollection<ProfileOption> ProfileOptions { get; }

    public bool CanHide => Device.CanHide;

    public string HideHint => Device.CanHide ? L.T("Гра бачитиме лише віртуальний контролер.")
        : IsKeyboardMouse ? L.T("Клавіатура й миша не приховуються: гра отримує і їх, і віртуальний геймпад.")
        : Device.Api == "xinput" ? L.T("Приховування XInput-пристроїв ще не підтримується — для цього емулюйте DirectInput-вхід цього контролера.")
        : L.T("Потрібен драйвер HidHide (екран «Драйвери»).");

    [ObservableProperty] private TargetOption? _selectedTarget;
    [ObservableProperty] private ProfileOption? _selectedProfile;
    [ObservableProperty] private bool _hide;
    [ObservableProperty] private bool _isEmulating;
    [ObservableProperty] private bool _isConnected = true;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _profileStatus = "";
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _duplicateHint;

    [RelayCommand]
    private void OpenKeyboardEditor() => _openKeyboardEditor?.Invoke();

    partial void OnSelectedTargetChanged(TargetOption? value) => Push();
    partial void OnSelectedProfileChanged(ProfileOption? value) => Push();
    partial void OnHideChanged(bool value) => Push();
    partial void OnIsEmulatingChanged(bool value) => Push();

    /// <summary>Sends the card's choices to the host, which starts, restarts or stops emulation accordingly.</summary>
    private void Push()
    {
        if (_suppress) return;
        Error = null;
        if (IsEmulating && SelectedTarget is not { IsAvailable: true })
        {
            Error = L.T("Цей тип віртуального контролера ще в розробці (див. «Довідка»). Поки що оберіть Xbox 360 або DualShock 4.");
            SetEmulating(false);
            return;
        }

        var assignment = new DeviceAssignment
        {
            DeviceId = Id,
            Target = SelectedTarget?.Kind ?? VirtualPadKind.Xbox360,
            ProfileFile = SelectedProfile?.FileName,
            Hide = Hide,
            Enabled = IsEmulating,
        };
        try
        {
            var session = _services.Host.Apply(assignment);
            if (session?.HideWarning is { } w) Error = L.F("Не приховано: {0}", w);
            Update(session, null);
        }
        catch (InvalidOperationException ex)
        {
            Error = ex.Message;
            SetEmulating(false);
            Update(null, null);
        }
    }

    private void SetEmulating(bool value)
    {
        _suppress = true;
        IsEmulating = value;
        _suppress = false;
    }

    public void Update(SessionDto? session, double? hz)
    {
        if (session is null)
        {
            Status = !IsConnected ? L.T("Відключено")
                : IsEmulating ? L.T("Запуск емуляції…")
                : L.T("Емуляція вимкнена");
            ProfileStatus = "";
            if (IsEmulating && IsKeyboardMouse && IsConnected) SetEmulating(false); // stopped by the panic combo
            return;
        }

        if (!IsEmulating) SetEmulating(true); // started by the host (hot-plug / another client)
        var kind = session.Kind.ToDisplayName();
        var slot = session.XInputSlot is { } n ? $" · XInput #{n + 1}" : "";
        var hidden = session.HiddenInstanceId is not null ? " · " + L.T("оригінал приховано") : "";
        var rate = hz is { } h ? $" · {h:F0} {L.T("Гц")}" : "";
        Status = session.WaitingForDevice
            ? L.F("Очікую на пристрій… (віртуальний {0} активний)", kind)
            : L.F("Емулюється як {0}", kind) + slot + hidden + rate + " · " + L.F("затримка {0:F3} мс", session.LastLatencyMs);

        var name = session.ActiveProfileFile is null && session.ActiveProfileName == EmulationService.DefaultProfileName
            ? L.T("За замовчуванням")
            : session.ActiveProfileName;
        ProfileStatus = name is null ? ""
            : session.AutoExe is { } exe ? L.F("Профіль «{0}» — автоматично для {1}", name, exe)
            : L.F("Профіль «{0}»", name);
    }
}
