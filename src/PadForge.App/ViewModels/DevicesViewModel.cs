using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PadForge.App.Services;
using PadForge.Core.Hosting;
using PadForge.Core.Profiles;

namespace PadForge.App.ViewModels;

public sealed record ProfileOption(string? FileName, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Main screen: one card per physical controller. Hot-plug and auto-start are handled by the host.</summary>
public sealed partial class DevicesViewModel : PageViewModel
{
    private const int EnumerateEveryTicks = 4; // 4 × 500 ms

    private readonly AppServices _services;
    private readonly DispatcherTimer _timer;
    private IReadOnlyList<VirtualPadKind> _targets = [];
    private double _hz;
    private int _tick;

    public DevicesViewModel(AppServices services)
    {
        _services = services;
        HostWarning = services.StartupWarning;
        ReloadProfiles();
        Refresh();
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => OnTick());
    }

    public override string Title => L.T("Пристрої");

    public ObservableCollection<DeviceCardViewModel> Devices { get; } = [];
    public ObservableCollection<ProfileOption> ProfileOptions { get; } = [];

    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string? _backendWarning;
    [ObservableProperty] private string? _hostWarning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingKeyboard))]
    private KeyboardMouseEditorViewModel? _keyboardEditor;

    public bool IsEditingKeyboard => KeyboardEditor is not null;

    public override PageHelp.Topic? HelpTopic => IsEditingKeyboard ? PageHelp.Topic.KeyboardEditor : PageHelp.Topic.Devices;

    partial void OnKeyboardEditorChanged(KeyboardMouseEditorViewModel? value) => OnHelpTopicChanged();

    public override void OnActivated()
    {
        ReloadProfiles();
        Refresh();
        _timer.Start();
    }

    public override void OnDeactivated()
    {
        _timer.Stop();
        KeyboardEditor = null;
    }

    private void OpenKeyboardEditor() => KeyboardEditor = new KeyboardMouseEditorViewModel(_services, () => KeyboardEditor = null);

    private void OnTick()
    {
        if (++_tick % EnumerateEveryTicks == 0) Refresh();
        else UpdateSessions();
    }

    public void ReloadProfiles()
    {
        var options = new List<ProfileOption> { new(null, L.T("За замовчуванням (кнопки як є)")) };
        options.AddRange(_services.Profiles.LoadAll()
            .Where(r => r.Profile is not null)
            .Select(r => new ProfileOption(Path.GetFileName(r.Path), r.Profile!.Name)));

        foreach (var stale in ProfileOptions.Where(o => !options.Contains(o)).ToList()) ProfileOptions.Remove(stale);
        foreach (var o in options.Where(o => !ProfileOptions.Contains(o))) ProfileOptions.Add(o);
    }

    public void Refresh()
    {
        IReadOnlyList<DeviceDto> devices;
        try
        {
            var status = _services.Host.GetStatus();
            _targets = status.SupportedTargets;
            _hz = status.MeasuredHz;
            devices = _services.Host.GetDevices();
            HostWarning = _services.StartupWarning;
        }
        catch (InvalidOperationException ex)
        {
            HostWarning = ex.Message;
            return;
        }

        var sessions = TryGetSessions();
        var present = devices.ToDictionary(d => d.Id);

        // Unplugged devices disappear unless they are emulating (the virtual pad waits for reconnect).
        foreach (var card in Devices.Where(c => !present.ContainsKey(c.Id) && sessions.All(s => s.DeviceId != c.Id)).ToList())
            Devices.Remove(card);

        // Physical controllers first, keyboard & mouse last.
        foreach (var d in devices.Where(d => Devices.All(c => c.Id != d.Id)).OrderBy(d => d.Api == "kbm"))
        {
            var card = new DeviceCardViewModel(_services, d, ProfileOptions, _targets, d.Api == "kbm" ? OpenKeyboardEditor : null);
            var index = d.Api == "kbm" ? Devices.Count : Devices.Count(c => !c.IsKeyboardMouse);
            Devices.Insert(index, card);
        }

        foreach (var card in Devices)
        {
            card.IsConnected = present.ContainsKey(card.Id);
            card.DuplicateHint = DuplicateHint(card.Device, devices);
            card.Update(sessions.FirstOrDefault(s => s.DeviceId == card.Id), _hz);
        }

        IsEmpty = Devices.All(c => c.IsKeyboardMouse);
        BackendWarning = _targets.Count == 0
            ? L.T("Немає доступного драйвера емуляції. Встановіть ViGEmBus на екрані «Драйвери» і перезапустіть PadForge.")
            : null;
    }

    /// <summary>The same physical pad usually appears twice — via XInput and via DirectInput (same VID:PID).</summary>
    private static string? DuplicateHint(DeviceDto device, IReadOnlyList<DeviceDto> all)
    {
        if (device.VidPid.StartsWith("----", StringComparison.Ordinal)) return null;
        var twin = all.FirstOrDefault(d => d.Id != device.Id && d.Api != device.Api && d.VidPid == device.VidPid);
        return twin is null ? null
            : L.F("Це той самий контролер, що й «{0}» ({1}). Емулюйте лише один із них, інакше гра отримає подвійний ввід. Порада: XInput — простіше; DirectInput — якщо потрібно приховати оригінал.",
                twin.Name, DisplayNames.ApiDisplayName(twin.Api));
    }

    private void UpdateSessions()
    {
        var sessions = TryGetSessions();
        try
        {
            _hz = _services.Host.GetStatus().MeasuredHz;
        }
        catch (InvalidOperationException)
        {
            // Reported by Refresh().
        }
        foreach (var card in Devices) card.Update(sessions.FirstOrDefault(s => s.DeviceId == card.Id), _hz);
    }

    private IReadOnlyList<SessionDto> TryGetSessions()
    {
        try
        {
            return _services.Host.GetSessions(includeStates: false);
        }
        catch (InvalidOperationException)
        {
            return [];
        }
    }
}
