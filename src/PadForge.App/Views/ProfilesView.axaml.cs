using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PadForge.App.Services;
using PadForge.App.ViewModels;

namespace PadForge.App.Views;

public partial class ProfilesView : UserControl
{
    public ProfilesView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is ProfilesViewModel vm) vm.PickFiles = PickJsonFiles;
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
