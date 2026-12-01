using PadForge.Core.Mapping;

namespace PadForge.Core.Tests;

public class LearnDetectorTests
{
    private static readonly ControlRef ButtonTarget = ControlRef.Button(PadButton.South);
    private static readonly ControlRef AxisTarget = ControlRef.Axis(PadAxis.LeftX);

    [Fact]
    public void NothingMoved_ReturnsNull()
    {
        var s = new PadState();
        s.Set(PadButton.East, true); // held since baseline
        Assert.Null(LearnDetector.Detect(s, s, ButtonTarget));
    }

    [Fact]
    public void NewButton_Wins()
    {
        var baseline = new PadState();
        var now = baseline;
        now.Set(PadButton.West, true);
        now.Set(PadAxis.LeftX, 1f);

        Assert.Equal(ControlRef.Button(PadButton.West), LearnDetector.Detect(baseline, now, ButtonTarget));
    }

    [Fact]
    public void Trigger_Detected()
    {
        Assert.Equal(ControlRef.Trigger(PadTrigger.Right),
            LearnDetector.Detect(new PadState(), new PadState { RightTrigger = 0.9f }, ButtonTarget));
    }

    [Fact]
    public void Axis_ForButtonTarget_GivesHalfInMovedDirection()
    {
        var now = new PadState();
        now.Set(PadAxis.LeftY, -0.9f);
        Assert.Equal(ControlRef.Axis(PadAxis.LeftY, AxisHalf.Negative), LearnDetector.Detect(new PadState(), now, ButtonTarget));
    }

    [Fact]
    public void Axis_ForAxisTarget_GivesFullAxis()
    {
        var now = new PadState();
        now.Set(PadAxis.RightX, 0.8f);
        Assert.Equal(ControlRef.Axis(PadAxis.RightX), LearnDetector.Detect(new PadState(), now, AxisTarget));
    }

    [Fact]
    public void DirectInputTriggerAxis_RestingAtMinusOne_GivesUnipolar()
    {
        var baseline = new PadState();
        baseline.Set(PadAxis.Aux0, -1f);
        var now = baseline;
        now.Set(PadAxis.Aux0, 0.5f);

        Assert.Equal(ControlRef.Axis(PadAxis.Aux0, AxisHalf.Unipolar),
            LearnDetector.Detect(baseline, now, ControlRef.Trigger(PadTrigger.Left)));
    }
}
