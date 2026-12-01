using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PadForge.App.Services;
using PadForge.Core.Profiles;

namespace PadForge.App.Controls;

/// <summary>
/// Schematic drawing of the emulated gamepad (Xbox-style or PlayStation-style, no logos) on the 540×300 layout
/// used by <see cref="PadLayout"/>; the editor places control chips on top of it.
/// </summary>
public sealed class GamepadDiagram : Control
{
    public static readonly StyledProperty<VirtualPadKind> KindProperty =
        AvaloniaProperty.Register<GamepadDiagram, VirtualPadKind>(nameof(Kind));
    public static readonly StyledProperty<IBrush?> BodyProperty =
        AvaloniaProperty.Register<GamepadDiagram, IBrush?>(nameof(Body), Brushes.LightGray);
    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<GamepadDiagram, IBrush?>(nameof(Stroke), Brushes.Gray);
    public static readonly StyledProperty<IBrush?> AccentProperty =
        AvaloniaProperty.Register<GamepadDiagram, IBrush?>(nameof(Accent), Brushes.DodgerBlue);

    private static readonly Geometry XboxBody = Geometry.Parse(
        "M 140,52 C 80,52 40,90 28,160 C 14,240 30,298 78,298 C 120,298 140,262 172,248 L 368,248 " +
        "C 400,262 420,298 462,298 C 510,298 526,240 512,160 C 500,90 460,52 400,52 Z");

    private static readonly Geometry SonyBody = Geometry.Parse(
        "M 120,60 L 420,60 C 470,60 500,90 510,140 C 524,220 528,298 482,298 C 444,298 430,262 404,244 " +
        "L 136,244 C 110,262 96,298 58,298 C 12,298 16,220 30,140 C 40,90 70,60 120,60 Z");

    static GamepadDiagram()
    {
        AffectsRender<GamepadDiagram>(KindProperty, BodyProperty, StrokeProperty, AccentProperty);
    }

    public VirtualPadKind Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public IBrush? Body { get => GetValue(BodyProperty); set => SetValue(BodyProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public IBrush? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    public override void Render(DrawingContext context)
    {
        var sx = Bounds.Width / PadLayout.Width;
        var sy = Bounds.Height / PadLayout.Height;
        using var _ = context.PushTransform(Matrix.CreateScale(sx, sy));

        var sony = PadLayout.IsSony(Kind);
        var pen = new Pen(Stroke, 1.5);
        var thin = new Pen(Stroke, 1);

        // Shoulder buttons
        context.DrawRectangle(Body, thin, new RoundedRect(new Rect(60, 30, 110, 26), 10));
        context.DrawRectangle(Body, thin, new RoundedRect(new Rect(370, 30, 110, 26), 10));

        context.DrawGeometry(Body, pen, sony ? SonyBody : XboxBody);

        Point Center(Core.PadButton b)
        {
            var (_, x, y) = PadLayout.Describe(Kind, Core.ControlRef.Button(b));
            return new Point(x + PadLayout.ChipWidth / 2, y + PadLayout.ChipHeight / 2);
        }

        // Stick wells
        context.DrawEllipse(null, pen, Center(Core.PadButton.LeftStick), 40, 40);
        context.DrawEllipse(null, pen, Center(Core.PadButton.RightStick), 40, 40);

        // D-pad cross
        var up = Center(Core.PadButton.DpadUp);
        var down = Center(Core.PadButton.DpadDown);
        var dc = new Point(up.X, (up.Y + down.Y) / 2);
        var arm = (down.Y - up.Y) / 2 + 16;
        context.DrawRectangle(null, thin, new RoundedRect(new Rect(dc.X - 18, dc.Y - arm, 36, arm * 2), 6));
        context.DrawRectangle(null, thin, new RoundedRect(new Rect(dc.X - arm, dc.Y - 18, arm * 2, 36), 6));

        // Face button cluster
        var north = Center(Core.PadButton.North);
        var south = Center(Core.PadButton.South);
        var fc = new Point(north.X, (north.Y + south.Y) / 2);
        context.DrawEllipse(null, thin, fc, 78, 72);

        if (sony)
        {
            // Touchpad (+ light bar on its top edge for DS4, light strips beside it for DualSense)
            var pad = new Rect(196, 64, 148, 78);
            context.DrawRectangle(null, pen, new RoundedRect(pad, 10));
            var light = new Pen(Accent, 4, lineCap: PenLineCap.Round);
            if (Kind == VirtualPadKind.DualSense)
            {
                context.DrawLine(light, new Point(pad.Left - 8, pad.Top + 8), new Point(pad.Left - 8, pad.Bottom - 8));
                context.DrawLine(light, new Point(pad.Right + 8, pad.Top + 8), new Point(pad.Right + 8, pad.Bottom - 8));
            }
            else
            {
                context.DrawLine(light, new Point(pad.Left + 12, pad.Top - 6), new Point(pad.Right - 12, pad.Top - 6));
            }
        }
        else
        {
            // Guide button ring
            context.DrawEllipse(null, pen, Center(Core.PadButton.Guide), 26, 26);
        }
    }
}
