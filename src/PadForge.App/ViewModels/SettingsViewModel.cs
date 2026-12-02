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
    /// <summary>Setting a non-null value pops up an error toast.</summary>
    public string? Message
    {
        get;
        set
        {
            field = value;
            if (value is not null) Toasts.Error(value, L.T("Налаштування"));
        }
    }

    public string Version =>
        typeof(SettingsViewModel).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "";

    public IReadOnlyList<ChoiceOption> PollingOptions => field ??= PollingRates
        .Select(hz => new ChoiceOption(hz.ToString(), L.F("{0} Гц", hz)) { IsSelected = hz == PollingRateHz }).ToList();

    public IReadOnlyList<ChoiceOption> LanguageOptions => field ??= L.Languages
        .Select(l => new ChoiceOption(l.Code, l.Name) { IsSelected = l.Code == L.Language }).ToList();

    [RelayCommand]
    private void SetPolling(ChoiceOption option)
    {
        foreach (var o in PollingOptions) o.IsSelected = o == option;
        PollingRateHz = int.Parse(option.Code);
    }

    [RelayCommand]
    private void SetLanguage(ChoiceOption option)
    {
        if (option.Code == L.Language) return;
        foreach (var o in LanguageOptions) o.IsSelected = o == option;
        // Let the selection animate before the window is rebuilt in the new language.
        Avalonia.Threading.DispatcherTimer.RunOnce(() => App.Current?.ChangeLanguage(option.Code), TimeSpan.FromMilliseconds(180));
    }

    partial void OnPollingRateHzChanged(int value)
    {
        if (!_loaded) return;
        try
        {
            _services.Host.SetPollingRate(value);
            Message = null;
            Toasts.Success(L.F("Частота опитування: {0} Гц", value));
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

/// <summary>One segment of a segmented control.</summary>
public sealed partial class ChoiceOption(string code, string label) : ObservableObject
{
    public string Code { get; } = code;
    public string Label { get; } = label;

    [ObservableProperty] private bool _isSelected;
}

public sealed partial class ThemeOption(string code, string name, Avalonia.Media.Geometry? icon) : ObservableObject
{
    public string Code { get; } = code;
    public string Name { get; } = name;
    public Avalonia.Media.Geometry? Icon { get; } = icon;
    public bool IsDarkPreview => Code == "dark";
    public bool IsLightPreview => Code == "light";
    public bool IsSystemPreview => Code == "system";

    [ObservableProperty] private bool _isSelected;
}
