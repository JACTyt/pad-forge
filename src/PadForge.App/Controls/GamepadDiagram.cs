using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PadForge.App.Services;
using PadForge.Core;
using PadForge.Core.Profiles;

namespace PadForge.App.Controls;

/// <summary>
/// Hand-drawn vector illustration of the emulated gamepad — Xbox-style, DualShock 4 or DualSense
/// (own artwork, no logos). Laid out on the 540×300 grid of <see cref="PadLayout"/>; the editor puts
/// transparent click targets exactly over the drawn buttons.
/// </summary>
public sealed class GamepadDiagram : Control
{
    public static readonly StyledProperty<VirtualPadKind> KindProperty =
        AvaloniaProperty.Register<GamepadDiagram, VirtualPadKind>(nameof(Kind));

    // Live state (optional): pressed buttons glow, stick caps move, triggers fill.
    public static readonly StyledProperty<uint> ButtonsProperty = AvaloniaProperty.Register<GamepadDiagram, uint>(nameof(Buttons));
    public static readonly StyledProperty<double> LeftXProperty = AvaloniaProperty.Register<GamepadDiagram, double>(nameof(LeftX));
    public static readonly StyledProperty<double> LeftYProperty = AvaloniaProperty.Register<GamepadDiagram, double>(nameof(LeftY));
    public static readonly StyledProperty<double> RightXProperty = AvaloniaProperty.Register<GamepadDiagram, double>(nameof(RightX));
    public static readonly StyledProperty<double> RightYProperty = AvaloniaProperty.Register<GamepadDiagram, double>(nameof(RightY));
    public static readonly StyledProperty<double> LeftTriggerProperty = AvaloniaProperty.Register<GamepadDiagram, double>(nameof(LeftTrigger));
    public static readonly StyledProperty<double> RightTriggerProperty = AvaloniaProperty.Register<GamepadDiagram, double>(nameof(RightTrigger));

    private static readonly Color Glow = Color.Parse("#2BD47D");

    static GamepadDiagram()
    {
        AffectsRender<GamepadDiagram>(KindProperty, ButtonsProperty, LeftXProperty, LeftYProperty, RightXProperty,
            RightYProperty, LeftTriggerProperty, RightTriggerProperty);
    }

    public VirtualPadKind Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public uint Buttons { get => GetValue(ButtonsProperty); set => SetValue(ButtonsProperty, value); }
    public double LeftX { get => GetValue(LeftXProperty); set => SetValue(LeftXProperty, value); }
    public double LeftY { get => GetValue(LeftYProperty); set => SetValue(LeftYProperty, value); }
    public double RightX { get => GetValue(RightXProperty); set => SetValue(RightXProperty, value); }
    public double RightY { get => GetValue(RightYProperty); set => SetValue(RightYProperty, value); }
    public double LeftTrigger { get => GetValue(LeftTriggerProperty); set => SetValue(LeftTriggerProperty, value); }
    public double RightTrigger { get => GetValue(RightTriggerProperty); set => SetValue(RightTriggerProperty, value); }

    private bool Pressed(PadButton b) => (Buttons & (1u << (int)b)) != 0;

    private static void DrawGlow(DrawingContext ctx, Point c, double r) =>
        ctx.DrawEllipse(new SolidColorBrush(Glow, 0.45), new Pen(new SolidColorBrush(Glow), 2), c, r, r);

    private sealed record Palette(
        Color BodyTop, Color BodyBottom, Color Edge, Color Plate, Color Part, Color PartHi, Color Ink, Color Glyph);

    private static readonly Palette Xbox = new(
        Color.Parse("#3A3D44"), Color.Parse("#1C1E22"), Color.Parse("#0E0F11"), Color.Parse("#2A2C31"),
        Color.Parse("#1F2125"), Color.Parse("#4A4E57"), Color.Parse("#D8DADF"), Color.Parse("#9AA0AA"));

    private static readonly Palette Ds4 = new(
        Color.Parse("#373B44"), Color.Parse("#181B20"), Color.Parse("#0C0D10"), Color.Parse("#262A31"),
        Color.Parse("#1B1E23"), Color.Parse("#4B505B"), Color.Parse("#D5D8DE"), Color.Parse("#9AA0AA"));

    private static readonly Palette Switch2 = new(
        Color.Parse("#33363C"), Color.Parse("#141619"), Color.Parse("#0A0B0D"), Color.Parse("#25282D"),
        Color.Parse("#1B1D21"), Color.Parse("#4A4E56"), Color.Parse("#E2E4E8"), Color.Parse("#C3C7CE"));

    private static readonly Palette DualSense = new(
        Color.Parse("#FAFBFC"), Color.Parse("#D5D9E0"), Color.Parse("#9CA3AF"), Color.Parse("#1C1F24"),
        Color.Parse("#25282E"), Color.Parse("#5A606B"), Color.Parse("#E8EAEE"), Color.Parse("#B8BEC8"));

    private static readonly Geometry XboxBody = Geometry.Parse(
        "M 150,58 C 205,46 335,46 390,58 C 456,62 496,96 512,152 C 528,212 530,282 494,298 " +
        "C 466,310 440,292 420,274 C 404,282 388,290 362,290 L 178,290 C 152,290 136,282 120,274 " +
        "C 100,292 74,310 46,298 C 10,282 12,212 28,152 C 44,96 84,62 150,58 Z");

    private static readonly Geometry SonyBody = Geometry.Parse(
        "M 112,66 L 428,66 C 470,66 496,90 508,132 C 524,190 540,268 512,292 C 486,314 448,300 428,276 " +
        "C 414,262 400,268 380,272 L 160,272 C 140,268 126,262 112,276 C 92,300 54,314 28,292 " +
        "C 0,268 16,190 32,132 C 44,90 70,66 112,66 Z");

    private static readonly Geometry DualSensePlate = Geometry.Parse(
        "M 182,140 C 230,150 310,150 358,140 L 392,250 C 360,262 180,262 148,250 Z");

    public override void Render(DrawingContext context)
    {
        var sx = Bounds.Width / PadLayout.Width;
        var sy = Bounds.Height / PadLayout.Height;
        using var _ = context.PushTransform(Matrix.CreateScale(sx, sy));

        var sony = PadLayout.IsSony(Kind);
        var p = Kind switch
        {
            VirtualPadKind.DualSense => DualSense,
            VirtualPadKind.DualShock4 => Ds4,
            VirtualPadKind.Switch2Pro => Switch2,
            _ => Xbox,
        };

        DrawShoulders(context, p, sony);
        DrawBody(context, p, sony);

        if (sony) DrawTouchpad(context, p);
        DrawCenterButtons(context, p, sony);
        DrawStick(context, p, Center(PadButton.LeftStick), LeftX, LeftY, Pressed(PadButton.LeftStick));
        DrawStick(context, p, Center(PadButton.RightStick), RightX, RightY, Pressed(PadButton.RightStick));
        DrawDpad(context, p);
        DrawFaceButtons(context, p, sony);
        if (PadLayout.IsNintendo(Kind)) DrawPaddles(context, p);

        foreach (var b in new[] { PadButton.Back, PadButton.Start, PadButton.Guide, PadButton.Misc, PadButton.Touchpad, PadButton.Paddle1, PadButton.Paddle2 })
        {
            if (!Pressed(b)) continue;
            if (b == PadButton.Touchpad && !sony) continue;
            if (b is PadButton.Paddle1 or PadButton.Paddle2 && !PadLayout.IsNintendo(Kind)) continue;
            DrawGlow(context, Center(b), b == PadButton.Touchpad ? 22 : 13);
        }
        foreach (var b in new[] { PadButton.DpadUp, PadButton.DpadDown, PadButton.DpadLeft, PadButton.DpadRight,
                     PadButton.North, PadButton.South, PadButton.East, PadButton.West })
        {
            if (Pressed(b)) DrawGlow(context, Center(b), 19);
        }
    }

    private Point Center(PadButton b) => CenterOf(ControlRef.Button(b));

    private Point CenterOf(ControlRef c)
    {
        var (_, x, y) = PadLayout.Describe(Kind, c);
        return new Point(x + PadLayout.ChipWidth / 2, y + PadLayout.ChipHeight / 2);
    }

    private static IBrush Vertical(Color top, Color bottom) => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(top, 0), new GradientStop(bottom, 1) },
    };

    private static IBrush Radial(Color center, Color edge) => new RadialGradientBrush
    {
        GradientOrigin = new RelativePoint(0.35, 0.3, RelativeUnit.Relative),
        GradientStops = { new GradientStop(center, 0), new GradientStop(edge, 1) },
    };

    private static void Text(DrawingContext ctx, string text, Point center, double size, Color color, bool bold = true)
    {
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal),
            size, new SolidColorBrush(color));
        ctx.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }

    private void DrawShoulders(DrawingContext ctx, Palette p, bool sony)
    {
        var edge = new Pen(new SolidColorBrush(p.Edge), 1.2);
        foreach (var (trigger, bumper) in new[] { (PadTrigger.Left, PadButton.LeftShoulder), (PadTrigger.Right, PadButton.RightShoulder) })
        {
            var tl = PadLayout.Describe(Kind, ControlRef.Trigger(trigger)).Label;
            var bl = PadLayout.Describe(Kind, ControlRef.Button(bumper)).Label;
            var tc = CenterOf(ControlRef.Trigger(trigger));
            var tRect = new Rect(tc.X - 46, tc.Y - 16, 92, 38);
            ctx.DrawRectangle(Vertical(p.PartHi, p.Part), edge, new RoundedRect(tRect, 14, 14, 6, 6));
            var amount = Math.Clamp(trigger == PadTrigger.Left ? LeftTrigger : RightTrigger, 0, 1);
            if (amount > 0.02)
            {
                var h = tRect.Height * amount;
                ctx.DrawRectangle(new SolidColorBrush(Glow, 0.5), null,
                    new RoundedRect(new Rect(tRect.X, tRect.Bottom - h, tRect.Width, h), 6));
            }
            Text(ctx, tl, tc, 13, p.Glyph);

            var bc = Center(bumper);
            var bRect = new RoundedRect(new Rect(bc.X - 58, bc.Y - 13, 116, 26), 12);
            ctx.DrawRectangle(Vertical(p.PartHi, p.Part), edge, bRect);
            if (Pressed(bumper)) ctx.DrawRectangle(new SolidColorBrush(Glow, 0.5), new Pen(new SolidColorBrush(Glow), 2), bRect);
            Text(ctx, bl, bc, 12, p.Glyph);
        }
    }

    private void DrawBody(DrawingContext ctx, Palette p, bool sony)
    {
        var body = sony ? SonyBody : XboxBody;
        // Soft drop shadow
        using (ctx.PushTransform(Matrix.CreateTranslation(0, 5)))
            ctx.DrawGeometry(new SolidColorBrush(Colors.Black, 0.18), null, body);
        ctx.DrawGeometry(Vertical(p.BodyTop, p.BodyBottom), new Pen(new SolidColorBrush(p.Edge), 1.5), body);

        // Top highlight for a moulded-plastic look
        using (ctx.PushClip(new Rect(0, 0, PadLayout.Width, 130)))
            ctx.DrawGeometry(new SolidColorBrush(Colors.White, 0.06), null, body);

        if (Kind == VirtualPadKind.DualSense)
            ctx.DrawGeometry(Vertical(Color.Parse("#2A2E35"), p.Plate), null, DualSensePlate);
    }

    private static void DrawTouchpadLight(DrawingContext ctx, Rect pad, bool dualSense)
    {
        var glow = new Pen(new SolidColorBrush(Color.Parse("#3B82F6"), 0.9), 4, lineCap: PenLineCap.Round);
        if (dualSense)
        {
            ctx.DrawLine(glow, new Point(pad.Left - 7, pad.Top + 12), new Point(pad.Left - 2, pad.Bottom - 6));
            ctx.DrawLine(glow, new Point(pad.Right + 7, pad.Top + 12), new Point(pad.Right + 2, pad.Bottom - 6));
        }
        else
        {
            ctx.DrawLine(glow, new Point(pad.Left + 14, pad.Top - 5), new Point(pad.Right - 14, pad.Top - 5));
        }
    }

    private void DrawTouchpad(DrawingContext ctx, Palette p)
    {
        var c = Center(PadButton.Touchpad);
        var pad = new Rect(c.X - 74, 66, 148, 76);
        var dualSense = Kind == VirtualPadKind.DualSense;
        var fill = dualSense ? Vertical(Color.Parse("#FFFFFF"), Color.Parse("#E3E6EB")) : Vertical(Color.Parse("#2E323A"), Color.Parse("#1D2025"));
        ctx.DrawRectangle(fill, new Pen(new SolidColorBrush(p.Edge), 1.2), new RoundedRect(pad, 4, 4, 14, 14));
        DrawTouchpadLight(ctx, pad, dualSense);

        if (!dualSense)
        {
            // DS4 speaker grille
            var dot = new SolidColorBrush(Color.Parse("#0D0F12"));
            for (var i = -3; i <= 3; i++)
                for (var j = 0; j < 2; j++)
                    ctx.DrawEllipse(dot, null, new Point(c.X + i * 6, 196 + j * 6), 1.4, 1.4);
        }
    }

    private void DrawCenterButtons(DrawingContext ctx, Palette p, bool sony)
    {
        var edge = new Pen(new SolidColorBrush(p.Edge), 1);
        void Pill(PadButton b, double w, double h, string? glyph)
        {
            var c = Center(b);
            ctx.DrawRectangle(Vertical(p.PartHi, p.Part), edge, new RoundedRect(new Rect(c.X - w / 2, c.Y - h / 2, w, h), h / 2));
            if (glyph is not null) Text(ctx, glyph, c, 10, p.Glyph);
        }

        if (sony)
        {
            Pill(PadButton.Back, 14, 26, null);
            Pill(PadButton.Start, 14, 26, null);
            var ps = Center(PadButton.Guide);
            ctx.DrawEllipse(Radial(p.PartHi, p.Part), edge, ps, 13, 13);
            Text(ctx, "PS", ps, 9, p.Glyph);
            if (Kind == VirtualPadKind.DualSense) Pill(PadButton.Misc, 26, 9, null);
        }
        else if (PadLayout.IsNintendo(Kind))
        {
            Pill(PadButton.Back, 22, 22, "−");
            Pill(PadButton.Start, 22, 22, "+");
            var cap = Center(PadButton.Misc);
            ctx.DrawRectangle(Vertical(p.PartHi, p.Part), edge, new RoundedRect(new Rect(cap.X - 9, cap.Y - 9, 18, 18), 4));
            ctx.DrawEllipse(null, new Pen(new SolidColorBrush(p.Glyph), 1.2), cap, 4, 4);
            var home = Center(PadButton.Guide);
            ctx.DrawEllipse(Radial(p.PartHi, p.Part), new Pen(new SolidColorBrush(p.Edge), 1.2), home, 15, 15);
            Text(ctx, "⌂", home, 15, p.Glyph);
        }
        else
        {
            Pill(PadButton.Back, 22, 22, "⧉");
            Pill(PadButton.Start, 22, 22, "≡");
            Pill(PadButton.Misc, 22, 14, null);
            var g = Center(PadButton.Guide);
            ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#6EE7B7"), 0.25), null, g, 25, 25);
            ctx.DrawEllipse(Radial(Color.Parse("#F5F6F8"), Color.Parse("#C9CDD4")), new Pen(new SolidColorBrush(p.Edge), 1.2), g, 19, 19);
        }
    }

    private static void DrawStick(DrawingContext ctx, Palette p, Point well, double x, double y, bool clicked)
    {
        ctx.DrawEllipse(new SolidColorBrush(Colors.Black, 0.35), null, well, 38, 38);
        var c = new Point(well.X + Math.Clamp(x, -1, 1) * 10, well.Y - Math.Clamp(y, -1, 1) * 10);
        if (clicked || Math.Abs(x) > 0.15 || Math.Abs(y) > 0.15)
            ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Glow, clicked ? 1 : 0.6), 2.5), well, 37, 37);
        ctx.DrawEllipse(Radial(p.PartHi, p.Part), new Pen(new SolidColorBrush(p.Edge), 1.2), c, 29, 29);
        ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Colors.White, 0.08), 3), c, 21, 21);
        if (clicked) DrawGlow(ctx, c, 12);
    }

    private void DrawDpad(DrawingContext ctx, Palette p)
    {
        var up = Center(PadButton.DpadUp);
        var down = Center(PadButton.DpadDown);
        var left = Center(PadButton.DpadLeft);
        var right = Center(PadButton.DpadRight);
        var c = new Point(up.X, (up.Y + down.Y) / 2);
        const double w = 30;

        ctx.DrawEllipse(new SolidColorBrush(Colors.Black, 0.25), null, c, (right.X - left.X) / 2 + 18, (down.Y - up.Y) / 2 + 18);
        var fill = Vertical(p.PartHi, p.Part);
        var edge = new Pen(new SolidColorBrush(p.Edge), 1.2);
        ctx.DrawRectangle(fill, edge, new RoundedRect(new Rect(c.X - w / 2, up.Y - 14, w, down.Y - up.Y + 28), 6));
        ctx.DrawRectangle(fill, edge, new RoundedRect(new Rect(left.X - 14, c.Y - w / 2, right.X - left.X + 28, w), 6));
        ctx.DrawRectangle(fill, null, new Rect(c.X - w / 2 + 1, c.Y - w / 2 + 1, w - 2, w - 2));

        var arrow = new SolidColorBrush(p.Glyph);
        foreach (var (pt, dx, dy) in new[] { (up, 0, -1), (down, 0, 1), (left, -1, 0), (right, 1, 0) })
        {
            var tip = new Point(pt.X + dx * 6, pt.Y + dy * 6);
            var g = new StreamGeometry();
            using (var s = g.Open())
            {
                s.BeginFigure(tip, true);
                s.LineTo(new Point(pt.X - dy * 5 - dx * 2, pt.Y - dx * 5 - dy * 2));
                s.LineTo(new Point(pt.X + dy * 5 - dx * 2, pt.Y + dx * 5 - dy * 2));
                s.EndFigure(true);
            }
            ctx.DrawGeometry(arrow, null, g);
        }
    }

    private void DrawFaceButtons(DrawingContext ctx, Palette p, bool sony)
    {
        var north = Center(PadButton.North);
        var south = Center(PadButton.South);
        ctx.DrawEllipse(new SolidColorBrush(Colors.Black, 0.22), null, new Point(north.X, (north.Y + south.Y) / 2), 82, 76);

        var edge = new Pen(new SolidColorBrush(p.Edge), 1.2);
        var disc = Kind == VirtualPadKind.DualSense ? Radial(Color.Parse("#3A3F47"), Color.Parse("#1D2025")) : Radial(p.PartHi, p.Part);

        foreach (var b in new[] { PadButton.North, PadButton.West, PadButton.East, PadButton.South })
        {
            var c = Center(b);
            ctx.DrawEllipse(disc, edge, c, 19, 19);
            if (sony) DrawSonySymbol(ctx, b, c, Kind == VirtualPadKind.DualSense);
            else if (PadLayout.IsNintendo(Kind)) Text(ctx, PadLayout.Describe(Kind, ControlRef.Button(b)).Label, c, 16, p.Ink);
            else
            {
                var (letter, color) = b switch
                {
                    PadButton.South => ("A", "#5DC21E"),
                    PadButton.East => ("B", "#E5484D"),
                    PadButton.West => ("X", "#3B82F6"),
                    _ => ("Y", "#F5B800"),
                };
                Text(ctx, letter, c, 17, Color.Parse(color));
            }
        }
    }

    /// <summary>GL/GR back buttons, drawn as small tabs at the bottom of the grips.</summary>
    private void DrawPaddles(DrawingContext ctx, Palette p)
    {
        var edge = new Pen(new SolidColorBrush(p.Edge), 1);
        foreach (var b in new[] { PadButton.Paddle1, PadButton.Paddle2 })
        {
            var c = Center(b);
            ctx.DrawRectangle(Vertical(p.PartHi, p.Part), edge, new RoundedRect(new Rect(c.X - 17, c.Y - 9, 34, 18), 9));
            Text(ctx, PadLayout.Describe(Kind, ControlRef.Button(b)).Label, c, 9, p.Glyph);
        }
    }

    private static void DrawSonySymbol(DrawingContext ctx, PadButton b, Point c, bool mono)
    {
        Color Pick(string color) => mono ? Color.Parse("#C9CED6") : Color.Parse(color);
        switch (b)
        {
            case PadButton.North:
            {
                var pen = new Pen(new SolidColorBrush(Pick("#3FBFA0")), 2.2, lineJoin: PenLineJoin.Round);
                var g = new StreamGeometry();
                using (var s = g.Open())
                {
                    s.BeginFigure(new Point(c.X, c.Y - 8), false);
                    s.LineTo(new Point(c.X + 8.5, c.Y + 6));
                    s.LineTo(new Point(c.X - 8.5, c.Y + 6));
                    s.EndFigure(true);
                }
                ctx.DrawGeometry(null, pen, g);
                break;
            }
            case PadButton.East:
                ctx.DrawEllipse(null, new Pen(new SolidColorBrush(Pick("#E35D6A")), 2.2), c, 8, 8);
                break;
            case PadButton.South:
            {
                var pen = new Pen(new SolidColorBrush(Pick("#7FA6E8")), 2.2, lineCap: PenLineCap.Round);
                ctx.DrawLine(pen, new Point(c.X - 7, c.Y - 7), new Point(c.X + 7, c.Y + 7));
                ctx.DrawLine(pen, new Point(c.X + 7, c.Y - 7), new Point(c.X - 7, c.Y + 7));
                break;
            }
            default:
                ctx.DrawRectangle(null, new Pen(new SolidColorBrush(Pick("#D68FC4")), 2.2), new Rect(c.X - 7, c.Y - 7, 14, 14));
                break;
        }
    }
}
