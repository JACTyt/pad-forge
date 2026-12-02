using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PadForge.App.Services;
using PadForge.Core;
using PadForge.Core.KeyboardMouse;
using PadForge.Core.Profiles;

namespace PadForge.App.ViewModels;

/// <summary>One pad control and the keys/mouse buttons that press it.</summary>
public sealed partial class KeyRowViewModel(string target, string label) : ObservableObject
{
    public string Target { get; } = target;
    public string Label { get; } = label;
    public ObservableCollection<string> Keys { get; } = [];

    [ObservableProperty]
    private bool _isListening;

    public string KeysText => Keys.Count == 0 ? "—" : string.Join(", ", Keys);

    public void Changed() => OnPropertyChanged(nameof(KeysText));
}

public sealed record MouseStickOption(MouseStick Value, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Editor for one keyboard profile: which keys press which pad controls, mouse → stick, pause key.</summary>
public sealed partial class KeyboardMouseEditorViewModel : ObservableObject
{
    private readonly string _path;
    private readonly Action _close;
    private KeyboardMouseLayout _layout;

    /// <param name="path">Keyboard profile file; null = the default one (keyboard-mouse.json).</param>
    public KeyboardMouseEditorViewModel(AppServices services, Action close, bool embedded = false, string? path = null)
    {
        _path = path ?? Path.Combine(services.Paths.DataDirectory, KeyboardMouseLayout.FileName);
        _close = close;
        IsEmbedded = embedded;
        _layout = KeyboardMouseLayout.Load(_path);

        foreach (var t in MappingTable())
            Rows.Add(new KeyRowViewModel(t.Target, t.Label));
        StickOptions =
        [
            new(MouseStick.Right, L.T("Правий стік")),
            new(MouseStick.Left, L.T("Лівий стік")),
            new(MouseStick.None, L.T("Не використовувати")),
        ];
        LoadFrom(_layout);
    }

    public ObservableCollection<KeyRowViewModel> Rows { get; } = [];
    public bool IsEmbedded { get; }
    public Avalonia.Thickness OuterMargin => IsEmbedded ? new Avalonia.Thickness(0, 12, 0, 0) : new Avalonia.Thickness(32, 24);
    public IReadOnlyList<MouseStickOption> StickOptions { get; }

    [ObservableProperty] private MouseStickOption? _selectedMouseStick;
    [ObservableProperty] private double _sensitivity;
    [ObservableProperty] private double _antiDeadzone;
    [ObservableProperty] private double _exponent;
    [ObservableProperty] private double _smoothingMs;
    [ObservableProperty] private bool _invertY;
    [ObservableProperty] private string? _toggleKey;
    [ObservableProperty] private bool _isListeningToggle;
    [ObservableProperty] private string? _message;

    public string ToggleKeyText => ToggleKey ?? "—";
    partial void OnToggleKeyChanged(string? value) => OnPropertyChanged(nameof(ToggleKeyText));

    /// <summary>The row (or the toggle key) waiting for a key press; the view routes input here.</summary>
    public bool IsListening => Rows.Any(r => r.IsListening) || IsListeningToggle;

    private static IEnumerable<(string Target, string Label)> MappingTable()
    {
        foreach (var target in Core.Mapping.MappingTable.TargetsFor(VirtualPadKind.Xbox360))
        {
            if (target.Kind == ControlKind.Axis) continue;
            yield return (target.ToName(), PadLayout.Describe(VirtualPadKind.Xbox360, target).Label);
        }
        yield return ("ly+", L.T("Лівий стік ↑"));
        yield return ("ly-", L.T("Лівий стік ↓"));
        yield return ("lx-", L.T("Лівий стік ←"));
        yield return ("lx+", L.T("Лівий стік →"));
        yield return ("ry+", L.T("Правий стік ↑"));
        yield return ("ry-", L.T("Правий стік ↓"));
        yield return ("rx-", L.T("Правий стік ←"));
        yield return ("rx+", L.T("Правий стік →"));
    }

    private void LoadFrom(KeyboardMouseLayout layout)
    {
        foreach (var row in Rows)
        {
            row.Keys.Clear();
            foreach (var b in layout.Bindings.Where(b => Same(b.To, row.Target))) row.Keys.Add(b.Key);
            row.Changed();
        }
        SelectedMouseStick = StickOptions.First(o => o.Value == layout.Mouse.Stick);
        Sensitivity = layout.Mouse.Sensitivity;
        AntiDeadzone = layout.Mouse.AntiDeadzone;
        Exponent = layout.Mouse.Exponent;
        SmoothingMs = layout.Mouse.SmoothingMs;
        InvertY = layout.Mouse.InvertY;
        ToggleKey = layout.ToggleKey;
    }

    private static bool Same(string a, string b) =>
        ControlRef.TryParse(a, out var x) && ControlRef.TryParse(b, out var y) && x == y;

    [RelayCommand]
    private void Listen(KeyRowViewModel row)
    {
        StopListening();
        row.IsListening = true;
        Message = L.F("«{0}»: натисніть клавішу, кнопку миші або прокрутіть колесо… (Esc — скасувати)", row.Label);
        OnPropertyChanged(nameof(IsListening));
    }

    [RelayCommand]
    private void ListenToggle()
    {
        StopListening();
        IsListeningToggle = true;
        Message = L.T("Натисніть клавішу для паузи емуляції… (Esc — без клавіші)");
        OnPropertyChanged(nameof(IsListening));
    }

    [RelayCommand]
    private void Clear(KeyRowViewModel row)
    {
        row.Keys.Clear();
        row.Changed();
    }

    /// <summary>Called by the view with a captured key name, or null when Esc was pressed.</summary>
    public void OnCaptured(string? key)
    {
        if (IsListeningToggle)
        {
            ToggleKey = key;
        }
        else if (Rows.FirstOrDefault(r => r.IsListening) is { } row && key is not null && !row.Keys.Contains(key))
        {
            row.Keys.Add(key);
            row.Changed();
        }
        StopListening();
        Message = null;
    }

    private void StopListening()
    {
        foreach (var r in Rows) r.IsListening = false;
        IsListeningToggle = false;
        OnPropertyChanged(nameof(IsListening));
    }

    [RelayCommand]
    private void ResetDefaults() => LoadFrom(KeyboardMouseLayout.CreateDefault());

    [RelayCommand]
    private void Save()
    {
        _layout = new KeyboardMouseLayout
        {
            Name = _layout.Name,
            Bindings = Rows.SelectMany(r => r.Keys.Select(k => new KeyBinding(k, r.Target))).ToList(),
            Mouse = new MouseStickSettings
            {
                Stick = SelectedMouseStick?.Value ?? MouseStick.Right,
                Sensitivity = (float)Math.Round(Sensitivity, 2),
                AntiDeadzone = (float)Math.Round(AntiDeadzone, 2),
                Exponent = (float)Math.Round(Exponent, 2),
                SmoothingMs = (float)Math.Round(SmoothingMs, 1),
                InvertY = InvertY,
            },
            ToggleKey = ToggleKey,
        };
        try
        {
            _layout.Save(_path);
            if (IsEmbedded) Message = L.T("Збережено.");
            _close();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        if (IsEmbedded) LoadFrom(KeyboardMouseLayout.Load(_path));
        Message = null;
        _close();
    }
}
