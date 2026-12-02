using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PadForge.App.Controls;

/// <summary>
/// Stick position in a circle: X right, Y up, both −1..1. Leaves a short fading trail so quick flicks
/// stay visible, and prints the coordinates underneath.
/// </summary>
public sealed class StickView : Control
{
    private const int TrailLength = 18;

    public static readonly StyledProperty<double> XProperty = AvaloniaProperty.Register<StickView, double>(nameof(X));
    public static readonly StyledProperty<double> YProperty = AvaloniaProperty.Register<StickView, double>(nameof(Y));
    public static readonly StyledProperty<IBrush?> AccentProperty =
        AvaloniaProperty.Register<StickView, IBrush?>(nameof(Accent), Brushes.DodgerBlue);
    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<StickView, IBrush?>(nameof(Stroke), Brushes.Gray);
    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<StickView, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<StickView, string?>(nameof(Label));

    private static readonly TimeSpan TrailLife = TimeSpan.FromMilliseconds(400);
    private readonly Queue<(Point P, long T)> _trail = new();

    static StickView()
    {
        AffectsRender<StickView>(XProperty, YProperty, AccentProperty, StrokeProperty, FillProperty, LabelProperty);
    }

    public double X { get => GetValue(XProperty); set => SetValue(XProperty, value); }
    public double Y { get => GetValue(YProperty); set => SetValue(YProperty, value); }
    public IBrush? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public string? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != XProperty && change.Property != YProperty) return;
        _trail.Enqueue((new Point(Math.Clamp(X, -1, 1), Math.Clamp(Y, -1, 1)), Environment.TickCount64));
        while (_trail.Count > TrailLength) _trail.Dequeue();
    }

    public override void Render(DrawingContext context)
    {
        const double textBand = 18;
        var size = Math.Min(Bounds.Width, Bounds.Height - textBand);
        if (size <= 16) return;
        var r = size / 2 - 3;
        var c = new Point(Bounds.Width / 2, size / 2);
        var accentColor = (Accent as ISolidColorBrush)?.Color ?? Colors.DodgerBlue;

        context.DrawEllipse(Fill, new Pen(Stroke, 1), c, r, r);
        context.DrawEllipse(null, new Pen(Stroke, 0.5, new DashStyle([2, 3], 0)), c, r / 2, r / 2);
        context.DrawLine(new Pen(Stroke, 0.5), new Point(c.X - r, c.Y), new Point(c.X + r, c.Y));
        context.DrawLine(new Pen(Stroke, 0.5), new Point(c.X, c.Y - r), new Point(c.X, c.Y + r));

        Point ToScreen(Point v) => new(c.X + v.X * r, c.Y - v.Y * r);

        // Trail of recent positions, fading with age; keeps redrawing until it has faded out.
        var now = Environment.TickCount64;
        while (_trail.Count > 0 && now - _trail.Peek().T > TrailLife.TotalMilliseconds) _trail.Dequeue();
        Point? prev = null;
        foreach (var (v, t) in _trail)
        {
            var s = ToScreen(v);
            if (prev is { } pp)
            {
                var a = 1 - (now - t) / TrailLife.TotalMilliseconds;
                context.DrawLine(new Pen(new SolidColorBrush(accentColor, a * 0.6), 1 + a * 3, lineCap: PenLineCap.Round), pp, s);
            }
            prev = s;
        }
        if (_trail.Count > 1) TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ => InvalidateVisual());

        var dot = ToScreen(new Point(Math.Clamp(X, -1, 1), Math.Clamp(Y, -1, 1)));
        var mag = Math.Min(1, Math.Sqrt(X * X + Y * Y));
        if (mag > 0.02) context.DrawLine(new Pen(new SolidColorBrush(accentColor, 0.5), 1.5), c, dot);
        context.DrawEllipse(new SolidColorBrush(accentColor, 0.18 + 0.2 * mag), null, dot, 13, 13);
        context.DrawEllipse(Accent, null, dot, 6.5, 6.5);

        var text = string.Create(CultureInfo.InvariantCulture,
            $"{Label}{(Label is null ? "" : "  ")}{X:+0.00;-0.00;0.00}  {Y:+0.00;-0.00;0.00}");
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default), 11, Stroke) { TextAlignment = TextAlignment.Left };
        context.DrawText(ft, new Point(c.X - ft.Width / 2, size + 4));
    }
}
