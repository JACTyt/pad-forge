namespace PadForge.Core.Mapping;

/// <summary>Learn mode: finds which physical control the user moved since <c>baseline</c>.</summary>
public static class LearnDetector
{
    private const float PressThreshold = 0.6f;
    private const float RestThreshold = 0.3f;

    /// <summary>
    /// Returns the source to bind to <paramref name="target"/>, or null if nothing moved enough.
    /// Priority: buttons, triggers, axes. For a full-axis target a full axis is returned;
    /// otherwise a half axis in the moved direction, or a unipolar axis for DirectInput triggers resting at −1.
    /// </summary>
    public static ControlRef? Detect(in PadState baseline, in PadState current, ControlRef target)
    {
        var newlyPressed = current.Buttons & ~baseline.Buttons;
        if (newlyPressed != 0)
            return new ControlRef(ControlKind.Button, (byte)System.Numerics.BitOperations.TrailingZeroCount(newlyPressed));

        if (current.LeftTrigger >= PressThreshold && baseline.LeftTrigger < RestThreshold)
            return ControlRef.Trigger(PadTrigger.Left);
        if (current.RightTrigger >= PressThreshold && baseline.RightTrigger < RestThreshold)
            return ControlRef.Trigger(PadTrigger.Right);

        var best = -1;
        var bestDelta = 0f;
        for (var i = 0; i < PadState.AxisCount; i++)
        {
            var delta = current.Axes[i] - baseline.Axes[i];
            if (MathF.Abs(delta) >= PressThreshold && MathF.Abs(delta) > MathF.Abs(bestDelta))
            {
                best = i;
                bestDelta = delta;
            }
        }
        if (best < 0) return null;

        if (target.IsSigned) return new ControlRef(ControlKind.Axis, (byte)best);
        if (baseline.Axes[best] <= -1f + RestThreshold && bestDelta > 0)
            return new ControlRef(ControlKind.Axis, (byte)best, AxisHalf.Unipolar);
        return new ControlRef(ControlKind.Axis, (byte)best, bestDelta > 0 ? AxisHalf.Positive : AxisHalf.Negative);
    }
}
