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
