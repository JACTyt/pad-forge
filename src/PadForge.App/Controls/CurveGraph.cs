using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PadForge.Core.Mapping;
using PadForge.Core.Profiles;

namespace PadForge.App.Controls;

/// <summary>Response graph: input magnitude (x) → output (y) with deadzones, plus the live input point.</summary>
public sealed class CurveGraph : Control
{
    public static readonly StyledProperty<double> DeadzoneProperty = AvaloniaProperty.Register<CurveGraph, double>(nameof(Deadzone));
    public static readonly StyledProperty<double> OuterDeadzoneProperty = AvaloniaProperty.Register<CurveGraph, double>(nameof(OuterDeadzone));
    public static readonly StyledProperty<CurveSpec?> CurveProperty = AvaloniaProperty.Register<CurveGraph, CurveSpec?>(nameof(Curve));
    /// <summary>Live input magnitude 0..1; negative hides the point.</summary>
    public static readonly StyledProperty<double> InputProperty = AvaloniaProperty.Register<CurveGraph, double>(nameof(Input), -1);
    public static readonly StyledProperty<IBrush?> AccentProperty = AvaloniaProperty.Register<CurveGraph, IBrush?>(nameof(Accent), Brushes.DodgerBlue);
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<CurveGraph, IBrush?>(nameof(Stroke), Brushes.Gray);

    static CurveGraph()
    {
        AffectsRender<CurveGraph>(DeadzoneProperty, OuterDeadzoneProperty, CurveProperty, InputProperty, AccentProperty, StrokeProperty);
    }

    public double Deadzone { get => GetValue(DeadzoneProperty); set => SetValue(DeadzoneProperty, value); }
    public double OuterDeadzone { get => GetValue(OuterDeadzoneProperty); set => SetValue(OuterDeadzoneProperty, value); }
    public CurveSpec? Curve { get => GetValue(CurveProperty); set => SetValue(CurveProperty, value); }
    public double Input { get => GetValue(InputProperty); set => SetValue(InputProperty, value); }
    public IBrush? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    private float F(double x) =>
        AnalogShaping.ShapeMagnitude((float)x, (float)Deadzone, (float)OuterDeadzone, Curve ?? CurveSpec.Linear);

    public override void Render(DrawingContext context)
    {
        const double pad = 6;
        var w = Bounds.Width - 2 * pad;
        var h = Bounds.Height - 2 * pad;
        if (w <= 10 || h <= 10) return;
        Point P(double x, double y) => new(pad + x * w, pad + (1 - y) * h);

        var grid = new Pen(Stroke, 0.5);
        context.DrawRectangle(null, new Pen(Stroke, 1), new Rect(pad, pad, w, h));
        context.DrawLine(grid, P(0, 0), P(1, 1));
        if (Deadzone > 0) context.DrawRectangle(new SolidColorBrush(Colors.Gray, 0.15), null, new Rect(P(0, 1), P(Deadzone, 0)));
        if (OuterDeadzone > 0) context.DrawRectangle(new SolidColorBrush(Colors.Gray, 0.15), null, new Rect(P(1 - OuterDeadzone, 1), P(1, 0)));

        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            const int steps = 96;
            g.BeginFigure(P(0, F(0)), false);
            for (var i = 1; i <= steps; i++)
            {
                var x = i / (double)steps;
                g.LineTo(P(x, F(x)));
            }
            g.EndFigure(false);
        }
        context.DrawGeometry(null, new Pen(Accent, 2), geometry);

        if (Input >= 0) context.DrawEllipse(Accent, null, P(Input, F(Input)), 5, 5);
    }
}
