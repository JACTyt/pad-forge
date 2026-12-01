using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PadForge.App.Services;

namespace PadForge.App.ViewModels;

public sealed partial class SettingsViewModel : PageViewModel
{
    private readonly AppServices _services;
    private bool _loaded;

    public SettingsViewModel(AppServices services)
    {
        _services = services;
        try
        {
            PollingRateHz = services.Host.GetPollingRate();
        }
        catch (InvalidOperationException)
        {
            PollingRateHz = 1000;
        }
        StartMinimized = services.Settings.StartMinimized;
        CloseToTray = services.Settings.CloseToTray;
        AutoStart = Services.AutoStart.IsEnabled;
        foreach (var o in ThemeOptions) o.IsSelected = o.Code == services.Settings.Theme;
        _loaded = true;
    }

    public override string Title => L.T("Налаштування");

    public override Avalonia.Media.Geometry? Icon => Icons.Get("CogOutline");

    public override PageHelp.Topic? HelpTopic => PageHelp.Topic.Settings;

    public string DataDirectory => _services.Paths.DataDirectory;

    public string Mode => _services.Paths.IsPortable
        ? L.T("Portable: дані зберігаються поруч із програмою (файл portable.txt), емуляція працює всередині вікна.")
        : _services.IsAgent
            ? L.T("Встановлена версія: емуляція у фоновому агенті (PadForge.Agent.exe) — продовжується, навіть якщо вікно закрито або впало. Дані в %APPDATA%\\PadForge.")
            : L.T("Дані в %APPDATA%\\PadForge; емуляція працює всередині вікна.");

    public IReadOnlyList<(string Code, string Name)> Languages => L.Languages;

    public string LanguageName
    {
        get => L.Languages.First(l => l.Code == L.Language).Name;
        set
        {
            var code = L.Languages.FirstOrDefault(l => l.Name == value).Code;
            if (code is not null && code != L.Language)
                Avalonia.Threading.Dispatcher.UIThread.Post(() => App.Current?.ChangeLanguage(code));
        }
    }

    public IReadOnlyList<string> LanguageNames => L.Languages.Select(l => l.Name).ToList();

    public IReadOnlyList<int> PollingRates { get; } = [125, 250, 500, 1000];

    public System.Collections.ObjectModel.ObservableCollection<ThemeOption> ThemeOptions { get; } =
    [
        new("system", L.T("Як у Windows"), Icons.Get("ThemeLightDark")),
        new("light", L.T("Світла"), Icons.Get("WhiteBalanceSunny")),
        new("dark", L.T("Темна"), Icons.Get("WeatherNight")),
    ];

    [RelayCommand]
    private void SetTheme(ThemeOption option)
    {
        foreach (var o in ThemeOptions) o.IsSelected = o == option;
        _services.Settings.Theme = option.Code;
        Themes.Apply(option.Code);
        Save();
    }

    [ObservableProperty] private int _pollingRateHz;
    [ObservableProperty] private bool _startMinimized;
    [ObservableProperty] private bool _closeToTray;
    [ObservableProperty] private bool _autoStart;
    [ObservableProperty] private string? _message;

    partial void OnPollingRateHzChanged(int value)
    {
        if (!_loaded) return;
        try
        {
            _services.Host.SetPollingRate(value);
            Message = null;
        }
        catch (InvalidOperationException ex)
        {
            Message = ex.Message;
        }
    }

    partial void OnStartMinimizedChanged(bool value)
    {
        if (!_loaded) return;
        _services.Settings.StartMinimized = value;
        Save();
    }

    partial void OnCloseToTrayChanged(bool value)
    {
        if (!_loaded) return;
        _services.Settings.CloseToTray = value;
        Save();
    }

    partial void OnAutoStartChanged(bool value)
    {
        if (!_loaded) return;
        try
        {
            Services.AutoStart.Set(value);
            Message = null;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Message = L.F("Автозапуск: {0}", ex.Message);
        }
    }

    [RelayCommand]
    private void OpenDataFolder()
    {
        Directory.CreateDirectory(DataDirectory);
        Shell.Open(DataDirectory);
    }

    private void Save()
    {
        try
        {
            _services.SaveSettings();
            Message = null;
        }
        catch (IOException ex)
        {
            Message = L.F("Не вдалося зберегти: {0}", ex.Message);
        }
    }
}

public sealed partial class ThemeOption(string code, string name, Avalonia.Media.Geometry? icon) : ObservableObject
{
    public string Code { get; } = code;
    public string Name { get; } = name;
    public Avalonia.Media.Geometry? Icon { get; } = icon;

    [ObservableProperty] private bool _isSelected;
}
