using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PadForge.App.Services;

namespace PadForge.App.ViewModels;

public sealed record DriverStatus(string Name, string Purpose, bool IsOk, string State, string DownloadUrl);

public sealed partial class DriversViewModel(AppServices services) : PageViewModel
{
    public override string Title => L.T("Драйвери");

    public override Avalonia.Media.Geometry? Icon => Icons.Get("Chip");

    public override PageHelp.Topic? HelpTopic => PageHelp.Topic.Drivers;

    public ObservableCollection<DriverStatus> Drivers { get; } = [];
    public ObservableCollection<string> HiddenDevices { get; } = [];

    public override void OnActivated() => Refresh();

    [RelayCommand]
    private void Refresh()
    {
        Drivers.Clear();
        HiddenDevices.Clear();
        try
        {
            var status = services.Host.GetStatus();
            foreach (var b in status.Backends)
            {
                var viiper = b.Name == "VIIPER";
                Drivers.Add(new DriverStatus(b.Name,
                    viiper ? L.T("Віртуальні DualSense (PS5) і Switch 2 Pro. Потрібні сервер VIIPER і драйвер usbip-win2 (встановлюється разом із VIIPER).")
                           : L.T("Віртуальні Xbox 360, DualShock 4 і Xbox Series X|S (експериментально, як Xbox 360 з ID Series)"),
                    b.UnavailableReason is null,
                    b.UnavailableReason is null ? L.T("Встановлено, працює")
                        : viiper ? L.T("Сервер VIIPER не запущено. Встановіть: winget install Alia5.VIIPER — і запустіть (автозапуск налаштовує його інсталятор).")
                        : b.UnavailableReason,
                    viiper ? Engine.Output.ViiperBackend.DownloadUrl : "https://github.com/nefarius/ViGEmBus/releases"));
            }
            Drivers.Add(new DriverStatus("HidHide", L.T("Приховування фізичного контролера від ігор"),
                status.HidHideAvailable, status.HidHideAvailable ? L.T("Встановлено, працює") : L.T("Не встановлено"),
                "https://github.com/nefarius/HidHide/releases"));
            foreach (var id in status.HiddenDevices) HiddenDevices.Add(id);
        }
        catch (InvalidOperationException ex)
        {
            Toasts.Error(ex.Message, Title);
        }
    }

    [RelayCommand]
    private void Download(DriverStatus driver) => Shell.Open(driver.DownloadUrl);

    [RelayCommand]
    private void RestoreHidden()
    {
        try
        {
            if (services.Host.RestoreHiddenDevices() is { } problem) Toasts.Warning(problem, Title);
            else Toasts.Success(L.T("Усі пристрої, приховані PadForge, знову видимі."));
        }
        catch (InvalidOperationException ex)
        {
            Toasts.Error(ex.Message, Title);
        }
        Refresh();
    }
}
