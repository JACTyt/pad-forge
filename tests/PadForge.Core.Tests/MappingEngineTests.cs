using PadForge.Core.Mapping;
using PadForge.Core.Profiles;

namespace PadForge.Core.Tests;

public class MappingEngineTests
{
    private static CompiledProfile Compile(Action<Profile>? configure = null)
    {
        var p = new Profile();
        p.Sticks.Left.Deadzone = 0f;
        p.Sticks.Right.Deadzone = 0f;
        configure?.Invoke(p);
        return CompiledProfile.Compile(p);
    }

    [Fact]
    public void EmptyProfile_PassesEverythingThrough()
    {
        var input = new PadState();
        input.Set(PadButton.South, true);
        input.Set(PadButton.DpadLeft, true);
        input.Set(PadAxis.LeftX, 0.5f);
        input.Set(PadAxis.RightY, -0.25f);
        input.LeftTrigger = 0.7f;

        var output = MappingEngine.Apply(input, Compile());

        Assert.Equal(input.Buttons, output.Buttons);
        Assert.Equal(0.5f, output.Get(PadAxis.LeftX), 4);
        Assert.Equal(-0.25f, output.Get(PadAxis.RightY), 4);
        Assert.Equal(0.7f, output.LeftTrigger, 4);
    }

    [Fact]
    public void ButtonRemap_MovesPressAndConsumesSource()
    {
        var profile = Compile(p => p.Map.Add(new MapRule { From = "cross", To = "y" }));
        var input = new PadState();
        input.Set(PadButton.South, true);

        var output = MappingEngine.Apply(input, profile);

        Assert.False(output.IsPressed(PadButton.South));
        Assert.True(output.IsPressed(PadButton.North));
    }

    [Fact]
    public void Swap_TwoButtons()
    {
        var profile = Compile(p =>
        {
            p.Map.Add(new MapRule { From = "a", To = "b" });
            p.Map.Add(new MapRule { From = "b", To = "a" });
        });
        var input = new PadState();
        input.Set(PadButton.South, true);

        var output = MappingEngine.Apply(input, profile);

        Assert.False(output.IsPressed(PadButton.South));
        Assert.True(output.IsPressed(PadButton.East));
    }

    [Fact]
    public void ToNone_DisablesControl()
    {
        var profile = Compile(p => p.Map.Add(new MapRule { From = "back", To = "none" }));
        var input = new PadState();
        input.Set(PadButton.Back, true);

        Assert.Equal(0u, MappingEngine.Apply(input, profile).Buttons);
    }

    [Theory]
    [InlineData(0.49f, false)]
    [InlineData(0.5f, true)]
    [InlineData(0.9f, true)]
    public void TriggerToButton_UsesDefaultThreshold(float trigger, bool expected)
    {
        var profile = Compile(p => p.Map.Add(new MapRule { From = "lt", To = "lb" }));
        var input = new PadState { LeftTrigger = trigger };

        var output = MappingEngine.Apply(input, profile);

        Assert.Equal(expected, output.IsPressed(PadButton.LeftShoulder));
        Assert.Equal(0f, output.LeftTrigger);
    }

    [Fact]
    public void HalfAxisToButton_OnlyReactsToItsDirection()
    {
        var profile = Compile(p =>
        {
            p.Map.Add(new MapRule { From = "lx+", To = "dpad_right", Threshold = 0.3f });
            p.Map.Add(new MapRule { From = "lx-", To = "dpad_left", Threshold = 0.3f });
        });
        var input = new PadState();
        input.Set(PadAxis.LeftX, -0.8f);

        var output = MappingEngine.Apply(input, profile);

        Assert.True(output.IsPressed(PadButton.DpadLeft));
        Assert.False(output.IsPressed(PadButton.DpadRight));
        Assert.Equal(0f, output.Get(PadAxis.LeftX));
    }

    [Fact]
    public void ButtonToHalfAxis_DrivesAxisDirection()
    {
        var profile = Compile(p =>
        {
            p.Map.Add(new MapRule { From = "dpad_up", To = "ly+" });
            p.Map.Add(new MapRule { From = "dpad_down", To = "ly-" });
        });
        var input = new PadState();
        input.Set(PadButton.DpadDown, true);

        var output = MappingEngine.Apply(input, profile);

        Assert.Equal(-1f, output.Get(PadAxis.LeftY));
        Assert.False(output.IsPressed(PadButton.DpadDown));
    }

    [Fact]
    public void AxisToAxis_WithInvert()
    {
        var profile = Compile(p => p.Map.Add(new MapRule { From = "ry", To = "ry", Invert = true }));
        var input = new PadState();
        input.Set(PadAxis.RightY, 0.6f);

        Assert.Equal(-0.6f, MappingEngine.Apply(input, profile).Get(PadAxis.RightY), 4);
    }

    [Fact]
    public void AnalogThreshold_ZeroesSmallValues()
    {
        var profile = Compile(p => p.Map.Add(new MapRule { From = "l2", To = "lt", Threshold = 0.05f }));

        Assert.Equal(0f, MappingEngine.Apply(new PadState { LeftTrigger = 0.04f }, profile).LeftTrigger);
        Assert.Equal(0.5f, MappingEngine.Apply(new PadState { LeftTrigger = 0.5f }, profile).LeftTrigger, 4);
    }

    [Fact]
    public void MultipleWriters_MergeByLargestMagnitude()
    {
        var profile = Compile(p => p.Map.Add(new MapRule { From = "dpad_right", To = "lx+" }));
        var input = new PadState();
        input.Set(PadAxis.LeftX, -0.3f);
        input.Set(PadButton.DpadRight, true);

        Assert.Equal(1f, MappingEngine.Apply(input, profile).Get(PadAxis.LeftX));
    }

    [Fact]
    public void Layer_OverridesBaseRuleWhileHeld_AndConsumesHold()
    {
        var profile = Compile(p =>
        {
            p.Map.Add(new MapRule { From = "a", To = "b" });
            p.Layers.Add(new Layer { Hold = "ps", Map = [new MapRule { From = "a", To = "x" }] });
        });

        var noLayer = new PadState();
        noLayer.Set(PadButton.South, true);
        var outNoLayer = MappingEngine.Apply(noLayer, profile);
        Assert.True(outNoLayer.IsPressed(PadButton.East));
        Assert.False(outNoLayer.IsPressed(PadButton.West));

        var withLayer = noLayer;
        withLayer.Set(PadButton.Guide, true);
        var outLayer = MappingEngine.Apply(withLayer, profile);
        Assert.True(outLayer.IsPressed(PadButton.West));
        Assert.False(outLayer.IsPressed(PadButton.East));
        Assert.False(outLayer.IsPressed(PadButton.Guide));
    }

    [Fact]
    public void MacroTarget_ConsumesSourceWithoutOutput()
    {
        var profile = Compile(p => p.Map.Add(new MapRule { From = "dpad_up", To = "macro:quick_save" }));
        var input = new PadState();
        input.Set(PadButton.DpadUp, true);

        Assert.Equal(0u, MappingEngine.Apply(input, profile).Buttons);
    }

    [Fact]
    public void StickDeadzone_AppliedBeforeMapping()
    {
        var profile = Compile(p => p.Sticks.Left.Deadzone = 0.2f);
        var input = new PadState();
        input.Set(PadAxis.LeftX, 0.1f);
        input.Set(PadAxis.LeftY, 0.1f);

        var output = MappingEngine.Apply(input, profile);

        Assert.Equal(0f, output.Get(PadAxis.LeftX));
        Assert.Equal(0f, output.Get(PadAxis.LeftY));
    }

    [Fact]
    public void Apply_DoesNotAllocate()
    {
        var profile = Compile(p =>
        {
            p.Map.Add(new MapRule { From = "a", To = "b" });
            p.Map.Add(new MapRule { From = "lx+", To = "dpad_right" });
            p.Layers.Add(new Layer { Hold = "ps", Map = [new MapRule { From = "a", To = "x" }] });
        });
        var input = new PadState();
        input.Set(PadButton.South, true);
        input.Set(PadAxis.LeftX, 0.7f);
        MappingEngine.Apply(input, profile); // warm-up

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++) MappingEngine.Apply(input, profile);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }
}
