using Avalonia;
using PadForge.App.Services;

namespace PadForge.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains(SingleInstance.ExitArg))
            return SingleInstance.RequestExit(TimeSpan.FromSeconds(10)) ? 0 : 1;

        using var instance = SingleInstance.TryAcquire(
            () => App.Current?.RequestShow(),
            () => App.Current?.RequestExit());
        if (instance is null) return 0;
        TrayGhosts.PurgeInBackground();

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Also used by the XAML previewer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
