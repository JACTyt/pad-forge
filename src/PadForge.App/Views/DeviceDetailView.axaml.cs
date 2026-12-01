using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PadForge.App.Services;
using PadForge.App.ViewModels;

namespace PadForge.App.Views;

public partial class DeviceDetailView : UserControl
{
    public DeviceDetailView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is DeviceDetailViewModel vm) vm.PickFiles = PickJsonFiles;
    }

    private async Task<IReadOnlyList<string>> PickJsonFiles()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage) return [];
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L.T("Імпорт профілів PadForge"),
            AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType(L.T("Профіль PadForge (JSON)")) { Patterns = ["*.json"] }],
        });
        return files.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
    }
}
