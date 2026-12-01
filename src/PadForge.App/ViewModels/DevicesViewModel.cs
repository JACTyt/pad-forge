using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PadForge.App.Services;
using PadForge.Core.Hosting;
using PadForge.Core.Profiles;

namespace PadForge.App.ViewModels;

/// <summary>Home screen: a tile per device; clicking a tile opens its page (<see cref="DeviceDetailViewModel"/>).</summary>
public sealed partial class DevicesViewModel : PageViewModel
{
    private const int EnumerateEveryTicks = 4; // 4 × 500 ms

    private readonly AppServices _services;
    private readonly DispatcherTimer _timer;
    private IReadOnlyList<DeviceDto> _devices = [];
    private int _tick;

    public DevicesViewModel(AppServices services)
    {
        _services = services;
        HostWarning = services.StartupWarning;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => OnTick());
        Refresh();
    }

    public override string Title => L.T("Пристрої");
    public override Geometry? Icon => Icons.Get("GamepadVariantOutline");
    public override PageHelp.Topic? HelpTopic => Detail?.HelpTopic ?? PageHelp.Topic.Devices;

    public ObservableCollection<DeviceTileViewModel> Tiles { get; } = [];
    public IReadOnlyList<VirtualPadKind> SupportedTargets { get; private set; } = [];

    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string? _hostWarning;
    [ObservableProperty] private string? _backendWarning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDetailOpen))]
    private DeviceDetailViewModel? _detail;

    public bool IsDetailOpen => Detail is not null;

    partial void OnDetailChanged(DeviceDetailViewModel? oldValue, DeviceDetailViewModel? newValue)
    {
        oldValue?.Dispose();
        OnHelpTopicChanged();
    }

    public override void OnActivated()
    {
        Refresh();
        _timer.Start();
        Detail?.OnShown();
    }

    public override void OnDeactivated()
    {
        _timer.Stop();
        Detail?.OnHidden();
    }

    public void Open(DeviceTileViewModel tile)
    {
        Detail = new DeviceDetailViewModel(_services, tile.Device, SupportedTargets, () => Detail = null, OnHelpTopicChanged);
        Detail.OnShown();
        UpdateSessions();
    }

    private void OnTick()
    {
        if (++_tick % EnumerateEveryTicks == 0) Refresh();
        else UpdateSessions();
    }

    public void Refresh()
    {
        try
        {
            SupportedTargets = _services.Host.GetStatus().SupportedTargets;
            _devices = _services.Host.GetDevices();
            HostWarning = _services.StartupWarning;
        }
        catch (InvalidOperationException ex)
        {
            HostWarning = ex.Message;
            return;
        }

        var sessions = TryGetSessions();
        var present = _devices.ToDictionary(d => d.Id);

        // Unplugged devices disappear unless they are emulating (the virtual pad waits for reconnect).
        foreach (var t in Tiles.Where(t => !present.ContainsKey(t.Id) && sessions.All(s => s.DeviceId != t.Id)).ToList())
            Tiles.Remove(t);

        foreach (var d in _devices.Where(d => Tiles.All(t => t.Id != d.Id)))
        {
            var tile = new DeviceTileViewModel(_services, d, Open);
            Tiles.Insert(d.Api == "kbm" ? Tiles.Count : Tiles.Count(t => !t.IsKeyboardMouse), tile);
        }

        foreach (var t in Tiles)
        {
            t.IsConnected = present.ContainsKey(t.Id);
            t.DuplicateTip = DuplicateTip(t.Device, _devices);
        }

        IsEmpty = Tiles.All(t => t.IsKeyboardMouse);
        BackendWarning = SupportedTargets.Count == 0
            ? L.T("Немає драйвера емуляції — див. «Драйвери».")
            : null;
        ApplySessions(sessions);
    }

    private static string? DuplicateTip(DeviceDto device, IReadOnlyList<DeviceDto> all)
    {
        if (device.VidPid.StartsWith("----", StringComparison.Ordinal)) return null;
        var twin = all.FirstOrDefault(d => d.Id != device.Id && d.Api != device.Api && d.VidPid == device.VidPid);
        return twin is null ? null
            : L.F("Той самий контролер, що й «{0}» ({1}). Емулюйте лише один.", twin.Name, DisplayNames.ApiDisplayName(twin.Api));
    }

    private void UpdateSessions() => ApplySessions(TryGetSessions());

    private void ApplySessions(IReadOnlyList<SessionDto> sessions)
    {
        foreach (var t in Tiles) t.Update(sessions.FirstOrDefault(s => s.DeviceId == t.Id));
        Detail?.Update(sessions.FirstOrDefault(s => s.DeviceId == Detail.Device.Id));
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
