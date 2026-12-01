using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using PadForge.App.ViewModels;

namespace PadForge.App.Views;

/// <summary>Captures keys, mouse buttons and the wheel while a row is listening.</summary>
public partial class KeyboardMouseEditorView : UserControl
{
    public KeyboardMouseEditorView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);
    }

    private KeyboardMouseEditorViewModel? Vm => DataContext as KeyboardMouseEditorViewModel;

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (Vm is not { IsListening: true } vm) return;
        e.Handled = true;
        if (e.Key == Key.Escape)
        {
            vm.OnCaptured(null);
            return;
        }
        if (KeyNames.FromAvalonia(e.Key) is { } name) vm.OnCaptured(name);
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Vm is not { IsListening: true } vm) return;
        // Let the click that started listening (on the "Assign" button) finish; capture the next one.
        if (e.Source is Control { DataContext: KeyRowViewModel { IsListening: true } } && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        var p = e.GetCurrentPoint(this).Properties;
        var name = p.IsLeftButtonPressed ? "MouseLeft"
            : p.IsRightButtonPressed ? "MouseRight"
            : p.IsMiddleButtonPressed ? "MouseMiddle"
            : p.IsXButton1Pressed ? "MouseX1"
            : p.IsXButton2Pressed ? "MouseX2"
            : null;
        if (name is null) return;
        e.Handled = true;
        vm.OnCaptured(name);
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        if (Vm is not { IsListening: true } vm || e.Delta.Y == 0) return;
        e.Handled = true;
        vm.OnCaptured(e.Delta.Y > 0 ? "WheelUp" : "WheelDown");
    }
}

/// <summary>Avalonia <see cref="Key"/> → PadForge key name (see Core InputKeys).</summary>
internal static class KeyNames
{
    public static string? FromAvalonia(Key key) => key switch
    {
        >= Key.A and <= Key.Z => key.ToString(),
        >= Key.D0 and <= Key.D9 => key.ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => key.ToString(),
        >= Key.F1 and <= Key.F24 => key.ToString(),
        Key.Space => "Space",
        Key.Enter => "Enter",
        Key.Tab => "Tab",
        Key.Back => "Backspace",
        Key.Escape => "Escape",
        Key.Up => "Up",
        Key.Down => "Down",
        Key.Left => "Left",
        Key.Right => "Right",
        Key.LeftShift => "LeftShift",
        Key.RightShift => "RightShift",
        Key.LeftCtrl => "LeftCtrl",
        Key.RightCtrl => "RightCtrl",
        Key.LeftAlt => "LeftAlt",
        Key.RightAlt => "RightAlt",
        Key.Insert => "Insert",
        Key.Delete => "Delete",
        Key.Home => "Home",
        Key.End => "End",
        Key.PageUp => "PageUp",
        Key.PageDown => "PageDown",
        Key.CapsLock => "CapsLock",
        Key.NumLock => "NumLock",
        Key.Scroll => "ScrollLock",
        Key.Pause => "Pause",
        Key.OemTilde => "Tilde",
        Key.OemMinus => "Minus",
        Key.OemPlus => "Plus",
        Key.OemOpenBrackets => "OpenBracket",
        Key.OemCloseBrackets => "CloseBracket",
        Key.OemPipe or Key.OemBackslash => "Backslash",
        Key.OemSemicolon => "Semicolon",
        Key.OemQuotes => "Quote",
        Key.OemComma => "Comma",
        Key.OemPeriod => "Period",
        Key.OemQuestion => "Slash",
        Key.Multiply => "NumPadMultiply",
        Key.Add => "NumPadAdd",
        Key.Subtract => "NumPadSubtract",
        Key.Decimal => "NumPadDecimal",
        Key.Divide => "NumPadDivide",
        _ => null,
    };
}
