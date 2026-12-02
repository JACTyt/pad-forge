using PadForge.Core.Profiles;

namespace PadForge.Core.Tests;

public class ControllerModelsTests
{
    [Fact]
    public void Lists_OnlySameProtocolFamilies()
    {
        var x360 = ControllerModels.For(VirtualPadKind.Xbox360);
        var ds4 = ControllerModels.For(VirtualPadKind.DualShock4);

        Assert.Contains(x360, m => m.VidPid == "045E:028E");
        Assert.Contains(ds4, m => m.VidPid == "054C:05C4");
        Assert.All(x360, m => Assert.Equal(VirtualPadKind.Xbox360, m.Kind));
        Assert.All(ds4, m => Assert.Equal(VirtualPadKind.DualShock4, m.Kind));
        // No Xbox One/Series ids in the XInput list: those speak another protocol (GIP).
        Assert.DoesNotContain(x360, m => m.VidPid == "045E:0B12");
        Assert.Empty(ControllerModels.For(VirtualPadKind.DualSense));
        Assert.Empty(ControllerModels.For(VirtualPadKind.Switch2Pro));
    }

    [Fact]
    public void IsCompatible_RejectsForeignOrUnknownModels()
    {
        var f310 = ControllerModels.For(VirtualPadKind.Xbox360).First(m => m.Vid == 0x046D);
        Assert.True(ControllerModels.IsCompatible(VirtualPadKind.Xbox360, f310));
        Assert.True(ControllerModels.IsCompatible(VirtualPadKind.Xbox360, null));
        Assert.False(ControllerModels.IsCompatible(VirtualPadKind.DualShock4, f310));
        Assert.False(ControllerModels.IsCompatible(VirtualPadKind.Xbox360, new PadModel(VirtualPadKind.Xbox360, 0x1234, 0x5678, "Made up")));
    }

    [Fact]
    public void Names_HaveNoMaintainerNotes()
    {
        foreach (var kind in new[] { VirtualPadKind.Xbox360, VirtualPadKind.DualShock4 })
            Assert.All(ControllerModels.For(kind), m => Assert.DoesNotContain("XXX", m.Name));
    }
}
