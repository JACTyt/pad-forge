using PadForge.Core.Mapping;
using PadForge.Core.Profiles;

namespace PadForge.Core.Tests;

public class MappingTableTests
{
    private static readonly IReadOnlyList<ControlRef> Targets = MappingTable.TargetsFor(VirtualPadKind.Xbox360);

    private static List<TargetBinding> Identity() => Targets.Select(t => new TargetBinding(t, t)).ToList();

    private static void Set(List<TargetBinding> table, string target, string source, float? threshold = null, bool invert = false)
    {
        var t = ControlRef.Parse(target);
        var i = table.FindIndex(b => b.Target == t);
        table[i] = new TargetBinding(t, source == "none" ? ControlRef.None : ControlRef.Parse(source), threshold, invert);
    }

    private static PadState Run(List<TargetBinding> table, PadState input)
    {
        var profile = new Profile { Map = MappingTable.ToRules(table) };
        profile.Sticks.Left.Deadzone = 0f;
        profile.Sticks.Right.Deadzone = 0f;
        return MappingEngine.Apply(input, CompiledProfile.Compile(profile));
    }

    private static PadState Press(params PadButton[] buttons)
    {
        var s = new PadState();
        foreach (var b in buttons) s.Set(b, true);
        return s;
    }

    [Fact]
    public void Identity_ProducesNoRules()
    {
        Assert.Empty(MappingTable.ToRules(Identity()));
    }

    [Fact]
    public void Remap_SourceNoLongerDrivesItsOwnTarget()
    {
        var table = Identity();
        Set(table, "a", "b");

        var outB = Run(table, Press(PadButton.East));
        Assert.True(outB.IsPressed(PadButton.South));
        Assert.True(outB.IsPressed(PadButton.East)); // B still mapped to itself

        var outA = Run(table, Press(PadButton.South));
        Assert.Equal(0u, outA.Buttons); // physical A is not mapped anywhere
    }

    [Fact]
    public void Swap()
    {
        var table = Identity();
        Set(table, "a", "b");
        Set(table, "b", "a");

        var output = Run(table, Press(PadButton.South));
        Assert.False(output.IsPressed(PadButton.South));
        Assert.True(output.IsPressed(PadButton.East));
    }

    [Fact]
    public void Disable()
    {
        var table = Identity();
        Set(table, "guide", "none");

        Assert.Equal(0u, Run(table, Press(PadButton.Guide)).Buttons);
    }

    [Fact]
    public void AxisSourcesForTriggersAndSticks()
    {
        var table = Identity();
        Set(table, "lt", "aux0~");
        Set(table, "ry", "ry", invert: true);

        var input = new PadState { LeftTrigger = 0.9f };
        input.Set(PadAxis.Aux0, 1f);
        input.Set(PadAxis.RightY, 0.5f);

        var output = Run(table, input);
        Assert.Equal(1f, output.LeftTrigger, 4);
        Assert.Equal(-0.5f, output.Get(PadAxis.RightY), 4);
    }

    [Fact]
    public void RoundTrip_ThroughRules()
    {
        var table = Identity();
        Set(table, "a", "b");
        Set(table, "b", "a");
        Set(table, "x", "rt", threshold: 0.3f);
        Set(table, "guide", "none");
        Set(table, "lx", "rx", invert: true);

        var back = MappingTable.FromRules(MappingTable.ToRules(table), Targets);

        Assert.Equal(table, back.Bindings);
        Assert.Empty(back.ExtraRules);
    }

    [Fact]
    public void FromRules_KeepsUnrepresentableRulesAsExtra()
    {
        var rules = new List<MapRule>
        {
            new() { From = "dpad_up", To = "ly+" },
            new() { From = "dpad_down", To = "macro:quick_save" },
            new() { From = "cross", To = "a" },
        };

        var table = MappingTable.FromRules(rules, Targets);

        Assert.Equal(2, table.ExtraRules.Count);
        Assert.All(table.Bindings, b => Assert.True(b.IsIdentity));

        var rebuilt = MappingTable.ToRules(table.Bindings, table.ExtraRules);
        Assert.Equal(["ly+", "macro:quick_save"], rebuilt.Select(r => r.To));
    }

    [Fact]
    public void TargetsFor_DependsOnPad()
    {
        Assert.DoesNotContain(ControlRef.Button(PadButton.Touchpad), MappingTable.TargetsFor(VirtualPadKind.Xbox360));
        Assert.Contains(ControlRef.Button(PadButton.Touchpad), MappingTable.TargetsFor(VirtualPadKind.DualShock4));
    }

    [Fact]
    public void ControlNames_RoundTrip()
    {
        foreach (var c in ControlRef.All) Assert.Equal(c, ControlRef.Parse(c.ToName()));
    }
}
