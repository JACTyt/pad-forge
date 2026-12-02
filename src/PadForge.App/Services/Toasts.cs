using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PadForge.App.Services;

public enum ToastKind
{
    Info,
    Success,
    Warning,
    Error,
}

/// <summary>One pop-up notification in the bottom-right corner of the window.</summary>
public sealed partial class Toast : ObservableObject
{
    internal Toast(ToastKind kind, string text, string? title)
    {
        Kind = kind;
        Text = text;
        Title = title ?? kind switch
        {
            ToastKind.Error => L.T("Помилка"),
            ToastKind.Warning => L.T("Увага"),
            ToastKind.Success => L.T("Готово"),
            _ => L.T("Інформація"),
        };
        Icon = Icons.Get(kind switch
        {
            ToastKind.Error => "AlertCircleOutline",
            ToastKind.Warning => "AlertCircleOutline",
            ToastKind.Success => "CheckCircle",
            _ => "InformationOutline",
        });
    }

    public ToastKind Kind { get; }
    public string Title { get; }
    public string Text { get; }
    public Geometry? Icon { get; }
    public bool IsError => Kind == ToastKind.Error;
    public bool IsWarning => Kind == ToastKind.Warning;
    public bool IsSuccess => Kind == ToastKind.Success;

    /// <summary>Set just before removal so the view can fade the toast out.</summary>
    [ObservableProperty] private bool _isClosing;

    /// <summary>Repeats of the same message while it is still on screen.</summary>
    [ObservableProperty] private int _count = 1;

    public bool IsRepeated => Count > 1;
    partial void OnCountChanged(int value) => OnPropertyChanged(nameof(IsRepeated));

    internal DispatcherTimer? Timer { get; set; }

    [RelayCommand]
    private void Close() => Toasts.Dismiss(this);
}

/// <summary>
/// App-wide notifications. Errors that used to sit as red text somewhere on a page pop up here instead,
/// so they are noticed wherever the user is.
/// </summary>
public static class Toasts
{
    private const int MaxVisible = 4;
    private static readonly TimeSpan FadeOut = TimeSpan.FromMilliseconds(220);

    public static ObservableCollection<Toast> Items { get; } = [];

    public static void Error(string text, string? title = null) => Show(ToastKind.Error, text, title);
    public static void Warning(string text, string? title = null) => Show(ToastKind.Warning, text, title);
    public static void Success(string text, string? title = null) => Show(ToastKind.Success, text, title);
    public static void Info(string text, string? title = null) => Show(ToastKind.Info, text, title);

    public static void Show(ToastKind kind, string text, string? title = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => Show(kind, text, title));
            return;
        }

        // Same message again: bump a counter and restart its timer instead of stacking duplicates.
        if (Items.FirstOrDefault(t => !t.IsClosing && t.Kind == kind && t.Text == text) is { } same)
        {
            same.Count++;
            same.Timer?.Stop();
            same.Timer?.Start();
            return;
        }

        var toast = new Toast(kind, text, title);
        var life = kind switch
        {
            ToastKind.Error => TimeSpan.FromSeconds(9),
            ToastKind.Warning => TimeSpan.FromSeconds(7),
            _ => TimeSpan.FromSeconds(4),
        };
        toast.Timer = new DispatcherTimer(life, DispatcherPriority.Background, (_, _) => Dismiss(toast));
        Items.Add(toast);
        toast.Timer.Start();

        while (Items.Count(t => !t.IsClosing) > MaxVisible) Dismiss(Items.First(t => !t.IsClosing));
    }

    public static void Dismiss(Toast toast)
    {
        if (toast.IsClosing) return;
        toast.Timer?.Stop();
        toast.IsClosing = true;
        DispatcherTimer.RunOnce(() => Items.Remove(toast), FadeOut);
    }

    /// <summary>Hover keeps a toast on screen; leaving restarts the countdown.</summary>
    public static void Hold(Toast toast, bool hold)
    {
        if (toast.IsClosing || toast.Timer is null) return;
        if (hold) toast.Timer.Stop();
        else toast.Timer.Start();
    }
}
