namespace PadForge.Core.Tests;

public class ControlRefTests
{
    [Theory]
    [InlineData("a", ControlKind.Button, (int)PadButton.South, AxisHalf.Full)]
    [InlineData("Cross", ControlKind.Button, (int)PadButton.South, AxisHalf.Full)]
    [InlineData("touchpad", ControlKind.Button, (int)PadButton.Touchpad, AxisHalf.Full)]
    [InlineData("button25", ControlKind.Button, 25, AxisHalf.Full)]
    [InlineData("lx", ControlKind.Axis, (int)PadAxis.LeftX, AxisHalf.Full)]
    [InlineData("ry-", ControlKind.Axis, (int)PadAxis.RightY, AxisHalf.Negative)]
    [InlineData("aux1+", ControlKind.Axis, (int)PadAxis.Aux1, AxisHalf.Positive)]
    [InlineData("l2", ControlKind.Trigger, 0, AxisHalf.Full)]
    [InlineData("RT", ControlKind.Trigger, 1, AxisHalf.Full)]
    [InlineData("macro:quick_save", ControlKind.Macro, 0, AxisHalf.Full)]
    public void Parse_KnownNames(string name, ControlKind kind, int index, AxisHalf half)
    {
        Assert.Equal(new ControlRef(kind, (byte)index, half), ControlRef.Parse(name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("macro:")]
    [InlineData("button32")]
    [InlineData("lt+")]
    public void Parse_Unknown_Fails(string name)
    {
        Assert.False(ControlRef.TryParse(name, out _));
    }

    [Fact]
    public void UnipolarAxis_MapsToTriggerRange()
    {
        var s = new PadState();
        s.Set(PadAxis.Aux0, -1f);
        var profile = Mapping.CompiledProfile.Compile(new Profiles.Profile
        {
            Map = [new Profiles.MapRule { From = "aux0~", To = "lt" }],
        });

        Assert.Equal(0f, Mapping.MappingEngine.Apply(s, profile).LeftTrigger);
        s.Set(PadAxis.Aux0, 0f);
        Assert.Equal(0.5f, Mapping.MappingEngine.Apply(s, profile).LeftTrigger, 4);
        Assert.Equal(new ControlRef(ControlKind.Axis, (byte)PadAxis.Aux0, AxisHalf.Unipolar), ControlRef.Parse("aux0~"));
    }

    [Fact]
    public void HalfAxis_ReadsDirectionalMagnitude()
    {
        var s = new PadState();
        s.Set(PadAxis.LeftY, -0.4f);

        Assert.Equal(0f, ControlRef.Parse("ly+").Read(s));
        Assert.Equal(0.4f, ControlRef.Parse("ly-").Read(s), 4);
        Assert.Equal(-0.4f, ControlRef.Parse("ly").Read(s), 4);
    }
}
