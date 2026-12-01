using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PadForge.App.Services;
using PadForge.Core.Hosting;
using PadForge.Engine.Hosting;

namespace PadForge.App.ViewModels;

/// <summary>Compact device tile on the home screen: what it is, what it emulates, which profile is active.</summary>
public sealed partial class DeviceTileViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly Action<DeviceTileViewModel> _open;
    private bool _suppress;

    public DeviceTileViewModel(AppServices services, DeviceDto device, Action<DeviceTileViewModel> open)
    {
        _services = services;
        _open = open;
        Device = device;
        try
        {
            _suppress = true;
            IsEmulating = services.Host.GetAssignment(device.Id).Enabled;
        }
        catch (InvalidOperationException)
        {
            // Shown as "off".
        }
        finally
        {
            _suppress = false;
        }
    }

    public DeviceDto Device { get; }
    public string Id => Device.Id;
    public bool IsKeyboardMouse => Device.Api == "kbm";
    public string Name => DeviceNames.Of(Device);
    public string Api => IsKeyboardMouse ? "KB+M" : DisplayNames.ApiDisplayName(Device.Api);
    public Geometry? Icon => Icons.Get(IsKeyboardMouse ? "KeyboardOutline" : "GamepadVariantOutline");

    [ObservableProperty] private bool _isEmulating;
    [ObservableProperty] private bool _isConnected = true;
    [ObservableProperty] private bool _isOn;
    [ObservableProperty] private bool _isWaiting;
    [ObservableProperty] private string _target = "—";
    [ObservableProperty] private string _profile = "";
    [ObservableProperty] private string? _autoExe;
    [ObservableProperty] private string? _duplicateTip;
    [ObservableProperty] private string? _error;

    public bool HasDuplicate => DuplicateTip is not null;
    partial void OnDuplicateTipChanged(string? value) => OnPropertyChanged(nameof(HasDuplicate));

    public bool HasAuto => AutoExe is not null;
    partial void OnAutoExeChanged(string? value) => OnPropertyChanged(nameof(HasAuto));

    [RelayCommand]
    private void Open() => _open(this);

    partial void OnIsEmulatingChanged(bool value)
    {
        if (_suppress) return;
        Error = null;
        try
        {
            var a = _services.Host.GetAssignment(Id);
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

    public void Update(SessionDto? s)
    {
        IsOn = s is { WaitingForDevice: false };
        IsWaiting = s is { WaitingForDevice: true };
        if (s is null && IsEmulating && IsConnected && !IsWaiting)
        {
            // Stopped elsewhere (e.g. keyboard panic combo).
            try
            {
                _suppress = true;
                IsEmulating = _services.Host.GetAssignment(Id).Enabled;
            }
            catch (InvalidOperationException)
            {
                // Keep the current state.
            }
            finally
            {
                _suppress = false;
            }
        }
        else if (s is not null && !IsEmulating)
        {
            _suppress = true;
            IsEmulating = true;
            _suppress = false;
        }

        Target = s?.Kind.ToDisplayName() ?? (IsConnected ? "—" : L.T("Відключено"));
        Profile = s is null ? "" : DeviceNames.ProfileName(s);
        AutoExe = s?.AutoExe;
    }
}

public static class DeviceNames
{
    public static string Of(DeviceDto d) => d.Api == "kbm" ? L.T("Клавіатура й миша") : d.Name;

    public static string ProfileName(SessionDto s) =>
        s.ActiveProfileFile is null && s.ActiveProfileName == EmulationService.DefaultProfileName
            ? L.T("За замовчуванням")
            : s.ActiveProfileName ?? "";
}
