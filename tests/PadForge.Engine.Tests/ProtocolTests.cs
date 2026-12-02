using PadForge.Core;
using PadForge.Core.Feedback;
using PadForge.Core.Profiles;
using PadForge.Engine.Input;
using PadForge.Engine.Output;

namespace PadForge.Engine.Tests;

public class ProtocolTests
{
    [Fact]
    public void Ds4Report_WithReportId_ParsesRumbleAndLightbar()
    {
        byte[] report = [0x05, 0x03, 0x04, 0x00, 0x80, 0xFF, 0x10, 0x20, 0x30, 0, 0];

        Assert.True(Ds4OutputReport.TryParse(report, FeedbackCommand.Off, out var cmd));
        Assert.Equal(1f, cmd.LowFreq);
        Assert.Equal(0x80 / 255f, cmd.HighFreq, 4);
        Assert.Equal(new RgbColor(0x10, 0x20, 0x30), cmd.Lightbar);
    }

    [Fact]
    public void Ds4Report_FieldsWithoutFlagKeepPreviousValue()
    {
        byte[] report = [0x02, 0x04, 0x00, 0xFF, 0xFF, 1, 2, 3];
        var previous = new FeedbackCommand(0.3f, 0.4f);

        Assert.True(Ds4OutputReport.TryParse(report, previous, out var cmd));
        Assert.Equal(0.3f, cmd.LowFreq);
        Assert.Equal(0.4f, cmd.HighFreq);
        Assert.Equal(new RgbColor(1, 2, 3), cmd.Lightbar);
    }

    [Fact]
    public void Ds4Report_TooShort_Rejected()
    {
        Assert.False(Ds4OutputReport.TryParse([0x05, 0x01], FeedbackCommand.Off, out _));
    }

    [Fact]
    public void DirectInputProductGuid_ExtractsVidPid()
    {
        // {09CC054C-0000-0000-0000-504944564944} = DS4 v2 (VID 054C, PID 09CC)
        var (vid, pid) = DirectInputProvider.ParseProductGuid(new Guid("09CC054C-0000-0000-0000-504944564944"));
        Assert.Equal((ushort)0x054C, vid);
        Assert.Equal((ushort)0x09CC, pid);

        Assert.Equal((null, null), DirectInputProvider.ParseProductGuid(Guid.NewGuid()));
    }

    private const int Centre = 32767, Max = 65535, Min = 0;

    [Fact]
    public void DirectInput_XboxLayout_RightStickOnRxRy_TriggersShareZ()
    {
        // Xbox-compatible pad over DirectInput: X, Y, Z, Rx, Ry — no Rz.
        const DiAxes axes = DiAxes.X | DiAxes.Y | DiAxes.Z | DiAxes.Rx | DiAxes.Ry;
        var s = new PadState();

        DirectInputProvider.MapAxes(ref s, axes, new DiAxisValues(Centre, Centre, Max, Max, Min, 0, 0, 0)); // LT pulled
        Assert.Equal(1f, s.Get(PadAxis.RightX), 3);
        Assert.Equal(1f, s.Get(PadAxis.RightY), 3);   // Ry up (0) = stick up
        Assert.Equal(1f, s.LeftTrigger, 3);
        Assert.Equal(0f, s.RightTrigger);

        DirectInputProvider.MapAxes(ref s, axes, new DiAxisValues(Centre, Centre, Min, Centre, Centre, 0, 0, 0)); // RT pulled
        Assert.Equal(0f, s.LeftTrigger);
        Assert.Equal(1f, s.RightTrigger, 3);
        Assert.Equal(0f, s.Get(PadAxis.RightX), 3);
        Assert.Equal(0f, s.Get(PadAxis.RightY), 3);   // the missing Rz never pins the stick
    }

    [Fact]
    public void DirectInput_GenericLayout_RightStickOnZRz_MissingAxesCentred()
    {
        // DualShock-style: X, Y, Z, Rz (+ Rx/Ry analog triggers) — unchanged layout.
        var s = new PadState();
        DirectInputProvider.MapAxes(ref s, DiAxes.All, new DiAxisValues(Centre, Centre, Max, Min, Max, Min, Centre, Centre));
        Assert.Equal(1f, s.Get(PadAxis.RightX), 3);
        Assert.Equal(1f, s.Get(PadAxis.RightY), 3);
        Assert.Equal(-1f, s.Get(PadAxis.Aux0), 3);
        Assert.Equal(1f, s.Get(PadAxis.Aux1), 3);

        // Only X/Y present: everything else reads centred, not -1/+1.
        DirectInputProvider.MapAxes(ref s, DiAxes.X | DiAxes.Y, new DiAxisValues(Centre, Centre, 0, 0, 0, 0, 0, 0));
        foreach (var a in new[] { PadAxis.RightX, PadAxis.RightY, PadAxis.Aux0, PadAxis.Aux1, PadAxis.Aux2, PadAxis.Aux3 })
            Assert.Equal(0f, s.Get(a));
    }

    [Theory]
    [InlineData(null, null, null, null, true)]
    [InlineData("054C", "09CC", null, null, true)]
    [InlineData("054c", null, "fake", "FAKE", true)]
    [InlineData("045E", null, null, null, false)]
    [InlineData(null, null, null, "xinput", false)]
    [InlineData(null, null, "wheel", null, false)]
    public void DeviceMatch(string? vid, string? pid, string? api, string? name, bool expected)
    {
        var info = new InputDeviceInfo("fake:0", "Fake pad", "fake", 0x054C, 0x09CC, FeedbackCapabilities.None);
        Assert.Equal(expected, info.Matches(new DeviceMatch { Vid = vid, Pid = pid, Api = api, Name = name }));
    }
}
