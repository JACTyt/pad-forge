using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PadForge.App.Controls;

/// <summary>Stick position in a circle: X right, Y up, both −1..1.</summary>
public sealed class StickView : Control
{
    public static readonly StyledProperty<double> XProperty = AvaloniaProperty.Register<StickView, double>(nameof(X));
    public static readonly StyledProperty<double> YProperty = AvaloniaProperty.Register<StickView, double>(nameof(Y));
    public static readonly StyledProperty<IBrush?> AccentProperty =
        AvaloniaProperty.Register<StickView, IBrush?>(nameof(Accent), Brushes.DodgerBlue);
    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<StickView, IBrush?>(nameof(Stroke), Brushes.Gray);

    static StickView()
    {
        AffectsRender<StickView>(XProperty, YProperty, AccentProperty, StrokeProperty);
    }

    public double X
    {
        get => GetValue(XProperty);
        set => SetValue(XProperty, value);
    }

    public double Y
    {
        get => GetValue(YProperty);
        set => SetValue(YProperty, value);
    }

    public IBrush? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 8) return;
        var r = size / 2 - 4;
        var c = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var pen = new Pen(Stroke, 1);

        context.DrawEllipse(null, pen, c, r, r);
        context.DrawLine(new Pen(Stroke, 0.5), new Point(c.X - r, c.Y), new Point(c.X + r, c.Y));
        context.DrawLine(new Pen(Stroke, 0.5), new Point(c.X, c.Y - r), new Point(c.X, c.Y + r));

        var dot = new Point(c.X + Math.Clamp(X, -1, 1) * r, c.Y - Math.Clamp(Y, -1, 1) * r);
        context.DrawLine(new Pen(Accent, 2), c, dot);
        context.DrawEllipse(Accent, null, dot, 6, 6);
    }
}
