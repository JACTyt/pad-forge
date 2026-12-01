namespace PadForge.Core.Mapping;

/// <summary>
/// Pure, allocation-free transform <c>PadState × Profile → PadState</c>.
/// <list type="number">
/// <item>Shape sticks and triggers (deadzone, curve, inversion).</item>
/// <item>Unmapped controls pass through unchanged.</item>
/// <item>Each rule consumes its <c>from</c> control and writes into <c>to</c>; multiple writers merge
/// (buttons OR, analog — largest magnitude wins).</item>
/// <item>While a layer's <c>hold</c> control is active, its rules override base rules with the same <c>from</c>.
/// Hold controls are never forwarded.</item>
/// </list>
/// </summary>
public static class MappingEngine
{
    public static PadState Apply(in PadState input, CompiledProfile profile)
    {
        var p = profile.Profile;

        var src = input;
        AnalogShaping.ShapeStick(ref src.Axes[(int)PadAxis.LeftX], ref src.Axes[(int)PadAxis.LeftY], p.Sticks.Left);
        AnalogShaping.ShapeStick(ref src.Axes[(int)PadAxis.RightX], ref src.Axes[(int)PadAxis.RightY], p.Sticks.Right);
        src.LeftTrigger = AnalogShaping.ShapeTrigger(src.LeftTrigger, p.Triggers.Left);
        src.RightTrigger = AnalogShaping.ShapeTrigger(src.RightTrigger, p.Triggers.Right);

        CompiledLayer? active = null;
        foreach (var layer in profile.Layers)
        {
            if (layer.Hold.Read(src) >= CompiledProfile.LayerHoldThreshold)
            {
                active = layer;
                break;
            }
        }

        var dst = src;

        // Pass 1: consume sources, so swaps (a→b, b→a) work.
        foreach (var layer in profile.Layers) layer.Hold.Clear(ref dst);
        if (active is not null)
        {
            foreach (var r in active.Rules) r.From.Clear(ref dst);
        }
        foreach (var r in profile.Rules)
        {
            if (!IsOverridden(r, active)) r.From.Clear(ref dst);
        }

        // Pass 2: write targets from the shaped source state.
        if (active is not null)
        {
            foreach (var r in active.Rules) Write(r, src, ref dst);
        }
        foreach (var r in profile.Rules)
        {
            if (!IsOverridden(r, active)) Write(r, src, ref dst);
        }

        return dst;
    }

    private static bool IsOverridden(in CompiledRule rule, CompiledLayer? active)
    {
        if (active is null) return false;
        foreach (var r in active.Rules)
        {
            if (r.From == rule.From) return true;
        }
        return false;
    }

    private static void Write(in CompiledRule rule, in PadState src, ref PadState dst)
    {
        var to = rule.To;
        if (to.Kind is ControlKind.None or ControlKind.Macro) return;

        var v = rule.From.Read(src);
        var magnitude = MathF.Abs(v);

        if (to.Kind == ControlKind.Button)
        {
            if (magnitude >= (rule.Threshold ?? CompiledProfile.DefaultButtonThreshold))
                dst.Set(to.Index, true);
            return;
        }

        if (rule.Threshold is { } t && magnitude < t)
        {
            v = 0f;
            magnitude = 0f;
        }

        if (to.IsSigned)
        {
            // Signed target keeps the source sign; unsigned sources drive the positive direction.
            if (rule.Invert) v = -v;
            ref var axis = ref dst.Axes[to.Index];
            if (MathF.Abs(v) > MathF.Abs(axis)) axis = Math.Clamp(v, -1f, 1f);
            return;
        }

        // Unsigned target (half-axis or trigger) takes the magnitude.
        if (rule.Invert) magnitude = 1f - magnitude;
        magnitude = Math.Clamp(magnitude, 0f, 1f);

        if (to.Kind == ControlKind.Trigger)
        {
            if (to.Index == 0) dst.LeftTrigger = Math.Max(dst.LeftTrigger, magnitude);
            else dst.RightTrigger = Math.Max(dst.RightTrigger, magnitude);
            return;
        }

        var signed = to.Half == AxisHalf.Negative ? -magnitude : magnitude;
        ref var half = ref dst.Axes[to.Index];
        if (MathF.Abs(signed) > MathF.Abs(half)) half = signed;
    }
}
