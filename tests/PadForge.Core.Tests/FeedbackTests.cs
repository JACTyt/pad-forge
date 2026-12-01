using PadForge.Core.Feedback;
using PadForge.Core.Profiles;

namespace PadForge.Core.Tests;

public class FeedbackTests
{
    [Fact]
    public void TwoMotorDevice_FoldsTriggerMotorsIntoMain()
    {
        var fromGame = new FeedbackCommand(0.2f, 0.4f, LeftTrigger: 0.6f, RightTrigger: 0.2f);

        var cmd = FeedbackTranslator.Translate(fromGame, FeedbackCapabilities.Gamepad, new FeedbackSettings());

        Assert.Equal(0.5f, cmd.LowFreq, 4);
        Assert.Equal(0.5f, cmd.HighFreq, 4);
        Assert.Equal(0f, cmd.LeftTrigger);
        Assert.Equal(0f, cmd.RightTrigger);
    }

    [Fact]
    public void FourMotorDevice_KeepsTriggerMotors()
    {
        var fromGame = new FeedbackCommand(0.3f, 0.3f, 0.6f, 0f);

        var cmd = FeedbackTranslator.Translate(fromGame, FeedbackCapabilities.XboxOne, new FeedbackSettings());

        Assert.Equal(0.3f, cmd.LowFreq, 4);
        Assert.Equal(0.6f, cmd.LeftTrigger, 4);
    }

    [Fact]
    public void Scale_IsAppliedAndClamped()
    {
        var s = new FeedbackSettings { RumbleScale = 2f, HighFreqScale = 0.5f };

        var cmd = FeedbackTranslator.Translate(new FeedbackCommand(0.7f, 0.4f), FeedbackCapabilities.Gamepad, s);

        Assert.Equal(1f, cmd.LowFreq);
        Assert.Equal(0.4f, cmd.HighFreq, 4);
    }

    [Fact]
    public void Lightbar_OverrideWinsOnSonyAndIsDroppedElsewhere()
    {
        var game = new FeedbackCommand(0, 0, Lightbar: new RgbColor(1, 2, 3));
        var s = new FeedbackSettings { Lightbar = "#2050FF" };

        Assert.Equal(new RgbColor(0x20, 0x50, 0xFF), FeedbackTranslator.Translate(game, FeedbackCapabilities.Sony, s).Lightbar);
        Assert.Equal(new RgbColor(1, 2, 3), FeedbackTranslator.Translate(game, FeedbackCapabilities.Sony, new FeedbackSettings()).Lightbar);
        Assert.Null(FeedbackTranslator.Translate(game, FeedbackCapabilities.Gamepad, s).Lightbar);
    }

    [Fact]
    public void Watchdog_StopsStuckRumbleOnce()
    {
        var w = new RumbleWatchdog(TimeSpan.FromSeconds(2));
        w.OnFeedback(new FeedbackCommand(0.5f, 0f), TimeSpan.FromSeconds(10));

        Assert.False(w.ShouldStop(TimeSpan.FromSeconds(11.9)));
        Assert.True(w.ShouldStop(TimeSpan.FromSeconds(12)));
        Assert.False(w.ShouldStop(TimeSpan.FromSeconds(13)));
    }

    [Fact]
    public void Watchdog_IgnoresMotorsOffAndDisabledTimeout()
    {
        var off = new RumbleWatchdog(TimeSpan.FromSeconds(2));
        off.OnFeedback(FeedbackCommand.Off, TimeSpan.Zero);
        Assert.False(off.ShouldStop(TimeSpan.FromSeconds(100)));

        var disabled = new RumbleWatchdog(TimeSpan.Zero);
        disabled.OnFeedback(new FeedbackCommand(1f, 1f), TimeSpan.Zero);
        Assert.False(disabled.ShouldStop(TimeSpan.FromSeconds(100)));
    }
}
