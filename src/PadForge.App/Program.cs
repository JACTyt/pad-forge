using Avalonia;
using PadForge.App.Services;

namespace PadForge.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var instance = SingleInstance.TryAcquire(() => App.Current?.RequestShow());
        if (instance is null) return 0;

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Also used by the XAML previewer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
