using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PadForge.App.Services;
using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Hosting;

namespace PadForge.App.ViewModels;

public sealed record SessionOption(string DeviceId, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Live view of one pad state (sticks, triggers, pressed buttons).</summary>
public sealed partial class PadSnapshot : ObservableObject
{
    [ObservableProperty] private double _leftX;
    [ObservableProperty] private double _leftY;
    [ObservableProperty] private double _rightX;
    [ObservableProperty] private double _rightY;
    [ObservableProperty] private double _leftTrigger;
    [ObservableProperty] private double _rightTrigger;
    [ObservableProperty] private string _aux = "";

    public ObservableCollection<string> Pressed { get; } = [];

    private uint _buttons = uint.MaxValue;

    public void Update(in PadState s)
    {
        LeftX = s.Get(PadAxis.LeftX);
        LeftY = s.Get(PadAxis.LeftY);
        RightX = s.Get(PadAxis.RightX);
        RightY = s.Get(PadAxis.RightY);
        LeftTrigger = s.LeftTrigger;
        RightTrigger = s.RightTrigger;
        Aux = $"aux0 {s.Get(PadAxis.Aux0):+0.00;-0.00}   aux1 {s.Get(PadAxis.Aux1):+0.00;-0.00}   " +
              $"aux2 {s.Get(PadAxis.Aux2):+0.00;-0.00}   aux3 {s.Get(PadAxis.Aux3):+0.00;-0.00}";

        if (s.Buttons == _buttons) return;
        _buttons = s.Buttons;
        Pressed.Clear();
        for (var i = 0; i < PadState.ButtonCount; i++)
        {
            if (s.IsPressed(i)) Pressed.Add(Enum.IsDefined((PadButton)i) ? ((PadButton)i).ToString() : "button" + i);
        }
    }
}

public sealed partial class TesterViewModel : PageViewModel
{
    private readonly AppServices _services;
    private readonly DispatcherTimer _timer;
    private int _tick;

    public TesterViewModel(AppServices services)
    {
        _services = services;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => Update());
    }

    public override string Title => L.T("Тестер");

    public override PageHelp.Topic? HelpTopic => PageHelp.Topic.Tester;

    public ObservableCollection<SessionOption> Sessions { get; } = [];
    public PadSnapshot Physical { get; } = new();
    public PadSnapshot Virtual { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSession))]
    private SessionOption? _selectedSession;

    [ObservableProperty] private string _stats = "";
    [ObservableProperty] private string _feedback = "";

    public bool HasSession => SelectedSession is not null;

    public override void OnActivated()
    {
        ReloadSessions();
        _timer.Start();
    }

    public override void OnDeactivated() => _timer.Stop();

    private void ReloadSessions()
    {
        IReadOnlyList<SessionDto> current;
        try
        {
            current = _services.Host.GetSessions(includeStates: false);
        }
        catch (InvalidOperationException ex)
        {
            Stats = ex.Message;
            return;
        }
        foreach (var gone in Sessions.Where(o => current.All(s => s.DeviceId != o.DeviceId)).ToList()) Sessions.Remove(gone);
        foreach (var s in current.Where(s => Sessions.All(o => o.DeviceId != s.DeviceId)))
            Sessions.Add(new SessionOption(s.DeviceId, $"{s.DeviceName ?? s.DeviceId} → {s.Kind.ToDisplayName()}"));
        if (SelectedSession is null || !Sessions.Contains(SelectedSession)) SelectedSession = Sessions.FirstOrDefault();
    }

    private void Update()
    {
        if (++_tick % 30 == 0) ReloadSessions();
        if (SelectedSession is not { } option) return;
        try
        {
            if (_services.Host.GetSession(option.DeviceId, includeStates: true) is not { } s) return;
            if (s.Raw is not null) Physical.Update(s.Raw.ToPadState());
            if (s.Mapped is not null) Virtual.Update(s.Mapped.ToPadState());
            Stats = L.F("Затримка маппінгу {0:F3} мс (макс {1:F3}) · кадрів {2:N0} · звітів {3:N0}", s.LastLatencyMs, s.MaxLatencyMs, s.Frames, s.Submits);
            var fb = s.LastFeedback;
            Feedback = L.F("Вібрація на фізичному: low {0:P0} · high {1:P0}", fb.LowFreq, fb.HighFreq) +
                       (fb.Lightbar is { } c ? $" · lightbar {c}" : "");
        }
        catch (InvalidOperationException ex)
        {
            Stats = ex.Message;
        }
    }

    private void Send(FeedbackCommand cmd)
    {
        if (SelectedSession is not { } s) return;
        try
        {
            _services.Host.SendTestFeedback(s.DeviceId, cmd);
        }
        catch (InvalidOperationException ex)
        {
            Feedback = ex.Message;
        }
    }

    [RelayCommand]
    private void RumbleLow() => Send(new FeedbackCommand(0.8f, 0f));

    [RelayCommand]
    private void RumbleHigh() => Send(new FeedbackCommand(0f, 0.8f));

    [RelayCommand]
    private void RumbleStop() => Send(FeedbackCommand.Off);
}
