using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PadForge.App.Services;
using PadForge.Core.Hosting;
using PadForge.Core.Profiles;

namespace PadForge.App.ViewModels;

/// <summary>Master-detail: controller list on the left, the selected controller's page on the right.</summary>
public sealed partial class DevicesViewModel : PageViewModel
{
    private const int EnumerateEveryTicks = 4; // 4 × 500 ms

    private readonly AppServices _services;
    private readonly DispatcherTimer _timer;
    private Dictionary<string, DeviceAssignment> _assignments = new();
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

    public ObservableCollection<DeviceRowViewModel> Rows { get; } = [];
    public IReadOnlyList<VirtualPadKind> SupportedTargets { get; private set; } = [];

    [ObservableProperty] private string? _hostWarning;
    [ObservableProperty] private string? _backendWarning;
    [ObservableProperty] private bool _noControllers;

    [ObservableProperty] private DeviceRowViewModel? _selectedRow;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetail))]
    private DeviceDetailViewModel? _detail;

    public bool HasDetail => Detail is not null;

    partial void OnSelectedRowChanged(DeviceRowViewModel? value) => RebuildDetail();

    partial void OnDetailChanged(DeviceDetailViewModel? oldValue, DeviceDetailViewModel? newValue)
    {
        oldValue?.Dispose();
        OnHelpTopicChanged();
    }

    private void RebuildDetail()
    {
        var keepTab = Detail?.SelectedTab ?? 0;
        if (SelectedRow is not { } row)
        {
            Detail = null;
            return;
        }
        var detail = new DeviceDetailViewModel(_services, row.Current, row.Entries, SupportedTargets,
            switchInput: entry =>
            {
                row.PreferredId = entry.Id;
                RefreshAssignments();
                UpdateSessions();
                if (row.Current.Id != entry.Id)
                {
                    row.Current = entry;
                    RebuildDetail();
                }
            },
            helpChanged: OnHelpTopicChanged,
            profileUsers: file => ProfileUsers(file, row),
            profileDeleted: OnProfileDeleted)
        {
            DisplayName = row.Name,
        };
        // Keyboard: no gamepad "Mapping" tab (its keys are the mapping); gamepads: no "Keys" tab.
        detail.SelectedTab = (keepTab, detail.IsKeyboardMouse) switch
        {
            (DeviceDetailViewModel.TabMapping, true) => DeviceDetailViewModel.TabKeys,
            (DeviceDetailViewModel.TabKeys, false) => DeviceDetailViewModel.TabMapping,
            _ => keepTab,
        };
        Detail = detail;
        Detail.OnShown();
        UpdateSessions();
    }

    /// <summary>Other gamepads (not <paramref name="except"/>) whose assignment uses the gamepad profile <paramref name="file"/>.</summary>
    private IReadOnlyList<ProfileUser> ProfileUsers(string file, DeviceRowViewModel except)
    {
        RefreshAssignments();
        return Rows
            .Where(r => r != except && !r.IsKeyboardMouse)
            .Where(r => r.Entries.Any(e => _assignments.TryGetValue(e.Id, out var a) && a.ProfileFile == file))
            .Select(r => new ProfileUser(r.Name, r.Current.VidPid))
            .ToList();
    }

    /// <summary>A gamepad profile went to the recycle bin: pads that shared it fall back to "buttons as is".</summary>
    private void OnProfileDeleted(string file)
    {
        RefreshAssignments();
        foreach (var e in Rows.Where(r => !r.IsKeyboardMouse).SelectMany(r => r.Entries))
        {
            if (!_assignments.TryGetValue(e.Id, out var a) || a.ProfileFile != file) continue;
            try
            {
                _services.Host.Apply(a with { ProfileFile = null });
            }
            catch (InvalidOperationException ex)
            {
                Toasts.Error(ex.Message);
            }
        }
        RefreshAssignments();
        UpdateSessions();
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

    private void OnTick()
    {
        if (++_tick % EnumerateEveryTicks == 0) Refresh();
        else UpdateSessions();
    }

    public void Refresh()
    {
        IReadOnlyList<DeviceDto> devices;
        try
        {
            SupportedTargets = _services.Host.GetStatus().SupportedTargets;
            devices = _services.Host.GetDevices();
            HostWarning = _services.StartupWarning;
        }
        catch (InvalidOperationException ex)
        {
            HostWarning = ex.Message;
            return;
        }

        var sessions = TryGetSessions();
        // Merge XInput + DirectInput views of the same pad (same VID:PID) into one row.
        var groups = devices
            .GroupBy(d => d.Api == "kbm" ? "kbm"
                : d.VidPid.StartsWith("----", StringComparison.Ordinal) ? d.Id
                : "vidpid:" + d.VidPid)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<DeviceDto>)g.OrderBy(d => d.Api == "xinput" ? 0 : 1).ToList());

        foreach (var row in Rows.Where(r => !groups.ContainsKey(r.Key) && sessions.All(s => r.Entries.All(e => e.Id != s.DeviceId))).ToList())
            Rows.Remove(row);

        foreach (var (key, entries) in groups)
        {
            var row = Rows.FirstOrDefault(r => r.Key == key);
            if (row is null)
            {
                row = new DeviceRowViewModel(_services, key, entries);
                row.CurrentChanged += r =>
                {
                    if (r == SelectedRow) RebuildDetail();
                };
                Rows.Insert(key == "kbm" ? Rows.Count : Rows.Count(r => !r.IsKeyboardMouse), row);
            }
            else
            {
                row.SetEntries(entries);
            }
        }
        foreach (var row in Rows) row.IsConnected = groups.ContainsKey(row.Key);

        NoControllers = Rows.All(r => r.IsKeyboardMouse);
        BackendWarning = SupportedTargets.Count == 0 ? L.T("Немає драйвера емуляції — див. «Драйвери».") : null;

        RefreshAssignments();
        ApplySessions(sessions);
        SelectedRow ??= Rows.FirstOrDefault();
    }

    private void RefreshAssignments()
    {
        var map = new Dictionary<string, DeviceAssignment>();
        try
        {
            foreach (var e in Rows.SelectMany(r => r.Entries)) map[e.Id] = _services.Host.GetAssignment(e.Id);
        }
        catch (InvalidOperationException)
        {
            return;
        }
        _assignments = map;
    }

    private void UpdateSessions() => ApplySessions(TryGetSessions());

    private void ApplySessions(IReadOnlyList<SessionDto> sessions)
    {
        foreach (var r in Rows) r.Update(sessions, _assignments);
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
