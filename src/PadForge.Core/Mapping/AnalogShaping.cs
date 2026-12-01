using PadForge.Core.Profiles;

namespace PadForge.Core.Mapping;

/// <summary>Deadzones and response curves for sticks and triggers.</summary>
public static class AnalogShaping
{
    /// <summary>Rescales magnitude so [inner, 1 − outer] maps to [0, 1], then applies the curve.</summary>
    public static float ShapeMagnitude(float m, float inner, float outer, CurveSpec curve)
    {
        if (m <= inner) return 0f;
        var span = 1f - inner - outer;
        var t = span <= 0f ? 1f : Math.Min((m - inner) / span, 1f);
        return curve.Evaluate(t);
    }

    public static void ShapeStick(ref float x, ref float y, StickSettings s)
    {
        if (s.Shape == DeadzoneShape.Axial)
        {
            x = MathF.CopySign(ShapeMagnitude(MathF.Abs(x), s.Deadzone, s.OuterDeadzone, s.Curve), x);
            y = MathF.CopySign(ShapeMagnitude(MathF.Abs(y), s.Deadzone, s.OuterDeadzone, s.Curve), y);
        }
        else
        {
            var m = MathF.Sqrt(x * x + y * y);
            if (m <= s.Deadzone)
            {
                x = 0f;
                y = 0f;
            }
            else
            {
                var scale = ShapeMagnitude(Math.Min(m, 1f), s.Deadzone, s.OuterDeadzone, s.Curve) / m;
                x = Math.Clamp(x * scale, -1f, 1f);
                y = Math.Clamp(y * scale, -1f, 1f);
            }
        }

        if (s.InvertX) x = -x;
        if (s.InvertY) y = -y;
    }

    public static float ShapeTrigger(float v, TriggerSettings s) =>
        ShapeMagnitude(Math.Clamp(v, 0f, 1f), s.Deadzone, 0f, s.Curve);
}
