using Avalonia.Controls;
using Avalonia.Input;
using PadForge.App.Services;

namespace PadForge.App.Views;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void OnToastPointerEntered(object? sender, PointerEventArgs e)
    {
        if ((sender as Control)?.DataContext is Toast t) Toasts.Hold(t, true);
    }

    private void OnToastPointerExited(object? sender, PointerEventArgs e)
    {
        if ((sender as Control)?.DataContext is Toast t) Toasts.Hold(t, false);
    }
}
