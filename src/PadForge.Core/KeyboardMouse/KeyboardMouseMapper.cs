namespace PadForge.Core.KeyboardMouse;

/// <summary>Converts key/mouse-button states and smoothed mouse motion into a <see cref="PadState"/>. Allocation-free.</summary>
public sealed class KeyboardMouseMapper
{
    private readonly (int Code, ControlRef Target)[] _bindings;

    public KeyboardMouseMapper(KeyboardMouseLayout layout)
    {
        Layout = layout;
        _bindings = layout.Bindings
            .Select(b => (Ok: InputKeys.TryGetCode(b.Key, out var code) & ControlRef.TryParse(b.To, out var to), code, to))
            .Where(x => x.Ok && x.to.Kind is ControlKind.Button or ControlKind.Axis or ControlKind.Trigger)
            .Select(x => (x.code, x.to))
            .ToArray();
        ToggleCode = InputKeys.TryGetCode(layout.ToggleKey, out var t) ? t : null;
        Codes = _bindings.Select(b => b.Code).Distinct().ToArray();
    }

    public KeyboardMouseLayout Layout { get; }
    public int? ToggleCode { get; }

    /// <summary>Distinct key codes the layout reads.</summary>
    public int[] Codes { get; }

    public PadState Map(Func<int, bool> isDown, float mouseX, float mouseY)
    {
        var s = new PadState();
        Span<float> positive = stackalloc float[PadState.AxisCount];
        Span<float> negative = stackalloc float[PadState.AxisCount];

        foreach (var (code, to) in _bindings)
        {
            if (!isDown(code)) continue;
            switch (to.Kind)
            {
                case ControlKind.Button:
                    s.Set(to.Index, true);
                    break;
                case ControlKind.Trigger:
                    s.Set((PadTrigger)to.Index, 1f);
                    break;
                case ControlKind.Axis when to.Half == AxisHalf.Negative:
                    negative[to.Index] = 1f;
                    break;
                default:
                    positive[to.Index] = 1f;
                    break;
            }
        }

        for (var i = 0; i < PadState.AxisCount; i++) s.Axes[i] = positive[i] - negative[i];

        if (Layout.Mouse.Stick != MouseStick.None)
        {
            var (ax, ay) = Layout.Mouse.Stick == MouseStick.Left ? (PadAxis.LeftX, PadAxis.LeftY) : (PadAxis.RightX, PadAxis.RightY);
            if (MathF.Abs(mouseX) > MathF.Abs(s.Get(ax))) s.Set(ax, mouseX);
            if (MathF.Abs(mouseY) > MathF.Abs(s.Get(ay))) s.Set(ay, mouseY);
        }
        return s;
    }
}

/// <summary>Turns raw mouse counts into a stable stick deflection: rate → exponential smoothing → curve → anti-deadzone.</summary>
public sealed class MouseStickFilter(MouseStickSettings settings)
{
    /// <summary>Counts per millisecond that give full deflection at sensitivity 1.</summary>
    public const float FullScaleRate = 10f;

    private float _rateX;
    private float _rateY;

    public (float X, float Y) Update(int dx, int dy, double elapsedMs)
    {
        if (elapsedMs <= 0) elapsedMs = 1;
        var alpha = settings.SmoothingMs <= 0 ? 1f : 1f - MathF.Exp((float)(-elapsedMs / settings.SmoothingMs));
        _rateX += (float)(dx / elapsedMs - _rateX) * alpha;
        _rateY += (float)(dy / elapsedMs - _rateY) * alpha;

        var x = Shape(_rateX);
        var y = -Shape(_rateY); // mouse down = positive counts; stick up = positive
        if (settings.InvertY) y = -y;
        return (x, y);
    }

    private float Shape(float rate)
    {
        var v = MathF.Abs(rate) * settings.Sensitivity / FullScaleRate;
        if (v < 0.005f) return 0f;
        v = MathF.Pow(Math.Min(v, 1f), Math.Max(0.1f, settings.Exponent));
        var ad = Math.Clamp(settings.AntiDeadzone, 0f, 0.9f);
        return MathF.CopySign(ad + (1f - ad) * v, rate);
    }
}
