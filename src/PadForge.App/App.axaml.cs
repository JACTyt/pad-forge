using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using PadForge.App.Services;
using PadForge.App.ViewModels;
using PadForge.App.Views;
using PadForge.Core;
using PadForge.Core.Hosting;

namespace PadForge.App;

public sealed class App : Application
{
    private AppServices? _services;
    private MainWindowViewModel? _viewModel;
    private MainWindow? _window;
    private TrayIcon? _tray;
    private NativeMenuItem? _stopItem;
    private WindowIcon? _idleIcon;
    private WindowIcon? _activeIcon;
    private DispatcherTimer? _trayTimer;
    private bool _wasActive;

    public new static App? Current => Application.Current as App;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var paths = AppPaths.Current;
            L.SetLanguage(new SettingsStore(paths).Load().Language);
            _services = AppServices.Create(paths);
            Themes.Apply(_services.Settings.Theme);
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            // A bug in a handler must not kill the emulator UI: report it and carry on.
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                e.Handled = true;
                LogUiError(paths, e.Exception);
                Toasts.Error(e.Exception.Message, L.F("Несподівана помилка ({0})", e.Exception.GetType().Name));
            };
            // A fatal crash must not leave a dead icon in the tray (Windows only removes those on mouse-over).
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex) LogUiError(paths, ex);
                RemoveTrayIcon();
            };
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                e.SetObserved();
                Toasts.Error(e.Exception.GetBaseException().Message);
            };
            // Also on Windows sign-out and installer upgrades (Restart Manager): leave no icon behind.
            desktop.ShutdownRequested += (_, _) =>
            {
                RemoveTrayIcon();
                _services?.Dispose();
            };

            _idleIcon = AppIcon.Create();
            _activeIcon = AppIcon.Create(active: true);
            _viewModel = new MainWindowViewModel(_services);
            CreateTray();
            _trayTimer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => UpdateTray());
            _trayTimer.Start();
            UpdateTray();

            var minimized = desktop.Args?.Contains(AutoStart.MinimizedArg) == true || _services.Settings.StartMinimized;
            if (!minimized) RequestShow();
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static void LogUiError(AppPaths paths, Exception ex)
    {
        try
        {
            var dir = Path.Combine(paths.DataDirectory, "logs");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "ui.log"), $"{DateTime.Now:O} {ex}{Environment.NewLine}");
        }
        catch (IOException)
        {
            // Logging must never take the UI down.
        }
    }

    private void CreateTray()
    {
        var show = new NativeMenuItem(L.T("Показати PadForge"));
        show.Click += (_, _) => RequestShow();
        _stopItem = new NativeMenuItem(L.T("Зупинити емуляцію")) { IsEnabled = _wasActive };
        _stopItem.Click += (_, _) => Safe(h => h.StopAll());
        var restore = new NativeMenuItem(L.T("Аварійно відновити приховані пристрої"));
        restore.Click += (_, _) => Safe(h => h.RestoreHiddenDevices());
        var exit = new NativeMenuItem(_services!.IsAgent ? L.T("Вихід (зупинити емуляцію)") : L.T("Вихід"));
        exit.Click += (_, _) => Exit(stopEmulation: true);

        var menu = new NativeMenu { show, new NativeMenuItemSeparator(), _stopItem, restore, new NativeMenuItemSeparator() };
        if (_services.IsAgent)
        {
            var closeUi = new NativeMenuItem(L.T("Закрити інтерфейс (емуляція продовжиться)"));
            closeUi.Click += (_, _) => Exit(stopEmulation: false);
            menu.Add(closeUi);
        }
        menu.Add(exit);

        if (_tray is null)
        {
            _tray = new TrayIcon { Icon = _idleIcon, ToolTipText = "PadForge" };
            _tray.Clicked += (_, _) => RequestShow();
            TrayIcon.SetIcons(this, [_tray]);
        }
        _tray.Menu = menu;
    }

    /// <summary>Applies a new UI language: rebuilds the view models, the window and the tray menu. Emulation is untouched.</summary>
    public void ChangeLanguage(string code)
    {
        if (_services is null) return;
        _services.Settings.Language = code;
        _services.SaveSettings();
        L.SetLanguage(code);

        var reopen = _window is not null;
        var page = _viewModel is null ? 0 : _viewModel.Pages.ToList().IndexOf(_viewModel.SelectedPage);
        var old = _window;
        _window = null;
        old?.Close();
        _viewModel = new MainWindowViewModel(_services);
        if (page >= 0 && page < _viewModel.Pages.Count) _viewModel.SelectedPage = _viewModel.Pages[page];
        CreateTray();
        UpdateTray();
        if (reopen) RequestShow();
    }

    private void Safe(Action<IEmulationHost> action)
    {
        try
        {
            if (_services is not null) action(_services.Host);
        }
        catch (InvalidOperationException ex)
        {
            if (_tray is not null) _tray.ToolTipText = "PadForge — " + ex.Message;
            Toasts.Error(ex.Message);
        }
        UpdateTray();
    }

    private void UpdateTray()
    {
        if (_tray is null || _services is null) return;
        IReadOnlyList<SessionDto> sessions;
        try
        {
            sessions = _services.Host.GetSessions(includeStates: false);
        }
        catch (InvalidOperationException ex)
        {
            _tray.ToolTipText = "PadForge — " + ex.Message;
            return;
        }

        var active = sessions.Count > 0;
        _tray.ToolTipText = active
            ? "PadForge — " + string.Join(", ", sessions.Select(s => s.Kind.ToDisplayName() + (s.AutoExe is { } exe ? $" ({exe})" : "")))
            : "PadForge — " + L.T("емуляція вимкнена");
        if (_stopItem is not null) _stopItem.IsEnabled = active;
        if (active == _wasActive) return;
        _wasActive = active;
        _tray.Icon = active ? _activeIcon : _idleIcon;
        if (_window is not null) _window.Icon = _tray.Icon;
    }

    /// <summary>
    /// Shows and focuses the main window, creating it if needed. Safe to call from any thread.
    /// The window is destroyed (not hidden) when going to tray, so the tray-only state stays light.
    /// </summary>
    public void RequestShow() => Dispatcher.UIThread.Post(() =>
    {
        if (_viewModel is null) return;
        if (_window is null)
        {
            var vm = _viewModel;
            var window = new MainWindow { DataContext = vm, Icon = _tray?.Icon ?? _idleIcon };
            window.Closing += OnWindowClosing;
            window.Closed += (_, _) =>
            {
                if (_window == window) _window = null;
                vm.SelectedPage.OnDeactivated();
            };
            _window = window;
            vm.SelectedPage.OnActivated();
        }
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    });

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (e.CloseReason != WindowCloseReason.WindowClosing || e.IsProgrammatic) return;
        if (_services?.Settings.CloseToTray != true) Exit(stopEmulation: true);
    }

    /// <summary><c>PadForge.exe --exit</c> from another process (installer, scripts): quit cleanly, agent included.</summary>
    public void RequestExit() => Dispatcher.UIThread.Post(() => Exit(stopEmulation: true));

    private void RemoveTrayIcon()
    {
        try
        {
            if (_tray is null) return;
            _tray.IsVisible = false;
            _tray.Dispose();
            _tray = null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException)
        {
            // Best effort while the process is going down.
        }
    }

    /// <param name="stopEmulation">Agent mode: also stop the agent. In-process emulation always stops with the UI.</param>
    public void Exit(bool stopEmulation)
    {
        if (stopEmulation && _services?.IsAgent == true) _services.Host.Shutdown();
        _trayTimer?.Stop();
        RemoveTrayIcon();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) desktop.TryShutdown(0);
    }
}
