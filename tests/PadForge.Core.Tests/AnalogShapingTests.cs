using PadForge.Core.Mapping;
using PadForge.Core.Profiles;

namespace PadForge.Core.Tests;

public class AnalogShapingTests
{
    [Fact]
    public void Radial_InsideDeadzone_IsZero()
    {
        float x = 0.05f, y = 0.05f;
        AnalogShaping.ShapeStick(ref x, ref y, new StickSettings { Deadzone = 0.1f });
        Assert.Equal(0f, x);
        Assert.Equal(0f, y);
    }

    [Fact]
    public void Radial_RescalesAndPreservesDirection()
    {
        float x = 0.55f, y = 0f;
        AnalogShaping.ShapeStick(ref x, ref y, new StickSettings { Deadzone = 0.1f });
        Assert.Equal(0.5f, x, 4);
        Assert.Equal(0f, y);
    }

    [Fact]
    public void Radial_FullDeflection_StaysOne()
    {
        float x = 1f, y = 0f;
        AnalogShaping.ShapeStick(ref x, ref y, new StickSettings { Deadzone = 0.2f });
        Assert.Equal(1f, x, 4);
    }

    [Fact]
    public void Axial_KeepsSmallCrossAxisAtZero()
    {
        float x = 0.8f, y = 0.05f;
        AnalogShaping.ShapeStick(ref x, ref y, new StickSettings { Deadzone = 0.1f, Shape = DeadzoneShape.Axial });
        Assert.Equal(0f, y);
        Assert.True(x > 0.7f);
    }

    [Fact]
    public void OuterDeadzone_Saturates()
    {
        float x = -0.9f, y = 0f;
        AnalogShaping.ShapeStick(ref x, ref y, new StickSettings { Deadzone = 0f, OuterDeadzone = 0.1f });
        Assert.Equal(-1f, x, 4);
    }

    [Fact]
    public void Invert_FlipsAxes()
    {
        float x = 0.5f, y = 0.5f;
        AnalogShaping.ShapeStick(ref x, ref y, new StickSettings { Deadzone = 0f, InvertY = true });
        Assert.Equal(0.5f, x, 4);
        Assert.Equal(-0.5f, y, 4);
    }

    [Fact]
    public void ExponentCurve()
    {
        Assert.Equal(0.25f, CurveSpec.Exp(2f).Evaluate(0.5f), 4);
    }

    [Fact]
    public void PointsCurve_InterpolatesAndAddsEndpoints()
    {
        var curve = CurveSpec.FromPoints([(0.5f, 0.2f)]);
        Assert.Equal(0f, curve.Evaluate(0f));
        Assert.Equal(0.1f, curve.Evaluate(0.25f), 4);
        Assert.Equal(0.6f, curve.Evaluate(0.75f), 4);
        Assert.Equal(1f, curve.Evaluate(1f));
    }

    [Fact]
    public void Trigger_Deadzone()
    {
        var s = new TriggerSettings { Deadzone = 0.2f };
        Assert.Equal(0f, AnalogShaping.ShapeTrigger(0.1f, s));
        Assert.Equal(0.5f, AnalogShaping.ShapeTrigger(0.6f, s), 4);
    }
}
